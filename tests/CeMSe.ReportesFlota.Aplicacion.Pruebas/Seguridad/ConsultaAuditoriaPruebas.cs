using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;

public class ConsultaAuditoriaPruebas
{
    private const string Clave = "Correcta-12345";

    [Theory]
    [InlineData(NivelAcceso.Auditor)]
    [InlineData(NivelAcceso.Administrador)]
    public void Auditor_y_administrador_leen_el_log_y_la_consulta_queda_registrada(NivelAcceso nivel)
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("revisor", nivel, Clave);
        escenario.EntrarComo("revisor", Clave);
        var lector = new LectorAuditoriaFalso();

        var resultado = escenario.ConsultaAuditoria(lector).Consultar();

        Assert.True(resultado.Exitoso);
        Assert.NotNull(lector.ClaveRecibida);
        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(AccionesAuditoria.AuditoriaConsultada, evento.Accion);
        Assert.Equal("revisor", evento.Usuario);
    }

    [Fact]
    public void El_operador_no_puede_leer_la_auditoria()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("oper", NivelAcceso.Operador, Clave);
        escenario.EntrarComo("oper", Clave);
        var lector = new LectorAuditoriaFalso();

        var resultado = escenario.ConsultaAuditoria(lector).Consultar();

        Assert.False(resultado.Exitoso);
        Assert.Null(lector.ClaveRecibida);
        Assert.Empty(escenario.Auditoria.Eventos);
    }

    [Fact]
    public void Cuenta_los_eventos_con_problemas_de_integridad()
    {
        var vacio = new Dictionary<string, string>();
        var lectura = new LecturaAuditoria("log", [
            new EventoLeido(1, true, DateTime.Today, "A", "u", "m", "w", vacio),
            new EventoLeido(3, false, DateTime.Today, "B", "u", "m", "w", vacio),
        ], 0);

        Assert.Equal(1, lectura.ConProblemas);
    }
}
