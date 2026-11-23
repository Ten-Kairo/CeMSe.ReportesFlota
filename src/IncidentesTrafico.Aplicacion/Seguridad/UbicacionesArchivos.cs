using IncidentesTrafico.Dominio.Seguridad;

namespace IncidentesTrafico.Aplicacion.Seguridad;

/// <param name="Ruta">Carpeta, o null si todavía no está configurada.</param>
/// <param name="Existe">Si la carpeta existe en este momento (por ejemplo, OneDrive desconectado).</param>
public sealed record UbicacionArchivos(string Nombre, string Contenido, string? Ruta, bool Existe);

/// <summary>Dónde guarda la aplicación sus archivos en esta máquina.</summary>
public interface IUbicacionesArchivos
{
    IReadOnlyList<UbicacionArchivos> Listar();
}

/// <summary>Pantalla "Archivos del programa": solo el Administrador.</summary>
public sealed class ConsultaUbicaciones(IUbicacionesArchivos ubicaciones, ContextoSesion contexto)
{
    public ResultadoOperacion<IReadOnlyList<UbicacionArchivos>> Listar() =>
        contexto.Actual?.Puede(Permiso.VerArchivosDelPrograma) == true
            ? Resultado.Con(ubicaciones.Listar())
            : Resultado.Fallido<IReadOnlyList<UbicacionArchivos>>("Solo el Administrador puede ver los archivos del programa.");
}
