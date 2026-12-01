using ClosedXML.Excel;
using CeMSe.ReportesFlota.Aplicacion.Procesos;
using CeMSe.ReportesFlota.Aplicacion.Puertos;
using CeMSe.ReportesFlota.Dominio.Salud;

namespace CeMSe.ReportesFlota.Infraestructura.Excel;

/// <summary>
/// GPS: hoja "Últimos datos de la unidad" (la hoja "Content" es la portada). Solo se leen "Agrupación", "Último mensaje" y
/// "Ubicación"; esta última solo para clasificar dónde está la unidad (las direcciones no se copian). Las coordenadas no se leen.
/// </summary>
public sealed class LectorReporteGps : ILectorReporteGps
{
    private const string Hoja = "Últimos datos de la unidad";
    private const string Agrupacion = "Agrupación";
    private const string UltimoMensaje = "Último mensaje";
    private const string Ubicacion = "Ubicación";

    public IReadOnlyList<FilaGps> Leer(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        using var libro = LibroExcel.Abrir(ruta);
        var hoja = LibroExcel.Hoja(libro, Hoja, nombre);
        var columnas = LibroExcel.UbicarColumnas(hoja, [Agrupacion, UltimoMensaje, Ubicacion], nombre);
        return LibroExcel.FilasDeDatos(hoja)
            .Select(f => (Fila: f.RowNumber(), Unidad: LibroExcel.Texto(f.Cell(columnas[Agrupacion]))?.Trim(),
                Ultimo: LibroExcel.Texto(f.Cell(columnas[UltimoMensaje])), Ubicacion: LibroExcel.Texto(f.Cell(columnas[Ubicacion]))))
            .Where(f => !string.IsNullOrEmpty(f.Unidad))
            .Select(f => new FilaGps(f.Fila, f.Unidad!, f.Ultimo, f.Ubicacion))
            .ToList();
    }
}

/// <summary>
/// Utilización de flotilla ("… Bodegas_MByL_Utilizacion_de_flotilla_…"): hoja "Unidades sin movimiento". Solo se leen el número
/// de vehículo y la fecha de entrada a bodega; hoja "Unidades fuera de base": número de vehículo y salida de base (docs/06 §6b).
/// </summary>
public sealed class LectorReporteBodega : ILectorReporteBodega
{
    private const string Hoja = "Unidades sin movimiento";
    private const string Numero = "Numero vehiculo";
    private const string Entrada = "Fecha de entrada a bodega";

    public IReadOnlyList<FilaBodega> Leer(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        using var libro = LibroExcel.Abrir(ruta);
        var hoja = LibroExcel.Hoja(libro, Hoja, nombre);
        var columnas = LibroExcel.UbicarColumnas(hoja, [Numero, Entrada], nombre);
        return LibroExcel.FilasDeDatos(hoja)
            .Select(f => (Fila: f.RowNumber(), Numero: LibroExcel.Texto(f.Cell(columnas[Numero]))?.Trim(),
                Entrada: LibroExcel.Texto(f.Cell(columnas[Entrada]))))
            .Where(f => !string.IsNullOrEmpty(f.Numero))
            .Select(f => new FilaBodega(f.Fila, f.Numero!, f.Entrada))
            .ToList();
    }

    public IReadOnlyList<FilaFueraDeBase> LeerFueraDeBase(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        using var libro = LibroExcel.Abrir(ruta);
        var hoja = LibroExcel.Hoja(libro, "Unidades fuera de base", nombre);
        var columnas = LibroExcel.UbicarColumnas(hoja, [Numero, "Salida de base"], nombre);
        return LibroExcel.FilasDeDatos(hoja)
            .Select(f => (Fila: f.RowNumber(), Numero: LibroExcel.Texto(f.Cell(columnas[Numero]))?.Trim(),
                Salida: LibroExcel.Texto(f.Cell(columnas["Salida de base"]))))
            .Where(f => !string.IsNullOrEmpty(f.Numero))
            .Select(f => new FilaFueraDeBase(f.Fila, f.Numero!, f.Salida))
            .ToList();
    }
}

