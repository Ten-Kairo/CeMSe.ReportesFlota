using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

public sealed class IndiceYPreferenciasPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Indice").FullName;
    private readonly RepositorioUsuariosArchivo _usuarios;
    private readonly EstadoLocal _estado;

    public IndiceYPreferenciasPruebas()
    {
        var configuracion = new ConfiguracionArchivo(Path.Combine(_carpeta, "config.json"));
        configuracion.Guardar(new ConfiguracionAplicacion(Path.Combine(_carpeta, "usuarios.sec"), null));
        _estado = new EstadoLocal(Path.Combine(_carpeta, "estado"));
        _usuarios = new RepositorioUsuariosArchivo(configuracion, _estado, new Reloj(), iteracionesPbkdf2: 1_000);
    }

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void El_indice_se_guarda_junto_a_usuarios_sec_y_tolera_una_linea_danada()
    {
        var indice = new IndiceTurnosArchivo(_usuarios);
        Assert.Empty(indice.Leer());

        indice.Agregar(Turno("T1 2026-10-13"));
        File.AppendAllText(Path.Combine(_carpeta, IndiceTurnosArchivo.NombreArchivo), "{ dañada\n");
        indice.Agregar(Turno("T2 2026-10-13"));

        Assert.Equal(["T1 2026-10-13", "T2 2026-10-13"], indice.Leer().Select(t => t.Turno));
    }

    [Fact]
    public void Cada_maquina_escribe_su_indice_y_se_leen_todos()
    {
        new IndiceTurnosArchivo(_usuarios, "PC-OPER-03").Agregar(Turno("T1 2026-10-13"));
        new IndiceTurnosArchivo(_usuarios, "PC-SUPERVISOR").Agregar(Turno("T2 2026-10-13"));

        Assert.True(File.Exists(Path.Combine(_carpeta, "turnos-procesados_PC-SUPERVISOR.jsonl")));
        Assert.Equal(["T1 2026-10-13", "T2 2026-10-13"],
            new IndiceTurnosArchivo(_usuarios, "PC-OPER-03").Leer().Select(t => t.Turno).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void La_huella_depende_del_contenido_y_no_del_nombre()
    {
        var a = Path.Combine(_carpeta, "a.xlsx");
        var b = Path.Combine(_carpeta, "copia con otro nombre.xlsx");
        var c = Path.Combine(_carpeta, "c.xlsx");
        File.WriteAllText(a, "reporte");
        File.WriteAllText(b, "reporte");
        File.WriteAllText(c, "otro reporte");
        var huella = new HuellaArchivosSha256();

        Assert.Equal(huella.Calcular([a]), huella.Calcular([b]));
        Assert.NotEqual(huella.Calcular([a]), huella.Calcular([c]));
        Assert.NotEqual(huella.Calcular([a, c]), huella.Calcular([c, a]));
    }

    [Fact]
    public void Las_preferencias_recuerdan_la_carpeta_por_proceso()
    {
        new PreferenciasLocales(_estado).GuardarCarpetaSalida("Viajes", @"C:\Salidas\Viajes");

        var preferencias = new PreferenciasLocales(_estado);
        Assert.Equal(@"C:\Salidas\Viajes", preferencias.CarpetaSalida("Viajes"));
        Assert.Null(preferencias.CarpetaSalida("Incidencias"));
    }

    private static TurnoRegistrado Turno(string turno) =>
        new("Viajes", new DateTime(2026, 10, 13, 7, 0, 0), turno, "Nacional", "ABC", "oper", new DateTime(2026, 10, 13, 15, 5, 0), "x.xlsx");

    private sealed class Reloj : IReloj
    {
        public DateTime Ahora => new(2026, 11, 22, 10, 0, 0);
    }
}
