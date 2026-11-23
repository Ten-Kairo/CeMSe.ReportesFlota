using CommunityToolkit.Mvvm.ComponentModel;

namespace IncidentesTrafico.Presentacion.VistaModelos;

/// <summary>Pantalla de inicio provisional mientras se construyen los módulos.</summary>
public sealed class InicioVistaModelo : ObservableObject
{
    public string Mensaje { get; } =
        "Base de la aplicación lista. El motor de reglas de Viajes e Incidencias ya está implementado; " +
        "las pantallas de proceso, auditoría y usuarios llegan en las siguientes fases.";
}
