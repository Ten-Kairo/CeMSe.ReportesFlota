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
    private readonly CambioCarpetaAuditoria _cambioAuditoria;
    private readonly IServicioDialogos _dialogos;

    public ArchivosProgramaVistaModelo(
        ConsultaUbicaciones consulta, CambioCarpetaAuditoria cambioAuditoria, IServicioDialogos dialogos)
    {
        _consulta = consulta;
        _cambioAuditoria = cambioAuditoria;
        _dialogos = dialogos;
        Recargar();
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
