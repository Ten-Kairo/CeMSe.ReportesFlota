using CeMSe.ReportesFlota.Dominio.Comun;
using CeMSe.ReportesFlota.Dominio.Conversion;
using CeMSe.ReportesFlota.Dominio.Turnos;

namespace CeMSe.ReportesFlota.Dominio.Incidencias;

/// <summary>
/// Reemplaza el script SQL "Proceso SQL Incidencias de conducción" (reglas I-01 a I-09).
/// El orden de los pasos es parte de la regla (I-D02 confirmado). Ver docs/04-proceso-incidencias.md §3.
/// </summary>
public static class ProcesadorIncidencias
{
    public const string OrigenLertek = "Lertek";
    public const string OrigenGorila = "Gorila";
    private const string TextoFilaTotal = "Total";

    /// <param name="turno">
    /// Turno de los reportes. Si se indica, se excluyen eventos fuera del turno y el redondeo al minuto
    /// no sale del turno (I-03). Sin turno, el redondeo es el del SQL original (periodo libre).
    /// </param>
    public static ResultadoIncidencias Procesar(
        IEnumerable<FilaLertek> filasLertek, IEnumerable<FilaGorila> filasGorila, IPeriodo? turno = null)
    {
        ArgumentNullException.ThrowIfNull(filasLertek);
        ArgumentNullException.ThrowIfNull(filasGorila);

        var contexto = new Contexto(turno);
        var lertek = LeerLertek(filasLertek, contexto);
        var gorila = LeerGorila(filasGorila, contexto);
        contexto.RegistrarPaso("Registros iniciales", lertek.Count, gorila.Count);

        lertek = DescartarNoValidos(lertek, CatalogoIncidencias.EsValidoLertek, contexto);
        gorila = DescartarNoValidos(gorila, CatalogoIncidencias.EsValidoGorila, contexto);
        contexto.RegistrarPaso("Tras descartar tipos no válidos", lertek.Count, gorila.Count);

        var antesDeDuplicados = lertek.Count;
        lertek = EliminarDuplicadosDeLertek(lertek, gorila);
        var duplicados = antesDeDuplicados - lertek.Count;
        contexto.RegistrarPaso("Tras eliminar duplicados (de Lertek)", lertek.Count, gorila.Count);

        var antesDeFalsas = gorila.Count;
        gorila = gorila.Where(e => !CatalogoIncidencias.EsFalsaAlarma(e.Etiqueta)).ToList();
        var falsas = antesDeFalsas - gorila.Count;
        contexto.RegistrarPaso("Tras eliminar falsas alarmas (de Gorila)", lertek.Count, gorila.Count);

        var registros = lertek.Concat(gorila)
            .OrderBy(e => e.Unidad)
            .ThenBy(e => e.FechaHora)
            .Select(e => new RegistroIncidencia(e.Unidad, e.Tipo, e.FechaHora))
            .ToList();

        return new ResultadoIncidencias(
            registros, contexto.Pasos, contexto.Errores, contexto.Advertencias,
            contexto.TiposDescartados(), contexto.CuadreLertek(), duplicados, falsas);
    }

    private static List<Evento> LeerLertek(IEnumerable<FilaLertek> filas, Contexto contexto)
    {
        var eventos = new List<Evento>();
        foreach (var fila in filas)
        {
            if (PatronNumeroFila.EsDetalle(fila.Numero))
            {
                contexto.FilasDetalleLertek++;
                AgregarSiValido(eventos, contexto, new DatosEvento(
                    OrigenLertek,
                    fila.NumeroFila,
                    new Campo(ColumnasIncidencias.LertekAgrupacion, fila.Agrupacion),
                    ConvertidorNumero.NumeroInicial(fila.Agrupacion),
                    new Campo(ColumnasIncidencias.LertekInfraccion, fila.Infraccion),
                    CatalogoIncidencias.NormalizarLertek,
                    new Campo(ColumnasIncidencias.LertekInicio, fila.Inicio),
                    Etiqueta: string.Empty));
            }
            else if (string.Equals(fila.Agrupacion?.Trim(), TextoFilaTotal, StringComparison.OrdinalIgnoreCase))
            {
                contexto.RegistrarTotalLertek(fila.Cantidad);
            }
            else if (!PatronNumeroFila.EsResumen(fila.Numero) && !string.IsNullOrWhiteSpace(fila.Numero))
            {
                contexto.Errores.Add(new ErrorFila(OrigenLertek, fila.NumeroFila, ColumnasIncidencias.LertekNumero,
                    fila.Numero, "Fila no reconocida: no es detalle, resumen ni total"));
            }
        }

        return eventos;
    }

    private static List<Evento> LeerGorila(IEnumerable<FilaGorila> filas, Contexto contexto)
    {
        var eventos = new List<Evento>();
        foreach (var fila in filas.Where(f => !string.IsNullOrWhiteSpace(f.TipoAlarma)))
        {
            var etiqueta = fila.Etiqueta;
            if (etiqueta is null)
            {
                etiqueta = string.Empty;
            }

            AgregarSiValido(eventos, contexto, new DatosEvento(
                OrigenGorila,
                fila.NumeroFila,
                new Campo(ColumnasIncidencias.GorilaMatricula, fila.Matricula),
                ConvertidorNumero.PrimerNumero(fila.Matricula),
                new Campo(ColumnasIncidencias.GorilaTipoAlarma, fila.TipoAlarma),
                CatalogoIncidencias.NormalizarGorila,
                new Campo(ColumnasIncidencias.GorilaTiempoAlarma, fila.TiempoAlarma),
                etiqueta));
        }

        return eventos;
    }

