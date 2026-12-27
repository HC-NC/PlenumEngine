using System;
using System.Text.Json;

namespace Plenum.Core.Scene;

/// <summary>JSON entry point for manifest.json.</summary>
public static class ManifestSerializer
{
    public static SceneManifest Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        SceneManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<SceneManifest>(json, ManifestJson.Indented);
        }
        catch (JsonException ex)
        {
            throw new JsonException($"Invalid scene manifest: {ex.Message}", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new JsonException($"Invalid scene manifest: {ex.Message}", ex);
        }

        if (manifest is null)
        {
            throw new JsonException("Scene manifest is empty.");
        }

        ManifestValidator.Validate(manifest);
        return manifest;
    }

    public static string Serialize(SceneManifest manifest, bool indented = true)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ManifestValidator.Validate(manifest);
        return JsonSerializer.Serialize(manifest, indented ? ManifestJson.Indented : ManifestJson.Compact);
    }
}
