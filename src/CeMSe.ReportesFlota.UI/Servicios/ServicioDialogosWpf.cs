using System.Diagnostics;
using System.Windows;
using CeMSe.ReportesFlota.Presentacion.Servicios;
using Microsoft.Win32;

namespace CeMSe.ReportesFlota.UI.Servicios;

/// <summary>Implementación WPF de los diálogos. Los archivos se abren y guardan en las carpetas sincronizadas por OneDrive.</summary>
public sealed class ServicioDialogosWpf : IServicioDialogos
{
    public IReadOnlyList<string> SeleccionarArchivos(string titulo, string filtro)
    {
        var dialogo = new OpenFileDialog { Title = titulo, Filter = filtro, Multiselect = true };
        return dialogo.ShowDialog() == true ? dialogo.FileNames : [];
    }

    public string? SeleccionarCarpeta(string titulo)
    {
        var dialogo = new OpenFolderDialog { Title = titulo };
        return dialogo.ShowDialog() == true ? dialogo.FolderName : null;
    }

    public string? GuardarArchivo(string titulo, string filtro, string nombreSugerido)
    {
        var dialogo = new SaveFileDialog { Title = titulo, Filter = filtro, FileName = nombreSugerido, OverwritePrompt = true };
        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }

    public bool Confirmar(string titulo, string mensaje) =>
        MessageBox.Show(mensaje, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void Informar(string titulo, string mensaje) =>
        MessageBox.Show(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Information);

    public void AbrirCarpeta(string ruta) =>
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { ruta }, UseShellExecute = false })?.Dispose();
}
