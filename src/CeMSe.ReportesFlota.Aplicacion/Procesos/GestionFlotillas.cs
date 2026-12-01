using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Salud;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Procesos;

/// <summary>Catálogo de flotillas guardado en la carpeta compartida.</summary>
public interface IRepositorioFlotillas
{
    /// <summary>El catálogo guardado; null si todavía no existe.</summary>
    CatalogoFlotillas? Cargar();

    void Guardar(CatalogoFlotillas catalogo);
}

/// <summary>Lee un Excel con la hoja "Flotillas" (Clave, Flotilla, Dirección, Región, Plaza).</summary>
public interface ILectorFlotillas
{
    IReadOnlyList<Flotilla> Leer(string ruta);
}

/// <summary>
/// Catálogo de flotillas (docs/06): se crea con el integrado al instalar; el Auditor y el Administrador lo ven y lo reemplazan
/// desde un Excel, y antes del reporte de Salud de equipo se revisa que exista.
/// </summary>
public sealed class GestionFlotillas(
    IRepositorioFlotillas repositorio,
    ILectorFlotillas lector,
    ContextoSesion contexto,
    IRegistroAuditoria auditoria,
    IEquipo equipo,
    IReloj reloj)
{
    private const string SinPermiso = "Solo el Auditor y el Administrador administran el catálogo de flotillas.";

    private readonly RegistradorEventos _eventos = new(auditoria, equipo, reloj);

    public ResultadoOperacion<CatalogoFlotillas> Listar()
    {
        if (contexto.Actual?.Puede(Permiso.VerFlotillas) != true)
        {
            return Resultado.Fallido<CatalogoFlotillas>("Solo el Auditor y el Administrador ven el catálogo de flotillas.");
        }

        try
        {
            return Resultado.Con(Asegurar(repositorio).Catalogo);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EscrituraFallidaException)
        {
            return Resultado.Fallido<CatalogoFlotillas>($"No se pudo leer el catálogo de flotillas: {ex.Message}");
        }
    }

    /// <summary>Lee y valida el Excel sin guardar nada (vista previa antes de reemplazar).</summary>
    public ResultadoOperacion<IReadOnlyList<Flotilla>> LeerArchivo(string ruta)
    {
        if (!EsAdministrador())
        {
            return Resultado.Fallido<IReadOnlyList<Flotilla>>(SinPermiso);
        }

        try
        {
            var flotillas = lector.Leer(ruta);
            var errores = CatalogoFlotillas.Validar(flotillas);
            if (errores.Count > 0)
            {
                return Resultado.Fallido<IReadOnlyList<Flotilla>>(errores);
            }
            else
            {
                return Resultado.Con(flotillas);
            }
        }
        catch (ArchivoEntradaInvalidoException ex)
        {
            return Resultado.Fallido<IReadOnlyList<Flotilla>>(ex.Message);
        }
    }

    public ResultadoOperacion Reemplazar(IReadOnlyList<Flotilla> flotillas, string archivoOrigen)
    {
        ArgumentNullException.ThrowIfNull(flotillas);
        if (contexto.Actual is not { } sesion || !sesion.Puede(Permiso.AdministrarFlotillas))
        {
            return ResultadoOperacion.Fallido(SinPermiso);
        }

        var errores = CatalogoFlotillas.Validar(flotillas);
        if (errores.Count > 0)
        {
            return ResultadoOperacion.Fallido(errores);
        }

        try
        {
            repositorio.Guardar(new CatalogoFlotillas(flotillas));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EscrituraFallidaException)
        {
            return ResultadoOperacion.Fallido($"No se pudo guardar el catálogo de flotillas: {ex.Message}");
        }

        _eventos.Registrar(AccionesAuditoria.FlotillasReemplazadas, sesion.Usuario.NombreUsuario,
            ("Archivo", Path.GetFileName(archivoOrigen)),
            ("Flotillas", flotillas.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return ResultadoOperacion.Correcto;
    }

    /// <summary>El catálogo guardado; si no existe, guarda el integrado y lo indica con <c>Restaurado</c>.</summary>
    public static (CatalogoFlotillas Catalogo, bool Restaurado) Asegurar(IRepositorioFlotillas repositorio)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        if (repositorio.Cargar() is { } catalogo)
        {
            return (catalogo, false);
        }

        repositorio.Guardar(CatalogoFlotillas.Inicial);
        return (CatalogoFlotillas.Inicial, true);
    }

    /// <summary>Si quien está en sesión puede reemplazar el catálogo.</summary>
    public bool PuedeReemplazar => EsAdministrador();

    private bool EsAdministrador() => contexto.Actual?.Puede(Permiso.AdministrarFlotillas) == true;
}
