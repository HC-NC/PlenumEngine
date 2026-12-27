using System;
using System.Numerics;
using Plenum.Core.Scene;
using Plenum.Render.Import;

namespace Plenum.Render.Scene;

/// <summary>A placed imported model in vessel-local space, together with its manifest behavior.</summary>
public sealed class SceneNodeInstance
{
    public SceneNodeInstance(
        string name,
        ImportedModel model,
        Matrix4x4 localTransform,
        NodeBehavior behavior)
    {
        Name = name ?? "";
        Model = model ?? throw new ArgumentNullException(nameof(model));
        LocalTransform = localTransform;
        Behavior = behavior ?? NodeBehavior.Static;
    }

    public string Name { get; }

    public ImportedModel Model { get; }

    /// <summary>Transform relative to the vessel's rest frame (vessel pose is applied on top).</summary>
    public Matrix4x4 LocalTransform { get; }

    public NodeBehavior Behavior { get; }

    public bool IsUnknownBehavior => Behavior.Type == NodeBehaviorType.Unknown;
}
