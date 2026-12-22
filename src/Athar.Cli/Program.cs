using System.Text;
using Athar.Core.IO;
using Athar.Core.Model;
using Athar.Core.Recovery;
using Athar.Core.Safety;
using Athar.Core.Scan;

namespace Athar.Cli;

/// <summary>Command-line front end. Also the harness the end-to-end tests drive.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length < 2) return Usage();

        string cmd = args[0].ToLowerInvariant();
        string source = args[1];
        var flags = new HashSet<string>(args.Where(a => a.StartsWith("--", StringComparison.Ordinal)), StringComparer.OrdinalIgnoreCase);
        var positional = args.Skip(2).Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToList();

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

        try
        {
            using IBlockSource src = OpenSource(source, out SourceIdentity? identity);
            switch (cmd)
            {
                case "info": return Info(src);
                case "scan": return Scan(src, flags, null, identity, cts.Token);
                case "recover":
                    if (positional.Count < 1) return Usage();
                    return Scan(src, flags, positional[0], identity, cts.Token);
                case "image":
                    if (positional.Count < 1) return Usage();
                    return Image(src, positional[0], identity, cts.Token);
                default: return Usage();
            }
        }
        catch (OperationCanceledException) { Console.Error.WriteLine("cancelled"); return 130; }
        catch (DestinationRefusedException ex) { Console.Error.WriteLine("REFUSED: " + ex.Message); return 3; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Console.Error.WriteLine("ERROR: " + ex.Message);
            return 2;
        }
    }

    private static int Usage()
    {
        Console.Error.WriteLine("""
            athar info    <image|X:>
            athar scan    <image|X:> [--deep] [--all]
            athar recover <image|X:> <destination> [--deep] [--all] [--ext=jpg,png] [--carved-only]
            athar image   <image|X:> <output.img>
            """);
        return 1;
    }

    private static IBlockSource OpenSource(string s, out SourceIdentity? identity)
    {
        if (OperatingSystem.IsWindows() && s.Length is 2 or 3 && s[1] == ':' && char.IsLetter(s[0]) && !File.Exists(s))
        {
            string letter = char.ToUpperInvariant(s[0]).ToString();
            identity = new SourceIdentity(letter + @":\");
            long fallback = 0;
            try { fallback = new DriveInfo(letter).TotalSize; } catch (IOException) { }
            return new RawVolumeSource($@"\\.\{letter}:", fallback);
        }
        identity = null;
        return new FileImageSource(s);
    }

    private static int Info(IBlockSource src)
    {
        using var s = ScanSession.Open(src, ownsSource: false);
        Console.WriteLine($"size={src.Length} fs={s.Kind}");
        if (s.Volume != null)
        {
            var g = s.Volume.Geometry;
            Console.WriteLine($"cluster={g.BytesPerCluster} record={g.FileRecordSize} mft_records={s.Volume.MftRecordCount} clusters={g.TotalClusters}");
        }
        if (s.OpenError != null) Console.WriteLine("ntfs_error=" + s.OpenError);
        return 0;
    }

    private static int Scan(IBlockSource src, HashSet<string> flags, string? dest, SourceIdentity? identity, CancellationToken ct)
    {
        using var session = ScanSession.Open(src, ownsSource: false);
        Console.Error.WriteLine($"fs={session.Kind} {(session.OpenError != null ? "(" + session.OpenError + ")" : "")}");
        var progress = new Progress<ScanProgress>(p => Console.Error.Write($"\r{p.Phase} {p.Fraction:P0} found={p.ItemsFound}      "));

        session.QuickScan(progress, ct);
        if (flags.Contains("--deep") || session.Volume == null) session.DeepScan(progress, ct);
        Console.Error.WriteLine();

        bool all = flags.Contains("--all");
        string? extArg = flags.FirstOrDefault(f => f.StartsWith("--ext=", StringComparison.OrdinalIgnoreCase));
        HashSet<string>? exts = extArg?[6..].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(e => e.ToLowerInvariant()).ToHashSet();

        var items = session.Snapshot()
            .Where(i => all || !i.IsNoise)
            .Where(i => exts == null || exts.Contains(i.Extension))
            .Where(i => !flags.Contains("--carved-only") || i.Source == ItemSource.Carved)
            .OrderBy(i => i.Folder, StringComparer.Ordinal).ThenBy(i => i.Name, StringComparer.Ordinal)
            .ToList();

        foreach (var i in items)
            Console.WriteLine($"{i.Source}\t{i.Chance}\t{i.Reason}\t{i.ReusedRatio:0.00}\t{i.Size}\t{i.Extents.Length}\t{i.FullPath}");
        Console.Error.WriteLine($"listed={items.Count} bad_sectors={src.BadRegions.Count}");

        if (dest == null) return 0;

        var result = new Recoverer(session).Recover(items.Where(i => flags.Contains("--include-lost") || i.Chance != Chance.Lost).ToList(),
            new RecoveryOptions { Destination = dest, Source = identity }, null, ct);
        foreach (var r in result.Items)
            Console.WriteLine($"RESULT\t{r.Status}\t{r.Item.FullPath}\t{r.OutputPath}\t{r.Message}");
        Console.Error.WriteLine($"verified={result.Count(RecoveryStatus.Verified)} unverified={result.Count(RecoveryStatus.Unverified)} suspect={result.Count(RecoveryStatus.Suspect)} failed={result.Count(RecoveryStatus.Failed)} root={result.RootFolder}");
        return 0;
    }

    private static int Image(IBlockSource src, string output, SourceIdentity? identity, CancellationToken ct)
    {
        var progress = new Progress<double>(p => Console.Error.Write($"\r{p:P0}   "));
        ImageResult r = DiskImager.Create(src, output, identity, progress, ct);
        Console.Error.WriteLine();
        Console.WriteLine($"copied={r.BytesCopied} bad_sectors={r.BadSectors} aborted={r.Aborted} {r.AbortReason}");
        return r.Aborted ? 4 : 0;
    }
}
