using CommunityToolkit.Mvvm.ComponentModel;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Presentacion.Navegacion;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>Ventana principal: muestra la pantalla que indique el <see cref="Navegador"/> y la barra de estado.</summary>
public sealed partial class ShellVistaModelo : ObservableObject
{
    private readonly Navegador _navegador;
    private readonly ContextoSesion _contexto;

    public ShellVistaModelo(Navegador navegador, ContextoSesion contexto, string maquina, string version)
    {
        ArgumentNullException.ThrowIfNull(navegador);
        ArgumentNullException.ThrowIfNull(contexto);
        _navegador = navegador;
        _contexto = contexto;
        Maquina = maquina;
        Version = version;
        _navegador.Cambio += (_, _) => VistaModeloActual = _navegador.Actual;
        _contexto.Cambio += (_, _) => OnPropertyChanged(nameof(UsuarioActual));
        _vistaModeloActual = _navegador.Actual;
    }

    public string Titulo => $"CeMSe Reportes de Flota v{Version}";

    public string Maquina { get; }

    public string Version { get; }

    public string UsuarioActual
    {
        get
        {
            if (_contexto.Actual is { } sesion)
            {
                return $"{sesion.Usuario.NombreUsuario} ({Permisos.Nombre(sesion.Usuario.Nivel)})";
            }
            else
            {
                return "Sin sesión";
            }
        }
    }

    [ObservableProperty]
    private ObservableObject? _vistaModeloActual;
}
