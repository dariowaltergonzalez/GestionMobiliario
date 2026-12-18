namespace GestionInmobiliaria.Dominio.Common;

/// <summary>
/// Compara/normaliza números de teléfono tolerando diferencias de código de país o el 0/9 inicial
/// entre cómo se carga un teléfono a mano y cómo lo manda Twilio — alcanza con que coincidan los
/// últimos 8 dígitos para no confundir dos números reales. Antes vivía duplicado inline en
/// WhatsAppWebhookController; ahora también lo usa NotificacionService para la tabla
/// ContactoWhatsApp (ver docs/logica-negocio.md, NOTIFICACIONES → "WhatsApp — multi-tenant").
/// </summary>
public static class TelefonoNormalizer
{
    public static string SoloDigitos(string telefono) => new(telefono.Where(char.IsDigit).ToArray());

    public static string UltimosDigitos(string telefono, int cantidad = 8)
    {
        var digitos = SoloDigitos(telefono);
        return digitos.Length <= cantidad ? digitos : digitos[^cantidad..];
    }

    public static bool Coincide(string guardado, string entrante)
    {
        var g = UltimosDigitos(guardado);
        var e = UltimosDigitos(entrante);
        return g.Length == 8 && e.Length == 8 && g == e;
    }
}
