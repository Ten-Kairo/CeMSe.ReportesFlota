using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Auditoria;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>
/// Busca las copias que OneDrive crea en un conflicto de sincronización. OneDrive conserva el original
/// y deja la otra versión como "nombre-NOMBREPC.ext" (o "nombre-NOMBREPC-2.ext"), en la misma carpeta.
/// </summary>
public sealed class CopiasEnConflictoOneDrive(RepositorioUsuariosArchivo usuarios, RegistroAuditoriaArchivo auditoria)
    : ICopiasEnConflicto
{
    private static readonly string[] Vigilados =
        [ConfiguracionInicial.NombreArchivoUsuarios, RegistroAuditoriaArchivo.NombreArchivo, IndiceTurnosArchivo.NombreArchivo, RepositorioFlotillasArchivo.NombreArchivo];

    public IReadOnlyList<string> Buscar()
    {
        var carpetas = new[] { usuarios.CarpetaArchivoUsuarios(), auditoria.CarpetaActual() }
            .Where(c => c is not null && Directory.Exists(c))
            .Select(c => Path.GetFullPath(c!))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var copias = new List<string>();
        foreach (var carpeta in carpetas)
        {
            foreach (var original in Vigilados)
            {
                var patron = $"{Path.GetFileNameWithoutExtension(original)}-*{Path.GetExtension(original)}";
                copias.AddRange(Directory.GetFiles(carpeta, patron)
                    .Where(r => Path.GetExtension(r).Equals(Path.GetExtension(original), StringComparison.OrdinalIgnoreCase)));
            }
        }

        return copias.Order(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
