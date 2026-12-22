using System.Buffers.Binary;
using System.Text;

namespace Athar.Core.Ntfs;

public sealed class FileNameInfo
{
    public long ParentRecord { get; init; }
    public ushort ParentSequence { get; init; }
    public string Name { get; init; } = "";
    public byte Namespace { get; init; }          // 0 POSIX, 1 Win32, 2 DOS (8.3), 3 Win32+DOS
    public long RealSize { get; init; }
    public uint Flags { get; init; }
}

public sealed class StandardInfo
{
    public DateTime? Created { get; init; }
    public DateTime? Modified { get; init; }
    public DateTime? Accessed { get; init; }
    public uint FileAttributes { get; init; }
}

public sealed class DataAttribute
{
    public bool NonResident { get; init; }
    public ushort Flags { get; init; }
    public long StartVcn { get; init; }
    public long LastVcn { get; init; }
    public long AllocatedSize { get; init; }
    public long RealSize { get; init; }
    public long InitializedSize { get; init; }
    public byte[]? Resident { get; init; }
    public byte[]? RunBytes { get; init; }
}

public sealed class AttrListEntry
{
    public uint Type { get; init; }
    public byte NameLength { get; init; }
    public long StartVcn { get; init; }
    public long Record { get; init; }
    public ushort Sequence { get; init; }
}

/// <summary>
/// A parsed MFT file record. Parsing is defensive: every offset is bounds-checked and corrupt input yields null,
/// never an exception.
/// </summary>
public sealed class MftRecord
{
    public const uint AttrStandardInformation = 0x10;
    public const uint AttrAttributeList = 0x20;
    public const uint AttrFileName = 0x30;
    public const uint AttrData = 0x80;
    public const uint AttrEnd = 0xFFFFFFFF;

    public long Number { get; init; }
    public ushort Sequence { get; init; }
    public bool InUse { get; init; }
    public bool IsDirectory { get; init; }
    /// <summary>Record number of the base record when this is an extension record, otherwise 0.</summary>
    public long BaseRecord { get; init; }
    public bool IsExtension => BaseRecord != 0;

    public List<FileNameInfo> Names { get; } = new();
    public StandardInfo? Info { get; set; }
    /// <summary>Unnamed $DATA attributes found in this record (one per fragment).</summary>
    public List<DataAttribute> Data { get; } = new();
    public bool HasNamedData { get; set; }
    public List<AttrListEntry>? AttributeList { get; set; }
    public DataAttribute? AttributeListAttr { get; set; }

    /// <summary>Best display name: Win32 names win over 8.3 DOS names.</summary>
    public FileNameInfo? BestName
    {
        get
        {
            FileNameInfo? best = null;
            int bestRank = -1;
            foreach (var n in Names)
            {
                int rank = n.Namespace switch { 1 or 3 => 3, 0 => 2, _ => 1 }; // Win32 > POSIX > DOS 8.3
                if (rank > bestRank) { best = n; bestRank = rank; }
            }
            return best;
        }
    }

    private static DateTime? FromFileTime(long ft)
    {
        if (ft <= 0 || ft > 2650467743999999999L) return null;
        return DateTime.FromFileTimeUtc(ft);
    }

    private static bool Fits(int start, long len, int limit) => start >= 0 && len >= 0 && start + len <= limit;

    /// <summary>
    /// Parses one record. <paramref name="buf"/> is modified in place (update-sequence fixups are applied).
    /// Returns null for anything that is not a sound FILE record.
    /// </summary>
    public static MftRecord? Parse(Span<byte> buf, long number)
    {
        int size = buf.Length;
        if (size < 48) return null;
        if (buf[0] != (byte)'F' || buf[1] != (byte)'I' || buf[2] != (byte)'L' || buf[3] != (byte)'E') return null;

        // --- update sequence fixups (undo the torn-write protection) ---
        int usaOffset = BinaryPrimitives.ReadUInt16LittleEndian(buf[4..]);
        int usaCount = BinaryPrimitives.ReadUInt16LittleEndian(buf[6..]);
        if (usaCount < 2 || usaCount - 1 > size / 512) return null;
        if (!Fits(usaOffset, usaCount * 2, size)) return null;
        ushort usn = BinaryPrimitives.ReadUInt16LittleEndian(buf[usaOffset..]);
        for (int i = 1; i < usaCount; i++)
        {
            int end = i * 512 - 2;
            if (end + 2 > size) return null;
            if (BinaryPrimitives.ReadUInt16LittleEndian(buf[end..]) != usn) return null; // torn record
            buf[end] = buf[usaOffset + 2 * i];
            buf[end + 1] = buf[usaOffset + 2 * i + 1];
        }

        int attrOffset = BinaryPrimitives.ReadUInt16LittleEndian(buf[0x14..]);
        ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(buf[0x16..]);
        int bytesInUse = (int)BinaryPrimitives.ReadUInt32LittleEndian(buf[0x18..]);
        if (bytesInUse < 0x18 || bytesInUse > size || attrOffset < 0x18 || attrOffset >= bytesInUse) return null;

        ulong baseRef = BinaryPrimitives.ReadUInt64LittleEndian(buf[0x20..]);
        var rec = new MftRecord
        {
            Number = number,
            Sequence = BinaryPrimitives.ReadUInt16LittleEndian(buf[0x10..]),
            InUse = (flags & 0x01) != 0,
            IsDirectory = (flags & 0x02) != 0,
            BaseRecord = (long)(baseRef & 0x0000FFFFFFFFFFFFUL),
        };

        int pos = attrOffset;
        int guard = 0;
        while (pos + 8 <= bytesInUse && guard++ < 256)
        {
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(buf[pos..]);
            if (type == AttrEnd) break;
            int len = (int)BinaryPrimitives.ReadUInt32LittleEndian(buf[(pos + 4)..]);
            if (len < 0x18 || (len & 7) != 0 || len > bytesInUse - pos) break; // (no pos+len: that can overflow)

            ReadOnlySpan<byte> a = buf.Slice(pos, len);
            bool nonResident = a[8] != 0;
            int nameLen = a[9];
            ushort attrFlags = BinaryPrimitives.ReadUInt16LittleEndian(a[12..]);

            if (type == AttrStandardInformation || type == AttrFileName || type == AttrData || type == AttrAttributeList)
            {
                if (!nonResident) ParseResident(rec, type, a, nameLen, attrFlags);
                else ParseNonResident(rec, type, a, nameLen, attrFlags);
            }
            pos += len;
        }
        return rec;
    }

