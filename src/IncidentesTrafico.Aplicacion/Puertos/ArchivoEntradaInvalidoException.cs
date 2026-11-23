namespace IncidentesTrafico.Aplicacion.Puertos;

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
