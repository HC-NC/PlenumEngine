using System;

namespace Plenum.Core.Archive;

/// <summary>Raised when a package archive is malformed, unsafe, oversized, or has an invalid manifest.</summary>
public sealed class ArchiveException : Exception
{
    public ArchiveException(string message)
        : base(message)
    {
    }

    public ArchiveException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
