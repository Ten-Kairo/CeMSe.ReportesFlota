using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

/// <summary>Estado de un turno de trabajo del calendario: si en él se ejecutó el proceso de los datos del turno anterior.</summary>
public enum EstadoTurno
{
    /// <summary>Los datos que le tocaba ejecutar ya están en el índice de turnos procesados (verde).</summary>
    Procesado,

    /// <summary>
    /// Terminó el turno en que se debían ejecutar los datos y no se ejecutaron (rojo): los procesa un Auditor o
    /// Administrador.
    /// </summary>
    Faltante,

    /// <summary>
    /// El turno ya empezó, pero sus datos se ejecutan más tarde (gris): el domingo, las secciones T1 y T2 antes del T3,
    /// porque el T3 del domingo ejecuta el bloque del fin de semana.
    /// </summary>
    EnCurso,

    /// <summary>Los datos se deben ejecutar en el turno actual y todavía no se ejecutan (amarillo).</summary>
    PorEjecutar,

    /// <summary>Datos anteriores al primer turno procesado de ese proceso: no se exigen (sin color).</summary>
    SinRegistro,

    /// <summary>El turno de trabajo todavía no empieza (gris).</summary>
    PorOcurrir,
}

public enum EstadoDia
{
    /// <summary>Se ejecutaron los tres turnos (verde).</summary>
    Completo,

    /// <summary>Falta al menos una ejecución (rojo).</summary>
    Incompleto,

    /// <summary>Hoy, o días con ejecuciones por hacer y nada faltante.</summary>
    EnCurso,

    /// <summary>Antes de que empezara a usarse el proceso, o días futuros.</summary>
    SinRegistro,
}

/// <param name="Turno">El turno de trabajo (la sección del calendario).</param>
/// <param name="Datos">El periodo de datos que ese turno ejecuta: el turno anterior.</param>
/// <param name="Registro">Quién ejecutó esos datos, cuándo y con qué archivo (null si no se han ejecutado).</param>
public sealed record TurnoDelDia(Turno Turno, EstadoTurno Estado, TurnoRegistrado? Registro)
{
    public Turno Datos => Turno.Anterior();
}

public sealed record DiaCalendario(DateOnly Fecha, EstadoDia Estado, IReadOnlyList<TurnoDelDia> Turnos);

/// <summary>
/// Calendario de turnos de un proceso (CA-02). Cada sección es un <b>turno de trabajo</b>, y cada turno ejecuta los
/// datos del turno anterior (el T1 de las 07:00 ejecuta los datos de 23:00 a 06:59). El color dice si ese turno ya
/// ejecutó sus datos. El domingo en la noche, el T3 ejecuta el bloque del fin de semana (sábado T3, domingo T1 y T2).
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
        if (string.Equals(proceso, ProcesarSaludEquipo.NombreProceso, StringComparison.OrdinalIgnoreCase))
        {
            return Resultado.Con<IReadOnlyList<DiaCalendario>>(MesDiario(registros, anio, mes, ahora));
        }

        var dias = new List<DiaCalendario>();
        for (var fecha = new DateOnly(anio, mes, 1); fecha.Month == mes; fecha = fecha.AddDays(1))
        {
            var turnos = new[] { Turno.Matutino, Turno.Vespertino, Turno.Nocturno }
                .Select(n => new Turno(fecha, n))
                .Select(t => Estado(t, porInicio.GetValueOrDefault(t.Anterior().Inicio), primero, ahora))
                .ToList();
            dias.Add(new DiaCalendario(fecha, EstadoDelDia(turnos), turnos));
        }

        return Resultado.Con<IReadOnlyList<DiaCalendario>>(dias);
    }

    /// <summary>
    /// Salud de equipo va por día (<see cref="HorarioSaludEquipo"/>): cada día lleva una sola sección, cuyo turno es el
    /// T1 de ese día. Verde si se ejecutó ese día (se muestra la última ejecución); gris antes de las 10:00; amarillo desde
    /// las 10:00 sin ejecutar; rojo si a las 17:00 no se ejecutó; sin color antes de la primera ejecución.
    /// </summary>
    private static List<DiaCalendario> MesDiario(List<TurnoRegistrado> registros, int anio, int mes, DateTime ahora)
    {
        var porDia = registros
            .GroupBy(r => DateOnly.FromDateTime(r.InicioTurno))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Procesado).First());
        DateOnly? primero = null;
        if (porDia.Count > 0)
        {
            primero = porDia.Keys.Min();
        }

        var dias = new List<DiaCalendario>();
        for (var fecha = new DateOnly(anio, mes, 1); fecha.Month == mes; fecha = fecha.AddDays(1))
        {
            var turno = new Turno(fecha, Turno.Matutino);
            EstadoTurno estado;
            var registro = porDia.GetValueOrDefault(fecha);
            if (registro is not null)
            {
                estado = EstadoTurno.Procesado;
            }
            else if (ahora < fecha.ToDateTime(HorarioSaludEquipo.Aviso))
            {
                estado = EstadoTurno.PorOcurrir;
            }
            else if (ahora < fecha.ToDateTime(HorarioSaludEquipo.Limite))
            {
                estado = EstadoTurno.PorEjecutar;
            }
            else if (primero is null || fecha < primero)
            {
                estado = EstadoTurno.SinRegistro;
            }
            else
            {
                estado = EstadoTurno.Faltante;
            }

            var turnos = new List<TurnoDelDia> { new(turno, estado, registro) };
            dias.Add(new DiaCalendario(fecha, EstadoDelDia(turnos), turnos));
        }

        return dias;
    }

    /// <summary>
    /// El turno en que se deben ejecutar los datos de <paramref name="datos"/>: normalmente el turno siguiente; para el
    /// sábado T3 y el domingo T1 y T2, el T3 del domingo (bloque del fin de semana, <see cref="BloqueDominical"/>).
    /// </summary>
    public static Turno TurnoDeEjecucion(Turno datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        var dia = datos.FechaOperativa.DayOfWeek;
        if (dia == DayOfWeek.Saturday && datos.Numero == Turno.Nocturno)
        {
            return new Turno(datos.FechaOperativa.AddDays(1), Turno.Nocturno);
        }
        else if (dia == DayOfWeek.Sunday && datos.Numero != Turno.Nocturno)
        {
            return new Turno(datos.FechaOperativa, Turno.Nocturno);
        }
        else
        {
            return DeSiguienteTurno(datos);
        }
    }

    private static Turno DeSiguienteTurno(Turno turno) => Turno.DeMomento(turno.FinExclusivo);

    private static TurnoDelDia Estado(Turno turno, TurnoRegistrado? registro, DateTime? primero, DateTime ahora)
    {
        if (registro is not null)
        {
            return new TurnoDelDia(turno, EstadoTurno.Procesado, registro);
        }

        var datos = turno.Anterior();
        var ejecucion = TurnoDeEjecucion(datos);
        EstadoTurno estado;
        if (ahora < turno.Inicio)
        {
            estado = EstadoTurno.PorOcurrir;
        }
        else if (ahora < ejecucion.Inicio)
        {
            estado = EstadoTurno.EnCurso; // el domingo: sus datos se ejecutan en el T3
        }
        else if (ahora < ejecucion.FinExclusivo)
        {
            estado = EstadoTurno.PorEjecutar;
        }
        else if (primero is null || datos.Inicio < primero)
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
