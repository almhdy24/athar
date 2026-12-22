using Athar.Core.IO;
using Athar.Core.Model;

namespace Athar.Core.Ntfs;

public sealed class NtfsException : Exception
{
    public NtfsException(string message) : base(message) { }
}

/// <summary>The data stream of one file as described by its MFT record(s).</summary>
public sealed class NtfsFileData
{
    public bool HasData { get; set; }
    public byte[]? Resident { get; set; }
    public bool IsResident => Resident != null;
    public List<DataRun> Runs { get; } = new();
    public long RealSize { get; set; }
    public long InitializedSize { get; set; }
    public long AllocatedSize { get; set; }
    public ushort Flags { get; set; }
    /// <summary>The run list is damaged, or an extension record holding part of it is missing.</summary>
    public bool RunsInvalid { get; set; }
    public bool Compressed => (Flags & 0x0001) != 0;
    public bool Encrypted => (Flags & 0x4000) != 0;
    public bool Sparse => (Flags & 0x8000) != 0;
}

/// <summary>An opened, read-only NTFS volume.</summary>
public sealed class NtfsVolume
{
    private ExtentMap _mftMap = new(Array.Empty<Extent>());

    private NtfsVolume(IBlockSource source, NtfsGeometry geometry)
    {
        Source = source;
        Geometry = geometry;
        UsableClusters = Math.Min(geometry.TotalClusters, source.Length / geometry.BytesPerCluster);
    }

    public IBlockSource Source { get; }
    public NtfsGeometry Geometry { get; }

    /// <summary>Clusters that physically exist on the device (a truncated image has fewer than the boot sector claims).</summary>
    public long UsableClusters { get; }

    public long MftRecordCount => _mftMap.Length / Geometry.FileRecordSize;

    public static NtfsVolume Open(IBlockSource source)
    {
        byte[] boot = new byte[4096];
        source.ReadFully(0, boot);

        FileSystemKind kind = FileSystemDetector.Detect(boot);
        if (kind != FileSystemKind.Ntfs)
            throw new NtfsException($"Not an NTFS volume ({kind})");

        NtfsGeometry? g = NtfsGeometry.TryParse(boot, source.Length, out string? err);
        if (g == null) throw new NtfsException(err ?? "Invalid NTFS boot sector");

        var vol = new NtfsVolume(source, g);
        vol.LoadMftMap();
        return vol;
    }

    private void LoadMftMap()
    {
        int rs = Geometry.FileRecordSize;
        MftRecord? rec = ReadRawRecord(Geometry.MftLcn * Geometry.BytesPerCluster, 0);
        if (rec == null && Geometry.MftMirrorLcn > 0 && Geometry.MftMirrorLcn < UsableClusters)
            rec = ReadRawRecord(Geometry.MftMirrorLcn * Geometry.BytesPerCluster, 0); // $MFTMirr holds a copy of record 0
        if (rec == null)
            throw new NtfsException("The file index ($MFT) is unreadable");

        // Extension records of $MFT itself live inside $MFT: resolve them through the map built so far.
        ExtentMap partial = MapFromAttrs(rec.Data);
        NtfsFileData data = BuildData(rec, n => ReadRecordThrough(partial, n));
        if (!data.HasData || data.IsResident || data.Runs.Count == 0)
            throw new NtfsException("The file index ($MFT) has no data runs");
        _mftMap = ExtentMap.FromRuns(data.Runs, Geometry.BytesPerCluster);
        if (_mftMap.Length < rs) throw new NtfsException("The file index ($MFT) is empty");
    }

    private ExtentMap MapFromAttrs(IEnumerable<DataAttribute> frags)
    {
        var runs = new List<DataRun>();
        foreach (var f in frags.Where(f => f.NonResident && f.RunBytes != null).OrderBy(f => f.StartVcn))
            DataRunDecoder.TryDecode(f.RunBytes, UsableClusters, runs);
        return ExtentMap.FromRuns(runs, Geometry.BytesPerCluster);
    }

    private MftRecord? ReadRawRecord(long diskOffset, long number)
    {
        byte[] buf = new byte[Geometry.FileRecordSize];
        if (!Source.ReadFully(diskOffset, buf)) return null;
        return MftRecord.Parse(buf, number);
    }

    private MftRecord? ReadRecordThrough(ExtentMap map, long number)
    {
        long off = number * Geometry.FileRecordSize;
        if (number < 0 || off + Geometry.FileRecordSize > map.Length) return null;
        byte[] buf = new byte[Geometry.FileRecordSize];
        if (map.Read(Source, off, buf) != buf.Length) return null;
        return MftRecord.Parse(buf, number);
    }

    /// <summary>Reads and parses MFT record <paramref name="number"/>; null if outside the MFT or not a sound record.</summary>
    public MftRecord? ReadRecord(long number) => ReadRecordThrough(_mftMap, number);

