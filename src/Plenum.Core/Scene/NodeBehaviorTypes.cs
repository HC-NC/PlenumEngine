using System;

namespace Plenum.Core.Scene;

public static class NodeBehaviorTypes
{
    public static bool TryParse(string? value, out NodeBehaviorType type)
    {
        if (string.Equals(value, "static", StringComparison.OrdinalIgnoreCase))
        {
            type = NodeBehaviorType.Static;
            return true;
        }

        if (string.Equals(value, "springSway", StringComparison.OrdinalIgnoreCase))
        {
            type = NodeBehaviorType.SpringSway;
            return true;
        }

        if (string.Equals(value, "rigidBody", StringComparison.OrdinalIgnoreCase))
        {
            type = NodeBehaviorType.RigidBody;
            return true;
        }

        if (string.Equals(value, "emissivePulse", StringComparison.OrdinalIgnoreCase))
        {
            type = NodeBehaviorType.EmissivePulse;
            return true;
        }

        type = NodeBehaviorType.Unknown;
        return false;
    }

    /// <summary>Short human-readable label for the control panel.</summary>
    public static string Describe(NodeBehavior behavior)
    {
        if (behavior is null)
        {
            return "Static";
        }

        return behavior.Type switch
        {
            NodeBehaviorType.Static => "Static",
            NodeBehaviorType.SpringSway => "Spring sway (renders static)",
            NodeBehaviorType.RigidBody => "Rigid body (renders static)",
            NodeBehaviorType.EmissivePulse => "Emissive pulse",
            NodeBehaviorType.Unknown => "Unknown (renders static)",
            _ => "Unknown (renders static)",
        };
    }
}