    private static void AgregarSiValido(List<Evento> eventos, Contexto contexto, DatosEvento datos)
    {
        if (datos.NumeroUnidad is null)
        {
            contexto.Errores.Add(datos.Error(datos.Unidad, "No contiene número de unidad"));
            return;
        }

        if (string.IsNullOrWhiteSpace(datos.Tipo.Valor))
        {
            contexto.Errores.Add(datos.Error(datos.Tipo, "Tipo de incidencia vacío"));
            return;
        }

        if (!ConvertidorFechaHora.IntentarLeer(datos.Fecha.Valor, out var fecha))
        {
            contexto.Errores.Add(datos.Error(datos.Fecha, $"Fecha no válida (se espera {ConvertidorFechaHora.FormatoReportes})"));
            return;
        }

        if (contexto.Turno is { } turno && !turno.Contiene(fecha))
        {
            contexto.Advertencias.Add(datos.Error(datos.Fecha, $"Evento fuera del turno {turno}: se excluye"));
            return;
        }

        eventos.Add(new Evento(
            datos.Origen,
            datos.NumeroUnidad.Value,
            datos.Normalizar(datos.Tipo.Valor.Trim()),
            contexto.Redondear(fecha),
            datos.Etiqueta));
    }

    private static List<Evento> DescartarNoValidos(List<Evento> eventos, Func<string, bool> esValido, Contexto contexto)
    {
        foreach (var descartado in eventos.Where(e => !esValido(e.Tipo)))
        {
            contexto.ContarDescartado(descartado);
        }

        return eventos.Where(e => esValido(e.Tipo)).ToList();
    }

    /// <summary>
    /// I-06: se elimina de Lertek todo evento con la misma unidad y minuto que un evento de Gorila
    /// que no sea cinturón ni celular. No se compara el tipo (I-D01 confirmado).
    /// </summary>
    private static List<Evento> EliminarDuplicadosDeLertek(List<Evento> lertek, List<Evento> gorila)
    {
        var llavesGorila = gorila
            .Where(e => CatalogoIncidencias.CuentaParaDuplicados(e.Tipo))
            .Select(e => (e.Unidad, e.FechaHora))
            .ToHashSet();

        return lertek.Where(e => !llavesGorila.Contains((e.Unidad, e.FechaHora))).ToList();
    }

    private sealed record Evento(string Origen, int Unidad, string Tipo, DateTime FechaHora, string Etiqueta);

    private sealed record Campo(string Columna, string? Valor);

    /// <summary>Datos de una fila de cualquier origen, ya ubicados en el modelo común.</summary>
    private sealed record DatosEvento(
        string Origen,
        int NumeroFila,
        Campo Unidad,
        int? NumeroUnidad,
        Campo Tipo,
        Func<string, string> Normalizar,
        Campo Fecha,
        string Etiqueta)
    {
        public ErrorFila Error(Campo campo, string motivo) => new(Origen, NumeroFila, campo.Columna, campo.Valor, motivo);
    }

    private sealed class Contexto(IPeriodo? turno)
    {
        private readonly Dictionary<(string Origen, string Tipo), int> _descartados = [];
        private int? _cantidadTotalLertek;

        public IPeriodo? Turno { get; } = turno;

        public List<PasoProceso> Pasos { get; } = [];

        public List<ErrorFila> Errores { get; } = [];

        public List<ErrorFila> Advertencias { get; } = [];

        public int FilasDetalleLertek { get; set; }

        public DateTime Redondear(DateTime fecha)
        {
            if (Turno is null)
            {
                return ConvertidorFechaHora.RedondearAlMinuto(fecha);
            }
            else
            {
                return ConvertidorFechaHora.RedondearAlMinutoDentroDelTurno(fecha);
            }
        }

        public void RegistrarPaso(string descripcion, int lertek, int gorila) =>
            Pasos.Add(new PasoProceso(descripcion, lertek, gorila));

        public void RegistrarTotalLertek(string? cantidad)
        {
            if (ConvertidorNumero.IntentarLeerDecimal(cantidad, out var valor))
            {
                _cantidadTotalLertek = (int)valor;
            }
            else
            {
                _cantidadTotalLertek = null;
            }
        }

        public void ContarDescartado(Evento evento)
        {
            var llave = (evento.Origen, evento.Tipo);
            _descartados[llave] = _descartados.GetValueOrDefault(llave) + 1;
        }

        public List<TipoDescartado> TiposDescartados() => _descartados
            .Select(d => new TipoDescartado(d.Key.Origen, d.Key.Tipo, d.Value))
            .OrderBy(d => d.Origen, StringComparer.Ordinal)
            .ThenByDescending(d => d.Cantidad)
            .ToList();

        public CuadreLertek CuadreLertek() => new(FilasDetalleLertek, _cantidadTotalLertek);
    }
}
