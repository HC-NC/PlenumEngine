using Plenum.Core.Geometry;
using Plenum.Core.Scene;

namespace Plenum.Core.Import;

/// <summary>Description of a raw model file before it is placed into a vessel.</summary>
public sealed record RawModelInfo(string FileName, ModelFormat Format, Bounds3 Bounds);
