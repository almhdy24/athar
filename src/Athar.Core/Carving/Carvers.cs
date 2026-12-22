using System.Buffers.Binary;
using System.Text;
using Athar.Core.IO;
using Athar.Core.Ntfs;

namespace Athar.Core.Carving;

/// <summary>Result of a successful carve: exact size and the extension to use.</summary>
public sealed record CarveHit(long Size, string Extension);

/// <summary>
/// Read-ahead view of a contiguous region [start, start+length) of a source. Offsets are relative to the region.
/// Used by carvers (disk free space) and by verification (a recovered file on disk).
/// </summary>
public sealed class PagedReader
{
    private const int PageSize = 128 * 1024;
    private readonly IBlockSource _src;
    private readonly long _start;
    private readonly byte[] _page = new byte[PageSize];
    private long _pageOffset = -1;
    private int _pageLength;

    public PagedReader(IBlockSource src, long start, long length)
    {
        _src = src;
        _start = start;
        Length = Math.Max(0, Math.Min(length, src.Length - start));
    }

    public long Length { get; }

    /// <summary>Bytes from <paramref name="offset"/> to the end of the cached page (empty at/after the end).</summary>
    public ReadOnlySpan<byte> Peek(long offset)
    {
        if (offset < 0 || offset >= Length) return ReadOnlySpan<byte>.Empty;
        if (_pageOffset < 0 || offset < _pageOffset || offset >= _pageOffset + _pageLength)
        {
            int n = (int)Math.Min(PageSize, Length - offset);
            _src.ReadFully(_start + offset, _page.AsSpan(0, n));
            _pageOffset = offset;
            _pageLength = n;
        }
        int skip = (int)(offset - _pageOffset);
        return _page.AsSpan(skip, _pageLength - skip);
    }

    public int this[long offset]
    {
        get
        {
            ReadOnlySpan<byte> s = Peek(offset);
            return s.Length == 0 ? -1 : s[0];
        }
    }

    /// <summary>Copies exactly dst.Length bytes; false if the region ends first.</summary>
    public bool TryGet(long offset, Span<byte> dst)
    {
        if (offset < 0 || offset + dst.Length > Length) return false;
        int done = 0;
        while (done < dst.Length)
        {
            ReadOnlySpan<byte> s = Peek(offset + done);
            if (s.Length == 0) return false;
            int n = Math.Min(s.Length, dst.Length - done);
            s[..n].CopyTo(dst[done..]);
            done += n;
        }
        return true;
    }

    /// <summary>First offset >= from where <paramref name="pattern"/> starts, or -1.</summary>
    public long IndexOf(ReadOnlySpan<byte> pattern, long from)
    {
        while (from < Length)
        {
            ReadOnlySpan<byte> s = Peek(from);
            if (s.Length == 0) return -1;
            int idx = s.IndexOf(pattern);
            if (idx >= 0) return from + idx;
            int advance = s.Length - (pattern.Length - 1);
            if (advance <= 0) return -1; // tail shorter than the pattern: no match possible
            from += advance;
        }
        return -1;
    }
}

public interface ICarver
{
    /// <summary>Lower-case extension this carver mainly produces, e.g. "jpg".</summary>
    string Kind { get; }

    /// <summary>Cheap test on the first bytes of a candidate cluster.</summary>
    bool QuickMatch(ReadOnlySpan<byte> head);

    /// <summary>Determines the exact file size by walking the format structure; null if it is not a sound file.</summary>
    CarveHit? TryCarve(PagedReader r);
}

public static class Carvers
{
    public static readonly IReadOnlyList<ICarver> All = new ICarver[]
    {
        new JpegCarver(), new PngCarver(), new PdfCarver(), new ZipCarver(),
        new Mp4Carver(), new SevenZipCarver(), new SqliteCarver(), new BmpCarver(),
    };

