using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using CeMSe.ReportesFlota.Presentacion.VistaModelos;

namespace CeMSe.ReportesFlota.Presentacion.Pruebas;

public class InactividadPruebas
{
    private const string Clave = "Correcta-12345";

    private static Aplicacion Dentro()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("oper", NivelAcceso.Operador, Clave);
        app.Flujo.IrAlInicio();
        var inicio = (InicioSesionVistaModelo)app.Pantalla!;
        inicio.NombreUsuario = "oper";
        inicio.Contrasena = Clave;
        inicio.EntrarCommand.Execute(null);
        Assert.IsType<PrincipalVistaModelo>(app.Pantalla);
        return app;
    }

    [Fact]
    public void A_los_15_minutos_sin_actividad_cierra_la_sesion_avisa_y_lo_registra()
    {
        var app = Dentro();
        app.Escenario.Entorno.Ahora += ControlInactividad.Limite;

        app.Flujo.RevisarInactividad();

        Assert.Null(app.Escenario.Contexto.Actual);
        var inicio = Assert.IsType<InicioSesionVistaModelo>(app.Pantalla);
        Assert.Equal(FlujoSesion.MensajeInactividad, inicio.Mensaje);
        var cierre = app.Escenario.Auditoria.Eventos[^1];
        Assert.Equal(AccionesAuditoria.CierreSesion, cierre.Accion);
        Assert.Equal("oper", cierre.Usuario);
        Assert.Equal("Inactividad", cierre.Detalle["Motivo"]);
    }

    [Fact]
    public void La_actividad_reinicia_el_tiempo()
    {
        var app = Dentro();
        app.Escenario.Entorno.Ahora += TimeSpan.FromMinutes(14);
        app.Inactividad.RegistrarActividad();
        app.Escenario.Entorno.Ahora += TimeSpan.FromMinutes(14);

        app.Flujo.RevisarInactividad();

        Assert.NotNull(app.Escenario.Contexto.Actual);
        Assert.IsType<PrincipalVistaModelo>(app.Pantalla);
    }

    [Fact]
    public void Un_proceso_en_curso_no_deja_que_venza_la_sesion()
    {
        var app = Dentro();
        using (app.Inactividad.Ocupado())
        {
            app.Escenario.Entorno.Ahora += TimeSpan.FromMinutes(40);
            app.Flujo.RevisarInactividad();
            Assert.NotNull(app.Escenario.Contexto.Actual);
        }

        app.Escenario.Entorno.Ahora += TimeSpan.FromMinutes(14);
        app.Flujo.RevisarInactividad();
        Assert.NotNull(app.Escenario.Contexto.Actual); // al terminar el proceso vuelve a contar desde cero
    }

    [Fact]
    public void Cerrar_sesion_y_salir_de_la_aplicacion_registran_el_motivo()
    {
        var app = Dentro();
        app.Flujo.CerrarSesion();
        Assert.Equal("Cerrada por el usuario", app.Escenario.Auditoria.Eventos[^1].Detalle["Motivo"]);

        var otra = Dentro();
        otra.Flujo.AlSalir();
        Assert.Null(otra.Escenario.Contexto.Actual);
        Assert.Equal("Se cerró la aplicación", otra.Escenario.Auditoria.Eventos[^1].Detalle["Motivo"]);

        var eventos = otra.Escenario.Auditoria.Eventos.Count;
        otra.Flujo.AlSalir(); // sin sesión no registra nada
        Assert.Equal(eventos, otra.Escenario.Auditoria.Eventos.Count);
    }
}
