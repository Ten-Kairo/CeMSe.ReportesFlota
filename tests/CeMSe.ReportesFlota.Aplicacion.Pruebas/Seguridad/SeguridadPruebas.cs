using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;

public class InicioSesionPruebas
{
    private const string Clave = "Correcta-12345";

    [Fact]
    public void Credenciales_correctas_abren_sesion()
    {
        var escenario = new Escenario();
        var usuario = escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);

        var resultado = escenario.InicioSesion.Iniciar("  JPerez ", Clave);

        Assert.True(resultado.Exitoso);
        Assert.Equal(usuario.Id, escenario.Contexto.Actual!.Usuario.Id);
    }

    [Theory]
    [InlineData("jperez", "otra-contrasena")]
    [InlineData("noexiste", Clave)]
    public void Credenciales_incorrectas_dan_el_mismo_mensaje(string usuario, string contrasena)
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);

        var resultado = escenario.InicioSesion.Iniciar(usuario, contrasena);

        Assert.False(resultado.Exitoso);
        Assert.Equal(InicioSesion.MensajeCredencialesIncorrectas, resultado.Error);
        Assert.Null(escenario.Contexto.Actual);
    }

    [Fact]
    public void Usuario_desactivado_no_entra()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("mlopez", NivelAcceso.Operador, Clave, activo: false);

        Assert.False(escenario.InicioSesion.Iniciar("mlopez", Clave).Exitoso);
    }

    [Fact]
    public void Cuatro_fallos_no_registran_nada()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);

        Fallar(escenario, "jperez", IntentosInicioSesion.FallidosParaRegistrar - 1);

        Assert.Empty(escenario.Auditoria.Eventos);
    }

    [Fact]
    public void Al_quinto_fallo_se_registra_con_que_usuario_intentaron_entrar()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);

        Fallar(escenario, " JPerez ", IntentosInicioSesion.FallidosParaRegistrar);

        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(Auditoria.AccionesAuditoria.IntentosFallidosRepetidos, evento.Accion);
        Assert.Equal("JPerez", evento.Usuario); // tal como se escribió
        Assert.Equal("PC-OPER-03", evento.Maquina);
        Assert.Equal("5", evento.Detalle["intentos"]);
        Assert.DoesNotContain(evento.Detalle.Values, v => v.Contains("mal", StringComparison.Ordinal)); // nunca la contraseña
    }

    [Fact]
    public void No_hay_bloqueo_la_contrasena_correcta_entra_despues_de_cinco_fallos()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        Fallar(escenario, "jperez", IntentosInicioSesion.FallidosParaRegistrar);

        Assert.True(escenario.InicioSesion.Iniciar("jperez", Clave).Exitoso);
    }

    [Fact]
    public void El_conteo_vuelve_a_empezar_tras_registrar_cada_cinco_fallos()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);

        Fallar(escenario, "jperez", (IntentosInicioSesion.FallidosParaRegistrar * 2) + 2);

        Assert.Equal(2, escenario.Auditoria.Eventos.Count);
        Assert.Equal(2, escenario.Intentos.Obtener("jperez").Fallidos);
    }

    [Fact]
    public void Tambien_se_registran_los_intentos_con_un_usuario_que_no_existe()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);

        Fallar(escenario, "administrador", IntentosInicioSesion.FallidosParaRegistrar);

        Assert.Equal("administrador", Assert.Single(escenario.Auditoria.Eventos).Usuario);
    }

    [Fact]
    public void Entrar_bien_reinicia_el_conteo_de_fallos()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        Fallar(escenario, "jperez", IntentosInicioSesion.FallidosParaRegistrar - 1);

        escenario.EntrarComo("jperez", Clave);
        Fallar(escenario, "jperez", 1);

        Assert.Equal(1, escenario.Intentos.Obtener("jperez").Fallidos);
        Assert.Empty(escenario.Auditoria.Eventos);
    }

    private static void Fallar(Escenario escenario, string usuario, int veces)
    {
        for (var i = 0; i < veces; i++)
        {
            Assert.False(escenario.InicioSesion.Iniciar(usuario, "mal-contrasena").Exitoso);
        }
    }

    [Fact]
    public void En_otra_maquina_un_operador_no_entra()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        escenario.Entorno.NombreMaquina = "PC-COPIADA";

        var resultado = escenario.InicioSesion.Iniciar("jperez", Clave);

        Assert.False(resultado.Exitoso);
        Assert.Contains("no está autorizada", resultado.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void En_otra_maquina_el_administrador_solo_puede_reautorizarla()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        escenario.Entorno.NombreMaquina = "PC-NUEVA";

        var resultado = escenario.InicioSesion.Iniciar("admin", Clave);

        Assert.True(resultado.SoloReautorizacion);
        Assert.False(escenario.Contexto.Actual!.Puede(Permiso.ProcesarArchivos));
        Assert.False(escenario.Contexto.Actual.Puede(Permiso.AdministrarUsuarios));

        Assert.True(escenario.Usuarios.ReautorizarEstaMaquina().Exitoso);
        Assert.Equal(["PC-OPER-03", "PC-NUEVA"], escenario.Repositorio.Maquinas); // la anterior sigue autorizada
        Assert.Null(escenario.Contexto.Actual); // se vuelve a entrar ya autorizado
    }

    [Fact]
    public void Contrasena_temporal_obliga_a_cambiarla()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave, debeCambiar: true);

        Assert.True(escenario.InicioSesion.Iniciar("jperez", Clave).DebeCambiarContrasena);
    }

    [Fact]
    public void La_recuperacion_crea_un_administrador_y_entra_con_el()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);

        var resultado = escenario.InicioSesion.IniciarConRecuperacion(new SolicitudRecuperacion(
            RepositorioFalso.ClaveRecuperacionValida, "admin2", "Nuevo Admin", "NuevoAdmin-2026", "NuevoAdmin-2026"));

        Assert.True(resultado.Exitoso);
        Assert.False(resultado.DebeCambiarContrasena);
        Assert.Equal("admin2", escenario.Contexto.Actual!.Usuario.NombreUsuario);
        Assert.Equal(NivelAcceso.Administrador, escenario.Contexto.Actual.Usuario.Nivel);
    }

    [Fact]
    public void Clave_de_recuperacion_incorrecta_no_crea_nada()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);

        var resultado = escenario.InicioSesion.IniciarConRecuperacion(new SolicitudRecuperacion(
            "ZZZZ", "admin2", "Nuevo Admin", "NuevoAdmin-2026", "NuevoAdmin-2026"));

        Assert.False(resultado.Exitoso);
        Assert.Empty(escenario.Repositorio.Cambios);
    }
}

