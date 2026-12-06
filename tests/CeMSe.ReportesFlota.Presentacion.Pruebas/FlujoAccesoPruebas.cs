using CommunityToolkit.Mvvm.ComponentModel;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using CeMSe.ReportesFlota.Presentacion.Servicios;
using CeMSe.ReportesFlota.Presentacion.VistaModelos;

namespace CeMSe.ReportesFlota.Presentacion.Pruebas;

/// <summary>Arma Presentación sobre los dobles de seguridad, igual que la UI con el contenedor.</summary>
internal sealed class Aplicacion : IFabricaVistaModelos
{
    public Aplicacion()
    {
        Inactividad = new ControlInactividad(Escenario.Entorno);
        Flujo = new FlujoSesion(Navegador, this, Escenario.ConfiguracionInicial, Escenario.Contexto,
            Escenario.Salida, Inactividad);
    }

    public ControlInactividad Inactividad { get; }

    public CopiasFalsas Copias { get; } = new();

    public Escenario Escenario { get; } = new();

    public Navegador Navegador { get; } = new();

    public FlujoSesion Flujo { get; }

    public DialogosFalsos Dialogos { get; } = new();

    public ObservableObject? Pantalla => Navegador.Actual;

    public T Crear<T>()
        where T : ObservableObject
    {
        object vistaModelo = typeof(T).Name switch
        {
            nameof(PrimerUsoVistaModelo) => new PrimerUsoVistaModelo(Escenario.ConfiguracionInicial, Dialogos, Flujo),
            nameof(InicioSesionVistaModelo) => new InicioSesionVistaModelo(Escenario.InicioSesion, Flujo, Escenario.Entorno),
            nameof(RecuperacionAccesoVistaModelo) => new RecuperacionAccesoVistaModelo(Escenario.InicioSesion, Flujo),
            nameof(CambioContrasenaVistaModelo) => new CambioContrasenaVistaModelo(Escenario.Contrasena, Flujo),
            nameof(ReautorizarMaquinaVistaModelo) => new ReautorizarMaquinaVistaModelo(Escenario.Usuarios, Flujo, Escenario.Entorno),
            nameof(PrincipalVistaModelo) => new PrincipalVistaModelo(Escenario.Contexto, Flujo, this),
            nameof(UsuariosVistaModelo) => new UsuariosVistaModelo(Escenario.Usuarios, Escenario.Contexto, Dialogos),
            nameof(CalendarioVistaModelo) => new CalendarioVistaModelo(new global::CeMSe.ReportesFlota.Aplicacion.Procesos.CalendarioTurnos(new IndiceEnMemoria(), Escenario.Contexto, Escenario.Entorno), Escenario.Entorno),
            nameof(InicioVistaModelo) => new InicioVistaModelo(new AvisosAdministrador(Copias, Escenario.Contexto)),
            _ => throw new NotSupportedException(typeof(T).Name),
        };
        return (T)vistaModelo;
    }
}

internal sealed class CopiasFalsas : ICopiasEnConflicto
{
    public List<string> Encontradas { get; } = [];

    public IReadOnlyList<string> Buscar() => Encontradas;
}

internal sealed class DialogosFalsos : IServicioDialogos
{
    public string? Carpeta { get; set; } = @"C:\SharePoint\App";

    public bool RespuestaConfirmar { get; set; } = true;

    /// <summary>Archivos que "elige" el usuario, en orden: cada diálogo toma el siguiente.</summary>
    public Queue<string> Archivos { get; } = new();

    public IReadOnlyList<string> SeleccionarArchivos(string titulo, string filtro) =>
        Archivos.TryDequeue(out var archivo) ? [archivo] : [];

    public string? SeleccionarCarpeta(string titulo) => Carpeta;

    public int Confirmaciones { get; private set; }

    public bool Confirmar(string titulo, string mensaje)
    {
        Confirmaciones++;
        return RespuestaConfirmar;
    }

    public void Informar(string titulo, string mensaje)
    {
    }

    public string? RutaGuardar { get; set; } = @"C:\Exportaciones\Bitácora.xlsx";

    public string? GuardarArchivo(string titulo, string filtro, string nombreSugerido) => RutaGuardar;

    public string? CarpetaAbierta { get; private set; }

