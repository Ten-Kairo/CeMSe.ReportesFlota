using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;

/// <summary>Carpeta opcional del exe más reciente: cada máquina compara su exe (SHA-256) con el de esa carpeta.</summary>
public class ActualizacionExePruebas
{
    private const string Carpeta = @"C:\SharePoint\Ejecutable";
    private const string Propio = @"C:\Programas\CeMSe.ReportesFlota.exe";
    private static readonly string EnCarpeta = Path.Combine(Carpeta, ActualizacionExe.NombreExe);

    private sealed class Dobles : IConfiguracionActualizacion, IInspectorExe, IHuellaArchivos, ISistemaArchivos
    {
        public string? Guardada { get; set; }

        public Dictionary<string, string> Huellas { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string? ProblemaCarpeta { get; set; }

        public string? Carpeta() => Guardada;

        public void Guardar(string? carpeta) => Guardada = carpeta;

        public string? RutaPropia() => Propio;

        public string? Version(string ruta) => "2.1.0";

        public string Calcular(IReadOnlyList<string> rutas) => Huellas[rutas[0]];

        public bool Existe(string ruta) => Huellas.ContainsKey(ruta);

        public string? ProblemaParaEscribir(string carpeta) => ProblemaCarpeta;
    }

    private static (ActualizacionExe Caso, Dobles Dobles, Escenario Escenario) Crear(NivelAcceso? nivel = NivelAcceso.Administrador)
    {
        var escenario = new Escenario();
        if (nivel is { } n)
        {
            escenario.Repositorio.Agregar("usuario", n, "Correcta-12345");
            escenario.EntrarComo("usuario", "Correcta-12345");
        }

        var dobles = new Dobles();
        var caso = new ActualizacionExe(dobles, dobles, dobles, dobles, escenario.Contexto, escenario.Auditoria, escenario.Entorno, escenario.Entorno);
        escenario.Auditoria.Eventos.Clear();
        return (caso, dobles, escenario);
    }

    [Fact]
    public void Sin_carpeta_establecida_no_compara_ni_avisa()
    {
        var (caso, _, _) = Crear();

        var revision = caso.Revisar();

        Assert.Equal(EstadoActualizacion.SinConfigurar, revision.Estado);
        Assert.Null(revision.Aviso);
    }

    [Fact]
    public void Con_el_mismo_exe_no_avisa()
    {
        var (caso, dobles, _) = Crear(NivelAcceso.Operador);
        dobles.Guardada = Carpeta;
        dobles.Huellas[Propio] = "AAA";
        dobles.Huellas[EnCarpeta] = "AAA";

        var revision = caso.Revisar();

        Assert.Equal(EstadoActualizacion.AlDia, revision.Estado);
        Assert.Null(revision.Aviso);
    }

    [Fact]
    public void Con_un_exe_distinto_avisa_a_cualquier_nivel_con_la_version_y_la_ruta()
    {
        var (caso, dobles, _) = Crear(NivelAcceso.Operador);
        dobles.Guardada = Carpeta;
        dobles.Huellas[Propio] = "AAA";
        dobles.Huellas[EnCarpeta] = "BBB"; // aunque tuviera el mismo número de versión

        var revision = caso.Revisar();

        Assert.Equal(EstadoActualizacion.Distinto, revision.Estado);
        Assert.Contains("versión 2.1.0", revision.Aviso, StringComparison.Ordinal);
        Assert.Contains(EnCarpeta, revision.Aviso, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(NivelAcceso.Administrador, true)]
    [InlineData(NivelAcceso.Operador, false)]
    public void Si_la_carpeta_no_tiene_el_exe_solo_avisa_al_Administrador(NivelAcceso nivel, bool avisa)
    {
        var (caso, dobles, _) = Crear(nivel);
        dobles.Guardada = Carpeta;
        dobles.Huellas[Propio] = "AAA";

        var revision = caso.Revisar();

        Assert.Equal(EstadoActualizacion.SinExeEnCarpeta, revision.Estado);
        Assert.Equal(avisa, revision.Aviso is not null);
    }

    [Fact]
    public void Establecer_y_vaciar_la_carpeta_queda_en_la_auditoria()
    {
        var (caso, dobles, escenario) = Crear();

        Assert.True(caso.Cambiar(Carpeta).Exitoso);
        Assert.Equal(Carpeta, dobles.Guardada);
        Assert.True(caso.Cambiar(null).Exitoso);
        Assert.Null(dobles.Guardada);

        Assert.Equal([AccionesAuditoria.CarpetaActualizacionCambiada, AccionesAuditoria.CarpetaActualizacionCambiada], escenario.Acciones);
        Assert.Equal((Carpeta, "(ninguna)"), (escenario.Auditoria.Eventos[1].Detalle["CarpetaAnterior"], escenario.Auditoria.Eventos[1].Detalle["CarpetaNueva"]));
    }

    [Fact]
    public void Solo_el_Administrador_cambia_la_carpeta_y_una_carpeta_sin_permiso_se_rechaza()
    {
        var (auditor, _, _) = Crear(NivelAcceso.Auditor);
        Assert.False(auditor.Cambiar(Carpeta).Exitoso);

        var (caso, dobles, _) = Crear();
        dobles.ProblemaCarpeta = "No se puede escribir en la carpeta.";
        Assert.False(caso.Cambiar(Carpeta).Exitoso);
        Assert.Null(dobles.Guardada);
    }

    [Fact]
    public void La_configuracion_inicial_guarda_la_carpeta_opcional()
    {
        var escenario = new Escenario();
        var dobles = new Dobles();
        var actualizacion = new ActualizacionExe(dobles, dobles, dobles, dobles, escenario.Contexto, escenario.Auditoria, escenario.Entorno, escenario.Entorno);
        escenario.Entorno.Configuracion = null;
        var inicial = new ConfiguracionInicial(escenario.Entorno, escenario.Repositorio, escenario.Entorno, escenario.Entorno,
            escenario.Entorno, escenario.Auditoria, escenario.Flotillas, actualizacion);

        var resultado = inicial.CrearPrimerAdministrador(new SolicitudPrimerAdministrador(
            @"C:\SharePoint", "admin", "Administrador", "Admin-Prueba-2026", "Admin-Prueba-2026", CarpetaExeReciente: Carpeta));

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        Assert.Equal(Carpeta, dobles.Guardada);
        Assert.Contains(AccionesAuditoria.CarpetaActualizacionCambiada, escenario.Acciones);
    }
}
