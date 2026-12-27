using System;
using System.Globalization;
using System.Numerics;
using System.Threading;
using Raylib_cs;

namespace Plenum.App.Ui;

/// <summary>Thread-safe progress sink polled by the UI thread while a background build runs.</summary>
public sealed class BuildProgress : IProgress<float>
{
    private float _value;

    public float Value => Volatile.Read(ref _value);

    public void Report(float value) => Volatile.Write(ref _value, Math.Clamp(value, 0f, 100f));
}

/// <summary>Modal overlay shown while a blocking scene asset (such as the collision SDF) is built.</summary>
public sealed class LoadingOverlay
{
    private const float PanelWidth = 420f;
    private const float PanelHeight = 150f;

    private float _elapsed;

    public bool IsActive { get; private set; }

    public string Status { get; private set; } = "";

    public void Begin(string status)
    {
        Status = status ?? "";
        _elapsed = 0f;
        IsActive = true;
    }

    public void End()
    {
        IsActive = false;
    }

    public void Update(float frameDeltaSeconds)
    {
        if (!IsActive)
        {
            return;
        }

        _elapsed += MathF.Max(0f, frameDeltaSeconds);
    }

    public void Draw(int viewportWidth, int viewportHeight, float progressPercent)
    {
        if (!IsActive || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        float progress = Math.Clamp(progressPercent / 100f, 0f, 1f);
        Raylib.DrawRectangle(0, 0, viewportWidth, viewportHeight, new Color((byte)3, (byte)5, (byte)9, (byte)190));

        var panel = new Rectangle(
            (viewportWidth - PanelWidth) / 2f,
            (viewportHeight - PanelHeight) / 2f,
            PanelWidth,
            PanelHeight);
        Raylib.DrawRectangleRounded(panel, 0.08f, 10, new Color((byte)14, (byte)20, (byte)32, (byte)246));
        Raylib.DrawRectangleRoundedLinesEx(panel, 0.08f, 10, 1.5f, new Color((byte)112, (byte)142, (byte)190, (byte)200));

        // Rotating arc of dots as the spinner.
        var spinnerCenter = new Vector2(panel.X + 52f, panel.Y + 52f);
        const int dotCount = 8;
        float phase = _elapsed * 4.5f;
        for (int i = 0; i < dotCount; i++)
        {
            float angle = phase + i * MathF.Tau / dotCount;
            float dotRadius = 4.5f - i * 0.35f;
            byte alpha = (byte)(235 - i * 24);
            Raylib.DrawCircleV(
                spinnerCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 17f,
                MathF.Max(1.5f, dotRadius),
                new Color((byte)188, (byte)214, (byte)255, alpha));
        }

        string percentText = string.Format(CultureInfo.InvariantCulture, "{0:0}%", progress * 100f);
        Raylib.DrawText(Status, (int)(panel.X + 88f), (int)(panel.Y + 36f), 20, new Color((byte)236, (byte)242, (byte)255, (byte)245));
        int percentWidth = Raylib.MeasureText(percentText, 16);
        Raylib.DrawText(
            percentText,
            (int)(panel.X + panel.Width - 28f - percentWidth),
            (int)(panel.Y + 40f),
            16,
            new Color((byte)164, (byte)182, (byte)210, (byte)235));

        float barX = panel.X + 28f;
        float barY = panel.Y + 86f;
        float barWidth = panel.Width - 56f;
        const float barHeight = 10f;
        Raylib.DrawRectangleRounded(new Rectangle(barX, barY, barWidth, barHeight), 0.5f, 6, new Color((byte)24, (byte)33, (byte)50, (byte)235));
        if (progress > 0f)
        {
            float fillWidth = MathF.Max(barHeight, barWidth * progress);
            Raylib.DrawRectangleRounded(
                new Rectangle(barX, barY, fillWidth, barHeight),
                0.5f,
                6,
                new Color((byte)120, (byte)170, (byte)255, (byte)235));
        }
    }
}
