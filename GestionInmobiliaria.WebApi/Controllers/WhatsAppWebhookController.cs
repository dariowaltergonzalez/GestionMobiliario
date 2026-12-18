using System.Globalization;
using GestionInmobiliaria.Aplicacion.Services;
using GestionInmobiliaria.Dominio.Common;
using GestionInmobiliaria.Dominio.Entidades;
using static GestionInmobiliaria.Dominio.Common.TelefonoNormalizer;
using GestionInmobiliaria.Dominio.Interfaces;
using GestionInmobiliaria.Infraestructura.Persistencia;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Twilio.AspNet.Common;
using Twilio.AspNet.Core;
using Twilio.TwiML;

namespace GestionInmobiliaria.WebApi.Controllers;

/// <summary>
/// Recibe los mensajes entrantes de WhatsApp (configurado en Twilio como el webhook de "cuando
/// llega un mensaje"). Dos casos:
/// 1) El número coincide con el TelefonoWhatsApp de un Inquilino/Propietario registrado (con el
///    Portal ya generado) y manda su clave de 6 dígitos → le contesta con el link de su Portal.
///    Ver docs/logica-negocio.md, PORTAL DE AUTOSERVICIO → "Pedir el link por WhatsApp".
/// 2) Cualquier otro caso: búsqueda pública de propiedades (no requiere estar registrado) — mismos
///    datos que el portal público. Ver docs/logica-negocio.md, NOTIFICACIONES → "WhatsApp — bot de
///    propiedades".
///
/// Twilio no manda el header X-Tenant que usa el resto del sistema (no hay HttpContext de un usuario
/// logueado). Para el caso 1 (persona identificada), el tenant se resuelve con
/// <see cref="ContactoWhatsApp"/> (el último tenant que le escribió a ese número) y, si no hay
/// pista, recorriendo todos los tenants activos — ver docs/logica-negocio.md, NOTIFICACIONES →
/// "WhatsApp — multi-tenant". Para el caso 2 (búsqueda anónima) sigue sin haber forma de saber de
/// qué inmobiliaria es un visitante desconocido — el tenant es fijo por configuración
/// (WhatsApp:TenantIdBot) hasta que cada tenant tenga su propio número de WhatsApp Business.
/// </summary>
[ApiController]
[Route("api/whatsapp")]
[AllowAnonymous]
public class WhatsAppWebhookController : TwilioController
{
    private readonly IPropiedadesBotService _bot;
    private readonly IPropiedadRepository _propiedades;
    private readonly ApplicationDbContext _context;
    private readonly IPunitorioService _punitorio;
    private readonly IConfiguration _config;
    private readonly ILogger<WhatsAppWebhookController> _logger;

    public WhatsAppWebhookController(
        IPropiedadesBotService bot, IPropiedadRepository propiedades, ApplicationDbContext context,
        IPunitorioService punitorio, IConfiguration config, ILogger<WhatsAppWebhookController> logger)
    {
        _bot = bot;
        _propiedades = propiedades;
        _context = context;
        _punitorio = punitorio;
        _config = config;
        _logger = logger;
    }

    [HttpPost("webhook")]
    public async Task<IActionResult> Webhook([FromForm] SmsRequest request)
    {
        var respuesta = new MessagingResponse();
        var texto = await ArmarRespuestaAsync(request.Body ?? "", request.From ?? "");
        respuesta.Message(texto);
        return TwiML(respuesta);
    }

