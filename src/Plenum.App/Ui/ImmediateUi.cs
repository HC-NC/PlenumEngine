using System;
using System.Numerics;
using Raylib_cs;

namespace Plenum.App.Ui;

[Flags]
public enum SliderChange
{
    None = 0,
    ValueChanged = 1,
    Released = 2,
}

/// <summary>
/// Minimal immediate-mode input state shared by the control panel widgets. Widgets are identified
/// by stable string ids so active sliders and pressed buttons survive frame-to-frame redraws.
/// </summary>
public sealed class ImmediateUi
{
    private int _activeSliderId;
    private int _pressedButtonId;
    private bool _leftPressed;
    private bool _leftDown;
    private bool _leftReleased;

    public Vector2 Mouse { get; private set; }

    public bool LeftDown => _leftDown;

    public bool IsInteracting => _activeSliderId != 0 || _pressedButtonId != 0;

    public void BeginFrame()
    {
        Mouse = Raylib.GetMousePosition();
        _leftPressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
        _leftDown = Raylib.IsMouseButtonDown(MouseButton.Left);
        _leftReleased = Raylib.IsMouseButtonReleased(MouseButton.Left);
    }

    public void CancelInteractions()
    {
        _activeSliderId = 0;
        _pressedButtonId = 0;
    }

    public static int Id(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char c in value)
            {
                hash ^= c;
                hash *= 16777619u;
            }

            return (int)hash;
        }
    }

    public bool IsHovered(Rectangle bounds) => Raylib.CheckCollisionPointRec(Mouse, bounds);

    public bool Button(int id, Rectangle bounds, bool enabled)
    {
        bool hovered = enabled && IsHovered(bounds);
        if (_leftPressed && hovered)
        {
            _pressedButtonId = id;
        }

        bool clicked = false;
        if (_leftReleased && _pressedButtonId == id)
        {
            clicked = enabled && IsHovered(bounds);
            _pressedButtonId = 0;
        }

        return clicked;
    }

    public bool IsButtonDown(int id) => _pressedButtonId == id && _leftDown;

    public bool IsSliderActive(int id) => _activeSliderId == id;

    public SliderChange UpdateSlider(
        int id,
        Rectangle trackBounds,
        float min,
        float max,
        float step,
        bool enabled,
        ref float value)
    {
        bool hovered = enabled && IsHovered(trackBounds);
        if (_leftPressed && hovered)
        {
            _activeSliderId = id;
        }

        SliderChange change = SliderChange.None;
        bool wasActive = _activeSliderId == id;
        bool active = wasActive && (_leftDown || _leftReleased);
        if (active)
        {
            float t = trackBounds.Width > 1e-4f
                ? Math.Clamp((Mouse.X - trackBounds.X) / trackBounds.Width, 0f, 1f)
                : 0f;
            float raw = min + t * (max - min);
            float snapped = step > 0f ? min + MathF.Round((raw - min) / step) * step : raw;
            float clamped = Math.Clamp(snapped, min, max);
            if (MathF.Abs(clamped - value) > 1e-5f)
            {
                value = clamped;
                change |= SliderChange.ValueChanged;
            }

            if (_leftReleased)
            {
                _activeSliderId = 0;
                change |= SliderChange.Released;
            }
        }
        else if (wasActive && !_leftDown)
        {
            _activeSliderId = 0;
            if (_leftReleased)
            {
                change |= SliderChange.Released;
            }
        }

        return change;
    }
}
