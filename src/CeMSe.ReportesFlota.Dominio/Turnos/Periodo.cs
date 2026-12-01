using System.Globalization;

namespace CeMSe.ReportesFlota.Dominio.Turnos;

/// <summary>
/// Lo que cubre un reporte procesado: un turno, o el bloque del domingo (tres turnos en un solo archivo).
/// </summary>
public interface IPeriodo
{
    DateTime Inicio { get; }

    /// <summary>Primer instante que ya no pertenece al periodo.</summary>
    DateTime FinExclusivo { get; }

    /// <summary>Turnos que cubre, en orden.</summary>
    IReadOnlyList<Turno> Turnos { get; }

    bool Contiene(DateTime momento);

    /// <summary>Base del nombre de los archivos de salida, sin el proceso (por ejemplo "T1 2026-10-13 0700").</summary>
    string NombreBase { get; }
}

/// <summary>
/// Excepción del domingo (CA-02): no hay personal en el T1 ni en el T2, así que quien entra el domingo a las 23:00
/// puede procesar con un solo reporte desde el sábado 23:00 hasta el domingo 22:59:59: T3 del sábado, T1 y T2 del domingo.
/// </summary>
public sealed record BloqueDominical : IPeriodo
{
    public BloqueDominical(DateOnly domingo)
    {
        if (domingo.DayOfWeek != DayOfWeek.Sunday)
        {
            throw new ArgumentException("El bloque dominical se identifica por su domingo.", nameof(domingo));
        }

        Domingo = domingo;
        Turnos =
        [
            new Turno(domingo.AddDays(-1), Turno.Nocturno),
            new Turno(domingo, Turno.Matutino),
            new Turno(domingo, Turno.Vespertino),
        ];
    }

    public DateOnly Domingo { get; }

    public IReadOnlyList<Turno> Turnos { get; }

    public DateTime Inicio => Turnos[0].Inicio;

    public DateTime FinExclusivo => Turnos[^1].FinExclusivo;

    public bool Contiene(DateTime momento) => momento >= Inicio && momento < FinExclusivo;

    /// <summary>"T3-T2 2026-11-28 2300": del T3 del sábado al T2 del domingo, con la fecha y hora de inicio.</summary>
    public string NombreBase => $"T3-T2 {Inicio.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture)}";

    /// <summary>El bloque cuyo intervalo coincide exactamente con el del reporte (sábado 23:00:00 – domingo 22:59:59).</summary>
    public static BloqueDominical? DesdeIntervalo(DateTime comienzo, DateTime fin)
    {
        var domingo = DateOnly.FromDateTime(comienzo).AddDays(1);
        if (domingo.DayOfWeek != DayOfWeek.Sunday)
        {
            return null;
        }

        var bloque = new BloqueDominical(domingo);
        if (bloque.Inicio == comienzo && bloque.FinExclusivo.AddSeconds(-1) == fin)
        {
            return bloque;
        }
        else
        {
            return null;
        }
    }

    public override string ToString() =>
        $"T3 del sábado {Turnos[0].FechaOperativa:yyyy-MM-dd} a T2 del domingo {Domingo:yyyy-MM-dd}";
}
