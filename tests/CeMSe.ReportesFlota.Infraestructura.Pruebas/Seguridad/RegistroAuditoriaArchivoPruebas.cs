using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Auditoria;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas.Seguridad;

public sealed class RegistroAuditoriaArchivoPruebas : IDisposable
{
    private const string ContrasenaAdmin = "Administrador-2026";

    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Auditoria").FullName;
    private readonly ConfiguracionArchivo _configuracion;
    private readonly EstadoLocal _estado;
    private readonly RepositorioUsuariosArchivo _usuarios;
    private readonly Usuario _admin = new(Guid.NewGuid(), "admin", "Admin", NivelAcceso.Administrador, true, DateTime.Today, "x");

    public RegistroAuditoriaArchivoPruebas()
    {
        _configuracion = new ConfiguracionArchivo(Path.Combine(_carpeta, "config.json"));
        _configuracion.Guardar(new ConfiguracionAplicacion(Path.Combine(_carpeta, "usuarios.sec"), null));
        _estado = new EstadoLocal(Path.Combine(_carpeta, "estado"));
        _usuarios = new RepositorioUsuariosArchivo(_configuracion, _estado, new Reloj(), iteracionesPbkdf2: 1_000);
        _usuarios.Inicializar(_admin, ContrasenaAdmin, "PC-OPER-03");
    }

    /// <summary>Cada máquina escribe su propio log (CA-01).</summary>
    private string RutaLog => Path.Combine(_carpeta, RegistroAuditoriaArchivo.ArchivoDeMaquina(Environment.MachineName));

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Los_eventos_se_guardan_cifrados_junto_al_archivo_de_usuarios()
    {
        var registro = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado);

        registro.Registrar(Evento("intruso"));
        registro.Registrar(Evento("otro.intruso"));

