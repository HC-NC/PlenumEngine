using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Plenum.App.Export;
using Plenum.App.Input;
using Plenum.App.Ui;
using Plenum.App.Workflow;
using Plenum.Core.Geometry;
using Plenum.Core.Vessel;
using Plenum.Render;
using Plenum.Render.Camera;
using Plenum.Render.Compute;
using Plenum.Render.Scene;
using Plenum.Simulation;
using Plenum.Simulation.Backends;
using Plenum.Simulation.Config;
using Plenum.Simulation.Particles;
using Plenum.Simulation.Vessel;
using Raylib_cs;

namespace Plenum.App;

/// <summary>Main Raylib window loop: input, fixed-step simulation, rendering, imports, and overlays.</summary>
public sealed class PlenumApplication
{
    public const int InitialWidth = 1600;
    public const int InitialHeight = 900;

    private readonly AppState _state = new();
    private readonly DragController _drag = new();
    private readonly RenderSettings _renderSettings = new();
    private readonly ImportWorkflow _import = new();
    private readonly ToastHost _toasts = new();
    private readonly VesselChooserDialog _vesselChooser = new();
    private readonly ImmediateUi _ui = new();
    private readonly ControlPanel _controlPanel = new();
    private readonly PerformanceMetrics _performance = new();
    private readonly LoadingOverlay _loadingOverlay = new();

    private OrbitCamera _camera = null!;
    private SceneRenderer _renderer = null!;
    private SceneSession _session = null!;
    private ParticleSimulation _simulation = null!;
    private SimulationConfig _baseConfig = null!;
    private bool _exportRequested;
    private Task<SignedDistanceField?>? _fieldBuildTask;
    private BuildProgress? _fieldProgress;
    private IReadOnlyList<CollisionMesh>? _fieldBuildMeshes;
    private GpuCapabilities _gpuCapabilities = null!;
    private SimulationBackendFactory _backendFactory = null!;
    private IReadOnlyList<CollisionMesh>? _collisionMeshes;
    private SignedDistanceField? _collisionField;

    public void Run(string[] args)
    {
        Raylib.SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.Msaa4xHint | ConfigFlags.VSyncHint);
        Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
        Raylib.InitWindow(InitialWidth, InitialHeight, "Plenum");
        if (!Raylib.IsWindowReady())
        {
            throw new InvalidOperationException("Raylib could not create a window with an OpenGL 3.3 context.");
        }

        Raylib.SetWindowMinSize(960, 540);

