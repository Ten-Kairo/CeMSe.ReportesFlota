using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;

public class CambioCarpetaAuditoriaPruebas
{
    private const string Clave = "Correcta-12345";

    private sealed class ArchivoFalso(EntornoFalso entorno, AuditoriaEnMemoria auditoria) : IArchivoAuditoria
    {
        public List<string> ConLog { get; } = [];

        public bool Falla { get; set; }

        public int EventosAlMover { get; private set; } = -1;

        public string? CarpetaActual() =>
            entorno.Configuracion?.CarpetaAuditoria ?? Path.GetDirectoryName(entorno.Configuracion?.RutaArchivoUsuarios);

        public bool ExisteEn(string carpeta) => ConLog.Contains(carpeta);

        public void MoverA(string carpeta)
        {
            if (Falla)
            {
                throw new IOException("OneDrive no disponible.");
            }

            EventosAlMover = auditoria.Eventos.Count;
        }
    }

    private static (CambioCarpetaAuditoria Caso, Escenario Escenario, ArchivoFalso Archivo) Crear(NivelAcceso nivel = NivelAcceso.Administrador)
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("usuario", nivel, Clave);
        escenario.EntrarComo("usuario", Clave);
        var archivo = new ArchivoFalso(escenario.Entorno, escenario.Auditoria);
        var caso = new CambioCarpetaAuditoria(archivo, escenario.Entorno, escenario.Entorno, escenario.Contexto,
            escenario.Auditoria, escenario.Entorno, escenario.Entorno);
        return (caso, escenario, archivo);
    }

    [Fact]
    public void El_administrador_mueve_el_log_y_el_cambio_queda_registrado_antes_de_moverlo()
    {
        var (caso, escenario, archivo) = Crear();

        var resultado = caso.Cambiar(@"C:\SharePoint\Auditoria");

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        Assert.Equal(@"C:\SharePoint\Auditoria", escenario.Entorno.Configuracion!.CarpetaAuditoria);
        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(AccionesAuditoria.CarpetaAuditoriaCambiada, evento.Accion);
        Assert.Equal(@"C:\SharePoint", evento.Detalle["CarpetaAnterior"]);
        Assert.Equal(1, archivo.EventosAlMover); // el aviso ya estaba en el log cuando se movió
    }

    [Theory]
    [InlineData(NivelAcceso.Auditor)]
    [InlineData(NivelAcceso.Operador)]
    public void Solo_el_administrador_la_cambia(NivelAcceso nivel)
    {
        var (caso, escenario, _) = Crear(nivel);

        Assert.False(caso.Cambiar(@"C:\Otra").Exitoso);
        Assert.Null(escenario.Entorno.Configuracion!.CarpetaAuditoria);
    }

    [Fact]
    public void Rechaza_la_misma_carpeta_una_sin_permiso_o_una_que_ya_tiene_log()
    {
        var (caso, escenario, archivo) = Crear();

        Assert.Contains("ya está en esa carpeta", caso.Cambiar(@"C:\SharePoint\").Errores[0], StringComparison.Ordinal);

        archivo.ConLog.Add(@"C:\Otra");
        Assert.Contains("Ya hay un log", caso.Cambiar(@"C:\Otra").Errores[0], StringComparison.Ordinal);

        escenario.Entorno.ProblemaCarpeta = "No se puede escribir en la carpeta.";
        Assert.Equal("No se puede escribir en la carpeta.", caso.Cambiar(@"C:\Tercera").Errores[0]);

        Assert.Null(escenario.Entorno.Configuracion!.CarpetaAuditoria);
        Assert.Empty(escenario.Auditoria.Eventos);
    }

    [Fact]
    public void Validar_no_registra_ni_cambia_nada()
    {
        var (caso, escenario, _) = Crear();

        Assert.True(caso.Validar(@"C:\SharePoint\Auditoria").Exitoso);
        Assert.False(caso.Validar(@"C:\SharePoint").Exitoso);

        Assert.Empty(escenario.Auditoria.Eventos);
        Assert.Null(escenario.Entorno.Configuracion!.CarpetaAuditoria);
    }

    [Fact]
    public void Si_no_se_puede_mover_la_configuracion_no_cambia()
    {
        var (caso, escenario, archivo) = Crear();
        archivo.Falla = true;

        var resultado = caso.Cambiar(@"C:\SharePoint\Auditoria");

        Assert.False(resultado.Exitoso);
        Assert.Contains("sigue en la carpeta anterior", resultado.Errores[0], StringComparison.Ordinal);
        Assert.Null(escenario.Entorno.Configuracion!.CarpetaAuditoria);
    }
}
