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
}