        try
        {
            _gpuCapabilities = GpuCapabilities.Probe();
            _backendFactory = new SimulationBackendFactory(_gpuCapabilities);
            if (args.Length > 0 && string.Equals(args[0], "--verify-backend", StringComparison.OrdinalIgnoreCase))
            {
                BackendVerification.Run(_backendFactory);
                return;
            }

            _camera = new OrbitCamera((float)Raylib.GetScreenWidth() / Math.Max(1, Raylib.GetScreenHeight()));
            _renderer = new SceneRenderer(_renderSettings);
            StartSession(SceneSession.CreateDefault(_state.Vessel, _state.Preset, _state.ParticleCount));

            if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
            {
                HandleImportPath(args[0]);
            }

            while (!Raylib.WindowShouldClose())
            {
                UpdateFrame();
                RenderFrame();
            }
        }
        finally
        {
            _vesselChooser.Pending?.Dispose();
            _simulation?.Dispose();
            _renderer?.Dispose();
            _session?.Dispose();
            if (Raylib.IsWindowReady())
            {
                Raylib.CloseWindow();
            }
        }
    }

    private void StartSession(SceneSession session)
    {
        CancelCollisionBuild();
        _simulation?.Dispose();
        _collisionMeshes = null;
        _collisionField = null;
        _session?.Dispose();
        _session = session;
        _baseConfig = session.BaseConfig;
        _state.Vessel = session.Vessel;
        _state.Preset = session.Preset;
        _state.ParticleCount = session.BaseConfig.ParticleCount;
        _state.SwirlGain = session.BaseConfig.Rig.SwirlGain;

        _simulation = CreateSimulation();
        _renderer.SetVessel(session.Vessel);
        _renderer.SetScene(session.RenderScene);
        _drag.Cancel();
        _ui.CancelInteractions();
        Raylib.SetWindowTitle($"Plenum - {session.DisplayName}");
        BeginCollisionBuild(session);
    }

    private ParticleSimulation CreateSimulation()
    {
        ResolvedSimulationBackend resolved = _backendFactory.Resolve(_state.SimulationBackend);
        _state.ActiveBackend = resolved.Status;
        _state.BackendDetail = _backendFactory.Capabilities.Summary;
        if (resolved.Notice is not null)
        {
            _toasts.Show(resolved.Notice, ToastKind.Warning, 5f);
        }

        var simulation = new ParticleSimulation(_session.Vessel, BuildConfig(), null, resolved.Backend);
        if (_collisionMeshes is not null)
        {
            simulation.SetCollisionField(_collisionMeshes, _collisionField);
        }

        return simulation;
    }

    private void SwitchBackend()
    {
        ParticleSimulation previous = _simulation;
        int previousCount = previous.Field.Count;
        previous.SyncToField();
        ParticleSimulation next = CreateSimulation();
        CopyParticleState(previous.Field, next.Field);
        _state.ParticleCount = next.Field.Count;
        _simulation = next;
        previous.Dispose();
        _drag.Cancel();
        string clampNote = next.Field.Count < previousCount
            ? $" (clamped to {next.Field.Count:N0} particles)"
            : "";
        _toasts.Show($"Backend: {_state.ActiveBackend} ({_state.BackendDetail}){clampNote}.", ToastKind.Info, 3f);
    }

    private static void CopyParticleState(ParticleField source, ParticleField target)
    {
        int length = Math.Min(source.Capacity, target.Capacity);
        Array.Copy(source.X, target.X, length);
        Array.Copy(source.Y, target.Y, length);
        Array.Copy(source.Z, target.Z, length);
        Array.Copy(source.Vx, target.Vx, length);
        Array.Copy(source.Vy, target.Vy, length);
        Array.Copy(source.Vz, target.Vz, length);
        Array.Copy(source.Size, target.Size, length);
        Array.Copy(source.Phase, target.Phase, length);
        Array.Copy(source.TintR, target.TintR, length);
        Array.Copy(source.TintG, target.TintG, length);
        Array.Copy(source.TintB, target.TintB, length);
    }

    private void BeginCollisionBuild(SceneSession session)
    {
        CancelCollisionBuild();
        IReadOnlyList<CollisionMesh> meshes = session.RenderScene?.BuildCollisionMeshes() ?? Array.Empty<CollisionMesh>();
        if (meshes.Count == 0)
        {
            _simulation.SetCollisionScene(null);
            return;
        }

        var progress = new BuildProgress();
        _fieldProgress = progress;
        _fieldBuildMeshes = meshes;
        _loadingOverlay.Begin("Building collision field...");
        _fieldBuildTask = Task.Run(() => SignedDistanceField.Create(meshes, progress));
    }

    private void CancelCollisionBuild()
    {
        _fieldBuildTask = null;
        _fieldProgress = null;
        _fieldBuildMeshes = null;
        _loadingOverlay.End();
    }

    /// <summary>Advances the background SDF build and returns true while the modal overlay is active.</summary>
    private bool PollCollisionBuild(float frameDt)
    {
        if (_fieldBuildTask is null)
        {
            return false;
        }

        if (!_fieldBuildTask.IsCompleted)
        {
            _loadingOverlay.Update(frameDt);
            return true;
        }

        Task<SignedDistanceField?> task = _fieldBuildTask;
        IReadOnlyList<CollisionMesh> meshes = _fieldBuildMeshes!;
        _fieldBuildTask = null;
        _fieldProgress = null;
        _fieldBuildMeshes = null;
        _loadingOverlay.End();

        try
        {
            SignedDistanceField? field = task.GetAwaiter().GetResult();
            ApplyCollisionField(meshes, field, null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            ApplyCollisionField(meshes, null, $"Collision field failed: {ex.Message}");
        }

        return false;
    }

    private void ApplyCollisionField(IReadOnlyList<CollisionMesh> meshes, SignedDistanceField? field, string? failureMessage)
    {
        _collisionMeshes = meshes;
        _collisionField = field;
        if (field is null)
        {
            string message = failureMessage ?? "Collision field unavailable";
            if (_simulation.BackendStatus == SimulationBackendStatus.Gpu)
            {
                _state.SimulationBackend = SimulationBackendKind.Cpu;
                _toasts.Show($"{message}; switching to CPU backend.", ToastKind.Warning, 5f);
                SwitchBackend();
                return;
            }

            _simulation.SetCollisionField(meshes, null);
            _toasts.Show($"{message}; using exact mesh fallback.", ToastKind.Warning, 4f);
            return;
        }

        _simulation.SetCollisionField(meshes, field);
    }

    private SimulationConfig BuildConfig()
    {
        SimulationConfig config = _baseConfig with
        {
            ParticleCount = _state.ParticleCount,
            ParticleCountLimit = _state.ActiveBackend == SimulationBackendStatus.Gpu
                ? SimulationConfig.MaxGpuParticleCount
                : SimulationConfig.MaxParticleCount,
            Rig = BuildRigConfig(),
        };
        return config.Clamp();
    }

    private RigConfig BuildRigConfig()
    {
        RigConfig rig = _baseConfig.Rig with { SwirlGain = _state.SwirlGain };
        return _state.Shake.Apply(rig).Clamp();
    }

    private void ResetSimulation()
    {
        _simulation.Reset(BuildConfig());
        _drag.Cancel();
    }

    private bool HandleImportPath(string path)
    {
        ImportResult result = _import.BeginImport(path);
        return ApplyImportResult(result);
    }

    private bool ApplyImportResult(ImportResult result)
    {
        foreach (ImportNotice notice in result.Notices)
        {
            _toasts.Show(notice.Message, notice.IsWarning ? ToastKind.Warning : ToastKind.Info);
        }

        switch (result.Kind)
        {
            case ImportOutcomeKind.Opened:
                StartSession(result.Session!);
                return true;
            case ImportOutcomeKind.NeedsVesselChoice:
                if (_vesselChooser.IsOpen)
                {
                    result.PendingRaw?.Dispose();
                    _toasts.Show("Finish choosing a vessel for the current model first.", ToastKind.Warning);
                }
                else
                {
                    _ui.CancelInteractions();
                    _vesselChooser.Open(result.PendingRaw!);
                }

                return true;
            case ImportOutcomeKind.Failed:
                _toasts.Show(result.ErrorMessage ?? "Import failed.", ToastKind.Error, 6f);
                return false;
            default:
                return false;
        }
    }

    private void ConfirmRawImport(VesselType vesselType)
    {
        PendingRawImport? pending = _vesselChooser.Pending;
        if (pending is null)
        {
            return;
        }

        ImportResult result = _import.CompleteRawImport(pending, vesselType, _state.Preset, _state.ParticleCount);
        pending.Dispose();
        _vesselChooser.Close();
        ApplyImportResult(result);
    }

    private void CancelRawImport()
    {
        _vesselChooser.Pending?.Dispose();
        _vesselChooser.Close();
        _toasts.Show("Raw import cancelled.", ToastKind.Info, 2.5f);
    }

    private void UpdateFrame()
    {
        int width = Raylib.GetScreenWidth();
        int height = Raylib.GetScreenHeight();
        float frameDt = Raylib.GetFrameTime();
        _toasts.Update(frameDt);

        if (PollCollisionBuild(frameDt))
        {
            return;
        }

        if (_exportRequested)
        {
            _exportRequested = false;
            ExportCurrentSession();
        }

        Vector2 mouse = Raylib.GetMousePosition();
        Vector2 mouseDelta = Raylib.GetMouseDelta();

        if (_vesselChooser.IsOpen)
        {
            _drag.Cancel();
            VesselChooserAction action = _vesselChooser.Update(
                width,
                height,
                mouse,
                Raylib.IsMouseButtonPressed(MouseButton.Left),
                Raylib.IsKeyPressed(KeyboardKey.Escape),
                Raylib.IsKeyPressed(KeyboardKey.One),
                Raylib.IsKeyPressed(KeyboardKey.Two));
            switch (action)
            {
                case VesselChooserAction.ChooseSphere:
                    ConfirmRawImport(VesselType.Sphere);
                    break;
                case VesselChooserAction.ChooseDomeWithBase:
                    ConfirmRawImport(VesselType.DomeWithBase);
                    break;
                case VesselChooserAction.Cancel:
                    CancelRawImport();
                    break;
            }

            return;
        }

        if (Raylib.IsFileDropped())
        {
            string[] files = Raylib.GetDroppedFiles();
            if (files.Length > 0)
            {
                if (files.Length > 1)
                {
                    _toasts.Show("Multiple files dropped; using the first.", ToastKind.Info, 2.5f);
                }

                if (HandleImportPath(files[0]))
                {
                    return;
                }
            }
        }

        _camera.UpdateAspect((float)width / Math.Max(1, height));

        bool pointerOverUi = ControlPanel.Contains(mouse, width, height) || _ui.IsInteracting;
        bool rightDown = Raylib.IsMouseButtonDown(MouseButton.Right) && !pointerOverUi;
        float wheel = pointerOverUi ? 0f : Raylib.GetMouseWheelMove();
        var cameraInput = new CameraInput(
            rightDown ? mouseDelta : Vector2.Zero,
            wheel,
            Raylib.IsKeyPressed(KeyboardKey.R));
        _camera.Apply(cameraInput);

        if (Raylib.IsKeyPressed(KeyboardKey.Space))
        {
            _state.Paused = !_state.Paused;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Backspace))
        {
            ResetSimulation();
        }

        if (Raylib.IsKeyPressed(KeyboardKey.F3))
        {
            _state.ShowPerformanceHud = !_state.ShowPerformanceHud;
        }

        RigInput rigInput = _drag.Update(
            _camera,
            new Vector2(width, height),
            mouse,
            mouseDelta,
            Raylib.IsMouseButtonPressed(MouseButton.Left),
            Raylib.IsMouseButtonDown(MouseButton.Left),
            pointerCapturedByUi: pointerOverUi,
            _simulation.Rig.Pose,
            _simulation.Vessel.Radius);

        if (!_state.Paused)
        {
            _simulation.Advance(rigInput, frameDt);
        }

        _performance.Update(frameDt, _simulation.LastStepMilliseconds);
    }

    private void RenderFrame()
    {
        int width = Raylib.GetScreenWidth();
        int height = Raylib.GetScreenHeight();

        Raylib.BeginDrawing();
        Raylib.ClearBackground(new Color(6, 8, 13, 255));
        _renderer.Draw(_camera, _simulation.Snapshot, width, height);
        DrawHud(width, height);
        _ui.BeginFrame();
        if (_loadingOverlay.IsActive)
        {
            _loadingOverlay.Draw(width, height, _fieldProgress?.Value ?? 0f);
            Raylib.EndDrawing();
            return;
        }

        if (_vesselChooser.IsOpen)
        {
            _vesselChooser.Draw(width, height);
        }
        else
        {
            ControlPanelAction actions = _controlPanel.Draw(_ui, _state, _session, width, height);
            HandleControlPanelActions(actions);
        }

        _toasts.Draw(width, height);
        Raylib.EndDrawing();
    }

    private void HandleControlPanelActions(ControlPanelAction actions)
    {
        if ((actions & ControlPanelAction.PresetChanged) != 0)
        {
            _baseConfig = _state.Preset.Config;
            _state.SwirlGain = _state.Preset.Config.Rig.SwirlGain;
            ResetSimulation();
            _toasts.Show($"Preset: {_state.Preset.DisplayName}.", ToastKind.Info, 2.5f);
        }

        if ((actions & ControlPanelAction.ParticlesCommitted) != 0)
        {
            ResetSimulation();
            _toasts.Show($"{_state.ParticleCount:N0} particles.", ToastKind.Info, 2.5f);
        }

        if ((actions & ControlPanelAction.ResetSimulation) != 0)
        {
            ResetSimulation();
        }

        if ((actions & ControlPanelAction.RigTuningChanged) != 0)
        {
            _simulation.UpdateRig(BuildRigConfig());
        }

        if ((actions & ControlPanelAction.BackendChanged) != 0)
        {
            SwitchBackend();
        }

        if ((actions & ControlPanelAction.ExportRequested) != 0)
        {
            _exportRequested = true;
        }
    }

    private void ExportCurrentSession()
    {
        try
        {
            _simulation.SyncToField();
            string path = PackageExporter.ExportRawImport(_session, _state.Preset, _state.ParticleCount, _state.SwirlGain);
            _toasts.Show($"Exported '{Path.GetFileName(path)}'.", ToastKind.Info, 6f);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _toasts.Show($"Export failed: {ex.Message}", ToastKind.Error, 6f);
        }
    }

    private void DrawHud(int width, int height)
    {
        const int margin = 22;
        Raylib.DrawText("PLENUM", margin, margin, 28, new Color(235, 240, 255, 230));
        Raylib.DrawText(
            $"{_session.DisplayName}  |  {_state.Preset.DisplayName}  |  {_simulation.Field.Count:N0} particles",
            margin,
            margin + 36,
            18,
            new Color(180, 196, 220, 220));

        string hint = "LMB: shake & swirl   RMB: orbit   Wheel: zoom   R: reset view   Space: pause   Backspace: reset   F3: perf HUD   Drop: .glb / .obj / .plenum";
        Raylib.DrawText(hint, margin, height - margin - 16, 16, new Color(150, 165, 190, 190));

        if (_state.ShowPerformanceHud)
        {
            PerformanceHud.Draw(
                margin,
                margin + 64,
                Raylib.GetFPS(),
                Raylib.GetFrameTime() * 1000f,
                _simulation.LastStepMilliseconds,
                _simulation.LastSubsteps,
                _simulation.Field.Count,
                $"{_state.ActiveBackend} {_state.BackendDetail}",
                _performance);
        }

        if (_state.Paused)
        {
            const string paused = "PAUSED";
            int textWidth = Raylib.MeasureText(paused, 26);
            Raylib.DrawText(paused, (width - textWidth) / 2, margin + 8, 26, new Color(255, 220, 150, 235));
        }
    }
}
