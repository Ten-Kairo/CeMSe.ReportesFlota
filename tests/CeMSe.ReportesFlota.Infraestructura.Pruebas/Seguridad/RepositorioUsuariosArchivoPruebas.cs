using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Seguridad;
using CeMSe.ReportesFlota.Infraestructura.Sistema;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas.Seguridad;

public sealed class RepositorioUsuariosArchivoPruebas : IDisposable
{
    private const string ContrasenaAdmin = "Administrador-2026";
    private const int IteracionesDePrueba = 1_000; // En producción: 600 000.

    private readonly string _carpeta = Directory.CreateTempSubdirectory("CeMSe.ReportesFlota.Seguridad").FullName;
    private readonly RepositorioUsuariosArchivo _repositorio;
    private readonly ClaveRecuperacion _clave;
    private readonly Usuario _admin;

    public RepositorioUsuariosArchivoPruebas()
    {
        _repositorio = NuevoRepositorio(_carpeta, "estado");
        _admin = Usuario("admin", NivelAcceso.Administrador);
        _clave = _repositorio.Inicializar(_admin, ContrasenaAdmin, "PC-OPER-03");
    }

    public void Dispose() => Directory.Delete(_carpeta, recursive: true);

    [Fact]
    public void Inicializar_crea_un_archivo_verificable_con_el_primer_administrador()
    {
        var archivo = _repositorio.Cargar();

        var cuenta = Assert.Single(archivo.Cuentas);
        Assert.Equal("admin", cuenta.Usuario.NombreUsuario);
        Assert.True(cuenta.CredencialIntegra);
        Assert.False(cuenta.DebeCambiarContrasena);
        Assert.Equal(["PC-OPER-03"], archivo.MaquinasAutorizadas);
        Assert.Matches("^([A-Z2-7]{4}-){7}[A-Z2-7]{4}$", _clave.Texto);
    }

    [Fact]
    public void El_archivo_no_contiene_nombres_ni_contrasenas_legibles()
    {
        var texto = File.ReadAllText(RutaArchivo(_carpeta));

        Assert.DoesNotContain("admin", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ContrasenaAdmin, texto, StringComparison.Ordinal);
    }

    [Fact]
    public void El_administrador_desbloquea_las_claves_de_firma_y_de_auditoria()
    {
        var archivo = _repositorio.Cargar();

        using var llaves = _repositorio.Verificar(archivo, _admin.Id, ContrasenaAdmin);

        Assert.NotNull(llaves);
        Assert.NotNull(llaves.PrivadaFirma);
        Assert.NotNull(llaves.PrivadaAuditoria);
    }

    [Fact]
    public void Contrasena_incorrecta_no_desbloquea_nada()
    {
        Assert.Null(_repositorio.Verificar(_repositorio.Cargar(), _admin.Id, "otra-contrasena"));
    }

    [Theory]
    [InlineData(NivelAcceso.Operador, false, false)]
    [InlineData(NivelAcceso.Auditor, true, false)]
    [InlineData(NivelAcceso.Administrador, true, true)]
    public void Cada_nivel_recibe_solo_las_claves_que_le_tocan(NivelAcceso nivel, bool auditoria, bool firma)
    {
        var nuevo = Crear("jperez", nivel, "Temporal-12345");

        using var llaves = _repositorio.Verificar(_repositorio.Cargar(), nuevo.Id, "Temporal-12345");

        Assert.NotNull(llaves);
        Assert.Equal(auditoria, llaves.PrivadaAuditoria is not null);
        Assert.Equal(firma, llaves.PrivadaFirma is not null);
        Assert.True(_repositorio.Cargar().BuscarPorId(nuevo.Id)!.DebeCambiarContrasena);
    }

