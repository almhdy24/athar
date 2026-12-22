using System.Buffers.Binary;
using System.Text;

namespace Athar.Tests;

/// <summary>Builds syntactically valid NTFS FILE records (with update-sequence protection) for parser tests and fuzzing.</summary>
internal sealed class RecordBuilder
{
    private readonly List<byte[]> _attrs = new();
    public ushort Sequence = 3;
    public ushort Flags = 0;        // 1 in use, 2 directory
    public ulong BaseRef = 0;
    public ushort Usn = 0x1234;
    public int Size = 1024;

    public RecordBuilder AddStandardInfo(DateTime modifiedUtc)
    {
        var c = new byte[0x48];
        long ft = modifiedUtc.ToFileTimeUtc();
        BinaryPrimitives.WriteInt64LittleEndian(c, ft);
        BinaryPrimitives.WriteInt64LittleEndian(c.AsSpan(8), ft);
        BinaryPrimitives.WriteInt64LittleEndian(c.AsSpan(0x10), ft);
        BinaryPrimitives.WriteInt64LittleEndian(c.AsSpan(0x18), ft);
        _attrs.Add(Resident(0x10, c, 0));
        return this;
    }

    public RecordBuilder AddFileName(long parent, ushort parentSeq, string name, byte ns = 1)
    {
        byte[] nm = Encoding.Unicode.GetBytes(name);
        var c = new byte[0x42 + nm.Length];
        BinaryPrimitives.WriteUInt64LittleEndian(c, (ulong)parent | ((ulong)parentSeq << 48));
        c[0x40] = (byte)name.Length;
        c[0x41] = ns;
        nm.CopyTo(c, 0x42);
        _attrs.Add(Resident(0x30, c, 0));
        return this;
    }

    public RecordBuilder AddResidentData(byte[] data, ushort flags = 0)
    {
        _attrs.Add(Resident(0x80, data, flags));
        return this;
    }

    public RecordBuilder AddNonResidentData(byte[] runs, long startVcn, long lastVcn, long alloc, long real, long init, ushort flags = 0)
    {
        int len = 0x40 + ((runs.Length + 7) & ~7);
        var a = new byte[len];
        BinaryPrimitives.WriteUInt32LittleEndian(a, 0x80);
        BinaryPrimitives.WriteUInt32LittleEndian(a.AsSpan(4), (uint)len);
        a[8] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(a.AsSpan(0x0C), flags);
        BinaryPrimitives.WriteInt64LittleEndian(a.AsSpan(0x10), startVcn);
        BinaryPrimitives.WriteInt64LittleEndian(a.AsSpan(0x18), lastVcn);
        BinaryPrimitives.WriteUInt16LittleEndian(a.AsSpan(0x20), 0x40);
        BinaryPrimitives.WriteInt64LittleEndian(a.AsSpan(0x28), alloc);
        BinaryPrimitives.WriteInt64LittleEndian(a.AsSpan(0x30), real);
        BinaryPrimitives.WriteInt64LittleEndian(a.AsSpan(0x38), init);
        runs.CopyTo(a, 0x40);
        _attrs.Add(a);
        return this;
    }

    private static byte[] Resident(uint type, byte[] content, ushort flags)
    {
        int len = 0x18 + ((content.Length + 7) & ~7);
        var a = new byte[len];
        BinaryPrimitives.WriteUInt32LittleEndian(a, type);
        BinaryPrimitives.WriteUInt32LittleEndian(a.AsSpan(4), (uint)len);
        a[8] = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(a.AsSpan(0x0C), flags);
        BinaryPrimitives.WriteUInt32LittleEndian(a.AsSpan(0x10), (uint)content.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(a.AsSpan(0x14), 0x18);
        content.CopyTo(a, 0x18);
        return a;
    }

    public byte[] Build(long number = 40)
    {
        int sectors = Size / 512;
        int usaOffset = 0x30;
        int usaCount = sectors + 1;
        int attrOffset = (usaOffset + usaCount * 2 + 7) & ~7;

        var rec = new byte[Size];
        "FILE"u8.CopyTo(rec);
        BinaryPrimitives.WriteUInt16LittleEndian(rec.AsSpan(4), (ushort)usaOffset);
        BinaryPrimitives.WriteUInt16LittleEndian(rec.AsSpan(6), (ushort)usaCount);
        BinaryPrimitives.WriteUInt16LittleEndian(rec.AsSpan(0x10), Sequence);
        BinaryPrimitives.WriteUInt16LittleEndian(rec.AsSpan(0x14), (ushort)attrOffset);
        BinaryPrimitives.WriteUInt16LittleEndian(rec.AsSpan(0x16), Flags);
        BinaryPrimitives.WriteUInt32LittleEndian(rec.AsSpan(0x1C), (uint)Size);
        BinaryPrimitives.WriteUInt64LittleEndian(rec.AsSpan(0x20), BaseRef);
        BinaryPrimitives.WriteUInt32LittleEndian(rec.AsSpan(0x2C), (uint)number);

        int pos = attrOffset;
        foreach (var a in _attrs) { a.CopyTo(rec, pos); pos += a.Length; }
        BinaryPrimitives.WriteUInt32LittleEndian(rec.AsSpan(pos), 0xFFFFFFFF);
        pos += 8;
        BinaryPrimitives.WriteUInt32LittleEndian(rec.AsSpan(0x18), (uint)pos);

        // update sequence protection
        BinaryPrimitives.WriteUInt16LittleEndian(rec.AsSpan(usaOffset), Usn);
        for (int i = 1; i <= sectors; i++)
        {
            int end = i * 512 - 2;
            rec[usaOffset + 2 * i] = rec[end];
            rec[usaOffset + 2 * i + 1] = rec[end + 1];
            BinaryPrimitives.WriteUInt16LittleEndian(rec.AsSpan(end), Usn);
        }
        return rec;
    }
}
