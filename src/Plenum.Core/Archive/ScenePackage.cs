using System;
using System.IO;
using Plenum.Core.Scene;

namespace Plenum.Core.Archive;

/// <summary>
/// An opened, safely extracted .plenum package. Owns a temporary directory that is removed on dispose.
/// </summary>
public sealed class ScenePackage : IDisposable
{
    private bool _disposed;

    internal ScenePackage(SceneManifest manifest, string rootDirectory, string manifestPrefix, ArchiveLimits limits)
    {
        Manifest = manifest;
        RootDirectory = rootDirectory;
        ManifestPrefix = manifestPrefix;
        Limits = limits;
    }

    public SceneManifest Manifest { get; }

    public string RootDirectory { get; }

    /// <summary>Archive-internal folder containing manifest.json, with trailing slash, or empty for the archive root.</summary>
    public string ManifestPrefix { get; }

    public ArchiveLimits Limits { get; }

    /// <summary>Resolves a manifest-relative asset path to an extracted file on disk.</summary>
    public string GetAssetPath(string archiveRelativePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!TryResolve(archiveRelativePath, out string fullPath))
        {
            throw new ArchiveException($"Package asset path is invalid: '{archiveRelativePath}'.");
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Package asset is missing: '{archiveRelativePath}'.", fullPath);
        }

        return fullPath;
    }

    public bool TryGetAssetPath(string archiveRelativePath, out string fullPath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!TryResolve(archiveRelativePath, out fullPath))
        {
            return false;
        }

        return File.Exists(fullPath);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            if (Directory.Exists(RootDirectory))
            {
                Directory.Delete(RootDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort temp cleanup; leaving a folder behind must not crash shutdown.
        }
        catch (UnauthorizedAccessException)
        {
            // See above.
        }
    }

    private bool TryResolve(string archiveRelativePath, out string fullPath)
    {
        fullPath = "";
        if (!ManifestValidator.IsSafeSourcePath(archiveRelativePath))
        {
            return false;
        }

        string combined = ManifestPrefix + archiveRelativePath;
        string osRelative = combined.Replace('/', Path.DirectorySeparatorChar);
        string candidate = Path.GetFullPath(Path.Combine(RootDirectory, osRelative));
        if (!ZipSafety.IsWithinRoot(RootDirectory, candidate))
        {
            return false;
        }

        fullPath = candidate;
        return true;
    }
}
