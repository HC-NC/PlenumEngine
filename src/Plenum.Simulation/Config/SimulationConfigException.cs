using System;

namespace Plenum.Simulation.Config;

public sealed class SimulationConfigException : Exception
{
    public SimulationConfigException(string message)
        : base(message)
    {
    }
}
