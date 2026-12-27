using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Plenum.Core.Geometry;
using Plenum.Render.Gl;
using Plenum.Render.Meshes;
using Raylib_cs;

namespace Plenum.Render.Import;

/// <summary>Loads glb and obj files through Raylib into renderer-owned GPU meshes and textures.</summary>
public static unsafe class ModelImporter
{
    public static ImportedModel Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Model path must not be empty.", nameof(path));
        }

        string fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("Model file was not found.", fullPath);
        }

        string extension = Path.GetExtension(fullPath).ToLowerInvariant();
        if (extension is not (".glb" or ".obj"))
        {
            throw new NotSupportedException($"Model format '{extension}' is not supported. Use .glb or .obj.");
        }

        IReadOnlyList<GlbMaterialInfo> materialInfos = extension == ".glb"
            ? GlbMaterialReader.Read(fullPath)
            : Array.Empty<GlbMaterialInfo>();

        Model model = Raylib.LoadModel(fullPath);
        if (model.Meshes == null || model.MeshCount <= 0)
        {
            Raylib.UnloadModel(model);
            throw new InvalidDataException($"Model '{Path.GetFileName(fullPath)}' contains no drawable meshes.");
        }

        var parts = new List<ModelSubMesh>();
        var textures = new List<Texture2D>();
        var textureCache = new Dictionary<uint, Texture2D>();
        var collisionVertices = new List<Vector3>();
        var collisionIndices = new List<int>();
        Bounds3 bounds = Bounds3.Empty;

        try
        {
            for (int meshIndex = 0; meshIndex < model.MeshCount; meshIndex++)
            {
                Mesh mesh = model.Meshes[meshIndex];
                if (mesh.VertexCount <= 0 || mesh.TriangleCount <= 0 || mesh.Vertices == null)
                {
                    continue;
                }

                MeshData data = ExtractMesh(mesh, ref bounds, collisionVertices, collisionIndices);
                if (data.VertexCount == 0)
                {
                    continue;
                }

                int materialIndex = model.MeshMaterial != null ? model.MeshMaterial[meshIndex] : 0;
                if (materialIndex < 0 || materialIndex >= model.MaterialCount)
                {
                    materialIndex = 0;
                }

                Material material = model.Materials != null && model.MaterialCount > 0
                    ? model.Materials[materialIndex]
                    : default;
                GlbMaterialInfo? materialInfo = materialIndex < materialInfos.Count
                    ? materialInfos[materialIndex]
                    : null;
                ModelMaterial modelMaterial = ReadMaterial(material, materialInfo, textureCache, textures);

                parts.Add(new ModelSubMesh(new GpuMesh(data), modelMaterial));
            }
        }
        catch
        {
            foreach (ModelSubMesh part in parts)
            {
                part.Mesh.Dispose();
            }

            foreach (Texture2D texture in textures)
            {
                Raylib.UnloadTexture(texture);
            }

            throw;
        }
        finally
        {
            Raylib.UnloadModel(model);
        }

        if (parts.Count == 0 || bounds.IsEmpty)
        {
            foreach (ModelSubMesh part in parts)
            {
                part.Mesh.Dispose();
            }

            foreach (Texture2D texture in textures)
            {
                Raylib.UnloadTexture(texture);
            }

            throw new InvalidDataException($"Model '{Path.GetFileName(fullPath)}' contains no valid geometry.");
        }

        var collision = new CollisionMesh(collisionVertices.ToArray(), collisionIndices.ToArray());
        return new ImportedModel(fullPath, bounds, collision, parts, textures);
    }

    private static ModelMaterial ReadMaterial(
        Material material,
        GlbMaterialInfo? materialInfo,
        Dictionary<uint, Texture2D> textureCache,
        List<Texture2D> textures)
    {
        if (material.Maps == null)
        {
            return materialInfo is { } info
                ? new ModelMaterial(Vector4.One, Vector3.Zero, default, false, info.AlphaMode, info.AlphaCutoff, info.DoubleSided)
                : ModelMaterial.Default;
        }

        MaterialMap albedoMap = material.Maps[(int)MaterialMapIndex.Albedo];
        Color color = albedoMap.Color;
        Vector4 baseColor = new(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f);

        Vector3 emissive = Vector3.Zero;
        MaterialMap emissionMap = material.Maps[(int)MaterialMapIndex.Emission];
        Color emissionColor = emissionMap.Color;
        if (emissionColor.R != 0 || emissionColor.G != 0 || emissionColor.B != 0)
        {
            emissive = new Vector3(emissionColor.R / 255f, emissionColor.G / 255f, emissionColor.B / 255f);
        }

        if (emissionMap.Texture.Id != 0 && emissive == Vector3.Zero)
        {
            emissive = new Vector3(baseColor.X, baseColor.Y, baseColor.Z) * 0.55f;
        }

        Texture2D texture = default;
        bool hasTexture = false;
        if (albedoMap.Texture.Id != 0)
        {
            if (!textureCache.TryGetValue(albedoMap.Texture.Id, out texture))
            {
                texture = DuplicateTexture(albedoMap.Texture);
                if (texture.Id != 0)
                {
                    textureCache[albedoMap.Texture.Id] = texture;
                    textures.Add(texture);
                }
            }

            hasTexture = texture.Id != 0;
        }

        // glTF materials carry their alpha mode and sidedness in the JSON chunk, which Raylib does
        // not surface. Non-glTF formats (obj) keep the legacy base-color-alpha heuristic.
        ModelAlphaMode alphaMode = materialInfo?.AlphaMode
            ?? (baseColor.W < 0.999f ? ModelAlphaMode.Blend : ModelAlphaMode.Opaque);
        float alphaCutoff = materialInfo?.AlphaCutoff ?? 0.5f;
        bool doubleSided = materialInfo?.DoubleSided ?? false;

        return new ModelMaterial(baseColor, emissive, texture, hasTexture, alphaMode, alphaCutoff, doubleSided);
    }

    private static Texture2D DuplicateTexture(Texture2D source)
    {
        Image image = Raylib.LoadImageFromTexture(source);
        if (image.Data == null || image.Width <= 0 || image.Height <= 0)
        {
            return default;
        }

        Texture2D copy = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        if (copy.Id == 0)
        {
            return default;
        }

        Raylib.GenTextureMipmaps(ref copy);
        Raylib.SetTextureFilter(copy, TextureFilter.Trilinear);
        return copy;
    }

    private static MeshData ExtractMesh(
        Mesh mesh,
        ref Bounds3 bounds,
        List<Vector3> collisionVertices,
        List<int> collisionIndices)
    {
        int vertexCount = mesh.VertexCount;
        int triangleCount = mesh.TriangleCount;
        float* positions = mesh.Vertices;
        float* normals = mesh.Normals;
        float* texCoords = mesh.TexCoords;
        ushort* indices = mesh.Indices;

        float[] data = new float[triangleCount * 3 * MeshData.FloatsPerVertex];
        int cursor = 0;
        int emittedVertices = 0;

        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            int i0;
            int i1;
            int i2;
            if (indices != null)
            {
                i0 = indices[triangle * 3];
                i1 = indices[triangle * 3 + 1];
                i2 = indices[triangle * 3 + 2];
            }
            else
            {
                i0 = triangle * 3;
                i1 = triangle * 3 + 1;
                i2 = triangle * 3 + 2;
            }

            if (i0 >= vertexCount || i1 >= vertexCount || i2 >= vertexCount)
            {
                throw new InvalidDataException("Model mesh contains out-of-range vertex indices.");
            }

            Vector3 p0 = ReadPosition(positions, i0);
            Vector3 p1 = ReadPosition(positions, i1);
            Vector3 p2 = ReadPosition(positions, i2);
            bounds = bounds.Encapsulate(p0).Encapsulate(p1).Encapsulate(p2);

            Vector3 rawFaceNormal = Vector3.Cross(p1 - p0, p2 - p0);
            if (rawFaceNormal.LengthSquared() > 1e-16f)
            {
                int baseVertex = collisionVertices.Count;
                collisionVertices.Add(p0);
                collisionVertices.Add(p1);
                collisionVertices.Add(p2);
                collisionIndices.Add(baseVertex);
                collisionIndices.Add(baseVertex + 1);
                collisionIndices.Add(baseVertex + 2);
            }

            Vector3 faceNormal = rawFaceNormal;
            if (!TryNormalize(faceNormal, out faceNormal))
            {
                faceNormal = Vector3.UnitY;
            }

            WriteVertex(data, ref cursor, p0, ReadNormal(normals, i0, faceNormal), ReadUv(texCoords, i0));
            WriteVertex(data, ref cursor, p1, ReadNormal(normals, i1, faceNormal), ReadUv(texCoords, i1));
            WriteVertex(data, ref cursor, p2, ReadNormal(normals, i2, faceNormal), ReadUv(texCoords, i2));
            emittedVertices += 3;
        }

        return new MeshData(data, emittedVertices);
    }

    private static Vector3 ReadPosition(float* positions, int index) =>
        new(positions[index * 3], positions[index * 3 + 1], positions[index * 3 + 2]);

    private static Vector3 ReadNormal(float* normals, int index, Vector3 fallback)
    {
        if (normals == null)
        {
            return fallback;
        }

        Vector3 normal = new(normals[index * 3], normals[index * 3 + 1], normals[index * 3 + 2]);
        return TryNormalize(normal, out normal) ? normal : fallback;
    }

    private static Vector2 ReadUv(float* texCoords, int index) =>
        texCoords == null ? Vector2.Zero : new Vector2(texCoords[index * 2], texCoords[index * 2 + 1]);

    private static void WriteVertex(float[] data, ref int cursor, Vector3 position, Vector3 normal, Vector2 uv)
    {
        data[cursor++] = position.X;
        data[cursor++] = position.Y;
        data[cursor++] = position.Z;
        data[cursor++] = normal.X;
        data[cursor++] = normal.Y;
        data[cursor++] = normal.Z;
        data[cursor++] = uv.X;
        data[cursor++] = uv.Y;
    }

    private static bool TryNormalize(Vector3 value, out Vector3 normalized)
    {
        float lengthSquared = value.LengthSquared();
        if (!float.IsFinite(lengthSquared) || lengthSquared < 1e-12f)
        {
            normalized = default;
            return false;
        }

        normalized = value / MathF.Sqrt(lengthSquared);
        return true;
    }
}
