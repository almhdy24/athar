using System.Buffers.Binary;
using System.Diagnostics;
using Athar.Core.Carving;
using Athar.Core.IO;
using Athar.Core.Model;
using Athar.Core.Ntfs;

namespace Athar.Core.Scan;

public static class FolderNames
{
    public const string Orphans = "مجلدات_مفقودة";
    public const string Carved = "ملفات_بدون_أسماء";
}

/// <summary>Turns hard facts about a deleted file's clusters into an honest chance rating.</summary>
public static class ChanceEvaluator
{
    public static (Chance Chance, ChanceReason Reason, double ReusedRatio) Evaluate(NtfsFileData d, ClusterBitmap? bitmap, int bytesPerCluster)
    {
        if (d.Compressed || d.Encrypted) return (Chance.Lost, ChanceReason.Unsupported, 0);
        if (d.RunsInvalid) return (Chance.Lost, ChanceReason.BrokenMap, 0);
        if (d.IsResident) return (Chance.High, ChanceReason.ResidentData, 0);

        long need = (d.RealSize + bytesPerCluster - 1) / bytesPerCluster;
        long total = 0, allocated = 0;
        foreach (var run in d.Runs)
        {
            if (need <= 0) break;
            long take = Math.Min(run.Length, need);
            need -= take;
            if (run.IsSparse) continue;
            total += take;
            if (bitmap != null) allocated += bitmap.CountAllocated(run.Lcn, take);
        }
        if (need > 0) return (Chance.Lost, ChanceReason.BrokenMap, 0);
        if (total == 0) return (Chance.High, ChanceReason.ContentVerified, 0); // entirely sparse: zeros
        if (bitmap == null) return (Chance.Medium, ChanceReason.NotProbed, 0);

        double ratio = (double)allocated / total;
        if (ratio >= 0.5) return (Chance.Lost, ChanceReason.MostlyOverwritten, ratio);
        if (allocated > 0) return (Chance.Low, ChanceReason.PartlyOverwritten, ratio);
        return (Chance.Medium, ChanceReason.NotProbed, 0);
    }

    /// <summary>Share of the clusters a file needs that are allocated right now (used to re-check just before recovery).</summary>
    public static double ReusedRatio(Extent[] extents, long size, int bytesPerCluster, ClusterBitmap bitmap)
    {
        long need = (size + bytesPerCluster - 1) / bytesPerCluster;
        long total = 0, allocated = 0;
        foreach (var e in extents)
        {
            if (need <= 0) break;
            long clusters = e.Length / bytesPerCluster;
            long take = Math.Min(clusters, need);
            need -= take;
            if (e.IsSparse) continue;
            total += take;
            allocated += bitmap.CountAllocated(e.DiskOffset / bytesPerCluster, take);
        }
        return total == 0 ? 0 : (double)allocated / total;
    }
}

/// <summary>
/// One scan of one device: quick scan (file index), optional content probe, and deep scan (carving free space).
/// Everything here is read-only with respect to the device.
/// </summary>
public sealed class ScanSession : IDisposable
{
    public const long MaxCarveBytes = 1L << 30;
    private const int ProbeLimit = 20000;

    private readonly object _gate = new();
    private readonly List<RecoverableItem> _items = new();
    private readonly bool _ownsSource;
    private int _nextId;
    private int _carvedCounter;

    private ScanSession(IBlockSource source, FileSystemKind kind, bool ownsSource)
    {
        Source = source;
        Kind = kind;
        _ownsSource = ownsSource;
    }

    public IBlockSource Source { get; }
    public FileSystemKind Kind { get; }
    public NtfsVolume? Volume { get; private set; }
    public ClusterBitmap? Bitmap { get; private set; }
    /// <summary>Why the NTFS index could not be used (deep scan is still possible).</summary>
    public string? OpenError { get; private set; }

    /// <summary>Raised on the scanning thread with each batch of newly found items.</summary>
    public event Action<IReadOnlyList<RecoverableItem>>? ItemsAdded;

    public IReadOnlyList<RecoverableItem> Snapshot()
    {
        lock (_gate) return _items.ToArray();
    }

