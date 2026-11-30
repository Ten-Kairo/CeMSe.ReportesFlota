using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas.Seguridad;

/// <summary>Al renombrar la aplicación, el estado local de IncidentesTrafico se mueve a la carpeta nueva.</summary>
public sealed class MigracionCarpetaLocalPruebas : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Migracion").FullName;

    private string Anterior => Path.Combine(_raiz, "IncidentesTrafico");

    private string Nueva => Path.Combine(_raiz, EstadoLocal.NombreCarpeta);

    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    [Fact]
    public void Sin_carpeta_anterior_no_hace_nada()
    {
        Assert.Equal(0, EstadoLocal.MigrarCarpetaAnterior(_raiz));
        Assert.False(Directory.Exists(Nueva));
    }

    [Fact]
    public void Mueve_toda_la_carpeta_anterior_con_el_ancla_y_los_logs()
    {
        Directory.CreateDirectory(Path.Combine(Anterior, "logs"));
        File.WriteAllText(Path.Combine(Anterior, "ancla-clave-firma.txt"), "huella");
        File.WriteAllText(Path.Combine(Anterior, "logs", "tecnico-2026-11.log"), "linea");

        Assert.Equal(2, EstadoLocal.MigrarCarpetaAnterior(_raiz));

        Assert.False(Directory.Exists(Anterior));
        Assert.Equal("huella", new EstadoLocal(Nueva).LeerAncla());
        Assert.True(File.Exists(Path.Combine(Nueva, "logs", "tecnico-2026-11.log")));
    }

    [Fact]
    public void Si_ya_existe_la_nueva_solo_mueve_lo_que_falta_sin_sobrescribir()
    {
        Directory.CreateDirectory(Anterior);
        Directory.CreateDirectory(Nueva);
        File.WriteAllText(Path.Combine(Anterior, "ancla-clave-firma.txt"), "vieja");
        File.WriteAllText(Path.Combine(Anterior, "preferencias.json"), "{}");
        File.WriteAllText(Path.Combine(Nueva, "ancla-clave-firma.txt"), "nueva");

        Assert.Equal(1, EstadoLocal.MigrarCarpetaAnterior(_raiz));

        Assert.Equal("nueva", File.ReadAllText(Path.Combine(Nueva, "ancla-clave-firma.txt")));
        Assert.True(File.Exists(Path.Combine(Nueva, "preferencias.json")));
        Assert.True(Directory.Exists(Anterior)); // queda la copia vieja del ancla: no se pierde nada
    }

    [Fact]
    public void Tambien_mueve_la_carpeta_del_nombre_intermedio_y_junta_las_dos()
    {
        var intermedia = Path.Combine(_raiz, "CeMSe.ControlFlota");
        Directory.CreateDirectory(intermedia);
        Directory.CreateDirectory(Anterior);
        File.WriteAllText(Path.Combine(intermedia, "ancla-clave-firma.txt"), "huella");
        File.WriteAllText(Path.Combine(Anterior, "preferencias.json"), "{}");

        Assert.Equal(2, EstadoLocal.MigrarCarpetaAnterior(_raiz));

        Assert.False(Directory.Exists(intermedia));
        Assert.False(Directory.Exists(Anterior));
        Assert.Equal("huella", new EstadoLocal(Nueva).LeerAncla());
        Assert.True(File.Exists(Path.Combine(Nueva, "preferencias.json")));
    }
}