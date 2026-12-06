using CommunityToolkit.Mvvm.ComponentModel;
using CeMSe.ReportesFlota.Presentacion.Navegacion;
using Microsoft.Extensions.DependencyInjection;

namespace CeMSe.ReportesFlota.UI.Servicios;

/// <summary>Crea VistaModelos con el contenedor de servicios (solo la UI conoce el contenedor).</summary>
public sealed class FabricaVistaModelos(IServiceProvider servicios) : IFabricaVistaModelos
{
    public T Crear<T>()
        where T : ObservableObject => servicios.GetRequiredService<T>();

    // Prueba de commit.
}