    public void AbrirCarpeta(string ruta) => CarpetaAbierta = ruta;
}

public class FlujoAccesoPruebas
{
    private const string Clave = "Correcta-12345";

    [Fact]
    public void Sin_configuracion_arranca_en_el_asistente_y_termina_en_el_inicio_de_sesion()
    {
        var app = new Aplicacion();
        app.Escenario.Entorno.Configuracion = null;
        app.Flujo.IrAlInicio();

        var asistente = Assert.IsType<PrimerUsoVistaModelo>(app.Pantalla);
        Assert.True(asistente.RequiereCarpeta);
        asistente.ElegirCarpetaCommand.Execute(null);
        asistente.NombreUsuario = "admin";
        asistente.NombreCompleto = "Administrador";
        asistente.Contrasena = asistente.Confirmacion = "Admin-2026-xyz";
        asistente.CrearCommand.Execute(null);

        var clave = Assert.IsType<ClaveRecuperacionVistaModelo>(app.Pantalla);
        Assert.Equal(RepositorioFalso.ClaveRecuperacionValida, clave.Clave);
        Assert.False(clave.ContinuarCommand.CanExecute(null)); // no se avanza sin confirmar que se guardó
        clave.ConfirmoQueLaGuarde = true;
        clave.ContinuarCommand.Execute(null);

        Assert.IsType<InicioSesionVistaModelo>(app.Pantalla);
    }

    [Fact]
    public void El_asistente_muestra_los_errores_y_borra_las_contrasenas()
    {
        var app = new Aplicacion();
        app.Escenario.Entorno.Configuracion = null;
        app.Flujo.IrAlInicio();
        var asistente = (PrimerUsoVistaModelo)app.Pantalla!;
        asistente.Contrasena = asistente.Confirmacion = "corta";

        asistente.CrearCommand.Execute(null);

        Assert.True(asistente.HayErrores);
        Assert.Empty(asistente.Contrasena);
        Assert.IsType<PrimerUsoVistaModelo>(app.Pantalla);
    }

    [Fact]
    public void Si_falta_el_archivo_de_una_instalacion_previa_se_pide_restaurarlo_o_confirmar_la_reinstalacion()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Previa = new(@"C:\SharePoint\usuarios.sec");
        app.Flujo.IrAlInicio();

        var faltante = Assert.IsType<ArchivoUsuariosFaltanteVistaModelo>(app.Pantalla);
        faltante.ReinstalarCommand.Execute(null);
        var asistente = Assert.IsType<PrimerUsoVistaModelo>(app.Pantalla);
        Assert.True(asistente.EsReinstalacion);
        asistente.NombreUsuario = "admin2";
        asistente.NombreCompleto = "Otro Administrador";
        asistente.Contrasena = asistente.Confirmacion = "Admin-2026-xyz";

        asistente.CrearCommand.Execute(null);
        Assert.True(asistente.HayErrores);

