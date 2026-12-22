using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Athar.Core.Carving;
using Athar.Core.IO;
using Athar.Core.Model;
using Athar.Core.Ntfs;
using Athar.Core.Recovery;
using Athar.Core.Safety;
using Athar.Core.Scan;

namespace Athar.Tests;

internal static class CoreTests
{
    private static readonly Random Rng = new(12345);

    public static void Register()
    {
        // ---------------------------------------------------------------- data runs
        T.Add("runs: simple run", () =>
        {
            var runs = new List<DataRun>();
            T.True(DataRunDecoder.TryDecode(new byte[] { 0x21, 0x18, 0x34, 0x56, 0x00 }, 1_000_000, runs));
            T.Eq(1, runs.Count);
            T.Eq(0x5634L, runs[0].Lcn);
            T.Eq(0x18L, runs[0].Length);
        });
        T.Add("runs: negative relative offset", () =>
        {
            var runs = new List<DataRun>();
            // run1: len 0x10 @ 0x1000 ; run2: len 8, offset -0x200 -> 0xE00
            T.True(DataRunDecoder.TryDecode(new byte[] { 0x21, 0x10, 0x00, 0x10, 0x21, 0x08, 0x00, 0xFE, 0x00 }, 1_000_000, runs));
            T.Eq(0x1000L, runs[0].Lcn);
            T.Eq(0xE00L, runs[1].Lcn);
        });
        T.Add("runs: sparse run", () =>
        {
            var runs = new List<DataRun>();
            T.True(DataRunDecoder.TryDecode(new byte[] { 0x01, 0x20, 0x00 }, 1_000_000, runs));
            T.True(runs[0].IsSparse);
            T.Eq(0x20L, runs[0].Length);
        });
        T.Add("runs: rejects zero length, out of volume, truncated", () =>
        {
            T.False(DataRunDecoder.TryDecode(new byte[] { 0x11, 0x00, 0x05, 0x00 }, 1000, new List<DataRun>()), "zero length");
            T.False(DataRunDecoder.TryDecode(new byte[] { 0x21, 0x10, 0xFF, 0xFF, 0x00 }, 1000, new List<DataRun>()), "beyond volume");
            T.False(DataRunDecoder.TryDecode(new byte[] { 0x31, 0x10, 0x00 }, 1000, new List<DataRun>()), "truncated");
            T.False(DataRunDecoder.TryDecode(new byte[] { 0x09, 0x10, 0x00 }, 1000, new List<DataRun>()), "bad length size");
        });
        T.Add("runs: lcn going negative is rejected", () =>
            T.False(DataRunDecoder.TryDecode(new byte[] { 0x11, 0x04, 0x02, 0x11, 0x04, 0xF0, 0x00 }, 1000, new List<DataRun>())));

        // ---------------------------------------------------------------- MFT record parsing
        T.Add("mft: parses names, times, resident data", () =>
        {
            var buf = new RecordBuilder().AddStandardInfo(new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc))
                .AddFileName(5, 5, "PROGRA~1", 2).AddFileName(5, 5, "تقرير نهائي.pdf", 1)
                .AddResidentData(Encoding.ASCII.GetBytes("hello")).Build();
            var r = MftRecord.Parse(buf, 40)!;
            T.True(r != null);
            T.False(r.InUse);
            T.Eq("تقرير نهائي.pdf", r.BestName!.Name, "Win32 name beats 8.3");
            T.Eq(2026, r.Info!.Modified!.Value.Year);
            T.Eq(5, r.Data[0].Resident!.Length);
        });
        T.Add("mft: fixups restore the real sector-end bytes", () =>
        {
            var data = new byte[600];
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(i * 7);
            var b = new RecordBuilder().AddResidentData(data);
            var raw = b.Build();
            // The real bytes that sat at the end of sector 1 must come back after Parse.
            var r = MftRecord.Parse(raw, 1)!;
            T.True(r != null);
            T.Eq(data.Length, r.Data[0].Resident!.Length);
            T.True(r.Data[0].Resident!.AsSpan().SequenceEqual(data), "data intact across the sector boundary");
        });
        T.Add("mft: torn record (bad USN at sector end) is rejected", () =>
        {
            var raw = new RecordBuilder().AddFileName(5, 5, "a.txt").AddResidentData(new byte[10]).Build();
            raw[510] ^= 0xFF;
            T.True(MftRecord.Parse(raw, 1) == null);
        });
        T.Add("mft: bad signature / flags", () =>
        {
            var raw = new RecordBuilder().Build();
            raw[0] = (byte)'B';
            T.True(MftRecord.Parse(raw, 1) == null);
        });
        T.Add("mft: in-use + directory flags", () =>
        {
            var raw = new RecordBuilder { Flags = 3 }.AddFileName(5, 5, "Docs").Build();
            var r = MftRecord.Parse(raw, 30)!;
            T.True(r.InUse && r.IsDirectory);
        });
        T.Add("mft: extension record is identified", () =>
        {
            var raw = new RecordBuilder { BaseRef = 77UL | (3UL << 48) }.AddNonResidentData(new byte[] { 0x11, 0x04, 0x10, 0 }, 4, 7, 16384, 0, 0).Build();
            var r = MftRecord.Parse(raw, 90)!;
            T.True(r.IsExtension);
            T.Eq(77L, r.BaseRecord);
        });
        T.Add("mft: attribute length overflow does not throw", () =>
        {
            var raw = new RecordBuilder().AddFileName(5, 5, "a").Build();
            BinaryPrimitives.WriteUInt32LittleEndian(raw.AsSpan(0x38 + 4), 0x7FFFFFF8); // absurd attribute length
            // (offset of first attribute is 0x38 for a 1024-byte record)
            MftRecord.Parse(raw, 1); // must not throw
        });
        T.Add("mft: FUZZ - random corruption never throws (200k mutations)", () =>
        {
            var seeds = new[]
            {
                new RecordBuilder().AddStandardInfo(DateTime.UtcNow).AddFileName(5, 5, "تقرير.pdf").AddResidentData(new byte[200]).Build(),
                new RecordBuilder().AddFileName(5, 5, "big.bin").AddNonResidentData(new byte[] { 0x21, 0x10, 0x00, 0x10, 0x21, 0x08, 0x00, 0xFE, 0 }, 0, 0x17, 98304, 90000, 90000).Build(),
                new RecordBuilder { Flags = 3 }.AddFileName(5, 5, "dir").Build(),
            };
            var rnd = new Random(7);
            for (int i = 0; i < 200_000; i++)
            {
                var buf = (byte[])seeds[i % seeds.Length].Clone();
                int flips = rnd.Next(1, 12);
                for (int f = 0; f < flips; f++)
                {
                    int p = rnd.Next(buf.Length);
                    buf[p] = rnd.Next(4) switch { 0 => 0xFF, 1 => 0x00, 2 => (byte)rnd.Next(256), _ => (byte)(buf[p] ^ (1 << rnd.Next(8))) };
                }
                MftRecord.Parse(buf, i); // any exception fails the test
            }
        });
        T.Add("mft: FUZZ - data runs never throw", () =>
        {
            var rnd = new Random(8);
            var b = new byte[64];
            for (int i = 0; i < 200_000; i++)
            {
                rnd.NextBytes(b);
                DataRunDecoder.TryDecode(b.AsSpan(0, rnd.Next(b.Length)), 1_000_000, new List<DataRun>());
            }
        });
        T.Add("geometry: boot sector parsing and rejection", () =>
        {
            var boot = new byte[512];
            "NTFS    "u8.CopyTo(boot.AsSpan(3));
            BinaryPrimitives.WriteUInt16LittleEndian(boot.AsSpan(0x0B), 512);
            boot[0x0D] = 8;
            BinaryPrimitives.WriteInt64LittleEndian(boot.AsSpan(0x28), 100_000);
            BinaryPrimitives.WriteInt64LittleEndian(boot.AsSpan(0x30), 4);
            boot[0x40] = 0xF6; // -10 => 1024-byte records
            var g = NtfsGeometry.TryParse(boot, 0, out var err)!;
            T.True(g != null, err);
            T.Eq(4096, g.BytesPerCluster);
            T.Eq(1024, g.FileRecordSize);
            boot[0x40] = 1; // 1 cluster records = 4096
            T.Eq(4096, NtfsGeometry.TryParse(boot, 0, out _)!.FileRecordSize);
            boot[0x40] = 0xF6;
            boot[0x0D] = 0xF4; // 2^(256-0xF4) = 4096 sectors = 2 MiB clusters
            T.Eq(2 * 1024 * 1024, NtfsGeometry.TryParse(boot, 0, out _)!.BytesPerCluster);
            boot[0x0D] = 3; // not a power of two
            T.True(NtfsGeometry.TryParse(boot, 0, out _) == null);
        });
        T.Add("fs detector", () =>
        {
            var b = new byte[512];
            "-FVE-FS-"u8.CopyTo(b.AsSpan(3));
            T.Eq(FileSystemKind.BitLocker, FileSystemDetector.Detect(b));
            b = new byte[512]; "EXFAT   "u8.CopyTo(b.AsSpan(3));
            T.Eq(FileSystemKind.ExFat, FileSystemDetector.Detect(b));
            b = new byte[512]; "FAT32   "u8.CopyTo(b.AsSpan(0x52));
            T.Eq(FileSystemKind.Fat32, FileSystemDetector.Detect(b));
            T.Eq(FileSystemKind.Unknown, FileSystemDetector.Detect(new byte[512]));
        });

