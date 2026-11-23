using System.Reflection;
using System.Windows;
using IncidentesTrafico.Aplicacion.Procesos;
using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Infraestructura.Excel;
using IncidentesTrafico.Infraestructura.Sistema;
using IncidentesTrafico.Presentacion.Servicios;
using IncidentesTrafico.Presentacion.VistaModelos;
using IncidentesTrafico.UI.Servicios;
using Microsoft.Extensions.DependencyInjection;

namespace IncidentesTrafico.UI;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "WPF no destruye Application con IDisposable: los recursos se liberan en OnExit.")]
public partial class App : Application
{
    // Una sola instancia: evita dos escrituras simultáneas al log (docs/01 §1).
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
        ventana.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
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
        servicios.AddSingleton<ILectorReporteViajes, LectorReporteViajes>();
        servicios.AddSingleton<ILectorReporteLertek, LectorReporteLertek>();
        servicios.AddSingleton<ILectorReporteGorila, LectorReporteGorila>();
        servicios.AddSingleton<IEscritorSalidaViajes, EscritorSalidaViajes>();
        servicios.AddSingleton<IEscritorSalidaIncidencias, EscritorSalidaIncidencias>();
        servicios.AddSingleton<IEscritorArchivoControl, EscritorArchivoControl>();
        servicios.AddSingleton<IServicioDialogos, ServicioDialogosWpf>();

        // Casos de uso
        servicios.AddTransient<ProcesarTurnoViajes>();
        servicios.AddTransient<ProcesarTurnoIncidencias>();

        // VistaModelos
        servicios.AddTransient<InicioVistaModelo>();
        servicios.AddSingleton(proveedor => new ShellVistaModelo(
            proveedor.GetRequiredService<InicioVistaModelo>(),
            Environment.MachineName,
            VersionAplicacion()));

        return servicios.BuildServiceProvider();
    }

    private static string VersionAplicacion() =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
}