    [Fact]
    public void El_usuario_cambia_su_contrasena_sin_la_clave_de_firma()
    {
        var operador = Crear("jperez", NivelAcceso.Operador, "Temporal-12345");
        var archivo = _repositorio.Cargar();
        using (var llaves = _repositorio.Verificar(archivo, operador.Id, "Temporal-12345")!)
        {
            Assert.Null(llaves.PrivadaFirma);
            _repositorio.CambiarContrasenaPropia(archivo, llaves, "MiNuevaClave-99");
        }

        var actualizado = _repositorio.Cargar();
        Assert.Null(_repositorio.Verificar(actualizado, operador.Id, "Temporal-12345"));
        Assert.NotNull(_repositorio.Verificar(actualizado, operador.Id, "MiNuevaClave-99"));
        Assert.False(actualizado.BuscarPorId(operador.Id)!.DebeCambiarContrasena);
    }

    [Fact]
    public void Subir_de_nivel_entrega_la_clave_de_auditoria_y_bajar_la_quita()
    {
        var usuario = Crear("mlopez", NivelAcceso.Operador, "Temporal-12345");

        AplicarComoAdmin(new CambiarNivel("admin", usuario.Id, NivelAcceso.Auditor));
        using (var llaves = _repositorio.Verificar(_repositorio.Cargar(), usuario.Id, "Temporal-12345")!)
        {
            Assert.NotNull(llaves.PrivadaAuditoria);
        }

        AplicarComoAdmin(new CambiarNivel("admin", usuario.Id, NivelAcceso.Operador));
        using var sinAuditoria = _repositorio.Verificar(_repositorio.Cargar(), usuario.Id, "Temporal-12345")!;
        Assert.Null(sinAuditoria.PrivadaAuditoria);
    }

    [Fact]
    public void Restablecer_contrasena_invalida_la_anterior_y_obliga_a_cambiarla()
    {
        var usuario = Crear("mlopez", NivelAcceso.Operador, "Temporal-12345");

        AplicarComoAdmin(new RestablecerContrasena("admin", usuario.Id, "Restablecida-777"));

        var archivo = _repositorio.Cargar();
        Assert.Null(_repositorio.Verificar(archivo, usuario.Id, "Temporal-12345"));
        Assert.NotNull(_repositorio.Verificar(archivo, usuario.Id, "Restablecida-777"));
        Assert.True(archivo.BuscarPorId(usuario.Id)!.DebeCambiarContrasena);
    }

    [Fact]
    public void Desactivar_y_autorizar_maquina_quedan_en_el_archivo()
    {
        var usuario = Crear("mlopez", NivelAcceso.Operador, "Temporal-12345");

        AplicarComoAdmin(new CambiarEstado("admin", usuario.Id, false));
        AplicarComoAdmin(new AutorizarMaquina("admin", "PC-NUEVA"));

        var archivo = _repositorio.Cargar();
        Assert.False(archivo.BuscarPorId(usuario.Id)!.Usuario.Activo);
        Assert.Equal(["PC-OPER-03", "PC-NUEVA"], archivo.MaquinasAutorizadas); // se agrega, no reemplaza (CA-01)
    }

    [Fact]
    public void Un_archivo_alterado_se_rechaza()
    {
        var ruta = RutaArchivo(_carpeta);
        var exterior = Json.Leer<ExteriorDto>(File.ReadAllBytes(ruta));
        var cifrado = Cripto.DeB64(exterior.Contenido.Cifrado);
        cifrado[cifrado.Length / 2] ^= 0x01;
        var alterado = exterior with { Contenido = exterior.Contenido with { Cifrado = Cripto.B64(cifrado) } };
        File.WriteAllBytes(ruta, Json.Bytes(alterado));

        Assert.Throws<ArchivoUsuariosInvalidoException>(_repositorio.Cargar);
    }

