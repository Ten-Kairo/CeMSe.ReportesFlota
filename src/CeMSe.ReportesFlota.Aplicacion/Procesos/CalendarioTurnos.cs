using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

public enum EstadoTurno
{
    /// <summary>Está en el índice de turnos procesados.</summary>
    Procesado,

    /// <summary>Ya pasó el turno en que se debía procesar y no se procesó: lo procesa un Auditor o Administrador (rojo).</summary>
    Faltante,

    /// <summary>Todavía no termina; se procesará en el turno siguiente (gris).</summary>
    EnCurso,

    /// <summary>
    /// Acaba de terminar y se debe procesar en el turno actual (amarillo). El domingo en la noche también los turnos
    /// del bloque del fin de semana (<see cref="PoliticaTurnos.BloqueEnCurso"/>).
    /// </summary>
    PorEjecutar,

    /// <summary>Antes del primer turno procesado de ese proceso (no se exige).</summary>
    SinRegistro,

    /// <summary>Todavía no empieza.</summary>
    PorOcurrir,
}

public enum EstadoDia
{
    /// <summary>Los tres turnos se procesaron (verde).</summary>
    Completo,

    /// <summary>Falta al menos un turno ya terminado (rojo).</summary>
    Incompleto,

    /// <summary>Hoy, o días con turnos aún en curso o por ejecutar y nada faltante.</summary>
    EnCurso,

    /// <summary>Antes de que empezara a usarse el proceso, o días futuros.</summary>
    SinRegistro,
}

/// <param name="Registro">Quién lo procesó, cuándo y con qué archivo (null si no está procesado).</param>
public sealed record TurnoDelDia(Turno Turno, EstadoTurno Estado, TurnoRegistrado? Registro);

public sealed record DiaCalendario(DateOnly Fecha, EstadoDia Estado, IReadOnlyList<TurnoDelDia> Turnos);

/// <summary>
/// Calendario de turnos de un proceso (CA-02): por día operativo, si sus tres turnos se procesaron.
/// Sale del índice de turnos procesados, que es rápido de leer; la evidencia formal sigue siendo la auditoría.
/// Lo ven todos los niveles (<see cref="Permiso.VerCalendario"/>); solo hace falta una sesión iniciada.
/// </summary>
public sealed class CalendarioTurnos(IIndiceTurnos indice, ContextoSesion contexto, IReloj reloj)
{
    public ResultadoOperacion<IReadOnlyList<DiaCalendario>> Mes(string proceso, int anio, int mes)
    {
        if (contexto.Actual is not { } sesion || !sesion.Puede(Permiso.VerCalendario))
        {
            return Resultado.Fallido<IReadOnlyList<DiaCalendario>>("Inicia sesión para ver el calendario de turnos.");
        }

        List<TurnoRegistrado> registros;
        try
        {
            registros = indice.Leer()
                .Where(r => string.Equals(r.Proceso, proceso, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Resultado.Fallido<IReadOnlyList<DiaCalendario>>(
                $"No se pudo leer el índice de turnos procesados: {ex.Message}");
        }

        var porInicio = registros
            .GroupBy(r => r.InicioTurno)
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Procesado).First()); // el primero que lo procesó
        DateTime? primero;
        if (registros.Count == 0)
        {
            primero = null;
        }
        else
        {
            primero = registros.Min(r => r.InicioTurno);
        }

        var ahora = reloj.Ahora;
        var porEjecutar = TurnosPorEjecutar(ahora);

        var dias = new List<DiaCalendario>();
        for (var fecha = new DateOnly(anio, mes, 1); fecha.Month == mes; fecha = fecha.AddDays(1))
        {
            var turnos = new[] { Turno.Matutino, Turno.Vespertino, Turno.Nocturno }
                .Select(n => new Turno(fecha, n))
                .Select(t => Estado(t, porInicio.GetValueOrDefault(t.Inicio), primero, ahora, porEjecutar))
                .ToList();
            dias.Add(new DiaCalendario(fecha, EstadoDelDia(turnos), turnos));
        }

        return Resultado.Con<IReadOnlyList<DiaCalendario>>(dias);
    }

    /// <summary>
    /// Los turnos que se deben procesar en el turno actual: el que acaba de terminar (el turno siguiente procesa la
    /// información del anterior) y, el domingo en la noche, los tres del bloque del fin de semana.
    /// </summary>
    private static HashSet<Turno> TurnosPorEjecutar(DateTime ahora)
    {
        var turnos = new HashSet<Turno> { Turno.DeMomento(ahora).Anterior() };
        if (PoliticaTurnos.BloqueEnCurso(ahora) is { } bloque)
        {
            turnos.UnionWith(bloque.Turnos);
        }

        return turnos;
    }

    private static TurnoDelDia Estado(
        Turno turno, TurnoRegistrado? registro, DateTime? primero, DateTime ahora, HashSet<Turno> porEjecutar)
    {
        if (registro is not null)
        {
            return new TurnoDelDia(turno, EstadoTurno.Procesado, registro);
        }

        EstadoTurno estado;
        if (ahora < turno.Inicio)
        {
            estado = EstadoTurno.PorOcurrir;
        }
        else if (ahora < turno.FinExclusivo)
        {
            estado = EstadoTurno.EnCurso;
        }
        else if (porEjecutar.Contains(turno))
        {
            estado = EstadoTurno.PorEjecutar;
        }
        else if (primero is null || turno.Inicio < primero)
        {
            estado = EstadoTurno.SinRegistro;
        }
        else
        {
            estado = EstadoTurno.Faltante;
        }

        return new TurnoDelDia(turno, estado, null);
    }

    private static EstadoDia EstadoDelDia(IReadOnlyList<TurnoDelDia> turnos)
    {
        if (turnos.Any(t => t.Estado == EstadoTurno.Faltante))
        {
            return EstadoDia.Incompleto;
        }
        else if (turnos.All(t => t.Estado == EstadoTurno.Procesado))
        {
            return EstadoDia.Completo;
        }
        else if (turnos.Any(t => t.Estado is EstadoTurno.EnCurso or EstadoTurno.PorEjecutar))
        {
            return EstadoDia.EnCurso;
        }
        else if (turnos.Any(t => t.Estado == EstadoTurno.Procesado))
        {
            return EstadoDia.Completo; // procesados + previos al inicio
        }
        else
        {
            return EstadoDia.SinRegistro;
        }
    }
}