/// <summary>Catálogo de flotillas desde Excel: hoja "Flotillas" con Clave, Flotilla, Dirección, Región y Plaza.</summary>
public sealed class LectorFlotillasExcel : ILectorFlotillas
{
    private static readonly string[] Columnas = ["Clave", "Flotilla", "Dirección", "Región", "Plaza"];

    public IReadOnlyList<Flotilla> Leer(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        using var libro = LibroExcel.Abrir(ruta);
        var hoja = LibroExcel.Hoja(libro, "Flotillas", nombre);
        var c = LibroExcel.UbicarColumnas(hoja, Columnas, nombre);
        string Celda(IXLRow f, string col)
        {
            var texto = LibroExcel.Texto(f.Cell(c[col]));
            if (texto is null)
            {
                return string.Empty;
            }
            else
            {
                return texto.Trim();
            }
        }

        return LibroExcel.FilasDeDatos(hoja)
            .Select(f => new Flotilla(Celda(f, "Clave"), Celda(f, "Flotilla"), Celda(f, "Dirección"), Celda(f, "Región"), Celda(f, "Plaza")))
            .Where(f => f.Clave.Length > 0 || f.Nombre.Length > 0)
            .ToList();
    }
}

/// <summary>Cámaras: primera hoja. Solo matrícula, flota y último tiempo en línea (no el número de dispositivo).</summary>
public sealed class LectorReporteCamaras : ILectorReporteCamaras
{
    private const string Matricula = "matrícula del vehículo";
    private const string Flota = "Flota";
    private const string UltimoEnLinea = "El último tiempo en línea";

    public IReadOnlyList<FilaCamara> Leer(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        using var libro = LibroExcel.Abrir(ruta);
        var hoja = libro.Worksheets.First();
        Dictionary<string, int> columnas;
        try
        {
            columnas = LibroExcel.UbicarColumnas(hoja, [Matricula, Flota, UltimoEnLinea], nombre);
        }
        catch (ArchivoEntradaInvalidoException ex)
        {
            // Se lee la primera hoja: con otro reporte, decir qué columnas faltan en "Content" confunde.
            throw new ArchivoEntradaInvalidoException(
                $"\"{nombre}\" no parece el reporte de cámaras (\"La última información en línea\"): no tiene las columnas " +
                $"{Matricula}, {Flota} y {UltimoEnLinea}. ¿Es el archivo correcto?", ex);
        }
        return LibroExcel.FilasDeDatos(hoja)
            .Select(f => (Fila: f.RowNumber(), Matricula: LibroExcel.Texto(f.Cell(columnas[Matricula]))?.Trim(),
                Flota: LibroExcel.Texto(f.Cell(columnas[Flota])), Ultimo: LibroExcel.Texto(f.Cell(columnas[UltimoEnLinea]))))
            .Where(f => !string.IsNullOrEmpty(f.Matricula))
            .Select(f => new FilaCamara(f.Fila, f.Matricula!, f.Flota, f.Ultimo))
            .ToList();
    }
}

/// <summary>
/// Salida de Salud de equipo: hoja "Salud de equipo" (tabla tblSaludEquipo) con un renglón por unidad, estados con color,
/// y hoja "Resumen" con los conteos y los equipos sin número de unidad (S-D04).
/// </summary>
public sealed class EscritorSaludEquipo : IEscritorSaludEquipo
{
    public static readonly string[] Encabezados =
    [
        "Fecha del proceso", "Fecha y hora del proceso", "Unidad", "Unidad en GPS", "Unidad en cámara",
        "Flotilla", "Dirección", "Región", "Plaza",
        "Último reporte GPS", "Tiempo sin reportar GPS", "Estado de GPS",
        "Último reporte cámara", "Tiempo sin reportar cámara", "Estado de cámara", "Estado general",
        "Ubicación de la unidad", "Bodega, taller o corralón", "Entrada a bodega", "Dias dentro de base",
        "Salida de base", "Días fuera de base", "Estado de vehículo",
    ];

