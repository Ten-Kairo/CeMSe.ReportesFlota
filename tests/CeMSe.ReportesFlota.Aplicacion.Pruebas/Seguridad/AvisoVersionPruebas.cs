using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;

/// <summary>Versión del exe en la bitácora y aviso de exe más antiguo que el que ya usó la carpeta.</summary>
public class AvisoVersionPruebas
{
    private sealed class VersionesEnMemoria : IRegistroVersiones
    {
        public string? Registrada { get; set; }

        public string? MasReciente() => Registrada;

        public void Registrar(string version) => Registrada = version;
    }

    private static (AvisoVersion Aviso, VersionesEnMemoria Versiones, Escenario Escenario) Crear(string exe, string? registrada)
    {
        var escenario = new Escenario();
        escenario.Entorno.VersionAplicacion = exe;
        var versiones = new VersionesEnMemoria { Registrada = registrada };
        return (new AvisoVersion(versiones, escenario.Entorno, escenario.Auditoria, escenario.Entorno, escenario.Contexto), versiones, escenario);
    }

    [Theory]
    [InlineData("2.0.0", null)]
    [InlineData("2.1.0", "2.0.0")]
    [InlineData("2.0.0", "2.0.0")]
    public void Un_exe_igual_o_mas_nuevo_no_avisa_y_deja_registrada_la_mas_reciente(string exe, string? registrada)
    {
        var (aviso, versiones, escenario) = Crear(exe, registrada);

        Assert.Null(aviso.Obtener());
        Assert.Equal(exe, versiones.Registrada);
        Assert.Empty(escenario.Auditoria.Eventos);
    }

    [Fact]
    public void Un_exe_mas_antiguo_avisa_queda_en_la_auditoria_y_no_baja_la_version_registrada()
    {
        var (aviso, versiones, escenario) = Crear("1.9.3", "2.0.0");

        var texto = aviso.Obtener();

        Assert.Contains("versión 1.9.3", texto, StringComparison.Ordinal);
        Assert.Contains("ya se usó la 2.0.0", texto, StringComparison.Ordinal);
        Assert.Equal("2.0.0", versiones.Registrada);
        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(AccionesAuditoria.VersionAnterior, evento.Accion);
        Assert.Equal(("1.9.3", "2.0.0"), (evento.Detalle["Version"], evento.Detalle["VersionMasReciente"]));
    }

    [Theory]
    [InlineData("2.0.10", "2.0.9", 1)]   // se compara como número, no como texto
    [InlineData("10.0.0", "9.9.9", 1)]
    [InlineData("2.0.0", "basura", 1)]   // registrada ilegible: cuenta como más antigua
    public void Compara_las_versiones_como_numeros(string actual, string registrada, int signo)
    {
        Assert.Equal(signo, Math.Sign(AvisoVersion.Comparar(actual, registrada)));
    }

    [Fact]
    public void El_inicio_de_sesion_registra_la_version_del_exe()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, "Correcta-12345");
        escenario.Entorno.VersionAplicacion = "2.0.0";

        escenario.InicioSesion.Iniciar("jperez", "Correcta-12345");

        Assert.Equal("2.0.0", Assert.Single(escenario.Auditoria.Eventos).Detalle["Version"]);
    }
}