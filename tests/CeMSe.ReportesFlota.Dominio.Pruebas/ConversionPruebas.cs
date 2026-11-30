using CeMSe.ReportesFlota.Dominio.Conversion;

namespace CeMSe.ReportesFlota.Dominio.Pruebas;

public class ConversionPruebas
{
    [Theory]
    [InlineData("13/10/2026 23:00:56", "13/10/2026 23:01:00")]
    [InlineData("13/10/2026 23:00:30", "13/10/2026 23:01:00")] // 30 s redondea hacia arriba
    [InlineData("13/10/2026 23:00:29", "13/10/2026 23:00:00")]
    [InlineData("14/10/2026 06:59:45", "14/10/2026 07:00:00")] // Viajes: sin ajuste de fin de turno
    public void Redondeo_al_minuto_mas_cercano(string entrada, string esperado)
    {
        Assert.True(ConvertidorFechaHora.IntentarLeer(entrada, out var fecha));
        Assert.True(ConvertidorFechaHora.IntentarLeer(esperado, out var redondeada));

        Assert.Equal(redondeada, ConvertidorFechaHora.RedondearAlMinuto(fecha));
    }

    [Theory]
    [InlineData("12/10/2026 14:59:40", "12/10/2026 14:59:00")] // no pasa al turno 2
    [InlineData("12/10/2026 22:59:30", "12/10/2026 22:59:00")]
    [InlineData("11/10/2026 06:59:51", "11/10/2026 06:59:00")]
    [InlineData("12/10/2026 15:00:21", "12/10/2026 15:00:00")]
    [InlineData("12/10/2026 14:58:40", "12/10/2026 14:59:00")] // dentro del turno: redondeo normal
    public void Redondeo_de_incidencias_no_sale_del_turno(string entrada, string esperado)
    {
        Assert.True(ConvertidorFechaHora.IntentarLeer(entrada, out var fecha));
        Assert.True(ConvertidorFechaHora.IntentarLeer(esperado, out var redondeada));

        Assert.Equal(redondeada, ConvertidorFechaHora.RedondearAlMinutoDentroDelTurno(fecha));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-10-13 23:00:00")]
    [InlineData("31/02/2026 10:00:00")]
    public void Fecha_con_formato_distinto_no_se_acepta(string texto) =>
        Assert.False(ConvertidorFechaHora.IntentarLeer(texto, out _));

    [Theory]
    [InlineData("0:40:14", 0, 40, 14)]
    [InlineData("2:56:58", 2, 56, 58)]
    [InlineData("353:22:06", 353, 22, 6)]
    public void Duracion_de_texto_a_tiempo(string texto, int horas, int minutos, int segundos)
    {
        Assert.True(ConvertidorDuracion.IntentarLeer(texto, out var duracion));
        Assert.Equal(new TimeSpan(horas, minutos, segundos), duracion);
    }

    [Theory]
    [InlineData("0:61:00")]
    [InlineData("1:00")]
    [InlineData("-1:00:00")]
    [InlineData("abc")]
    public void Duracion_no_valida(string texto) => Assert.False(ConvertidorDuracion.IntentarLeer(texto, out _));

    [Theory]
    [InlineData("3563 MEX NP300 CONAGRA LG10587", 3563)]
    [InlineData("3179 MEX", 3179)]
    [InlineData("  4586 ESC TRACTO", 4586)]
    public void Numero_inicial_de_la_agrupacion(string texto, int esperado) =>
        Assert.Equal(esperado, ConvertidorNumero.NumeroInicial(texto));

    [Fact]
    public void Agrupacion_sin_numero_inicial() => Assert.Null(ConvertidorNumero.NumeroInicial("MEX 3179"));

    [Theory]
    [InlineData("ICONN-4326", 4326)]
    [InlineData("ICONN - 4132", 4132)]
    [InlineData("ICONN 4477", 4477)]
    [InlineData("Iconn-3307", 3307)]
    [InlineData("ICONN_3000", 3000)]
    [InlineData("ICONN-4238 stock", 4238)]
    public void Numero_dentro_de_la_matricula(string texto, int esperado) =>
        Assert.Equal(esperado, ConvertidorNumero.PrimerNumero(texto));

    [Theory]
    [InlineData(26.91607, 26.92)]
    [InlineData(3.8892739999999999, 3.89)]
    [InlineData(0.162689, 0.16)]
    public void Kilometraje_redondeado_a_dos_decimales(double valor, double esperado) =>
        Assert.Equal(esperado, ConvertidorNumero.Redondear(valor, 2));

    [Fact]
    public void Caracter_invalido_pasa_a_signo_de_interrogacion() =>
        Assert.Equal("739 RUBEN DAR?O", SanitizadorTexto.ReemplazarCaracterInvalido("739 RUBEN DAR�O"));
}
