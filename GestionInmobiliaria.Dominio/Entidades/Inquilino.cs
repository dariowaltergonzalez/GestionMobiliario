namespace GestionInmobiliaria.Dominio.Entidades;

public class Inquilino : IAuditable, INotificable
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string? Dni { get; set; }
    public string? Cuit { get; set; }
    public string? Email { get; set; }
    public string? Telefono { get; set; }
    public string? Telefono2 { get; set; }
    public string? TelefonoWhatsApp { get; set; }
    public string? Direccion { get; set; }
    public string? Ocupacion { get; set; }
    public string? NombreGarante { get; set; }
    public string? TelefonoGarante { get; set; }
    public string? DniGarante { get; set; }
    public string? Notas { get; set; }
    public string? Notificaciones { get; set; }
    public string? NotificacionesWhatsApp { get; set; }

    // Token del portal de autoservicio (sin login) — formato "{TenantId}.{secreto}", ver
    // docs/logica-negocio.md sección PORTAL DE AUTOSERVICIO. Null hasta que se genera la primera vez.
    public string? TokenPortal { get; set; }

    // PIN de 6 dígitos para pedir el link del Portal por WhatsApp (ver WhatsAppWebhookController) —
    // se genera junto con TokenPortal, el empleado se lo pasa al inquilino la primera vez.
    public string? ClavePortal { get; set; }
    public int IntentosFallidosClavePortal { get; set; }

    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; }
    public DateTime FechaActualizacion { get; set; }
    public int TenantId { get; set; }

    public int? AgenteId { get; set; }
    public Agente? Agente { get; set; }
}
