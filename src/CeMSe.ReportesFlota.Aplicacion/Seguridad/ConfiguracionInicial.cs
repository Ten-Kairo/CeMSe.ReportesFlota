using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

public sealed record SolicitudPrimerAdministrador(
    string? CarpetaArchivoUsuarios,
    string NombreUsuario,
    string NombreCompleto,
    string Contrasena,
    string Confirmacion,
    bool ConfirmaReinstalacion = false,
    string? CarpetaExeReciente = null);

/// <summary>Arranque y asistente de primer uso (D-28, docs/01 §6.3).</summary>
public sealed class ConfiguracionInicial(
    IConfiguracion configuracion,
    IRepositorioUsuarios repositorio,
    IEquipo equipo,
    IReloj reloj,
    ISistemaArchivos sistemaArchivos,
    IRegistroAuditoria auditoria,
    IRepositorioFlotillas flotillas,
    ActualizacionExe? actualizacion = null)
{
    public const string NombreArchivoUsuarios = "usuarios.sec";
    private const string AutorInicial = "(configuración inicial)";

    /// <summary>Solo se pide la carpeta si todavía no existe config.json.</summary>
    public bool FaltaConfiguracion => configuracion.Cargar() is null;

    /// <summary>Esta máquina ya tuvo un archivo de usuarios: crear uno nuevo es una reinstalación.</summary>
    public InstalacionPrevia? InstalacionPrevia => repositorio.InstalacionPrevia();

    public DiagnosticoArranque Diagnosticar()
    {
        var sinConfiguracion = configuracion.Cargar() is null;
        if (sinConfiguracion || !repositorio.Existe())
        {
            if (repositorio.InstalacionPrevia() is { } previa)
            {
                return new DiagnosticoArranque(EstadoArranque.FaltaArchivoUsuarios, DescribirFaltante(previa, sinConfiguracion));
            }

            if (sinConfiguracion)
            {
                return new DiagnosticoArranque(EstadoArranque.SinConfiguracion, null);
            }
            else
            {
                return new DiagnosticoArranque(EstadoArranque.SinArchivoUsuarios, null);
            }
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
        var previa = repositorio.InstalacionPrevia();
        if (previa is not null && !solicitud.ConfirmaReinstalacion)
        {
            errores.Add("Esta máquina ya tuvo un archivo de usuarios. Restáuralo o confirma que quieres reinstalar desde cero.");
        }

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

        if (actualizacion?.Validar(solicitud.CarpetaExeReciente) is { Exitoso: false } carpetaExe)
        {
            errores.AddRange(carpetaExe.Errores.Select(e => $"Carpeta del exe más reciente: {e}"));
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

        if (previa is not null)
        {
            var archivoAnterior = "(desconocido)";
            if (previa.RutaArchivoUsuarios is not null)
            {
                archivoAnterior = previa.RutaArchivoUsuarios;
            }

            var archivoNuevo = "(desconocido)";
            if (configuracion.Cargar() is { } nueva)
            {
                archivoNuevo = nueva.RutaArchivoUsuarios;
            }

            // Antes de crear el archivo nuevo: así el aviso va al log anterior, con la clave de auditoría anterior.
            auditoria.Registrar(new EventoAuditoria(
                reloj.Ahora,
                AccionesAuditoria.ReinstalacionUsuarios,
                administrador.NombreUsuario,
                equipo.NombreMaquina,
                new Dictionary<string, string>
                {
                    ["ArchivoAnterior"] = archivoAnterior,
                    ["ArchivoNuevo"] = archivoNuevo,
                }));
        }

        try
        {
            var clave = repositorio.Inicializar(
                administrador, solicitud.Contrasena, equipo.NombreMaquina, reemplazaInstalacionPrevia: previa is not null);
            CrearCatalogoFlotillas();
            if (!string.IsNullOrWhiteSpace(solicitud.CarpetaExeReciente))
            {
                // Opcional: si no se puede guardar, el Administrador la establece después en "Archivos del programa".
                actualizacion?.Cambiar(solicitud.CarpetaExeReciente, configuracionInicial: true);
            }

            return Resultado.Con(clave);
        }
        catch (Exception ex) when (ex is EscrituraFallidaException or ArchivoUsuariosInvalidoException)
        {
            return Resultado.Fallido<ClaveRecuperacion>(ex.Message);
        }
    }

    /// <summary>
    /// El catálogo de flotillas integrado se guarda como parte de la instalación (docs/06). Si falla, el reporte de
    /// Salud de equipo lo vuelve a intentar: no impide terminar la configuración inicial.
    /// </summary>
    private void CrearCatalogoFlotillas()
    {
        try
        {
            GestionFlotillas.Asegurar(flotillas);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EscrituraFallidaException)
        {
            // se reintenta antes del primer reporte de Salud de equipo
        }
    }

    private static string DescribirFaltante(InstalacionPrevia previa, bool sinConfiguracion)
    {
        string que;
        if (sinConfiguracion)
        {
            que = "Falta config.json junto al ejecutable";
        }
        else
        {
            que = "Falta el archivo de usuarios";
        }

        var donde = string.Empty;
        if (previa.RutaArchivoUsuarios is { } ruta)
        {
            donde = $" La última ubicación conocida es:\n{ruta}";
        }

        return $"{que}, pero esta máquina ya tuvo una instalación.{donde}\n\n" +
               "Restáuralo desde la papelera o el historial de versiones de SharePoint y vuelve a intentar. " +
               "Reinstalar desde cero crea otro Administrador y queda registrado en la auditoría anterior.";
    }
}

public static class ValidacionesUsuario
{
    public const string MensajeConfirmacionDistinta = "La confirmación no coincide con la contraseña.";

    internal static List<string> ValidarAlta(string? nombreUsuario, string? nombreCompleto, string? contrasena, string? confirmacion)
    {
        var errores = new List<string>(PoliticaNombreUsuario.Validar(nombreUsuario));
        if (string.IsNullOrWhiteSpace(nombreCompleto))
        {
            errores.Add("Escribe el nombre completo.");
        }

        errores.AddRange(ValidarContrasenaNueva(contrasena, confirmacion, nombreUsuario));
        return errores;
    }

    internal static List<string> ValidarContrasenaNueva(string? contrasena, string? confirmacion, string? nombreUsuario)
    {
        var errores = new List<string>(PoliticaContrasena.Validar(contrasena, nombreUsuario));
        if (!string.Equals(contrasena, confirmacion, StringComparison.Ordinal))
        {
            errores.Add(MensajeConfirmacionDistinta);
        }

        return errores;
    }
}
