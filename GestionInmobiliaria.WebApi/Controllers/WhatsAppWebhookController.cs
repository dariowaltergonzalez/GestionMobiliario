using System.Globalization;
using GestionInmobiliaria.Aplicacion.Services;
using GestionInmobiliaria.Dominio.Common;
using GestionInmobiliaria.Dominio.Entidades;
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
/// logueado), así que por ahora el tenant a consultar es fijo por configuración
/// (WhatsApp:TenantIdBot) — al pasar a producción real cada tenant tendría su propio número de
/// WhatsApp Business y ahí sí se podría resolver por el campo "To" del mensaje.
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

        var tenantId = _config.GetValue<int>("WhatsApp:TenantIdBot");
        if (tenantId <= 0)
        {
            _logger.LogWarning("WhatsAppWebhookController: falta configurar WhatsApp:TenantIdBot.");
            return MensajeAyuda;
        }

        var telefono = SoloDigitos(from);
        var persona = telefono.Length >= 8 ? await BuscarPorTelefonoAsync(tenantId, telefono) : null;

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

        Enum.TryParse<TipoOperacion>(consulta.Operacion, ignoreCase: true, out var operacion);
        Enum.TryParse<TipoPropiedad>(consulta.Tipo, ignoreCase: true, out var tipo);

        var resultados = await _propiedades.BuscarBotAsync(
            tenantId,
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

    private async Task<PersonaPortalBot?> BuscarPorTelefonoAsync(int tenantId, string telefono)
    {
        var inquilinos = await _context.Inquilinos.IgnoreQueryFilters()
            .Where(i => i.TenantId == tenantId && i.Activo && i.TokenPortal != null && i.TelefonoWhatsApp != null)
            .ToListAsync();
        var inquilino = inquilinos.FirstOrDefault(i => CoincideTelefono(i.TelefonoWhatsApp!, telefono));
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
        var propietario = propietarios.FirstOrDefault(p => CoincideTelefono(p.TelefonoWhatsApp!, telefono));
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

    // Compara solo los últimos 8 dígitos — tolera diferencias de código de país o el 0/9 inicial
    // entre cómo se cargó el teléfono a mano y cómo lo manda Twilio, sin arriesgar falsos positivos
    // (8 dígitos de coincidencia exacta al final alcanza para no confundir dos números reales).
    private static bool CoincideTelefono(string guardado, string entrante)
    {
        var g = SoloDigitos(guardado);
        if (g.Length < 8 || entrante.Length < 8) return false;
        return g[^8..] == entrante[^8..];
    }

    private static string SoloDigitos(string s) => new(s.Where(char.IsDigit).ToArray());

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
