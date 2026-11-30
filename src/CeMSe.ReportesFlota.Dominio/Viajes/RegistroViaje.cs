namespace CeMSe.ReportesFlota.Dominio.Viajes;

/// <summary>Viaje ya sanitizado, con los tipos reales de la salida (V-01 a V-06).</summary>
public sealed record RegistroViaje(
    int Agrupacion,
    DateTime InicioMovimiento,
    string UbicacionInicial,
    DateTime FinMovimiento,
    string UbicacionFinal,
    TimeSpan Duracion,
    double Kilometraje);
