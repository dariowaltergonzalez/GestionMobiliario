using GestionInmobiliaria.Aplicacion.DTOs;
using GestionInmobiliaria.Aplicacion.Services;
using GestionInmobiliaria.Dominio.Common;
using GestionInmobiliaria.Dominio.Entidades;
using GestionInmobiliaria.Dominio.Interfaces;
using GestionInmobiliaria.Infraestructura.Persistencia;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionInmobiliaria.WebApi.Controllers;

[ApiController]
[Route("api/pagos")]
[Authorize]
public class PagosController : ControllerBase
{
    private readonly IPagoRepository _pagos;
    private readonly IPdfReportService _pdf;
    private readonly IPunitorioService _punitorio;
    private readonly IPagoCobroService _pagoCobro;
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;

    public PagosController(
        IPagoRepository pagos,
        IPdfReportService pdf,
        IPunitorioService punitorio,
        IPagoCobroService pagoCobro,
        ApplicationDbContext context,
        IWebHostEnvironment env)
    {
        _pagos = pagos;
        _pdf = pdf;
        _punitorio = punitorio;
        _pagoCobro = pagoCobro;
        _context = context;
        _env = env;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] PaginationParams paginacion,
        [FromQuery] int? contratoId,
        [FromQuery] EstadoPago? estado,
        [FromQuery] int? mes,
        [FromQuery] int? anio,
        [FromQuery] string? buscar,
        [FromQuery] EstadoContrato? estadoContrato)
    {
        var resultado = await _pagos.GetPagedAsync(paginacion, contratoId, estado, mes, anio, buscar, estadoContrato);
        var items = new List<PagoListDto>();
        foreach (var pago in resultado.Items)
        {
            var dto = MapToListDto(pago);
            var punitorio = await _punitorio.CalcularAsync(pago);
            dto.MontoPunitorio = punitorio.Monto;
            dto.DiasAtraso = punitorio.DiasAtraso;
            dto.TasaPunitorioUsada = punitorio.TasaUsada;
            items.Add(dto);
        }
        var paginado = new PagedResult<PagoListDto>
        {
            Items = items,
            Pagina = resultado.Pagina,
            Tamano = resultado.Tamano,
            TotalRegistros = resultado.TotalRegistros,
            TotalPaginas = resultado.TotalPaginas
        };
        return Ok(ApiResponse<PagedResult<PagoListDto>>.Ok(paginado));
    }

    [HttpGet("metricas")]
    public async Task<IActionResult> GetMetricas()
    {
        var ahora = DateTime.UtcNow;

        var pendientes    = await _context.Pagos.CountAsync(p => p.Estado == EstadoPago.Pendiente && p.Contrato.Estado == EstadoContrato.Vigente);
        var atrasados     = await _context.Pagos.CountAsync(p => p.Estado == EstadoPago.Atrasado && p.Contrato.Estado == EstadoContrato.Vigente);
        var pagadosMes    = await _context.Pagos.CountAsync(p =>
            p.Estado == EstadoPago.Pagado &&
            p.FechaPago.HasValue &&
            p.FechaPago.Value.Month == ahora.Month &&
            p.FechaPago.Value.Year == ahora.Year);
        var cobradoMes    = await _context.Pagos
            .Where(p => p.Estado == EstadoPago.Pagado &&
                        p.FechaPago.HasValue &&
                        p.FechaPago.Value.Month == ahora.Month &&
                        p.FechaPago.Value.Year == ahora.Year)
            .SumAsync(p => (decimal?)(p.MontoPagado ?? 0)) ?? 0;
        var totalPendiente = await _context.Pagos
            .Where(p => (p.Estado == EstadoPago.Pendiente || p.Estado == EstadoPago.Atrasado) && p.Contrato.Estado == EstadoContrato.Vigente)
            .SumAsync(p => (decimal?)p.MontoEsperado) ?? 0;

        return Ok(ApiResponse<PagoMetricasDto>.Ok(new PagoMetricasDto
        {
            PendientesCount    = pendientes,
            AtrasadosCount     = atrasados,
            PagadosMesCount    = pagadosMes,
            MontoCobradoMes    = cobradoMes,
            MontoTotalPendiente = totalPendiente
        }));
    }

    [HttpGet("ingresos-mensuales")]
    public async Task<IActionResult> GetIngresosMensuales([FromQuery] int meses = 12)
    {
        var desde = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-(meses - 1));

        var cobrados = await _context.Pagos
            .Where(p => p.Estado == EstadoPago.Pagado && p.FechaPago.HasValue && p.FechaPago.Value >= desde)
            .GroupBy(p => new { p.FechaPago!.Value.Year, p.FechaPago!.Value.Month })
            .Select(g => new IngresoMensualDto
            {
                Anio = g.Key.Year,
                Mes = g.Key.Month,
                Monto = g.Sum(p => p.MontoPagado ?? p.MontoEsperado),
            })
            .ToListAsync();

        // Se completan los meses sin cobros con 0 para que el gráfico muestre la serie continua.
        var serie = new List<IngresoMensualDto>();
        var cursor = desde;
        for (var i = 0; i < meses; i++)
        {
            var existente = cobrados.FirstOrDefault(c => c.Anio == cursor.Year && c.Mes == cursor.Month);
            serie.Add(existente ?? new IngresoMensualDto { Anio = cursor.Year, Mes = cursor.Month, Monto = 0 });
            cursor = cursor.AddMonths(1);
        }

        return Ok(ApiResponse<IEnumerable<IngresoMensualDto>>.Ok(serie));
    }

    [HttpGet("comision-estimada-mes")]
    public async Task<IActionResult> GetComisionEstimadaMes([FromQuery] int mesesAdelante = 0)
    {
        var fechaObjetivo = DateTime.UtcNow.AddMonths(mesesAdelante);

        var monto = await _context.Pagos
            .Where(p => p.Activo && p.Contrato.Activo && p.Contrato.Estado == EstadoContrato.Vigente &&
                        p.Contrato.AdministracionCobros &&
                        (p.Contrato.ComisionLocadorPorcentaje != null || p.Contrato.ComisionLocadorMonto != null) &&
                        p.Periodo.Month == fechaObjetivo.Month && p.Periodo.Year == fechaObjetivo.Year)
            .SumAsync(p => (decimal?)(p.Contrato.ComisionLocadorMonto
                ?? Math.Round(p.MontoEsperado * (p.Contrato.ComisionLocadorPorcentaje!.Value / 100), 2))) ?? 0;

        return Ok(ApiResponse<ComisionEstimadaMesDto>.Ok(new ComisionEstimadaMesDto { Monto = monto }));
    }

    [HttpGet("cuotas-por-cobrar")]
    [Authorize(Roles = "Admin,Operador")]
    public async Task<IActionResult> GetCuotasPorCobrar([FromQuery] int mesesAdelante = 0)
    {
        var fechaObjetivo = DateTime.UtcNow.AddMonths(mesesAdelante);

        var query = _context.Pagos
            .Where(p => p.Activo && p.Contrato.Activo && p.Contrato.Estado == EstadoContrato.Vigente &&
                        (p.Estado == EstadoPago.Pendiente || p.Estado == EstadoPago.Atrasado) &&
                        p.Periodo.Month == fechaObjetivo.Month && p.Periodo.Year == fechaObjetivo.Year);

        var cantidad = await query.CountAsync();
        var monto = await query.SumAsync(p => (decimal?)p.MontoEsperado) ?? 0;

        return Ok(ApiResponse<CuotasPorCobrarDto>.Ok(new CuotasPorCobrarDto { CantidadCuotas = cantidad, Monto = monto }));
    }

    // Morosidad = cuotas Pendiente/Atrasado de contratos Vigentes cuyo vencimiento ya pasó. Se trae el
    // set candidato (normalmente chico, son solo las cuotas no cobradas) y se filtra en memoria porque
    // VencimientoCalculator no es traducible a SQL (clampea el día al tope del mes).
    [HttpGet("morosidad")]
    [Authorize(Roles = "Admin,Operador")]
    public async Task<IActionResult> GetMorosidad()
    {
        var candidatos = await _context.Pagos
            .Where(p => p.Activo && (p.Estado == EstadoPago.Pendiente || p.Estado == EstadoPago.Atrasado) &&
                        p.Contrato.Activo && p.Contrato.Estado == EstadoContrato.Vigente)
            .Select(p => new { p.Periodo, p.MontoEsperado, p.Contrato.DiaVencimientoPago, p.Contrato.FechaInicio })
            .ToListAsync();

        var hoy = DateTime.UtcNow.Date;
        var enMora = candidatos
            .Where(p => VencimientoCalculator.Calcular(p.Periodo, p.DiaVencimientoPago, p.FechaInicio) is { } v && v.Date < hoy)
            .ToList();

        return Ok(ApiResponse<MorosidadDto>.Ok(new MorosidadDto
        {
            CantidadCuotas = enMora.Count,
            MontoTotal = enMora.Sum(p => p.MontoEsperado),
        }));
    }

    [HttpPut("{contratoId}/pagos/{pagoId}")]
    [Authorize(Roles = "Admin,Operador")]
    public async Task<IActionResult> UpdatePago(int contratoId, int pagoId, [FromBody] UpdatePagoRequest request)
    {
        var pago = await _pagos.GetByIdConContratoAsync(pagoId);
        if (pago is null || pago.ContratoId != contratoId)
            return NotFound(ApiResponse<PagoDto>.Fail("Pago no encontrado."));

        // Una cuota Pagada no se vuelve a tocar por acá — no hay "anular"/"recobrar" en el sistema
        // (decisión de negocio, ver docs/logica-negocio.md sección PUNITORIOS/PENDIENTES GENERALES:
        // cualquier corrección se resuelve hacia adelante, ej. ajuste en la próxima cuota, nunca
        // reescribiendo un cobro ya asentado). Antes de esto la UI ya ocultaba el botón de cobro una
        // vez Pagada, pero nada lo garantizaba del lado del servidor.
        if (pago.Estado == EstadoPago.Pagado)
            return BadRequest(ApiResponse<PagoDto>.Fail("Esta cuota ya está pagada, no se puede modificar."));

        // Solo se puede cobrar mientras el contrato está Vigente — un contrato Finalizado, Rescindido
        // o Anulado no debería seguir generando cobros, y Borrador ni siquiera tiene cuotas reales
        // todavía. La UI ya oculta el botón en esos casos, pero nada lo garantizaba del lado del
        // servidor (mismo criterio que el guard de "cuota ya pagada" de arriba).
        if (pago.Contrato!.Estado != EstadoContrato.Vigente)
            return BadRequest(ApiResponse<PagoDto>.Fail("Solo se pueden registrar cobros en contratos Vigentes."));

        // Se calcula ANTES de tocar pago.Estado: CalcularAsync solo da un resultado > 0 si la cuota
        // todavía está Pendiente/Atrasado (ver PunitorioService). Se recalcula acá server-side en vez
        // de confiar en un monto que mande el cliente — es plata, nunca se toma un número de afuera.
        if (request.CobrarPunitorio && (EstadoPago)request.Estado == EstadoPago.Pagado)
        {
            var punitorio = await _punitorio.CalcularAsync(pago);
            if (punitorio.Monto > 0)
            {
                pago.MontoPunitorioCobrado = punitorio.Monto;
                pago.DiasAtrasoPunitorioCobrado = punitorio.DiasAtraso;
                pago.FechaVencimientoPunitorioCobrado = VencimientoCalculator.Calcular(pago.Periodo, pago.Contrato!.DiaVencimientoPago, pago.Contrato.FechaInicio);
                pago.DetallePunitorioCobrado = punitorio.TasaUsada;
            }
        }

        pago.Estado        = (EstadoPago)request.Estado;
        pago.FechaPago     = request.FechaPago;
        pago.Observaciones = request.Observaciones;
        pago.MontoPagado   = request.Detalles.Any() ? request.Detalles.Sum(d => d.Monto) : null;

        var detalles = request.Detalles.Select(d => new PagoDetalle
        {
            Medio = (MedioPago)d.Medio,
            Monto = d.Monto,
            Referencia = d.Referencia,
            ChequeBanco = d.ChequeBanco,
            ChequeNumero = d.ChequeNumero,
            ChequeFechaVencimiento = string.IsNullOrWhiteSpace(d.ChequeFechaVencimiento)
                ? null : DateTime.Parse(d.ChequeFechaVencimiento),
            Activo = true,
        }).ToList();

        var actualizado = await _pagos.UpdateWithDetallesAsync(pago, detalles);

        if (pago.Estado == EstadoPago.Pagado)
        {
            var userId   = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var userName = User.FindFirst("nombre") is { } n && User.FindFirst("apellido") is { } a
                ? $"{n.Value} {a.Value}"
                : User.Identity?.Name;

            await _pagoCobro.PosCobroAsync(actualizado, detalles, userId, userName);
        }

        return Ok(ApiResponse<PagoDto>.Ok(MapPagoDto(actualizado), "Pago actualizado correctamente."));
    }

    [HttpGet("{contratoId}/pagos/{pagoId}/recibo")]
    public async Task<IActionResult> GetRecibo(int contratoId, int pagoId)
    {
        var pago = await _pagos.GetByIdConContratoAsync(pagoId);
        if (pago is null || pago.ContratoId != contratoId)
            return NotFound(ApiResponse<string>.Fail("Pago no encontrado."));

        try
        {
            var config      = await BuildConfig();
            var contratoDto = MapContratoDto(pago.Contrato!);
            var pagoDto     = MapPagoDto(pago);
            var bytes       = _pdf.GenerarReciboPago(pagoDto, contratoDto, config);
            var periodo     = pago.Periodo.ToString("MMMMyyyy", new System.Globalization.CultureInfo("es-AR"));
            return File(bytes, "application/pdf", $"Recibo_{pago.Contrato!.Codigo}_{periodo}.pdf");
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse<string>.Fail($"Error al generar recibo: {ex.Message}"));
        }
    }

    private Task<PdfReportConfig> BuildConfig() =>
        BuildConfigFromContext(_context, _env);

    private static async Task<PdfReportConfig> BuildConfigFromContext(ApplicationDbContext ctx, IWebHostEnvironment env)
    {
        var empresa = await ctx.ConfiguracionEmpresa.FirstOrDefaultAsync();
        var partes = new List<string>();
        if (!string.IsNullOrWhiteSpace(empresa?.Cuit))     partes.Add($"CUIT: {empresa.Cuit}");
        if (!string.IsNullOrWhiteSpace(empresa?.Telefono)) partes.Add($"Tel: {empresa.Telefono}");
        if (!string.IsNullOrWhiteSpace(empresa?.Email))    partes.Add(empresa.Email);
        if (!string.IsNullOrWhiteSpace(empresa?.Ciudad))   partes.Add(empresa.Ciudad);

        byte[]? logoBytes = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(empresa?.LogoUrl))
            {
                var fileName = Path.GetFileName(empresa.LogoUrl.TrimEnd('/'));
                var logoPath = Path.Combine(env.ContentRootPath, "Logos", fileName);
                if (System.IO.File.Exists(logoPath))
                    logoBytes = await System.IO.File.ReadAllBytesAsync(logoPath);
            }
        }
        catch { }

        return new PdfReportConfig
        {
            Titulo          = "Recibo de Pago",
            NombreEmpresa   = empresa?.NombreComercial ?? "GestionInmobiliaria",
            Slogan          = empresa?.Slogan,
            InfoEmpresa     = partes.Count > 0 ? string.Join("  |  ", partes) : null,
            LogoBytes       = logoBytes,
            FechaGeneracion = DateTime.Now,
        };
    }

    private static PagoListDto MapToListDto(Pago p) => new()
    {
        Id                 = p.Id,
        ContratoId         = p.ContratoId,
        ContratoCodigo     = p.Contrato.Codigo,
        ContratoEstado     = (int)p.Contrato.Estado,
        PropiedadDireccion = p.Contrato.Propiedad.Direccion,
        LocatarioNombre    = p.Contrato.LocatarioNombre,
        LocatarioApellido  = p.Contrato.LocatarioApellido,
        LocadorNombre      = p.Contrato.LocadorNombre,
        LocadorApellido    = p.Contrato.LocadorApellido,
        LocadorEmail       = p.Contrato.LocadorEmail,
        NumeroCuota        = p.NumeroCuota,
        Periodo            = p.Periodo,
        MontoEsperado      = p.MontoEsperado,
        MontoPagado        = p.MontoPagado,
        FechaPago          = p.FechaPago,
        Estado             = p.Estado.ToString(),
        Observaciones      = p.Observaciones,
        Detalles           = p.Detalles.Where(d => d.Activo).Select(d => new PagoDetalleDto
        {
            Id                     = d.Id,
            Medio                  = d.Medio.ToString(),
            Monto                  = d.Monto,
            Referencia             = d.Referencia,
            ChequeBanco            = d.ChequeBanco,
            ChequeNumero           = d.ChequeNumero,
            ChequeFechaVencimiento = d.ChequeFechaVencimiento,
        }).ToList(),
        FechaCreacion      = p.FechaCreacion,
        FechaActualizacion = p.FechaActualizacion,
        MontoPunitorioCobrado = p.MontoPunitorioCobrado,
        DiasAtrasoPunitorioCobrado = p.DiasAtrasoPunitorioCobrado,
        FechaVencimientoPunitorioCobrado = p.FechaVencimientoPunitorioCobrado,
        DetallePunitorioCobrado = p.DetallePunitorioCobrado,
    };

    private static PagoDto MapPagoDto(Pago p) => new()
    {
        Id                 = p.Id,
        ContratoId         = p.ContratoId,
        NumeroCuota        = p.NumeroCuota,
        Periodo            = p.Periodo,
        MontoEsperado      = p.MontoEsperado,
        MontoPagado        = p.MontoPagado,
        FechaPago          = p.FechaPago,
        Estado             = p.Estado.ToString(),
        Observaciones      = p.Observaciones,
        Detalles           = p.Detalles.Where(d => d.Activo).Select(d => new PagoDetalleDto
        {
            Id                     = d.Id,
            Medio                  = d.Medio.ToString(),
            Monto                  = d.Monto,
            Referencia             = d.Referencia,
            ChequeBanco            = d.ChequeBanco,
            ChequeNumero           = d.ChequeNumero,
            ChequeFechaVencimiento = d.ChequeFechaVencimiento,
        }).ToList(),
        FechaCreacion      = p.FechaCreacion,
        FechaActualizacion = p.FechaActualizacion,
        MontoPunitorioCobrado = p.MontoPunitorioCobrado,
        DiasAtrasoPunitorioCobrado = p.DiasAtrasoPunitorioCobrado,
        FechaVencimientoPunitorioCobrado = p.FechaVencimientoPunitorioCobrado,
        DetallePunitorioCobrado = p.DetallePunitorioCobrado,
    };

    private static ContratoDto MapContratoDto(Contrato c) => new()
    {
        Id                  = c.Id,
        Codigo              = c.Codigo,
        Tipo                = c.Tipo.ToString(),
        Estado              = c.Estado.ToString(),
        PropiedadId         = c.PropiedadId,
        PropiedadDireccion  = c.Propiedad.Direccion,
        PropiedadCodigo     = c.Propiedad.Codigo,
        LocadorNombre       = c.LocadorNombre,
        LocadorApellido     = c.LocadorApellido,
        LocadorDni          = c.LocadorDni,
        LocadorEmail        = c.LocadorEmail,
        LocatarioNombre     = c.LocatarioNombre,
        LocatarioApellido   = c.LocatarioApellido,
        LocatarioDni        = c.LocatarioDni,
        MontoBase           = c.MontoBase,
        Moneda              = c.Moneda.ToString(),
        FechaInicio         = c.FechaInicio,
        FechaFin            = c.FechaFin,
    };
}
