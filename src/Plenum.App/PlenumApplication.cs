using System;
using System.Numerics;
using Plenum.App.Input;
using Plenum.App.Ui;
using Plenum.App.Workflow;
using Plenum.Core.Vessel;
using Plenum.Render;
using Plenum.Render.Camera;
using Plenum.Render.Scene;
using Plenum.Simulation;
using Plenum.Simulation.Config;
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

    private OrbitCamera _camera = null!;
    private SceneRenderer _renderer = null!;
    private SceneSession _session = null!;
    private ParticleSimulation _simulation = null!;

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
        _session?.Dispose();
        _session = session;
        _state.Vessel = session.Vessel;
        _state.Preset = session.Preset;
        _state.ParticleCount = session.BaseConfig.ParticleCount;
        _state.SwirlGain = session.BaseConfig.Rig.SwirlGain;

        _simulation = new ParticleSimulation(session.Vessel, BuildConfig());
        _renderer.SetVessel(session.Vessel);
        _renderer.SetScene(session.RenderScene);
        _drag.Cancel();
        Raylib.SetWindowTitle($"Plenum - {session.DisplayName}");
    }

    private SimulationConfig BuildConfig()
    {
        RigConfig rig = _session.BaseConfig.Rig with { SwirlGain = _state.SwirlGain };
        rig = _state.Shake.Apply(rig);
        return _session.BaseConfig with
        {
            ParticleCount = _state.ParticleCount,
            Rig = rig,
        };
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

        bool rightDown = Raylib.IsMouseButtonDown(MouseButton.Right);
        var cameraInput = new CameraInput(
            rightDown ? mouseDelta : Vector2.Zero,
            Raylib.GetMouseWheelMove(),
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

        RigInput rigInput = _drag.Update(
            _camera,
            new Vector2(width, height),
            mouse,
            mouseDelta,
            Raylib.IsMouseButtonPressed(MouseButton.Left),
            Raylib.IsMouseButtonDown(MouseButton.Left),
            pointerCapturedByUi: false,
            _simulation.Rig.Pose,
            _simulation.Vessel.Radius);

        if (!_state.Paused)
        {
            _simulation.Advance(rigInput, frameDt);
        }
    }

    private void RenderFrame()
    {
        int width = Raylib.GetScreenWidth();
        int height = Raylib.GetScreenHeight();

        Raylib.BeginDrawing();
        Raylib.ClearBackground(new Color(6, 8, 13, 255));
        _renderer.Draw(_camera, _simulation.Snapshot, width, height);
        DrawHud(width, height);
        if (_vesselChooser.IsOpen)
        {
            _vesselChooser.Draw(width, height);
        }

        _toasts.Draw(width, height);
        Raylib.EndDrawing();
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

        string hint = "LMB: shake & swirl   RMB: orbit   Wheel: zoom   R: reset view   Space: pause   Backspace: reset   Drop: .glb / .obj / .plenum";
        Raylib.DrawText(hint, margin, height - margin - 16, 16, new Color(150, 165, 190, 190));

        if (_state.Paused)
        {
            const string paused = "PAUSED";
            int textWidth = Raylib.MeasureText(paused, 26);
            Raylib.DrawText(paused, (width - textWidth) / 2, margin + 8, 26, new Color(255, 220, 150, 235));
        }
    }
}
