using Athar.Core.Model;

namespace Athar.Core.Scan;

public enum HeaderCheck { Unknown, Match, Mismatch }

public static class FileTypes
{
    private static readonly HashSet<string> Images = new()
        { "jpg", "jpeg", "png", "gif", "bmp", "webp", "heic", "heif", "tif", "tiff", "cr2", "nef", "dng", "arw", "raw", "svg", "psd" };
    private static readonly HashSet<string> Documents = new()
        { "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "txt", "rtf", "odt", "ods", "odp", "csv", "epub", "accdb", "mdb", "pub", "vsd", "db", "sqlite" };
    private static readonly HashSet<string> Video = new()
        { "mp4", "mov", "avi", "mkv", "wmv", "flv", "3gp", "m4v", "webm", "mpg", "mpeg", "ts" };
    private static readonly HashSet<string> Audio = new()
        { "mp3", "wav", "m4a", "aac", "ogg", "opus", "flac", "wma", "amr" };
    private static readonly HashSet<string> Archives = new()
        { "zip", "rar", "7z", "tar", "gz", "iso", "apk", "bak" };

    private static readonly HashSet<string> NoiseExtensions = new()
        { "tmp", "log", "etl", "cab", "dll", "sys", "mui", "manifest", "cache", "pf", "ldb", "lock", "dat", "ini", "cat", "mum", "nls", "pyc", "tmp~", "partial", "crdownload", "chk", "bin" };

    private static readonly string[] NoiseFolders =
    {
        @"\windows\", @"\programdata\", @"\program files", @"\appdata\local\temp", @"\appdata\local\microsoft\",
        @"\appdata\local\google\", @"\appdata\roaming\microsoft\", @"\appdata\local\packages\", @"\system volume information",
        @"\cache\", @"\code cache\", @"\gpucache\", @"\inetcache\", @"\temporary internet files", @"\$extend", @"\node_modules\",
        @"\.git\", @"\$windows.~bt", @"\windows.old\", @"\recovery\",
    };

    public static string ExtensionOf(string name)
    {
        int dot = name.LastIndexOf('.');
        if (dot <= 0 || dot == name.Length - 1) return "";
        string e = name[(dot + 1)..];
        return e.Length > 8 ? "" : e.ToLowerInvariant();
    }

    public static FileCategory CategoryOf(string ext)
    {
        if (Images.Contains(ext)) return FileCategory.Images;
        if (Documents.Contains(ext)) return FileCategory.Documents;
        if (Video.Contains(ext)) return FileCategory.Video;
        if (Audio.Contains(ext)) return FileCategory.Audio;
        if (Archives.Contains(ext)) return FileCategory.Archives;
        return FileCategory.Other;
    }

    /// <summary>System/cache/temp clutter that makes up most of any deleted-file list.</summary>
    public static bool IsNoise(string folder, string name, string ext, long size)
    {
        if (size <= 0) return true;
        if (name.StartsWith("~$", StringComparison.Ordinal) || name.StartsWith(".", StringComparison.Ordinal)) return true;
        if (NoiseExtensions.Contains(ext)) return true;
        // Keep the user's own files visible even when the extension is generic.
        if (CategoryOf(ext) != FileCategory.Other &&
            !folder.Contains(@"\appdata\", StringComparison.OrdinalIgnoreCase) &&
            !folder.StartsWith(@"\windows\", StringComparison.OrdinalIgnoreCase) &&
            !folder.StartsWith(@"\program", StringComparison.OrdinalIgnoreCase)) return false;
        foreach (string n in NoiseFolders)
            if (folder.Contains(n, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>Does the start of the content look like what the extension claims?</summary>
    public static HeaderCheck CheckHeader(string ext, ReadOnlySpan<byte> h)
    {
        if (h.Length < 4) return HeaderCheck.Unknown;
        bool? ok = ext switch
        {
            "jpg" or "jpeg" => h[0] == 0xFF && h[1] == 0xD8,
            "png" => h[0] == 0x89 && h[1] == 'P' && h[2] == 'N' && h[3] == 'G',
            "gif" => h[0] == 'G' && h[1] == 'I' && h[2] == 'F',
            "bmp" => h[0] == 'B' && h[1] == 'M',
            "pdf" => h[0] == '%' && h[1] == 'P' && h[2] == 'D' && h[3] == 'F',
            "zip" or "docx" or "xlsx" or "pptx" or "odt" or "ods" or "odp" or "jar" or "apk" or "epub" =>
                h[0] == 'P' && h[1] == 'K',
            "7z" => h[0] == '7' && h[1] == 'z' && h[2] == 0xBC && h[3] == 0xAF,
            "rar" => h[0] == 'R' && h[1] == 'a' && h[2] == 'r' && h[3] == '!',
            "doc" or "xls" or "ppt" => h[0] == 0xD0 && h[1] == 0xCF && h[2] == 0x11 && h[3] == 0xE0,
            "mp4" or "m4v" or "m4a" or "mov" or "3gp" =>
                h.Length >= 8 && ((h[4] == 'f' && h[5] == 't' && h[6] == 'y' && h[7] == 'p') ||
                                  (h[4] == 'm' && h[5] == 'o' && h[6] == 'o' && h[7] == 'v') ||
                                  (h[4] == 'm' && h[5] == 'd' && h[6] == 'a' && h[7] == 't') ||
                                  (h[4] == 'w' && h[5] == 'i' && h[6] == 'd' && h[7] == 'e') ||
                                  (h[4] == 'f' && h[5] == 'r' && h[6] == 'e' && h[7] == 'e')),
            "avi" => h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F',
            "wav" => h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F',
            "mp3" => (h[0] == 'I' && h[1] == 'D' && h[2] == '3') || (h[0] == 0xFF && (h[1] & 0xE0) == 0xE0),
            "db" or "sqlite" or "sqlite3" => h.Length >= 6 && h[0] == 'S' && h[1] == 'Q' && h[2] == 'L' && h[3] == 'i' && h[4] == 't' && h[5] == 'e',
            _ => null,
        };
        return ok switch { null => HeaderCheck.Unknown, true => HeaderCheck.Match, false => HeaderCheck.Mismatch };
    }
}
