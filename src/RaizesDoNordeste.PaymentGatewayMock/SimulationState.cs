namespace RaizesDoNordeste.PaymentGatewayMock;

public sealed class SimulationState
{
    private readonly Lock _gate = new();
    private SimulationMode _mode = SimulationMode.Normal;
    private int _latencyMilliseconds;

    public SimulationStatusBody Current
    {
        get
        {
            lock (_gate)
            {
                return new SimulationStatusBody(_mode, _latencyMilliseconds);
            }
        }
    }

    public SimulationStatusBody Update(SimulationMode mode, int latencyMilliseconds)
    {
        lock (_gate)
        {
            _mode = mode;
            _latencyMilliseconds = Math.Clamp(latencyMilliseconds, 0, 60_000);
            return new SimulationStatusBody(_mode, _latencyMilliseconds);
        }
    }
}
