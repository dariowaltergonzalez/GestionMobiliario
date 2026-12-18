namespace GestionInmobiliaria.Dominio.Entidades;

/// <summary>
/// Recuerda el último tenant que le mandó un WhatsApp a un número dado — se actualiza cada vez que
/// NotificacionService manda un WhatsApp exitoso. El bot (WhatsAppWebhookController) lo usa como
/// pista para no tener que recorrer todos los tenants buscando quién escribió: prueba primero el
/// tenant sugerido acá, y solo si no encuentra nada cae al recorrido completo. Ver
/// docs/logica-negocio.md, NOTIFICACIONES → "WhatsApp — multi-tenant".
/// </summary>
public class ContactoWhatsApp : IAuditable
{
    public int Id { get; set; }

    // Últimos 8 dígitos (ver TelefonoNormalizer) — único por número: representa el tenant más
    // reciente en contactar a ese teléfono, no un historial completo.
    public string TelefonoUltimosDigitos { get; set; } = string.Empty;

    public int TenantId { get; set; }
    public DateTime FechaUltimoContacto { get; set; }
    public DateTime FechaCreacion { get; set; }
}
