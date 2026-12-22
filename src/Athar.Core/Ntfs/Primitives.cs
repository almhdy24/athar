using System.Numerics;
using Athar.Core.IO;
using Athar.Core.Model;

namespace Athar.Core.Ntfs;

/// <summary>A run of clusters. Lcn &lt; 0 = sparse.</summary>
public readonly record struct DataRun(long Lcn, long Length)
{
    public bool IsSparse => Lcn < 0;
}

public static class DataRunDecoder
{
    public const int MaxRuns = 4_000_000;

    /// <summary>
    /// Decodes an NTFS mapping-pairs array. Returns false if the structure is invalid; runs decoded before the
    /// error are kept in <paramref name="runs"/> so callers can still report partial information.
    /// </summary>
    public static bool TryDecode(ReadOnlySpan<byte> data, long totalClusters, List<DataRun> runs)
    {
        long lcn = 0;
        int pos = 0;
        while (pos < data.Length)
        {
            byte header = data[pos++];
            if (header == 0) return true;

            int lenSize = header & 0x0F;
            int offSize = header >> 4;
            if (lenSize == 0 || lenSize > 8 || offSize > 8) return false;
            if (pos + lenSize + offSize > data.Length) return false;

            ulong len = 0;
            for (int i = 0; i < lenSize; i++) len |= (ulong)data[pos + i] << (8 * i);
            pos += lenSize;
            if (len == 0 || len > (ulong)totalClusters) return false;
            long length = (long)len;

            if (offSize == 0)
            {
                runs.Add(new DataRun(-1, length));
            }
            else
            {
                ulong raw = 0;
                for (int i = 0; i < offSize; i++) raw |= (ulong)data[pos + i] << (8 * i);
                if (offSize < 8 && (data[pos + offSize - 1] & 0x80) != 0) raw |= ulong.MaxValue << (8 * offSize);
                pos += offSize;
                long delta = unchecked((long)raw);
                long next;
                try { next = checked(lcn + delta); } catch (OverflowException) { return false; }
                if (next < 0 || next > totalClusters || length > totalClusters - next) return false;
                lcn = next;
                runs.Add(new DataRun(lcn, length));
            }
            if (runs.Count > MaxRuns) return false;
        }
        return true;
    }
}

/// <summary>An ordered list of extents addressed as one virtual byte stream (sparse extents read as zeros).</summary>
public sealed class ExtentMap
{
    private readonly Extent[] _extents;
    private readonly long[] _starts; // virtual start of each extent

    public ExtentMap(IEnumerable<Extent> extents)
    {
        _extents = extents.Where(e => e.Length > 0).ToArray();
        _starts = new long[_extents.Length];
        long acc = 0;
        for (int i = 0; i < _extents.Length; i++) { _starts[i] = acc; acc += _extents[i].Length; }
        Length = acc;
    }

    public long Length { get; }

    public static ExtentMap FromRuns(IEnumerable<DataRun> runs, int bytesPerCluster)
        => new(runs.Select(r => new Extent(r.IsSparse ? -1 : r.Lcn * bytesPerCluster, r.Length * bytesPerCluster)));

    /// <summary>Reads from the virtual stream; returns bytes produced (clamped to Length).</summary>
    public int Read(IBlockSource src, long virtualOffset, Span<byte> dst)
    {
        if (virtualOffset < 0 || virtualOffset >= Length || dst.Length == 0) return 0;
        int total = (int)Math.Min(dst.Length, Length - virtualOffset);
        int done = 0;

        int idx = Array.BinarySearch(_starts, virtualOffset);
        if (idx < 0) idx = ~idx - 1;

        while (done < total && idx < _extents.Length)
        {
            Extent e = _extents[idx];
            long inExtent = virtualOffset + done - _starts[idx];
            int n = (int)Math.Min(total - done, e.Length - inExtent);
            Span<byte> part = dst.Slice(done, n);
            if (e.IsSparse) part.Clear();
            else src.ReadFully(e.DiskOffset + inExtent, part);
            done += n;
            idx++;
        }
        return done;
    }
}

public static class Crc32
{
    private static readonly uint[] Table = Build();

    private static uint[] Build()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[i] = c;
        }
        return t;
    }

    public static uint Update(uint crc, ReadOnlySpan<byte> data)
    {
        uint c = ~crc;
        foreach (byte b in data) c = Table[(c ^ b) & 0xFF] ^ (c >> 8);
        return ~c;
    }

    public static uint Compute(ReadOnlySpan<byte> data) => Update(0, data);
}

/// <summary>Cluster allocation bitmap ($Bitmap). Bits outside the volume count as allocated.</summary>
public sealed class ClusterBitmap
{
    private readonly byte[] _bits;
    private readonly long _total;

    public ClusterBitmap(byte[] bits, long totalClusters)
    {
        _bits = bits;
        _total = totalClusters;
    }

    public long TotalClusters => _total;

    public bool IsAllocated(long lcn)
    {
        if (lcn < 0 || lcn >= _total) return true;
        long byteIdx = lcn >> 3;
        if (byteIdx >= _bits.Length) return true;
        return (_bits[byteIdx] & (1 << (int)(lcn & 7))) != 0;
    }

    public long CountAllocated(long lcn, long length)
    {
        long count = 0;
        long end = lcn + length;
        long c = lcn;
        while (c < end && (c & 7) != 0) { if (IsAllocated(c)) count++; c++; }
        while (c + 8 <= end)
        {
            long bi = c >> 3;
            if (c + 8 <= _total && bi < _bits.Length) count += BitOperations.PopCount(_bits[bi]);
            else for (long k = c; k < c + 8; k++) if (IsAllocated(k)) count++;
            c += 8;
        }
        while (c < end) { if (IsAllocated(c)) count++; c++; }
        return count;
    }

    /// <summary>Maximal runs of free clusters, in ascending order.</summary>
    public IEnumerable<(long StartLcn, long Length)> FreeRuns()
    {
        long start = -1;
        long c = 0;
        while (c < _total)
        {
            long bi = c >> 3;
            if ((c & 7) == 0 && bi < _bits.Length && _bits[bi] == 0xFF && c + 8 <= _total)
            {
                if (start >= 0) { yield return (start, c - start); start = -1; }
                c += 8;
                continue;
            }
            if ((c & 7) == 0 && bi < _bits.Length && _bits[bi] == 0x00 && c + 8 <= _total)
            {
                if (start < 0) start = c;
                c += 8;
                continue;
            }
            if (IsAllocated(c))
            {
                if (start >= 0) { yield return (start, c - start); start = -1; }
            }
            else if (start < 0) start = c;
            c++;
        }
        if (start >= 0) yield return (start, _total - start);
    }
}
