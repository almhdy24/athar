using System.Buffers;

namespace Athar.Core.IO;

/// <summary>Raised when too many sectors are unreadable: the disk is failing and should be imaged first.</summary>
public sealed class DiskUnreadableException : IOException
{
    public DiskUnreadableException(string message) : base(message) { }
}

/// <summary>Thread-safe record of unreadable sectors. A sector is never read twice once it failed.</summary>
public sealed class BadRegionLog
{
    private readonly object _gate = new();
    private readonly HashSet<long> _starts = new();
    private readonly List<(long Offset, int Length)> _regions = new();

    public BadRegionLog(int maxBadSectors = 2048) => MaxBadSectors = maxBadSectors;

    public int MaxBadSectors { get; }

    public int Count { get { lock (_gate) return _regions.Count; } }

    public bool IsKnownBad(long sectorOffset) { lock (_gate) return _starts.Contains(sectorOffset); }

    public void Add(long sectorOffset, int length)
    {
        lock (_gate)
        {
            if (!_starts.Add(sectorOffset)) return;
            _regions.Add((sectorOffset, length));
            if (_regions.Count > MaxBadSectors)
                throw new DiskUnreadableException(
                    $"Too many unreadable sectors ({_regions.Count}). The disk is failing; image it first or stop using it.");
        }
    }

    public IReadOnlyList<(long Offset, int Length)> Snapshot()
    {
        lock (_gate) return _regions.ToArray();
    }
}

/// <summary>A read-only random-access view of a disk, volume or image. Unreadable sectors read back as zeros and are logged.</summary>
public interface IBlockSource : IDisposable
{
    long Length { get; }
    string Description { get; }
    BadRegionLog BadRegions { get; }

    /// <summary>
    /// Reads up to <paramref name="buffer"/>.Length bytes. Returns fewer only at the end of the device.
    /// Never writes to the device. Unreadable sectors are zero-filled and recorded in <see cref="BadRegions"/>.
    /// </summary>
    int Read(long offset, Span<byte> buffer);
}

public static class BlockSourceExtensions
{
    /// <summary>Reads exactly buffer.Length bytes; anything past the end of the device is zero. Returns true if complete.</summary>
    public static bool ReadFully(this IBlockSource src, long offset, Span<byte> buffer)
    {
        int n = src.Read(offset, buffer);
        if (n < buffer.Length) buffer[n..].Clear();
        return n == buffer.Length;
    }
}

/// <summary>
/// Shared logic: fast path = one large read; on I/O error fall back to sector-by-sector, zero-filling and logging
/// the unreadable sectors. Subclasses only implement the raw read.
/// </summary>
public abstract class BlockSourceBase : IBlockSource
{
    protected BlockSourceBase(BadRegionLog? log = null) => BadRegions = log ?? new BadRegionLog();

    public abstract long Length { get; }
    public abstract string Description { get; }
    public BadRegionLog BadRegions { get; }

    /// <summary>Granularity used for the sector-by-sector fallback.</summary>
    protected virtual int SectorSize => 512;

    /// <summary>May throw <see cref="IOException"/> for unreadable data. Returns 0 at/after the end of the device.</summary>
    protected abstract int ReadRaw(long offset, Span<byte> buffer);

    public int Read(long offset, Span<byte> buffer)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        long length = Length;
        if (buffer.Length == 0 || offset >= length) return 0;
        int want = (int)Math.Min(buffer.Length, length - offset);
        Span<byte> dst = buffer[..want];

        try
        {
            int done = 0;
            while (done < want)
            {
                int n = ReadRaw(offset + done, dst[done..]);
                if (n <= 0) break;
                done += n;
            }
            return done;
        }
        catch (DiskUnreadableException) { throw; }
        catch (IOException)
        {
            return ReadBySector(offset, dst);
        }
    }

    private int ReadBySector(long offset, Span<byte> dst)
    {
        int s = SectorSize;
        long end = offset + dst.Length;
        long first = offset / s * s;
        byte[] tmp = ArrayPool<byte>.Shared.Rent(s);
        try
        {
            for (long pos = first; pos < end; pos += s)
            {
                Span<byte> sec = tmp.AsSpan(0, s);
                sec.Clear();
                if (BadRegions.IsKnownBad(pos))
                {
                    // known bad: stays zero, never touch the disk again
                }
                else
                {
                    try
                    {
                        int n = ReadRaw(pos, sec);
                        if (n < s) sec[Math.Max(n, 0)..].Clear();
                    }
                    catch (DiskUnreadableException) { throw; }
                    catch (IOException)
                    {
                        sec.Clear();
                        BadRegions.Add(pos, s);
                    }
                }
                long copyFrom = Math.Max(pos, offset);
                long copyTo = Math.Min(pos + s, end);
                sec.Slice((int)(copyFrom - pos), (int)(copyTo - copyFrom))
                   .CopyTo(dst.Slice((int)(copyFrom - offset)));
            }
            return dst.Length;
        }
        finally { ArrayPool<byte>.Shared.Return(tmp); }
    }

    public virtual void Dispose() { }
}

/// <summary>A disk image (or any file) opened strictly read-only.</summary>
public sealed class FileImageSource : BlockSourceBase
{
    private readonly Microsoft.Win32.SafeHandles.SafeFileHandle _handle;
    private readonly long _length;
    private readonly string _path;

    public FileImageSource(string path, BadRegionLog? log = null) : base(log)
    {
        _path = path;
        _handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, FileOptions.RandomAccess);
        _length = RandomAccess.GetLength(_handle);
    }

    public override long Length => _length;
    public override string Description => _path;

    protected override int ReadRaw(long offset, Span<byte> buffer) => RandomAccess.Read(_handle, buffer, offset);

    public override void Dispose() => _handle.Dispose();
}

/// <summary>A window [offset, offset+length) of another source (e.g. one partition of a whole-disk image).</summary>
public sealed class SliceSource : IBlockSource
{
    private readonly IBlockSource _inner;
    private readonly long _offset;

    public SliceSource(IBlockSource inner, long offset, long length)
    {
        _inner = inner;
        _offset = offset;
        Length = Math.Max(0, Math.Min(length, inner.Length - offset));
    }

    public long Length { get; }
    public string Description => _inner.Description;
    public BadRegionLog BadRegions => _inner.BadRegions;

    public int Read(long offset, Span<byte> buffer)
    {
        if (offset >= Length) return 0;
        int want = (int)Math.Min(buffer.Length, Length - offset);
        return _inner.Read(_offset + offset, buffer[..want]);
    }

    public void Dispose() { /* the inner source is owned by the caller */ }
}
