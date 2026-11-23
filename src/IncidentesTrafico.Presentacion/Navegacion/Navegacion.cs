using CommunityToolkit.Mvvm.ComponentModel;
using IncidentesTrafico.Aplicacion.Seguridad;
using IncidentesTrafico.Presentacion.VistaModelos;

namespace IncidentesTrafico.Presentacion.Navegacion;

/// <summary>Crea VistaModelos con sus dependencias. La UI la implementa con el contenedor de servicios.</summary>
public interface IFabricaVistaModelos
{
    T Crear<T>()
        where T : ObservableObject;
}

/// <summary>Pantalla que se muestra en la ventana principal. El Shell la observa.</summary>
public sealed class Navegador
{
    public ObservableObject? Actual { get; private set; }

    public event EventHandler? Cambio;

    public void Mostrar(ObservableObject vistaModelo)
    {
        Actual = vistaModelo;
        Cambio?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// Decide qué pantalla sigue: primer uso, inicio de sesión, cambio obligatorio de contraseña,
/// reautorización de la máquina o la pantalla principal (docs/01 §5.1, §6.3, §6.4).
/// </summary>
public sealed class FlujoSesion(
    Navegador navegador, IFabricaVistaModelos fabrica, ConfiguracionInicial configuracionInicial, ContextoSesion contexto)
{
    public void IrAlInicio()
    {
        var diagnostico = configuracionInicial.Diagnosticar();
        navegador.Mostrar(diagnostico.Estado switch
        {
            EstadoArranque.SinConfiguracion or EstadoArranque.SinArchivoUsuarios => fabrica.Crear<PrimerUsoVistaModelo>(),
            EstadoArranque.FaltaArchivoUsuarios => new ArchivoUsuariosFaltanteVistaModelo(diagnostico.Detalle ?? string.Empty, this),
            EstadoArranque.ArchivoInvalido => new ArchivoInvalidoVistaModelo(diagnostico.Detalle ?? string.Empty, this),
            _ => fabrica.Crear<InicioSesionVistaModelo>(),
        });
    }

    /// <summary>Asistente de primer uso en modo reinstalación: exige confirmar y queda en la auditoría anterior.</summary>
    public void IrAReinstalacion() => navegador.Mostrar(fabrica.Crear<PrimerUsoVistaModelo>());

    public void TrasIniciarSesion(ResultadoInicioSesion resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        if (resultado.SoloReautorizacion)
        {
            navegador.Mostrar(fabrica.Crear<ReautorizarMaquinaVistaModelo>());
        }
        else if (resultado.DebeCambiarContrasena)
        {
            var cambio = fabrica.Crear<CambioContrasenaVistaModelo>();
            cambio.HacerObligatorio();
            navegador.Mostrar(cambio);
        }
        else
        {
            IrAPrincipal();
        }
    }

    public void IrAPrincipal() => navegador.Mostrar(fabrica.Crear<PrincipalVistaModelo>());

    public void MostrarClaveRecuperacion(ClaveRecuperacion clave) =>
        navegador.Mostrar(new ClaveRecuperacionVistaModelo(clave, this));

    public void MostrarRecuperacionDeAcceso() => navegador.Mostrar(fabrica.Crear<RecuperacionAccesoVistaModelo>());

    public void CerrarSesion()
    {
        contexto.Cerrar();
        IrAlInicio();
    }
}