    public static ICarver? ForExtension(string ext) => ext switch
    {
        "jpg" or "jpeg" => All[0],
        "png" => All[1],
        "pdf" => All[2],
        "zip" or "docx" or "xlsx" or "pptx" or "odt" or "ods" or "odp" or "jar" or "apk" or "epub" => All[3],
        "mp4" or "mov" or "m4v" or "m4a" or "3gp" => All[4],
        "7z" => All[5],
        "db" or "sqlite" or "sqlite3" => All[6],
        "bmp" => All[7],
        _ => null,
    };
}

public sealed class JpegCarver : ICarver
{
    public string Kind => "jpg";

    public bool QuickMatch(ReadOnlySpan<byte> h) => h.Length >= 4 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF;

    public CarveHit? TryCarve(PagedReader r)
    {
        long len = r.Length;
        if (len < 4 || r[0] != 0xFF || r[1] != 0xD8) return null;
        long pos = 2;
        bool sawScan = false;
        int segments = 0;

        while (pos + 2 <= len && segments++ < 20000)
        {
            if (r[pos] != 0xFF) return null;
            while (pos + 1 < len && r[pos + 1] == 0xFF) pos++; // fill bytes
            if (pos + 1 >= len) return null;
            int m = r[pos + 1];

            if (m == 0xD9) return sawScan ? new CarveHit(pos + 2, "jpg") : null;
            if (m == 0x00 || m == 0xD8) return null;
            if (m == 0x01 || (m >= 0xD0 && m <= 0xD7)) { pos += 2; continue; }

            if (pos + 4 > len) return null;
            int segLen = (r[pos + 2] << 8) | r[pos + 3];
            if (segLen < 2) return null;

            if (m == 0xDA)
            {
                sawScan = true;
                pos = SkipEntropy(r, pos + 2 + segLen);
                if (pos < 0) return null;
                continue;
            }
            pos += 2 + segLen; // APPn (EXIF thumbnails included), DQT, DHT, SOF...: skipped by declared length
        }
        return null;
    }

    private static long SkipEntropy(PagedReader r, long pos)
    {
        long len = r.Length;
        while (pos < len)
        {
            ReadOnlySpan<byte> s = r.Peek(pos);
            if (s.Length == 0) return -1;
            int idx = s.IndexOf((byte)0xFF);
            if (idx < 0) { pos += s.Length; continue; }
            pos += idx;
            int next = r[pos + 1];
            if (next < 0) return -1;
            if (next == 0x00 || (next >= 0xD0 && next <= 0xD7)) { pos += 2; continue; } // stuffed byte / restart marker
            if (next == 0xFF) { pos += 1; continue; }
            return pos; // a real marker
        }
        return -1;
    }
}

public sealed class PngCarver : ICarver
{
    private static readonly byte[] Sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    public string Kind => "png";

    public bool QuickMatch(ReadOnlySpan<byte> h) => h.Length >= 8 && h[..8].SequenceEqual(Sig);

    public CarveHit? TryCarve(PagedReader r)
    {
        long len = r.Length;
        Span<byte> head = stackalloc byte[8];
        if (!r.TryGet(0, head) || !head.SequenceEqual(Sig)) return null;
        long pos = 8;
        bool first = true;
        int chunks = 0;
        Span<byte> hdr = stackalloc byte[8];
        Span<byte> stored = stackalloc byte[4];

        while (pos + 12 <= len && chunks++ < 100000)
        {
            if (!r.TryGet(pos, hdr)) return null;
            long clen = BinaryPrimitives.ReadUInt32BigEndian(hdr);
            if (clen > 0x7FFFFFFF || pos + 12 + clen > len) return null;
            for (int i = 4; i < 8; i++)
            {
                byte c = hdr[i];
                if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))) return null;
            }
            string type = Encoding.ASCII.GetString(hdr.Slice(4, 4));
            if (first && (type != "IHDR" || clen != 13)) return null;
            first = false;

            // CRC covers type + data; a mismatch means the file is damaged or fragmented.
            uint crc = Crc32.Update(0, hdr.Slice(4, 4));
            long p = pos + 8, end = pos + 8 + clen;
            while (p < end)
            {
                ReadOnlySpan<byte> s = r.Peek(p);
                if (s.Length == 0) return null;
                int n = (int)Math.Min(s.Length, end - p);
                crc = Crc32.Update(crc, s[..n]);
                p += n;
            }
            if (!r.TryGet(end, stored) || BinaryPrimitives.ReadUInt32BigEndian(stored) != crc) return null;

            pos = end + 4;
            if (type == "IEND") return new CarveHit(pos, "png");
        }
        return null;
    }
}

