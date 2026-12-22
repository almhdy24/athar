using System.Buffers.Binary;
using System.Text;
using Athar.Core.Model;

namespace Athar.Core.Ntfs;

public static class FileSystemDetector
{
    /// <summary>Identifies the file system from the first sector of a volume.</summary>
    public static FileSystemKind Detect(ReadOnlySpan<byte> boot)
    {
        if (boot.Length < 512) return FileSystemKind.Unknown;
        if (Has(boot, 3, "NTFS    ")) return FileSystemKind.Ntfs;
        if (Has(boot, 3, "-FVE-FS-")) return FileSystemKind.BitLocker;
        if (Has(boot, 3, "EXFAT   ")) return FileSystemKind.ExFat;
        if (boot[3] == (byte)'R' && boot[4] == (byte)'e' && boot[5] == (byte)'F' && boot[6] == (byte)'S')
            return FileSystemKind.ReFS;
        if (Has(boot, 0x52, "FAT32   ")) return FileSystemKind.Fat32;
        if (Has(boot, 0x36, "FAT16   ")) return FileSystemKind.Fat16;
        if (Has(boot, 0x36, "FAT12   ")) return FileSystemKind.Fat12;
        return FileSystemKind.Unknown;
    }

    private static bool Has(ReadOnlySpan<byte> b, int at, string text)
    {
        if (at + text.Length > b.Length) return false;
        for (int i = 0; i < text.Length; i++) if (b[at + i] != (byte)text[i]) return false;
        return true;
    }
}

/// <summary>Volume geometry parsed from the NTFS boot sector. Nothing is hard-coded: every size comes from here.</summary>
public sealed class NtfsGeometry
{
    public int BytesPerSector { get; init; }
    public int SectorsPerCluster { get; init; }
    public int BytesPerCluster => BytesPerSector * SectorsPerCluster;
    public long TotalSectors { get; init; }
    public long TotalClusters => TotalSectors / SectorsPerCluster;
    public long MftLcn { get; init; }
    public long MftMirrorLcn { get; init; }
    public int FileRecordSize { get; init; }
    public long SerialNumber { get; init; }
    public long VolumeBytes => TotalSectors * BytesPerSector;

    public static NtfsGeometry? TryParse(ReadOnlySpan<byte> b, long deviceLength, out string? error)
    {
        error = null;
        if (b.Length < 512 || FileSystemDetector.Detect(b) != FileSystemKind.Ntfs)
        {
            error = "Not an NTFS boot sector";
            return null;
        }

        int bps = BinaryPrimitives.ReadUInt16LittleEndian(b[0x0B..]);
        if (bps < 512 || bps > 4096 || (bps & (bps - 1)) != 0) { error = "Bad bytes-per-sector"; return null; }

        int spcRaw = b[0x0D];
        int spc = spcRaw <= 0x80 ? spcRaw : 1 << (256 - spcRaw);
        if (spc <= 0 || (spc & (spc - 1)) != 0 || (long)spc * bps > 2 * 1024 * 1024) { error = "Bad sectors-per-cluster"; return null; }

        long totalSectors = BinaryPrimitives.ReadInt64LittleEndian(b[0x28..]);
        if (totalSectors <= 0) { error = "Bad total sectors"; return null; }
        // A truncated image may be smaller than the volume it describes; that is allowed (partial results are still
        // useful). NtfsVolume clamps every structure it allocates to what the device really holds.
        if (deviceLength > 0 && totalSectors > long.MaxValue / bps) { error = "Bad total sectors"; return null; }

        long mftLcn = BinaryPrimitives.ReadInt64LittleEndian(b[0x30..]);
        long mirrLcn = BinaryPrimitives.ReadInt64LittleEndian(b[0x38..]);
        long bpc = (long)spc * bps;
        long totalClusters = totalSectors / spc;
        if (mftLcn <= 0 || mftLcn >= totalClusters) { error = "MFT location is outside the volume"; return null; }

        sbyte frs = (sbyte)b[0x40];
        long recSize = frs > 0 ? frs * bpc : 1L << -frs;
        if (recSize < 512 || recSize > 65536 || (recSize & (recSize - 1)) != 0) { error = "Bad file-record size"; return null; }

        return new NtfsGeometry
        {
            BytesPerSector = bps,
            SectorsPerCluster = spc,
            TotalSectors = totalSectors,
            MftLcn = mftLcn,
            MftMirrorLcn = mirrLcn,
            FileRecordSize = (int)recSize,
            SerialNumber = BinaryPrimitives.ReadInt64LittleEndian(b[0x48..]),
        };
    }
}
