using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IncidentesTrafico.Aplicacion.Seguridad;
using IncidentesTrafico.Presentacion.Servicios;

namespace IncidentesTrafico.Presentacion.VistaModelos;

/// <summary>Una carpeta de la aplicación con su botón "Abrir".</summary>
public sealed partial class FilaUbicacion(UbicacionArchivos ubicacion, IServicioDialogos dialogos) : ObservableObject
{
    public string Nombre { get; } = ubicacion.Nombre;

    public string Contenido { get; } = ubicacion.Contenido;

    public string Ruta { get; } = ubicacion.Ruta ?? "(sin configurar)";

    public string Estado { get; } = ubicacion switch
    {
        { Ruta: null } => "Sin configurar",
        { Existe: false } => "No disponible (¿OneDrive o la red desconectados?)",
        _ => string.Empty,
    };

    public bool PuedeAbrir => ubicacion is { Ruta: not null, Existe: true };

    [RelayCommand(CanExecute = nameof(PuedeAbrir))]
    private void Abrir() => dialogos.AbrirCarpeta(ubicacion.Ruta!);
}

/// <summary>
/// Módulo "Archivos del programa" (solo Administrador): dónde están el ejecutable, usuarios.sec,
/// la auditoría y los datos locales de %LOCALAPPDATA%, con un botón para abrir cada carpeta.
/// </summary>
public sealed partial class ArchivosProgramaVistaModelo : FormularioVistaModelo
{
    private readonly ConsultaUbicaciones _consulta;
    private readonly IServicioDialogos _dialogos;

    public ArchivosProgramaVistaModelo(ConsultaUbicaciones consulta, IServicioDialogos dialogos)
    {
        _consulta = consulta;
        _dialogos = dialogos;
        Recargar();
    }

    public ObservableCollection<FilaUbicacion> Ubicaciones { get; } = [];

    [RelayCommand]
    private void Recargar()
    {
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
