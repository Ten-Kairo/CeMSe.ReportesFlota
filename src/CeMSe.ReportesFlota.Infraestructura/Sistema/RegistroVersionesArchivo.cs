using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Sistema;

/// <summary>"version-mas-reciente.txt" junto a usuarios.sec: la versión más nueva del exe que ha usado esa carpeta.</summary>
public sealed class RegistroVersionesArchivo(RepositorioUsuariosArchivo usuarios) : IRegistroVersiones
{
    public const string NombreArchivo = "version-mas-reciente.txt";

    public string? MasReciente() => Ruta() is { } ruta && File.Exists(ruta) ? File.ReadAllText(ruta).Trim() : null;

    public void Registrar(string version)
    {
        if (Ruta() is { } ruta)
        {
            EscrituraSegura.Reemplazar(ruta, temporal => File.WriteAllText(temporal, version), ".tmp");
        }
    }

    private string? Ruta() => usuarios.CarpetaArchivoUsuarios() is { } carpeta ? Path.Combine(carpeta, NombreArchivo) : null;
}