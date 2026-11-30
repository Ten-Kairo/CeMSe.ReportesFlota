namespace CeMSe.ReportesFlota.Presentacion.Servicios;

/// <summary>
/// Diálogos de Windows (abrir archivos, elegir carpeta, mensajes). Los VistaModelos solo conocen
/// esta interfaz; la implementación WPF vive en el proyecto UI y en pruebas se sustituye.
/// </summary>
public interface IServicioDialogos
{
    IReadOnlyList<string> SeleccionarArchivos(string titulo, string filtro);

    string? SeleccionarCarpeta(string titulo);

    bool Confirmar(string titulo, string mensaje);

    void Informar(string titulo, string mensaje);

    /// <summary>Pide dónde guardar un archivo; null si se cancela.</summary>
    string? GuardarArchivo(string titulo, string filtro, string nombreSugerido);

    /// <summary>Abre la carpeta en el Explorador de Windows.</summary>
    void AbrirCarpeta(string ruta);
}