public class GestionUsuariosPruebas
{
    private const string Clave = "Correcta-12345";

    [Fact]
    public void El_auditor_ve_la_lista_pero_no_crea_ni_modifica()
    {
        var escenario = new Escenario();
        var operador = escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        escenario.Repositorio.Agregar("auditor", NivelAcceso.Auditor, Clave);
        escenario.EntrarComo("auditor", Clave);

        var lista = escenario.Usuarios.Listar();
        var crear = escenario.Usuarios.Crear(new SolicitudNuevoUsuario("nuevo", "Nuevo", NivelAcceso.Operador, "Temporal-12345", "Temporal-12345"));
        var desactivar = escenario.Usuarios.CambiarEstado(operador.Id, false);

        Assert.True(lista.Exitoso);
        Assert.Equal(2, lista.Valor!.Count);
        Assert.False(crear.Exitoso);
        Assert.False(desactivar.Exitoso);
        Assert.Empty(escenario.Repositorio.Cambios);
    }

    [Fact]
    public void El_operador_no_ve_la_lista()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        escenario.EntrarComo("jperez", Clave);

        Assert.False(escenario.Usuarios.Listar().Exitoso);
    }

    [Fact]
    public void El_administrador_crea_un_usuario_con_contrasena_temporal()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        escenario.EntrarComo("admin", Clave);

        var resultado = escenario.Usuarios.Crear(
            new SolicitudNuevoUsuario("JPerez", "Juan Pérez", NivelAcceso.Operador, "Temporal-12345", "Temporal-12345"));

        Assert.True(resultado.Exitoso);
        var alta = Assert.IsType<CrearUsuario>(Assert.Single(escenario.Repositorio.Cambios));
        Assert.Equal("jperez", alta.Usuario.NombreUsuario);
        Assert.Equal("admin", alta.Usuario.CreadoPor);
        Assert.True(alta.DebeCambiarContrasena);
    }

    [Fact]
    public void No_se_repiten_nombres_de_usuario()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        escenario.EntrarComo("admin", Clave);

        var resultado = escenario.Usuarios.Crear(
            new SolicitudNuevoUsuario("JPEREZ", "Otro", NivelAcceso.Operador, "Temporal-12345", "Temporal-12345"));

        Assert.False(resultado.Exitoso);
        Assert.Contains("Ya existe", resultado.Errores[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Contrasena_temporal_debe_cumplir_la_politica()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        escenario.EntrarComo("admin", Clave);

        var resultado = escenario.Usuarios.Crear(new SolicitudNuevoUsuario("jperez", "Juan", NivelAcceso.Operador, "corta", "corta"));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("al menos 10", StringComparison.Ordinal));
    }

    [Fact]
    public void El_administrador_no_se_modifica_a_si_mismo()
    {
        var escenario = new Escenario();
        var admin = escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        escenario.EntrarComo("admin", Clave);

        Assert.False(escenario.Usuarios.CambiarNivel(admin.Id, NivelAcceso.Operador).Exitoso);
        Assert.False(escenario.Usuarios.CambiarEstado(admin.Id, false).Exitoso);
        Assert.Empty(escenario.Repositorio.Cambios);
    }

    [Fact]
    public void El_administrador_cambia_nivel_restablece_y_desactiva_a_otros()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        var operador = escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        escenario.EntrarComo("admin", Clave);

        Assert.True(escenario.Usuarios.CambiarNivel(operador.Id, NivelAcceso.Auditor).Exitoso);
        Assert.True(escenario.Usuarios.RestablecerContrasena(operador.Id, "Nueva-temporal-1", "Nueva-temporal-1").Exitoso);
        Assert.True(escenario.Usuarios.CambiarEstado(operador.Id, false).Exitoso);
        Assert.Equal(3, escenario.Repositorio.Cambios.Count);
    }
}

