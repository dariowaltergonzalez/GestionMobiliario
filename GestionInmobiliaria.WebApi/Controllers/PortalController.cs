using GestionInmobiliaria.Aplicacion.DTOs;
using GestionInmobiliaria.Aplicacion.Services;
using GestionInmobiliaria.Dominio.Entidades;
using GestionInmobiliaria.Infraestructura.Persistencia;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TokenPortalHelper = GestionInmobiliaria.Dominio.Common.TokenPortal;

namespace GestionInmobiliaria.WebApi.Controllers;

/// <summary>
/// Portal de autoservicio para Inquilino/Propietario, sin login — acceso por token largo y
/// aleatorio en la URL (ver docs/logica-negocio.md, sección PORTAL DE AUTOSERVICIO). A propósito no
/// tiene [Authorize]: no hay JWT ni sesión, el token en sí ES la credencial. Corre siempre con
/// IgnoreQueryFilters() + filtro manual por TenantId (parseado del propio token, sin buscar en todos
/// los tenants) — mismo patrón que ya se usa en los background services.
/// </summary>
[ApiController]
[Route("api/portal")]
public class PortalController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IPunitorioService _punitorio;
    private readonly IMercadoPagoService _mercadoPago;
    private readonly ILogger<PortalController> _logger;

    public PortalController(
        ApplicationDbContext context, IPunitorioService punitorio, IMercadoPagoService mercadoPago,
        ILogger<PortalController> logger)
    {
        _context = context;
        _punitorio = punitorio;
        _mercadoPago = mercadoPago;
        _logger = logger;
    }

    [HttpGet("inquilino/{token}")]
    public async Task<IActionResult> GetInquilino(string token)
    {
        var tenantId = TokenPortalHelper.ParsearTenantId(token);
        if (tenantId is null)
            return NotFound(ApiResponse<PortalInquilinoDto>.Fail("Link inválido."));

        var inquilino = await _context.Inquilinos.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.TenantId == tenantId && i.TokenPortal == token && i.Activo);
        if (inquilino is null)
            return NotFound(ApiResponse<PortalInquilinoDto>.Fail("Link inválido."));

        var empresa = await _context.ConfiguracionEmpresa.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId);

        var dto = new PortalInquilinoDto
        {
            NombreEmpresa = empresa?.NombreComercial ?? "",
            LogoUrl = empresa?.LogoUrl,
            InquilinoNombre = inquilino.Nombre,
            InquilinoApellido = inquilino.Apellido,
            PagoOnlineDisponible = !string.IsNullOrWhiteSpace(empresa?.MercadoPagoAccessToken),
        };

        var contrato = await _context.Contratos.IgnoreQueryFilters()
            .Include(c => c.Propiedad)
            .Where(c => c.TenantId == tenantId && c.Activo &&
                        c.InquilinoRefId == inquilino.Id && c.Estado == EstadoContrato.Vigente)
            .OrderByDescending(c => c.FechaInicio)
            .FirstOrDefaultAsync();

        if (contrato is not null)
        {
            dto.Contrato = new PortalContratoDto
            {
                Codigo = contrato.Codigo,
                PropiedadDireccion = contrato.Propiedad.Direccion,
                MontoActual = contrato.MontoActual,
                Moneda = contrato.Moneda.ToString(),
                FechaInicio = contrato.FechaInicio,
                FechaFin = contrato.FechaFin,
            };

            var pagos = await _context.Pagos.IgnoreQueryFilters()
                .Where(p => p.TenantId == tenantId && p.Activo && p.ContratoId == contrato.Id)
                .OrderByDescending(p => p.Periodo)
                .ToListAsync();

            foreach (var pago in pagos)
            {
                pago.Contrato = contrato; // evita un query por cuota — IPunitorioService lo necesita cargado
                var punitorio = await _punitorio.CalcularAsync(pago);
                dto.Pagos.Add(new PortalPagoDto
                {
                    PagoId = pago.Id,
                    NumeroCuota = pago.NumeroCuota,
                    Periodo = pago.Periodo,
                    MontoEsperado = pago.MontoEsperado,
                    MontoPagado = pago.MontoPagado,
                    Estado = pago.Estado.ToString(),
                    FechaPago = pago.FechaPago,
                    MontoPunitorio = punitorio.Monto,
                    DiasAtraso = punitorio.DiasAtraso,
                });
            }

            // Solo gastos atados a ESTE contrato — evita mostrarle al inquilino actual algo que haya
            // quedado cargado sin ContratoId de una relación anterior con la misma propiedad.
            var gastos = await _context.Gastos.IgnoreQueryFilters()
                .Where(g => g.TenantId == tenantId && g.Activo && g.ContratoId == contrato.Id &&
                            g.Responsable == ResponsableGasto.Inquilino && g.VisibleParaInquilino)
                .OrderByDescending(g => g.Fecha)
                .ToListAsync();

            dto.Gastos = gastos.Select(g => new PortalGastoDto
            {
                Categoria = g.Categoria.ToString(),
                Descripcion = g.Descripcion,
                Monto = g.Monto,
                Fecha = g.Fecha,
                Estado = g.Estado.ToString(),
            }).ToList();
        }

        return Ok(ApiResponse<PortalInquilinoDto>.Ok(dto));
    }

    [HttpPost("inquilino/{token}/pagos/{pagoId}/preferencia-pago")]
    public async Task<IActionResult> CrearPreferenciaPago(string token, int pagoId, [FromBody] CrearPreferenciaPagoRequest request)
    {
        var tenantId = TokenPortalHelper.ParsearTenantId(token);
        if (tenantId is null)
            return NotFound(ApiResponse<PreferenciaPagoDto>.Fail("Link inválido."));

        var inquilino = await _context.Inquilinos.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.TenantId == tenantId && i.TokenPortal == token && i.Activo);
        if (inquilino is null)
            return NotFound(ApiResponse<PreferenciaPagoDto>.Fail("Link inválido."));

        var empresa = await _context.ConfiguracionEmpresa.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId);
        if (string.IsNullOrWhiteSpace(empresa?.MercadoPagoAccessToken))
            return BadRequest(ApiResponse<PreferenciaPagoDto>.Fail("El cobro online no está disponible en este momento."));

        if (string.IsNullOrWhiteSpace(request.RetornoUrlBase))
            return BadRequest(ApiResponse<PreferenciaPagoDto>.Fail("Falta la URL de retorno."));

        // "Un cobro por cuota": todo lo que sigue corre con la fila de la cuota bloqueada (UPDLOCK +
        // HOLDLOCK). Si llegan dos pedidos casi juntos para la misma cuota (doble clic, doble
        // pestaña, reintento), el segundo queda esperando acá a que el primero termine y commitee, en
        // vez de correr en paralelo y terminar generando dos links de pago válidos distintos — ver
        // docs/logica-negocio.md, sección PAGOS. EnableRetryOnFailure (Program.cs) exige que una
        // transacción manual vaya envuelta en la execution strategy, igual que en
        // ContratoRepository.UpdateWithDetallesAsync.
        var strategy = _context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<IActionResult>(async () =>
        {
            await using var transaccion = await _context.Database.BeginTransactionAsync();

            // UPDATE no-op solo para tomar el UPDLOCK sobre esta fila puntual — patrón estándar de
            // SQL Server para bloquear una fila sin cambiar sus datos. No puede ser "Id = Id": SQL
            // Server rechaza escribir sobre una columna IDENTITY aunque sea al mismo valor.
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Pagos WITH (UPDLOCK, HOLDLOCK) SET TenantId = TenantId WHERE Id = {pagoId} AND TenantId = {tenantId}");

            var pago = await _context.Pagos.IgnoreQueryFilters()
                .Include(p => p.Contrato).ThenInclude(c => c.Propiedad)
                .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Id == pagoId);

            // Mismo criterio de pertenencia que el resto del Portal: la cuota tiene que ser de ESTE
            // inquilino y de un contrato Vigente — nunca confiar en que el pagoId del cliente sea válido.
            if (pago is null || pago.Contrato.InquilinoRefId != inquilino.Id || pago.Contrato.Estado != EstadoContrato.Vigente)
                return NotFound(ApiResponse<PreferenciaPagoDto>.Fail("Cuota no encontrada."));

            if (pago.Estado == EstadoPago.Pagado)
                return BadRequest(ApiResponse<PreferenciaPagoDto>.Fail("Esta cuota ya está pagada."));

            var punitorio = await _punitorio.CalcularAsync(pago);
            var monto = pago.MontoEsperado + punitorio.Monto;

            // Reutilizar el link ya generado si el monto no cambió desde la última vez (el punitorio
            // por mora varía día a día) — evita crear un segundo link válido para la misma cuota, y de
            // paso nos ahorramos la llamada a Mercado Pago.
            if (pago.MercadoPagoInitPoint is not null && pago.MercadoPagoPreferenciaMonto == monto)
                return Ok(ApiResponse<PreferenciaPagoDto>.Ok(new PreferenciaPagoDto { InitPoint = pago.MercadoPagoInitPoint }));

            var separador = request.RetornoUrlBase.Contains('?') ? "&" : "?";
            var notificationUrl = $"{Request.Scheme}://{Request.Host}/api/webhooks/mercadopago?tenantId={tenantId}";

            var resultado = await _mercadoPago.CrearPreferenciaAsync(
                accessToken: empresa.MercadoPagoAccessToken,
                externalReference: pago.Id.ToString(),
                titulo: $"Cuota {pago.NumeroCuota} — {pago.Contrato.Propiedad.Direccion}",
                monto: monto,
                moneda: pago.Contrato.Moneda.ToString(),
                notificationUrl: notificationUrl,
                successUrl: $"{request.RetornoUrlBase}{separador}pago=exito&pagoId={pago.Id}",
                pendingUrl: $"{request.RetornoUrlBase}{separador}pago=pendiente&pagoId={pago.Id}",
                failureUrl: $"{request.RetornoUrlBase}{separador}pago=error&pagoId={pago.Id}");

            if (resultado.InitPoint is null)
                return BadRequest(ApiResponse<PreferenciaPagoDto>.Fail(resultado.Error ?? "No se pudo iniciar el pago."));

            pago.MercadoPagoInitPoint = resultado.InitPoint;
            pago.MercadoPagoPreferenciaMonto = monto;
            await _context.SaveChangesAsync();
            await transaccion.CommitAsync();

            return Ok(ApiResponse<PreferenciaPagoDto>.Ok(new PreferenciaPagoDto { InitPoint = resultado.InitPoint }));
        });
    }

    [HttpGet("propietario/{token}")]
    public async Task<IActionResult> GetPropietario(string token)
    {
        var tenantId = TokenPortalHelper.ParsearTenantId(token);
        if (tenantId is null)
            return NotFound(ApiResponse<PortalPropietarioDto>.Fail("Link inválido."));

        var propietario = await _context.Propietarios.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.TokenPortal == token && p.Activo);
        if (propietario is null)
            return NotFound(ApiResponse<PortalPropietarioDto>.Fail("Link inválido."));

        var empresa = await _context.ConfiguracionEmpresa.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId);

        var liquidaciones = await _context.Liquidaciones.IgnoreQueryFilters()
            .Include(l => l.Pago).ThenInclude(p => p.Contrato).ThenInclude(c => c.Propiedad)
            .Include(l => l.Abonos.Where(a => a.Activo))
            .Include(l => l.Gastos)
            .Where(l => l.TenantId == tenantId && l.Activo && l.Pago.Contrato.PropietarioRefId == propietario.Id)
            .OrderByDescending(l => l.Pago.Periodo)
            .ToListAsync();

        var dto = new PortalPropietarioDto
        {
            NombreEmpresa = empresa?.NombreComercial ?? "",
            LogoUrl = empresa?.LogoUrl,
            PropietarioNombre = propietario.Nombre,
            PropietarioApellido = propietario.Apellido,
            Liquidaciones = liquidaciones.Select(l => new PortalLiquidacionDto
            {
                PropiedadDireccion = l.Pago.Contrato.Propiedad.Direccion,
                ContratoCodigo = l.Pago.Contrato.Codigo,
                Periodo = l.Pago.Periodo,
                MontoCobrado = l.MontoCobrado,
                MontoComision = l.MontoComision,
                MontoGastos = l.MontoGastos,
                MontoALiquidar = l.MontoALiquidar,
                MontoAbonado = l.Abonos.Sum(a => a.Monto),
                Estado = l.Estado.ToString(),
                FechaLiquidacion = l.FechaLiquidacion,
                Abonos = l.Abonos.Select(a => new PortalAbonoDto
                {
                    Monto = a.Monto,
                    Fecha = a.Fecha,
                    Medio = a.Medio.ToString(),
                    CbuCvuDestino = a.CbuCvuDestino,
                    EntidadDestino = a.EntidadDestino,
                    NumeroOperacion = a.NumeroOperacion,
                    ComprobanteUrl = a.ComprobanteUrl,
                }).OrderByDescending(a => a.Fecha).ToList(),
                Gastos = l.Gastos.Select(g => new PortalGastoDto
                {
                    Categoria = g.Categoria.ToString(),
                    Descripcion = g.Descripcion,
                    Monto = g.Monto,
                    Fecha = g.Fecha,
                    Estado = g.Estado.ToString(),
                }).ToList(),
            }).ToList(),
        };

        return Ok(ApiResponse<PortalPropietarioDto>.Ok(dto));
    }
}
