using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Athar.Core.Safety;

public enum GuardIssue { None, SameVolume, CannotVerify, NotWritable, NotEnoughSpace }

public sealed record GuardResult(bool Allowed, GuardIssue Issue, string Message)
{
    public static GuardResult Ok { get; } = new(true, GuardIssue.None, "");
}

/// <summary>Describes the device being recovered from, so output can be kept off it.</summary>
/// <param name="DriveRoot">e.g. "E:\" for a live drive; null for a disk image file.</param>
public sealed record SourceIdentity(string? DriveRoot);

/// <summary>Resolves a path to a stable volume identity (the volume GUID path on Windows). Injectable for tests.</summary>
public static class VolumeIdentity
{
    public static Func<string, string?> Resolver { get; set; } = DefaultResolver;

    public static string? Of(string path) => Resolver(path);

    private static string? DefaultResolver(string path)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try { return WindowsResolve(path); } catch (Exception) { return null; }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumePathNameW(string fileName, StringBuilder volumePathName, uint bufferLength);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string mountPoint, StringBuilder volumeName, uint bufferLength);

    [SupportedOSPlatform("windows")]
    private static string? WindowsResolve(string path)
    {
        string full = Path.GetFullPath(path);
        var mount = new StringBuilder(1024);
        if (!GetVolumePathNameW(full, mount, (uint)mount.Capacity)) return null;
        var guid = new StringBuilder(64);
        if (!GetVolumeNameForVolumeMountPointW(mount.ToString(), guid, (uint)guid.Capacity)) return null;
        return guid.ToString().ToUpperInvariant();
    }
}

/// <summary>
/// The rule that protects users from the classic mistake: saving recovered files onto the damaged disk.
/// It fails safe: if the destination cannot be proven to be a different volume, it is refused.
/// </summary>
public static class DestinationGuard
{
    public static Func<string, long?> FreeSpace { get; set; } = DefaultFreeSpace;

    private static long? DefaultFreeSpace(string path)
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace; }
        catch (Exception) { return null; }
    }

    /// <summary>The closest existing ancestor, so checks never create anything on a volume we have not cleared yet.</summary>
    public static string NearestExisting(string path)
    {
        string p = Path.GetFullPath(path);
        while (!Directory.Exists(p))
        {
            string? parent = Path.GetDirectoryName(p);
            if (string.IsNullOrEmpty(parent)) break;
            p = parent;
        }
        return p;
    }

    public static GuardResult Check(string destination, SourceIdentity? source, long requiredBytes)
    {
        if (string.IsNullOrWhiteSpace(destination))
            return new GuardResult(false, GuardIssue.NotWritable, "اختر مجلداً للحفظ.");

        string existing;
        try { existing = NearestExisting(destination); }
        catch (Exception) { return new GuardResult(false, GuardIssue.NotWritable, "مسار الحفظ غير صالح."); }

        if (source?.DriveRoot is { } srcRoot)
        {
            string? srcId = VolumeIdentity.Of(srcRoot);
            string? dstId = VolumeIdentity.Of(existing);
            string dstRoot = Path.GetPathRoot(Path.GetFullPath(existing)) ?? "";
            bool sameRoot = string.Equals(dstRoot.TrimEnd('\\', '/'), srcRoot.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

            if (sameRoot || (srcId != null && dstId != null && srcId == dstId))
                return new GuardResult(false, GuardIssue.SameVolume,
                    "لا تحفظ الملفات على نفس القرص الذي تسترجع منه، لأن الحفظ قد يكتب فوق ملفاتك المحذوفة. اختر قرصاً آخر أو فلاشة.");

            if (srcId == null || dstId == null)
                return new GuardResult(false, GuardIssue.CannotVerify,
                    "لم أتمكن من التأكد أن مكان الحفظ على قرص مختلف. اختر قرصاً آخر معروفاً (مثل فلاشة أو قرص ثانٍ).");
        }

        try
        {
            string probe = Path.Combine(existing, ".athar_write_test_" + Guid.NewGuid().ToString("N"));
            using (File.Create(probe)) { }
            File.Delete(probe);
        }
        catch (Exception)
        {
            return new GuardResult(false, GuardIssue.NotWritable, "لا أستطيع الكتابة في هذا المجلد. اختر مجلداً آخر.");
        }

        long? free = FreeSpace(existing);
        if (free is long f && requiredBytes > 0 && f < requiredBytes + requiredBytes / 20)
            return new GuardResult(false, GuardIssue.NotEnoughSpace,
                "المساحة المتاحة في مكان الحفظ لا تكفي للملفات المحددة. قلّل الملفات أو اختر قرصاً أكبر.");

        return GuardResult.Ok;
    }
}