    private async Task<string> ArmarRespuestaAsync(string mensaje, string from)
    {
        if (string.IsNullOrWhiteSpace(mensaje))
            return MensajeAyuda;

        var telefono = UltimosDigitos(from);
        var encontrado = telefono.Length == 8 ? await BuscarPorTelefonoAsync(telefono) : null;
        var persona = encontrado?.Persona;

        // Si el número es conocido y el mensaje ES la clave, resolvemos directo — ni hace falta
        // gastar en la llamada a la IA para esto.
        if (persona is not null)
        {
            var digitos = SoloDigitos(mensaje);
            if (!string.IsNullOrEmpty(persona.ClavePortal) && digitos == persona.ClavePortal)
            {
                await persona.ResetearIntentosAsync();
                return await persona.ArmarResumenCuentaAsync();
            }
        }

        ConsultaPropiedades consulta;
        try
        {
            consulta = await _bot.InterpretarAsync(mensaje);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WhatsAppWebhookController: error interpretando el mensaje.");
            return MensajeAyuda;
        }

        // Un número conocido también puede escribir preguntando por otra propiedad — en ese caso no
        // lo tratamos como un pedido de su cuenta, sigue el flujo normal de búsqueda de más abajo.
        if (persona is not null && !consulta.EsBusquedaPropiedades)
        {
            var digitos = SoloDigitos(mensaje);
            var maxIntentos = _config.GetValue<int?>("WhatsApp:MaxIntentosClavePortal") ?? 3;

            // Solo cuenta como intento fallido si el mensaje PARECE una clave (6 dígitos) — si no,
            // es cualquier otra cosa, no hay por qué gastar un intento.
            if (digitos.Length != 6)
                return "Hola, si querés el link de tu cuenta, mandame tu clave de 6 dígitos que te dio tu inmobiliaria.";

            if (persona.IntentosFallidos >= maxIntentos)
                return "Por seguridad, pedile el link directo a tu inmobiliaria.";

            await persona.IncrementarIntentosAsync();
            return "Esa clave no es correcta. Probá de nuevo o pedile el link a tu inmobiliaria.";
        }

        if (!consulta.EsBusquedaPropiedades)
            return MensajeAyuda;

        // Recién acá hace falta el tenant fijo: la búsqueda pública de propiedades es anónima, no
        // hay forma de identificar de qué inmobiliaria es un visitante desconocido (ver comentario
        // de la clase). El caso 1 (persona identificada) de arriba nunca depende de esta config.
        var tenantIdBot = _config.GetValue<int>("WhatsApp:TenantIdBot");
        if (tenantIdBot <= 0)
        {
            _logger.LogWarning("WhatsAppWebhookController: falta configurar WhatsApp:TenantIdBot.");
            return MensajeAyuda;
        }

        Enum.TryParse<TipoOperacion>(consulta.Operacion, ignoreCase: true, out var operacion);
        Enum.TryParse<TipoPropiedad>(consulta.Tipo, ignoreCase: true, out var tipo);

        var resultados = await _propiedades.BuscarBotAsync(
            tenantIdBot,
            consulta.Barrio,
            consulta.Ciudad,
            string.IsNullOrWhiteSpace(consulta.Operacion) ? null : operacion,
            string.IsNullOrWhiteSpace(consulta.Tipo) ? null : tipo,
            consulta.DormitoriosMinimo,
            consulta.Cochera,
            consulta.Pileta,
            consulta.Mascotas);

        var lista = resultados.ToList();
        if (lista.Count == 0)
            return "No encontramos propiedades disponibles con esas características por ahora. ¿Querés que probemos con otro barrio o menos filtros?";

        var items = lista.Select(FormatearPropiedad);
        return $"Encontramos {lista.Count} propiedad(es) disponible(s):\n\n{string.Join("\n\n", items)}";
    }

