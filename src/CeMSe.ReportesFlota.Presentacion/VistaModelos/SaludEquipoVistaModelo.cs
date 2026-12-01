using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Salud;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using CeMSe.ReportesFlota.Presentacion.Servicios;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>
/// Salud de equipo (docs/06): reporte de GPS y de cámaras, carpeta de salida y ejecución en segundo plano.
/// Se ejecuta en cualquier momento y por cualquier nivel.
/// </summary>
public sealed partial class SaludEquipoVistaModelo(
    ProcesarSaludEquipo proceso,
    IServicioDialogos dialogos,
    RegistroTrabajo registro,
    ControlInactividad inactividad,
    IPreferencias preferencias) : FormularioVistaModelo
{
    private const string FiltroExcel = "Libros de Excel (*.xlsx)|*.xlsx";

    [ObservableProperty]
    private string _rutaGps = string.Empty;

    [ObservableProperty]
    private string _rutaCamaras = string.Empty;

    [ObservableProperty]
    private string _rutaBodega = string.Empty;

    [ObservableProperty]
    private string _carpetaSalida = CarpetaGuardada(preferencias);

    /// <summary>La última carpeta de salida de Salud de equipo, o vacía.</summary>
    private static string CarpetaGuardada(IPreferencias preferencias)
    {
        var carpeta = preferencias.CarpetaSalida(ProcesarSaludEquipo.NombreProceso);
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

    public ObservableCollection<string> Avisos { get; } = [];

    [RelayCommand]
    private void ElegirGps()
    {
        if (dialogos.SeleccionarArchivos("Reporte de GPS (Nacional … Ultima Posicion)", FiltroExcel).FirstOrDefault() is { } ruta)
        {
            RutaGps = ruta;
        }
    }

    [RelayCommand]
    private void ElegirCamaras()
    {
        if (dialogos.SeleccionarArchivos("Reporte de cámaras (La última información en línea)", FiltroExcel).FirstOrDefault() is { } ruta)
        {
            RutaCamaras = ruta;
        }
    }

    [RelayCommand]
    private void ElegirBodega()
    {
        if (dialogos.SeleccionarArchivos("Reporte de utilización de flotilla (Bodegas MByL)", FiltroExcel).FirstOrDefault() is { } ruta)
        {
            RutaBodega = ruta;
        }
    }

    [RelayCommand]
    private void ElegirCarpetaSalida()
    {
        if (dialogos.SeleccionarCarpeta("Carpeta de salida de Salud de equipo") is { } carpeta)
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
        var faltantes = new List<string>();
        if (string.IsNullOrWhiteSpace(RutaGps))
        {
            faltantes.Add("Elige el reporte de GPS.");
        }

        if (string.IsNullOrWhiteSpace(RutaCamaras))
        {
            faltantes.Add("Elige el reporte de cámaras.");
        }

        if (string.IsNullOrWhiteSpace(RutaBodega))
        {
            faltantes.Add("Elige el reporte de utilización de flotilla (bodega).");
        }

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
        using var ocupado = inactividad.Ocupado();
        try
        {
            var solicitud = new SolicitudSaludEquipo(RutaGps, RutaCamaras, RutaBodega, CarpetaSalida, ReemplazarExistente);
            var resultado = await Task.Run(() => proceso.Ejecutar(solicitud)).ConfigureAwait(true);
            Mostrar(resultado);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Errores = $"No se pudo leer o escribir un archivo: {ex.Message}";
        }
        finally
        {
            Procesando = false;
        }
    }

    private void Mostrar(ResultadoSaludEquipo resultado)
    {
        if (!resultado.Exitoso || resultado.Datos is not { } datos)
        {
            Errores = string.Join(Environment.NewLine, resultado.Errores);
            return;
        }

        registro.SaludEquipoProcesado(resultado, [RutaGps, RutaCamaras, RutaBodega]);
        preferencias.GuardarCarpetaSalida(ProcesarSaludEquipo.NombreProceso, CarpetaSalida);
        var optimas = datos.Registros.Count(r => r.EstadoGeneral == EstadoGeneral.Optimo);
        Resultado =
            $"{datos.Registros.Count:N0} unidad(es): {optimas:N0} en estado Óptimo y {datos.Registros.Count - optimas:N0} sujetas a revisión." +
            $"{Environment.NewLine}{datos.Registros.Count(r => r.Lugar == LugarUnidad.EnBodega):N0} en bodega " +
            $"({datos.Registros.Count(r => r.EstadoVehiculo == EstadoVehiculo.EnBodegaOciosa):N0} ociosas), " +
            $"{datos.Registros.Count(r => r.EstadoVehiculo == EstadoVehiculo.MasDeCincoDiasFuera):N0} con más de 5 días fuera de base." +
            $"{Environment.NewLine}Salida: {resultado.RutaSalida}";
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
            Mensaje = "Listo, con avisos.";
        }
    }
}