    private static readonly XLColor Verde = XLColor.FromHtml("#C6EFCE");
    private static readonly XLColor Amarillo = XLColor.FromHtml("#FFEB9C");
    private static readonly XLColor Rojo = XLColor.FromHtml("#FFC7CE");
    private static readonly XLColor Gris = XLColor.FromHtml("#E7E6E6");

    public void Escribir(string ruta, ResultadoSalud resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        using var libro = new XLWorkbook();
        var hoja = HojaDeDatos.Crear(libro, "Salud de equipo", Encabezados);
        var fila = 2;
        foreach (var r in resultado.Registros)
        {
            hoja.Cell(fila, 1).Value = resultado.HoraProceso.Date;
            hoja.Cell(fila, 2).Value = resultado.HoraProceso;
            if (r.Unidad is { } unidad)
            {
                hoja.Cell(fila, 3).Value = unidad;
            }

            hoja.Cell(fila, 4).Value = r.UnidadGps;
            hoja.Cell(fila, 5).Value = r.UnidadCamara;
            hoja.Cell(fila, 6).Value = r.Flotilla?.Nombre;
            hoja.Cell(fila, 7).Value = r.Flotilla?.Direccion;
            hoja.Cell(fila, 8).Value = r.Flotilla?.Region;
            hoja.Cell(fila, 9).Value = r.Flotilla?.Plaza;
            Equipo(hoja, fila, 10, r.UltimoGps, r.SinReportarGps, r.EstadoGps);
            Equipo(hoja, fila, 13, r.UltimoCamara, r.SinReportarCamara, r.EstadoCamara);
            var general = hoja.Cell(fila, 16);
            general.Value = ProcesadorSaludEquipo.Texto(r.EstadoGeneral);
            if (r.EstadoGeneral == EstadoGeneral.Optimo)
            {
                general.Style.Fill.BackgroundColor = Verde;
            }
            else
            {
                general.Style.Fill.BackgroundColor = Rojo;
            }

            hoja.Cell(fila, 17).Value = UbicacionUnidad.Texto(r.Lugar);
            hoja.Cell(fila, 18).Value = r.Geocerca;
            if (r.EntradaBodega is { } entrada)
            {
                hoja.Cell(fila, 19).Value = entrada;
            }

            if (r.Lugar == LugarUnidad.EnBodega)
            {
                if (r.DentroDeBase is { } dentro)
                {
                    hoja.Cell(fila, 20).Value = UbicacionUnidad.FormatoCorto(dentro);
                }
                else
                {
                    hoja.Cell(fila, 20).Value = UbicacionUnidad.SinEntradaEnBodega;
                }
            }

            if (r.SalidaBase is { } salida)
            {
                hoja.Cell(fila, 21).Value = salida;
            }

            if (r.FueraDeBase is { } fuera)
            {
                hoja.Cell(fila, 22).Value = UbicacionUnidad.FormatoCorto(fuera);
            }
            else if (r.MasDeOchoSemanasFuera)
            {
                hoja.Cell(fila, 22).Value = UbicacionUnidad.SinSalidaEnReporte;
            }

            hoja.Cell(fila, 23).Value = UbicacionUnidad.Texto(r.EstadoVehiculo);

            fila++;
        }

        hoja.Column(1).Style.NumberFormat.Format = "dd/mm/yyyy";
        foreach (var c in new[] { 2, 10, 13, 19, 21 })
        {
            hoja.Column(c).Style.NumberFormat.Format = FormatosSalida.FechaHora;
        }

        EscritorSalidaViajes.AjustarAnchos(hoja, 14, 18, 9, 22, 16, 20, 11, 12, 14, 18, 30, 15, 18, 30, 15, 17, 18, 34, 18, 34, 18, 30, 22);
        HojaDeDatos.ConvertirEnTabla(hoja, "tblSaludEquipo", resultado.Registros.Count, Encabezados.Length);
        hoja.SheetView.FreezeRows(1);
        Resumen(libro, resultado);
        GuardadoAtomico.Guardar(libro, ruta);
    }

