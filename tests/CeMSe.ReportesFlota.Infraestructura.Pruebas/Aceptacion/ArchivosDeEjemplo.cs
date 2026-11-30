using ClosedXML.Excel;

namespace CeMSe.ReportesFlota.Infraestructura.Pruebas.Aceptacion;

/// <summary>
/// Ubica la carpeta "Ejemplos" (fuera de git: tiene datos operativos reales).
/// Se busca hacia arriba desde la carpeta de las pruebas, o en la variable INCIDENTES_EJEMPLOS.
/// </summary>
internal static class ArchivosDeEjemplo
{
    public static readonly string? Carpeta = Buscar();

    public static string ViajesEntrada => Ruta("Viajes", "Nacional_Viajes _Grupo__2026-10-14_07-05.xlsx");

    public static string ViajesSalida => Ruta("Viajes", "Salida Viajes.xlsx");

    public static string Lertek =>
        Ruta("Incidencias", "Origenes Incidencias", "Lertek Octubre - Conducción_Eficiente_(Grupo)_01-11-2026_16-35-19.xlsx");

    public static string Gorila =>
        Ruta("Incidencias", "Origenes Incidencias", "Gorila Octubre Lista de alarmas_01_11_2026 16_38_43.xlsx");

    public static string IncidenciasSalida => Ruta("Incidencias", "Salida Incidencias", "Salida incidencias.xlsx");

    public static string SaludGps =>
        Ruta("Salud de equipo", "Origenes", "Nacional_[Nacional]_Ultima_Posicion_(Grupo)_26-11-2026_16-43-51.xlsx");

    public static string SaludCamaras => Ruta("Salud de equipo", "Origenes", "La última información en línea_1795733070.xlsx");

    public static string SaludBodega =>
        Ruta("Salud de equipo", "Origenes", "8 semanas iconn_Bodegas_MByL_Utilizacion_de_flotilla_26-11-2026_18-24-37.xlsx");

    public static bool SaludDisponible => Carpeta is not null && File.Exists(SaludGps) && File.Exists(SaludCamaras) && File.Exists(SaludBodega);

    public static bool ViajesDisponibles => Carpeta is not null && File.Exists(ViajesEntrada) && File.Exists(ViajesSalida);

    public static bool IncidenciasDisponibles =>
        Carpeta is not null && File.Exists(Lertek) && File.Exists(Gorila) && File.Exists(IncidenciasSalida);

    /// <summary>Lee una hoja como filas de valores tipados (desde la fila 2).</summary>
    public static List<XLCellValue[]> LeerHoja(string ruta, string hoja, int columnas)
    {
        using var libro = new XLWorkbook(ruta);
        var datos = libro.Worksheet(hoja);
        var ultima = datos.LastRowUsed()!.RowNumber();
        var filas = new List<XLCellValue[]>();
        for (var r = 2; r <= ultima; r++)
        {
            var fila = Enumerable.Range(1, columnas).Select(c => datos.Cell(r, c).Value).ToArray();
            if (!fila[0].IsBlank)
            {
                filas.Add(fila);
            }
        }

        return filas;
    }

    public static DateTime ComoFecha(XLCellValue valor) => valor.Type switch
    {
        XLDataType.DateTime => valor.GetDateTime(),
        XLDataType.Number => DateTime.FromOADate(valor.GetNumber()),
        _ => throw new InvalidOperationException($"No es fecha: {valor}"),
    };

    public static TimeSpan ComoDuracion(XLCellValue valor)
    {
        var dias = valor.Type switch
        {
            XLDataType.TimeSpan => valor.GetTimeSpan().TotalDays,
            XLDataType.DateTime => valor.GetDateTime().ToOADate(),
            XLDataType.Number => valor.GetNumber(),
            _ => throw new InvalidOperationException($"No es duración: {valor}"),
        };
        return TimeSpan.FromSeconds(Math.Round(dias * 86400));
    }

    /// <summary>Se exige un archivo conocido (de cualquiera de los procesos) para no confundirla con otra carpeta llamada igual.</summary>
    private static bool EsCarpetaDeDatos(string carpeta) =>
        File.Exists(Path.Combine(carpeta, "Viajes", "Salida Viajes.xlsx")) ||
        File.Exists(Path.Combine(carpeta, "Incidencias", "Salida Incidencias", "Salida incidencias.xlsx"));

    private static string Ruta(params string[] partes) =>
        Path.Combine([Carpeta ?? string.Empty, .. partes]);

    private static string? Buscar()
    {
        var variable = Environment.GetEnvironmentVariable("INCIDENTES_EJEMPLOS");
        if (!string.IsNullOrWhiteSpace(variable) && EsCarpetaDeDatos(variable))
        {
            return variable;
        }

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidata = Path.Combine(dir.FullName, "Ejemplos");
            if (EsCarpetaDeDatos(candidata))
            {
                return candidata;
            }
        }

        return null;
    }
}

/// <summary>Prueba que solo corre si están los Excel de Viajes; si faltan, se marca como omitida.</summary>
public sealed class FactConEjemplosViajesAttribute : FactAttribute
{
    public FactConEjemplosViajesAttribute()
    {
        if (!ArchivosDeEjemplo.ViajesDisponibles)
        {
            Skip = "No están los Excel de ejemplo de Viajes en Ejemplos/Viajes (datos reales fuera de git).";
        }
    }
}

/// <summary>Prueba que solo corre si están los Excel de Salud de equipo; si faltan, se marca como omitida.</summary>
public sealed class FactConEjemplosSaludAttribute : FactAttribute
{
    public FactConEjemplosSaludAttribute()
    {
        if (!ArchivosDeEjemplo.SaludDisponible)
        {
            Skip = "No están los Excel de ejemplo de Salud de equipo en Ejemplos/Salud de equipo/Origenes (datos reales fuera de git).";
        }
    }
}

/// <summary>Prueba que solo corre si están los Excel de Incidencias; si faltan, se marca como omitida.</summary>
public sealed class FactConEjemplosIncidenciasAttribute : FactAttribute
{
    public FactConEjemplosIncidenciasAttribute()
    {
        if (!ArchivosDeEjemplo.IncidenciasDisponibles)
        {
            Skip = "No están los Excel de ejemplo de Incidencias en Ejemplos/Incidencias (datos reales fuera de git).";
        }
    }
}
