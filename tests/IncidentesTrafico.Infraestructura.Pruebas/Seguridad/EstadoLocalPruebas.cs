using IncidentesTrafico.Dominio.Seguridad;
using IncidentesTrafico.Infraestructura.Seguridad;

namespace IncidentesTrafico.Infraestructura.Pruebas.Seguridad;

public sealed class EstadoLocalPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("IncidentesTrafico.Estado").FullName;

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Los_intentos_fallidos_persisten_y_se_limpian()
    {
        var registro = new RegistroIntentosLocal(new EstadoLocal(_carpeta));
        var tres = new IntentosInicioSesion(3);

        registro.Guardar("jperez", tres);
        Assert.Equal(tres, new RegistroIntentosLocal(new EstadoLocal(_carpeta)).Obtener("jperez"));

        registro.Guardar("jperez", IntentosInicioSesion.Ninguno);
        Assert.Equal(IntentosInicioSesion.Ninguno, registro.Obtener("jperez"));
    }

    [Fact]
    public void El_ancla_se_guarda_en_la_carpeta_local()
    {
        var estado = new EstadoLocal(_carpeta);

        estado.GuardarAncla("ABCD 1234");

        Assert.Equal("ABCD 1234", new EstadoLocal(_carpeta).LeerAncla());
    }
}
