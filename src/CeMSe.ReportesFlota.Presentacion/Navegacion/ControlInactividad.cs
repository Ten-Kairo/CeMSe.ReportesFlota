using CeMSe.ReportesFlota.Aplicacion.Puertos;

namespace CeMSe.ReportesFlota.Presentacion.Navegacion;

/// <summary>
/// Mide el tiempo sin actividad del usuario (docs/01 §5.2). La UI avisa cada tecla o clic con
/// <see cref="RegistrarActividad"/> y pregunta periódicamente a <see cref="FlujoSesion.RevisarInactividad"/>.
/// Mientras haya un proceso en curso (<see cref="Ocupado"/>) la sesión no vence.
/// </summary>
public sealed class ControlInactividad(IReloj reloj)
{
    public static readonly TimeSpan Limite = TimeSpan.FromMinutes(15);

    private readonly Lock _bloqueo = new();
    private DateTime _ultimaActividad = reloj.Ahora;
    private int _ocupados;

    public void RegistrarActividad()
    {
        lock (_bloqueo)
        {
            _ultimaActividad = reloj.Ahora;
        }
    }

    /// <summary>Marca un trabajo largo en curso; al terminar (Dispose) cuenta como actividad.</summary>
    public IDisposable Ocupado()
    {
        lock (_bloqueo)
        {
            _ocupados++;
        }

        return new Liberador(this);
    }

    public bool Vencio()
    {
        lock (_bloqueo)
        {
            return _ocupados == 0 && reloj.Ahora - _ultimaActividad >= Limite;
        }
    }

    private void Liberar()
    {
        lock (_bloqueo)
        {
            _ocupados--;
            _ultimaActividad = reloj.Ahora;
        }
    }

    private sealed class Liberador(ControlInactividad control) : IDisposable
    {
        private bool _liberado;

        public void Dispose()
        {
            if (!_liberado)
            {
                _liberado = true;
                control.Liberar();
            }
        }
    }
}
