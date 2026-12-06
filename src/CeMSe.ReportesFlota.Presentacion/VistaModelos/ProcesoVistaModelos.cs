using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using CeMSe.ReportesFlota.Presentacion.Servicios;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>
/// Base de las pantallas de proceso por turno: archivos de entrada, carpeta de salida (local, de red o
/// sincronizada de SharePoint), ejecución en segundo plano, resultado y registro del trabajo en la auditoría.
/// </summary>
public abstract partial class ProcesoTurnoVistaModelo(
    string nombreProceso,
    IServicioDialogos dialogos,
    RegistroTrabajo registro,
    ControlInactividad inactividad,
    IPreferencias preferencias)
    : FormularioVistaModelo
{
    protected const string FiltroExcel = "Libros de Excel (*.xlsx)|*.xlsx";

    protected IServicioDialogos Dialogos { get; } = dialogos;

    [ObservableProperty]
    private string _carpetaSalida = CarpetaGuardada(preferencias, nombreProceso);

    /// <summary>La última carpeta de salida que se usó para el proceso, o vacía.</summary>
    private static string CarpetaGuardada(IPreferencias preferencias, string proceso)
    {
        var carpeta = preferencias.CarpetaSalida(proceso);
        if (carpeta is null)
        {
            return string.Empty;
        }
        else
        {
            return carpeta;
        }
    }

    [ObservableProperty]
    private bool _reemplazarExistente;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ProcesarCommand))]
    private bool _procesando;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayResultado))]
    private string _resultado = string.Empty;

    public bool HayResultado => Resultado.Length > 0;

    /// <summary>Avisos del último proceso exitoso (cuadre, filas excluidas, fuera de turno).</summary>
    public ObservableCollection<string> Avisos { get; } = [];

    public abstract string Titulo { get; }

    public abstract string Explicacion { get; }

    protected string NombreProceso { get; } = nombreProceso;

    protected abstract IReadOnlyList<string> Entradas { get; }

    /// <summary>Mensajes de los archivos de entrada que faltan por elegir.</summary>
    protected abstract IEnumerable<string> EntradasFaltantes();

    protected abstract ResultadoProcesoTurno Ejecutar(bool confirmarRepetido);

    protected string? ElegirExcel(string titulo) => Dialogos.SeleccionarArchivos(titulo, FiltroExcel).FirstOrDefault();

    [RelayCommand]
    private void ElegirCarpetaSalida()
    {
        if (Dialogos.SeleccionarCarpeta($"Carpeta de salida de {NombreProceso}") is { } carpeta)
        {
            CarpetaSalida = carpeta;
        }
    }

    private bool PuedeProcesar() => !Procesando;

    [RelayCommand(CanExecute = nameof(PuedeProcesar))]
    private async Task Procesar()
    {
        Limpiar();
        Resultado = string.Empty;
        Avisos.Clear();

        var faltantes = EntradasFaltantes().ToList();
        if (string.IsNullOrWhiteSpace(CarpetaSalida))
        {
            faltantes.Add("Elige la carpeta de salida.");
        }

        if (faltantes.Count > 0)
        {
            Errores = string.Join(Environment.NewLine, faltantes);
            return;
        }

        Procesando = true;
        using var ocupado = inactividad.Ocupado(); // un archivo grande no debe cerrar la sesión a mitad del proceso
        try
        {
            var resultado = await Task.Run(() => Ejecutar(confirmarRepetido: false)).ConfigureAwait(true);
            if (resultado.RequiereConfirmacion && ConfirmarRepeticion(resultado))
            {
                resultado = await Task.Run(() => Ejecutar(confirmarRepetido: true)).ConfigureAwait(true);
            }

            Mostrar(resultado);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Por ejemplo, el archivo de entrada está abierto en Excel con bloqueo exclusivo.
            Errores = $"No se pudo leer o escribir un archivo: {ex.Message}";
        }
        finally
        {
            Procesando = false;
        }
    }

    /// <summary>El turno o el mismo reporte ya está en el índice: se pregunta antes de repetirlo (queda auditado).</summary>
    private bool ConfirmarRepeticion(ResultadoProcesoTurno resultado) => Dialogos.Confirmar(
        "Turno ya procesado",
        $"{resultado.Previo!.Describir()}{Environment.NewLine}{Environment.NewLine}" +
        "¿Quieres procesarlo otra vez?");

    private void Mostrar(ResultadoProcesoTurno resultado)
    {
        if (!resultado.Exitoso)
        {
            var prefijo = string.Empty;
            if (resultado.Turno is { } turno)
            {
                prefijo = $"Turno {turno}:{Environment.NewLine}";
            }

            Errores = prefijo + string.Join(Environment.NewLine, resultado.ErroresBloqueantes);
            return;
        }

        registro.TurnoProcesado(NombreProceso, resultado, Entradas);
        preferencias.GuardarCarpetaSalida(NombreProceso, CarpetaSalida);
        var excluidas = ".";
        if (resultado.FilasConError > 0)
        {
            excluidas = $", {resultado.FilasConError:N0} fila(s) excluidas.";
        }

        Resultado =
            $"Turno {resultado.Turno}: {resultado.Registros:N0} registro(s) en la salida" + excluidas +
            $"{Environment.NewLine}Salida: {resultado.RutaSalida}{Environment.NewLine}Control: {resultado.RutaControl}";
        foreach (var aviso in resultado.Avisos)
        {
            Avisos.Add(aviso);
        }

        if (Avisos.Count == 0)
        {
            Mensaje = "Listo. Sin avisos.";
        }
        else
        {
            Mensaje = "Listo, con avisos: revisa el archivo de control.";
        }
    }
}

