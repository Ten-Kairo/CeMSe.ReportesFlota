using System.Globalization;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Dominio.Conversion;

/// <summary>Convierte fechas que los reportes entregan como texto y aplica los redondeos acordados.</summary>
public static class ConvertidorFechaHora
{
    public const string FormatoReportes = "dd/MM/yyyy HH:mm:ss";

    public static bool IntentarLeer(string? texto, out DateTime fechaHora)
    {
        fechaHora = default;
        return !string.IsNullOrWhiteSpace(texto)
            && DateTime.TryParseExact(texto.Trim(), FormatoReportes, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out fechaHora);
    }

    /// <summary>Redondea al minuto más cercano; 30 segundos o más redondean hacia arriba (V-03, I-03).</summary>
    public static DateTime RedondearAlMinuto(DateTime fechaHora) => TruncarAlMinuto(fechaHora.AddSeconds(30));

    /// <summary>
    /// Redondea al minuto más cercano, pero si eso cae en el turno siguiente,
    /// se queda en el último minuto del turno (I-03, I-D12). Solo aplica a Incidencias.
    /// </summary>
    public static DateTime RedondearAlMinutoDentroDelTurno(DateTime fechaHora)
    {
        var redondeada = RedondearAlMinuto(fechaHora);
        if (Turno.DeMomento(redondeada) == Turno.DeMomento(fechaHora))
        {
            return redondeada;
        }
        else
        {
            return TruncarAlMinuto(fechaHora);
        }
    }

    public static DateTime TruncarAlMinuto(DateTime fechaHora) =>
        new(fechaHora.Ticks - (fechaHora.Ticks % TimeSpan.TicksPerMinute), fechaHora.Kind);
}
