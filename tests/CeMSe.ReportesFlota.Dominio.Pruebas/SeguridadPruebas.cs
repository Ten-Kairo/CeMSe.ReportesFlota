using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

public class SeguridadPruebas
{
    [Theory]
    [InlineData(NivelAcceso.Operador, Permiso.ProcesarArchivos, true)]
    [InlineData(NivelAcceso.Operador, Permiso.VerUsuarios, false)]
    [InlineData(NivelAcceso.Operador, Permiso.LeerAuditoria, false)]
    [InlineData(NivelAcceso.Auditor, Permiso.LeerAuditoria, true)]
    [InlineData(NivelAcceso.Auditor, Permiso.VerUsuarios, true)]
    [InlineData(NivelAcceso.Auditor, Permiso.AdministrarUsuarios, false)] // el Auditor no crea usuarios
    [InlineData(NivelAcceso.Auditor, Permiso.ReautorizarMaquina, false)]
    [InlineData(NivelAcceso.Administrador, Permiso.AdministrarUsuarios, true)]
    [InlineData(NivelAcceso.Administrador, Permiso.DepurarAuditoria, true)]
    [InlineData(NivelAcceso.Administrador, Permiso.VerArchivosDelPrograma, true)]
    [InlineData(NivelAcceso.Auditor, Permiso.VerArchivosDelPrograma, false)]
    [InlineData(NivelAcceso.Operador, Permiso.VerArchivosDelPrograma, false)]
    [InlineData(NivelAcceso.Operador, Permiso.VerCalendario, true)] // el calendario lo ven todos los niveles
    [InlineData(NivelAcceso.Auditor, Permiso.VerCalendario, true)]
    [InlineData(NivelAcceso.Administrador, Permiso.VerCalendario, true)]
    public void Matriz_de_permisos(NivelAcceso nivel, Permiso permiso, bool esperado) =>
        Assert.Equal(esperado, Permisos.Tiene(nivel, permiso));

    [Fact]
    public void Solo_el_administrador_recibe_la_clave_de_firma()
    {
        Assert.False(Permisos.RecibeClaveDeFirma(NivelAcceso.Auditor));
        Assert.True(Permisos.RecibeClaveDeFirma(NivelAcceso.Administrador));
        Assert.True(Permisos.RecibeClaveDeAuditoria(NivelAcceso.Auditor));
        Assert.False(Permisos.RecibeClaveDeAuditoria(NivelAcceso.Operador));
    }

    [Theory]
    [InlineData("Segura-2026!", true)]
    [InlineData("corta", false)]
    [InlineData("jperez1234", false)] // igual al usuario
    [InlineData("", false)]
    public void Politica_de_contrasena(string contrasena, bool valida) =>
        Assert.Equal(valida, PoliticaContrasena.Validar(contrasena, "jperez1234").Count == 0);

    [Theory]
    [InlineData("jperez", true)]
    [InlineData("j.perez-2", true)]
    [InlineData("JPerez", true)] // se normaliza a minúsculas
    [InlineData("jp", false)]
    [InlineData("josé", false)]
    [InlineData("juan perez", false)]
    public void Politica_de_nombre_de_usuario(string nombre, bool valido) =>
        Assert.Equal(valido, PoliticaNombreUsuario.Validar(nombre).Count == 0);

    [Fact]
    public void Al_quinto_fallo_se_alcanza_el_limite_para_registrar()
    {
        var intentos = IntentosInicioSesion.Ninguno;
        for (var i = 0; i < IntentosInicioSesion.FallidosParaRegistrar - 1; i++)
        {
            intentos = intentos.RegistrarFallo();
            Assert.False(intentos.AlcanzoElLimite);
        }

        Assert.True(intentos.RegistrarFallo().AlcanzoElLimite);
    }
}
