using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Plenum.Core.Scene;

namespace Plenum.Core.Archive;

/// <summary>Reads and writes .plenum / .zip scene packages.</summary>
public static class SceneArchive
{
    private const int BufferSize = 81_920;

    public static bool IsZipFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            return File.Exists(path) && ZipSafety.HasZipMagic(path);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Opens an archive, validates entry names and size limits, extracts it to a private temp folder,
    /// parses manifest.json, and verifies that referenced node assets exist.
    /// </summary>
    public static async Task<ScenePackage> OpenAsync(
        string archivePath,
        ArchiveLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(archivePath))
        {
            throw new ArgumentException("Archive path must not be empty.", nameof(archivePath));
        }

        limits ??= ArchiveLimits.Default;
        limits.Validate();

        string fullArchivePath = Path.GetFullPath(archivePath);
        if (!File.Exists(fullArchivePath))
        {
            throw new ArchiveException($"Package file not found: '{fullArchivePath}'.");
        }

        string tempRoot = CreateTempRoot();
        try
        {
            var files = new List<ArchiveEntry>();
            string manifestEntryPath = await ExtractAsync(fullArchivePath, tempRoot, limits, files, cancellationToken).ConfigureAwait(false);

            string manifestFullPath = ToDiskPath(tempRoot, manifestEntryPath);
            string json = await File.ReadAllTextAsync(manifestFullPath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);

            SceneManifest manifest;
            try
            {
                manifest = ManifestSerializer.Deserialize(json);
            }
            catch (JsonException ex)
            {
                throw new ArchiveException($"Invalid manifest.json: {ex.Message}", ex);
            }

            string manifestPrefix = manifestEntryPath[..^"manifest.json".Length];
            var package = new ScenePackage(manifest, tempRoot, manifestPrefix, limits);

            foreach (SceneNode node in manifest.Nodes)
            {
                if (node.Source is null)
                {
                    continue;
                }

                if (!File.Exists(package.TryGetAssetPath(node.Source, out string assetPath) ? assetPath : string.Empty))
                {
                    package.Dispose();
                    throw new ArchiveException($"Node '{node.Id}' references a missing asset '{node.Source}'.");
                }
            }

            return package;
        }
        catch (ArchiveException)
        {
            DeleteDirectory(tempRoot);
            throw;
        }
        catch (OperationCanceledException)
        {
            DeleteDirectory(tempRoot);
            throw;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            DeleteDirectory(tempRoot);
            throw new ArchiveException($"Could not open package '{fullArchivePath}': {ex.Message}", ex);
        }
        catch
        {
            DeleteDirectory(tempRoot);
            throw;
        }
    }

    /// <summary>
    /// Writes manifest.json and the supplied assets into a new archive. The destination is replaced atomically via a temp file.
    /// </summary>
    public static async Task CreateAsync(
        string archivePath,
        SceneManifest manifest,
        IEnumerable<PackageAsset> assets,
        ArchiveLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(assets);

        if (string.IsNullOrWhiteSpace(archivePath))
        {
            throw new ArgumentException("Archive path must not be empty.", nameof(archivePath));
        }

        limits ??= ArchiveLimits.Default;
        limits.Validate();

        string manifestJson = ManifestSerializer.Serialize(manifest, indented: true);
        byte[] manifestBytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(manifestJson + "\n");
        if (manifestBytes.Length > limits.MaxManifestBytes)
        {
            throw new ArchiveException("manifest.json exceeds the configured manifest size limit.");
        }

        var prepared = new List<(string ArchivePath, string SourcePath, long Length)>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "manifest.json" };
        long totalBytes = manifestBytes.Length;

        foreach (PackageAsset asset in assets)
        {
            if (asset is null)
            {
                throw new ArgumentException("Asset list must not contain null entries.", nameof(assets));
            }

            if (!ZipSafety.TryNormalizeRelativeFilePath(asset.ArchivePath, out string normalized))
            {
                throw new ArchiveException($"Asset archive path is invalid: '{asset.ArchivePath}'.");
            }

            if (!names.Add(normalized))
            {
                throw new ArchiveException($"Duplicate archive entry '{normalized}'.");
            }

            if (string.IsNullOrWhiteSpace(asset.FilePath) || !File.Exists(asset.FilePath))
            {
                throw new ArchiveException($"Asset source file not found: '{asset.FilePath}'.");
            }

            long length = new FileInfo(asset.FilePath).Length;
            if (length > limits.MaxEntryBytes)
            {
                throw new ArchiveException($"Asset '{normalized}' exceeds the per-entry size limit.");
            }

            totalBytes += length;
            prepared.Add((normalized, asset.FilePath, length));
        }

        if (prepared.Count + 1 > limits.MaxEntries)
        {
            throw new ArchiveException("Package exceeds the configured entry count limit.");
        }

        if (totalBytes > limits.MaxTotalBytes)
        {
            throw new ArchiveException("Package exceeds the configured total size limit.");
        }

        foreach (SceneNode node in manifest.Nodes)
        {
            if (node.Source is not null && !names.Contains(node.Source))
            {
                throw new ArchiveException($"Manifest node '{node.Id}' references '{node.Source}', which is not included in the package.");
            }
        }

        string fullArchivePath = Path.GetFullPath(archivePath);
        string? parent = Path.GetDirectoryName(fullArchivePath);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        string tempArchivePath = fullArchivePath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            await using (var stream = new FileStream(
                tempArchivePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    await WriteBytesEntryAsync(zip, "manifest.json", manifestBytes, cancellationToken).ConfigureAwait(false);

                    foreach ((string entryPath, string sourcePath, long _) in prepared)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        ZipArchiveEntry entry = zip.CreateEntry(entryPath, CompressionLevel.Optimal);

                        await using Stream destination = entry.Open();
                        await using var source = new FileStream(
                            sourcePath,
                            FileMode.Open,
                            FileAccess.Read,
                            FileShare.Read,
                            BufferSize,
                            FileOptions.Asynchronous | FileOptions.SequentialScan);

                        await CopyLimitedAsync(source, destination, limits.MaxEntryBytes, 0, limits.MaxTotalBytes, cancellationToken, entryPath).ConfigureAwait(false);
                    }
                }

                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempArchivePath, fullArchivePath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempArchivePath);
            throw;
        }
    }

    private static async Task<string> ExtractAsync(
        string archivePath,
        string tempRoot,
        ArchiveLimits limits,
        List<ArchiveEntry> files,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            archivePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int fileCount = 0;

        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!ZipSafety.TryNormalizeEntryName(entry.FullName, out string normalized, out bool isDirectory))
            {
                throw new ArchiveException($"Unsafe archive entry name '{entry.FullName}'.");
            }

            if (isDirectory)
            {
                continue;
            }

            fileCount++;
            if (fileCount > limits.MaxEntries)
            {
                throw new ArchiveException($"Archive contains more than {limits.MaxEntries} files.");
            }

            if (!names.Add(normalized))
            {
                throw new ArchiveException($"Archive contains duplicate entry '{normalized}'.");
            }

            if (entry.Length < 0 || entry.Length > limits.MaxEntryBytes)
            {
                throw new ArchiveException($"Archive entry '{normalized}' exceeds the per-entry size limit.");
            }

            files.Add(new ArchiveEntry(normalized, entry));
        }

        string manifestEntryPath = ResolveManifestEntry(files, archivePath);
        long totalBytes = 0;

        foreach (ArchiveEntry file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string destinationPath = ToDiskPath(tempRoot, file.Path);
            if (!ZipSafety.IsWithinRoot(tempRoot, destinationPath))
            {
                throw new ArchiveException($"Archive entry '{file.Path}' would escape the extraction directory.");
            }

            string? directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            bool isManifest = string.Equals(file.Path, manifestEntryPath, StringComparison.OrdinalIgnoreCase);
            long entryLimit = isManifest ? Math.Min(limits.MaxEntryBytes, limits.MaxManifestBytes) : limits.MaxEntryBytes;

            await using Stream source = file.Entry.Open();
            await using var destination = new FileStream(
                destinationPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            totalBytes = await CopyLimitedAsync(source, destination, entryLimit, totalBytes, limits.MaxTotalBytes, cancellationToken, file.Path)
                .ConfigureAwait(false);
        }

        return manifestEntryPath;
    }

    private static string ResolveManifestEntry(List<ArchiveEntry> files, string archivePath)
    {
        ArchiveEntry? rootManifest = files.FirstOrDefault(
            f => string.Equals(f.Path, "manifest.json", StringComparison.OrdinalIgnoreCase));
        if (rootManifest is not null)
        {
            return rootManifest.Path;
        }

        List<ArchiveEntry> nested = files
            .Where(f => IsTopLevelManifestPath(f.Path))
            .ToList();

        if (nested.Count == 1)
        {
            return nested[0].Path;
        }

        if (nested.Count > 1)
        {
            throw new ArchiveException($"Archive '{Path.GetFileName(archivePath)}' contains more than one candidate manifest.json.");
        }

        throw new ArchiveException($"Archive '{Path.GetFileName(archivePath)}' does not contain manifest.json at its root or inside a single top-level folder.");
    }

    private static bool IsTopLevelManifestPath(string path)
    {
        string[] segments = path.Split('/');
        return segments.Length == 2 && string.Equals(segments[1], "manifest.json", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task WriteBytesEntryAsync(ZipArchive zip, string entryPath, byte[] bytes, CancellationToken cancellationToken)
    {
        ZipArchiveEntry entry = zip.CreateEntry(entryPath, CompressionLevel.Optimal);
        await using Stream destination = entry.Open();
        await destination.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<long> CopyLimitedAsync(
        Stream source,
        Stream destination,
        long perEntryLimit,
        long totalBefore,
        long totalLimit,
        CancellationToken cancellationToken,
        string entryName)
    {
        byte[] buffer = new byte[BufferSize];
        long entryBytes = 0;
        long total = totalBefore;

        while (true)
        {
            int read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            entryBytes += read;
            total += read;
            if (entryBytes > perEntryLimit)
            {
                throw new ArchiveException($"Archive entry '{entryName}' exceeds its uncompressed size limit.");
            }

            if (total > totalLimit)
            {
                throw new ArchiveException("Archive exceeds the total uncompressed size limit.");
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return total;
    }

    private static string CreateTempRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), "plenum", "pkg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static string ToDiskPath(string root, string archiveRelativePath)
    {
        string osRelative = archiveRelativePath.Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(root, osRelative));
    }

    private static void DeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed record ArchiveEntry(string Path, ZipArchiveEntry Entry);
}
