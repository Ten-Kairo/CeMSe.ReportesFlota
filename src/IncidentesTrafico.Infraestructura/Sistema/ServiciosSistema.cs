using IncidentesTrafico.Aplicacion.Puertos;

namespace IncidentesTrafico.Infraestructura.Sistema;

public sealed class RelojSistema : IReloj
{
    public DateTime Ahora => DateTime.Now;
}

public sealed class SistemaArchivosLocal : ISistemaArchivos
{
    public bool Existe(string ruta) => File.Exists(ruta);
}
