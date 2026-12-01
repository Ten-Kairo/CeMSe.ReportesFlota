using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Presentacion.Servicios;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>Una carpeta de la aplicación con su botón "Abrir".</summary>
public sealed partial class FilaUbicacion(UbicacionArchivos ubicacion, IServicioDialogos dialogos) : ObservableObject
{
    public string Nombre { get; } = ubicacion.Nombre;

    public string Contenido { get; } = ubicacion.Contenido;

    public string Ruta { get; } = TextoRuta(ubicacion);

    public string Estado { get; } = TextoEstado(ubicacion);

    public bool PuedeAbrir => ubicacion is { Ruta: not null, Existe: true };

    [RelayCommand(CanExecute = nameof(PuedeAbrir))]
    private void Abrir() => dialogos.AbrirCarpeta(ubicacion.Ruta!);

    private static string TextoRuta(UbicacionArchivos ubicacion)
    {
        if (ubicacion.Ruta is null)
        {
            return "(sin configurar)";
        }
        else
        {
            return ubicacion.Ruta;
        }
    }

    private static string TextoEstado(UbicacionArchivos ubicacion)
    {
        if (ubicacion.Ruta is null)
        {
            return "Sin configurar";
        }
        else if (!ubicacion.Existe)
        {
            return "No disponible (¿OneDrive o la red desconectados?)";
        }
        else
        {
            return string.Empty;
        }
    }
}

/// <summary>
/// Módulo "Archivos del programa" (solo Administrador): dónde están el ejecutable, usuarios.sec,
/// la auditoría y los datos locales de %LOCALAPPDATA%, con un botón para abrir cada carpeta.
/// </summary>
public sealed partial class ArchivosProgramaVistaModelo : FormularioVistaModelo
{
    private readonly ConsultaUbicaciones _consulta;
    private readonly CambioCarpetaAuditoria _cambioAuditoria;
    private readonly IServicioDialogos _dialogos;
    private readonly ActualizacionExe? _actualizacion;

    public ArchivosProgramaVistaModelo(
        ConsultaUbicaciones consulta, CambioCarpetaAuditoria cambioAuditoria, IServicioDialogos dialogos,
        ActualizacionExe? actualizacion = null)
    {
        _consulta = consulta;
        _cambioAuditoria = cambioAuditoria;
        _dialogos = dialogos;
        _actualizacion = actualizacion;
        Recargar();
    }

    /// <summary>Carpeta del exe más reciente, o "Sin establecer" (entonces no se compara el exe).</summary>
    [ObservableProperty]
    private string _carpetaExeReciente = string.Empty;

    /// <summary>Resultado de comparar este exe con el de esa carpeta.</summary>
    [ObservableProperty]
    private string _estadoExeReciente = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(VaciarCarpetaExeCommand))]
    private bool _hayCarpetaExe;

    /// <summary>Errores de la sección de la carpeta del exe: se muestran en esa sección, no arriba de la pantalla.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErroresExe))]
    private string _erroresExe = string.Empty;

    [ObservableProperty]
    private string _mensajeExe = string.Empty;

    public bool HayErroresExe => ErroresExe.Length > 0;

    private bool MostrarExe(ResultadoOperacion resultado)
    {
        ErroresExe = string.Join(Environment.NewLine, resultado.Errores);
        return resultado.Exitoso;
    }

    [RelayCommand]
    private void ElegirCarpetaExe()
    {
        if (_actualizacion is null || _dialogos.SeleccionarCarpeta("Carpeta de SharePoint donde se dejará el exe más reciente") is not { } carpeta)
        {
            return;
        }

        MensajeExe = string.Empty;
        if (!MostrarExe(_actualizacion.Validar(carpeta)))
        {
            return;
        }

        var resultado = _actualizacion.Cambiar(carpeta);
        Recargar();
        if (MostrarExe(resultado))
        {
            MensajeExe = "Listo: cada máquina comparará su exe con el de esta carpeta al entrar.";
        }
    }

    [RelayCommand(CanExecute = nameof(HayCarpetaExe))]
    private void VaciarCarpetaExe()
    {
        if (_actualizacion is null || !_dialogos.Confirmar("Carpeta del exe más reciente",
                "Las máquinas dejarán de comparar su exe con el de la carpeta. ¿Continuar?"))
        {
            return;
        }

        MensajeExe = string.Empty;
        var resultado = _actualizacion.Cambiar(null);
        Recargar();
        if (MostrarExe(resultado))
        {
            MensajeExe = "Se quitó la carpeta del exe más reciente: ya no se compara el exe.";
        }
    }

    private void MostrarActualizacion()
    {
        if (_actualizacion is null || _actualizacion.Revisar() is not { Carpeta: not null } revision)
        {
            HayCarpetaExe = false;
            CarpetaExeReciente = "Sin establecer: no se compara el exe.";
            EstadoExeReciente = string.Empty;
            return;
        }

        HayCarpetaExe = true;
        CarpetaExeReciente = revision.Carpeta;
        switch (revision.Estado)
        {
            case EstadoActualizacion.AlDia:
                var version = "?";
                if (revision.VersionCarpeta is not null)
                {
                    version = revision.VersionCarpeta;
                }

                EstadoExeReciente = $"Este exe es idéntico al de la carpeta (versión {version}).";
                break;
            case EstadoActualizacion.Distinto:
                EstadoExeReciente = revision.Aviso!;
                break;
            case EstadoActualizacion.SinExeEnCarpeta:
                if (revision.Aviso is not null)
                {
                    EstadoExeReciente = revision.Aviso;
                }
                else
                {
                    EstadoExeReciente = $"No se encontró {ActualizacionExe.NombreExe} en la carpeta.";
                }

                break;
            default:
                EstadoExeReciente = string.Empty;
                break;
        }
    }

    /// <summary>Mueve el log de auditoría a otra carpeta (por ejemplo, una de SharePoint solo para auditoría).</summary>
    [RelayCommand]
    private void CambiarCarpetaAuditoria()
    {
        if (_dialogos.SeleccionarCarpeta("Carpeta nueva para el log de auditoría") is not { } carpeta)
        {
            return;
        }

        Limpiar();
        if (!Mostrar(_cambioAuditoria.Validar(carpeta)))
        {
            return; // se explica sin preguntar por un cambio que no se puede hacer
        }

        if (!_dialogos.Confirmar("Carpeta de auditoría",
                $"El log de auditoría se moverá completo a:{Environment.NewLine}{carpeta}{Environment.NewLine}{Environment.NewLine}" +
                "El cambio quedará registrado en la auditoría. ¿Continuar?"))
        {
            return;
        }

        var resultado = _cambioAuditoria.Cambiar(carpeta);
        Recargar();
        if (Mostrar(resultado))
        {
            Mensaje = $"La auditoría ahora está en {carpeta}.";
        }
    }

    public ObservableCollection<FilaUbicacion> Ubicaciones { get; } = [];

    [RelayCommand]
    private void Recargar()
    {
        Limpiar();
        MostrarActualizacion();
        Ubicaciones.Clear();
        var resultado = _consulta.Listar();
        if (Mostrar(resultado))
        {
            foreach (var ubicacion in resultado.Valor!)
            {
                Ubicaciones.Add(new FilaUbicacion(ubicacion, _dialogos));
            }
        }
    }
}
