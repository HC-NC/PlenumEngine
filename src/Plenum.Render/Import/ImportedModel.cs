using System;
using System.Collections.Generic;
using Plenum.Core.Geometry;
using Raylib_cs;

namespace Plenum.Render.Import;

/// <summary>A model loaded from glb/obj into renderer-ready sub-meshes and textures.</summary>
public sealed class ImportedModel : IDisposable
{
    private readonly List<ModelSubMesh> _parts;
    private readonly List<Texture2D> _textures;
    private bool _disposed;

    public ImportedModel(
        string sourcePath,
        Bounds3 bounds,
        CollisionMesh collision,
        List<ModelSubMesh> parts,
        List<Texture2D> textures)
    {
        SourcePath = sourcePath;
        Bounds = bounds;
        Collision = collision;
        _parts = parts;
        _textures = textures;
    }

    public string SourcePath { get; }

    public Bounds3 Bounds { get; }

    /// <summary>Model-local triangle soup used for particle collision.</summary>
    public CollisionMesh Collision { get; }

    public IReadOnlyList<ModelSubMesh> Parts => _parts;

    public bool HasTransparentParts
    {
        get
        {
            foreach (ModelSubMesh part in _parts)
            {
                if (part.Material.IsTransparent)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (ModelSubMesh part in _parts)
        {
            part.Mesh.Dispose();
        }

        foreach (Texture2D texture in _textures)
        {
            Raylib.UnloadTexture(texture);
        }

        _textures.Clear();
    }
}
