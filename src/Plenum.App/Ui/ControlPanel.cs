using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Plenum.App.Input;
using Plenum.App.Workflow;
using Plenum.Core.Scene;
using Plenum.Simulation.Backends;
using Plenum.Simulation.Config;
using Raylib_cs;

namespace Plenum.App.Ui;

[Flags]
public enum ControlPanelAction
{
    None = 0,
    PresetChanged = 1,
    ParticlesCommitted = 2,
    ResetSimulation = 4,
    PauseToggled = 8,
    RigTuningChanged = 16,
    ExportRequested = 32,
    BackendChanged = 64,
}

/// <summary>Right-hand control surface: presets, particle count, pause/reset, tuning, and export.</summary>
public sealed class ControlPanel
{
    public const float PanelWidth = 312f;
    public const float PanelMargin = 18f;
    public const float PanelHeight = 700f;

    public static Rectangle GetBounds(int viewportWidth, int viewportHeight)
    {
        float width = MathF.Min(PanelWidth, MathF.Max(260f, viewportWidth - 24f));
        float height = MathF.Min(PanelHeight, MathF.Max(340f, viewportHeight - PanelMargin * 2f));
        float x = MathF.Max(12f, viewportWidth - width - PanelMargin);
        return new Rectangle(x, PanelMargin, width, height);
    }

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        return Raylib.CheckCollisionPointRec(mouse, GetBounds(viewportWidth, viewportHeight));
    }

    public ControlPanelAction Draw(
        ImmediateUi ui,
        AppState state,
        SceneSession session,
        int viewportWidth,
        int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(session);

        Rectangle panel = GetBounds(viewportWidth, viewportHeight);
        Widgets.Panel(panel);

        float x = panel.X + 18f;
        float width = panel.Width - 36f;
        float y = panel.Y + 14f;
        ControlPanelAction actions = ControlPanelAction.None;

        Raylib.DrawText("CONTROLS", (int)x, (int)y, 20, new Color((byte)236, (byte)242, (byte)255, (byte)245));
        y += 30f;

        Widgets.SectionLabel("PRESET", (int)x, (int)y);
        y += 20f;
        IReadOnlyList<SimulationPreset> presets = SimulationPresets.All;
        const float buttonGap = 8f;
        const float presetHeight = 32f;
        float presetWidth = (width - buttonGap) / 2f;
        for (int i = 0; i < presets.Count; i++)
        {
            SimulationPreset preset = presets[i];
            int column = i % 2;
            int row = i / 2;
            var buttonRect = new Rectangle(
                x + column * (presetWidth + buttonGap),
                y + row * (presetHeight + 6f),
                presetWidth,
                presetHeight);
            bool active = string.Equals(state.Preset.Name, preset.Name, StringComparison.OrdinalIgnoreCase);
            if (Widgets.Button(ui, "preset:" + preset.Name, buttonRect, preset.DisplayName, active: active, enabled: true) && !active)
            {
                state.Preset = preset;
                state.SwirlGain = preset.Config.Rig.SwirlGain;
                actions |= ControlPanelAction.PresetChanged;
            }
        }

        y += presetHeight * 2f + 6f;
        DrawClippedText(state.Preset.Description, (int)x, (int)y, (int)width, 13, new Color((byte)148, (byte)170, (byte)204, (byte)230));
        y += 18f + 12f;

        Widgets.SectionLabel("PARTICLES", (int)x, (int)y);
        y += 20f;
        float particleValue = state.ParticleCount;
        string particleText = ((int)MathF.Round(particleValue)).ToString("N0", CultureInfo.InvariantCulture);
        float maxParticleCount = state.ActiveBackend == SimulationBackendStatus.Gpu
            ? SimulationConfig.MaxGpuParticleCount
            : SimulationConfig.MaxParticleCount;
        SliderChange particleChange = Widgets.Slider(
            ui,
            "slider:particles",
            new Rectangle(x, y, width, 44f),
            "Particle count",
            ref particleValue,
            SimulationConfig.MinParticleCount,
            maxParticleCount,
            1000f,
            particleText);
        if ((particleChange & SliderChange.ValueChanged) != 0)
        {
            state.ParticleCount = (int)MathF.Round(particleValue);
        }

        if ((particleChange & SliderChange.Released) != 0)
        {
            actions |= ControlPanelAction.ParticlesCommitted;
        }

        y += 44f + 6f;

        float halfWidth = (width - buttonGap) / 2f;
        const float actionHeight = 32f;
        if (Widgets.Button(
                ui,
                "action:pause",
                new Rectangle(x, y, halfWidth, actionHeight),
                state.Paused ? "Resume" : "Pause",
                active: state.Paused))
        {
            state.Paused = !state.Paused;
            actions |= ControlPanelAction.PauseToggled;
        }

        if (Widgets.Button(
                ui,
                "action:reset",
                new Rectangle(x + halfWidth + buttonGap, y, halfWidth, actionHeight),
                "Reset"))
        {
            actions |= ControlPanelAction.ResetSimulation;
        }

        y += actionHeight + 14f;

        Widgets.SectionLabel("BACKEND", (int)x, (int)y);
        y += 20f;
        float backendWidth = (width - buttonGap * 2f) / 3f;
        DrawBackendButton(ui, state, SimulationBackendKind.Auto, "Auto", x, y, backendWidth, actionHeight, ref actions);
        DrawBackendButton(
            ui,
            state,
            SimulationBackendKind.Gpu,
            "GPU",
            x + backendWidth + buttonGap,
            y,
            backendWidth,
            actionHeight,
            ref actions);
        DrawBackendButton(
            ui,
            state,
            SimulationBackendKind.Cpu,
            "CPU",
            x + (backendWidth + buttonGap) * 2f,
            y,
            backendWidth,
            actionHeight,
            ref actions);
        y += actionHeight + 6f;
        string backendStatus = string.IsNullOrWhiteSpace(state.BackendDetail)
            ? "Active: " + state.ActiveBackend
            : "Active: " + state.ActiveBackend + " - " + state.BackendDetail;
        DrawClippedText(backendStatus, (int)x, (int)y, (int)width, 13, new Color((byte)148, (byte)170, (byte)204, (byte)230));
        y += 18f + 14f;

        Widgets.SectionLabel("TUNING", (int)x, (int)y);
        y += 20f;
        float swirl = state.SwirlGain;
        string swirlText = swirl.ToString("0.00", CultureInfo.InvariantCulture);
        SliderChange swirlChange = Widgets.Slider(
            ui,
            "slider:swirl",
            new Rectangle(x, y, width, 44f),
            "Swirl Gain",
            ref swirl,
            0f,
            10f,
            0.05f,
            swirlText);
        if ((swirlChange & SliderChange.ValueChanged) != 0)
        {
            state.SwirlGain = swirl;
            actions |= ControlPanelAction.RigTuningChanged;
        }

        y += 44f;

        float shake = state.Shake.Sensitivity;
        string shakeText = shake.ToString("0.00", CultureInfo.InvariantCulture) + "x";
        SliderChange shakeChange = Widgets.Slider(
            ui,
            "slider:shake",
            new Rectangle(x, y, width, 44f),
            "Shake / Grip",
            ref shake,
            ShakeSettings.MinSensitivity,
            ShakeSettings.MaxSensitivity,
            0.05f,
            shakeText);
        if ((shakeChange & SliderChange.ValueChanged) != 0)
        {
            state.Shake.Sensitivity = shake;
            actions |= ControlPanelAction.RigTuningChanged;
        }

        y += 44f + 14f;

        IReadOnlyList<SceneNode>? nodes = session.Manifest?.Nodes;
        if (nodes is { Count: > 0 })
        {
            Widgets.SectionLabel("SCENE", (int)x, (int)y);
            y += 20f;
            const int maxSceneLines = 4;
            int shown = 0;
            foreach (SceneNode node in nodes)
            {
                if (shown >= maxSceneLines)
                {
                    break;
                }

                string line = string.IsNullOrWhiteSpace(node.Name)
                    ? NodeBehaviorTypes.Describe(node.Behavior)
                    : node.Name + " - " + NodeBehaviorTypes.Describe(node.Behavior);
                DrawClippedText(line, (int)x, (int)y, (int)width, 13, new Color((byte)168, (byte)188, (byte)218, (byte)230));
                y += 17f;
                shown++;
            }

            y += 12f;
        }

        Widgets.SectionLabel("EXPORT", (int)x, (int)y);
        y += 20f;
        bool canExport = session.IsRawImport && !string.IsNullOrWhiteSpace(session.RawModelPath);
        if (Widgets.Button(
                ui,
                "action:export",
                new Rectangle(x, y, width, 34f),
                "Export .plenum",
                active: false,
                enabled: canExport,
                primary: canExport))
        {
            actions |= ControlPanelAction.ExportRequested;
        }

        y += 34f + 5f;
        string exportNote = canExport
            ? (session.IsLocalAssetSource
                ? "Saves next to source (local_assets, untracked)"
                : "Saves next to the source model")
            : "Available for raw .glb / .obj imports only";
        DrawClippedText(exportNote, (int)x, (int)y, (int)width, 13, new Color((byte)132, (byte)152, (byte)184, (byte)225));

        return actions;
    }

    private static void DrawBackendButton(
        ImmediateUi ui,
        AppState state,
        SimulationBackendKind kind,
        string label,
        float x,
        float y,
        float width,
        float height,
        ref ControlPanelAction actions)
    {
        bool active = state.SimulationBackend == kind;
        if (Widgets.Button(ui, "backend:" + kind, new Rectangle(x, y, width, height), label, active: active) && !active)
        {
            state.SimulationBackend = kind;
            actions |= ControlPanelAction.BackendChanged;
        }
    }

    private static void DrawClippedText(string text, int x, int y, int maxWidth, int fontSize, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (Raylib.MeasureText(text, fontSize) <= maxWidth)
        {
            Raylib.DrawText(text, x, y, fontSize, color);
            return;
        }

        int length = text.Length;
        while (length > 1 && Raylib.MeasureText(text[..length] + "...", fontSize) > maxWidth)
        {
            length--;
        }

        Raylib.DrawText(text[..length] + "...", x, y, fontSize, color);
    }
}
