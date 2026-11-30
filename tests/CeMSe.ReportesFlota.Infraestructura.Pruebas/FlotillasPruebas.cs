using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Salud;
using CeMSe.ReportesFlota.Infraestructura.Excel;
using CeMSe.ReportesFlota.Infraestructura.Pruebas.Aceptacion;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

public sealed class FlotillasPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Flotillas").FullName;

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void El_catalogo_se_guarda_junto_a_usuarios_sec_y_se_vuelve_a_leer()
    {
        var configuracion = new ConfiguracionArchivo(Path.Combine(_carpeta, "config.json"));
        configuracion.Guardar(new ConfiguracionAplicacion(Path.Combine(_carpeta, "usuarios.sec"), null));
        var repo = new RepositorioFlotillasArchivo(new RepositorioUsuariosArchivo(configuracion, new EstadoLocal(Path.Combine(_carpeta, "e")), new Reloj()));

        Assert.Null(repo.Cargar());
        repo.Guardar(CatalogoFlotillas.Inicial);
        var leido = repo.Cargar()!;

        Assert.True(File.Exists(Path.Combine(_carpeta, RepositorioFlotillasArchivo.NombreArchivo)));
        Assert.Equal(CatalogoFlotillas.Inicial.Flotillas, leido.Flotillas);

        File.WriteAllText(Path.Combine(_carpeta, RepositorioFlotillasArchivo.NombreArchivo), "{ dañado");
        Assert.Null(repo.Cargar()); // se vuelve a crear con el integrado
    }

    [FactConEjemplosSalud]
    public void El_Excel_del_solicitante_da_el_catalogo_integrado_y_cubre_las_unidades_del_GPS()
    {
        var ruta = Path.Combine(Path.GetDirectoryName(ArchivosDeEjemplo.SaludGps)!, "Flotillas.xlsx");
        if (!File.Exists(ruta))
        {
            return;
        }

        var leidas = new LectorFlotillasExcel().Leer(ruta);
        Assert.Equal(CatalogoFlotillas.Inicial.Flotillas, new CatalogoFlotillas(leidas).Flotillas);

        var gps = new LectorReporteGps().Leer(ArchivosDeEjemplo.SaludGps);
        var sinFlotilla = gps.Where(g => CatalogoFlotillas.Inicial.Buscar(g.Agrupacion) is null).Select(g => g.Agrupacion).ToList();
        Assert.Equal(323, gps.Count);
        Assert.Equal(["860369055162505(404150)"], sinFlotilla);
    }

    private sealed class Reloj : IReloj
    {
        public DateTime Ahora => new(2026, 11, 29, 10, 0, 0);
    }
}
