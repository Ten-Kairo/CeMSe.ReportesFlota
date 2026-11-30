namespace CeMSe.ReportesFlota.Aplicacion.Puertos;

/// <summary>
/// No se pudo guardar un archivo (salida, control, usuarios.sec) aun después de reintentar: está abierto
/// en otro programa, la carpeta dejó de estar disponible o no hay permiso. El mensaje es apto para el usuario.
/// </summary>
public sealed class EscrituraFallidaException : Exception
{
    public EscrituraFallidaException()
    {
    }

    public EscrituraFallidaException(string message)
        : base(message)
    {
    }

    public EscrituraFallidaException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// El archivo de entrada no se puede usar: no existe, está bloqueado, no tiene las hojas
/// o columnas esperadas, etc. El mensaje es apto para mostrarse al usuario.
/// </summary>
public sealed class ArchivoEntradaInvalidoException : Exception
{
    public ArchivoEntradaInvalidoException()
    {
    }

    public ArchivoEntradaInvalidoException(string message)
        : base(message)
    {
    }

    public ArchivoEntradaInvalidoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
