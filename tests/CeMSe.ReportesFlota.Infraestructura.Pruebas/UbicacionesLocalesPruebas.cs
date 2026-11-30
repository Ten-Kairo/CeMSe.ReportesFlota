using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Auditoria;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

public sealed class UbicacionesLocalesPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Ubicaciones").FullName;

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Lista_el_programa_los_usuarios_la_auditoria_y_los_datos_locales()
    {
        var compartida = Directory.CreateDirectory(Path.Combine(_carpeta, "SharePoint")).FullName;
        var configuracion = new ConfiguracionArchivo(Path.Combine(_carpeta, "config.json"));
        configuracion.Guardar(new ConfiguracionAplicacion(Path.Combine(compartida, "usuarios.sec"), null));
        var estado = new EstadoLocal(Path.Combine(_carpeta, "local-no-creada"));
        var usuarios = new RepositorioUsuariosArchivo(configuracion, estado, new Reloj());
        var auditoria = new RegistroAuditoriaArchivo(configuracion, usuarios, estado);

        var ubicaciones = new UbicacionesLocales(usuarios, auditoria, estado).Listar();

        Assert.Equal(["Programa", "Archivo de usuarios", "Auditoría", "Datos locales (%LOCALAPPDATA%)"], ubicaciones.Select(u => u.Nombre));
        Assert.True(ubicaciones[0].Existe);
        Assert.Equal(compartida, ubicaciones[1].Ruta);
        Assert.Equal(compartida, ubicaciones[2].Ruta); // sin CarpetaAuditoria, el log va junto a usuarios.sec
        Assert.Equal(estado.Carpeta, ubicaciones[3].Ruta);
        Assert.False(ubicaciones[3].Existe);
    }

    private sealed class Reloj : IReloj
    {
        public DateTime Ahora => new(2026, 11, 23, 10, 0, 0);
    }
}
