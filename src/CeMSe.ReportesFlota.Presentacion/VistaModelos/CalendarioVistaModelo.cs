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

    /// <summary>"T1 ✓  T2 ✗  T3 !": ✓ procesado, ✗ faltante, ! por ejecutar en el turno actual, … todavía no, – sin registro.</summary>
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
/// Verde: procesado; rojo: no se procesó; amarillo: se debe procesar en el turno actual; gris: todavía no empieza o
/// sigue en curso. Al elegir un día se ve quién procesó cada turno.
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

    public IReadOnlyList<string> Procesos { get; } = [ProcesarTurnoViajes.NombreProceso, ProcesarTurnoIncidencias.NombreProceso];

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

    partial void OnProcesoSeleccionadoChanged(string value) => Recargar();

    partial void OnCeldaSeleccionadaChanged(CeldaCalendario? value)
    {
        Detalle.Clear();
        if (value?.Dia is not { } dia)
        {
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

                Detalle.Add($"{t.Turno}: procesado por {usuario} el {r.Procesado.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} → {Path.GetFileName(r.ArchivoSalida)}");
            }
            else
            {
                Detalle.Add($"{t.Turno}: {Texto(t.Estado)}");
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

        var faltantes = dias.SelectMany(d => d.Turnos).Where(t => t.Estado == EstadoTurno.Faltante).Select(t => t.Turno).ToList();
        if (faltantes.Count == 0)
        {
            Resumen = $"{ProcesoSeleccionado}: sin turnos faltantes en {TituloMes}.";
        }
        else
        {
            var cierre = ".";
            if (faltantes.Count > 12)
            {
                cierre = "…";
            }

            Resumen = $"{ProcesoSeleccionado}: {faltantes.Count} turno(s) sin procesar en {TituloMes}: {string.Join(", ", faltantes.Take(12))}" +
                      cierre + " Un Auditor o Administrador puede procesarlos desde el menú del proceso.";
        }

        var porEjecutar = dias.SelectMany(d => d.Turnos).Where(t => t.Estado == EstadoTurno.PorEjecutar).Select(t => t.Turno).ToList();
        if (porEjecutar.Count > 0)
        {
            Resumen += $" Por ejecutar en el turno actual: {string.Join(", ", porEjecutar)}.";
        }
    }

    private static string Texto(EstadoTurno estado)
    {
        switch (estado)
        {
            case EstadoTurno.Faltante:
                return "no se procesó (lo procesa un Auditor o Administrador)";
            case EstadoTurno.PorEjecutar:
                return "ya terminó: se debe procesar en el turno actual";
            case EstadoTurno.EnCurso:
                return "todavía no termina (se procesa en el turno siguiente)";
            case EstadoTurno.PorOcurrir:
                return "todavía no empieza";
            default:
                return "sin registro (antes de empezar a usar la aplicación)";
        }
    }
}
