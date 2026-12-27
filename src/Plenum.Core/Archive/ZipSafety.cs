using System;
using System.IO;
using System.Text;

namespace Plenum.Core.Archive;

internal static class ZipSafety
{
    public static bool TryNormalizeEntryName(string raw, out string normalized, out bool isDirectory)
    {
        normalized = "";
        isDirectory = false;

        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 512)
        {
            return false;
        }

        string unified = raw.Replace('\\', '/');
        if (unified[0] == '/')
        {
            return false;
        }

        if (unified.EndsWith('/'))
        {
            isDirectory = true;
            unified = unified.TrimEnd('/');
            if (unified.Length == 0)
            {
                return false;
            }
        }

        string[] segments = unified.Split('/');
        foreach (string segment in segments)
        {
            if (!IsSafeSegment(segment))
            {
                return false;
            }
        }

        normalized = unified;
        return true;
    }

    public static bool TryNormalizeRelativeFilePath(string raw, out string normalized)
    {
        if (!TryNormalizeEntryName(raw, out normalized, out bool isDirectory) || isDirectory)
        {
            normalized = "";
            return false;
        }

        return true;
    }

    public static bool IsWithinRoot(string rootFullPath, string candidateFullPath)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootFullPath));
        string candidate = Path.GetFullPath(candidateFullPath);
        StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!candidate.StartsWith(root, comparison))
        {
            return false;
        }

        return candidate.Length == root.Length || candidate[root.Length] == Path.DirectorySeparatorChar || candidate[root.Length] == Path.AltDirectorySeparatorChar;
    }

    public static bool HasZipMagic(string path)
    {
        Span<byte> header = stackalloc byte[4];
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length < 4)
        {
            return false;
        }

        int read = stream.Read(header);
        if (read < 4)
        {
            return false;
        }

        // Local file header, empty archive, or spanned archive.
        return (header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04) ||
               (header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x05 && header[3] == 0x06) ||
               (header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x07 && header[3] == 0x08);
    }

    private static bool IsSafeSegment(string segment)
    {
        if (segment.Length == 0 || segment == "." || segment == ".." || segment.Length > 200)
        {
            return false;
        }

        if (segment.EndsWith('.') || segment.EndsWith(' '))
        {
            return false;
        }

        foreach (char c in segment)
        {
            if (char.IsControl(c) || c == ':' || c == '"' || c == '<' || c == '>' || c == '|' || c == '?' || c == '*')
            {
                return false;
            }
        }

        return !IsReservedDeviceName(segment);
    }

    private static bool IsReservedDeviceName(string segment)
    {
        string stem = segment;
        int dot = stem.IndexOf('.');
        if (dot >= 0)
        {
            stem = stem[..dot];
        }

        stem = stem.TrimEnd(' ');
        if (stem.Length == 0)
        {
            return false;
        }

        return IsReserved(stem, "CON") || IsReserved(stem, "PRN") || IsReserved(stem, "AUX") || IsReserved(stem, "NUL") ||
               (stem.Length == 4 && (IsReserved(stem[..3], "COM") || IsReserved(stem[..3], "LPT")) && char.IsAsciiDigit(stem[3]));
    }

    private static bool IsReserved(string stem, string name) => string.Equals(stem, name, StringComparison.OrdinalIgnoreCase);
}
