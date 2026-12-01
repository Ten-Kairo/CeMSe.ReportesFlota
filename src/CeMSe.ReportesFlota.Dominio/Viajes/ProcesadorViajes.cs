using CeMSe.ReportesFlota.Dominio.Comun;
using CeMSe.ReportesFlota.Dominio.Conversion;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Dominio.Viajes;

/// <summary>
/// Aplica las reglas V-01 a V-08 al reporte de Viajes de un turno.
/// Ver docs/03-proceso-viajes.md §3.
/// </summary>
public static class ProcesadorViajes
{
    public const string Origen = "Viajes";
    private const string TextoFilaTotal = "Total";
    private const int DecimalesKilometraje = 2;

    /// <param name="filas">Filas de la hoja "Viajes", sin el encabezado.</param>
    /// <param name="turno">Turno del reporte; si se indica, se advierten viajes fuera de su intervalo.</param>
    public static ResultadoViajes Procesar(IEnumerable<FilaReporteViajes> filas, IPeriodo? turno = null)
    {
        ArgumentNullException.ThrowIfNull(filas);

        var acumulador = new Acumulador();
        foreach (var fila in filas)
        {
            Clasificar(fila, turno, acumulador);
        }

        return acumulador.Resultado();
    }

    private static void Clasificar(FilaReporteViajes fila, IPeriodo? turno, Acumulador acumulador)
    {
        if (PatronNumeroFila.EsDetalle(fila.Numero))
        {
            ProcesarDetalle(fila, turno, acumulador);
        }
        else if (PatronNumeroFila.EsResumen(fila.Numero))
        {
            acumulador.FilasResumen++;
        }
        else if (EsFilaTotal(fila))
        {
            acumulador.RegistrarTotal(fila);
        }
        else if (!EstaVacia(fila))
        {
            acumulador.Errores.Add(new ErrorFila(Origen, fila.NumeroFila, ColumnasViajes.Numero, fila.Numero,
                "Fila no reconocida: no es detalle, resumen ni total"));
        }
    }

    private static void ProcesarDetalle(FilaReporteViajes fila, IPeriodo? turno, Acumulador acumulador)
    {
        acumulador.FilasDetalle++;
        var errores = new List<ErrorFila>();

        var agrupacion = ConvertidorNumero.NumeroInicial(fila.Agrupacion);
        if (agrupacion is null)
        {
            errores.Add(Error(fila, ColumnasViajes.Agrupacion, fila.Agrupacion, "No empieza con un número de unidad"));
        }

        var inicio = LeerFecha(fila, ColumnasViajes.InicioMovimiento, fila.InicioMovimiento, errores);
        var fin = LeerFecha(fila, ColumnasViajes.FinMovimiento, fila.FinMovimiento, errores);

        if (!ConvertidorDuracion.IntentarLeer(fila.Duracion, out var duracion))
        {
            errores.Add(Error(fila, ColumnasViajes.Duracion, fila.Duracion, "Duración no válida (se espera H:mm:ss)"));
        }

        if (!ConvertidorNumero.IntentarLeerDecimal(fila.Kilometraje, out var kilometraje))
        {
            errores.Add(Error(fila, ColumnasViajes.Kilometraje, fila.Kilometraje, "Kilometraje no numérico"));
        }

        if (errores.Count > 0 || agrupacion is null || inicio is null || fin is null)
        {
            acumulador.Errores.AddRange(errores);
            return;
        }

        AdvertirSiFueraDelTurno(fila, turno, inicio.Value, fin.Value, acumulador);
        acumulador.SumaKilometraje += kilometraje;
        acumulador.Registros.Add(new RegistroViaje(
            agrupacion.Value,
            ConvertidorFechaHora.RedondearAlMinuto(inicio.Value),
            SanitizadorTexto.ReemplazarCaracterInvalido(fila.UbicacionInicial),
            ConvertidorFechaHora.RedondearAlMinuto(fin.Value),
            SanitizadorTexto.ReemplazarCaracterInvalido(fila.UbicacionFinal),
            duracion,
            ConvertidorNumero.Redondear(kilometraje, DecimalesKilometraje)));
    }

    private static DateTime? LeerFecha(FilaReporteViajes fila, string columna, string? texto, List<ErrorFila> errores)
    {
        if (ConvertidorFechaHora.IntentarLeer(texto, out var fecha))
        {
            return fecha;
        }

        errores.Add(Error(fila, columna, texto, $"Fecha no válida (se espera {ConvertidorFechaHora.FormatoReportes})"));
        return null;
    }

    private static void AdvertirSiFueraDelTurno(
        FilaReporteViajes fila, IPeriodo? turno, DateTime inicio, DateTime fin, Acumulador acumulador)
    {
        if (turno is null)
        {
            return;
        }

        if (!turno.Contiene(inicio))
        {
            acumulador.Advertencias.Add(Error(fila, ColumnasViajes.InicioMovimiento, fila.InicioMovimiento,
                $"Inicio fuera del turno {turno}"));
        }

        if (!turno.Contiene(fin))
        {
            acumulador.Advertencias.Add(Error(fila, ColumnasViajes.FinMovimiento, fila.FinMovimiento,
                $"Fin fuera del turno {turno}"));
        }
    }

    private static bool EsFilaTotal(FilaReporteViajes fila) =>
        string.Equals(fila.Agrupacion?.Trim(), TextoFilaTotal, StringComparison.OrdinalIgnoreCase);

    private static bool EstaVacia(FilaReporteViajes fila) =>
        new[]
        {
            fila.Numero, fila.Agrupacion, fila.InicioMovimiento, fila.UbicacionInicial,
            fila.FinMovimiento, fila.UbicacionFinal, fila.Duracion, fila.Kilometraje,
        }.All(string.IsNullOrWhiteSpace);

    private static ErrorFila Error(FilaReporteViajes fila, string columna, string? valor, string motivo) =>
        new(Origen, fila.NumeroFila, columna, valor, motivo);

    private sealed class Acumulador
    {
        public List<RegistroViaje> Registros { get; } = [];

        public List<ErrorFila> Errores { get; } = [];

        public List<ErrorFila> Advertencias { get; } = [];

        public int FilasDetalle { get; set; }

        public int FilasResumen { get; set; }

        public double SumaKilometraje { get; set; }

        private double? TotalReporte { get; set; }

        public void RegistrarTotal(FilaReporteViajes fila)
        {
            if (ConvertidorNumero.IntentarLeerDecimal(fila.Kilometraje, out var total))
            {
                TotalReporte = total;
            }
            else
            {
                TotalReporte = null;
            }
        }

        public ResultadoViajes Resultado() => new(
            Registros, Errores, Advertencias, FilasDetalle, FilasResumen,
            new CuadreKilometraje(SumaKilometraje, TotalReporte));
    }
}
