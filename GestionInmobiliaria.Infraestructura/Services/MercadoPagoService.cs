using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using GestionInmobiliaria.Aplicacion.Services;
using Microsoft.Extensions.Logging;

namespace GestionInmobiliaria.Infraestructura.Services;

/// <summary>
/// Cliente de la API de Mercado Pago (Checkout Pro). Modo "simple" — cada inmobiliaria pega su
/// propio Access Token en Configuración (ver ConfiguracionEmpresa.MercadoPagoAccessToken), no hay
/// OAuth ni cuenta "marketplace" nuestra. Mismo estilo que IndiceIclService: HttpClient nombrado
/// registrado en Program.cs, deserialización con records internos.
/// </summary>
public class MercadoPagoService : IMercadoPagoService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MercadoPagoService> _logger;

    public MercadoPagoService(IHttpClientFactory httpClientFactory, ILogger<MercadoPagoService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<MercadoPagoPreferenciaResultado> CrearPreferenciaAsync(
        string accessToken, string externalReference, string titulo, decimal monto, string moneda,
        string notificationUrl, string successUrl, string pendingUrl, string failureUrl)
    {
        var client = _httpClientFactory.CreateClient("MercadoPago");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        // auto_return (redirige solo al volver, sin que el comprador tenga que tocar "Volver al
        // sitio") exige que success sea una URL "real" — Mercado Pago rechaza la preferencia entera
        // si es localhost (probado: error "auto_return invalid. back_url.success must be defined").
        // En local simplemente no lo mandamos; en producción (dominio https real) sí.
        var esUrlLocal = successUrl.Contains("localhost") || successUrl.StartsWith("http://");
        var body = new PreferenciaRequest
        {
            Items = [new PreferenciaItem { Title = titulo, Quantity = 1, UnitPrice = monto, CurrencyId = moneda }],
            ExternalReference = externalReference,
            NotificationUrl = notificationUrl,
            BackUrls = new PreferenciaBackUrls { Success = successUrl, Pending = pendingUrl, Failure = failureUrl },
            AutoReturn = esUrlLocal ? null : "approved",
        };

        try
        {
            var respuesta = await client.PostAsJsonAsync("checkout/preferences", body);
            if (!respuesta.IsSuccessStatusCode)
            {
                var detalle = await respuesta.Content.ReadAsStringAsync();
                _logger.LogError("MercadoPago: error al crear preferencia ({Status}): {Detalle}", respuesta.StatusCode, detalle);
                return new MercadoPagoPreferenciaResultado(null, "Mercado Pago rechazó la solicitud. Probá de nuevo en unos minutos.");
            }

            var data = await respuesta.Content.ReadFromJsonAsync<PreferenciaResponse>();
            if (string.IsNullOrWhiteSpace(data?.InitPoint))
                return new MercadoPagoPreferenciaResultado(null, "Mercado Pago no devolvió un link de pago.");

            return new MercadoPagoPreferenciaResultado(data.InitPoint, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MercadoPago: excepción al crear preferencia.");
            return new MercadoPagoPreferenciaResultado(null, "No se pudo conectar con Mercado Pago.");
        }
    }

    public async Task<MercadoPagoPagoInfo?> ObtenerPagoAsync(string accessToken, long paymentId)
    {
        var client = _httpClientFactory.CreateClient("MercadoPago");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            var respuesta = await client.GetAsync($"v1/payments/{paymentId}");
            if (!respuesta.IsSuccessStatusCode)
            {
                _logger.LogError("MercadoPago: error al consultar el pago {PaymentId} ({Status}).", paymentId, respuesta.StatusCode);
                return null;
            }

            var data = await respuesta.Content.ReadFromJsonAsync<PagoResponse>();
            if (data is null) return null;

            return new MercadoPagoPagoInfo(data.Status ?? "", data.TransactionAmount, data.ExternalReference, data.DateApproved);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MercadoPago: excepción al consultar el pago {PaymentId}.", paymentId);
            return null;
        }
    }

    private class PreferenciaRequest
    {
        [JsonPropertyName("items")]
        public List<PreferenciaItem> Items { get; set; } = [];
        [JsonPropertyName("external_reference")]
        public string ExternalReference { get; set; } = "";
        [JsonPropertyName("notification_url")]
        public string NotificationUrl { get; set; } = "";
        [JsonPropertyName("back_urls")]
        public PreferenciaBackUrls BackUrls { get; set; } = new();
        [JsonPropertyName("auto_return")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AutoReturn { get; set; }
    }

    private class PreferenciaItem
    {
        [JsonPropertyName("title")]
        public string Title { get; set; } = "";
        [JsonPropertyName("quantity")]
        public int Quantity { get; set; }
        [JsonPropertyName("unit_price")]
        public decimal UnitPrice { get; set; }
        [JsonPropertyName("currency_id")]
        public string CurrencyId { get; set; } = "ARS";
    }

    private class PreferenciaBackUrls
    {
        [JsonPropertyName("success")]
        public string Success { get; set; } = "";
        [JsonPropertyName("pending")]
        public string Pending { get; set; } = "";
        [JsonPropertyName("failure")]
        public string Failure { get; set; } = "";
    }

    private class PreferenciaResponse
    {
        [JsonPropertyName("init_point")]
        public string? InitPoint { get; set; }
    }

    private class PagoResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }
        [JsonPropertyName("transaction_amount")]
        public decimal TransactionAmount { get; set; }
        [JsonPropertyName("external_reference")]
        public string? ExternalReference { get; set; }
        [JsonPropertyName("date_approved")]
        public DateTime? DateApproved { get; set; }
    }
}
