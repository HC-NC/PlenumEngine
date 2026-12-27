namespace Plenum.Simulation.Backends;

/// <summary>Result of resolving a requested backend preference against GPU availability.</summary>
public readonly record struct SimulationBackendChoice(SimulationBackendStatus Status, string? FallbackReason);

/// <summary>Headless backend selection rules shared by the app and tests.</summary>
public static class SimulationBackendSelector
{
    /// <summary>
    /// Picks the backend for a preference. <c>Auto</c> falls back silently to CPU when the GPU
    /// backend is unsupported; an explicit <c>Gpu</c> request reports why it fell back.
    /// </summary>
    public static SimulationBackendChoice Select(
        SimulationBackendKind requested,
        bool gpuSupported,
        string? gpuUnavailableReason = null)
    {
        if (requested == SimulationBackendKind.Cpu)
        {
            return new SimulationBackendChoice(SimulationBackendStatus.Cpu, null);
        }

        if (gpuSupported)
        {
            return new SimulationBackendChoice(SimulationBackendStatus.Gpu, null);
        }

        if (requested == SimulationBackendKind.Gpu)
        {
            string reason = string.IsNullOrWhiteSpace(gpuUnavailableReason)
                ? "Transform Feedback is not supported by this OpenGL context"
                : gpuUnavailableReason;
            return new SimulationBackendChoice(
                SimulationBackendStatus.Cpu,
                $"GPU unavailable: {reason}. Using CPU.");
        }

        return new SimulationBackendChoice(SimulationBackendStatus.Cpu, null);
    }
}
