namespace CeMSe.ReportesFlota.Dominio.Turnos;

/// <summary>
/// Turno de 8 horas de un día operativo.
/// T1 07:00–14:59:59, T2 15:00–22:59:59, T3 (noche) 23:00–06:59:59 del día siguiente.
/// La fecha operativa del turno de noche es el día en que empieza (D-T01).
/// </summary>
public sealed record Turno : IPeriodo
{
    public const int Matutino = 1;
    public const int Vespertino = 2;
    public const int Nocturno = 3;

    private static readonly TimeSpan Duracion = TimeSpan.FromHours(8);

    public Turno(DateOnly fechaOperativa, int numero)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numero, Matutino);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(numero, Nocturno);
        FechaOperativa = fechaOperativa;
        Numero = numero;
    }

    public DateOnly FechaOperativa { get; }

    public int Numero { get; }

    public DateTime Inicio => FechaOperativa.ToDateTime(HoraDeInicio(Numero));

    /// <summary>Primer instante que ya pertenece al turno siguiente.</summary>
    public DateTime FinExclusivo => Inicio + Duracion;

    /// <summary>Último segundo del turno, como aparece en los reportes (por ejemplo 14:59:59).</summary>
    public DateTime UltimoSegundo => FinExclusivo.AddSeconds(-1);

    /// <summary>Último minuto completo del turno (por ejemplo 14:59).</summary>
    public DateTime UltimoMinuto => FinExclusivo.AddMinutes(-1);

    public bool Contiene(DateTime momento) => momento >= Inicio && momento < FinExclusivo;

    IReadOnlyList<Turno> IPeriodo.Turnos => [this];

    public string NombreBase => $"T{Numero} {Inicio.ToString("yyyy-MM-dd HHmm", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>El turno inmediato anterior (el T3 del día anterior para un T1).</summary>
    public Turno Anterior() => DeMomento(Inicio.AddSeconds(-1));

    public static Turno DeMomento(DateTime momento)
    {
        var hora = TimeOnly.FromDateTime(momento);
        var fecha = DateOnly.FromDateTime(momento);

        if (hora >= HoraDeInicio(Matutino) && hora < HoraDeInicio(Vespertino))
        {
            return new Turno(fecha, Matutino);
        }

        if (hora >= HoraDeInicio(Vespertino) && hora < HoraDeInicio(Nocturno))
        {
            return new Turno(fecha, Vespertino);
        }

        DateOnly fechaOperativa;
        if (hora < HoraDeInicio(Matutino))
        {
            fechaOperativa = fecha.AddDays(-1);
        }
        else
        {
            fechaOperativa = fecha;
        }

        return new Turno(fechaOperativa, Nocturno);
    }

    /// <summary>
    /// Devuelve el turno cuyo intervalo coincide exactamente con el del reporte
    /// (por ejemplo 13/10 23:00:00 – 14/10 06:59:59), o null si no es un turno exacto.
    /// </summary>
    public static Turno? DesdeIntervalo(DateTime comienzo, DateTime fin)
    {
        var turno = DeMomento(comienzo);
        if (turno.Inicio == comienzo && turno.UltimoSegundo == fin)
        {
            return turno;
        }
        else
        {
            return null;
        }
    }

    public override string ToString() => $"T{Numero} {FechaOperativa:yyyy-MM-dd}";

    private static TimeOnly HoraDeInicio(int numero)
    {
        switch (numero)
        {
            case Matutino:
                return new TimeOnly(7, 0);
            case Vespertino:
                return new TimeOnly(15, 0);
            default:
                return new TimeOnly(23, 0);
        }
    }
}
