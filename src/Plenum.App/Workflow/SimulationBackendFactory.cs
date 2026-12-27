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
/// When Transform Feedback is supported, the GPU backend is constructed directly and any shader
/// or context failure falls back to CPU with a notice.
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
            _capabilities.TransformFeedbackSupported,
            _capabilities.UnavailableReason);

        if (choice.Status == SimulationBackendStatus.Gpu)
        {
            try
            {
                return new ResolvedSimulationBackend(new GpuParticleBackend(), SimulationBackendStatus.Gpu, null);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return new ResolvedSimulationBackend(
                    new CpuParticleBackend(),
                    SimulationBackendStatus.Cpu,
                    $"GPU backend failed ({ex.Message}); using CPU.");
            }
        }

        return new ResolvedSimulationBackend(new CpuParticleBackend(), SimulationBackendStatus.Cpu, choice.FallbackReason);
    }
}
