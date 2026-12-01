using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Puertos;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

public enum MotivoCierre
{
    /// <summary>El usuario pulsó "Cerrar sesión".</summary>
    Usuario,

    /// <summary>Pasó el tiempo sin actividad (docs/01 §5.2): la cuenta de Windows es compartida.</summary>
    Inactividad,

    /// <summary>Se cerró la aplicación con la sesión abierta.</summary>
    SalidaDeLaAplicacion,
}

/// <summary>Cierra la sesión, borra las claves de memoria y registra <c>CierreSesion</c> con el motivo.</summary>
public sealed class SalidaSesion(ContextoSesion contexto, IRegistroAuditoria auditoria, IEquipo equipo, IReloj reloj)
{
    private readonly RegistradorEventos _eventos = new(auditoria, equipo, reloj);

    public void Cerrar(MotivoCierre motivo)
    {
        if (contexto.Actual is not { } sesion)
        {
            return;
        }

        _eventos.Registrar(AccionesAuditoria.CierreSesion, sesion.Usuario.NombreUsuario, ("Motivo", Texto(motivo)));
        contexto.Cerrar();
    }

    private static string Texto(MotivoCierre motivo)
    {
        switch (motivo)
        {
            case MotivoCierre.Usuario:
                return "Cerrada por el usuario";
            case MotivoCierre.Inactividad:
                return "Inactividad";
            case MotivoCierre.SalidaDeLaAplicacion:
                return "Se cerró la aplicación";
            default:
                return motivo.ToString();
        }
    }
}
