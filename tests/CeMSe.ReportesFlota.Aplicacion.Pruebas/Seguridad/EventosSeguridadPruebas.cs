using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Aplicacion.Seguridad;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Aplicacion.Pruebas.Seguridad;

/// <summary>Cada acción de seguridad deja su evento, sin contraseñas (docs/01 §7.1).</summary>
public class EventosSeguridadPruebas
{
    private const string Clave = "Correcta-12345";
    private const string Temporal = "Temporal-12345";

    [Fact]
    public void Entrar_registra_el_inicio_de_sesion_con_el_nivel()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);

        Assert.True(escenario.InicioSesion.Iniciar("jperez", Clave).Exitoso);

        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(AccionesAuditoria.InicioSesion, evento.Accion);
        Assert.Equal("jperez", evento.Usuario);
        Assert.Equal("PC-OPER-03", evento.Maquina);
        Assert.Equal("Operador", evento.Detalle["Nivel"]);
    }

    [Fact]
    public void Un_reloj_atrasado_respecto_de_la_ultima_hora_vista_queda_registrado()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        escenario.EntrarComo("jperez", Clave);
        var vista = escenario.Hora.Ultima;

        escenario.Entorno.Ahora -= TimeSpan.FromHours(3); // alguien atrasa el reloj de la PC
        Assert.True(escenario.InicioSesion.Iniciar("jperez", Clave).Exitoso); // no bloquea: solo registra

        Assert.Equal([AccionesAuditoria.RelojAtrasado, AccionesAuditoria.InicioSesion], escenario.Acciones);
        Assert.Equal("jperez", escenario.Auditoria.Eventos[0].Usuario);
        Assert.Equal(vista, escenario.Hora.Ultima); // la referencia sigue siendo la hora más reciente
    }

    [Fact]
    public void Un_ajuste_pequeno_del_reloj_no_se_considera_atraso()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        escenario.EntrarComo("jperez", Clave);

        escenario.Entorno.Ahora -= TimeSpan.FromMinutes(2);
        escenario.InicioSesion.Iniciar("jperez", Clave);

        Assert.Equal([AccionesAuditoria.InicioSesion], escenario.Acciones);
    }

    [Theory]
    [InlineData(NivelAcceso.Operador, "Acceso rechazado")]
    [InlineData(NivelAcceso.Administrador, "Solo puede autorizar la máquina")]
    public void Entrar_desde_otra_maquina_registra_maquina_no_autorizada(NivelAcceso nivel, string resultado)
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("usuario", nivel, Clave);
        escenario.Entorno.NombreMaquina = "PC-DESCONOCIDA";

        escenario.InicioSesion.Iniciar("usuario", Clave);

        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(AccionesAuditoria.MaquinaNoAutorizada, evento.Accion);
        Assert.Equal("PC-DESCONOCIDA", evento.Maquina);
        Assert.Equal("PC-OPER-03", evento.Detalle["MaquinasAutorizadas"]);
        Assert.Equal(resultado, evento.Detalle["Resultado"]);
    }

    [Fact]
    public void Reautorizar_la_maquina_registra_la_anterior_y_la_nueva()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        escenario.Entorno.NombreMaquina = "PC-NUEVA";
        escenario.EntrarComo("admin", Clave);

        Assert.True(escenario.Usuarios.ReautorizarEstaMaquina().Exitoso);

        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal(AccionesAuditoria.MaquinaAutorizada, evento.Accion);
        Assert.Equal("PC-NUEVA", evento.Detalle["Maquina"]);
        Assert.Equal("PC-OPER-03", evento.Detalle["YaAutorizadas"]);
    }

    [Fact]
    public void Quitar_una_maquina_queda_registrado_y_no_se_puede_quitar_la_propia_ni_la_ultima()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        escenario.Repositorio.Maquinas.Add("PC-VIEJA");
        escenario.EntrarComo("admin", Clave);

        Assert.False(escenario.Usuarios.QuitarMaquina("PC-OPER-03").Exitoso); // la que se está usando
        Assert.True(escenario.Usuarios.QuitarMaquina("PC-VIEJA").Exitoso);
        Assert.Equal(["PC-OPER-03"], escenario.Repositorio.Maquinas);
        var evento = Assert.Single(escenario.Auditoria.Eventos);
        Assert.Equal((AccionesAuditoria.MaquinaRetirada, "PC-VIEJA"), (evento.Accion, evento.Detalle["Maquina"]));
    }

    [Fact]
    public void Entrar_con_la_clave_de_recuperacion_queda_registrado()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);

        var resultado = escenario.InicioSesion.IniciarConRecuperacion(new SolicitudRecuperacion(
            RepositorioFalso.ClaveRecuperacionValida, "rescate", "Administrador de rescate", "Rescate-2026-xy", "Rescate-2026-xy"));

        Assert.True(resultado.Exitoso);
        Assert.Equal([AccionesAuditoria.AccesoConClaveRecuperacion, AccionesAuditoria.InicioSesion], escenario.Acciones);
    }

    [Fact]
    public void Cada_cambio_administrativo_registra_quien_lo_hizo_y_sobre_quien()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        var operador = escenario.Repositorio.Agregar("jperez", NivelAcceso.Operador, Clave);
        escenario.EntrarComo("admin", Clave);

        escenario.Usuarios.Crear(new SolicitudNuevoUsuario("mlopez", "María López", NivelAcceso.Auditor, Temporal, Temporal));
        escenario.Usuarios.CambiarNivel(operador.Id, NivelAcceso.Auditor);
        escenario.Usuarios.RestablecerContrasena(operador.Id, Temporal, Temporal);
        escenario.Usuarios.CambiarEstado(operador.Id, false);
        escenario.Usuarios.CambiarEstado(operador.Id, true);

        Assert.Equal(
        [
            AccionesAuditoria.UsuarioCreado, AccionesAuditoria.NivelCambiado, AccionesAuditoria.ContrasenaRestablecida,
            AccionesAuditoria.UsuarioDesactivado, AccionesAuditoria.UsuarioReactivado,
        ], escenario.Acciones);
        Assert.All(escenario.Auditoria.Eventos, e => Assert.Equal("admin", e.Usuario));
        Assert.Equal("mlopez", escenario.Auditoria.Eventos[0].Detalle["UsuarioAfectado"]);
        Assert.Equal("Auditor", escenario.Auditoria.Eventos[0].Detalle["Nivel"]);
        Assert.Equal("Operador", escenario.Auditoria.Eventos[1].Detalle["NivelAnterior"]);
        Assert.Equal("Auditor", escenario.Auditoria.Eventos[1].Detalle["NivelNuevo"]);
        Assert.All(escenario.Auditoria.Eventos.Skip(1), e => Assert.Equal("jperez", e.Detalle["UsuarioAfectado"]));
        Assert.DoesNotContain(escenario.Auditoria.Eventos.SelectMany(e => e.Detalle.Values), v => v.Contains(Temporal, StringComparison.Ordinal));
    }

    [Fact]
    public void Un_cambio_rechazado_no_se_registra()
    {
        var escenario = new Escenario();
        var admin = escenario.Repositorio.Agregar("admin", NivelAcceso.Administrador, Clave);
        escenario.EntrarComo("admin", Clave);

        Assert.False(escenario.Usuarios.CambiarNivel(admin.Id, NivelAcceso.Operador).Exitoso);

        Assert.Empty(escenario.Auditoria.Eventos);
    }

    [Fact]
    public void Ver_la_lista_y_cambiar_la_contrasena_propia_quedan_registrados()
    {
        var escenario = new Escenario();
        escenario.Repositorio.Agregar("auditor", NivelAcceso.Auditor, Clave);
        escenario.EntrarComo("auditor", Clave);

        Assert.True(escenario.Usuarios.Listar().Exitoso);
        Assert.True(escenario.Contrasena.CambiarPropia(Clave, "Nueva-clave-2026", "Nueva-clave-2026").Exitoso);

        Assert.Equal([AccionesAuditoria.UsuariosConsultados, AccionesAuditoria.ContrasenaCambiada], escenario.Acciones);
        Assert.All(escenario.Auditoria.Eventos, e => Assert.Equal("auditor", e.Usuario));
    }
}
