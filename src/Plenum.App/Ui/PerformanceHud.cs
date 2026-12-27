using System;
using System.Diagnostics;
using System.Globalization;
using Raylib_cs;

namespace Plenum.App.Ui;

/// <summary>Rolling CPU/memory sampling and simulation-time peak tracking for the performance HUD.</summary>
public sealed class PerformanceMetrics
{
    private const float SampleIntervalSeconds = 0.5f;

    private readonly float[] _simHistory = new float[60];
    private readonly Process _process = Process.GetCurrentProcess();
    private int _historyIndex;
    private long _lastTimestamp;
    private TimeSpan _lastCpuTime;
    private float _sampleAccumulator;

    public float SimPeakMs { get; private set; }

    public float CpuPercent { get; private set; }

    public float WorkingSetMb { get; private set; }

    public float ManagedMb { get; private set; }

    public void Update(float frameDeltaSeconds, float simMilliseconds)
    {
        _simHistory[_historyIndex] = simMilliseconds;
        _historyIndex = (_historyIndex + 1) % _simHistory.Length;
        float peak = 0f;
        foreach (float sample in _simHistory)
        {
            if (sample > peak)
            {
                peak = sample;
            }
        }

        SimPeakMs = peak;

        _sampleAccumulator += MathF.Max(0f, frameDeltaSeconds);
        if (_lastTimestamp != 0 && _sampleAccumulator < SampleIntervalSeconds)
        {
            return;
        }

        _sampleAccumulator = 0f;
        ManagedMb = GC.GetTotalMemory(false) / (1024f * 1024f);
        WorkingSetMb = _process.WorkingSet64 / (1024f * 1024f);

        long now = Stopwatch.GetTimestamp();
        TimeSpan cpuTime = _process.TotalProcessorTime;
        if (_lastTimestamp != 0)
        {
            double wallSeconds = (now - _lastTimestamp) / (double)Stopwatch.Frequency;
            double cpuSeconds = (cpuTime - _lastCpuTime).TotalSeconds;
            if (wallSeconds > 1e-6)
            {
                double fraction = cpuSeconds / (wallSeconds * Math.Max(1, Environment.ProcessorCount));
                CpuPercent = (float)(Math.Clamp(fraction, 0d, 1d) * 100d);
            }
        }

        _lastTimestamp = now;
        _lastCpuTime = cpuTime;
    }
}

/// <summary>Compact overlay showing FPS, frame/simulation timing, particle count, and CPU/memory.</summary>
public static class PerformanceHud
{
    private const int FontSize = 13;
    private const int LineHeight = 17;
    private const int Padding = 10;

    public static void Draw(
        int x,
        int y,
        float fps,
        float frameMilliseconds,
        float simMilliseconds,
        int substeps,
        int particleCount,
        string backendLabel,
        PerformanceMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        string[] lines =
        [
            string.Format(CultureInfo.InvariantCulture, "FPS {0:0}   frame {1:0.0} ms", fps, frameMilliseconds),
            string.Format(
                CultureInfo.InvariantCulture,
                "sim {0:0.00} ms  peak {1:0.00}  x{2}",
                simMilliseconds,
                metrics.SimPeakMs,
                substeps),
            string.Format(CultureInfo.InvariantCulture, "particles {0:N0}", particleCount),
            "backend " + backendLabel,
            string.Format(
                CultureInfo.InvariantCulture,
                "CPU {0:0}%   RAM {1:0} MB",
                metrics.CpuPercent,
                metrics.WorkingSetMb),
            string.Format(CultureInfo.InvariantCulture, "managed {0:0.0} MB", metrics.ManagedMb),
        ];

        int textWidth = 0;
        foreach (string line in lines)
        {
            int width = Raylib.MeasureText(line, FontSize);
            if (width > textWidth)
            {
                textWidth = width;
            }
        }

        var bounds = new Rectangle(x, y, textWidth + Padding * 2, lines.Length * LineHeight + Padding * 2 - 3);
        Raylib.DrawRectangleRounded(bounds, 0.12f, 8, new Color((byte)10, (byte)14, (byte)22, (byte)170));
        Raylib.DrawRectangleRoundedLinesEx(bounds, 0.12f, 8, 1f, new Color((byte)88, (byte)112, (byte)150, (byte)120));

        Color textColor = new((byte)176, (byte)196, (byte)224, (byte)225);
        int lineY = y + Padding;
        foreach (string line in lines)
        {
            Raylib.DrawText(line, x + Padding, lineY, FontSize, textColor);
            lineY += LineHeight;
        }
    }
}
