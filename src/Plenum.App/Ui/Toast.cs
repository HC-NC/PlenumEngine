using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Plenum.App.Ui;

public enum ToastKind
{
    Info,
    Warning,
    Error,
}

/// <summary>Short-lived notification stack drawn over the scene.</summary>
public sealed class ToastHost
{
    private const int MaxEntries = 5;
    private const float DefaultDuration = 4f;
    private const float FadeSeconds = 0.35f;
    private const int FontSize = 16;
    private const int PaddingX = 16;
    private const int Height = 36;
    private const int Spacing = 8;

    private readonly List<Entry> _entries = new();

    public void Show(string message, ToastKind kind = ToastKind.Info, float duration = DefaultDuration)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        if (_entries.Count >= MaxEntries)
        {
            _entries.RemoveAt(0);
        }

        float safeDuration = float.IsFinite(duration) && duration > 0f ? duration : DefaultDuration;
        _entries.Add(new Entry(message.Trim(), kind, safeDuration));
    }

    public void Update(float deltaSeconds)
    {
        if (!float.IsFinite(deltaSeconds) || deltaSeconds <= 0f)
        {
            return;
        }

        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            _entries[i].Age += deltaSeconds;
            if (_entries[i].Age >= _entries[i].Duration)
            {
                _entries.RemoveAt(i);
            }
        }
    }

    public void Draw(int viewportWidth, int viewportHeight)
    {
        if (_entries.Count == 0 || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        int baseY = viewportHeight - 104;
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            int textWidth = Raylib.MeasureText(entry.Text, FontSize);
            int cardWidth = textWidth + PaddingX * 2;
            int x = Math.Max(12, (viewportWidth - cardWidth) / 2);
            int y = baseY - ((_entries.Count - 1 - i) * (Height + Spacing));

            float fadeIn = MathF.Min(1f, entry.Age / FadeSeconds);
            float fadeOut = MathF.Min(1f, (entry.Duration - entry.Age) / FadeSeconds);
            float alpha = Math.Clamp(MathF.Min(fadeIn, fadeOut), 0f, 1f);
            Color background;
            Color border;
            Color text;
            switch (entry.Kind)
            {
                case ToastKind.Error:
                    background = new Color((byte)58, (byte)20, (byte)26, (byte)(232 * alpha));
                    border = new Color((byte)240, (byte)110, (byte)120, (byte)(220 * alpha));
                    text = new Color((byte)255, (byte)232, (byte)232, (byte)(250 * alpha));
                    break;
                case ToastKind.Warning:
                    background = new Color((byte)56, (byte)42, (byte)18, (byte)(232 * alpha));
                    border = new Color((byte)240, (byte)190, (byte)90, (byte)(220 * alpha));
                    text = new Color((byte)255, (byte)240, (byte)205, (byte)(250 * alpha));
                    break;
                default:
                    background = new Color((byte)18, (byte)26, (byte)40, (byte)(225 * alpha));
                    border = new Color((byte)120, (byte)150, (byte)196, (byte)(200 * alpha));
                    text = new Color((byte)226, (byte)236, (byte)252, (byte)(245 * alpha));
                    break;
            }

            var card = new Rectangle(x, y, cardWidth, Height);
            Raylib.DrawRectangleRounded(card, 0.35f, 8, background);
            Raylib.DrawRectangleRoundedLinesEx(card, 0.35f, 8, 1f, border);
            Raylib.DrawText(entry.Text, x + PaddingX, y + (Height - FontSize) / 2, FontSize, text);
        }
    }

    private sealed class Entry
    {
        public Entry(string text, ToastKind kind, float duration)
        {
            Text = text;
            Kind = kind;
            Duration = duration;
        }

        public string Text { get; }

        public ToastKind Kind { get; }

        public float Duration { get; }

        public float Age { get; set; }
    }
}

