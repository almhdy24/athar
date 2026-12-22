using Athar.Core.IO;
using Athar.Core.Safety;

namespace Athar.Core.Recovery;

public sealed class ImageResult
{
    public string ImagePath { get; init; } = "";
    public string? BadMapPath { get; init; }
    public long BytesCopied { get; init; }
    public int BadSectors { get; init; }
    public bool Aborted { get; init; }
    public string? AbortReason { get; init; }
}

/// <summary>
/// Copies a (possibly failing) disk to an image file once, skipping unreadable sectors and recording them.
/// Scanning the image afterwards means the failing disk is read a single time instead of many times.
/// </summary>
public static class DiskImager
{
    public static ImageResult Create(IBlockSource src, string imagePath, SourceIdentity? source,
        IProgress<double>? progress, CancellationToken ct)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(imagePath))!;
        GuardResult guard = DestinationGuard.Check(dir, source, src.Length);
        if (!guard.Allowed) throw new DestinationRefusedException(guard);

        const int block = 1 << 20;
        byte[] buf = new byte[block];
        long pos = 0;
        bool aborted = false;
        string? reason = null;
        int lastPercent = -1;

        using (var fs = new FileStream(imagePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, block))
        {
            try
            {
                while (pos < src.Length)
                {
                    ct.ThrowIfCancellationRequested();
                    int want = (int)Math.Min(block, src.Length - pos);
                    int got = src.Read(pos, buf.AsSpan(0, want));
                    if (got < want) buf.AsSpan(got, want - got).Clear();
                    fs.Write(buf, 0, want);
                    pos += want;

                    int percent = (int)(pos * 100 / Math.Max(1, src.Length));
                    if (percent != lastPercent) { lastPercent = percent; progress?.Report(percent / 100.0); }
                }
            }
            catch (DiskUnreadableException ex)
            {
                aborted = true;
                reason = ex.Message;
            }
        }

        string? badMap = null;
        var bad = src.BadRegions.Snapshot();
        if (bad.Count > 0)
        {
            badMap = imagePath + ".badmap.txt";
            File.WriteAllLines(badMap, bad.Select(b => $"{b.Offset}\t{b.Length}"));
        }

        return new ImageResult
        {
            ImagePath = imagePath,
            BadMapPath = badMap,
            BytesCopied = pos,
            BadSectors = bad.Count,
            Aborted = aborted,
            AbortReason = reason,
        };
    }
}