    public static ScanSession Open(IBlockSource source, bool ownsSource = true)
    {
        byte[] boot = new byte[4096];
        source.ReadFully(0, boot);
        FileSystemKind kind = FileSystemDetector.Detect(boot);
        var s = new ScanSession(source, kind, ownsSource);
        if (kind == FileSystemKind.Ntfs)
        {
            try { s.Volume = NtfsVolume.Open(source); }
            catch (NtfsException ex) { s.OpenError = ex.Message; }
        }
        return s;
    }

    public void Dispose()
    {
        if (_ownsSource) Source.Dispose();
    }

    private void Publish(List<RecoverableItem> batch)
    {
        if (batch.Count == 0) return;
        lock (_gate)
        {
            foreach (var it in batch) { it.Id = _nextId++; _items.Add(it); }
        }
        ItemsAdded?.Invoke(batch.ToArray());
    }

    // ------------------------------------------------------------------ quick scan (NTFS file index)

    private readonly record struct DirInfo(long Parent, ushort ParentSeq, ushort Seq, bool InUse, string Name);

    public void QuickScan(IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        if (Volume == null)
        {
            progress?.Report(new ScanProgress(ScanPhase.Done, 1, 0, ""));
            return;
        }

        NtfsVolume vol = Volume;
        int bpc = vol.Geometry.BytesPerCluster;
        progress?.Report(new ScanProgress(ScanPhase.ReadingIndex, 0, 0, "bitmap"));
        try { Bitmap = vol.LoadBitmap(); } catch (NtfsException) { Bitmap = null; }

        int rs = vol.Geometry.FileRecordSize;
        int blockRecords = Math.Max(1, (1 << 20) / rs);
        long total = Math.Max(1, vol.MftRecordCount);
        byte[] buf = new byte[blockRecords * rs];
        var dirs = new Dictionary<long, DirInfo>();
        var pending = new List<RecoverableItem>();
        var sw = Stopwatch.StartNew();
        long lastReport = 0;

        for (long first = 0; first < total; first += blockRecords)
        {
            ct.ThrowIfCancellationRequested();
            int n = vol.ReadRecordBlock(first, blockRecords, buf);
            if (n == 0) break;

            for (int i = 0; i < n; i++)
            {
                int off = i * rs;
                if (buf[off] != 'F' || buf[off + 1] != 'I' || buf[off + 2] != 'L' || buf[off + 3] != 'E') continue;
                ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(off + 0x16));
                bool inUse = (flags & 1) != 0, isDir = (flags & 2) != 0;
                if (inUse && !isDir) continue; // live files are not our business: skip without parsing

                MftRecord? rec = MftRecord.Parse(buf.AsSpan(off, rs), first + i);
                if (rec == null || rec.IsExtension) continue;
                FileNameInfo? nm = rec.BestName;
                if (nm == null) continue;

                if (rec.IsDirectory)
                {
                    dirs[rec.Number] = new DirInfo(nm.ParentRecord, nm.ParentSequence, rec.Sequence, rec.InUse, nm.Name);
                    continue;
                }

                RecoverableItem? item = BuildItem(vol, rec, nm, bpc);
                if (item != null) pending.Add(item);
            }

            if (sw.ElapsedMilliseconds - lastReport > 150)
            {
                lastReport = sw.ElapsedMilliseconds;
                progress?.Report(new ScanProgress(ScanPhase.ReadingIndex, Math.Min(1, (double)(first + n) / total), pending.Count, ""));
            }
        }

        // folders (needs every directory first: children can precede their parents in the MFT)
        var cache = new Dictionary<(long, ushort), string>();
        foreach (var it in pending)
        {
            it.Folder = ResolveFolder(it.ParentRecord, it.ParentSequence, dirs, cache);
            it.IsNoise = FileTypes.IsNoise(it.Folder, it.Name, it.Extension, it.Size);
        }

        ProbeContent(pending, progress, ct);

        const int batchSize = 2000;
        for (int i = 0; i < pending.Count; i += batchSize)
            Publish(pending.GetRange(i, Math.Min(batchSize, pending.Count - i)));

