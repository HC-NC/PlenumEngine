using System;
using System.Numerics;

namespace Plenum.Simulation.Noise;

/// <summary>
/// Deterministic 4D gradient noise (quintic fade, 32 fixed gradients, integer hashing).
/// Output is roughly in [-1, 1] and is used to build a vector potential for curl noise.
/// </summary>
public static class GradientNoise4D
{
    private static readonly Vector4[] Gradients =
    [
        new(0, 1, 1, 1), new(0, 1, 1, -1), new(0, 1, -1, 1), new(0, 1, -1, -1),
        new(0, -1, 1, 1), new(0, -1, 1, -1), new(0, -1, -1, 1), new(0, -1, -1, -1),
        new(1, 0, 1, 1), new(1, 0, 1, -1), new(1, 0, -1, 1), new(1, 0, -1, -1),
        new(-1, 0, 1, 1), new(-1, 0, 1, -1), new(-1, 0, -1, 1), new(-1, 0, -1, -1),
        new(1, 1, 0, 1), new(1, 1, 0, -1), new(1, -1, 0, 1), new(1, -1, 0, -1),
        new(-1, 1, 0, 1), new(-1, 1, 0, -1), new(-1, -1, 0, 1), new(-1, -1, 0, -1),
        new(1, 1, 1, 0), new(1, 1, -1, 0), new(1, -1, 1, 0), new(1, -1, -1, 0),
        new(-1, 1, 1, 0), new(-1, 1, -1, 0), new(-1, -1, 1, 0), new(-1, -1, -1, 0),
    ];

    public static float Noise(float x, float y, float z, float w)
    {
        int xi = FastFloor(x);
        int yi = FastFloor(y);
        int zi = FastFloor(z);
        int wi = FastFloor(w);

        float xf = x - xi;
        float yf = y - yi;
        float zf = z - zi;
        float wf = w - wi;

        float u = Fade(xf);
        float v = Fade(yf);
        float t = Fade(zf);
        float s = Fade(wf);

        float c0000 = Corner(xi, yi, zi, wi, xf, yf, zf, wf);
        float c1000 = Corner(xi + 1, yi, zi, wi, xf - 1f, yf, zf, wf);
        float c0100 = Corner(xi, yi + 1, zi, wi, xf, yf - 1f, zf, wf);
        float c1100 = Corner(xi + 1, yi + 1, zi, wi, xf - 1f, yf - 1f, zf, wf);

        float c0010 = Corner(xi, yi, zi + 1, wi, xf, yf, zf - 1f, wf);
        float c1010 = Corner(xi + 1, yi, zi + 1, wi, xf - 1f, yf, zf - 1f, wf);
        float c0110 = Corner(xi, yi + 1, zi + 1, wi, xf, yf - 1f, zf - 1f, wf);
        float c1110 = Corner(xi + 1, yi + 1, zi + 1, wi, xf - 1f, yf - 1f, zf - 1f, wf);

        float c0001 = Corner(xi, yi, zi, wi + 1, xf, yf, zf, wf - 1f);
        float c1001 = Corner(xi + 1, yi, zi, wi + 1, xf - 1f, yf, zf, wf - 1f);
        float c0101 = Corner(xi, yi + 1, zi, wi + 1, xf, yf - 1f, zf, wf - 1f);
        float c1101 = Corner(xi + 1, yi + 1, zi, wi + 1, xf - 1f, yf - 1f, zf, wf - 1f);

        float c0011 = Corner(xi, yi, zi + 1, wi + 1, xf, yf, zf - 1f, wf - 1f);
        float c1011 = Corner(xi + 1, yi, zi + 1, wi + 1, xf - 1f, yf, zf - 1f, wf - 1f);
        float c0111 = Corner(xi, yi + 1, zi + 1, wi + 1, xf, yf - 1f, zf - 1f, wf - 1f);
        float c1111 = Corner(xi + 1, yi + 1, zi + 1, wi + 1, xf - 1f, yf - 1f, zf - 1f, wf - 1f);

        float x000 = Lerp(c0000, c1000, u);
        float x100 = Lerp(c0100, c1100, u);
        float x010 = Lerp(c0010, c1010, u);
        float x110 = Lerp(c0110, c1110, u);

        float x001 = Lerp(c0001, c1001, u);
        float x101 = Lerp(c0101, c1101, u);
        float x011 = Lerp(c0011, c1011, u);
        float x111 = Lerp(c0111, c1111, u);

        float y00 = Lerp(x000, x100, v);
        float y10 = Lerp(x010, x110, v);
        float y01 = Lerp(x001, x101, v);
        float y11 = Lerp(x011, x111, v);

        float z0 = Lerp(y00, y10, t);
        float z1 = Lerp(y01, y11, t);

        return Lerp(z0, z1, s);
    }

    private static float Corner(int x, int y, int z, int w, float dx, float dy, float dz, float dw)
    {
        Vector4 gradient = Gradients[(int)(Hash(x, y, z, w) & 31u)];
        return gradient.X * dx + gradient.Y * dy + gradient.Z * dz + gradient.W * dw;
    }

    private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static int FastFloor(float value)
    {
        int i = (int)value;
        return value < i ? i - 1 : i;
    }

    private static uint Hash(int x, int y, int z, int w)
    {
        unchecked
        {
            uint h = (uint)x * 0x8DA6B343u;
            h += (uint)y * 0xD8163841u;
            h += (uint)z * 0xCB1AB31Fu;
            h += (uint)w * 0xD1FEA7D5u;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;
            return h;
        }
    }
}
