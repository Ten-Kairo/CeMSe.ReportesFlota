using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas.Seguridad;

public sealed class EstadoLocalPruebas : IDisposable
{
    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Estado").FullName;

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

    [Fact]
    public void La_ultima_hora_vista_se_guarda_en_utc()
    {
        var registro = new RegistroHoraLocal(new EstadoLocal(_carpeta));
        Assert.Null(registro.UltimaVista());

        var hora = new DateTime(2026, 11, 23, 18, 30, 15, DateTimeKind.Utc);
        registro.Guardar(hora);

        var leida = new RegistroHoraLocal(new EstadoLocal(_carpeta)).UltimaVista();
        Assert.Equal(hora, leida);
        Assert.Equal(DateTimeKind.Utc, leida!.Value.Kind);
    }
}
