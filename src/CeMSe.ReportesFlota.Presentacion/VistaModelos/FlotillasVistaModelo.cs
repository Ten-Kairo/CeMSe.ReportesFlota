using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Dominio.Salud;
using CeMSe.ReportesFlota.Presentacion.Servicios;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>
/// Módulo "Flotillas" (Auditor y Administrador): muestra el catálogo en una tabla y lo reemplaza completo desde un Excel
/// con la hoja "Flotillas" (Clave, Flotilla, Dirección, Región, Plaza), con confirmación.
/// </summary>
public sealed partial class FlotillasVistaModelo : FormularioVistaModelo
{
    private readonly GestionFlotillas _gestion;
    private readonly IServicioDialogos _dialogos;

    public FlotillasVistaModelo(GestionFlotillas gestion, IServicioDialogos dialogos)
    {
        _gestion = gestion;
        _dialogos = dialogos;
        PuedeReemplazar = gestion.PuedeReemplazar;
        Recargar();
    }

    /// <summary>Si quien está en sesión puede reemplazar el catálogo (Auditor y Administrador).</summary>
    public bool PuedeReemplazar { get; }

    public ObservableCollection<Flotilla> Flotillas { get; } = [];

    [ObservableProperty]
    private string _resumen = string.Empty;

    [RelayCommand]
    private void Recargar()
    {
        Limpiar();
        Flotillas.Clear();
        var resultado = _gestion.Listar();
        if (!Mostrar(resultado))
        {
            Resumen = string.Empty;
            return;
        }

        foreach (var f in resultado.Valor!.Flotillas)
        {
            Flotillas.Add(f);
        }

        Resumen = $"{Flotillas.Count} flotilla(s). La flotilla de cada unidad sale de la clave que sigue a su número en el nombre del GPS.";
    }

    [RelayCommand]
    private void Reemplazar()
    {
        if (_dialogos.SeleccionarArchivos("Excel con la hoja Flotillas", "Libros de Excel (*.xlsx)|*.xlsx").FirstOrDefault() is not { } ruta)
        {
            return;
        }

        Limpiar();
        var leido = _gestion.LeerArchivo(ruta);
        if (!Mostrar(leido))
        {
            return; // se explica sin preguntar por un archivo que no sirve
        }

        var nuevas = leido.Valor!;
        if (!_dialogos.Confirmar("Flotillas",
                $"Se reemplazará el catálogo actual ({Flotillas.Count} flotillas) por el de \"{Path.GetFileName(ruta)}\" ({nuevas.Count} flotillas). ¿Continuar?"))
        {
            Mensaje = "Reemplazo cancelado: el catálogo no cambió.";
            return;
        }

        if (Mostrar(_gestion.Reemplazar(nuevas, ruta)))
        {
            Recargar();
            Mensaje = $"Catálogo reemplazado: {nuevas.Count} flotilla(s).";
        }
    }
}
