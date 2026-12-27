namespace Plenum.Core.Archive;

/// <summary>An asset to include in a written archive.</summary>
/// <param name="ArchivePath">Forward-slash path relative to the manifest directory, e.g. "models/castle.glb".</param>
/// <param name="FilePath">Existing file on disk to copy into the archive.</param>
public sealed record PackageAsset(string ArchivePath, string FilePath);
