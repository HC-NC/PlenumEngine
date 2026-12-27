using System.Numerics;

namespace Plenum.Core.Geometry;

/// <summary>Uniform placement of a model expressed as scale followed by translation in vessel-local space.</summary>
public readonly record struct ModelPlacement(Vector3 Translation, float UniformScale);