    private static void ParseResident(MftRecord rec, uint type, ReadOnlySpan<byte> a, int nameLen, ushort attrFlags)
    {
        int contentLen = (int)BinaryPrimitives.ReadUInt32LittleEndian(a[0x10..]);
        int contentOff = BinaryPrimitives.ReadUInt16LittleEndian(a[0x14..]);
        if (!Fits(contentOff, contentLen, a.Length)) return;
        ReadOnlySpan<byte> c = a.Slice(contentOff, contentLen);

        switch (type)
        {
            case AttrStandardInformation when c.Length >= 0x24:
                rec.Info = new StandardInfo
                {
                    Created = FromFileTime(BinaryPrimitives.ReadInt64LittleEndian(c)),
                    Modified = FromFileTime(BinaryPrimitives.ReadInt64LittleEndian(c[8..])),
                    Accessed = FromFileTime(BinaryPrimitives.ReadInt64LittleEndian(c[0x18..])),
                    FileAttributes = BinaryPrimitives.ReadUInt32LittleEndian(c[0x20..]),
                };
                break;

            case AttrFileName when c.Length >= 0x42:
            {
                int chars = c[0x40];
                if (0x42 + chars * 2 > c.Length) break;
                ulong parent = BinaryPrimitives.ReadUInt64LittleEndian(c);
                rec.Names.Add(new FileNameInfo
                {
                    ParentRecord = (long)(parent & 0x0000FFFFFFFFFFFFUL),
                    ParentSequence = (ushort)(parent >> 48),
                    RealSize = BinaryPrimitives.ReadInt64LittleEndian(c[0x30..]),
                    Flags = BinaryPrimitives.ReadUInt32LittleEndian(c[0x38..]),
                    Namespace = c[0x41],
                    Name = Encoding.Unicode.GetString(c.Slice(0x42, chars * 2)),
                });
                break;
            }

            case AttrData:
                if (nameLen != 0) { rec.HasNamedData = true; break; }
                rec.Data.Add(new DataAttribute
                {
                    NonResident = false,
                    Flags = attrFlags,
                    RealSize = contentLen,
                    InitializedSize = contentLen,
                    AllocatedSize = contentLen,
                    Resident = c.ToArray(),
                });
                break;

            case AttrAttributeList:
                rec.AttributeList = ParseAttributeList(c);
                break;
        }
    }

    private static void ParseNonResident(MftRecord rec, uint type, ReadOnlySpan<byte> a, int nameLen, ushort attrFlags)
    {
        if (a.Length < 0x40) return;
        int runOff = BinaryPrimitives.ReadUInt16LittleEndian(a[0x20..]);
        if (runOff < 0x40 || runOff > a.Length) return;
        var attr = new DataAttribute
        {
            NonResident = true,
            Flags = attrFlags,
            StartVcn = BinaryPrimitives.ReadInt64LittleEndian(a[0x10..]),
            LastVcn = BinaryPrimitives.ReadInt64LittleEndian(a[0x18..]),
            AllocatedSize = BinaryPrimitives.ReadInt64LittleEndian(a[0x28..]),
            RealSize = BinaryPrimitives.ReadInt64LittleEndian(a[0x30..]),
            InitializedSize = BinaryPrimitives.ReadInt64LittleEndian(a[0x38..]),
            RunBytes = a[runOff..].ToArray(),
        };

        if (type == AttrData)
        {
            if (nameLen != 0) rec.HasNamedData = true;
            else rec.Data.Add(attr);
        }
        else if (type == AttrAttributeList)
        {
            rec.AttributeListAttr = attr;
        }
    }

    /// <summary>Parses $ATTRIBUTE_LIST content (resident, or read from disk when non-resident).</summary>
    public static List<AttrListEntry> ParseAttributeList(ReadOnlySpan<byte> c)
    {
        var list = new List<AttrListEntry>();
        int pos = 0;
        while (pos + 0x1A <= c.Length && list.Count < 100_000)
        {
            int recLen = BinaryPrimitives.ReadUInt16LittleEndian(c[(pos + 4)..]);
            if (recLen < 0x1A || pos + recLen > c.Length) break;
            ulong fileRef = BinaryPrimitives.ReadUInt64LittleEndian(c[(pos + 0x10)..]);
            list.Add(new AttrListEntry
            {
                Type = BinaryPrimitives.ReadUInt32LittleEndian(c[pos..]),
                NameLength = c[pos + 6],
                StartVcn = BinaryPrimitives.ReadInt64LittleEndian(c[(pos + 8)..]),
                Record = (long)(fileRef & 0x0000FFFFFFFFFFFFUL),
                Sequence = (ushort)(fileRef >> 48),
            });
            pos += recLen;
        }
        return list;
    }
}
