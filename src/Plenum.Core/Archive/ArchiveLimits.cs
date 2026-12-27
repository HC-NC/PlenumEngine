namespace Plenum.Core.Archive;

public sealed record ArchiveLimits
{
    public const int DefaultMaxEntries = 256;
    public const long DefaultMaxEntryBytes = 96L * 1024 * 1024;
    public const long DefaultMaxTotalBytes = 256L * 1024 * 1024;
    public const long DefaultMaxManifestBytes = 1024L * 1024;

    public static ArchiveLimits Default { get; } = new();

    public int MaxEntries { get; init; } = DefaultMaxEntries;

    public long MaxEntryBytes { get; init; } = DefaultMaxEntryBytes;

    public long MaxTotalBytes { get; init; } = DefaultMaxTotalBytes;

    public long MaxManifestBytes { get; init; } = DefaultMaxManifestBytes;

    internal void Validate()
    {
        if (MaxEntries <= 0 || MaxEntryBytes <= 0 || MaxTotalBytes <= 0 || MaxManifestBytes <= 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(MaxEntries), "Archive limits must be positive.");
        }

        if (MaxManifestBytes > MaxEntryBytes || MaxEntryBytes > MaxTotalBytes)
        {
            throw new System.ArgumentOutOfRangeException(nameof(MaxManifestBytes), "Archive limits must be consistent: manifest <= entry <= total.");
        }
    }
}
