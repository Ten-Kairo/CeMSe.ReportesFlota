namespace CeMSe.ReportesFlota.Dominio.Incidencias;

/// <summary>
/// Normalización y tipos válidos, tal como el script SQL (I-04, I-05).
/// Las comparaciones ignoran mayúsculas, como la intercalación de SQL Server.
/// </summary>
public static class CatalogoIncidencias
{
    public const string GiroBrusco = "Giro brusco";
    public const string ExcesoDeVelocidad = "Exceso de velocidad";
    public const string Aceleracion = "Aceleración";
    public const string FrenadoBrusco = "Frenado brusco";
    public const string NoUsarCinturon = "No usar cinturón";
    public const string UsoDeCelular = "Uso de celular";

    public const string EtiquetaFalsaAlarma = "Falsa alarma";

    private static readonly (string Prefijo, string Tipo)[] PrefijosLertek =
    [
        ("Giro:", GiroBrusco),
        ("Exceso de velocidad:", ExcesoDeVelocidad),
        ("Aceleración", Aceleracion),
        ("Frenado:", FrenadoBrusco),
    ];

    private static readonly (string Prefijo, string Tipo)[] PrefijosGorila =
    [
        ("Aceleración", Aceleracion),
        ("Desaceleración", FrenadoBrusco),
        ("Giro brusco a", GiroBrusco),
        ("Cinturón de seguridad", NoUsarCinturon),
    ];

    private static readonly string[] ValidosLertek = [GiroBrusco, ExcesoDeVelocidad, Aceleracion, FrenadoBrusco];

    private static readonly string[] ValidosGorila = [.. ValidosLertek, NoUsarCinturon, UsoDeCelular];

    /// <summary>Tipos de Gorila que NO cuentan para eliminar duplicados de Lertek (I-06).</summary>
    private static readonly string[] ExcluidosDeDuplicados = [NoUsarCinturon, UsoDeCelular];

    public static string NormalizarLertek(string tipo) => Normalizar(tipo, PrefijosLertek);

    public static string NormalizarGorila(string tipo) => Normalizar(tipo, PrefijosGorila);

    public static bool EsValidoLertek(string tipo) => Contiene(ValidosLertek, tipo);

    public static bool EsValidoGorila(string tipo) => Contiene(ValidosGorila, tipo);

    public static bool CuentaParaDuplicados(string tipoGorila) => !Contiene(ExcluidosDeDuplicados, tipoGorila);

    /// <summary>I-07: solo la etiqueta exacta "Falsa alarma" (I-D03 confirmado).</summary>
    public static bool EsFalsaAlarma(string? etiqueta)
    {
        if (etiqueta is null)
        {
            etiqueta = string.Empty;
        }

        return SonIguales(etiqueta, EtiquetaFalsaAlarma);
    }

    private static string Normalizar(string tipo, (string Prefijo, string Tipo)[] prefijos)
    {
        foreach (var (prefijo, normalizado) in prefijos)
        {
            if (tipo.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase))
            {
                return normalizado;
            }
        }

        return tipo;
    }

    private static bool Contiene(string[] tipos, string tipo) => tipos.Any(t => SonIguales(t, tipo));

    /// <summary>Igualdad al estilo SQL Server: sin distinguir mayúsculas e ignorando espacios finales.</summary>
    private static bool SonIguales(string a, string b) =>
        string.Equals(a.TrimEnd(), b.TrimEnd(), StringComparison.OrdinalIgnoreCase);
}