        asistente.Contrasena = asistente.Confirmacion = "Admin-2026-xyz";
        asistente.ConfirmaReinstalacion = true;
        asistente.CrearCommand.Execute(null);
        Assert.IsType<ClaveRecuperacionVistaModelo>(app.Pantalla);
    }

    [Fact]
    public void Entrar_lleva_a_la_pantalla_principal_con_el_menu_del_nivel()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("auditor", NivelAcceso.Auditor, Clave);
        app.Flujo.IrAlInicio();

        var login = Assert.IsType<InicioSesionVistaModelo>(app.Pantalla);
        login.NombreUsuario = "auditor";
        login.Contrasena = Clave;
        login.EntrarCommand.Execute(null);

        var principal = Assert.IsType<PrincipalVistaModelo>(app.Pantalla);
        // El Auditor no ve "Archivos del programa" (solo Administrador).
        Assert.Equal(["Inicio", "Viajes", "Incidencias", "Salud de equipo", "Calendario de turnos", "Auditoría", "Usuarios", "Flotillas", "Mi contraseña"], principal.Modulos.Select(m => m.Titulo));
        Assert.Empty(login.Contrasena);
    }

    [Fact]
    public void El_operador_no_tiene_el_modulo_de_usuarios()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        app.Escenario.EntrarComo("jperez", Clave);

        app.Flujo.IrAPrincipal();

        var principal = Assert.IsType<PrincipalVistaModelo>(app.Pantalla);
        Assert.DoesNotContain(principal.Modulos, m => m.Titulo == "Usuarios");
        Assert.Equal(["Inicio", "Viajes", "Incidencias", "Salud de equipo", "Calendario de turnos", "Mi contraseña"],
            principal.Modulos.Select(m => m.Titulo)); // el Operador ve el calendario, no la Auditoría
    }

    [Fact]
    public void Credenciales_incorrectas_se_quedan_en_el_inicio_de_sesion_con_el_error()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        app.Flujo.IrAlInicio();
        var login = (InicioSesionVistaModelo)app.Pantalla!;
        login.NombreUsuario = "jperez";
        login.Contrasena = "mal";

        login.EntrarCommand.Execute(null);

        Assert.Same(login, app.Pantalla);
        Assert.True(login.HayErrores);
    }

    [Fact]
    public void Contrasena_temporal_obliga_a_cambiarla_antes_de_entrar()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, "Temporal-12345", debeCambiar: true);
        app.Flujo.IrAlInicio();
        var login = (InicioSesionVistaModelo)app.Pantalla!;
        login.NombreUsuario = "jperez";
        login.Contrasena = "Temporal-12345";
        login.EntrarCommand.Execute(null);

        var cambio = Assert.IsType<CambioContrasenaVistaModelo>(app.Pantalla);
        Assert.True(cambio.EsObligatorio);
        cambio.Actual = "Temporal-12345";
        cambio.Nueva = cambio.Confirmacion = "MiNueva-123456";
        cambio.GuardarCommand.Execute(null);

        Assert.IsType<PrincipalVistaModelo>(app.Pantalla);
        Assert.Contains("temporal", cambio.Indicacion, StringComparison.Ordinal);
    }

    [Fact]
    public void Mi_contrasena_solo_borra_lo_que_hay_que_volver_a_escribir_y_avisa_junto_al_boton()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        app.Escenario.EntrarComo("jperez", Clave);
        var cambio = new CambioContrasenaVistaModelo(app.Escenario.Contrasena, app.Flujo);

        cambio.Actual = Clave;
        cambio.Nueva = "MiNueva-123456";
        cambio.Confirmacion = "OtraCosa-123456";
        cambio.GuardarCommand.Execute(null);
        Assert.Equal((Clave, "MiNueva-123456", ""), (cambio.Actual, cambio.Nueva, cambio.Confirmacion)); // solo la confirmación

        cambio.Actual = "equivocada-123";
        cambio.Confirmacion = "MiNueva-123456";
        cambio.GuardarCommand.Execute(null);
        Assert.Equal(("", "MiNueva-123456", "MiNueva-123456"), (cambio.Actual, cambio.Nueva, cambio.Confirmacion)); // solo la actual

        cambio.Actual = Clave;
        cambio.Nueva = cambio.Confirmacion = "corta";
        cambio.GuardarCommand.Execute(null);
        Assert.Equal((Clave, "", ""), (cambio.Actual, cambio.Nueva, cambio.Confirmacion)); // la nueva no sirve

        cambio.Nueva = cambio.Confirmacion = "MiNueva-123456";
        cambio.GuardarCommand.Execute(null);
        Assert.False(cambio.HayErrores);
        Assert.Equal("Contraseña actualizada.", cambio.Mensaje);
        Assert.Equal(("", "", ""), (cambio.Actual, cambio.Nueva, cambio.Confirmacion));
        Assert.Empty(cambio.Indicacion);
    }

    [Fact]
    public void Administrador_en_otra_maquina_va_a_reautorizar_y_luego_vuelve_al_inicio_de_sesion()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.Entorno.NombreMaquina = "PC-NUEVA";
        app.Flujo.IrAlInicio();
        var login = (InicioSesionVistaModelo)app.Pantalla!;
        login.NombreUsuario = "admin";
        login.Contrasena = Clave;
        login.EntrarCommand.Execute(null);

        var reautorizar = Assert.IsType<ReautorizarMaquinaVistaModelo>(app.Pantalla);
        reautorizar.AutorizarCommand.Execute(null);

        Assert.Contains("PC-NUEVA", app.Escenario.Repositorio.Maquinas);
        Assert.IsType<InicioSesionVistaModelo>(app.Pantalla);
    }

    [Fact]
    public void Cerrar_sesion_borra_la_sesion_y_vuelve_al_inicio()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        app.Escenario.EntrarComo("jperez", Clave);
        app.Flujo.IrAPrincipal();

        ((PrincipalVistaModelo)app.Pantalla!).CerrarSesionCommand.Execute(null);

        Assert.Null(app.Escenario.Contexto.Actual);
        Assert.IsType<InicioSesionVistaModelo>(app.Pantalla);
    }
}

