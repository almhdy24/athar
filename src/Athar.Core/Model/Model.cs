namespace Athar.Core.Model;

/// <summary>How likely the file is to come back intact. Derived from facts, never guessed.</summary>
public enum Chance { Lost = 0, Low = 1, Medium = 2, High = 3 }

public enum ChanceReason
{
    None,
    NotProbed,          // clusters are free but content was not inspected
    ContentVerified,    // clusters free and the content header looks right (or structure was validated)
    ResidentData,       // tiny file stored inside the MFT record
    PartlyOverwritten,  // some clusters now belong to another file
    MostlyOverwritten,  // half or more clusters now belong to another file
    WipedContent,       // first cluster is all zeros: typical of SSD TRIM / secure erase
    HeaderMismatch,     // content does not look like its extension
    Unsupported,        // compressed / encrypted NTFS stream
    BrokenMap,          // data runs are damaged or incomplete
}

public enum FileCategory { Images, Documents, Video, Audio, Archives, Other }

public enum ItemSource { Mft, Carved }

public enum FileSystemKind { Unknown, Ntfs, Fat12, Fat16, Fat32, ExFat, BitLocker, ReFS }

/// <summary>A contiguous byte range on the source device. DiskOffset &lt; 0 means a sparse (all-zero) range.</summary>
public readonly record struct Extent(long DiskOffset, long Length)
{
    public bool IsSparse => DiskOffset < 0;
}

/// <summary>One file that can possibly be recovered (from the MFT, or carved by content).</summary>
public sealed class RecoverableItem
{
    public int Id { get; set; }
    public ItemSource Source { get; init; }

    public long RecordNumber { get; init; } = -1;
    public ushort Sequence { get; init; }

    public string Name { get; set; } = "";
    /// <summary>Original folder, e.g. \Users\Ali\Documents (no drive letter). Empty when unknown.</summary>
    public string Folder { get; set; } = "";
    /// <summary>Lower-case extension without the dot, or "".</summary>
    public string Extension { get; init; } = "";

    public long Size { get; init; }
    public long InitializedSize { get; init; }
    public DateTime? ModifiedUtc { get; init; }
    public DateTime? CreatedUtc { get; init; }

    public Extent[] Extents { get; init; } = Array.Empty<Extent>();
    public byte[]? ResidentData { get; init; }

    public FileCategory Category { get; init; }
    public Chance Chance { get; set; }
    public ChanceReason Reason { get; set; }
    /// <summary>Share (0..1) of the file's clusters that currently belong to another file.</summary>
    public double ReusedRatio { get; set; }

    /// <summary>For MFT items: the parent directory, used to build <see cref="Folder"/>.</summary>
    public long ParentRecord { get; init; } = -1;
    public ushort ParentSequence { get; init; }

    /// <summary>For carved items: how the size was determined, e.g. "jpg".</summary>
    public string? CarvedKind { get; init; }

    public bool IsNoise { get; set; }

    public string FullPath => string.IsNullOrEmpty(Folder) ? Name : Folder.TrimEnd('\\') + "\\" + Name;
}

public enum ScanPhase { Opening, ReadingIndex, Analysing, DeepScan, Done }

public readonly record struct ScanProgress(ScanPhase Phase, double Fraction, long ItemsFound, string Message);

public enum RecoveryStatus { Verified, Unverified, Suspect, Failed }

public sealed class RecoveryItemResult
{
    public required RecoverableItem Item { get; init; }
    public RecoveryStatus Status { get; set; }
    public string Message { get; set; } = "";
    public string? OutputPath { get; set; }
}

public readonly record struct RecoveryProgress(int Done, int Total, long BytesWritten, string CurrentName);
