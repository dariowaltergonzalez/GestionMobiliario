using GestionInmobiliaria.Aplicacion.DTOs;
using GestionInmobiliaria.Dominio.Entidades;
using GestionInmobiliaria.Infraestructura.Persistencia;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionInmobiliaria.WebApi.Controllers;

[ApiController]
[Route("api/configuracion")]
[Authorize]
public class ConfiguracionEmpresaController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ConfiguracionEmpresaController(ApplicationDbContext context) => _context = context;

    // Bug real encontrado probando con un segundo tenant (2026-12-12): este endpoint agarraba
    // CUALQUIER fila de ConfiguracionEmpresa sin filtrar por tenant — nunca se notó porque hasta
    // ahora solo existía un tenant real con la config cargada. Si hay un tenant resuelto (JWT del
    // dashboard logueado, o X-Tenant), se filtra por ese. Si no (visitante anónimo de la landing
    // pública, que hoy no manda ningún tenant), se mantiene el comportamiento viejo — la landing
    // pública multi-tenant de verdad queda pendiente, es un tema más grande aparte.
    [HttpGet("publica")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublica()
    {
        var tenantId = HttpContext.Items["TenantId"] as int?;

        var config = tenantId.HasValue
            ? await _context.ConfiguracionEmpresa.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.TenantId == tenantId.Value)
            : await _context.ConfiguracionEmpresa.IgnoreQueryFilters().FirstOrDefaultAsync();

        var slug = config is not null
            ? await _context.Tenants
                .Where(t => t.Id == config.TenantId && t.Activo)
                .Select(t => t.Slug)
                .FirstOrDefaultAsync()
            : null;

        return Ok(ApiResponse<ConfiguracionPublicaDto>.Ok(new ConfiguracionPublicaDto
        {
            NombreComercial = config?.NombreComercial ?? "GestionInmobiliaria",
            Slogan = config?.Slogan,
            Telefono = config?.Telefono,
            WhatsApp = config?.WhatsApp,
            Email = config?.Email,
            SitioWeb = config?.SitioWeb,
            LogoUrl = config?.LogoUrl,
            Instagram = config?.Instagram,
            Facebook = config?.Facebook,
            Twitter = config?.Twitter,
            TenantSlug = slug,
        }));
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var config = await _context.ConfiguracionEmpresa.FirstOrDefaultAsync();
        if (config is null)
            return Ok(ApiResponse<ConfiguracionEmpresaDto>.Ok(new ConfiguracionEmpresaDto()));

        return Ok(ApiResponse<ConfiguracionEmpresaDto>.Ok(MapToDto(config)));
    }

    [HttpPut]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update([FromBody] UpdateConfiguracionEmpresaRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.NombreComercial))
            return BadRequest(ApiResponse<ConfiguracionEmpresaDto>.Fail("El nombre comercial es requerido."));

        var config = await _context.ConfiguracionEmpresa.FirstOrDefaultAsync();

        if (config is null)
        {
            config = new ConfiguracionEmpresa();
            _context.ConfiguracionEmpresa.Add(config);
        }

        config.NombreComercial = request.NombreComercial;
        config.RazonSocial = request.RazonSocial;
        config.Cuit = request.Cuit;
        config.CondicionFiscal = request.CondicionFiscal;
        config.LogoUrl = request.LogoUrl;
        config.Slogan = request.Slogan;
        config.Telefono = request.Telefono;
        config.WhatsApp = request.WhatsApp;
        config.Email = request.Email;
        config.SitioWeb = request.SitioWeb;
        config.Direccion = request.Direccion;
        config.Ciudad = request.Ciudad;
        config.Provincia = request.Provincia;
        config.CodigoPostal = request.CodigoPostal;
        config.Pais = request.Pais;
        config.Instagram = request.Instagram;
        config.Facebook = request.Facebook;
        config.Twitter = request.Twitter;

        config.EmailHabilitado = request.EmailHabilitado;
        config.EmailSmtpHost = request.EmailSmtpHost;
        config.EmailSmtpPuerto = request.EmailSmtpPuerto > 0 ? request.EmailSmtpPuerto : 587;
        config.EmailSmtpUsuario = request.EmailSmtpUsuario;
        if (!string.IsNullOrWhiteSpace(request.EmailSmtpPassword))
            config.EmailSmtpPassword = request.EmailSmtpPassword;
        config.EmailNombreRemitente = request.EmailNombreRemitente;

        config.EstrategiaAsignacionLeads = Enum.IsDefined(typeof(EstrategiaAsignacionLeads), request.EstrategiaAsignacionLeads)
            ? (EstrategiaAsignacionLeads)request.EstrategiaAsignacionLeads
            : EstrategiaAsignacionLeads.Manual;

        if (!string.IsNullOrWhiteSpace(request.MercadoPagoAccessToken))
            config.MercadoPagoAccessToken = request.MercadoPagoAccessToken.Trim();

        config.FechaActualizacion = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(ApiResponse<ConfiguracionEmpresaDto>.Ok(MapToDto(config), "Configuración actualizada correctamente."));
    }

    private static ConfiguracionEmpresaDto MapToDto(ConfiguracionEmpresa c) => new()
    {
        Id = c.Id,
        NombreComercial = c.NombreComercial,
        RazonSocial = c.RazonSocial,
        Cuit = c.Cuit,
        CondicionFiscal = c.CondicionFiscal,
        LogoUrl = c.LogoUrl,
        Slogan = c.Slogan,
        Telefono = c.Telefono,
        WhatsApp = c.WhatsApp,
        Email = c.Email,
        SitioWeb = c.SitioWeb,
        Direccion = c.Direccion,
        Ciudad = c.Ciudad,
        Provincia = c.Provincia,
        CodigoPostal = c.CodigoPostal,
        Pais = c.Pais,
        Instagram = c.Instagram,
        Facebook = c.Facebook,
        Twitter = c.Twitter,
        FechaActualizacion = c.FechaActualizacion,
        EmailHabilitado = c.EmailHabilitado,
        EmailSmtpHost = c.EmailSmtpHost,
        EmailSmtpPuerto = c.EmailSmtpPuerto,
        EmailSmtpUsuario = c.EmailSmtpUsuario,
        EmailNombreRemitente = c.EmailNombreRemitente,
        // Password no se devuelve — solo indicamos si está configurada
        EstrategiaAsignacionLeads = (int)c.EstrategiaAsignacionLeads,
        MercadoPagoConfigurado = !string.IsNullOrWhiteSpace(c.MercadoPagoAccessToken),
    };
}
