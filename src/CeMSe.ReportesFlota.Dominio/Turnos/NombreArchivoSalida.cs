namespace CeMSe.ReportesFlota.Dominio.Turnos;

/// <summary>
/// Convención de nombres de salida para todos los procesos:
/// "&lt;Proceso&gt; T&lt;turno&gt; &lt;yyyy-MM-dd HHmm del inicio del turno&gt;.xlsx".
/// El bloque del domingo usa "&lt;Proceso&gt; T3-T2 &lt;yyyy-MM-dd HHmm del sábado 23:00&gt;.xlsx".
/// </summary>
public static class NombreArchivoSalida
{
    private const string Extension = ".xlsx";
    private const string SufijoControl = " control";

    public static string DeDatos(string proceso, IPeriodo periodo) => Base(proceso, periodo) + Extension;

    public static string DeControl(string proceso, IPeriodo periodo) => Base(proceso, periodo) + SufijoControl + Extension;

    private static string Base(string proceso, IPeriodo periodo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(proceso);
        ArgumentNullException.ThrowIfNull(periodo);
        return $"{proceso.Trim()} {periodo.NombreBase}";
    }
}