        // ---------------------------------------------------------------- extents / bitmap / crc
        T.Add("extents: read across extents and sparse", () =>
        {
            var disk = new byte[1000];
            for (int i = 0; i < disk.Length; i++) disk[i] = (byte)(i % 251 + 1);
            using var src = new MemorySource(disk);
            var map = new ExtentMap(new[] { new Extent(100, 50), new Extent(-1, 30), new Extent(500, 20) });
            T.Eq(100L, map.Length);
            var buf = new byte[100];
            T.Eq(100, map.Read(src, 0, buf));
            T.True(buf.AsSpan(0, 50).SequenceEqual(disk.AsSpan(100, 50)));
            T.True(buf.AsSpan(50, 30).ToArray().All(x => x == 0), "sparse is zeros");
            T.True(buf.AsSpan(80, 20).SequenceEqual(disk.AsSpan(500, 20)));
            var part = new byte[10];
            T.Eq(10, map.Read(src, 45, part)); // straddles extent boundary
            T.True(part.AsSpan(0, 5).SequenceEqual(disk.AsSpan(145, 5)));
            T.Eq(0, map.Read(src, 100, part));
        });
        T.Add("crc32 known vector", () => T.Eq(0xCBF43926u, Crc32.Compute(Encoding.ASCII.GetBytes("123456789"))));
        T.Add("bitmap: counts and free runs", () =>
        {
            // clusters 0-7 used, 8-15 free, 16-19 used, 20-23 free, 24.. beyond total(30) => allocated
            var bits = new byte[] { 0xFF, 0x00, 0x0F, 0x00 };
            var bm = new ClusterBitmap(bits, 28);
            T.True(bm.IsAllocated(3));
            T.False(bm.IsAllocated(9));
            T.True(bm.IsAllocated(100), "outside the volume counts as allocated");
            T.Eq(4L, bm.CountAllocated(14, 8), "14..21 -> 16..19 used");
            var runs = bm.FreeRuns().ToList();
            T.Eq(2, runs.Count);
            T.Eq((8L, 8L), runs[0]);
            T.Eq((20L, 8L), runs[1]);
        });

