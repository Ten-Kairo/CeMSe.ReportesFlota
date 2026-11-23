using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using IncidentesTrafico.Aplicacion.Seguridad;

namespace IncidentesTrafico.Presentacion.VistaModelos;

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
        "Elige un proceso en el menú (Viajes o Incidencias) para generar la salida de un turno. " +
        "Cada turno procesado queda registrado en la auditoría.";

    public ObservableCollection<string> Avisos { get; } = [];

    public bool HayAvisos => Avisos.Count > 0;
}