public sealed class PdfCarver : ICarver
{
    private static readonly byte[] Eof = Encoding.ASCII.GetBytes("%%EOF");
    public string Kind => "pdf";

    public bool QuickMatch(ReadOnlySpan<byte> h) =>
        h.Length >= 8 && h[0] == '%' && h[1] == 'P' && h[2] == 'D' && h[3] == 'F' && h[4] == '-' && (h[5] == '1' || h[5] == '2');

    public CarveHit? TryCarve(PagedReader r)
    {
        long end = -1;
        long from = 8;
        for (int guard = 0; guard < 4096; guard++)
        {
            long e = r.IndexOf(Eof, from);
            if (e < 0) break;
            long after = e + Eof.Length;
            // include a trailing line break
            long fin = after;
            if (r[fin] == '\r') fin++;
            if (r[fin] == '\n') fin++;
            end = fin;
            if (!LooksLikeMoreOfThisFile(r, fin)) break; // linearized files and incremental updates continue here
            from = after;
        }
        return end > 0 ? new CarveHit(end, "pdf") : null;
    }

    /// <summary>True when the bytes after a %%EOF are PDF objects/xref (the file goes on) rather than other data.</summary>
    private static bool LooksLikeMoreOfThisFile(PagedReader r, long pos)
    {
        Span<byte> t = stackalloc byte[24];
        int n = 0;
        while (n < t.Length) { int b = r[pos + n]; if (b < 0) break; t[n++] = (byte)b; }
        string s = Encoding.ASCII.GetString(t[..n]);
        if (s.StartsWith("xref", StringComparison.Ordinal) || s.StartsWith("trailer", StringComparison.Ordinal)) return true;
        int i = 0;
        int digits1 = 0;
        while (i < s.Length && char.IsAsciiDigit(s[i])) { i++; digits1++; }
        if (digits1 == 0 || i >= s.Length || s[i] != ' ') return false;
        i++;
        int digits2 = 0;
        while (i < s.Length && char.IsAsciiDigit(s[i])) { i++; digits2++; }
        if (digits2 == 0 || i >= s.Length || s[i] != ' ') return false;
        return s.AsSpan(i + 1).StartsWith("obj", StringComparison.Ordinal);
    }
}

public sealed class ZipCarver : ICarver
{
    public string Kind => "zip";

    public bool QuickMatch(ReadOnlySpan<byte> h) => h.Length >= 4 && h[0] == 'P' && h[1] == 'K' && h[2] == 3 && h[3] == 4;

    private static readonly byte[] EocdSig = { (byte)'P', (byte)'K', 5, 6 };

    public CarveHit? TryCarve(PagedReader r)
    {
        Span<byte> head = stackalloc byte[4];
        if (!r.TryGet(0, head) || !QuickMatch(head)) return null;

        long from = 4;
        Span<byte> e = stackalloc byte[22];
        for (int guard = 0; guard < 100000; guard++)
        {
            long p = r.IndexOf(EocdSig, from);
            if (p < 0) return null;
            from = p + 1;
            if (!r.TryGet(p, e)) return null;
            long cdSize = BinaryPrimitives.ReadUInt32LittleEndian(e[12..]);
            long cdOff = BinaryPrimitives.ReadUInt32LittleEndian(e[16..]);
            int comment = BinaryPrimitives.ReadUInt16LittleEndian(e[20..]);
            // The central directory must end exactly where this record begins: that rejects EOCD-like bytes
            // inside stored data and nested archives, and gives the exact size.
            if (cdOff + cdSize != p) continue;
            long size = p + 22 + comment;
            if (size > r.Length) return null;
            return new CarveHit(size, Classify(r, cdOff, cdSize));
        }
        return null;
    }