public class UsuariosVistaModeloPruebas
{
    private const string Clave = "Correcta-12345";

    [Fact]
    public void El_auditor_ve_la_lista_sin_acciones()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("auditor", NivelAcceso.Auditor, Clave);
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave, debeCambiar: true);
        app.Escenario.EntrarComo("auditor", Clave);

        var usuarios = app.Crear<UsuariosVistaModelo>();
        usuarios.Seleccionado = usuarios.Filas.First(f => f.NombreUsuario == "jperez");

        Assert.False(usuarios.PuedeAdministrar);
        Assert.Equal(2, usuarios.Filas.Count);
        Assert.Equal("Activo (contraseña temporal)", usuarios.Seleccionado.Estado);
        Assert.False(usuarios.CambiarEstadoCommand.CanExecute(null));
    }

    [Fact]
    public void El_administrador_crea_un_usuario_y_la_lista_se_actualiza()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.EntrarComo("admin", Clave);
        var usuarios = app.Crear<UsuariosVistaModelo>();

        usuarios.NuevoNombreUsuario = "jperez";
        usuarios.NuevoNombreCompleto = "Juan Pérez";
        usuarios.NuevoNivel = NivelAcceso.Operador;
        usuarios.NuevaContrasena = usuarios.NuevaConfirmacion = "Temporal-12345";
        usuarios.CrearCommand.Execute(null);

        Assert.False(usuarios.HayErrores);
        Assert.Contains(usuarios.Filas, f => f.NombreUsuario == "jperez");
        Assert.Contains("creado", usuarios.Mensaje, StringComparison.Ordinal);
        Assert.Empty(usuarios.NuevaContrasena);
    }

    [Fact]
    public void Desactivar_pide_confirmacion()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        app.Escenario.EntrarComo("admin", Clave);
        var usuarios = app.Crear<UsuariosVistaModelo>();
        usuarios.Seleccionado = usuarios.Filas.First(f => f.NombreUsuario == "jperez");
        app.Dialogos.RespuestaConfirmar = false;

        usuarios.CambiarEstadoCommand.Execute(null);

        Assert.Empty(app.Escenario.Repositorio.Cambios);
    }

    [Fact]
    public void Un_usuario_activo_con_contrasena_temporal_se_desactiva_no_se_reactiva()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave, debeCambiar: true);
        app.Escenario.EntrarComo("admin", Clave);
        var usuarios = app.Crear<UsuariosVistaModelo>();

        usuarios.Seleccionado = usuarios.Filas.First(f => f.NombreUsuario == "jperez");
        Assert.Equal("Desactivar", usuarios.TextoBotonEstado);
        usuarios.CambiarEstadoCommand.Execute(null);

        var cambio = Assert.IsType<CambiarEstado>(Assert.Single(app.Escenario.Repositorio.Cambios));
        Assert.False(cambio.Activo);
        Assert.Equal("Reactivar", usuarios.TextoBotonEstado); // la selección se conserva tras recargar
        Assert.Equal("Inactivo", usuarios.Seleccionado!.Estado);
    }

    [Fact]
    public void Busca_por_nombre_oculta_inactivos_y_parte_del_nivel_actual()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.Repositorio.Agregar("jperez", NivelAcceso.Auditor, Clave);
        app.Escenario.Repositorio.Agregar("mlopez", NivelAcceso.Operador, Clave, activo: false);
        app.Escenario.EntrarComo("admin", Clave);
        var usuarios = app.Crear<UsuariosVistaModelo>();

        Assert.Equal("3 usuario(s): 2 activo(s), 1 inactivo(s).", usuarios.Resumen);
        usuarios.Filtro = "JPER";
        Assert.Equal(["jperez"], usuarios.Filas.Select(f => f.NombreUsuario));

        usuarios.Filtro = string.Empty;
        usuarios.MostrarInactivos = false;
        Assert.DoesNotContain(usuarios.Filas, f => f.NombreUsuario == "mlopez");

        usuarios.Seleccionado = usuarios.Filas.First(f => f.NombreUsuario == "jperez");
        Assert.Equal(NivelAcceso.Auditor, usuarios.NivelParaSeleccionado);
        Assert.Contains("jperez", usuarios.TextoSeleccion, StringComparison.Ordinal);
    }
}

