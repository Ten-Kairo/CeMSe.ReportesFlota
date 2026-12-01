using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Dominio.Turnos;

/// <summary>
/// Qué periodos puede procesar cada nivel (CA-02, docs/03 §8.5):
/// <list type="bullet">
/// <item>El Operador solo procesa el turno recién terminado (el inmediato anterior a la hora actual).</item>
/// <item>El Auditor y el Administrador procesan cualquier turno ya terminado, por ejemplo uno que se quedó sin procesar.</item>
/// <item>Domingo en la noche (durante el T3 del domingo), cualquier nivel puede procesar el T3 del sábado, el T1 y el T2
/// del domingo, uno por uno o con un solo reporte que cubra el bloque completo.</item>
/// </list>
/// Que el periodo ya terminó se valida aparte.
/// </summary>
public static class PoliticaTurnos
{
    /// <summary>Null si puede procesarlo; si no, el motivo para el usuario.</summary>
    public static string? MotivoParaNoProcesar(NivelAcceso nivel, IPeriodo periodo, DateTime ahora)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        if (nivel is NivelAcceso.Auditor or NivelAcceso.Administrador)
        {
            return null;
        }

        if (BloqueEnCurso(ahora) is { } bloque && periodo.Turnos.All(t => bloque.Turnos.Contains(t)))
        {
            return null; // la excepción del domingo en la noche
        }

        var corresponde = Turno.DeMomento(ahora).Anterior();
        if (periodo is Turno turno && turno == corresponde)
        {
            return null;
        }

        if (periodo is BloqueDominical)
        {
            return "El reporte del domingo completo (sábado 23:00 a domingo 22:59) solo se puede procesar el domingo en la noche " +
                   "(de 23:00 a 06:59). Fuera de ese horario lo procesa un Auditor o Administrador.";
        }
        else
        {
            return $"Solo puedes procesar el turno que acaba de terminar ({corresponde}). " +
                   "Los turnos anteriores los procesa un Auditor o Administrador.";
        }
    }

    /// <summary>El bloque del fin de semana si ahora es domingo en la noche (T3 del domingo); null en otro momento.</summary>
    public static BloqueDominical? BloqueEnCurso(DateTime ahora)
    {
        var actual = Turno.DeMomento(ahora);
        if (actual.Numero == Turno.Nocturno && actual.FechaOperativa.DayOfWeek == DayOfWeek.Sunday)
        {
            return new BloqueDominical(actual.FechaOperativa);
        }
        else
        {
            return null;
        }
    }
}