    private static string Classify(PagedReader r, long cdOff, long cdSize)
    {
        if (cdSize <= 0 || cdSize > 16 * 1024 * 1024) return "zip";
        byte[] cd = new byte[cdSize];
        if (!r.TryGet(cdOff, cd)) return "zip";
        bool word = false, xl = false, ppt = false, manifest = false, android = false, mimeOdf = false;
        int pos = 0;
        while (pos + 46 <= cd.Length && cd[pos] == 'P' && cd[pos + 1] == 'K' && cd[pos + 2] == 1 && cd[pos + 3] == 2)
        {
            int n = BinaryPrimitives.ReadUInt16LittleEndian(cd.AsSpan(pos + 28));
            int m = BinaryPrimitives.ReadUInt16LittleEndian(cd.AsSpan(pos + 30));
            int k = BinaryPrimitives.ReadUInt16LittleEndian(cd.AsSpan(pos + 32));
            if (pos + 46 + n > cd.Length) break;
            string name = Encoding.UTF8.GetString(cd, pos + 46, n);
            if (name.StartsWith("word/", StringComparison.Ordinal)) word = true;
            else if (name.StartsWith("xl/", StringComparison.Ordinal)) xl = true;
            else if (name.StartsWith("ppt/", StringComparison.Ordinal)) ppt = true;
            else if (name == "META-INF/MANIFEST.MF") manifest = true;
            else if (name == "AndroidManifest.xml") android = true;
            else if (name == "mimetype") mimeOdf = true;
            pos += 46 + n + m + k;
        }
        if (word) return "docx";
        if (xl) return "xlsx";
        if (ppt) return "pptx";
        if (android) return "apk";
        if (manifest) return "jar";
        if (mimeOdf) return "odt";
        return "zip";
    }
}

public sealed class Mp4Carver : ICarver
{
    private static readonly HashSet<string> Known = new()
    {
        "ftyp", "moov", "mdat", "free", "skip", "wide", "uuid", "moof", "mfra", "styp", "sidx", "pdin", "meta", "junk", "pnot",
    };

    public string Kind => "mp4";

    public bool QuickMatch(ReadOnlySpan<byte> h) =>
        h.Length >= 12 && h[4] == 'f' && h[5] == 't' && h[6] == 'y' && h[7] == 'p';

    public CarveHit? TryCarve(PagedReader r)
    {
        long len = r.Length;
        long pos = 0;
        bool sawMoov = false, first = true;
        Span<byte> h = stackalloc byte[16];
        Span<byte> brand = stackalloc byte[4];
        string ext = "mp4";

        for (int boxes = 0; boxes < 100000 && pos + 8 <= len; boxes++)
        {
            if (!r.TryGet(pos, h[..8])) break;
            long size = BinaryPrimitives.ReadUInt32BigEndian(h);
            string type = Encoding.Latin1.GetString(h.Slice(4, 4));
            if (!Known.Contains(type)) break;
            if (first && type != "ftyp") return null;

            if (size == 1)
            {
                if (!r.TryGet(pos, h)) break;
                size = (long)BinaryPrimitives.ReadUInt64BigEndian(h[8..]);
            }
            else if (size == 0) return null; // "extends to end of file": size unknowable here
            if (size < 8) break;
            if (pos + size > len) return null; // a box that runs past the available data: the file is incomplete

            if (first)
            {
                if (r.TryGet(pos + 8, brand))
                {
                    string b = Encoding.Latin1.GetString(brand);
                    if (b.StartsWith("qt", StringComparison.Ordinal)) ext = "mov";
                    else if (b.StartsWith("M4A", StringComparison.Ordinal)) ext = "m4a";
                    else if (b.StartsWith("3g", StringComparison.Ordinal)) ext = "3gp";
                }
            }
            first = false;
            if (type == "moov") sawMoov = true;
            pos += size;
        }
        return sawMoov && pos > 8 ? new CarveHit(pos, ext) : null;
    }
}