    [Fact]
    public void Un_archivo_reemplazado_por_otro_firmado_con_otra_clave_se_rechaza()
    {
        var otraCarpeta = Path.Combine(_carpeta, "otro");
        Directory.CreateDirectory(otraCarpeta);
        NuevoRepositorio(otraCarpeta, "estado-otro").Inicializar(Usuario("intruso", NivelAcceso.Administrador), "Intruso-123456", "PC-OPER-03");

        File.Copy(RutaArchivo(otraCarpeta), RutaArchivo(_carpeta), overwrite: true);

        var error = Assert.Throws<ArchivoUsuariosInvalidoException>(_repositorio.Cargar);
        Assert.Contains("clave distinta", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Una_credencial_reemplazada_deja_fuera_solo_a_esa_cuenta()
    {
        // Alguien con acceso al archivo copia la credencial del admin sobre la del operador para entrar
        // como operador con la contraseña del admin: la firma no corresponde y la cuenta queda bloqueada.
        var operador = Crear("jperez", NivelAcceso.Operador, "Temporal-12345");
        ModificarInterior(archivo => archivo with
        {
            Credenciales = new Dictionary<string, FirmadoDto>(archivo.Credenciales)
            {
                [operador.Id.ToString()] = archivo.Credenciales[_admin.Id.ToString()],
            },
        });

        var cargado = _repositorio.Cargar();

        Assert.False(cargado.BuscarPorId(operador.Id)!.CredencialIntegra);
        Assert.True(cargado.BuscarPorId(_admin.Id)!.CredencialIntegra);
    }

    [Fact]
    public void Agregarse_como_administrador_editando_la_estructura_rompe_la_firma()
    {
        ModificarInterior(archivo =>
        {
            var estructura = Json.Leer<EstructuraDto>(Cripto.DeB64(archivo.Estructura.Datos));
            var alterada = estructura with { MaquinaAutorizada = "PC-INTRUSO", MaquinasAutorizadas = ["PC-INTRUSO"] };
            return archivo with { Estructura = archivo.Estructura with { Datos = Cripto.B64(Json.Bytes(alterada)) } };
        });

        var error = Assert.Throws<ArchivoUsuariosInvalidoException>(_repositorio.Cargar);
        Assert.Contains("firma", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Abre el archivo como lo haría alguien que conoce el formato y la clave de ofuscación.</summary>
    private void ModificarInterior(Func<ArchivoDto, ArchivoDto> cambio)
    {
        var ruta = RutaArchivo(_carpeta);
        var exterior = Json.Leer<ExteriorDto>(File.ReadAllBytes(ruta));
        var interior = Json.Leer<ArchivoDto>(Cripto.Abrir(RepositorioUsuariosArchivo.ClaveOfuscacion, exterior.Contenido)!);
        var nuevo = exterior with { Contenido = Cripto.Sellar(RepositorioUsuariosArchivo.ClaveOfuscacion, Json.Bytes(cambio(interior))) };
        File.WriteAllBytes(ruta, Json.Bytes(nuevo));
    }

    [Fact]
    public void Un_archivo_del_formato_IncidentesTrafico_se_abre_y_se_convierte_al_formato_nuevo()
    {
        var ruta = RutaArchivo(_carpeta);
        var exterior = Json.Leer<ExteriorDto>(File.ReadAllBytes(ruta));
        var interior = Cripto.Abrir(RepositorioUsuariosArchivo.ClaveOfuscacion, exterior.Contenido)!;
        var anterior = new ExteriorDto("IncidentesTrafico.Usuarios", 1, Cripto.Sellar(RepositorioUsuariosArchivo.ClaveOfuscacionAnterior, interior));
        File.WriteAllBytes(ruta, Json.Bytes(anterior)); // como lo dejó IncidentesTrafico.exe

        var archivo = _repositorio.Cargar();

        Assert.Equal("admin", Assert.Single(archivo.Cuentas).Usuario.NombreUsuario);
        Assert.Equal("CeMSe.ReportesFlota.Usuarios", Json.Leer<ExteriorDto>(File.ReadAllBytes(ruta)).Formato);
        using var llaves = _repositorio.Verificar(_repositorio.Cargar(), _admin.Id, ContrasenaAdmin);
        Assert.NotNull(llaves); // mismas cuentas, firmas y contraseñas
        AplicarComoAdmin(new AutorizarMaquina("admin", "PC-NUEVA")); // y se puede seguir guardando sin conflicto
        Assert.Contains("PC-NUEVA", _repositorio.Cargar().MaquinasAutorizadas);
    }

    [Fact]
    public void Guardar_sobre_una_version_vieja_es_un_conflicto()
    {
        var vieja = _repositorio.Cargar();
        AplicarComoAdmin(new AutorizarMaquina("admin", "PC-NUEVA"));

        using var llaves = _repositorio.Verificar(_repositorio.Cargar(), _admin.Id, ContrasenaAdmin)!;
        Assert.Throws<ConflictoArchivoUsuariosException>(() =>
            _repositorio.Aplicar(vieja, llaves, new AutorizarMaquina("admin", "OTRA")));
    }

    [Fact]
    public void La_clave_de_recuperacion_desbloquea_firma_y_auditoria()
    {
        var archivo = _repositorio.Cargar();

        using var recuperadas = _repositorio.DesbloquearConRecuperacion(archivo, _clave.Texto.ToLowerInvariant().Replace("-", " "));

        Assert.NotNull(recuperadas);
        Assert.NotNull(recuperadas.PrivadaFirma);
        Assert.NotNull(recuperadas.PrivadaAuditoria);
        Assert.Null(_repositorio.DesbloquearConRecuperacion(archivo, "AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH"));
    }

    [Fact]
    public void Con_la_recuperacion_se_puede_crear_un_administrador_nuevo()
    {
        var archivo = _repositorio.Cargar();
        using var recuperadas = _repositorio.DesbloquearConRecuperacion(archivo, _clave.Texto)!;
        var nuevo = Usuario("admin2", NivelAcceso.Administrador);

        _repositorio.Aplicar(archivo, recuperadas, new CrearUsuario("(recuperación)", nuevo, "NuevoAdmin-2026", DebeCambiarContrasena: false));

        using var llaves = _repositorio.Verificar(_repositorio.Cargar(), nuevo.Id, "NuevoAdmin-2026");
        Assert.NotNull(llaves?.PrivadaFirma);
    }

    private Usuario Crear(string nombre, NivelAcceso nivel, string contrasena)
    {
        var usuario = Usuario(nombre, nivel);
        AplicarComoAdmin(new CrearUsuario("admin", usuario, contrasena));
        return usuario;
    }

    private void AplicarComoAdmin(CambioUsuarios cambio)
    {
        var archivo = _repositorio.Cargar();
        using var llaves = _repositorio.Verificar(archivo, _admin.Id, ContrasenaAdmin)!;
        _repositorio.Aplicar(archivo, llaves, cambio);
    }

    private static Usuario Usuario(string nombre, NivelAcceso nivel) =>
        new(Guid.NewGuid(), nombre, nombre.ToUpperInvariant(), nivel, true, new DateTime(2026, 11, 22), "admin");

    private static string RutaArchivo(string carpeta) => Path.Combine(carpeta, "usuarios.sec");

    private static RepositorioUsuariosArchivo NuevoRepositorio(string carpeta, string estado)
    {
        var configuracion = new ConfiguracionArchivo(Path.Combine(carpeta, "config.json"));
        configuracion.Guardar(new ConfiguracionAplicacion(RutaArchivo(carpeta), null));
        return new RepositorioUsuariosArchivo(
            configuracion, new EstadoLocal(Path.Combine(carpeta, estado)), new RelojFijo(), IteracionesDePrueba);
    }

    private sealed class RelojFijo : IReloj
    {
        public DateTime Ahora => new(2026, 11, 22, 10, 0, 0);
    }
}
