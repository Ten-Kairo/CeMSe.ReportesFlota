using CommunityToolkit.Mvvm.ComponentModel;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Presentacion.VistaModelos;

namespace CeMSe.ReportesFlota.Presentacion.Navegacion;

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
    Navegador navegador,
    IFabricaVistaModelos fabrica,
    ConfiguracionInicial configuracionInicial,
    ContextoSesion contexto,
    SalidaSesion salida,
    ControlInactividad inactividad)
{
    public const string MensajeInactividad =
        "La sesión se cerró por inactividad (15 minutos). Vuelve a iniciar sesión.";

    public void IrAlInicio()
    {
        var diagnostico = configuracionInicial.Diagnosticar();
        var detalle = string.Empty;
        if (diagnostico.Detalle is not null)
        {
            detalle = diagnostico.Detalle;
        }

        switch (diagnostico.Estado)
        {
            case EstadoArranque.SinConfiguracion:
            case EstadoArranque.SinArchivoUsuarios:
                navegador.Mostrar(fabrica.Crear<PrimerUsoVistaModelo>());
                break;
            case EstadoArranque.FaltaArchivoUsuarios:
                navegador.Mostrar(new ArchivoUsuariosFaltanteVistaModelo(detalle, this));
                break;
            case EstadoArranque.ArchivoInvalido:
                navegador.Mostrar(new ArchivoInvalidoVistaModelo(detalle, this));
                break;
            default:
                navegador.Mostrar(fabrica.Crear<InicioSesionVistaModelo>());
                break;
        }
    }

    /// <summary>Asistente de primer uso en modo reinstalación: exige confirmar y queda en la auditoría anterior.</summary>
    public void IrAReinstalacion() => navegador.Mostrar(fabrica.Crear<PrimerUsoVistaModelo>());

    public void TrasIniciarSesion(ResultadoInicioSesion resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        inactividad.RegistrarActividad();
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
        salida.Cerrar(MotivoCierre.Usuario);
        IrAlInicio();
    }

    /// <summary>La UI la llama periódicamente: si la sesión venció, la cierra y vuelve al inicio de sesión con el aviso.</summary>
    public void RevisarInactividad()
    {
        if (contexto.Actual is null || !inactividad.Vencio())
        {
            return;
        }

        salida.Cerrar(MotivoCierre.Inactividad);
        IrAlInicio();
        if (navegador.Actual is InicioSesionVistaModelo inicio)
        {
            inicio.Mensaje = MensajeInactividad;
        }
    }

    /// <summary>Al cerrar la aplicación con la sesión abierta.</summary>
    public void AlSalir() => salida.Cerrar(MotivoCierre.SalidaDeLaAplicacion);
}
