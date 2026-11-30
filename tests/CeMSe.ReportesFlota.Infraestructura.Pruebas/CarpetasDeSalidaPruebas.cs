using ClosedXML.Excel;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Incidencias;
using CeMSe.ReportesFlota.Infraestructura.Excel;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

/// <summary>Las salidas deben funcionar en cualquier carpeta: local, de red o sincronizada de SharePoint/OneDrive.</summary>
public sealed class CarpetasDeSalidaPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Carpetas").FullName;
    private readonly SistemaArchivosLocal _sistema = new();

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Una_carpeta_con_permiso_de_escritura_se_acepta_y_no_deja_rastro()
    {
        Assert.Null(_sistema.ProblemaParaEscribir(_carpeta));
        Assert.Empty(Directory.GetFiles(_carpeta));
    }

    [Theory]
    [InlineData("https://empresa.sharepoint.com/sites/Trafico/Documentos%20compartidos")]
    [InlineData("http://intranet/sites/trafico")]
    public void Una_direccion_web_de_SharePoint_se_rechaza_con_la_explicacion_de_OneDrive(string direccion)
    {
        var problema = _sistema.ProblemaParaEscribir(direccion);

        Assert.NotNull(problema);
        Assert.Contains("sincronizada por OneDrive", problema, StringComparison.Ordinal);
    }

    [Fact]
    public void Una_carpeta_que_no_existe_se_informa()
    {
        var problema = _sistema.ProblemaParaEscribir(Path.Combine(_carpeta, "no-existe"));

        Assert.Contains("No existe la carpeta", problema, StringComparison.Ordinal);
    }

    [Fact]
    public void Funciona_con_nombres_como_los_de_SharePoint_y_rutas_de_mas_de_260_caracteres()
    {
        // Las bibliotecas sincronizadas generan rutas largas con espacios, guiones y acentos.
        var carpeta = Path.Combine(_carpeta, "Empresa S.A. de C.V", "Tráfico - Documentos compartidos",
            new string('x', 120), "Reportes por turno – Noviembre 2026", new string('y', 60));
        Directory.CreateDirectory(carpeta);
        Assert.True(carpeta.Length > 260);
        var ruta = Path.Combine(carpeta, "Incidencias T3 2026-10-13 2300.xlsx");

        Assert.Null(_sistema.ProblemaParaEscribir(carpeta));
        new EscritorSalidaIncidencias().Escribir(ruta,
            [new RegistroIncidencia(3928, CatalogoIncidencias.GiroBrusco, new DateTime(2026, 10, 13, 23, 5, 0))]);

        using var libro = new XLWorkbook(ruta);
        Assert.Equal(3928, libro.Worksheet("Incidencias").Cell(2, 1).GetValue<int>());
        Assert.Equal([ruta], Directory.GetFiles(carpeta));
    }

    [Fact]
    public async Task Si_otro_programa_bloquea_el_archivo_un_momento_se_reintenta_hasta_lograrlo()
    {
        // Simula a OneDrive o al antivirus revisando el archivo de destino durante medio segundo.
        var ruta = Path.Combine(_carpeta, "Viajes T1 2026-10-13 0700.xlsx");
        File.WriteAllText(ruta, "versión anterior");
        var bloqueo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.None);
        var liberar = Task.Delay(500).ContinueWith(_ => bloqueo.Dispose(), TaskScheduler.Default);

        new EscritorSalidaIncidencias().Escribir(ruta, []);
        await liberar;

        using var libro = new XLWorkbook(ruta);
        Assert.Equal("Unidad", libro.Worksheet("Incidencias").Cell(1, 1).GetString());
        Assert.Single(Directory.GetFiles(_carpeta));
    }

    [Fact]
    public void Si_el_bloqueo_no_se_libera_falla_sin_dejar_temporales()
    {
        var ruta = Path.Combine(_carpeta, "bloqueado.xlsx");
        File.WriteAllText(ruta, "otro programa lo tiene abierto");
        using (new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var error = Assert.Throws<EscrituraFallidaException>(() => new EscritorSalidaIncidencias().Escribir(ruta, []));
            Assert.Contains("bloqueado.xlsx", error.Message, StringComparison.Ordinal);
        }

        Assert.Equal([ruta], Directory.GetFiles(_carpeta));
    }

    [Fact]
    public void Los_temporales_usan_el_prefijo_que_OneDrive_no_sincroniza() =>
        Assert.Equal("~$", EscrituraSegura.PrefijoTemporal);
}
