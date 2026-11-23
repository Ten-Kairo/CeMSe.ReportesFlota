using CommunityToolkit.Mvvm.ComponentModel;

namespace IncidentesTrafico.Presentacion.VistaModelos;

/// <summary>
/// Ventana principal: expone el módulo activo y los datos de la barra de estado.
/// Por ahora solo muestra el módulo de inicio; los módulos de Proceso, Auditoría y Usuarios
/// se agregan en las fases siguientes (docs/01-plan-diseno.md §8).
/// </summary>
public sealed partial class ShellVistaModelo : ObservableObject
{
    public ShellVistaModelo(InicioVistaModelo inicio, string maquina, string version)
    {
        ArgumentNullException.ThrowIfNull(inicio);
        _vistaModeloActual = inicio;
        Maquina = maquina;
        Version = version;
    }

    public string Titulo => $"IncidentesTrafico v{Version}";

    public string Maquina { get; }

    public string Version { get; }

    [ObservableProperty]
    private ObservableObject _vistaModeloActual;
}
