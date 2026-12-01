using GestionInmobiliaria.Dominio.Entidades;

namespace GestionInmobiliaria.Aplicacion.Services;

public interface IPagoCobroService
{
    /// <summary>
    /// Todo lo que debe pasar la PRIMERA vez que un Pago queda Pagado, sin importar quién lo cobró —
    /// un empleado a mano (PagosController) o Mercado Pago solo (WebhooksController): generar la
    /// Liquidacion al propietario si corresponde, y mandar el recibo por email/WhatsApp a propietario
    /// e inquilino. <paramref name="pago"/> debe tener Contrato incluido (Include). Se llama DESPUÉS
    /// de guardar el Pago (UpdateWithDetallesAsync) — no persiste el Pago en sí.
    /// </summary>
    Task PosCobroAsync(Pago pago, IEnumerable<PagoDetalle> detalles, string? userId, string? userName);
}
