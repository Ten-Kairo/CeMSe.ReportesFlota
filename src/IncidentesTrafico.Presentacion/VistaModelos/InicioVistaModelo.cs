using CommunityToolkit.Mvvm.ComponentModel;

namespace IncidentesTrafico.Presentacion.VistaModelos;

/// <summary>Pantalla de inicio dentro de la sesión.</summary>
public sealed class InicioVistaModelo : ObservableObject
{
    public string Mensaje { get; } =
        "Elige un proceso en el menú (Viajes o Incidencias) para generar la salida de un turno. " +
        "Cada turno procesado queda registrado en la auditoría.";
}