public class GestionContrasenaPruebas
{
    [Fact]
    public void El_usuario_cambia_su_contrasena_verificando_la_actual()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, "Temporal-12345", debeCambiar: true);
        escenario.EntrarComo("jperez", "Temporal-12345");

        var mal = escenario.Contrasena.CambiarPropia("no-es-la-actual", "MiNueva-12345", "MiNueva-12345");
        var bien = escenario.Contrasena.CambiarPropia("Temporal-12345", "MiNueva-12345", "MiNueva-12345");

        Assert.False(mal.Exitoso);
        Assert.True(bien.Exitoso);
        Assert.False(escenario.Repositorio.Cargar().Cuentas.Single().DebeCambiarContrasena);
    }

    [Fact]
    public void La_nueva_debe_ser_distinta_y_coincidir_con_la_confirmacion()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, "Temporal-12345");
        escenario.EntrarComo("jperez", "Temporal-12345");

        var resultado = escenario.Contrasena.CambiarPropia("Temporal-12345", "Temporal-12345", "otra-cosa-1234");

        Assert.False(resultado.Exitoso);
        Assert.Equal(2, resultado.Errores.Count);
    }
}

public class ConfiguracionInicialPruebas
{
    [Fact]
    public void Sin_configuracion_pide_la_carpeta_y_luego_crea_el_administrador()
    {
        var escenario = new Escenario();
        escenario.Entorno.Configuracion = null;

        Assert.Equal(EstadoArranque.SinConfiguracion, escenario.ConfiguracionInicial.Diagnosticar().Estado);

        var sinCarpeta = escenario.ConfiguracionInicial.CrearPrimerAdministrador(
            new SolicitudPrimerAdministrador(null, "admin", "Administrador", "Admin-2026-xyz", "Admin-2026-xyz"));
        var conCarpeta = escenario.ConfiguracionInicial.CrearPrimerAdministrador(
            new SolicitudPrimerAdministrador(@"C:\SharePoint\App", "admin", "Administrador", "Admin-2026-xyz", "Admin-2026-xyz"));

        Assert.False(sinCarpeta.Exitoso);
        Assert.True(conCarpeta.Exitoso);
        Assert.Equal(RepositorioFalso.ClaveRecuperacionValida, conCarpeta.Valor!.Texto);
        Assert.Equal(Path.Combine(@"C:\SharePoint\App", "usuarios.sec"), escenario.Entorno.Configuracion!.RutaArchivoUsuarios);
        Assert.Equal("PC-OPER-03", escenario.Repositorio.Maquina);
        Assert.Equal(EstadoArranque.Listo, escenario.ConfiguracionInicial.Diagnosticar().Estado);
    }

