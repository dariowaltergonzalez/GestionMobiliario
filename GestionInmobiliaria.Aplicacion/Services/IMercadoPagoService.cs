namespace GestionInmobiliaria.Aplicacion.Services;

public record MercadoPagoPreferenciaResultado(string? InitPoint, string? Error);

public record MercadoPagoPagoInfo(string Status, decimal TransactionAmount, string? ExternalReference, DateTime? FechaAprobacion);

public interface IMercadoPagoService
{
    /// <summary>
    /// Crea una preferencia de Checkout Pro para cobrar una cuota. <paramref name="accessToken"/> es
    /// el de la inmobiliaria (tenant), nunca el nuestro — la plata entra directo a su cuenta de
    /// Mercado Pago. <paramref name="notificationUrl"/> ya debe incluir el tenantId como query param
    /// (ver WebhooksController, no hay otra forma de saber qué tenant generó el pago cuando llega el
    /// aviso). Devuelve el link de checkout (init_point) al que hay que redirigir al inquilino.
    /// </summary>
    Task<MercadoPagoPreferenciaResultado> CrearPreferenciaAsync(
        string accessToken, string externalReference, string titulo, decimal monto, string moneda,
        string notificationUrl, string successUrl, string pendingUrl, string failureUrl);

    /// <summary>
    /// Consulta el estado real de un pago directo en la API de Mercado Pago — nunca se confía en el
    /// cuerpo que manda el webhook, solo en esto (ver docs/logica-negocio.md, sección PAGOS).
    /// </summary>
    Task<MercadoPagoPagoInfo?> ObtenerPagoAsync(string accessToken, long paymentId);
}
