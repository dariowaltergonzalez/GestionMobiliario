namespace GestionInmobiliaria.Aplicacion.DTOs;

public class ConfiguracionEmpresaDto
{
    public int Id { get; set; }
    public string NombreComercial { get; set; } = string.Empty;
    public string? RazonSocial { get; set; }
    public string? Cuit { get; set; }
    public string? CondicionFiscal { get; set; }
    public string? LogoUrl { get; set; }
    public string? Slogan { get; set; }
    public string? Telefono { get; set; }
    public string? WhatsApp { get; set; }
    public string? Email { get; set; }
    public string? SitioWeb { get; set; }
    public string? Direccion { get; set; }
    public string? Ciudad { get; set; }
    public string? Provincia { get; set; }
    public string? CodigoPostal { get; set; }
    public string? Pais { get; set; }
    public string? Instagram { get; set; }
    public string? Facebook { get; set; }
    public string? Twitter { get; set; }
    public DateTime FechaActualizacion { get; set; }

    // SMTP
    public bool EmailHabilitado { get; set; }
    public string? EmailSmtpHost { get; set; }
    public int EmailSmtpPuerto { get; set; }
    public string? EmailSmtpUsuario { get; set; }
    public string? EmailNombreRemitente { get; set; }
    // EmailSmtpPassword no se expone en el DTO de respuesta por seguridad

    // Reparto automático de Leads
    public int EstrategiaAsignacionLeads { get; set; } = 1;

    // Cobro online con Mercado Pago — el Access Token nunca se expone, solo si ya está cargado
    public bool MercadoPagoConfigurado { get; set; }
}

public class ConfiguracionPublicaDto
{
    public string NombreComercial { get; set; } = string.Empty;
    public string? Slogan { get; set; }
    public string? Telefono { get; set; }
    public string? WhatsApp { get; set; }
    public string? Email { get; set; }
    public string? SitioWeb { get; set; }
    public string? LogoUrl { get; set; }
    public string? Instagram { get; set; }
    public string? Facebook { get; set; }
    public string? Twitter { get; set; }
    public string? TenantSlug { get; set; }
}

public class UpdateConfiguracionEmpresaRequest
{
    public string NombreComercial { get; set; } = string.Empty;
    public string? RazonSocial { get; set; }
    public string? Cuit { get; set; }
    public string? CondicionFiscal { get; set; }
    public string? LogoUrl { get; set; }
    public string? Slogan { get; set; }
    public string? Telefono { get; set; }
    public string? WhatsApp { get; set; }
    public string? Email { get; set; }
    public string? SitioWeb { get; set; }
    public string? Direccion { get; set; }
    public string? Ciudad { get; set; }
    public string? Provincia { get; set; }
    public string? CodigoPostal { get; set; }
    public string? Pais { get; set; }
    public string? Instagram { get; set; }
    public string? Facebook { get; set; }
    public string? Twitter { get; set; }

    // SMTP
    public bool EmailHabilitado { get; set; }
    public string? EmailSmtpHost { get; set; }
    public int EmailSmtpPuerto { get; set; } = 587;
    public string? EmailSmtpUsuario { get; set; }
    public string? EmailSmtpPassword { get; set; }
    public string? EmailNombreRemitente { get; set; }

    public int EstrategiaAsignacionLeads { get; set; } = 1;

    // Vacío/null = no tocar el token ya guardado (mismo criterio que EmailSmtpPassword)
    public string? MercadoPagoAccessToken { get; set; }
}
