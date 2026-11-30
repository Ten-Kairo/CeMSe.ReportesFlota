using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Salud;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;

public class GestionFlotillasPruebas
{
    private const string Clave = "Correcta-12345";

    private static Escenario Con(NivelAcceso nivel)
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("usuario", nivel, Clave);
        escenario.EntrarComo("usuario", Clave);
        return escenario;
    }

    [Fact]
    public void La_configuracion_inicial_guarda_el_catalogo_integrado()
    {
        var escenario = new Escenario();

        Assert.True(escenario.ConfiguracionInicial.CrearPrimerAdministrador(
            new SolicitudPrimerAdministrador(null, "admin", "Administrador", "Admin-2026-xyz", "Admin-2026-xyz")).Exitoso);

        Assert.Same(CatalogoFlotillas.Inicial, escenario.Flotillas.Guardado);
    }

    [Fact]
    public void El_auditor_ve_y_reemplaza_el_catalogo_y_queda_registrado()
    {
        var escenario = Con(NivelAcceso.Auditor);
        escenario.Flotillas.ArchivoLeido = [new Flotilla("MEX", "México", "CDI", "Centro Sur", "México")];

        Assert.Equal(25, escenario.GestionFlotillas.Listar().Valor!.Flotillas.Count); // crea el integrado si falta
        var leido = escenario.GestionFlotillas.LeerArchivo(@"C:\Flotillas.xlsx");
        var resultado = escenario.GestionFlotillas.Reemplazar(leido.Valor!, @"C:\Flotillas.xlsx");

        Assert.True(resultado.Exitoso);
        Assert.Single(escenario.Flotillas.Guardado!.Flotillas);
        var evento = escenario.Auditoria.Eventos[^1];
        Assert.Equal(AccionesAuditoria.FlotillasReemplazadas, evento.Accion);
        Assert.Equal(("Flotillas.xlsx", "1"), (evento.Detalle["Archivo"], evento.Detalle["Flotillas"]));
    }

    [Fact]
    public void Un_archivo_invalido_se_explica_y_no_se_guarda()
    {
        var escenario = Con(NivelAcceso.Administrador);
        escenario.Flotillas.ArchivoLeido = [new Flotilla("MEX", "México", "", "", ""), new Flotilla("MEX", "Otra", "", "", "")];

        var leido = escenario.GestionFlotillas.LeerArchivo("x.xlsx");

        Assert.False(leido.Exitoso);
        Assert.Contains(leido.Errores, e => e.Contains("repetida", StringComparison.Ordinal));
        Assert.Null(escenario.Flotillas.Guardado);
    }

    [Fact]
    public void El_operador_no_ve_ni_reemplaza_el_catalogo()
    {
        var escenario = Con(NivelAcceso.Operador);

        Assert.False(escenario.GestionFlotillas.Listar().Exitoso);
        Assert.False(escenario.GestionFlotillas.Reemplazar([new Flotilla("MEX", "México", "", "", "")], "x.xlsx").Exitoso);
        Assert.Null(escenario.Flotillas.Guardado);
    }
}
