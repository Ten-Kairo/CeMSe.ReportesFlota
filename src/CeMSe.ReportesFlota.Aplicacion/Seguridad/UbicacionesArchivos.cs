using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Seguridad;

/// <param name="Ruta">Carpeta, o null si todavía no está configurada.</param>
/// <param name="Existe">Si la carpeta existe en este momento (por ejemplo, OneDrive desconectado).</param>
public sealed record UbicacionArchivos(string Nombre, string Contenido, string? Ruta, bool Existe);

/// <summary>Dónde guarda la aplicación sus archivos en esta máquina.</summary>
public interface IUbicacionesArchivos
{
    IReadOnlyList<UbicacionArchivos> Listar();
}

/// <summary>
/// Copias que OneDrive crea cuando dos versiones de un archivo chocan (por ejemplo "usuarios-PC01.sec").
/// La app sigue usando el original; la copia puede tener cambios que no llegaron (R-17).
/// </summary>
public interface ICopiasEnConflicto
{
    IReadOnlyList<string> Buscar();
}

/// <summary>Avisos para el Administrador al entrar: por ahora, copias en conflicto de OneDrive.</summary>
public sealed class AvisosAdministrador(ICopiasEnConflicto copias, ContextoSesion contexto)
{
    public IReadOnlyList<string> Obtener()
    {
        if (contexto.Actual?.Puede(Permiso.VerArchivosDelPrograma) != true)
        {
            return [];
        }

        try
        {
            return copias.Buscar()
                .Select(c => $"OneDrive creó una copia en conflicto: \"{Path.GetFileName(c)}\" ({Path.GetDirectoryName(c)}). " +
                             "La aplicación sigue usando el archivo original; revisa la copia y bórrala cuando ya no haga falta.")
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}

/// <summary>Pantalla "Archivos del programa": solo el Administrador.</summary>
public sealed class ConsultaUbicaciones(IUbicacionesArchivos ubicaciones, ContextoSesion contexto)
{
    public ResultadoOperacion<IReadOnlyList<UbicacionArchivos>> Listar()
    {
        if (contexto.Actual is { } sesion && sesion.Puede(Permiso.VerArchivosDelPrograma))
        {
            return Resultado.Con(ubicaciones.Listar());
        }
        else
        {
            return Resultado.Fallido<IReadOnlyList<UbicacionArchivos>>("Solo el Administrador puede ver los archivos del programa.");
        }
    }
}
