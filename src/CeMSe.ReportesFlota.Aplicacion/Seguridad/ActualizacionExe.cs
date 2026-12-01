using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

/// <summary>
/// Carpeta (opcional) donde el Administrador deja el exe más reciente. Es compartida: la leen todas las máquinas.
/// La implementación la guarda junto a usuarios.sec, relativa a esa carpeta.
/// </summary>
public interface IConfiguracionActualizacion
{
    /// <summary>Ruta completa de la carpeta en esta máquina; null si no está establecida.</summary>
    string? Carpeta();

    /// <summary>null quita la configuración: la aplicación deja de comparar su exe.</summary>
    void Guardar(string? carpeta);
}

/// <summary>El exe que se está ejecutando y los datos de otro exe.</summary>
public interface IInspectorExe
{
    /// <summary>Ruta del exe que se está ejecutando.</summary>
    string? RutaPropia();

    /// <summary>Versión del archivo (MAYOR.MENOR.PARCHE) o null si no se puede leer.</summary>
    string? Version(string ruta);
}

/// <summary>Resultado de comparar el exe propio con el de la carpeta de actualización.</summary>
public enum EstadoActualizacion
{
    /// <summary>No hay carpeta establecida: la aplicación no compara (como antes).</summary>
    SinConfigurar,

    /// <summary>El exe es idéntico (mismo SHA-256) al de la carpeta.</summary>
    AlDia,

    /// <summary>El exe es distinto del de la carpeta: hay que reemplazarlo.</summary>
    Distinto,

    /// <summary>La carpeta no tiene el exe o no está disponible: se avisa al Administrador.</summary>
    SinExeEnCarpeta,
}

public sealed record RevisionActualizacion(EstadoActualizacion Estado, string? Carpeta, string? VersionCarpeta, string? Aviso);

/// <summary>
/// Compara el exe propio con el de la carpeta de actualización por su huella SHA-256 (no por la versión: dos compilaciones
/// con el mismo número también se detectan). El Administrador establece o vacía la carpeta; el cambio queda en la auditoría.
/// </summary>
public sealed class ActualizacionExe(
    IConfiguracionActualizacion configuracion,
    IInspectorExe inspector,
    IHuellaArchivos huellas,
    ISistemaArchivos sistemaArchivos,
    ContextoSesion contexto,
    IRegistroAuditoria auditoria,
    IEquipo equipo,
    IReloj reloj)
{
    public const string NombreExe = "CeMSe.ReportesFlota.exe";

    private readonly RegistradorEventos _eventos = new(auditoria, equipo, reloj);

    /// <summary>La carpeta establecida, o null.</summary>
    public string? CarpetaActual()
    {
        try
        {
            return configuracion.Carpeta();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Revisa la carpeta sin guardar nada; null o vacía es válida (quita la configuración).</summary>
    public ResultadoOperacion Validar(string? carpeta)
    {
        if (string.IsNullOrWhiteSpace(carpeta))
        {
            return ResultadoOperacion.Correcto;
        }
        else if (sistemaArchivos.ProblemaParaEscribir(carpeta) is { } problema)
        {
            return ResultadoOperacion.Fallido(problema);
        }
        else
        {
            return ResultadoOperacion.Correcto;
        }
    }

    /// <summary>Establece la carpeta, o la quita con null. Solo el Administrador, salvo en la configuración inicial.</summary>
    public ResultadoOperacion Cambiar(string? carpeta, bool configuracionInicial = false)
    {
        if (!configuracionInicial && contexto.Actual?.Puede(Permiso.VerArchivosDelPrograma) != true)
        {
            return ResultadoOperacion.Fallido("Solo el Administrador puede cambiar la carpeta del exe más reciente.");
        }

        if (Validar(carpeta) is { Exitoso: false } error)
        {
            return error;
        }

        string? nueva;
        if (string.IsNullOrWhiteSpace(carpeta))
        {
            nueva = null;
        }
        else
        {
            nueva = Path.GetFullPath(carpeta);
        }

        var anterior = CarpetaActual();
        try
        {
            configuracion.Guardar(nueva);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EscrituraFallidaException)
        {
            return ResultadoOperacion.Fallido($"No se pudo guardar la carpeta del exe más reciente. {ex.Message}");
        }

        var usuario = "(configuración inicial)";
        if (contexto.Actual is { } sesion)
        {
            usuario = sesion.Usuario.NombreUsuario;
        }

        _eventos.Registrar(AccionesAuditoria.CarpetaActualizacionCambiada, usuario,
            ("CarpetaAnterior", TextoONinguna(anterior)), ("CarpetaNueva", TextoONinguna(nueva)));
        return ResultadoOperacion.Correcto;
    }

    private static string TextoONinguna(string? carpeta)
    {
        if (carpeta is null)
        {
            return "(ninguna)";
        }
        else
        {
            return carpeta;
        }
    }

    /// <summary>Compara el exe propio con el de la carpeta. Si algo no se puede leer, no impide trabajar.</summary>
    public RevisionActualizacion Revisar()
    {
        if (CarpetaActual() is not { } carpeta)
        {
            return new(EstadoActualizacion.SinConfigurar, null, null, null);
        }

        var esAdministrador = contexto.Actual?.Puede(Permiso.VerArchivosDelPrograma) == true;
        var rutaCarpeta = Path.Combine(carpeta, NombreExe);
        try
        {
            if (!sistemaArchivos.Existe(rutaCarpeta) || inspector.RutaPropia() is not { } propia)
            {
                string? avisoFalta = null;
                if (esAdministrador)
                {
                    avisoFalta = $"No se encontró {NombreExe} en la carpeta del exe más reciente ({carpeta}). Cópialo ahí para que las " +
                                 "máquinas puedan comparar su versión, o vacía la carpeta en \"Archivos del programa\".";
                }

                return new(EstadoActualizacion.SinExeEnCarpeta, carpeta, null, avisoFalta);
            }

            var version = inspector.Version(rutaCarpeta);
            if (string.Equals(huellas.Calcular([propia]), huellas.Calcular([rutaCarpeta]), StringComparison.Ordinal))
            {
                return new(EstadoActualizacion.AlDia, carpeta, version, null);
            }

            var propiaVersion = equipo.VersionAplicacion;
            var versionCarpeta = "desconocida";
            if (version is not null)
            {
                versionCarpeta = version;
            }

            return new(EstadoActualizacion.Distinto, carpeta, version,
                $"Hay un exe distinto en la carpeta del exe más reciente (versión {versionCarpeta}; esta es la " +
                $"{propiaVersion}). Cierra la aplicación y reemplaza este exe por el de:{Environment.NewLine}{rutaCarpeta}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            string? avisoError = null;
            if (esAdministrador)
            {
                avisoError = $"No se pudo leer la carpeta del exe más reciente ({carpeta}): {ex.Message}";
            }

            return new(EstadoActualizacion.SinExeEnCarpeta, carpeta, null, avisoError);
        }
    }
}
