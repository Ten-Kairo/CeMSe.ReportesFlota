using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

public sealed class LogTecnicoPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.LogTecnico").FullName;
    private DateTime _ahora = new(2026, 11, 23, 10, 30, 0);

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    private LogTecnico Log() => new(new EstadoLocal(_carpeta), () => _ahora);

    [Fact]
    public void Guarda_el_error_con_su_causa_en_el_archivo_del_mes()
    {
        Exception error;
        try
        {
            throw new InvalidOperationException("Falla externa", new IOException("Disco lleno"));
        }
        catch (InvalidOperationException ex)
        {
            error = ex;
        }

        var log = Log();
        log.Informacion("Inicio v0.1.0");
        log.Error("Error no controlado en la interfaz", error);

        var texto = File.ReadAllText(Path.Combine(log.Carpeta, "tecnico-2026-11.log"));
        Assert.Contains("2026-11-23 10:30:00.000 [INFO] Inicio v0.1.0", texto, StringComparison.Ordinal);
        Assert.Contains("[ERROR] Error no controlado en la interfaz: System.InvalidOperationException: Falla externa", texto, StringComparison.Ordinal);
        Assert.Contains("causa: System.IO.IOException: Disco lleno", texto, StringComparison.Ordinal);
        Assert.Contains(nameof(Guarda_el_error_con_su_causa_en_el_archivo_del_mes), texto, StringComparison.Ordinal); // la pila
    }

    [Fact]
    public void Conserva_seis_meses_y_borra_lo_anterior()
    {
        var log = Log();
        foreach (var mes in new[] { "2026-04", "2026-05", "2026-06", "2026-11" })
        {
            _ahora = DateTime.ParseExact(mes, "yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
            log.Informacion("x");
        }

        _ahora = new DateTime(2026, 11, 23);
        File.WriteAllText(Path.Combine(log.Carpeta, "otro-archivo.log"), "no es del log técnico");
        log.Depurar();

        Assert.Equal(
            ["otro-archivo.log", "tecnico-2026-05.log", "tecnico-2026-06.log", "tecnico-2026-11.log"],
            Directory.GetFiles(log.Carpeta).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Si_no_puede_escribir_no_lanza_excepciones()
    {
        var bloqueo = Path.Combine(_carpeta, "logs");
        File.WriteAllText(bloqueo, "un archivo con el nombre de la carpeta impide crearla");

        var log = Log();
        log.Informacion("se pierde");
        log.Error("prueba", new InvalidOperationException("x"));
        log.Depurar();
    }
}
