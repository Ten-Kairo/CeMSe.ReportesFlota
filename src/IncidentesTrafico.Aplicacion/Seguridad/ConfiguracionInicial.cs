using IncidentesTrafico.Aplicacion.Puertos;
using IncidentesTrafico.Dominio.Seguridad;

namespace IncidentesTrafico.Aplicacion.Seguridad;

public sealed record SolicitudPrimerAdministrador(
    string? CarpetaArchivoUsuarios,
    string NombreUsuario,
    string NombreCompleto,
    string Contrasena,
    string Confirmacion);

/// <summary>Arranque y asistente de primer uso (D-28, docs/01 §6.3).</summary>
public sealed class ConfiguracionInicial(
    IConfiguracion configuracion,
    IRepositorioUsuarios repositorio,
    IEquipo equipo,
    IReloj reloj,
    ISistemaArchivos sistemaArchivos)
{
    public const string NombreArchivoUsuarios = "usuarios.sec";
    private const string AutorInicial = "(configuración inicial)";

    public DiagnosticoArranque Diagnosticar()
    {
        if (configuracion.Cargar() is null)
        {
            return new DiagnosticoArranque(EstadoArranque.SinConfiguracion, null);
        }

        if (!repositorio.Existe())
        {
            return new DiagnosticoArranque(EstadoArranque.SinArchivoUsuarios, null);
        }

        try
        {
            repositorio.Cargar();
            return new DiagnosticoArranque(EstadoArranque.Listo, null);
        }
        catch (ArchivoUsuariosInvalidoException ex)
        {
            return new DiagnosticoArranque(EstadoArranque.ArchivoInvalido, ex.Message);
        }
    }

    public ResultadoOperacion<ClaveRecuperacion> CrearPrimerAdministrador(SolicitudPrimerAdministrador solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var errores = ValidacionesUsuario.ValidarAlta(
            solicitud.NombreUsuario, solicitud.NombreCompleto, solicitud.Contrasena, solicitud.Confirmacion);
        var configuracionActual = configuracion.Cargar();
        if (configuracionActual is null)
        {
            if (string.IsNullOrWhiteSpace(solicitud.CarpetaArchivoUsuarios))
            {
                errores.Add("Elige la carpeta de SharePoint donde se guardará el archivo de usuarios.");
            }
            else if (sistemaArchivos.ProblemaParaEscribir(solicitud.CarpetaArchivoUsuarios) is { } problema)
            {
                errores.Add(problema);
            }
        }

        if (errores.Count > 0)
        {
            return Resultado.Fallido<ClaveRecuperacion>(errores);
        }

        if (configuracionActual is null)
        {
            var ruta = Path.Combine(solicitud.CarpetaArchivoUsuarios!, NombreArchivoUsuarios);
            configuracion.Guardar(new ConfiguracionAplicacion(ruta, null));
        }

        if (repositorio.Existe())
        {
            return Resultado.Fallido<ClaveRecuperacion>(
                "Ya existe un archivo de usuarios en esa ubicación. Inicia sesión o elige otra carpeta.");
        }

        var administrador = new Usuario(
            Guid.NewGuid(),
            PoliticaNombreUsuario.Normalizar(solicitud.NombreUsuario),
            solicitud.NombreCompleto.Trim(),
            NivelAcceso.Administrador,
            Activo: true,
            reloj.Ahora,
            AutorInicial);

        try
        {
            return Resultado.Con(repositorio.Inicializar(administrador, solicitud.Contrasena, equipo.NombreMaquina));
        }
        catch (Exception ex) when (ex is EscrituraFallidaException or ArchivoUsuariosInvalidoException)
        {
            return Resultado.Fallido<ClaveRecuperacion>(ex.Message);
        }
    }
}

internal static class ValidacionesUsuario
{
    public static List<string> ValidarAlta(string? nombreUsuario, string? nombreCompleto, string? contrasena, string? confirmacion)
    {
        var errores = new List<string>(PoliticaNombreUsuario.Validar(nombreUsuario));
        if (string.IsNullOrWhiteSpace(nombreCompleto))
        {
            errores.Add("Escribe el nombre completo.");
        }

        errores.AddRange(ValidarContrasenaNueva(contrasena, confirmacion, nombreUsuario));
        return errores;
    }

    public static List<string> ValidarContrasenaNueva(string? contrasena, string? confirmacion, string? nombreUsuario)
    {
        var errores = new List<string>(PoliticaContrasena.Validar(contrasena, nombreUsuario));
        if (!string.Equals(contrasena, confirmacion, StringComparison.Ordinal))
        {
            errores.Add("La confirmación no coincide con la contraseña.");
        }

        return errores;
    }
}
