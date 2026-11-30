using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using CeMSe.ReportesFlota.Presentacion.VistaModelos;

namespace CeMSe.ReportesFlota.Presentacion.Pruebas;

public class ShellVistaModeloPruebas
{
    [Fact]
    public void Muestra_version_maquina_y_sin_sesion()
    {
        var shell = new ShellVistaModelo(new Navegador(), new ContextoSesion(), "PC-OPER-03", "0.1.0");

        Assert.Equal("CeMSe Reportes de Flota v0.1.0", shell.Titulo);
        Assert.Equal("PC-OPER-03", shell.Maquina);
        Assert.Equal("Sin sesión", shell.UsuarioActual);
        Assert.Null(shell.VistaModeloActual);
    }

    [Fact]
    public void Sigue_la_pantalla_que_indica_el_navegador()
    {
        var navegador = new Navegador();
        var shell = new ShellVistaModelo(navegador, new ContextoSesion(), "PC", "0.1.0");
        var notificadas = new List<string?>();
        shell.PropertyChanged += (_, e) => notificadas.Add(e.PropertyName);
        var inicio = new InicioVistaModelo(new AvisosAdministrador(new CopiasFalsas(), new ContextoSesion()));

        navegador.Mostrar(inicio);

        Assert.Same(inicio, shell.VistaModeloActual);
        Assert.Contains(nameof(ShellVistaModelo.VistaModeloActual), notificadas);
    }
}
