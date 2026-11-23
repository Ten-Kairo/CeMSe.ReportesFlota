using CommunityToolkit.Mvvm.ComponentModel;

namespace IncidentesTrafico.Presentacion.VistaModelos;

/// <summary>Pantalla de inicio provisional dentro de la sesión, mientras se construye el módulo de proceso.</summary>
public sealed class InicioVistaModelo : ObservableObject
{
    public string Mensaje { get; } =
        "El motor de reglas de Viajes e Incidencias y la seguridad ya están listos. " +
        "Las pantallas de proceso y de auditoría llegan en las siguientes fases.";
}