    [Fact]
    public void Una_carpeta_sin_permiso_de_escritura_se_rechaza_antes_de_guardar_nada()
    {
        var escenario = new Escenario();
        escenario.Entorno.Configuracion = null;
        escenario.Entorno.ProblemaCarpeta = "No se puede escribir en la carpeta.";

        var resultado = escenario.ConfiguracionInicial.CrearPrimerAdministrador(
            new SolicitudPrimerAdministrador(@"C:\SharePoint\SoloLectura", "admin", "Administrador", "Admin-2026-xyz", "Admin-2026-xyz"));

        Assert.False(resultado.Exitoso);
        Assert.Contains("No se puede escribir en la carpeta.", resultado.Errores);
        Assert.Null(escenario.Entorno.Configuracion);
    }

    [Fact]
    public void No_se_puede_volver_a_crear_si_ya_existe_el_archivo()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, "Admin-2026-xyz");

        var resultado = escenario.ConfiguracionInicial.CrearPrimerAdministrador(
            new SolicitudPrimerAdministrador(null, "otro", "Otro", "Otro-2026-xyz1", "Otro-2026-xyz1"));

        Assert.False(resultado.Exitoso);
    }

    private static readonly SolicitudPrimerAdministrador Intruso =
        new(null, "intruso", "Otro Administrador", "Intruso-2026-x", "Intruso-2026-x");

    private static Escenario InstaladoYBorrado()
    {
        var escenario = new Escenario();
        Assert.True(escenario.ConfiguracionInicial.CrearPrimerAdministrador(
            new SolicitudPrimerAdministrador(null, "admin", "Administrador", "Admin-2026-xyz", "Admin-2026-xyz")).Exitoso);
        escenario.Repositorio.BorrarArchivo();
        return escenario;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Si_borran_el_archivo_o_config_json_no_se_ofrece_el_primer_uso(bool tambienSinConfiguracion)
    {
        var escenario = InstaladoYBorrado();
        if (tambienSinConfiguracion)
        {
            escenario.Entorno.Configuracion = null;
        }

        var diagnostico = escenario.ConfiguracionInicial.Diagnosticar();

        Assert.Equal(EstadoArranque.FaltaArchivoUsuarios, diagnostico.Estado);
        Assert.Contains(@"C:\SharePoint\usuarios.sec", diagnostico.Detalle, StringComparison.Ordinal);
    }

    [Fact]
    public void Sin_confirmar_la_reinstalacion_no_se_crea_otro_administrador()
    {
        var escenario = InstaladoYBorrado();

        var resultado = escenario.ConfiguracionInicial.CrearPrimerAdministrador(Intruso);

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("reinstalar", StringComparison.Ordinal));
        Assert.False(escenario.Repositorio.Existe());
        Assert.Empty(escenario.Auditoria.Eventos);
    }

    [Fact]
    public void La_reinstalacion_confirmada_queda_en_la_auditoria_antes_de_crear_el_archivo()
    {
        var escenario = InstaladoYBorrado();

        var resultado = escenario.ConfiguracionInicial.CrearPrimerAdministrador(Intruso with { ConfirmaReinstalacion = true });

        Assert.True(resultado.Exitoso);
        Assert.True(escenario.Repositorio.ReemplazoInstalacionPrevia);
        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(AccionesAuditoria.ReinstalacionUsuarios, evento.Accion);
        Assert.Equal("intruso", evento.Usuario);
        Assert.Equal(@"C:\SharePoint\usuarios.sec", evento.Detalle["ArchivoAnterior"]);
    }

    [Fact]
    public void La_primera_instalacion_no_pide_confirmar_ni_registra_reinstalacion()
    {
        var escenario = new Escenario();

        Assert.True(escenario.ConfiguracionInicial.CrearPrimerAdministrador(
            new SolicitudPrimerAdministrador(null, "admin", "Administrador", "Admin-2026-xyz", "Admin-2026-xyz")).Exitoso);
        Assert.False(escenario.Repositorio.ReemplazoInstalacionPrevia);
        Assert.Empty(escenario.Auditoria.Eventos);
    }
}