        var texto = File.ReadAllText(RutaLog);
        Assert.DoesNotContain("intruso", texto, StringComparison.Ordinal);
        var eventos = Leer();
        Assert.Equal([1L, 2L], eventos.Select(e => e.Secuencia));
        Assert.All(eventos, e => Assert.True(e.CadenaValida));
        Assert.Equal("intruso", eventos[0].Evento!.Usuario);
        Assert.Equal(AccionesAuditoria.IntentosFallidosRepetidos, eventos[0].Evento!.Accion);
        Assert.Equal("PC-OPER-03", eventos[1].Evento!.Maquina);
        Assert.Equal("5", eventos[1].Evento!.Detalle["intentos"]);
    }

    [Fact]
    public void Borrar_una_linea_rompe_la_cadena_y_se_detecta()
    {
        var registro = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado);
        for (var i = 0; i < 3; i++)
        {
            registro.Registrar(Evento($"u{i}"));
        }

        var lineas = File.ReadAllLines(RutaLog).ToList();
        lineas.RemoveAt(1);
        File.WriteAllLines(RutaLog, lineas);

        var eventos = Leer();
        Assert.True(eventos[0].CadenaValida);
        Assert.False(eventos[1].CadenaValida); // falta la secuencia 2
    }

    [Fact]
    public void Sin_acceso_a_la_carpeta_el_evento_espera_en_la_cola_local_y_se_escribe_despues()
    {
        var bloqueada = Path.Combine(_carpeta, "sharepoint-sin-sincronizar");
        File.WriteAllText(bloqueada, "un archivo con el nombre de la carpeta impide crearla");
        _configuracion.Guardar(new ConfiguracionAplicacion(Path.Combine(_carpeta, "usuarios.sec"), bloqueada));
        var registro = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado);

        registro.Registrar(Evento("primero"));
        Assert.Single(_estado.LeerPendientes());

        _configuracion.Guardar(new ConfiguracionAplicacion(Path.Combine(_carpeta, "usuarios.sec"), null));
        registro.Registrar(Evento("segundo"));

        Assert.Empty(_estado.LeerPendientes());
        Assert.Equal(["primero", "segundo"], Leer().Select(e => e.Evento!.Usuario));
    }

    [Fact]
    public void Si_borran_usuarios_sec_la_reinstalacion_se_avisa_al_log_y_a_la_clave_anteriores()
    {
        byte[] privadaAnterior;
        using (var llaves = _usuarios.Verificar(_usuarios.Cargar(), _admin.Id, ContrasenaAdmin)!)
        {
            privadaAnterior = [.. llaves.PrivadaAuditoria!];
        }

        File.Delete(Path.Combine(_carpeta, "usuarios.sec"));
        var intruso = new Usuario(Guid.NewGuid(), "intruso", "Otro", NivelAcceso.Administrador, true, DateTime.Today, "x");

        Assert.Equal(Path.Combine(_carpeta, "usuarios.sec"), _usuarios.InstalacionPrevia()!.RutaArchivoUsuarios);
        Assert.Throws<ArchivoUsuariosInvalidoException>(() => _usuarios.Inicializar(intruso, "Intruso-2026-x", "PC-OPER-03"));

        var registro = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado);
        registro.Registrar(Evento("intruso") with { Accion = AccionesAuditoria.ReinstalacionUsuarios });
        _usuarios.Inicializar(intruso, "Intruso-2026-x", "PC-OPER-03", reemplazaInstalacionPrevia: true);

        var aviso = Assert.Single(LectorAuditoria.Leer(RutaLog, privadaAnterior));
        Assert.Equal(AccionesAuditoria.ReinstalacionUsuarios, aviso.Evento!.Accion);
        Assert.Equal("intruso", aviso.Evento.Usuario);
        using var llavesIntruso = _usuarios.Verificar(_usuarios.Cargar(), intruso.Id, "Intruso-2026-x")!;
        Assert.Null(LectorAuditoria.Leer(RutaLog, llavesIntruso.PrivadaAuditoria!).Single().Evento);

        // El nuevo Administrador no lo puede leer, pero tampoco aparece como alteración.
        var lectura = new LectorAuditoriaArchivo(registro, _estado).Leer(llavesIntruso.PrivadaAuditoria!);
        Assert.Equal(0, lectura.ConProblemas);
        Assert.Equal(1, lectura.NoLegibles);
    }

    [Fact]
    public void El_lector_de_la_pantalla_descifra_y_marca_una_linea_alterada_sin_fallar()
    {
        var registro = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado);
        registro.Registrar(Evento("uno"));
        registro.Registrar(Evento("dos"));
        registro.Registrar(Evento("tres"));
        var lineas = File.ReadAllLines(RutaLog).ToList();
        lineas[1] = "{ esto no es una línea del log";
        File.WriteAllLines(RutaLog, lineas);

        using var llaves = _usuarios.Verificar(_usuarios.Cargar(), _admin.Id, ContrasenaAdmin)!;
        var lectura = new LectorAuditoriaArchivo(registro, _estado).Leer(llaves.PrivadaAuditoria!);

        Assert.Equal(_carpeta, lectura.Ruta);
        Assert.Equal(3, lectura.Eventos.Count);
        Assert.Equal("uno", lectura.Eventos[0].Usuario);
        Assert.True(lectura.Eventos[0].Integro);
        Assert.False(lectura.Eventos[1].Integro);
        Assert.Null(lectura.Eventos[1].Accion);
        Assert.False(lectura.Eventos[2].Integro); // su hashAnterior ya no coincide
        Assert.Equal("tres", lectura.Eventos[2].Usuario);
        Assert.Equal(2, lectura.ConProblemas);
    }

    [Fact]
    public void Mover_el_log_a_otra_carpeta_conserva_la_cadena_completa()
    {
        var registro = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado);
        registro.Registrar(Evento("antes"));
        var nueva = Directory.CreateDirectory(Path.Combine(_carpeta, "Auditoria SharePoint")).FullName;

        Assert.Equal(_carpeta, registro.CarpetaActual());
        Assert.False(registro.ExisteEn(nueva));
        registro.MoverA(nueva);
        _configuracion.Guardar(_configuracion.Cargar()! with { CarpetaAuditoria = nueva });
        registro.Registrar(Evento("despues"));

        Assert.False(File.Exists(RutaLog));
        using var llaves = _usuarios.Verificar(_usuarios.Cargar(), _admin.Id, ContrasenaAdmin)!;
        var lectura = new LectorAuditoriaArchivo(registro, _estado).Leer(llaves.PrivadaAuditoria!);
        Assert.Equal(nueva, lectura.Ruta);
        Assert.Equal(["antes", "despues"], lectura.Eventos.Select(e => e.Usuario));
        Assert.Equal(0, lectura.ConProblemas);
    }

    [Fact]
    public void Cada_maquina_escribe_su_log_y_la_pantalla_lee_todos_incluido_el_anterior_a_CA01()
    {
        var pc1 = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado, "PC-OPER-03");
        var pc2 = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado, "PC-SUPERVISOR");
        pc1.Registrar(Evento("en-pc1"));
        pc2.Registrar(Evento("en-pc2"));
        pc1.Registrar(Evento("otra-vez-pc1"));
        File.Copy(Path.Combine(_carpeta, RegistroAuditoriaArchivo.ArchivoDeMaquina("PC-OPER-03")),
            Path.Combine(_carpeta, RegistroAuditoriaArchivo.NombreArchivo)); // simula el log único de antes

        using var llaves = _usuarios.Verificar(_usuarios.Cargar(), _admin.Id, ContrasenaAdmin)!;
        var lectura = new LectorAuditoriaArchivo(pc1, _estado).Leer(llaves.PrivadaAuditoria!);

        Assert.True(File.Exists(Path.Combine(_carpeta, "auditoria_PC-SUPERVISOR.alog")));
        Assert.Equal(5, lectura.Eventos.Count);
        Assert.Equal(0, lectura.ConProblemas); // cada log tiene su propia cadena
        Assert.Equal(3, RegistroAuditoriaArchivo.Logs(_carpeta).Count);
    }

    [Fact]
    public void Sin_log_todavia_la_lectura_esta_vacia()
    {
        var registro = new RegistroAuditoriaArchivo(_configuracion, _usuarios, _estado);
        using var llaves = _usuarios.Verificar(_usuarios.Cargar(), _admin.Id, ContrasenaAdmin)!;

        var lectura = new LectorAuditoriaArchivo(registro, _estado).Leer(llaves.PrivadaAuditoria!);

        Assert.Empty(lectura.Eventos);
        Assert.Equal(0, lectura.Pendientes);
    }

    private IReadOnlyList<LectorAuditoria.EventoLeido> Leer()
    {
        using var llaves = _usuarios.Verificar(_usuarios.Cargar(), _admin.Id, ContrasenaAdmin)!;
        return LectorAuditoria.Leer(RutaLog, llaves.PrivadaAuditoria!);
    }

    private static EventoAuditoria Evento(string usuario) => new(
        new DateTime(2026, 11, 22, 10, 0, 0), AccionesAuditoria.IntentosFallidosRepetidos, usuario, "PC-OPER-03",
        new Dictionary<string, string> { ["intentos"] = "5" });

    private sealed class Reloj : IReloj
    {
        public DateTime Ahora => new(2026, 11, 22, 10, 0, 0);
    }
}
