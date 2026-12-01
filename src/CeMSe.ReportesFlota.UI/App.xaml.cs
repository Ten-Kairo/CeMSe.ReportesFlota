using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Auditoria;
using CeMSe.ReportesFlota.Infraestructura.Excel;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using CeMSe.ReportesFlota.Presentacion.Servicios;
using CeMSe.ReportesFlota.Presentacion.VistaModelos;
using CeMSe.ReportesFlota.UI.Servicios;
using Microsoft.Extensions.DependencyInjection;

namespace CeMSe.ReportesFlota.UI;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "WPF no destruye Application con IDisposable: los recursos se liberan en OnExit.")]
public partial class App : Application
{
    // Una sola instancia: evita dos escrituras simultáneas al log y al archivo de usuarios (docs/01 §1).
    private const string NombreMutex = @"Local\CeMSe.ReportesFlota.InstanciaUnica";

    private Mutex? _instanciaUnica;
    private ServiceProvider? _servicios;
    private DispatcherTimer? _temporizadorInactividad;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instanciaUnica = new Mutex(initiallyOwned: true, NombreMutex, out var esPrimera);
        if (!esPrimera)
        {
            MessageBox.Show("CeMSe Reportes de Flota ya está abierto.", "CeMSe Reportes de Flota",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
        _servicios = ConfigurarServicios();
        CapturarErrores(_servicios.GetRequiredService<LogTecnico>());
        var ventana = new MainWindow { DataContext = _servicios.GetRequiredService<ShellVistaModelo>() };
        var flujo = _servicios.GetRequiredService<FlujoSesion>();
        flujo.IrAlInicio();
        VigilarInactividad(flujo, _servicios.GetRequiredService<ControlInactividad>());
        ventana.Show();
    }

    /// <summary>
    /// Un error no previsto no cierra la aplicación sin explicación: se guarda en el log técnico y se avisa.
    /// Los errores esperables (archivos, permisos, OneDrive) ya los manejan los casos de uso.
    /// </summary>
    private void CapturarErrores(LogTecnico log)
    {
        log.Depurar();
        log.Informacion($"Inicio v{VersionAplicacion()} en {Environment.MachineName} (cuenta {Environment.UserName})");

        DispatcherUnhandledException += (_, e) =>
        {
            log.Error("Error no controlado en la interfaz", e.Exception);
            e.Handled = true; // la sesión y los datos siguen; el usuario puede reintentar
            ServicioDialogosWpf.Mensaje(
                "Ocurrió un error inesperado. La operación no se completó, pero la aplicación sigue abierta." +
                $"{Environment.NewLine}{Environment.NewLine}El detalle quedó en el log técnico:{Environment.NewLine}{log.Carpeta}" +
                $"{Environment.NewLine}{Environment.NewLine}{e.Exception.Message}",
                "CeMSe Reportes de Flota", MessageBoxButton.OK, MessageBoxImage.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                log.Error("Error no controlado fatal", ex);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            log.Error("Error en una tarea en segundo plano", e.Exception);
            e.SetObserved();
        };
    }

    /// <summary>Cada tecla o clic cuenta como actividad; cada 30 s se revisa si la sesión venció (docs/01 §5.2).</summary>
    private void VigilarInactividad(FlujoSesion flujo, ControlInactividad control)
    {
        InputManager.Current.PreProcessInput += (_, e) =>
        {
            if (e.StagingItem.Input is KeyboardEventArgs or MouseButtonEventArgs or MouseWheelEventArgs)
            {
                control.RegistrarActividad();
            }
        };
        _temporizadorInactividad = new DispatcherTimer(TimeSpan.FromSeconds(30), DispatcherPriority.Background,
            (_, _) => flujo.RevisarInactividad(), Dispatcher);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _temporizadorInactividad?.Stop();
        _servicios?.GetService<FlujoSesion>()?.AlSalir(); // registra el cierre y borra de memoria las claves desbloqueadas
        _servicios?.Dispose();
        _instanciaUnica?.Dispose();
        base.OnExit(e);
    }

    private static ServiceProvider ConfigurarServicios()
    {
        var servicios = new ServiceCollection();

        // Infraestructura
        servicios.AddSingleton<IReloj, RelojSistema>();
        servicios.AddSingleton<ISistemaArchivos, SistemaArchivosLocal>();
        servicios.AddSingleton<IEquipo, EquipoLocal>();
        servicios.AddSingleton<IConfiguracion>(_ => ConfiguracionArchivo.JuntoAlEjecutable());
        servicios.AddSingleton(_ => EstadoLocal.DelUsuario());
        servicios.AddSingleton<IRegistroIntentos, RegistroIntentosLocal>();
        servicios.AddSingleton<IRegistroHora, RegistroHoraLocal>();
        servicios.AddSingleton(p => new RepositorioUsuariosArchivo(
            p.GetRequiredService<IConfiguracion>(), p.GetRequiredService<EstadoLocal>(), p.GetRequiredService<IReloj>()));
        servicios.AddSingleton<IRepositorioUsuarios>(p => p.GetRequiredService<RepositorioUsuariosArchivo>());
        servicios.AddSingleton<RegistroAuditoriaArchivo>();
        servicios.AddSingleton<IRegistroAuditoria>(p => p.GetRequiredService<RegistroAuditoriaArchivo>());
        servicios.AddSingleton<ILectorAuditoria, LectorAuditoriaArchivo>();
        servicios.AddSingleton<IArchivoAuditoria>(p => p.GetRequiredService<RegistroAuditoriaArchivo>());
        servicios.AddSingleton<ILectorReporteViajes, LectorReporteViajes>();
        servicios.AddSingleton<ILectorReporteLertek, LectorReporteLertek>();
        servicios.AddSingleton<ILectorReporteGorila, LectorReporteGorila>();
        servicios.AddSingleton<IEscritorSalidaViajes, EscritorSalidaViajes>();
        servicios.AddSingleton<IEscritorSalidaIncidencias, EscritorSalidaIncidencias>();
        servicios.AddSingleton<IEscritorArchivoControl, EscritorArchivoControl>();
        servicios.AddSingleton<IEscritorBitacora, EscritorBitacoraExcel>();
        servicios.AddSingleton<ILectorReporteGps, LectorReporteGps>();
        servicios.AddSingleton<ILectorReporteCamaras, LectorReporteCamaras>();
        servicios.AddSingleton<ILectorReporteBodega, LectorReporteBodega>();
        servicios.AddSingleton<IEscritorSaludEquipo, EscritorSaludEquipo>();
        servicios.AddSingleton<IRepositorioFlotillas, RepositorioFlotillasArchivo>();
        servicios.AddSingleton<ILectorFlotillas, LectorFlotillasExcel>();
        servicios.AddSingleton<IServicioDialogos, ServicioDialogosWpf>();
        servicios.AddSingleton<IIndiceTurnos, IndiceTurnosArchivo>();
        servicios.AddSingleton<IHuellaArchivos, HuellaArchivosSha256>();
        servicios.AddSingleton<IPreferencias, PreferenciasLocales>();
        servicios.AddSingleton<IUbicacionesArchivos, UbicacionesLocales>();
        servicios.AddSingleton<ICopiasEnConflicto, CopiasEnConflictoOneDrive>();
        servicios.AddSingleton(p => new LogTecnico(p.GetRequiredService<EstadoLocal>()));

        // Aplicación
        servicios.AddSingleton<ContextoSesion>();
        servicios.AddTransient<ConfiguracionInicial>();
        servicios.AddTransient<InicioSesion>();
        servicios.AddTransient<GestionUsuarios>();
        servicios.AddTransient<GestionContrasena>();
        servicios.AddTransient<SalidaSesion>();
        servicios.AddTransient<ProcesarTurnoViajes>();
        servicios.AddTransient<ProcesarTurnoIncidencias>();
        servicios.AddTransient<ProcesarSaludEquipo>();
        servicios.AddTransient<GestionFlotillas>();
        servicios.AddTransient<RegistroTrabajo>();
        servicios.AddTransient<HistorialTurnos>();
        servicios.AddTransient<CalendarioTurnos>();
        servicios.AddTransient<ConsultaAuditoria>();
        servicios.AddTransient<ExportacionAuditoria>();
        servicios.AddTransient<ConsultaUbicaciones>();
        servicios.AddTransient<AvisosAdministrador>();
        servicios.AddTransient<AvisoVersion>();
        servicios.AddSingleton<IConfiguracionActualizacion, ConfiguracionActualizacionArchivo>();
        servicios.AddSingleton<IInspectorExe, InspectorExe>();
        servicios.AddTransient<ActualizacionExe>();
        servicios.AddSingleton<IRegistroVersiones, RegistroVersionesArchivo>();
        servicios.AddTransient<CambioCarpetaAuditoria>();

        // Presentación
        servicios.AddSingleton<Navegador>();
        servicios.AddSingleton<IFabricaVistaModelos, FabricaVistaModelos>();
        servicios.AddSingleton<FlujoSesion>();
        servicios.AddSingleton<ControlInactividad>();
        servicios.AddTransient<PrimerUsoVistaModelo>();
        servicios.AddTransient<InicioSesionVistaModelo>();
        servicios.AddTransient<RecuperacionAccesoVistaModelo>();
        servicios.AddTransient<CambioContrasenaVistaModelo>();
        servicios.AddTransient<ReautorizarMaquinaVistaModelo>();
        servicios.AddTransient<PrincipalVistaModelo>();
        servicios.AddTransient<InicioVistaModelo>();
        servicios.AddTransient<UsuariosVistaModelo>();
        servicios.AddTransient<ProcesoViajesVistaModelo>();
        servicios.AddTransient<ProcesoIncidenciasVistaModelo>();
        servicios.AddTransient<SaludEquipoVistaModelo>();
        servicios.AddTransient<FlotillasVistaModelo>();
        servicios.AddTransient<AuditoriaVistaModelo>();
        servicios.AddTransient<CalendarioVistaModelo>();
        servicios.AddTransient<ArchivosProgramaVistaModelo>();
        servicios.AddSingleton(p => new ShellVistaModelo(
            p.GetRequiredService<Navegador>(), p.GetRequiredService<ContextoSesion>(),
            Environment.MachineName, VersionAplicacion()));

        return servicios.BuildServiceProvider();
    }

    private static string VersionAplicacion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        if (version is null)
        {
            return "0.0.0";
        }
        else
        {
            return version.ToString(3);
        }
    }
}
