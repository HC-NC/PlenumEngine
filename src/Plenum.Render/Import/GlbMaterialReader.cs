using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Plenum.Render.Import;

/// <summary>glTF material alpha handling mode.</summary>
public enum ModelAlphaMode
{
    Opaque,
    Mask,
    Blend,
}

/// <summary>Per-material glTF metadata that Raylib's material struct does not expose.</summary>
public readonly record struct GlbMaterialInfo(ModelAlphaMode AlphaMode, float AlphaCutoff, bool DoubleSided)
{
    public static GlbMaterialInfo Default => new(ModelAlphaMode.Opaque, 0.5f, false);
}

/// <summary>
/// Reads <c>alphaMode</c>, <c>alphaCutoff</c>, and <c>doubleSided</c> from the JSON chunk of a binary
/// glTF (.glb) file. The returned list is indexed by glTF material index. Malformed or unsupported
/// files return an empty list so the importer can fall back to its heuristic material handling.
/// </summary>
public static class GlbMaterialReader
{
    private const uint GlbMagic = 0x46546C67;
    private const uint JsonChunkType = 0x4E4F534A;
    private const int HeaderBytes = 12;
    private const int ChunkHeaderBytes = 8;
    private const float DefaultAlphaCutoff = 0.5f;

    public static IReadOnlyList<GlbMaterialInfo> Read(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return Array.Empty<GlbMaterialInfo>();
        }

        try
        {
            using FileStream stream = File.OpenRead(path);
            if (stream.Length < HeaderBytes + ChunkHeaderBytes)
            {
                return Array.Empty<GlbMaterialInfo>();
            }

            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != GlbMagic || reader.ReadUInt32() != 2)
            {
                return Array.Empty<GlbMaterialInfo>();
            }

            _ = reader.ReadUInt32(); // total file length; chunk lengths are validated individually
            uint chunkLength = reader.ReadUInt32();
            uint chunkType = reader.ReadUInt32();
            if (chunkType != JsonChunkType || chunkLength == 0 || chunkLength > stream.Length - stream.Position)
            {
                return Array.Empty<GlbMaterialInfo>();
            }

            byte[] json = reader.ReadBytes((int)chunkLength);
            return ParseMaterials(json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<GlbMaterialInfo>();
        }
    }

    private static IReadOnlyList<GlbMaterialInfo> ParseMaterials(byte[] json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("materials", out JsonElement materials) ||
            materials.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<GlbMaterialInfo>();
        }

        var result = new List<GlbMaterialInfo>(materials.GetArrayLength());
        foreach (JsonElement material in materials.EnumerateArray())
        {
            ModelAlphaMode alphaMode = ModelAlphaMode.Opaque;
            float alphaCutoff = DefaultAlphaCutoff;

            if (material.ValueKind == JsonValueKind.Object &&
                material.TryGetProperty("alphaMode", out JsonElement modeElement) &&
                modeElement.ValueKind == JsonValueKind.String)
            {
                switch (modeElement.GetString())
                {
                    case "MASK":
                        alphaMode = ModelAlphaMode.Mask;
                        break;
                    case "BLEND":
                        alphaMode = ModelAlphaMode.Blend;
                        break;
                }
            }

            if (alphaMode == ModelAlphaMode.Mask &&
                material.TryGetProperty("alphaCutoff", out JsonElement cutoffElement) &&
                cutoffElement.ValueKind == JsonValueKind.Number &&
                cutoffElement.TryGetSingle(out float cutoff) &&
                float.IsFinite(cutoff))
            {
                alphaCutoff = Math.Clamp(cutoff, 0f, 1f);
            }

            bool doubleSided = material.ValueKind == JsonValueKind.Object &&
                material.TryGetProperty("doubleSided", out JsonElement doubleSidedElement) &&
                doubleSidedElement.ValueKind == JsonValueKind.True;

            result.Add(new GlbMaterialInfo(alphaMode, alphaCutoff, doubleSided));
        }

        return result;
    }
}
