using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>Un cuadro del calendario. Sin <see cref="Dia"/> es un hueco antes del día 1 o después del último.</summary>
public sealed record CeldaCalendario(DiaCalendario? Dia)
{
    public string Numero
    {
        get
        {
            if (Dia is null)
            {
                return string.Empty;
            }
            else
            {
                return Dia.Fecha.Day.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    public EstadoDia? Estado => Dia?.Estado;

    /// <summary>Las tres secciones del cuadro (T1, T2, T3), cada una con el color de su estado.</summary>
    public IReadOnlyList<TurnoDelDia> Turnos
    {
        get
        {
            if (Dia is null)
            {
                return [];
            }
            else
            {
                return Dia.Turnos;
            }
        }
    }

    /// <summary>"T1 ✓  T2 ✗  T3 !" por turno de trabajo: ✓ ejecutado, ✗ faltante, ! por ejecutar en el turno actual, … todavía no, – sin registro.</summary>
    public string Marcas
    {
        get
        {
            if (Dia is null)
            {
                return string.Empty;
            }
            else
            {
                if (Dia.Turnos.Count == 1)
                {
                    return $"Salud de equipo {Marca(Dia.Turnos[0].Estado)}";
                }

                return string.Join("  ", Dia.Turnos.Select(t => $"T{t.Turno.Numero} {Marca(t.Estado)}"));
            }
        }
    }

    public static string Marca(EstadoTurno estado)
    {
        switch (estado)
        {
            case EstadoTurno.Procesado:
                return "✓";
            case EstadoTurno.Faltante:
                return "✗";
            case EstadoTurno.PorEjecutar:
                return "!";
            case EstadoTurno.EnCurso:
            case EstadoTurno.PorOcurrir:
                return "…";
            default:
                return "–";
        }
    }
}

/// <summary>
/// Módulo "Calendario de turnos" (todos los niveles): por proceso y mes, cada día con una sección por turno.
/// Cada sección es un turno de trabajo, que ejecuta los datos del turno anterior. Verde: ejecutado; rojo: el turno
/// terminó sin ejecutar; amarillo: turno actual, todavía no ejecuta; gris: el turno todavía no empieza (o, el domingo,
/// sus datos esperan al T3). Al elegir un día se ve qué datos ejecuta cada turno y quién los procesó.
/// Los turnos faltantes los procesa un Auditor o Administrador desde Viajes o Incidencias.
/// </summary>
public sealed partial class CalendarioVistaModelo : FormularioVistaModelo
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");
    private readonly CalendarioTurnos _calendario;

    public CalendarioVistaModelo(CalendarioTurnos calendario, IReloj reloj)
    {
        ArgumentNullException.ThrowIfNull(reloj);
        _calendario = calendario;
        var hoy = DateOnly.FromDateTime(reloj.Ahora);
        _mes = new DateOnly(hoy.Year, hoy.Month, 1);
        Recargar();
    }

    public IReadOnlyList<string> Procesos { get; } = [ProcesarTurnoViajes.NombreProceso, ProcesarTurnoIncidencias.NombreProceso, ProcesarSaludEquipo.NombreProceso];

    public IReadOnlyList<string> DiasSemana { get; } = ["lun", "mar", "mié", "jue", "vie", "sáb", "dom"];

    public ObservableCollection<CeldaCalendario> Celdas { get; } = [];

    /// <summary>Detalle del día elegido: un renglón por turno.</summary>
    public ObservableCollection<string> Detalle { get; } = [];

    [ObservableProperty]
    private string _procesoSeleccionado = ProcesarTurnoViajes.NombreProceso;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloMes))]
    private DateOnly _mes;

    [ObservableProperty]
    private CeldaCalendario? _celdaSeleccionada;

    [ObservableProperty]
    private string _resumen = string.Empty;

    public string TituloMes => Espanol.TextInfo.ToTitleCase(Mes.ToString("MMMM yyyy", Espanol));

    /// <summary>Salud de equipo va por día (una sección), no por turno.</summary>
    private bool EsDiario => string.Equals(ProcesoSeleccionado, ProcesarSaludEquipo.NombreProceso, StringComparison.Ordinal);

    partial void OnProcesoSeleccionadoChanged(string value) => Recargar();

    partial void OnCeldaSeleccionadaChanged(CeldaCalendario? value)
    {
        Detalle.Clear();
        if (value?.Dia is not { } dia)
        {
            return;
        }

        if (EsDiario)
        {
            var t = dia.Turnos[0];
            var fecha = dia.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (t.Registro is { } ultima)
            {
                var quien = "(desconocido)";
                if (ultima.Usuario is not null)
                {
                    quien = ultima.Usuario;
                }

                Detalle.Add($"Salud de equipo {fecha}: última ejecución por {quien} el {ultima.Procesado.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} → {Path.GetFileName(ultima.ArchivoSalida)}");
            }
            else
            {
                Detalle.Add($"Salud de equipo {fecha}: {TextoDiario(t.Estado)}");
            }

            return;
        }

        foreach (var t in dia.Turnos)
        {
            if (t.Registro is { } r)
            {
                var usuario = "(desconocido)";
                if (r.Usuario is not null)
                {
                    usuario = r.Usuario;
                }

                Detalle.Add($"{t.Turno} (datos de {t.Datos}): ejecutado por {usuario} el {r.Procesado.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} → {Path.GetFileName(r.ArchivoSalida)}");
            }
            else
            {
                Detalle.Add($"{t.Turno} (datos de {t.Datos}): {Texto(t.Estado)}");
            }
        }
    }

    [RelayCommand]
    private void MesAnterior()
    {
        Mes = Mes.AddMonths(-1);
        Recargar();
    }

    [RelayCommand]
    private void MesSiguiente()
    {
        Mes = Mes.AddMonths(1);
        Recargar();
    }

    [RelayCommand]
    private void Recargar()
    {
        Limpiar();
        Celdas.Clear();
        Detalle.Clear();
        var resultado = _calendario.Mes(ProcesoSeleccionado, Mes.Year, Mes.Month);
        if (!Mostrar(resultado))
        {
            Resumen = string.Empty;
            return;
        }

        var dias = resultado.Valor!;
        var huecos = ((int)Mes.DayOfWeek + 6) % 7; // la semana empieza en lunes
        for (var i = 0; i < huecos; i++)
        {
            Celdas.Add(new CeldaCalendario(null));
        }

        foreach (var dia in dias)
        {
            Celdas.Add(new CeldaCalendario(dia));
        }

        if (EsDiario)
        {
            var sin = dias.Where(d => d.Turnos[0].Estado == EstadoTurno.Faltante).Select(d => d.Fecha.Day).ToList();
            if (sin.Count == 0)
            {
                Resumen = $"{ProcesoSeleccionado}: sin días faltantes en {TituloMes}.";
            }
            else
            {
                Resumen = $"{ProcesoSeleccionado}: {sin.Count} día(s) sin ejecutar en {TituloMes}: {string.Join(", ", sin)}.";
            }

            return;
        }

        // Se listan los periodos de datos: es lo que se elige al procesar el turno faltante.
        var faltantes = dias.SelectMany(d => d.Turnos).Where(t => t.Estado == EstadoTurno.Faltante).Select(t => t.Datos).ToList();
        if (faltantes.Count == 0)
        {
            Resumen = $"{ProcesoSeleccionado}: sin ejecuciones faltantes en {TituloMes}.";
        }
        else
        {
            var cierre = ".";
            if (faltantes.Count > 12)
            {
                cierre = "…";
            }

            Resumen = $"{ProcesoSeleccionado}: {faltantes.Count} ejecución(es) faltante(s) en {TituloMes}. Datos sin procesar: {string.Join(", ", faltantes.Take(12))}" +
                      cierre + " Un Auditor o Administrador puede procesarlos desde el menú del proceso.";
        }

        var porEjecutar = dias.SelectMany(d => d.Turnos).Where(t => t.Estado == EstadoTurno.PorEjecutar).Select(t => t.Datos).ToList();
        if (porEjecutar.Count > 0)
        {
            Resumen += $" Por ejecutar en el turno actual: datos de {string.Join(", ", porEjecutar)}.";
        }
    }

    private static string TextoDiario(EstadoTurno estado)
    {
        switch (estado)
        {
            case EstadoTurno.Faltante:
                return "no se ejecutó (a las 17:00 seguía sin ejecutar)";
            case EstadoTurno.PorEjecutar:
                return "se debe ejecutar hoy, de 11:00 a 16:00";
            case EstadoTurno.PorOcurrir:
                return "todavía no es hora (se espera desde las 10:00)";
            default:
                return "sin registro (antes de la primera ejecución)";
        }
    }

    private static string Texto(EstadoTurno estado)
    {
        switch (estado)
        {
            case EstadoTurno.Faltante:
                return "no se ejecutó en su turno (lo procesa un Auditor o Administrador)";
            case EstadoTurno.PorEjecutar:
                return "se debe ejecutar en el turno actual";
            case EstadoTurno.EnCurso:
                return "se ejecuta en el T3 del domingo (bloque del fin de semana)";
            case EstadoTurno.PorOcurrir:
                return "el turno todavía no empieza";
            default:
                return "sin registro (antes de empezar a usar la aplicación)";
        }
    }
}