    // Resuelve en qué tenant está la persona dueña de este número, sin asumir un tenant fijo — ver
    // comentario de la clase y docs/logica-negocio.md, NOTIFICACIONES → "WhatsApp — multi-tenant".
    private async Task<(int TenantId, PersonaPortalBot Persona)?> BuscarPorTelefonoAsync(string telefono)
    {
        // Prueba primero el tenant que le escribió más recientemente a este número — más rápido, y
        // alcanza siempre en el caso real (un número de verdad pertenece a un solo tenant).
        var tenantSugerido = await _context.ContactosWhatsApp
            .Where(c => c.TelefonoUltimosDigitos == telefono)
            .Select(c => (int?)c.TenantId)
            .FirstOrDefaultAsync();

        if (tenantSugerido is int sugerido)
        {
            var personaSugerida = await BuscarEnTenantAsync(sugerido, telefono);
            if (personaSugerida is not null) return (sugerido, personaSugerida);
        }

        // Sin pista, o la pista no encontró a nadie: recorre todos los tenants activos. En
        // producción real esto solo importa la primera vez que escribe alguien de quien todavía no
        // se registró ningún contacto saliente (ver ContactoWhatsApp).
        var tenants = await _context.Tenants.Where(t => t.Activo).Select(t => t.Id).ToListAsync();
        foreach (var tenantId in tenants)
        {
            if (tenantId == tenantSugerido) continue;
            var persona = await BuscarEnTenantAsync(tenantId, telefono);
            if (persona is not null) return (tenantId, persona);
        }

        return null;
    }

    private async Task<PersonaPortalBot?> BuscarEnTenantAsync(int tenantId, string telefono)
    {
        var inquilinos = await _context.Inquilinos.IgnoreQueryFilters()
            .Where(i => i.TenantId == tenantId && i.Activo && i.TokenPortal != null && i.TelefonoWhatsApp != null)
            .ToListAsync();
        var inquilino = inquilinos.FirstOrDefault(i => Coincide(i.TelefonoWhatsApp!, telefono));
        if (inquilino is not null)
        {
            var linkInquilino = $"{FrontendBaseUrl()}/portal/inquilino/{inquilino.TokenPortal}";
            return new PersonaPortalBot(
                inquilino.ClavePortal,
                inquilino.IntentosFallidosClavePortal,
                linkInquilino,
                async () => { inquilino.IntentosFallidosClavePortal = 0; inquilino.FechaActualizacion = DateTime.UtcNow; await _context.SaveChangesAsync(); },
                async () => { inquilino.IntentosFallidosClavePortal++; inquilino.FechaActualizacion = DateTime.UtcNow; await _context.SaveChangesAsync(); },
                async () => await ArmarResumenInquilinoAsync(tenantId, inquilino.Id, linkInquilino));
        }

        var propietarios = await _context.Propietarios.IgnoreQueryFilters()
            .Where(p => p.TenantId == tenantId && p.Activo && p.TokenPortal != null && p.TelefonoWhatsApp != null)
            .ToListAsync();
        var propietario = propietarios.FirstOrDefault(p => Coincide(p.TelefonoWhatsApp!, telefono));
        if (propietario is not null)
        {
            var linkPropietario = $"{FrontendBaseUrl()}/portal/propietario/{propietario.TokenPortal}";
            return new PersonaPortalBot(
                propietario.ClavePortal,
                propietario.IntentosFallidosClavePortal,
                linkPropietario,
                async () => { propietario.IntentosFallidosClavePortal = 0; propietario.FechaActualizacion = DateTime.UtcNow; await _context.SaveChangesAsync(); },
                async () => { propietario.IntentosFallidosClavePortal++; propietario.FechaActualizacion = DateTime.UtcNow; await _context.SaveChangesAsync(); },
                () => Task.FromResult($"¡Listo! Este es el link para ver tu cuenta: {linkPropietario}"));
        }

        return null;
    }

