using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

/// <summary>Sesión activa. Las claves desbloqueadas viven aquí y se borran al cerrar sesión.</summary>
public sealed class Sesion : IDisposable
{
    internal Sesion(Usuario usuario, LlavesUsuario llaves, bool soloReautorizacion)
    {
        Usuario = usuario;
        Llaves = llaves;
        SoloReautorizacion = soloReautorizacion;
    }

    public Usuario Usuario { get; }

    public bool SoloReautorizacion { get; }

    internal LlavesUsuario Llaves { get; }

    public bool Puede(Permiso permiso) => !SoloReautorizacion && Permisos.Tiene(Usuario.Nivel, permiso);

    public void Dispose() => Llaves.Dispose();
}

/// <summary>Guarda la sesión actual de la aplicación (una sola, porque hay una sola instancia).</summary>
public sealed class ContextoSesion
{
    public Sesion? Actual { get; private set; }

    public event EventHandler? Cambio;

    internal void Iniciar(Sesion sesion)
    {
        Cerrar();
        Actual = sesion;
        Cambio?.Invoke(this, EventArgs.Empty);
    }

    public void Cerrar()
    {
        if (Actual is null)
        {
            return;
        }

        Actual.Dispose();
        Actual = null;
        Cambio?.Invoke(this, EventArgs.Empty);
    }
}
