using System;
using System.Numerics;
using Raylib_cs;

namespace Plenum.App.Ui;

/// <summary>Styled immediate-mode drawing helpers for the dark glass control panel.</summary>
public static class Widgets
{
    public static void Panel(Rectangle bounds)
    {
        Raylib.DrawRectangleRounded(bounds, 0.045f, 12, new Color((byte)12, (byte)17, (byte)28, (byte)228));
        Raylib.DrawRectangleRoundedLinesEx(bounds, 0.045f, 12, 1.25f, new Color((byte)102, (byte)130, (byte)174, (byte)170));
    }

    public static void SectionLabel(string text, int x, int y)
    {
        Raylib.DrawText(text, x, y, 13, new Color((byte)132, (byte)152, (byte)184, (byte)235));
    }

    public static bool Button(
        ImmediateUi ui,
        string id,
        Rectangle bounds,
        string label,
        bool active = false,
        bool enabled = true,
        bool primary = false,
        int fontSize = 15)
    {
        ArgumentNullException.ThrowIfNull(ui);
        int hashed = ImmediateUi.Id(id);
        bool clicked = ui.Button(hashed, bounds, enabled);
        bool hovered = enabled && ui.IsHovered(bounds);
        bool held = ui.IsButtonDown(hashed);

        Color fill;
        Color border;
        Color text;
        if (!enabled)
        {
            fill = new Color((byte)18, (byte)23, (byte)34, (byte)190);
            border = new Color((byte)56, (byte)67, (byte)86, (byte)140);
            text = new Color((byte)104, (byte)116, (byte)138, (byte)200);
        }
        else if (active)
        {
            fill = held
                ? new Color((byte)38, (byte)68, (byte)112, (byte)248)
                : new Color((byte)48, (byte)82, (byte)132, (byte)245);
            border = new Color((byte)172, (byte)206, (byte)255, (byte)235);
            text = new Color((byte)244, (byte)248, (byte)255, (byte)250);
        }
        else if (primary)
        {
            fill = hovered
                ? new Color((byte)54, (byte)98, (byte)150, (byte)248)
                : new Color((byte)38, (byte)76, (byte)122, (byte)242);
            border = hovered
                ? new Color((byte)192, (byte)220, (byte)255, (byte)240)
                : new Color((byte)128, (byte)170, (byte)228, (byte)220);
            text = new Color((byte)238, (byte)246, (byte)255, (byte)248);
        }
        else if (held)
        {
            fill = new Color((byte)34, (byte)48, (byte)70, (byte)245);
            border = new Color((byte)140, (byte)170, (byte)214, (byte)215);
            text = new Color((byte)238, (byte)244, (byte)255, (byte)250);
        }
        else if (hovered)
        {
            fill = new Color((byte)28, (byte)40, (byte)62, (byte)242);
            border = new Color((byte)138, (byte)166, (byte)208, (byte)205);
            text = new Color((byte)232, (byte)240, (byte)252, (byte)248);
        }
        else
        {
            fill = new Color((byte)20, (byte)28, (byte)44, (byte)235);
            border = new Color((byte)82, (byte)104, (byte)142, (byte)175);
            text = new Color((byte)214, (byte)224, (byte)242, (byte)238);
        }

        Raylib.DrawRectangleRounded(bounds, 0.35f, 8, fill);
        Raylib.DrawRectangleRoundedLinesEx(bounds, 0.35f, 8, hovered || active ? 1.5f : 1f, border);

        int textWidth = Raylib.MeasureText(label, fontSize);
        Raylib.DrawText(
            label,
            (int)(bounds.X + (bounds.Width - textWidth) / 2f),
            (int)(bounds.Y + (bounds.Height - fontSize) / 2f),
            fontSize,
            text);
        return clicked;
    }

    public static SliderChange Slider(
        ImmediateUi ui,
        string id,
        Rectangle bounds,
        string label,
        ref float value,
        float min,
        float max,
        float step,
        string valueText,
        bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(ui);
        int hashed = ImmediateUi.Id(id);
        var track = new Rectangle(bounds.X, bounds.Y + 22f, bounds.Width, 20f);
        SliderChange change = ui.UpdateSlider(hashed, track, min, max, step, enabled, ref value);
        bool active = ui.IsSliderActive(hashed);
        bool hovered = enabled && ui.IsHovered(track);

        Color labelColor = enabled
            ? new Color((byte)205, (byte)216, (byte)236, (byte)238)
            : new Color((byte)104, (byte)116, (byte)138, (byte)190);
        Color valueColor = enabled
            ? new Color((byte)168, (byte)204, (byte)255, (byte)245)
            : new Color((byte)104, (byte)116, (byte)138, (byte)190);

        Raylib.DrawText(label, (int)bounds.X, (int)bounds.Y, 15, labelColor);
        int valueWidth = Raylib.MeasureText(valueText, 15);
        Raylib.DrawText(valueText, (int)(bounds.X + bounds.Width - valueWidth), (int)bounds.Y, 15, valueColor);

        float centerY = bounds.Y + 32f;
        const float trackHeight = 6f;
        var trackRect = new Rectangle(bounds.X, centerY - trackHeight / 2f, bounds.Width, trackHeight);
        Raylib.DrawRectangleRounded(trackRect, 1f, 8, new Color((byte)38, (byte)50, (byte)72, (byte)235));

        float t = max > min ? Math.Clamp((value - min) / (max - min), 0f, 1f) : 0f;
        float fillWidth = bounds.Width * t;
        if (fillWidth > 0.5f)
        {
            var fillRect = new Rectangle(bounds.X, trackRect.Y, fillWidth, trackHeight);
            Color fillColor = enabled
                ? new Color((byte)116, (byte)170, (byte)242, (byte)240)
                : new Color((byte)72, (byte)86, (byte)110, (byte)200);
            Raylib.DrawRectangleRounded(fillRect, 1f, 8, fillColor);
        }

        float knobX = bounds.X + fillWidth;
        float knobRadius = active ? 8f : (hovered ? 7.25f : 6.25f);
        Color knobColor = enabled
            ? new Color((byte)242, (byte)247, (byte)255, (byte)250)
            : new Color((byte)122, (byte)134, (byte)156, (byte)220);
        Raylib.DrawCircleV(new Vector2(knobX, centerY), knobRadius + 2.25f, new Color((byte)16, (byte)24, (byte)38, (byte)235));
        Raylib.DrawCircleV(new Vector2(knobX, centerY), knobRadius, knobColor);

        return change;
    }
}
