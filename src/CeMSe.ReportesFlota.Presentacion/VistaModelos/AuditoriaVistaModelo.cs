using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CeMSe.ReportesFlota.Aplicacion.Auditoria;
using CeMSe.ReportesFlota.Presentacion.Servicios;

namespace CeMSe.ReportesFlota.Presentacion.VistaModelos;

/// <summary>Fila de la pantalla de auditoría, ya en texto.</summary>
public sealed record FilaAuditoria(
    long Secuencia, string Fecha, string Accion, string Usuario, string Maquina, string Detalle, string Integridad, bool Integro,
    EventoLeido Evento);

/// <summary>
/// Módulo Auditoría (Auditor y Administrador): eventos más recientes primero, filtro por texto
/// y verificación de la cadena. Solo lectura: no se puede editar ni borrar nada (D-11).
/// </summary>
public sealed partial class AuditoriaVistaModelo : FormularioVistaModelo
{
    private readonly ConsultaAuditoria _consulta;
    private readonly ExportacionAuditoria _exportacion;
    private readonly IServicioDialogos _dialogos;
    private IReadOnlyList<FilaAuditoria> _todas = [];

    public AuditoriaVistaModelo(ConsultaAuditoria consulta, ExportacionAuditoria exportacion, IServicioDialogos dialogos)
    {
        _consulta = consulta;
        _exportacion = exportacion;
        _dialogos = dialogos;
        Recargar();
    }

    /// <summary>Exporta a Excel los eventos que se ven ahora (respeta la búsqueda y el filtro).</summary>
    [RelayCommand]
    private void Exportar()
    {
        if (Filas.Count == 0)
        {
            Errores = "No hay eventos para exportar.";
            return;
        }

        var nombre = $"Bitácora {DateTime.Now.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture)}.xlsx";
        if (_dialogos.GuardarArchivo("Exportar bitácora a Excel", "Libro de Excel (*.xlsx)|*.xlsx", nombre) is not { } ruta)
        {
            return;
        }

        Limpiar();
        if (Mostrar(_exportacion.Exportar(ruta, Filas.Select(f => f.Evento).ToList())))
        {
            Mensaje = $"Se exportaron {Filas.Count:N0} evento(s) a {ruta}.";
        }
    }

    public ObservableCollection<FilaAuditoria> Filas { get; } = [];

    [ObservableProperty]
    private string _filtro = string.Empty;

    [ObservableProperty]
    private bool _soloConProblemas;

    [ObservableProperty]
    private string _resumen = string.Empty;

    [ObservableProperty]
    private bool _hayProblemas;

    partial void OnFiltroChanged(string value) => Aplicar();

    partial void OnSoloConProblemasChanged(bool value) => Aplicar();

    [RelayCommand]
    private void Recargar()
    {
        Limpiar();
        var resultado = _consulta.Consultar();
        if (!Mostrar(resultado))
        {
            _todas = [];
            Resumen = string.Empty;
            HayProblemas = false;
            Aplicar();
            return;
        }

        var lectura = resultado.Valor!;
        // Con un log por máquina, el orden común es la fecha (la secuencia es de cada log).
        _todas = lectura.Eventos.OrderByDescending(e => e.Fecha ?? DateTime.MinValue).ThenByDescending(e => e.Secuencia).Select(Fila).ToList();
        HayProblemas = lectura.ConProblemas > 0;
        Resumen =
            $"{lectura.Eventos.Count:N0} evento(s). " +
            (HayProblemas
                ? $"ATENCIÓN: {lectura.ConProblemas:N0} con problemas de integridad (líneas borradas, alteradas o dañadas)."
                : "Cadena íntegra: no falta ni se alteró ninguna línea.") +
            (lectura.NoLegibles > 0
                ? $" {lectura.NoLegibles:N0} evento(s) son de una instalación anterior: están completos, pero se cifraron con " +
                  "otra clave y solo se pueden leer con ella (no es una alteración)."
                : string.Empty) +
            (lectura.Pendientes > 0 ? $" {lectura.Pendientes:N0} evento(s) esperan en esta máquina a que la carpeta esté disponible." : string.Empty) +
            (lectura.Ruta is null ? string.Empty : $"{Environment.NewLine}Log: {lectura.Ruta}");
        Aplicar();
    }

    private void Aplicar()
    {
        Filas.Clear();
        foreach (var fila in _todas.Where(Coincide))
        {
            Filas.Add(fila);
        }
    }

    private bool Coincide(FilaAuditoria fila)
    {
        if (SoloConProblemas && fila.Integro)
        {
            return false;
        }

        var texto = Filtro.Trim();
        return texto.Length == 0 ||
               new[] { fila.Accion, fila.Usuario, fila.Maquina, fila.Detalle, fila.Fecha }
                   .Any(c => c.Contains(texto, StringComparison.CurrentCultureIgnoreCase));
    }

    private static FilaAuditoria Fila(EventoLeido e) => new(
        e.Secuencia,
        e.Fecha?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "—",
        e.Accion ?? (e.Integro ? "(instalación anterior)" : "(no se puede leer)"),
        e.Usuario ?? "—",
        e.Maquina ?? "—",
        string.Join("; ", e.Detalle.Select(d => $"{d.Key}: {d.Value}")),
        e switch
        {
            { Integro: false } => "Problema",
            { Legible: false } => "Otra clave",
            _ => "Correcta",
        },
        e.Integro,
        e);
}
