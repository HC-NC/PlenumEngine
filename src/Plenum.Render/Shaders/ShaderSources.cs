using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Plenum.Render.Shaders;

/// <summary>Loads GLSL 330 shader sources embedded from the Shaders folder.</summary>
public static class ShaderSources
{
    public static string Read(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("Shader file name must not be empty.", nameof(fileName));
        }

        Assembly assembly = typeof(ShaderSources).Assembly;
        string suffix = "." + fileName;
        string? resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

        if (resourceName is null)
        {
            throw new InvalidOperationException($"Embedded shader resource '{fileName}' was not found.");
        }

        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"Embedded shader resource '{fileName}' could not be opened.");
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
