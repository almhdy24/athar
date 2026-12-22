namespace Athar.Core.Recovery;

/// <summary>Makes any NTFS name safe to create on any Windows volume (invalid characters, reserved names, length).</summary>
public static class FileNameSanitizer
{
    private static readonly HashSet<char> Invalid = new("\\/:*?\"<>|");

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static string Segment(string name, int maxLength = 120)
    {
        var sb = new System.Text.StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(c < 32 || Invalid.Contains(c) ? '_' : c);
        string s = sb.ToString().TrimStart(' ').TrimEnd(' ', '.');
        if (s.Length == 0) return "_";

        int dot = s.IndexOf('.');
        string stem = dot < 0 ? s : s[..dot];
        if (Reserved.Contains(stem)) s = "_" + s;

        if (s.Length > maxLength)
        {
            int ext = s.LastIndexOf('.');
            string e = ext > 0 && s.Length - ext <= 16 ? s[ext..] : "";
            s = s[..(maxLength - e.Length)].TrimEnd(' ', '.') + e;
        }
        return s;
    }

    /// <summary>Sanitizes a folder like \Users\Ali\Docs into safe relative segments (no drive, no leading slash).</summary>
    public static string[] Folder(string folder)
        => folder.Split('\\', StringSplitOptions.RemoveEmptyEntries).Select(x => Segment(x, 80)).ToArray();

    /// <summary>
    /// Builds root\folder\name keeping the whole path under <paramref name="maxTotal"/> characters (Explorer-friendly):
    /// first shortens folder segments, then drops middle folders, finally shortens the file name (keeping its extension).
    /// </summary>
    public static string BuildPath(string root, string folder, string name, int maxTotal = 240)
    {
        List<string> segs = Folder(folder).ToList();
        string file = Segment(name, 120);

        string Make(IReadOnlyList<string> s, string f) => Path.Combine(new[] { root }.Concat(s).Append(f).ToArray());
        static string Cut(string x, int limit)
        {
            if (x.Length <= limit) return x;
            string c = x[..limit].TrimEnd(' ', '.');
            return c.Length == 0 ? "_" : c;
        }

        for (int limit = 80; limit >= 8; limit -= 8)
        {
            var cut = segs.Select(x => Cut(x, limit)).ToList();
            if (Make(cut, file).Length <= maxTotal) return Make(cut, file);
            if (limit <= 8) segs = cut;
        }

        while (segs.Count > 2 && Make(segs, file).Length > maxTotal) segs.RemoveAt(segs.Count / 2);

        if (Make(segs, file).Length > maxTotal)
        {
            int prefix = Make(segs, "x").Length - 1;
            file = Segment(file, Math.Max(12, maxTotal - prefix));
        }
        return Make(segs, file);
    }

    /// <summary>Returns a path that does not exist yet by appending " (2)", " (3)"...</summary>
    public static string MakeUnique(string path)
    {
        if (!File.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path)!;
        string stem = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        for (int i = 2; i < 100000; i++)
        {
            string candidate = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(candidate)) return candidate;
        }
        throw new IOException("Cannot find a free file name");
    }
}
