using System;
using System.Collections.Generic;
using System.Numerics;
using Plenum.Render.Gl;
using Raylib_cs;

namespace Plenum.Render.Shaders;

/// <summary>A compiled GLSL program with cached uniform locations and thin typed setters.</summary>
public sealed class ShaderProgram : IDisposable
{
    private readonly Dictionary<string, int> _locations = new(StringComparer.Ordinal);
    private bool _disposed;

    public ShaderProgram(string vertexFile, string fragmentFile)
    {
        string vertexSource = ShaderSources.Read(vertexFile);
        string fragmentSource = ShaderSources.Read(fragmentFile);
        Shader = Raylib.LoadShaderFromMemory(vertexSource, fragmentSource);
        if (Shader.Id == 0)
        {
            throw new InvalidOperationException($"Failed to compile shader pair '{vertexFile}' + '{fragmentFile}'.");
        }
    }

    public Shader Shader { get; }

    public void Use() => GlState.UseShader(Shader);

    public void Set(string name, float value)
    {
        int location = Location(name);
        if (location >= 0)
        {
            Use();
            Raylib.SetShaderValue(Shader, location, value, ShaderUniformDataType.Float);
        }
    }

    public void Set(string name, int value)
    {
        int location = Location(name);
        if (location >= 0)
        {
            Use();
            Raylib.SetShaderValue(Shader, location, value, ShaderUniformDataType.Int);
        }
    }

    public void Set(string name, Vector2 value)
    {
        int location = Location(name);
        if (location >= 0)
        {
            Use();
            Raylib.SetShaderValue(Shader, location, value, ShaderUniformDataType.Vec2);
        }
    }

    public void Set(string name, Vector3 value)
    {
        int location = Location(name);
        if (location >= 0)
        {
            Use();
            Raylib.SetShaderValue(Shader, location, value, ShaderUniformDataType.Vec3);
        }
    }

    public void Set(string name, Vector4 value)
    {
        int location = Location(name);
        if (location >= 0)
        {
            Use();
            Raylib.SetShaderValue(Shader, location, value, ShaderUniformDataType.Vec4);
        }
    }

    public void Set(string name, Matrix4x4 value)
    {
        int location = Location(name);
        if (location >= 0)
        {
            Use();
            // System.Numerics matrices are row-vector/row-major; GLSL expects the transposed
            // column-major form so shaders can multiply as uProjection * uView * world.
            Rlgl.SetUniformMatrix(location, Matrix4x4.Transpose(value));
        }
    }

    /// <summary>Binds a texture to unit 0 and points the sampler uniform at it.</summary>
    public void BindTexture(string samplerName, Texture2D texture)
    {
        int location = Location(samplerName);
        Use();
        if (location >= 0)
        {
            Raylib.SetShaderValue(Shader, location, 0, ShaderUniformDataType.Int);
        }

        GlState.ActiveTextureSlot(0);
        GlState.BindTexture(texture);
    }

    public int Location(string name)
    {
        if (!_locations.TryGetValue(name, out int location))
        {
            location = Raylib.GetShaderLocation(Shader, name);
            _locations[name] = location;
        }

        return location;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Raylib.UnloadShader(Shader);
    }
}
