using CeMSe.ReportesFlota.Dominio.Salud;
using CeMSe.ReportesFlota.Dominio.Seguridad;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

public class CatalogoFlotillasPruebas
{
    [Theory]
    [InlineData("4130 MEX CDC", "MEX CDC")]
    [InlineData("3426 MEX", "MEX")]
    [InlineData("4149 CIO TRACTO", "CIO")]
    [InlineData("4224 CIO NP300", "CIO")]
    [InlineData("4668 GDL CDC (404154)", "GDL CDC")]
    [InlineData("4678 GDL(404121)", "GDL")]
    [InlineData("4675 CUN (404139)", "CUN")]
    [InlineData("1983 TXR CDC", "TXR")]
    [InlineData("860369055162505(404150)", null)]
    [InlineData("4000 XYZ", null)]
    public void La_flotilla_sale_de_la_clave_mas_larga_despues_del_numero(string equipo, string? clave) =>
        Assert.Equal(clave, CatalogoFlotillas.Inicial.Buscar(equipo)?.Clave);

    [Fact]
    public void El_catalogo_integrado_trae_las_25_flotillas_del_solicitante_sin_espacios_sobrantes()
    {
        Assert.Equal(25, CatalogoFlotillas.Inicial.Flotillas.Count);
        var esc = CatalogoFlotillas.Inicial.Buscar("4328 ESC")!; // en el Excel venía " ESC"
        Assert.Equal(("ESC", "CDC Escobedo", "CDI", "Noreste", "Monterrey"), (esc.Clave, esc.Nombre, esc.Direccion, esc.Region, esc.Plaza));
        Assert.Empty(CatalogoFlotillas.Validar(CatalogoFlotillas.Inicial.Flotillas));
    }

    [Fact]
    public void Validar_rechaza_catalogos_vacios_claves_repetidas_o_sin_nombre()
    {
        Assert.NotEmpty(CatalogoFlotillas.Validar([]));
        var errores = CatalogoFlotillas.Validar(
        [
            new Flotilla("MEX", "México", "CDI", "Centro Sur", "México"),
            new Flotilla("mex ", "Otra", "CDI", "Centro Sur", "México"),
            new Flotilla("TIJ", "", "CDI", "Pacífico", "Tijuana"),
        ]);
        Assert.Contains(errores, e => e.Contains("\"MEX\" está repetida", StringComparison.Ordinal));
        Assert.Contains(errores, e => e.Contains("Renglón 4", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(NivelAcceso.Operador, false)]
    [InlineData(NivelAcceso.Auditor, true)]
    [InlineData(NivelAcceso.Administrador, true)]
    public void Auditor_y_administrador_ven_y_reemplazan_las_flotillas(NivelAcceso nivel, bool puede)
    {
        Assert.Equal(puede, Permisos.Tiene(nivel, Permiso.VerFlotillas));
        Assert.Equal(puede, Permisos.Tiene(nivel, Permiso.AdministrarFlotillas));
    }
}
