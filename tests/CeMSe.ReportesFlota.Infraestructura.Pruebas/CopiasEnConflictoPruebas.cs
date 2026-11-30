using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Auditoria;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

public sealed class CopiasEnConflictoPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Conflictos").FullName;

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Encuentra_las_copias_de_OneDrive_en_las_carpetas_de_usuarios_y_auditoria()
    {
        var compartida = Directory.CreateDirectory(Path.Combine(_carpeta, "SharePoint")).FullName;
        var auditoria = Directory.CreateDirectory(Path.Combine(_carpeta, "Auditoria")).FullName;
        var configuracion = new ConfiguracionArchivo(Path.Combine(_carpeta, "config.json"));
        configuracion.Guardar(new ConfiguracionAplicacion(Path.Combine(compartida, "usuarios.sec"), auditoria));
        var estado = new EstadoLocal(Path.Combine(_carpeta, "estado"));
        var usuarios = new RepositorioUsuariosArchivo(configuracion, estado, new Reloj());
        var registro = new RegistroAuditoriaArchivo(configuracion, usuarios, estado);

        foreach (var archivo in new[]
                 {
                     Path.Combine(compartida, "usuarios.sec"),                      // el original
                     Path.Combine(compartida, "usuarios-PC-OPER-03.sec"),           // conflicto
                     Path.Combine(compartida, "turnos-procesados-PC-OPER-03-2.jsonl"), // conflicto repetido
                     Path.Combine(compartida, "usuarios.sec.respaldo"),             // no es de OneDrive
                     Path.Combine(compartida, "Viajes T1 2026-10-13 0700.xlsx"),
                     Path.Combine(auditoria, "auditoria.alog"),
                     Path.Combine(auditoria, "auditoria-PC-OPER-03.alog"),          // conflicto
                 })
        {
            File.WriteAllText(archivo, "x");
        }

        var copias = new CopiasEnConflictoOneDrive(usuarios, registro).Buscar();

        Assert.Equal(
            ["auditoria-PC-OPER-03.alog", "turnos-procesados-PC-OPER-03-2.jsonl", "usuarios-PC-OPER-03.sec"],
            copias.Select(Path.GetFileName));
    }

    private sealed class Reloj : IReloj
    {
        public DateTime Ahora => new(2026, 11, 23, 10, 0, 0);
    }
}
