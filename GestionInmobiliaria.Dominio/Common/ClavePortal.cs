using System.Security.Cryptography;

namespace GestionInmobiliaria.Dominio.Common;

/// <summary>
/// PIN de 6 dígitos para pedir el link del Portal de autoservicio por WhatsApp (ver
/// WhatsAppWebhookController y docs/logica-negocio.md, sección PORTAL DE AUTOSERVICIO). Se genera
/// junto con TokenPortal — es una segunda capa simple sobre identificar a la persona solo por su
/// número de teléfono.
/// </summary>
public static class ClavePortal
{
    public static string Generar() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
}
