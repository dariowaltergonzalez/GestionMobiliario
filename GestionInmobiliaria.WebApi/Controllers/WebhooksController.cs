using GestionInmobiliaria.Aplicacion.Services;
using GestionInmobiliaria.Dominio.Entidades;
using GestionInmobiliaria.Dominio.Interfaces;
using GestionInmobiliaria.Infraestructura.Persistencia;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionInmobiliaria.WebApi.Controllers;

/// <summary>
/// Avisos de servicios externos. A propósito sin [Authorize] — Mercado Pago no manda un JWT nuestro,
/// manda su propio aviso a una URL pública (mismo motivo que PortalController no tiene [Authorize]:
/// no hay sesión de usuario posible acá, ver docs/logica-negocio.md sección PAGOS).
/// </summary>
[ApiController]
[Route("api/webhooks")]
public class WebhooksController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IMercadoPagoService _mercadoPago;
    private readonly IPagoRepository _pagos;
    private readonly IPagoCobroService _pagoCobro;
    private readonly ILogger<WebhooksController> _logger;

    public WebhooksController(
        ApplicationDbContext context, IMercadoPagoService mercadoPago, IPagoRepository pagos,
        IPagoCobroService pagoCobro, ILogger<WebhooksController> logger)
    {
        _context = context;
        _mercadoPago = mercadoPago;
        _pagos = pagos;
        _pagoCobro = pagoCobro;
        _logger = logger;
    }

    [HttpPost("mercadopago")]
    public async Task<IActionResult> MercadoPago([FromQuery] int tenantId)
    {
        // Siempre 200 — si le devolvemos un error, Mercado Pago reintenta el mismo aviso sin límite.
        // Cualquier cosa que no se pueda procesar simplemente se ignora (se loguea si es un caso raro).
        var paymentId = await ExtraerPaymentIdAsync();
        if (paymentId is null) return Ok();

        var empresa = await _context.ConfiguracionEmpresa.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId);
        if (string.IsNullOrWhiteSpace(empresa?.MercadoPagoAccessToken))
        {
            _logger.LogWarning("Webhook Mercado Pago: tenant {TenantId} sin Access Token configurado.", tenantId);
            return Ok();
        }

        // Nunca se confía en el cuerpo/query del aviso — se vuelve a pedir el pago REAL a la API de
        // Mercado Pago con el token de este tenant (ver docs/logica-negocio.md, sección PAGOS).
        var info = await _mercadoPago.ObtenerPagoAsync(empresa.MercadoPagoAccessToken, paymentId.Value);
        if (info is null || info.Status != "approved") return Ok();

        if (!int.TryParse(info.ExternalReference, out var pagoId)) return Ok();

        var pago = await _context.Pagos.IgnoreQueryFilters()
            .Include(p => p.Contrato).ThenInclude(c => c.Propiedad)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Id == pagoId);
        if (pago is null) return Ok();

        // Idempotencia — Mercado Pago puede reenviar el mismo aviso más de una vez.
        if (pago.Estado == EstadoPago.Pagado) return Ok();

        pago.Estado = EstadoPago.Pagado;
        pago.FechaPago = info.FechaAprobacion ?? DateTime.UtcNow;
        pago.MontoPagado = info.TransactionAmount;
        pago.Observaciones = string.IsNullOrWhiteSpace(pago.Observaciones)
            ? "Pagado por el inquilino vía Mercado Pago."
            : $"{pago.Observaciones}\nPagado por el inquilino vía Mercado Pago.";

        var detalle = new PagoDetalle
        {
            Medio = MedioPago.MercadoPago,
            Monto = info.TransactionAmount,
            Referencia = $"MP-{paymentId}",
            Activo = true,
        };

        var actualizado = await _pagos.UpdateWithDetallesAsync(pago, [detalle]);
        await _pagoCobro.PosCobroAsync(actualizado, [detalle], null, "Mercado Pago (automático)");

        _logger.LogInformation(
            "Webhook Mercado Pago: cuota {PagoId} del contrato {Contrato} marcada Pagado automáticamente (payment {PaymentId}).",
            pagoId, pago.Contrato.Codigo, paymentId);

        return Ok();
    }

    private async Task<long?> ExtraerPaymentIdAsync()
    {
        // Mercado Pago manda el id de dos formas según la versión del webhook: como query param
        // ("data.id" o, en avisos viejos tipo IPN, "id"), o solo dentro del body JSON.
        var desdeQuery = Request.Query["data.id"].FirstOrDefault() ?? Request.Query["id"].FirstOrDefault();
        if (long.TryParse(desdeQuery, out var id)) return id;

        try
        {
            using var reader = new StreamReader(Request.Body);
            var raw = await reader.ReadToEndAsync();
            if (string.IsNullOrWhiteSpace(raw)) return null;

            using var doc = System.Text.Json.JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("data", out var dataEl) &&
                dataEl.TryGetProperty("id", out var idEl) &&
                long.TryParse(idEl.ToString(), out var idDesdeBody))
                return idDesdeBody;
        }
        catch { }

        return null;
    }
}