public class ArchivosProgramaVistaModeloPruebas
{
    private const string Clave = "Correcta-12345";

    private sealed class SinLog : IArchivoAuditoria
    {
        public string? CarpetaActual() => @"C:\SharePoint";

        public bool ExisteEn(string carpeta) => false;

        public void MoverA(string carpeta)
        {
        }
    }

    private static CambioCarpetaAuditoria CambioAuditoria(Aplicacion app) => new(
        new SinLog(), app.Escenario.Entorno, app.Escenario.Entorno, app.Escenario.Contexto,
        app.Escenario.Auditoria, app.Escenario.Entorno, app.Escenario.Entorno);

    [Fact]
    public void Cambiar_la_carpeta_de_auditoria_pide_confirmacion()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.EntrarComo("admin", Clave);
        var vm = new ArchivosProgramaVistaModelo(new ConsultaUbicaciones(new UbicacionesFalsas(), app.Escenario.Contexto), CambioAuditoria(app), app.Dialogos);
        app.Dialogos.Carpeta = @"C:\SharePoint\Auditoria";

        app.Dialogos.RespuestaConfirmar = false;
        vm.CambiarCarpetaAuditoriaCommand.Execute(null);
        Assert.Null(app.Escenario.Entorno.Configuracion!.CarpetaAuditoria);

        app.Dialogos.RespuestaConfirmar = true;
        vm.CambiarCarpetaAuditoriaCommand.Execute(null);
        Assert.Equal(@"C:\SharePoint\Auditoria", app.Escenario.Entorno.Configuracion!.CarpetaAuditoria);
        Assert.Contains("ahora está en", vm.Mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(NivelAcceso.Administrador, 1)]
    [InlineData(NivelAcceso.Auditor, 0)]
    [InlineData(NivelAcceso.Operador, 0)]
    public void Las_copias_en_conflicto_de_OneDrive_se_avisan_solo_al_administrador(NivelAcceso nivel, int avisos)
    {
        var app = new Aplicacion();
        app.Copias.Encontradas.Add(@"C:\SharePoint\usuarios-PC-OPER-03.sec");
        app.Escenario.Repositorio.Agregar("usuario", nivel, Clave);
        app.Escenario.EntrarComo("usuario", Clave);

        var inicio = app.Crear<InicioVistaModelo>();

        Assert.Equal(avisos, inicio.Avisos.Count);
        Assert.Equal(avisos > 0, inicio.HayAvisos);
        if (avisos > 0)
        {
            Assert.Contains("usuarios-PC-OPER-03.sec", inicio.Avisos[0], StringComparison.Ordinal);
        }
    }

    private sealed class ActualizacionFalsa : IConfiguracionActualizacion, IInspectorExe, IHuellaArchivos
    {
        public string? Guardada { get; set; }

        public string? Carpeta() => Guardada;

        public void Guardar(string? carpeta) => Guardada = carpeta;

        public string? RutaPropia() => @"C:\Programas\CeMSe.ReportesFlota.exe";

        public string? Version(string ruta) => "2.1.0";

        public string Calcular(IReadOnlyList<string> rutas) => "AAA";
    }

    [Fact]
    public void Los_mensajes_de_la_carpeta_del_exe_van_en_su_seccion_y_no_arriba()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.EntrarComo("admin", Clave);
        var falsa = new ActualizacionFalsa();
        var actualizacion = new ActualizacionExe(falsa, falsa, falsa, app.Escenario.Entorno, app.Escenario.Contexto,
            app.Escenario.Auditoria, app.Escenario.Entorno, app.Escenario.Entorno);
        var vm = new ArchivosProgramaVistaModelo(new ConsultaUbicaciones(new UbicacionesFalsas(), app.Escenario.Contexto), CambioAuditoria(app), app.Dialogos, actualizacion);

