using CeMSe.ReportesFlota.Dominio.Comun;

namespace CeMSe.ReportesFlota.Dominio.Viajes;

public sealed record ResultadoViajes(
    IReadOnlyList<RegistroViaje> Registros,
    IReadOnlyList<ErrorFila> Errores,
    IReadOnlyList<ErrorFila> Advertencias,
    int FilasDetalle,
    int FilasResumen,
    CuadreKilometraje Cuadre);

/// <summary>Control: la suma del kilometraje de los viajes debe coincidir con la fila "Total" del reporte.</summary>
public sealed record CuadreKilometraje(double SumaDetalle, double? TotalReporte)
{
    public const double Tolerancia = 0.01;

    public double? Diferencia
    {
        get
        {
            if (TotalReporte is { } total)
            {
                return SumaDetalle - total;
            }
            else
            {
                return null;
            }
        }
    }

    public bool Cuadra => Diferencia is { } diferencia && Math.Abs(diferencia) < Tolerancia;
}
