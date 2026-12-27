using System.Text.Json.Serialization;

namespace Plenum.Core.Vessel;

[JsonConverter(typeof(VesselTypeJsonConverter))]
public enum VesselType
{
    Sphere,
    DomeWithBase,
}