    /// <summary>
    /// Reads a block of consecutive records for fast scanning. Returns the number of whole records read.
    /// The buffer is scratch space owned by the caller; records are parsed from it in place.
    /// </summary>
    public int ReadRecordBlock(long firstRecord, int count, byte[] buffer)
    {
        int rs = Geometry.FileRecordSize;
        long off = firstRecord * rs;
        long avail = Math.Max(0, _mftMap.Length - off);
        int n = (int)Math.Min(count, avail / rs);
        if (n <= 0) return 0;
        int bytes = _mftMap.Read(Source, off, buffer.AsSpan(0, n * rs));
        return bytes / rs;
    }

    public MftRecord? ParseFromBlock(byte[] buffer, int index, long number)
        => MftRecord.Parse(buffer.AsSpan(index * Geometry.FileRecordSize, Geometry.FileRecordSize), number);

    /// <summary>Builds the full data description of a file, following $ATTRIBUTE_LIST into extension records.</summary>
    public NtfsFileData BuildData(MftRecord rec) => BuildData(rec, ReadRecord);

    public NtfsFileData BuildData(MftRecord rec, Func<long, MftRecord?> load)
    {
        var d = new NtfsFileData();
        var frags = new List<DataAttribute>(rec.Data);

        List<AttrListEntry>? entries = rec.AttributeList;
        if (entries == null && rec.AttributeListAttr != null) entries = LoadNonResidentList(rec.AttributeListAttr);
        if (entries != null)
        {
            var seen = new HashSet<long> { rec.Number };
            foreach (var e in entries)
            {
                if (e.Type != MftRecord.AttrData || e.NameLength != 0 || e.Record == rec.Number) continue;
                if (!seen.Add(e.Record)) continue;
                MftRecord? ext = load(e.Record);
                if (ext == null || ext.BaseRecord != rec.Number) { d.RunsInvalid = true; continue; }
                frags.AddRange(ext.Data);
            }
        }

        if (frags.Count == 0) return d;
        d.HasData = true;

        DataAttribute? resident = frags.FirstOrDefault(f => !f.NonResident);
        if (resident != null)
        {
            d.Resident = resident.Resident ?? Array.Empty<byte>();
            d.RealSize = d.InitializedSize = d.AllocatedSize = d.Resident.Length;
            d.Flags = resident.Flags;
            return d;
        }

        frags.Sort((a, b) => a.StartVcn.CompareTo(b.StartVcn));
        DataAttribute first = frags[0];
        d.Flags = first.Flags;
        d.RealSize = first.RealSize;
        d.InitializedSize = first.InitializedSize;
        d.AllocatedSize = first.AllocatedSize;
        if (first.StartVcn != 0) d.RunsInvalid = true;

        long vcn = first.StartVcn;
        foreach (var f in frags)
        {
            if (f.StartVcn != vcn) { d.RunsInvalid = true; break; }
            var runs = new List<DataRun>();
            if (!DataRunDecoder.TryDecode(f.RunBytes, UsableClusters, runs)) d.RunsInvalid = true;
            d.Runs.AddRange(runs);
            vcn += runs.Sum(r => r.Length);
        }

        if (d.RealSize > 0 && vcn * Geometry.BytesPerCluster < d.RealSize) d.RunsInvalid = true; // incomplete map
        return d;
    }

    private List<AttrListEntry>? LoadNonResidentList(DataAttribute a)
    {
        if (a.RunBytes == null || a.RealSize <= 0 || a.RealSize > 16 * 1024 * 1024) return null;
        var runs = new List<DataRun>();
        if (!DataRunDecoder.TryDecode(a.RunBytes, UsableClusters, runs)) return null;
        var map = ExtentMap.FromRuns(runs, Geometry.BytesPerCluster);
        byte[] buf = new byte[Math.Min(a.RealSize, map.Length)];
        map.Read(Source, 0, buf);
        return MftRecord.ParseAttributeList(buf);
    }

    /// <summary>Loads $Bitmap (record 6): which clusters are in use right now.</summary>
    public ClusterBitmap LoadBitmap()
    {
        MftRecord? rec = ReadRecord(6);
        if (rec == null) throw new NtfsException("The allocation bitmap ($Bitmap) is unreadable");
        NtfsFileData d = BuildData(rec);
        if (!d.HasData || d.IsResident || d.RunsInvalid) throw new NtfsException("The allocation bitmap ($Bitmap) is damaged");

        long wanted = (UsableClusters + 7) / 8;
        var map = ExtentMap.FromRuns(d.Runs, Geometry.BytesPerCluster);
        long take = Math.Min(Math.Min(wanted, d.RealSize), map.Length);
        byte[] bits = new byte[take];
        const int chunk = 4 * 1024 * 1024;
        for (long pos = 0; pos < take; pos += chunk)
            map.Read(Source, pos, bits.AsSpan((int)pos, (int)Math.Min(chunk, take - pos)));
        return new ClusterBitmap(bits, UsableClusters);
    }

    public Extent[] ToExtents(IEnumerable<DataRun> runs)
    {
        int bpc = Geometry.BytesPerCluster;
        return runs.Select(r => new Extent(r.IsSparse ? -1 : r.Lcn * bpc, r.Length * bpc)).ToArray();
    }
}
