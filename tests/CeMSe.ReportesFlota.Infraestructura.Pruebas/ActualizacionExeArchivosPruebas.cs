using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas;

public sealed class ActualizacionExeArchivosPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Actualizacion").FullName;
    private readonly ConfiguracionArchivo _configuracion;
    private readonly RepositorioUsuariosArchivo _usuarios;

    public ActualizacionExeArchivosPruebas()
    {
        _configuracion = new ConfiguracionArchivo(Path.Combine(_carpeta, "config.json"));
        _configuracion.Guardar(new ConfiguracionAplicacion(Path.Combine(_carpeta, "Compartida", "usuarios.sec"), null));
        _usuarios = new RepositorioUsuariosArchivo(_configuracion, new EstadoLocal(Path.Combine(_carpeta, "estado")), new Reloj(), iteracionesPbkdf2: 1_000);
        Directory.CreateDirectory(Path.Combine(_carpeta, "Compartida"));
    }

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Se_guarda_relativa_a_usuarios_sec_para_que_sirva_en_otra_maquina()
    {
        var exe = Directory.CreateDirectory(Path.Combine(_carpeta, "Ejecutable")).FullName;

        new ConfiguracionActualizacionArchivo(_usuarios).Guardar(exe);

        var json = File.ReadAllText(Path.Combine(_carpeta, "Compartida", ConfiguracionActualizacionArchivo.NombreArchivo));
        Assert.Contains(@"..\\Ejecutable", json, StringComparison.Ordinal);
        Assert.Equal(exe, new ConfiguracionActualizacionArchivo(_usuarios).Carpeta());

        // En otra máquina la carpeta sincronizada está en otra ruta: la relativa se resuelve ahí.
        var otra = Path.Combine(_carpeta, "OtraMaquina");
        Directory.CreateDirectory(Path.Combine(otra, "Compartida"));
        File.Copy(Path.Combine(_carpeta, "Compartida", ConfiguracionActualizacionArchivo.NombreArchivo),
            Path.Combine(otra, "Compartida", ConfiguracionActualizacionArchivo.NombreArchivo));
        var configuracionOtra = new ConfiguracionArchivo(Path.Combine(otra, "config.json"));
        configuracionOtra.Guardar(new ConfiguracionAplicacion(Path.Combine(otra, "Compartida", "usuarios.sec"), null));
        var usuariosOtra = new RepositorioUsuariosArchivo(configuracionOtra, new EstadoLocal(Path.Combine(otra, "estado")), new Reloj(), iteracionesPbkdf2: 1_000);
        Assert.Equal(Path.Combine(otra, "Ejecutable"), new ConfiguracionActualizacionArchivo(usuariosOtra).Carpeta());
    }

    [Fact]
    public void Vaciar_borra_el_archivo_y_sin_archivo_no_hay_carpeta()
    {
        var repositorio = new ConfiguracionActualizacionArchivo(_usuarios);
        repositorio.Guardar(_carpeta);
        repositorio.Guardar(null);

        Assert.False(File.Exists(Path.Combine(_carpeta, "Compartida", ConfiguracionActualizacionArchivo.NombreArchivo)));
        Assert.Null(repositorio.Carpeta());
    }

    [Fact]
    public void Lee_la_version_de_un_exe_y_no_falla_con_un_archivo_sin_version()
    {
        var sinVersion = Path.Combine(_carpeta, "texto.exe");
        File.WriteAllText(sinVersion, "no es un exe");

        Assert.Null(new InspectorExe().Version(sinVersion));
    }

    private sealed class Reloj : IReloj
    {
        public DateTime Ahora => new(2026, 11, 29, 10, 0, 0);
    }
}