        // ---------------------------------------------------------------- chance rating
        T.Add("chance: all free -> Medium(not probed); resident -> High", () =>
        {
            var bm = new ClusterBitmap(new byte[16], 128);
            var d = new NtfsFileData { HasData = true, RealSize = 8192 };
            d.Runs.Add(new DataRun(10, 2));
            T.Eq(Chance.Medium, ChanceEvaluator.Evaluate(d, bm, 4096).Chance);
            var res = new NtfsFileData { HasData = true, Resident = new byte[10], RealSize = 10 };
            T.Eq(Chance.High, ChanceEvaluator.Evaluate(res, bm, 4096).Chance);
        });
        T.Add("chance: partly overwritten -> Low, mostly -> Lost", () =>
        {
            var bits = new byte[16];
            bits[1] = 0x01; // cluster 8 allocated
            var bm = new ClusterBitmap(bits, 128);
            var d = new NtfsFileData { HasData = true, RealSize = 4 * 4096 };
            d.Runs.Add(new DataRun(6, 4)); // 6,7,8,9 -> one of four reused
            var (c, reason, ratio) = ChanceEvaluator.Evaluate(d, bm, 4096);
            T.Eq(Chance.Low, c);
            T.Eq(ChanceReason.PartlyOverwritten, reason);
            T.Eq(0.25, ratio);
            bits[1] = 0x0F; // 8..11 allocated: 6,7 free, 8,9 used -> 50%
            T.Eq(Chance.Lost, ChanceEvaluator.Evaluate(d, new ClusterBitmap(bits, 128), 4096).Chance);
        });
        T.Add("chance: slack clusters past the real size are ignored", () =>
        {
            var bits = new byte[16];
            bits[1] = 0x04; // cluster 10 used
            var bm = new ClusterBitmap(bits, 128);
            var d = new NtfsFileData { HasData = true, RealSize = 3 * 4096 - 100 };
            d.Runs.Add(new DataRun(8, 4)); // needs 3 clusters (8,9,10) -> 10 is used
            T.Eq(Chance.Low, ChanceEvaluator.Evaluate(d, bm, 4096).Chance);
            d = new NtfsFileData { HasData = true, RealSize = 2 * 4096 };
            d.Runs.Add(new DataRun(8, 4)); // needs 2 (8,9): the used cluster 10 is slack
            T.Eq(Chance.Medium, ChanceEvaluator.Evaluate(d, bm, 4096).Chance);
        });
        T.Add("chance: compressed/encrypted/broken -> Lost", () =>
        {
            var bm = new ClusterBitmap(new byte[16], 128);
            var d = new NtfsFileData { HasData = true, RealSize = 4096, Flags = 0x0001 };
            d.Runs.Add(new DataRun(5, 1));
            T.Eq(ChanceReason.Unsupported, ChanceEvaluator.Evaluate(d, bm, 4096).Reason);
            d = new NtfsFileData { HasData = true, RealSize = 4096, RunsInvalid = true };
            T.Eq(ChanceReason.BrokenMap, ChanceEvaluator.Evaluate(d, bm, 4096).Reason);
            d = new NtfsFileData { HasData = true, RealSize = 3 * 4096 };
            d.Runs.Add(new DataRun(5, 1)); // map shorter than the file
            T.Eq(ChanceReason.BrokenMap, ChanceEvaluator.Evaluate(d, bm, 4096).Reason);
        });