public sealed class SevenZipCarver : ICarver
{
    public string Kind => "7z";

    public bool QuickMatch(ReadOnlySpan<byte> h) =>
        h.Length >= 6 && h[0] == '7' && h[1] == 'z' && h[2] == 0xBC && h[3] == 0xAF && h[4] == 0x27 && h[5] == 0x1C;

    public CarveHit? TryCarve(PagedReader r)
    {
        Span<byte> h = stackalloc byte[32];
        if (!r.TryGet(0, h) || !QuickMatch(h)) return null;
        // StartHeaderCRC protects the next 20 bytes: a strong validation of the signature hit.
        if (BinaryPrimitives.ReadUInt32LittleEndian(h[8..]) != Crc32.Compute(h.Slice(12, 20))) return null;
        ulong off = BinaryPrimitives.ReadUInt64LittleEndian(h[12..]);
        ulong size = BinaryPrimitives.ReadUInt64LittleEndian(h[20..]);
        if (off > (ulong)r.Length || size > (ulong)r.Length) return null;
        long total = 32 + (long)off + (long)size;
        return total <= r.Length ? new CarveHit(total, "7z") : null;
    }
}

public sealed class SqliteCarver : ICarver
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("SQLite format 3\0");
    public string Kind => "db";

    public bool QuickMatch(ReadOnlySpan<byte> h) => h.Length >= 16 && h[..16].SequenceEqual(Magic);

    public CarveHit? TryCarve(PagedReader r)
    {
        Span<byte> h = stackalloc byte[100];
        if (!r.TryGet(0, h) || !QuickMatch(h)) return null;
        int page = BinaryPrimitives.ReadUInt16BigEndian(h[16..]);
        if (page == 1) page = 65536;
        if (page < 512 || page > 65536 || (page & (page - 1)) != 0) return null;
        uint pages = BinaryPrimitives.ReadUInt32BigEndian(h[28..]);
        uint change = BinaryPrimitives.ReadUInt32BigEndian(h[24..]);
        uint validFor = BinaryPrimitives.ReadUInt32BigEndian(h[92..]);
        if (pages == 0 || change != validFor) return null; // header page count is only trustworthy when these agree
        long size = (long)pages * page;
        return size <= r.Length ? new CarveHit(size, "db") : null;
    }
}

public sealed class BmpCarver : ICarver
{
    public string Kind => "bmp";

    public bool QuickMatch(ReadOnlySpan<byte> h) =>
        h.Length >= 26 && h[0] == 'B' && h[1] == 'M' && h[6] == 0 && h[7] == 0 && h[8] == 0 && h[9] == 0;

    public CarveHit? TryCarve(PagedReader r)
    {
        Span<byte> h = stackalloc byte[26];
        if (!r.TryGet(0, h) || !QuickMatch(h)) return null;
        long size = BinaryPrimitives.ReadUInt32LittleEndian(h[2..]);
        long dataOff = BinaryPrimitives.ReadUInt32LittleEndian(h[10..]);
        uint dib = BinaryPrimitives.ReadUInt32LittleEndian(h[14..]);
        if (dib is not (12 or 40 or 52 or 56 or 64 or 108 or 124)) return null;
        if (dataOff < 14 + dib || dataOff >= size || size < 26 || size > r.Length) return null;
        return new CarveHit(size, "bmp");
    }
}
