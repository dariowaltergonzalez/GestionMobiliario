namespace GestionInmobiliaria.Dominio.Common;

/// <summary>
/// Calcula la fecha de vencimiento real de una cuota a partir del período y el día de vencimiento
/// pactado en el contrato, clampeado al último día del mes si ese mes no tiene ese día (ej: 31 en
/// febrero). Antes vivía duplicado inline en RecordatorioVencimientoService; ahora también lo usa
/// el cálculo de Punitorios (ver docs/logica-negocio.md, sección PUNITORIOS).
///
/// Si se pasa <paramref name="fechaInicioContrato"/> y el vencimiento calculado cae antes de esa
/// fecha (pasa con la primera cuota cuando el contrato arranca después del día de vencimiento
/// pactado, ej. arranca el 15 con vencimiento el día 10), se corre al mes siguiente — nunca puede
/// haber un vencimiento (ni mora) antes de que el contrato exista.
/// </summary>
public static class VencimientoCalculator
{
    public static DateTime? Calcular(DateTime periodo, int? diaVencimientoPago, DateTime? fechaInicioContrato = null)
    {
        if (diaVencimientoPago is null) return null;

        var vencimiento = CalcularParaMes(periodo, diaVencimientoPago.Value);
        if (fechaInicioContrato is { } inicio && vencimiento < inicio.Date)
            vencimiento = CalcularParaMes(periodo.AddMonths(1), diaVencimientoPago.Value);

        return vencimiento;
    }

    private static DateTime CalcularParaMes(DateTime periodo, int diaVencimientoPago)
    {
        var diasEnMes = DateTime.DaysInMonth(periodo.Year, periodo.Month);
        var dia = Math.Min(diaVencimientoPago, diasEnMes);
        return new DateTime(periodo.Year, periodo.Month, dia, 0, 0, 0, DateTimeKind.Utc);
    }
}
