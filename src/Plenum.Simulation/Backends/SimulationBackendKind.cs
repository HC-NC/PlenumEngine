namespace Plenum.Simulation.Backends;

/// <summary>User-selectable simulation backend preference.</summary>
public enum SimulationBackendKind
{
    Auto,
    Gpu,
    Cpu,
}

/// <summary>Backend actually running the particle solver.</summary>
public enum SimulationBackendStatus
{
    Cpu,
    Gpu,
}
