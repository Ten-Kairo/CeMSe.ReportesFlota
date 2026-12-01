using ClosedXML.Excel;
using CeMSe.ReportesFlota.Aplicacion.Auditoria;

namespace CeMSe.ReportesFlota.Infraestructura.Excel;

/// <summary>Exportación de la bitácora (pantalla de Auditoría) a un .xlsx con una Tabla de Excel.</summary>
public sealed class EscritorBitacoraExcel : IEscritorBitacora
{
    private static readonly string[] Encabezados =
        ["Secuencia", "Fecha y hora", "Acción", "Usuario", "Máquina", "Cuenta de Windows", "Detalle", "Integridad"];

    public void Escribir(string ruta, IReadOnlyList<EventoLeido> eventos)
    {
        ArgumentNullException.ThrowIfNull(eventos);
        using var libro = new XLWorkbook();
        var hoja = HojaDeDatos.Crear(libro, "Bitácora", Encabezados);
        var fila = 2;
        foreach (var e in eventos)
        {
            hoja.Cell(fila, 1).Value = e.Secuencia;
            if (e.Fecha is { } fecha)
            {
                hoja.Cell(fila, 2).Value = fecha;
            }

            if (e.Accion is not null)
            {
                hoja.Cell(fila, 3).Value = e.Accion;
            }
            else if (e.Integro)
            {
                hoja.Cell(fila, 3).Value = "(instalación anterior)";
            }
            else
            {
                hoja.Cell(fila, 3).Value = "(no se puede leer)";
            }

            hoja.Cell(fila, 4).Value = e.Usuario;
            hoja.Cell(fila, 5).Value = e.Maquina;
            hoja.Cell(fila, 6).Value = e.CuentaWindows;
            hoja.Cell(fila, 7).Value = string.Join("; ", e.Detalle.Select(d => $"{d.Key}: {d.Value}"));
            if (!e.Integro)
            {
                hoja.Cell(fila, 8).Value = "Problema";
            }
            else if (!e.Legible)
            {
                hoja.Cell(fila, 8).Value = "Otra clave";
            }
            else
            {
                hoja.Cell(fila, 8).Value = "Correcta";
            }

            fila++;
        }

        hoja.Column(2).Style.NumberFormat.Format = "dd/mm/yyyy hh:mm:ss";
        EscritorSalidaViajes.AjustarAnchos(hoja, 11, 20, 26, 14, 16, 16, 80, 12);
        HojaDeDatos.ConvertirEnTabla(hoja, "tblBitacora", eventos.Count, Encabezados.Length);
        GuardadoAtomico.Guardar(libro, ruta);
    }
}