        // ---------------------------------------------------------------- bad sectors
        T.Add("source: unreadable sector is zero-filled, logged, never re-read", () =>
        {
            var data = Enumerable.Range(0, 4096).Select(i => (byte)(i % 200 + 1)).ToArray();
            using var src = new MemorySource(data).Bad(1024, 1536); // sector #2 is bad
            var buf = new byte[4096];
            T.Eq(4096, src.Read(0, buf));
            T.True(buf.AsSpan(0, 1024).SequenceEqual(data.AsSpan(0, 1024)), "sectors before are fine");
            T.True(buf.AsSpan(1024, 512).ToArray().All(b => b == 0), "bad sector is zero");
            T.True(buf.AsSpan(1536).SequenceEqual(data.AsSpan(1536)), "sectors after are fine");
            T.Eq(1, src.BadRegions.Count);
            src.ReadOffsets.Clear();
            src.Read(0, buf);
            T.False(src.ReadOffsets.Contains(1024), "a known-bad sector must not be touched again");
            T.Eq(1, src.BadRegions.Count);
        });
        T.Add("source: too many bad sectors aborts", () =>
        {
            using var src = new MemorySource(new byte[512 * 100], new BadRegionLog(5)).Bad(0, 512 * 100);
            T.Throws<DiskUnreadableException>(() => src.Read(0, new byte[512 * 100]));
        });
        T.Add("source: unaligned read returns exact bytes", () =>
        {
            var data = Enumerable.Range(0, 3000).Select(i => (byte)(i * 13)).ToArray();
            using var src = new MemorySource(data).Bad(2048, 2560);
            var buf = new byte[1000];
            T.Eq(1000, src.Read(1300, buf));
            T.True(buf.AsSpan(0, 748).SequenceEqual(data.AsSpan(1300, 748)));
            T.True(buf.AsSpan(748, 252).ToArray().All(b => b == 0));
        });
        T.Add("source: read past end is short, never throws", () =>
        {
            using var src = new MemorySource(new byte[100]);
            var buf = new byte[50];
            T.Eq(50, src.Read(50, buf));
            T.Eq(0, src.Read(100, buf));
            T.Eq(0, src.Read(5000, buf));
        });
        T.Add("slice source", () =>
        {
            var data = Enumerable.Range(0, 1000).Select(i => (byte)(i % 256)).ToArray();
            using var inner = new MemorySource(data);
            using var s = new SliceSource(inner, 200, 300);
            var b = new byte[400];
            T.Eq(300, s.Read(0, b));
            T.Eq((byte)200, b[0]);
            T.Eq(0, s.Read(300, b));
        });
        T.Add("imager: skips bad sectors, writes badmap, image matches elsewhere", () =>
        {
            var data = new byte[512 * 64];
            Rng.NextBytes(data);
            using var src = new MemorySource(data).Bad(512 * 10, 512 * 11);
            string dir = Path.Combine(Path.GetTempPath(), "athar_t_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var r = DiskImager.Create(src, Path.Combine(dir, "x.img"), null, null, CancellationToken.None);
                T.Eq(1, r.BadSectors);
                T.False(r.Aborted);
                var img = File.ReadAllBytes(r.ImagePath);
                T.Eq(data.Length, img.Length);
                T.True(img.AsSpan(0, 512 * 10).SequenceEqual(data.AsSpan(0, 512 * 10)));
                T.True(img.AsSpan(512 * 10, 512).ToArray().All(b => b == 0));
                T.True(img.AsSpan(512 * 11).SequenceEqual(data.AsSpan(512 * 11)));
                T.True(File.Exists(r.BadMapPath!));
                T.Eq(5120L, long.Parse(File.ReadAllLines(r.BadMapPath!)[0].Split('\t')[0]));
            }
            finally { Directory.Delete(dir, true); }
        });

