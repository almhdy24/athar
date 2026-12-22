using System.Text;
using Athar.Core.Carving;
using Athar.Core.IO;
using Athar.Core.Model;
using Athar.Core.Ntfs;
using Athar.Core.Safety;
using Athar.Core.Scan;

namespace Athar.Core.Recovery;

public sealed class DestinationRefusedException : Exception
{
    public GuardResult Result { get; }
    public DestinationRefusedException(GuardResult result) : base(result.Message) => Result = result;
}

public sealed class RecoveryOptions
{
    public required string Destination { get; init; }
    /// <summary>Identity of the device being read, so output can be refused on the same volume.</summary>
    public SourceIdentity? Source { get; init; }
    public bool Verify { get; init; } = true;
}

public sealed class RecoveryResult
{
    public List<RecoveryItemResult> Items { get; } = new();
    public string RootFolder { get; set; } = "";
    public string? ReportPath { get; set; }
    public bool Cancelled { get; set; }
    public string? StoppedReason { get; set; }
    public long BytesWritten { get; set; }

    public int Count(RecoveryStatus s) => Items.Count(i => i.Status == s);
}

/// <summary>Copies selected items to a safe destination, then verifies each file and writes a report.</summary>
public sealed class Recoverer
{
    private const int BufferSize = 1 << 20;
    private readonly ScanSession _session;

    public Recoverer(ScanSession session) => _session = session;

    public RecoveryResult Recover(IReadOnlyList<RecoverableItem> items, RecoveryOptions options,
        IProgress<RecoveryProgress>? progress, CancellationToken ct)
    {
        long required = items.Sum(i => i.Size);
        GuardResult guard = DestinationGuard.Check(options.Destination, options.Source, required);
        if (!guard.Allowed) throw new DestinationRefusedException(guard); // enforced here, not only in the UI

        string root = Path.Combine(Path.GetFullPath(options.Destination), $"Athar_{DateTime.Now:yyyyMMdd_HHmm}");
        Directory.CreateDirectory(root);

        ClusterBitmap? fresh = null;
        if (_session.Volume != null)
        {
            try { fresh = _session.Volume.LoadBitmap(); } catch (NtfsException) { fresh = null; }
        }

        var result = new RecoveryResult { RootFolder = root };
        byte[] buffer = new byte[BufferSize];

        for (int i = 0; i < items.Count; i++)
        {
            if (ct.IsCancellationRequested) { result.Cancelled = true; break; }
            RecoverableItem item = items[i];
            progress?.Report(new RecoveryProgress(i, items.Count, result.BytesWritten, item.Name));

            RecoveryItemResult r;
            try { r = RecoverOne(item, root, fresh, buffer, options, ct, result); }
            catch (OperationCanceledException) { result.Cancelled = true; break; } // keep what is done, still write the report
            result.Items.Add(r);
            if (r.Status != RecoveryStatus.Failed) result.BytesWritten += item.Size;

            if (r.Message.StartsWith(DiskFullMarker, StringComparison.Ordinal))
            {
                result.StoppedReason = "نفدت مساحة مكان الحفظ. الملفات التي سُجّلت قبل ذلك سليمة.";
                break;
            }
        }

        result.ReportPath = WriteReport(root, result);
        progress?.Report(new RecoveryProgress(result.Items.Count, items.Count, result.BytesWritten, ""));
        return result;
    }

    private const string DiskFullMarker = "[disk-full]";