        progress?.Report(new ScanProgress(ScanPhase.Done, 1, pending.Count, ""));
    }

    private RecoverableItem? BuildItem(NtfsVolume vol, MftRecord rec, FileNameInfo nm, int bpc)
    {
        NtfsFileData data = vol.BuildData(rec);
        if (!data.HasData || data.RealSize <= 0) return null;

        var (chance, reason, ratio) = ChanceEvaluator.Evaluate(data, Bitmap, bpc);
        string ext = FileTypes.ExtensionOf(nm.Name);
        return new RecoverableItem
        {
            Source = ItemSource.Mft,
            RecordNumber = rec.Number,
            Sequence = rec.Sequence,
            Name = nm.Name,
            Extension = ext,
            Size = data.RealSize,
            InitializedSize = data.InitializedSize,
            ModifiedUtc = rec.Info?.Modified,
            CreatedUtc = rec.Info?.Created,
            Extents = data.IsResident ? Array.Empty<Extent>() : vol.ToExtents(data.Runs),
            ResidentData = data.Resident,
            Category = FileTypes.CategoryOf(ext),
            Chance = chance,
            Reason = reason,
            ReusedRatio = ratio,
            ParentRecord = nm.ParentRecord,
            ParentSequence = nm.ParentSequence,
        };
    }

    private static string ResolveFolder(long parent, ushort parentSeq, Dictionary<long, DirInfo> dirs,
        Dictionary<(long, ushort), string> cache)
    {
        if (cache.TryGetValue((parent, parentSeq), out string? hit)) return hit;

        var names = new List<string>();
        long cur = parent;
        ushort expected = parentSeq;
        bool orphan = false;

        for (int depth = 0; depth < 64; depth++)
        {
            if (cur == 5) break; // the root directory
            if (!dirs.TryGetValue(cur, out DirInfo d)) { orphan = true; break; }
            // A live directory whose sequence differs was reallocated to something else. A deleted directory has
            // its sequence bumped by one on deletion, so tolerate that.
            bool seqOk = d.InUse ? d.Seq == expected : d.Seq == expected || d.Seq == (ushort)(expected + 1);
            if (!seqOk) { orphan = true; break; }
            names.Add(d.Name);
            expected = d.ParentSeq;
            cur = d.Parent;
            if (depth == 63) orphan = true;
        }

        names.Reverse();
        string path = "\\" + string.Join("\\", names);
        if (orphan) path = "\\" + FolderNames.Orphans + (names.Count > 0 ? "\\" + string.Join("\\", names) : "");
        cache[(parent, parentSeq)] = path;
        return path;
    }

    // ------------------------------------------------------------------ content probe

    /// <summary>Reads the first bytes of each plausible file and upgrades/downgrades its rating on evidence.</summary>
    private void ProbeContent(List<RecoverableItem> items, IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        var targets = items
            .Where(i => !i.IsNoise && i.Chance == Chance.Medium && i.Reason == ChanceReason.NotProbed
                        && i.Extents.Length > 0 && !i.Extents[0].IsSparse)
            .OrderByDescending(i => i.ModifiedUtc ?? DateTime.MinValue)
            .Take(ProbeLimit)
            .OrderBy(i => i.Extents[0].DiskOffset) // sequential-ish disk access
            .ToList();

        byte[] buf = new byte[4096];
        var sw = Stopwatch.StartNew();
        long lastReport = 0;
        for (int k = 0; k < targets.Count; k++)
        {
            ct.ThrowIfCancellationRequested();
            RecoverableItem t = targets[k];
            int n = (int)Math.Min(buf.Length, t.Size);
            Span<byte> head = buf.AsSpan(0, n);
            Source.ReadFully(t.Extents[0].DiskOffset, head);

            if (head.IndexOfAnyExcept((byte)0) < 0)
            {
                t.Chance = Chance.Low; t.Reason = ChanceReason.WipedContent; // typical of SSD TRIM
            }
            else
            {
                switch (FileTypes.CheckHeader(t.Extension, head))
                {
                    case HeaderCheck.Match: t.Chance = Chance.High; t.Reason = ChanceReason.ContentVerified; break;
                    case HeaderCheck.Mismatch: t.Chance = Chance.Low; t.Reason = ChanceReason.HeaderMismatch; break;
                }
            }

            if (sw.ElapsedMilliseconds - lastReport > 150)
            {
                lastReport = sw.ElapsedMilliseconds;
                progress?.Report(new ScanProgress(ScanPhase.Analysing, (double)k / targets.Count, items.Count, ""));
            }
        }
    }

    // ------------------------------------------------------------------ deep scan (carving)

    public void DeepScan(IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        int align;
        List<(long Offset, long Length)> regions;

        if (Volume != null && Bitmap == null)
        {
            try { Bitmap = Volume.LoadBitmap(); } catch (NtfsException) { Bitmap = null; }
        }

        if (Volume != null && Bitmap != null)
        {
            // Only free clusters: live files are never carved a second time.
            align = Volume.Geometry.BytesPerCluster;
            int bpc = align;
            regions = Bitmap.FreeRuns().Select(r => (r.StartLcn * bpc, r.Length * bpc)).ToList();
        }
        else
        {
            align = 512; // unknown layout: scan everything at sector alignment
            regions = new() { (0L, Source.Length) };
        }

        long totalBytes = Math.Max(1, regions.Sum(r => r.Length));
        HashSet<long> known;
        lock (_gate)
            known = _items.Where(i => i.Source == ItemSource.Mft && i.Extents.Length > 0 && !i.Extents[0].IsSparse)
                          .Select(i => i.Extents[0].DiskOffset).ToHashSet();

        const int chunk = 4 * 1024 * 1024;
        byte[] buf = new byte[chunk];
        var batch = new List<RecoverableItem>();
        long done = 0, found = 0;
        var sw = Stopwatch.StartNew();
        long lastReport = 0;

        foreach (var (regionStart, regionLen) in regions)
        {
            long regionEnd = regionStart + regionLen;
            long pos = regionStart;
            while (pos < regionEnd)
            {
                ct.ThrowIfCancellationRequested();
                int chunkLen = (int)Math.Min(chunk, regionEnd - pos);
                Source.ReadFully(pos, buf.AsSpan(0, chunkLen));
                long advanceTo = pos + chunkLen;

                if (buf.AsSpan(0, chunkLen).IndexOfAnyExcept((byte)0) >= 0)
                {
                    for (long rel = 0; rel < chunkLen; rel += align)
                    {
                        int avail = (int)Math.Min(32, chunkLen - rel);
                        ReadOnlySpan<byte> head = buf.AsSpan((int)rel, avail);
                        long abs = pos + rel;

                        foreach (ICarver carver in Carvers.All)
                        {
                            if (!carver.QuickMatch(head)) continue;
                            if (known.Contains(abs)) break; // already listed by name from the file index

                            long maxLen = Math.Min(regionEnd - abs, MaxCarveBytes);
                            CarveHit? hit = carver.TryCarve(new PagedReader(Source, abs, maxLen));
                            if (hit == null) continue;

                            batch.Add(MakeCarvedItem(abs, hit, carver));
                            found++;
                            long skipTo = abs + (hit.Size + align - 1) / align * align;
                            rel = skipTo - pos - align; // loop increment lands on skipTo
                            if (skipTo > advanceTo) advanceTo = skipTo;
                            break;
                        }
                    }
                }

                done += Math.Min(advanceTo, regionEnd) - pos;
                pos = advanceTo;

                if (batch.Count >= 200) { Publish(batch); batch = new List<RecoverableItem>(); }
                if (sw.ElapsedMilliseconds - lastReport > 200)
                {
                    lastReport = sw.ElapsedMilliseconds;
                    progress?.Report(new ScanProgress(ScanPhase.DeepScan, Math.Min(1, (double)done / totalBytes), found, ""));
                }
            }
        }

        Publish(batch);
        progress?.Report(new ScanProgress(ScanPhase.Done, 1, found, ""));
    }

    private RecoverableItem MakeCarvedItem(long offset, CarveHit hit, ICarver carver)
    {
        int n = Interlocked.Increment(ref _carvedCounter);
        string ext = hit.Extension;
        return new RecoverableItem
        {
            Source = ItemSource.Carved,
            Name = $"Athar_{n:D5}.{ext}",
            Folder = "\\" + FolderNames.Carved,
            Extension = ext,
            Size = hit.Size,
            InitializedSize = hit.Size,
            Extents = new[] { new Extent(offset, hit.Size) },
            Category = FileTypes.CategoryOf(ext),
            Chance = Chance.High,
            Reason = ChanceReason.ContentVerified,
            CarvedKind = carver.Kind,
        };
    }
}