    private static void Equipo(IXLWorksheet hoja, int fila, int col, DateTime? ultimo, TimeSpan? sinReportar, EstadoEquipo estado)
    {
        if (ultimo is { } u)
        {
            hoja.Cell(fila, col).Value = u;
        }

        if (sinReportar is { } t)
        {
            hoja.Cell(fila, col + 1).Value = ProcesadorSaludEquipo.Formato(t);
        }

        var celda = hoja.Cell(fila, col + 2);
        celda.Value = ProcesadorSaludEquipo.Texto(estado);
        switch (estado)
        {
            case EstadoEquipo.Funcionando:
                celda.Style.Fill.BackgroundColor = Verde;
                break;
            case EstadoEquipo.RevisarEquipo:
                celda.Style.Fill.BackgroundColor = Amarillo;
                break;
            case EstadoEquipo.SinFuncionar:
                celda.Style.Fill.BackgroundColor = Rojo;
                break;
            default:
                celda.Style.Fill.BackgroundColor = Gris;
                break;
        }
    }

    private static void Resumen(XLWorkbook libro, ResultadoSalud r)
    {
        var hoja = libro.Worksheets.Add("Resumen");
        var renglones = new List<(string, XLCellValue)>
        {
            ("Hora del proceso", r.HoraProceso),
            ("Unidades", r.Registros.Count),
            ("Con GPS y cámara", r.EnAmbos),
            ("Solo con GPS", r.SoloGps),
            ("Solo con cámara", r.SoloCamara),
            ("Sin flotilla en el catálogo", r.Registros.Count(x => x.Flotilla is null && x.UnidadGps is not null)),
            ("Óptimo", r.Registros.Count(x => x.EstadoGeneral == EstadoGeneral.Optimo)),
            ("Sujeto a revisión", r.Registros.Count(x => x.EstadoGeneral == EstadoGeneral.SujetoARevision)),
        };
        foreach (var e in Enum.GetValues<EstadoEquipo>())
        {
            renglones.Add(($"GPS: {ProcesadorSaludEquipo.Texto(e)}", r.Registros.Count(x => x.EstadoGps == e)));
        }

        foreach (var e in Enum.GetValues<EstadoEquipo>())
        {
            renglones.Add(($"Cámara: {ProcesadorSaludEquipo.Texto(e)}", r.Registros.Count(x => x.EstadoCamara == e)));
        }

        foreach (var l in Enum.GetValues<LugarUnidad>())
        {
            renglones.Add(($"Ubicación: {UbicacionUnidad.Texto(l)}", r.Registros.Count(x => x.Lugar == l)));
        }

        foreach (var e in Enum.GetValues<EstadoVehiculo>())
        {
            renglones.Add(($"Estado de vehículo: {UbicacionUnidad.Texto(e)}", r.Registros.Count(x => x.EstadoVehiculo == e)));
        }

        renglones.Add(("Más de 8 semanas fuera de base", r.Registros.Count(x => x.MasDeOchoSemanasFuera)));
        renglones.Add(("En bodega sin entrada en el reporte de bodega",
            r.Registros.Count(x => x.Lugar == LugarUnidad.EnBodega && x.EntradaBodega is null)));
        string sinNumero;
        if (r.SinNumero.Count == 0)
        {
            sinNumero = "Ninguno";
        }
        else
        {
            sinNumero = string.Join(", ", r.SinNumero);
        }

        renglones.Add(("Sin número de unidad (corregir en el origen)", sinNumero));

        hoja.Cell(1, 1).Value = "Concepto";
        hoja.Cell(1, 2).Value = "Valor";
        hoja.Row(1).Style.Font.Bold = true;
        for (var i = 0; i < renglones.Count; i++)
        {
            hoja.Cell(i + 2, 1).Value = renglones[i].Item1;
            hoja.Cell(i + 2, 2).Value = renglones[i].Item2;
        }

        hoja.Cell(2, 2).Style.NumberFormat.Format = FormatosSalida.FechaHora;
        hoja.Cell(2, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        hoja.Column(1).Width = 44;
        hoja.Column(2).Width = 60;
    }
}