    private RecoveryItemResult RecoverOne(RecoverableItem item, string root, ClusterBitmap? fresh, byte[] buffer,
        RecoveryOptions options, CancellationToken ct, RecoveryResult overall)
    {
        var res = new RecoveryItemResult { Item = item };
        string? outPath = null;
        try
        {
            // 1. Is the file record still the deleted one we scanned? (A live system keeps writing.)
            double reusedNow = item.ReusedRatio;
            if (item.Source == ItemSource.Mft && _session.Volume != null)
            {
                MftRecord? rec = _session.Volume.ReadRecord(item.RecordNumber);
                if (rec == null || rec.InUse || rec.Sequence != item.Sequence)
                    return Fail(res, "سجل الملف تغيّر على القرص (استُخدم لملف آخر) فلم أستطع استرجاعه.");
            }
            if (fresh != null && _session.Volume != null && item.Extents.Length > 0)
                reusedNow = ChanceEvaluator.ReusedRatio(item.Extents, item.Size, _session.Volume.Geometry.BytesPerCluster, fresh);

            // 2. Copy.
            outPath = FileNameSanitizer.BuildPath(root, item.Folder, item.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            outPath = FileNameSanitizer.MakeUnique(outPath);

            bool complete = true;
            using (var fs = new FileStream(outPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize))
            {
                if (item.ResidentData != null)
                {
                    int n = (int)Math.Min(item.ResidentData.Length, item.Size);
                    fs.Write(item.ResidentData, 0, n);
                }
                else
                {
                    var map = new ExtentMap(item.Extents);
                    long pos = 0;
                    while (pos < item.Size)
                    {
                        ct.ThrowIfCancellationRequested();
                        int want = (int)Math.Min(buffer.Length, item.Size - pos);
                        Span<byte> span = buffer.AsSpan(0, want);
                        int got = map.Read(_session.Source, pos, span);
                        if (got < want) { span[got..].Clear(); complete = false; }
                        // bytes past the initialized size are defined as zero
                        if (pos + want > item.InitializedSize)
                        {
                            long zeroFrom = Math.Max(0, item.InitializedSize - pos);
                            span[(int)zeroFrom..].Clear();
                        }
                        fs.Write(buffer, 0, want);
                        pos += want;
                    }
                }
            }
            res.OutputPath = outPath;

            try
            {
                if (item.ModifiedUtc is DateTime m) File.SetLastWriteTimeUtc(outPath, m);
                if (item.CreatedUtc is DateTime c) File.SetCreationTimeUtc(outPath, c);
            }
            catch (Exception) { /* timestamps are cosmetic */ }

            if (!complete) { res.Status = RecoveryStatus.Suspect; res.Message = "خريطة الملف ناقصة: الجزء الناقص مُلئ بأصفار."; return res; }

            // 3. Verify.
            Verify(res, outPath, item, reusedNow, options.Verify);
            return res;
        }
        catch (OperationCanceledException)
        {
            TryDelete(outPath);
            throw;
        }
        catch (IOException ex) when (IsDiskFull(ex))
        {
            TryDelete(outPath);
            return Fail(res, DiskFullMarker + " نفدت المساحة.");
        }
        catch (DiskUnreadableException ex)
        {
            TryDelete(outPath);
            return Fail(res, "القرص المصدر لا يُقرأ جيداً: " + ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(outPath);
            return Fail(res, "تعذّرت كتابة الملف: " + ex.Message);
        }
    }

    private static bool IsDiskFull(IOException ex) => (ex.HResult & 0xFFFF) is 112 or 39; // ERROR_DISK_FULL / ERROR_HANDLE_DISK_FULL

    private static RecoveryItemResult Fail(RecoveryItemResult r, string message)
    {
        r.Status = RecoveryStatus.Failed;
        r.Message = message;
        return r;
    }

    private static void TryDelete(string? path)
    {
        if (path == null) return;
        try { File.Delete(path); } catch (Exception) { /* best effort on our own output file */ }
    }

    private static void Verify(RecoveryItemResult res, string path, RecoverableItem item, double reusedNow, bool verify)
    {
        if (!verify)
        {
            res.Status = RecoveryStatus.Unverified;
            res.Message = "تم بدون تحقق.";
            return;
        }

        var verdict = FormatValidator.Validate(path, item.Extension, item.Size);
        bool overwritten = reusedNow > 0;

        switch (verdict)
        {
            case ValidationVerdict.Valid when !overwritten:
                res.Status = RecoveryStatus.Verified;
                res.Message = "تم التحقق من بنية الملف.";
                break;
            case ValidationVerdict.Valid:
                res.Status = RecoveryStatus.Suspect;
                res.Message = "الملف يبدو سليماً، لكن جزءاً من مساحته كُتب عليه بعد الحذف؛ افتحه وتأكد.";
                break;
            case ValidationVerdict.Invalid:
                res.Status = RecoveryStatus.Suspect;
                res.Message = overwritten
                    ? "الملف تالف: جزء من مساحته كُتب عليه بعد الحذف."
                    : "بنية الملف غير سليمة؛ قد يكون مجزّأً أو تالفاً.";
                break;
            default:
                if (overwritten) { res.Status = RecoveryStatus.Suspect; res.Message = "جزء من مساحة الملف كُتب عليه بعد الحذف؛ قد يكون تالفاً."; }
                else { res.Status = RecoveryStatus.Unverified; res.Message = "لا توجد طريقة تحقق لهذا النوع من الملفات؛ افتحه وتأكد."; }
                break;
        }
    }

    // ------------------------------------------------------------------ report

    private static string WriteReport(string root, RecoveryResult result)
    {
        string path = Path.Combine(root, "أثر_تقرير.csv");
        using var w = new StreamWriter(path, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        w.WriteLine("الاسم,المسار الأصلي,الحجم (بايت),الحالة,الملاحظة,المسار الجديد");
        foreach (var r in result.Items)
        {
            string status = r.Status switch
            {
                RecoveryStatus.Verified => "تم التحقق",
                RecoveryStatus.Unverified => "بدون تحقق",
                RecoveryStatus.Suspect => "مشكوك فيه",
                _ => "فشل",
            };
            w.WriteLine(string.Join(",", Csv(r.Item.Name), Csv(r.Item.FullPath), r.Item.Size, Csv(status), Csv(r.Message), Csv(r.OutputPath ?? "")));
        }
        return path;
    }

    private static string Csv(string s)
    {
        // quote, and defuse spreadsheet formula injection from hostile file names
        if (s.Length > 0 && (s[0] is '=' or '+' or '-' or '@' or '\t' or '\r')) s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}

public enum ValidationVerdict { Valid, Invalid, Unknown }

/// <summary>Checks a recovered file's structure with the same size-walking logic the carvers use.</summary>
public static class FormatValidator
{
    private const long AllowedTrailer = 16L * 1024 * 1024; // e.g. camera/phone trailers after a JPEG's EOI

    public static ValidationVerdict Validate(string path, string ext, long expectedSize)
    {
        ICarver? carver = Carvers.ForExtension(ext);
        if (carver == null)
        {
            // no structural validator: at least compare the header with the extension
            try
            {
                using var src = new FileImageSource(path);
                byte[] head = new byte[16];
                src.ReadFully(0, head);
                return FileTypes.CheckHeader(ext, head) == HeaderCheck.Mismatch ? ValidationVerdict.Invalid : ValidationVerdict.Unknown;
            }
            catch (IOException) { return ValidationVerdict.Unknown; }
        }

        try
        {
            using var src = new FileImageSource(path);
            CarveHit? hit = carver.TryCarve(new PagedReader(src, 0, src.Length));
            if (hit == null) return ValidationVerdict.Invalid;
            if (hit.Size > src.Length) return ValidationVerdict.Invalid;
            return src.Length - hit.Size <= AllowedTrailer ? ValidationVerdict.Valid : ValidationVerdict.Invalid;
        }
        catch (IOException) { return ValidationVerdict.Unknown; }
    }
}
