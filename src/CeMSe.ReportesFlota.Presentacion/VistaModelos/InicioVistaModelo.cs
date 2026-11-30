using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>Pantalla de inicio dentro de la sesión. Al Administrador le muestra los avisos pendientes.</summary>
public sealed class InicioVistaModelo : ObservableObject
{
    public InicioVistaModelo(AvisosAdministrador avisos)
    {
        ArgumentNullException.ThrowIfNull(avisos);
        foreach (var aviso in avisos.Obtener())
        {
            Avisos.Add(aviso);
        }
    }

    public string Mensaje { get; } =
        "Elige un proceso en el menú para generar su salida: Viajes o Incidencias por turno, o Salud de equipo en cualquier momento.";

    public ObservableCollection<string> Avisos { get; } = [];

    public bool HayAvisos => Avisos.Count > 0;
}
