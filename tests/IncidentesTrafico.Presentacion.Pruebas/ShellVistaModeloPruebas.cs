using IncidentesTrafico.Presentacion.VistaModelos;

namespace IncidentesTrafico.Presentacion.Pruebas;

public class ShellVistaModeloPruebas
{
    [Fact]
    public void Muestra_version_maquina_y_modulo_inicial()
    {
        var inicio = new InicioVistaModelo();

        var shell = new ShellVistaModelo(inicio, "PC-OPER-03", "0.1.0");

        Assert.Equal("IncidentesTrafico v0.1.0", shell.Titulo);
        Assert.Equal("PC-OPER-03", shell.Maquina);
        Assert.Same(inicio, shell.VistaModeloActual);
    }

    [Fact]
    public void Cambiar_de_modulo_notifica_a_la_vista()
    {
        var shell = new ShellVistaModelo(new InicioVistaModelo(), "PC", "0.1.0");
        var notificadas = new List<string?>();
        shell.PropertyChanged += (_, e) => notificadas.Add(e.PropertyName);

        shell.VistaModeloActual = new InicioVistaModelo();

        Assert.Contains(nameof(ShellVistaModelo.VistaModeloActual), notificadas);
    }
}