    // Arma la respuesta que recibe el inquilino al mandar su clave correcta — a diferencia de antes
    // (que solo mandaba el link), ahora resuelve la deuda directo acá, sin que haga falta un segundo
    // mensaje: cada mensaje de WhatsApp es independiente, no hay "conversación" que recordar entre
    // uno y otro (ver docs/logica-negocio.md, PORTAL DE AUTOSERVICIO → "Pedir el link por WhatsApp").
    private async Task<string> ArmarResumenInquilinoAsync(int tenantId, int inquilinoId, string link)
    {
        var contrato = await _context.Contratos.IgnoreQueryFilters()
            .Where(c => c.TenantId == tenantId && c.Activo && c.InquilinoRefId == inquilinoId && c.Estado == EstadoContrato.Vigente)
            .OrderByDescending(c => c.FechaInicio)
            .FirstOrDefaultAsync();
        if (contrato is null)
            return $"No tenés un contrato vigente en este momento. Tu link: {link}";

        var proxima = await _context.Pagos.IgnoreQueryFilters()
            .Where(p => p.TenantId == tenantId && p.Activo && p.ContratoId == contrato.Id &&
                        (p.Estado == EstadoPago.Pendiente || p.Estado == EstadoPago.Atrasado))
            .OrderBy(p => p.Periodo)
            .FirstOrDefaultAsync();
        if (proxima is null)
            return $"Estás al día con tus pagos. Tu link: {link}";

        proxima.Contrato = contrato; // IPunitorioService lo necesita cargado, evita otra consulta
        var punitorio = await _punitorio.CalcularAsync(proxima);
        var mes = proxima.Periodo.ToString("MMMM yyyy", new CultureInfo("es-AR"));

        if (punitorio.DiasAtraso > 0)
        {
            var total = FormatMoneda(proxima.MontoEsperado + punitorio.Monto, contrato.Moneda);
            var interes = FormatMoneda(punitorio.Monto, contrato.Moneda);
            return $"Debés {total} de la cuota de {mes} (vencida hace {punitorio.DiasAtraso} días, incluye {interes} de interés). Para ver el detalle o pagar: {link}";
        }

        var montoCuota = FormatMoneda(proxima.MontoEsperado, contrato.Moneda);
        var vencimiento = VencimientoCalculator.Calcular(proxima.Periodo, contrato.DiaVencimientoPago, contrato.FechaInicio);
        var fechaTexto = vencimiento.HasValue ? $", vence el {vencimiento.Value:dd/MM}" : "";
        return $"Tu próxima cuota es de {montoCuota} ({mes}){fechaTexto}. Para ver el detalle o pagar: {link}";
    }

    private static string FormatMoneda(decimal monto, Moneda moneda) =>
        moneda == Moneda.USD ? $"U$S {monto:N0}" : $"$ {monto:N0}";

    private string FrontendBaseUrl() => (_config["Frontend:BaseUrl"] ?? "").TrimEnd('/');

    private record PersonaPortalBot(
        string? ClavePortal, int IntentosFallidos, string LinkPortal,
        Func<Task> ResetearIntentosAsync, Func<Task> IncrementarIntentosAsync,
        Func<Task<string>> ArmarResumenCuentaAsync);

    private static string FormatearPropiedad(Propiedad p)
    {
        var precio = p.Operacion == TipoOperacion.Venta
            ? (p.PrecioVenta.HasValue ? $"U$S {p.PrecioVenta:N0}" : "consultar precio")
            : (p.PrecioAlquiler.HasValue ? $"$ {p.PrecioAlquiler:N0}" : "consultar precio");

        var extras = new List<string>();
        if (p.Cochera) extras.Add("cochera");
        if (p.TienePiscina) extras.Add("pileta");
        if (p.AceptaMascotas) extras.Add("acepta mascotas");
        var extrasTexto = extras.Count > 0 ? $" ({string.Join(", ", extras)})" : "";

        var dormitorios = p.Dormitorios.HasValue ? $"{p.Dormitorios} dorm." : "";

        return $"📍 {p.Direccion}{(string.IsNullOrWhiteSpace(p.Barrio) ? "" : $", {p.Barrio}")}\n{p.Tipo} · {dormitorios} · {precio}{extrasTexto}";
    }

    private const string MensajeAyuda =
        "¡Hola! Puedo ayudarte a buscar propiedades disponibles. Contame qué buscás, por ejemplo: " +
        "\"casas en alquiler en Villa Mercedes con cochera\" o \"departamentos en venta de 2 dormitorios\".";
}