        // ---------------------------------------------------------------- carvers
        T.Add("carve jpeg: exact size, EXIF thumbnail EOI does not end it", () =>
        {
            byte[] jpg = BuildJpeg(withThumbnail: true);
            var buf = Pad(jpg, 20000);
            var hit = Carve(new JpegCarver(), buf);
            T.Eq((long)jpg.Length, hit!.Size);
        });
        T.Add("carve jpeg: truncated file is rejected", () =>
        {
            byte[] jpg = BuildJpeg(false);
            var buf = new byte[jpg.Length - 2]; // chop EOI
            Array.Copy(jpg, buf, buf.Length);
            T.True(Carve(new JpegCarver(), buf) == null);
        });
        T.Add("carve png: exact size and CRC corruption detected", () =>
        {
            byte[] png = BuildPng();
            T.Eq((long)png.Length, Carve(new PngCarver(), Pad(png, 5000))!.Size);
            var bad = (byte[])png.Clone();
            bad[40] ^= 0x55; // inside IDAT data
            T.True(Carve(new PngCarver(), Pad(bad, 5000)) == null, "CRC must catch damage/fragmentation");
        });
        T.Add("carve zip: exact size, docx classification, EOCD-like bytes inside data ignored", () =>
        {
            var ms = new MemoryStream();
            using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                void Add(string n, byte[] c) { using var s = z.CreateEntry(n, CompressionLevel.NoCompression).Open(); s.Write(c); }
                Add("[Content_Types].xml", Encoding.ASCII.GetBytes("<Types/>"));
                Add("word/document.xml", new byte[] { 0x50, 0x4B, 0x05, 0x06, 1, 2, 3, 4, 5, 6 }.Concat(new byte[40]).ToArray()); // fake EOCD
            }
            byte[] zip = ms.ToArray();
            var hit = Carve(new ZipCarver(), Pad(zip, 8000));
            T.Eq((long)zip.Length, hit!.Size);
            T.Eq("docx", hit.Extension);
        });
        T.Add("carve zip: truncated archive (no EOCD) rejected", () =>
        {
            var ms = new MemoryStream();
            using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            { using var s = z.CreateEntry("a.txt").Open(); s.Write(new byte[100]); }
            var zip = ms.ToArray();
            T.True(Carve(new ZipCarver(), Pad(zip.AsSpan(0, zip.Length - 30).ToArray(), 4000)) == null);
        });
        T.Add("carve mp4: sums boxes exactly", () =>
        {
            var ms = new MemoryStream();
            void Box(string t, int payload)
            {
                var h = new byte[8];
                BinaryPrimitives.WriteUInt32BigEndian(h, (uint)(8 + payload));
                Encoding.ASCII.GetBytes(t).CopyTo(h, 4);
                ms.Write(h); ms.Write(new byte[payload]);
            }
            Box("ftyp", 16); Box("moov", 300); Box("mdat", 5000);
            var mp4 = ms.ToArray();
            "isom"u8.CopyTo(mp4.AsSpan(8));
            T.Eq((long)mp4.Length, Carve(new Mp4Carver(), Pad(mp4, 9000))!.Size);
            T.True(Carve(new Mp4Carver(), mp4.AsSpan(0, mp4.Length - 10).ToArray()) == null, "truncated mdat");
        });
        T.Add("carve 7z: header CRC protects the signature", () =>
        {
            var b = new byte[400];
            new byte[] { 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C, 0, 4 }.CopyTo(b, 0);
            BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(12), 100);
            BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(20), 50);
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(8), Crc32.Compute(b.AsSpan(12, 20)));
            T.Eq(182L, Carve(new SevenZipCarver(), b)!.Size);
            b[13] ^= 1;
            T.True(Carve(new SevenZipCarver(), b) == null);
        });
        T.Add("carve sqlite and bmp", () =>
        {
            var db = new byte[40960 + 100];
            "SQLite format 3\0"u8.CopyTo(db);
            BinaryPrimitives.WriteUInt16BigEndian(db.AsSpan(16), 4096);
            BinaryPrimitives.WriteUInt32BigEndian(db.AsSpan(24), 9);
            BinaryPrimitives.WriteUInt32BigEndian(db.AsSpan(28), 10);
            BinaryPrimitives.WriteUInt32BigEndian(db.AsSpan(92), 9);
            T.Eq(40960L, Carve(new SqliteCarver(), db)!.Size);
            BinaryPrimitives.WriteUInt32BigEndian(db.AsSpan(92), 8); // counters disagree: do not trust the page count
            T.True(Carve(new SqliteCarver(), db) == null);

            var bmp = new byte[3000];
            bmp[0] = (byte)'B'; bmp[1] = (byte)'M';
            BinaryPrimitives.WriteUInt32LittleEndian(bmp.AsSpan(2), 2000);
            BinaryPrimitives.WriteUInt32LittleEndian(bmp.AsSpan(10), 54);
            BinaryPrimitives.WriteUInt32LittleEndian(bmp.AsSpan(14), 40);
            T.Eq(2000L, Carve(new BmpCarver(), bmp)!.Size);
            BinaryPrimitives.WriteUInt32LittleEndian(bmp.AsSpan(14), 41);
            T.True(Carve(new BmpCarver(), bmp) == null);
        });
        T.Add("carve pdf: linearized early %%EOF is not the end; stops before foreign data", () =>
        {
            var sb = new StringBuilder("%PDF-1.5\n1 0 obj\n<<>>\nendobj\nxref\n0 1\n0000000000 65535 f \ntrailer\n<<>>\nstartxref\n10\n%%EOF\n");
            sb.Append("2 0 obj\n<<>>\nendobj\n3 0 obj\n<<>>\nendobj\nxref\n0 1\ntrailer\n<<>>\nstartxref\n99\n%%EOF\n");
            byte[] pdf = Encoding.ASCII.GetBytes(sb.ToString());
            var buf = Pad(pdf, 6000);
            // foreign data right after (a JPEG start), not PDF objects
            buf[pdf.Length] = 0xFF; buf[pdf.Length + 1] = 0xD8; buf[pdf.Length + 2] = 0xFF;
            T.Eq((long)pdf.Length, Carve(new PdfCarver(), buf)!.Size);
        });

        // ---------------------------------------------------------------- names, guard
        T.Add("sanitizer: invalid chars, reserved names, dots, length", () =>
        {
            T.Eq("a_b_c.txt", FileNameSanitizer.Segment("a:b*c.txt"));
            T.Eq("_CON.txt", FileNameSanitizer.Segment("CON.txt"));
            T.Eq("_nul", FileNameSanitizer.Segment("nul"));
            T.Eq("file", FileNameSanitizer.Segment("file. . "));
            T.Eq("_", FileNameSanitizer.Segment("..."));
            T.Eq("تقرير نهائي.pdf", FileNameSanitizer.Segment("تقرير نهائي.pdf"));
            string longName = new string('x', 300) + ".docx";
            string s = FileNameSanitizer.Segment(longName);
            T.True(s.Length <= 120 && s.EndsWith(".docx"), "keeps the extension when shortening");
            T.Eq("COM10", FileNameSanitizer.Segment("COM10"));
        });
        T.Add("sanitizer: total path length is capped", () =>
        {
            string folder = "\\" + string.Join("\\", Enumerable.Range(0, 12).Select(i => new string('d', 70)));
            string p = FileNameSanitizer.BuildPath(@"C:\out", folder, new string('f', 200) + ".txt");
            T.True(p.Length <= 240, $"length {p.Length}");
        });
        T.Add("guard: same volume refused, different allowed, unknown refused (fail-safe)", () =>
        {
            string tmp = Path.GetTempPath();
            var oldResolver = VolumeIdentity.Resolver;
            var oldFree = DestinationGuard.FreeSpace;
            try
            {
                DestinationGuard.FreeSpace = _ => 10_000_000_000;
                VolumeIdentity.Resolver = p => p.StartsWith("E:") ? "VOL-E" : "VOL-X";
                var same = DestinationGuard.Check(tmp, new SourceIdentity("X:\\"), 1000);
                T.False(same.Allowed); T.Eq(GuardIssue.SameVolume, same.Issue);
                T.True(DestinationGuard.Check(tmp, new SourceIdentity("E:\\"), 1000).Allowed, "different volume ok");
                VolumeIdentity.Resolver = _ => null;
                var unknown = DestinationGuard.Check(tmp, new SourceIdentity("E:\\"), 1000);
                T.False(unknown.Allowed); T.Eq(GuardIssue.CannotVerify, unknown.Issue);
                T.True(DestinationGuard.Check(tmp, null, 1000).Allowed, "an image file source has no volume to protect");
                DestinationGuard.FreeSpace = _ => 500;
                T.Eq(GuardIssue.NotEnoughSpace, DestinationGuard.Check(tmp, null, 1_000_000).Issue);
            }
            finally { VolumeIdentity.Resolver = oldResolver; DestinationGuard.FreeSpace = oldFree; }
        });
        T.Add("guard: nothing is created when the destination is refused", () =>
        {
            string dest = Path.Combine(Path.GetTempPath(), "athar_refused_" + Guid.NewGuid().ToString("N"));
            var oldResolver = VolumeIdentity.Resolver;
            try
            {
                VolumeIdentity.Resolver = _ => "SAME";
                using var src = new MemorySource(new byte[4096]);
                using var session = ScanSession.Open(src, false);
                T.Throws<DestinationRefusedException>(() =>
                    new Recoverer(session).Recover(Array.Empty<RecoverableItem>(),
                        new RecoveryOptions { Destination = dest, Source = new SourceIdentity("E:\\") }, null, CancellationToken.None));
                T.False(Directory.Exists(dest), "the guard must run before any directory is created");
            }
            finally { VolumeIdentity.Resolver = oldResolver; }
        });
        T.Add("file types: category, noise, header check", () =>
        {
            T.Eq(FileCategory.Images, FileTypes.CategoryOf("jpg"));
            T.Eq("pdf", FileTypes.ExtensionOf("Report.FINAL.PDF"));
            T.Eq("", FileTypes.ExtensionOf(".hidden"));
            T.True(FileTypes.IsNoise(@"\Windows\Temp", "x.tmp", "tmp", 100));
            T.True(FileTypes.IsNoise(@"\Users\a\AppData\Local\Temp", "a.png", "png", 100));
            T.False(FileTypes.IsNoise(@"\Users\a\Pictures", "a.jpg", "jpg", 100));
            T.True(FileTypes.IsNoise(@"\x", "a.jpg", "jpg", 0), "zero size");
            T.Eq(HeaderCheck.Mismatch, FileTypes.CheckHeader("jpg", new byte[] { 1, 2, 3, 4 }));
            T.Eq(HeaderCheck.Match, FileTypes.CheckHeader("pdf", "%PDF-1.4"u8));
            T.Eq(HeaderCheck.Unknown, FileTypes.CheckHeader("txt", "hello"u8));
        });
        T.Add("validator: truncated recovered jpg is Invalid, intact is Valid", () =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "athar_v_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                byte[] jpg = BuildJpeg(true);
                string good = Path.Combine(dir, "g.jpg"), bad = Path.Combine(dir, "b.jpg"), mism = Path.Combine(dir, "m.png");
                File.WriteAllBytes(good, jpg);
                File.WriteAllBytes(bad, jpg.AsSpan(0, jpg.Length / 2).ToArray());
                File.WriteAllBytes(mism, jpg);
                T.Eq(ValidationVerdict.Valid, FormatValidator.Validate(good, "jpg", jpg.Length));
                T.Eq(ValidationVerdict.Invalid, FormatValidator.Validate(bad, "jpg", 0));
                T.Eq(ValidationVerdict.Invalid, FormatValidator.Validate(mism, "png", 0), "jpeg data named .png");
                File.WriteAllText(Path.Combine(dir, "t.txt"), "hello");
                T.Eq(ValidationVerdict.Unknown, FormatValidator.Validate(Path.Combine(dir, "t.txt"), "txt", 5));
            }
            finally { Directory.Delete(dir, true); }
        });
        T.Add("report: formula injection from hostile file names is defused", () =>
        {
            var m = typeof(Recoverer).GetMethod("Csv", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            T.Eq("\"'=cmd|' /C calc'!A0\"", (string)m.Invoke(null, new object[] { "=cmd|' /C calc'!A0" })!);
            T.Eq("\"a\"\"b\"", (string)m.Invoke(null, new object[] { "a\"b" })!);
        });
    }

    // ------------------------------------------------------------------ helpers
    private static CarveHit? Carve(ICarver c, byte[] data)
    {
        using var src = new MemorySource(data);
        T.True(c.QuickMatch(data.AsSpan(0, Math.Min(32, data.Length))), "QuickMatch must accept its own header");
        return c.TryCarve(new PagedReader(src, 0, data.Length));
    }

    private static byte[] Pad(byte[] file, int total)
    {
        var buf = new byte[Math.Max(total, file.Length + 16)];
        Rng.NextBytes(buf);
        for (int i = file.Length; i < buf.Length; i++) if (buf[i] == 0xFF) buf[i] = 0x11; // avoid accidental markers
        file.CopyTo(buf, 0);
        return buf;
    }

    private static byte[] BuildJpeg(bool withThumbnail)
    {
        var ms = new MemoryStream();
        void W(params byte[] b) => ms.Write(b);
        W(0xFF, 0xD8);
        byte[] exif = Encoding.ASCII.GetBytes("Exif\0\0").Concat(withThumbnail ? new byte[] { 0xFF, 0xD8, 0xFF, 0xDB, 0x00, 0x02, 0xFF, 0xD9, 1, 2, 3 } : new byte[] { 9, 9 }).ToArray();
        W(0xFF, 0xE1, (byte)((exif.Length + 2) >> 8), (byte)((exif.Length + 2) & 0xFF)); W(exif);
        W(0xFF, 0xDB, 0x00, 0x05, 0, 1, 2);
        W(0xFF, 0xC0, 0x00, 0x0B, 8, 0, 1, 0, 1, 1, 1, 0x11, 0);
        W(0xFF, 0xDA, 0x00, 0x08, 1, 1, 0, 0, 0x3F, 0);
        var rnd = new Random(5);
        for (int i = 0; i < 3000; i++)
        {
            byte b = (byte)rnd.Next(256);
            if (b == 0xFF) { W(0xFF, 0x00); continue; } // stuffed byte
            W(b);
            if (i == 1000) W(0xFF, 0xD0);             // restart marker
        }
        W(0xFF, 0xD9);
        return ms.ToArray();
    }

    private static byte[] BuildPng()
    {
        var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        void Chunk(string type, byte[] data)
        {
            var len = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(len, (uint)data.Length);
            ms.Write(len);
            byte[] t = Encoding.ASCII.GetBytes(type);
            ms.Write(t); ms.Write(data);
            uint crc = Crc32.Update(Crc32.Update(0, t), data);
            var c = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(c, crc);
            ms.Write(c);
        }
        var ihdr = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(ihdr, 4); BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(4), 4);
        ihdr[8] = 8; ihdr[9] = 2;
        Chunk("IHDR", ihdr);
        var idat = new byte[200]; new Random(3).NextBytes(idat);
        Chunk("IDAT", idat);
        Chunk("IEND", Array.Empty<byte>());
        return ms.ToArray();
    }
}