/// <summary>Viajes: un reporte por turno (docs/03-proceso-viajes.md §8).</summary>
public sealed partial class ProcesoViajesVistaModelo(
    ProcesarTurnoViajes proceso, IServicioDialogos dialogos, RegistroTrabajo registro, ControlInactividad inactividad,
    IPreferencias preferencias)
    : ProcesoTurnoVistaModelo(ProcesarTurnoViajes.NombreProceso, dialogos, registro, inactividad, preferencias)
{
    [ObservableProperty]
    private string _rutaReporte = string.Empty;

    public override string Titulo => "Procesar Viajes";

    public override string Explicacion =>
        "Elige el reporte de Viajes del turno y la carpeta de salida. El turno se identifica con el periodo del reporte.";


    protected override IReadOnlyList<string> Entradas => [RutaReporte];

    [RelayCommand]
    private void ElegirReporte()
    {
        if (ElegirExcel("Reporte de viajes del turno (nacional_viajes)") is { } ruta)
        {
            RutaReporte = ruta;
        }
    }

    protected override IEnumerable<string> EntradasFaltantes()
    {
        if (string.IsNullOrWhiteSpace(RutaReporte))
        {
            yield return "Elige el reporte de Viajes.";
        }
    }

    protected override ResultadoProcesoTurno Ejecutar(bool confirmarRepetido) =>
        proceso.Ejecutar(new SolicitudProcesoViajes(RutaReporte, CarpetaSalida, ReemplazarExistente, confirmarRepetido));
}

/// <summary>Incidencias: Lertek y Gorila del mismo turno (docs/04-proceso-incidencias.md §7).</summary>
public sealed partial class ProcesoIncidenciasVistaModelo(
    ProcesarTurnoIncidencias proceso, IServicioDialogos dialogos, RegistroTrabajo registro, ControlInactividad inactividad,
    IPreferencias preferencias)
    : ProcesoTurnoVistaModelo(ProcesarTurnoIncidencias.NombreProceso, dialogos, registro, inactividad, preferencias)
{
    [ObservableProperty]
    private string _rutaLertek = string.Empty;

    [ObservableProperty]
    private string _rutaGorila = string.Empty;

    public override string Titulo => "Procesar Incidencias";

    public override string Explicacion =>
        "Elige el reporte de Lertek y el reporte de Gorila (lista de alarmas) del mismo turno, y la carpeta de salida. " +
        "El turno se identifica con el periodo del reporte de Lertek.";


    protected override IReadOnlyList<string> Entradas => [RutaLertek, RutaGorila];

    [RelayCommand]
    private void ElegirLertek()
    {
        if (ElegirExcel("Reporte de Lertek del turno (nacional_conduccion_eficiente)") is { } ruta)
        {
            RutaLertek = ruta;
        }
    }

    [RelayCommand]
    private void ElegirGorila()
    {
        if (ElegirExcel("Reporte de Gorila del turno (Lista de alarmas)") is { } ruta)
        {
            RutaGorila = ruta;
        }
    }

    protected override IEnumerable<string> EntradasFaltantes()
    {
        if (string.IsNullOrWhiteSpace(RutaLertek))
        {
            yield return "Elige el reporte de Lertek.";
        }

        if (string.IsNullOrWhiteSpace(RutaGorila))
        {
            yield return "Elige el reporte de Gorila (lista de alarmas).";
        }
    }

    protected override ResultadoProcesoTurno Ejecutar(bool confirmarRepetido) =>
        proceso.Ejecutar(new SolicitudProcesoIncidencias(RutaLertek, RutaGorila, CarpetaSalida, ReemplazarExistente, confirmarRepetido));
}
