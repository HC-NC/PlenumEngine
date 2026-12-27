using System;
using Plenum.Render.Compute;
using Plenum.Simulation.Backends;

namespace Plenum.App.Workflow;

public readonly record struct ResolvedSimulationBackend(
    IParticleBackend Backend,
    SimulationBackendStatus Status,
    string? Notice);

/// <summary>
/// Chooses a particle backend from the user's preference and the probed OpenGL capabilities.
/// The compute backend is not wired up yet, so a GPU-capable context still falls back to CPU with
/// an explicit notice until the compute shader lands.
/// </summary>
public sealed class SimulationBackendFactory
{
    private readonly GpuCapabilities _capabilities;

    public SimulationBackendFactory(GpuCapabilities capabilities)
    {
        _capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));
    }

    public GpuCapabilities Capabilities => _capabilities;

    public ResolvedSimulationBackend Resolve(SimulationBackendKind requested)
    {
        SimulationBackendChoice choice = SimulationBackendSelector.Select(
            requested,
            _capabilities.ComputeShaderSupported,
            _capabilities.UnavailableReason);

        if (choice.Status == SimulationBackendStatus.Gpu)
        {
            string? notice = requested == SimulationBackendKind.Gpu
                ? "GPU compute backend is not available in this build; using CPU."
                : null;
            return new ResolvedSimulationBackend(new CpuParticleBackend(), SimulationBackendStatus.Cpu, notice);
        }

        return new ResolvedSimulationBackend(new CpuParticleBackend(), SimulationBackendStatus.Cpu, choice.FallbackReason);
    }
}
