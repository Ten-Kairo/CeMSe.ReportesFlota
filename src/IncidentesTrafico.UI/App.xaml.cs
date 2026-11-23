using System.Reflection;
using System.Windows;
using IncidentesTrafico.Aplicacion.Auditoria;
using IncidentesTrafico.Aplicacion.Procesos;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Aplicacion.Seguridad;
using IncidentesTrafico.Infraestructura.Auditoria;
using IncidentesTrafico.Infraestructura.Excel;
using IncidentesTrafico.Infraestructura.Seguridad;
using IncidentesTrafico.Infraestructura.Sistema;
using IncidentesTrafico.Presentacion.Navegacion;
using IncidentesTrafico.Presentacion.Servicios;
using IncidentesTrafico.Presentacion.VistaModelos;
using IncidentesTrafico.UI.Servicios;
using Microsoft.Extensions.DependencyInjection;

namespace IncidentesTrafico.UI;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "WPF no destruye Application con IDisposable: los recursos se liberan en OnExit.")]
public partial class App : Application
{
    // Una sola instancia: evita dos escrituras simultáneas al log y al archivo de usuarios (docs/01 §1).
    private const string NombreMutex = @"Local\IncidentesTrafico.InstanciaUnica";

    private Mutex? _instanciaUnica;
    private ServiceProvider? _servicios;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instanciaUnica = new Mutex(initiallyOwned: true, NombreMutex, out var esPrimera);
        if (!esPrimera)
        {
            MessageBox.Show("IncidentesTrafico ya está abierto.", "IncidentesTrafico",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
        _servicios = ConfigurarServicios();
        var ventana = new MainWindow { DataContext = _servicios.GetRequiredService<ShellVistaModelo>() };
        _servicios.GetRequiredService<FlujoSesion>().IrAlInicio();
        ventana.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _servicios?.GetService<ContextoSesion>()?.Cerrar(); // borra de memoria las claves desbloqueadas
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
        servicios.AddSingleton(p => new RepositorioUsuariosArchivo(
            p.GetRequiredService<IConfiguracion>(), p.GetRequiredService<EstadoLocal>(), p.GetRequiredService<IReloj>()));
        servicios.AddSingleton<IRepositorioUsuarios>(p => p.GetRequiredService<RepositorioUsuariosArchivo>());
        servicios.AddSingleton<RegistroAuditoriaArchivo>();
        servicios.AddSingleton<IRegistroAuditoria>(p => p.GetRequiredService<RegistroAuditoriaArchivo>());
        servicios.AddSingleton<ILectorAuditoria, LectorAuditoriaArchivo>();
        servicios.AddSingleton<ILectorReporteViajes, LectorReporteViajes>();
        servicios.AddSingleton<ILectorReporteLertek, LectorReporteLertek>();
        servicios.AddSingleton<ILectorReporteGorila, LectorReporteGorila>();
        servicios.AddSingleton<IEscritorSalidaViajes, EscritorSalidaViajes>();
        servicios.AddSingleton<IEscritorSalidaIncidencias, EscritorSalidaIncidencias>();
        servicios.AddSingleton<IEscritorArchivoControl, EscritorArchivoControl>();
        servicios.AddSingleton<IServicioDialogos, ServicioDialogosWpf>();

        // Aplicación
        servicios.AddSingleton<ContextoSesion>();
        servicios.AddTransient<ConfiguracionInicial>();
        servicios.AddTransient<InicioSesion>();
        servicios.AddTransient<GestionUsuarios>();
        servicios.AddTransient<GestionContrasena>();
        servicios.AddTransient<ProcesarTurnoViajes>();
        servicios.AddTransient<ProcesarTurnoIncidencias>();
        servicios.AddTransient<RegistroTrabajo>();
        servicios.AddTransient<ConsultaAuditoria>();

        // Presentación
        servicios.AddSingleton<Navegador>();
        servicios.AddSingleton<IFabricaVistaModelos, FabricaVistaModelos>();
        servicios.AddSingleton<FlujoSesion>();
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
        servicios.AddTransient<AuditoriaVistaModelo>();
        servicios.AddSingleton(p => new ShellVistaModelo(
            p.GetRequiredService<Navegador>(), p.GetRequiredService<ContextoSesion>(),
            Environment.MachineName, VersionAplicacion()));

        return servicios.BuildServiceProvider();
    }

    private static string VersionAplicacion() =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
}
