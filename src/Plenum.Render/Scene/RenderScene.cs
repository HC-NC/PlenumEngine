using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Plenum.Core.Scene;
using Plenum.Render.Import;

namespace Plenum.Render.Scene;

/// <summary>
/// Renderable interior of a vessel: imported models positioned in vessel-local space.
/// Owns the imported GPU models added to it.
/// </summary>
public sealed class RenderScene : IDisposable
{
    private readonly List<SceneNodeInstance> _nodes = new();
    private readonly HashSet<ImportedModel> _models = new();
    private bool _disposed;

    public IReadOnlyList<SceneNodeInstance> Nodes => _nodes;

    public bool HasUnknownBehaviors
    {
        get
        {
            foreach (SceneNodeInstance node in _nodes)
            {
                if (node.IsUnknownBehavior)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Loads every model node in a manifest relative to the package root directory.</summary>
    public static RenderScene LoadFromManifest(SceneManifest manifest, string rootDirectory)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            throw new ArgumentException("Package root directory must not be empty.", nameof(rootDirectory));
        }

        string root = Path.GetFullPath(rootDirectory);
        var scene = new RenderScene();
        var modelCache = new Dictionary<string, ImportedModel>(StringComparer.OrdinalIgnoreCase);
        var localMatrices = new Dictionary<string, Matrix4x4>(StringComparer.Ordinal);
        var nodesById = new Dictionary<string, SceneNode>(StringComparer.Ordinal);

        try
        {
            foreach (SceneNode node in manifest.Nodes)
            {
                nodesById[node.Id] = node;
            }

            foreach (SceneNode node in manifest.Nodes)
            {
                if (string.IsNullOrWhiteSpace(node.Source))
                {
                    continue;
                }

                string fullPath = ResolveAssetPath(root, node.Source);
                if (!modelCache.TryGetValue(fullPath, out ImportedModel? model))
                {
                    model = ModelImporter.Load(fullPath);
                    modelCache[fullPath] = model;
                    scene._models.Add(model);
                }

                Matrix4x4 local = ComputeLocalMatrix(node, nodesById, localMatrices, new HashSet<string>(StringComparer.Ordinal));
                string name = string.IsNullOrWhiteSpace(node.Name) ? node.Id : node.Name;
                scene._nodes.Add(new SceneNodeInstance(name, model, local, node.Behavior ?? NodeBehavior.Static));
            }

            return scene;
        }
        catch
        {
            scene.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Returns vessel-local collision meshes for static nodes, ready to hand to the simulation.
    /// Animated or unknown behaviors are not simulated and are skipped.
    /// </summary>
    public IReadOnlyList<Plenum.Core.Geometry.CollisionMesh> BuildCollisionMeshes()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var meshes = new List<Plenum.Core.Geometry.CollisionMesh>();
        foreach (SceneNodeInstance node in _nodes)
        {
            if (node.Behavior.Type != NodeBehaviorType.Static)
            {
                continue;
            }

            if (node.Model.Collision.TriangleCount == 0)
            {
                continue;
            }

            meshes.Add(node.Model.Collision.Transformed(node.LocalTransform));
        }

        return meshes;
    }

    public void AddNode(ImportedModel model, Matrix4x4 localTransform, NodeBehavior? behavior = null, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ObjectDisposedException.ThrowIf(_disposed, this);

        _models.Add(model);
        _nodes.Add(new SceneNodeInstance(name ?? "", model, localTransform, behavior ?? NodeBehavior.Static));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _nodes.Clear();
        foreach (ImportedModel model in _models)
        {
            model.Dispose();
        }

        _models.Clear();
    }

    private static string ResolveAssetPath(string root, string relativeSource)
    {
        string normalized = relativeSource.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        string fullPath = Path.GetFullPath(Path.Combine(root, normalized));
        string rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Node source '{relativeSource}' escapes the package directory.");
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Scene asset '{relativeSource}' was not found.", fullPath);
        }

        return fullPath;
    }

    private static Matrix4x4 ComputeLocalMatrix(
        SceneNode node,
        Dictionary<string, SceneNode> nodesById,
        Dictionary<string, Matrix4x4> cache,
        HashSet<string> visiting)
    {
        if (cache.TryGetValue(node.Id, out Matrix4x4 cached))
        {
            return cached;
        }

        if (!visiting.Add(node.Id))
        {
            throw new InvalidDataException($"Scene node hierarchy contains a cycle at '{node.Id}'.");
        }

        Matrix4x4 own = node.Transform.ToMatrix();
        Matrix4x4 local = own;
        if (!string.IsNullOrWhiteSpace(node.ParentId) && nodesById.TryGetValue(node.ParentId, out SceneNode? parent))
        {
            Matrix4x4 parentLocal = ComputeLocalMatrix(parent, nodesById, cache, visiting);
            local = own * parentLocal;
        }

        visiting.Remove(node.Id);
        cache[node.Id] = local;
        return local;
    }
}