        app.Dialogos.Carpeta = @"C:\SharePoint\Ejecutable";
        vm.ElegirCarpetaExeCommand.Execute(null);
        Assert.StartsWith("Listo", vm.MensajeExe, StringComparison.Ordinal);
        Assert.Empty(vm.Mensaje);

        app.Escenario.Entorno.ProblemaCarpeta = "No se puede escribir en la carpeta.";
        vm.ElegirCarpetaExeCommand.Execute(null);
        Assert.Equal("No se puede escribir en la carpeta.", vm.ErroresExe);
        Assert.False(vm.HayErrores);

        app.Dialogos.RespuestaConfirmar = true;
        vm.VaciarCarpetaExeCommand.Execute(null);
        Assert.Contains("Se quitó", vm.MensajeExe, StringComparison.Ordinal);
        Assert.False(vm.HayErroresExe);
    }

    [Fact]
    public void Si_la_carpeta_no_sirve_lo_explica_sin_pedir_confirmacion()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.EntrarComo("admin", Clave);
        var vm = new ArchivosProgramaVistaModelo(new ConsultaUbicaciones(new UbicacionesFalsas(), app.Escenario.Contexto), CambioAuditoria(app), app.Dialogos);
        app.Dialogos.Carpeta = @"C:\SharePoint"; // es la carpeta actual

        vm.CambiarCarpetaAuditoriaCommand.Execute(null);

        Assert.Equal(0, app.Dialogos.Confirmaciones);
        Assert.Equal("La auditoría ya está en esa carpeta.", vm.Errores);
        Assert.Empty(app.Escenario.Auditoria.Eventos);
    }

    private sealed class UbicacionesFalsas : IUbicacionesArchivos
    {
        public IReadOnlyList<UbicacionArchivos> Listar() =>
        [
            new("Programa", "exe", @"C:\Programas\CeMSe.ReportesFlota", true),
            new("Auditoría", "log", @"C:\OneDrive\Trafico", false),
            new("Archivo de usuarios", "usuarios.sec", null, false),
        ];
    }

    [Fact]
    public void El_administrador_abre_las_carpetas_disponibles()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.EntrarComo("admin", Clave);
        var vm = new ArchivosProgramaVistaModelo(new ConsultaUbicaciones(new UbicacionesFalsas(), app.Escenario.Contexto), CambioAuditoria(app), app.Dialogos);

        Assert.Equal(3, vm.Ubicaciones.Count);
        vm.Ubicaciones[0].AbrirCommand.Execute(null);
        Assert.Equal(@"C:\Programas\CeMSe.ReportesFlota", app.Dialogos.CarpetaAbierta);
        Assert.False(vm.Ubicaciones[1].AbrirCommand.CanExecute(null));
        Assert.Contains("No disponible", vm.Ubicaciones[1].Estado, StringComparison.Ordinal);
        Assert.Equal("Sin configurar", vm.Ubicaciones[2].Estado);
    }

    [Fact]
    public void El_menu_del_administrador_incluye_archivos_del_programa()
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        app.Escenario.EntrarComo("admin", Clave);

        var principal = new PrincipalVistaModelo(app.Escenario.Contexto, app.Flujo, app);

        Assert.Contains(principal.Modulos, m => m.Titulo == "Archivos del programa");
    }

    [Theory]
    [InlineData(NivelAcceso.Auditor)]
    [InlineData(NivelAcceso.Operador)]
    public void Solo_el_administrador_ve_los_archivos_del_programa(NivelAcceso nivel)
    {
        var app = new Aplicacion();
        app.Escenario.Repositorio.Agregar("otro", nivel, Clave);
        app.Escenario.EntrarComo("otro", Clave);

        var vm = new ArchivosProgramaVistaModelo(new ConsultaUbicaciones(new UbicacionesFalsas(), app.Escenario.Contexto), CambioAuditoria(app), app.Dialogos);

        Assert.Empty(vm.Ubicaciones);
        Assert.True(vm.HayErrores);
    }
}
