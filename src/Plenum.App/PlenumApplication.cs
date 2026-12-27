using System;
using System.Numerics;
using Plenum.App.Input;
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

/// <summary>Main Raylib window loop: input, fixed-step simulation, rendering, and overlays.</summary>
public sealed class PlenumApplication
{
    public const int InitialWidth = 1600;
    public const int InitialHeight = 900;

    private readonly AppState _state = new();
    private readonly DragController _drag = new();
    private readonly RenderSettings _renderSettings = new();

    private OrbitCamera _camera = null!;
    private SceneRenderer _renderer = null!;
    private SceneSession _session = null!;
    private ParticleSimulation _simulation = null!;

    public void Run(string[] args)
    {
        _ = args;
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

            while (!Raylib.WindowShouldClose())
            {
                UpdateFrame();
                RenderFrame();
            }
        }
        finally
        {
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

        SimulationConfig config = BuildConfig();
        _simulation = new ParticleSimulation(session.Vessel, config);
        _renderer.SetVessel(session.Vessel);
        _renderer.SetScene(session.RenderScene);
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

    private void UpdateFrame()
    {
        int width = Raylib.GetScreenWidth();
        int height = Raylib.GetScreenHeight();
        _camera.UpdateAspect((float)width / Math.Max(1, height));

        Vector2 mouse = Raylib.GetMousePosition();
        Vector2 mouseDelta = Raylib.GetMouseDelta();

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
            float frameDt = Raylib.GetFrameTime();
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

        string hint = "LMB drag: shake & swirl   RMB drag: orbit   Wheel: zoom   R: reset view   Space: pause   Backspace: reset particles";
        Raylib.DrawText(hint, margin, height - margin - 16, 16, new Color(150, 165, 190, 190));

        if (_state.Paused)
        {
            const string paused = "PAUSED";
            int textWidth = Raylib.MeasureText(paused, 26);
            Raylib.DrawText(paused, (width - textWidth) / 2, margin + 8, 26, new Color(255, 220, 150, 235));
        }
    }
}
