using Athar.Core.IO;
using Athar.Core.Ntfs;
using Athar.Core.Model;

namespace Athar.ViewModels;

/// <summary>A drive as reported by the operating system.</summary>
public sealed record DriveEntry(string Root, string Label, long TotalBytes, long FreeBytes, string FormatName,
    bool IsSystem, bool IsReady, bool IsRemovable);

/// <summary>Everything the view models need from the outside world. WPF implements it; tests fake it.</summary>
public interface IPlatform
{
    IReadOnlyList<DriveEntry> ListDrives();
    /// <summary>Opens a drive root such as "E:\" read-only. May throw Win32Exception / IOException.</summary>
    IBlockSource OpenDrive(string root);
    IBlockSource OpenImage(string path);
    string? PickImageFile();
    string? PickFolder();
    string? PickSaveImagePath();
    void OpenInShell(string path);
}

public sealed class DriveViewModel
{
    public DriveViewModel(DriveEntry e)
    {
        Entry = e;
        string letter = e.Root.TrimEnd('\\', '/');
        Title = string.IsNullOrWhiteSpace(e.Label) ? letter : $"{e.Label} ({letter})";
        string fs = e.IsReady ? e.FormatName.ToUpperInvariant() : "";
        IsNtfs = fs == "NTFS";
        Supported = fs != "REFS";
        SizeText = e.TotalBytes > 0 ? Format.Size(e.TotalBytes) : "";
        FreeText = e.IsReady && e.TotalBytes > 0 ? Format.Size(e.FreeBytes) : "";
        FormatText = e.IsReady ? e.FormatName : "RAW";
        KindText = e.IsRemovable ? "فلاشة / قرص خارجي" : "قرص داخلي";

        if (!Supported) Note = Strings.UnsupportedReFS;
        else if (!e.IsReady) Note = Strings.NotReadyNote;
        else if (!IsNtfs) Note = Strings.DeepOnlyNote;
        else if (e.IsSystem) Note = Strings.SystemDriveNote;
        else Note = "";
    }

    public DriveEntry Entry { get; }
    public string Root => Entry.Root;
    public string Title { get; }
    public string SizeText { get; }
    public string FreeText { get; }
    public string FormatText { get; }
    public string KindText { get; }
    public string Note { get; }
    public bool IsNtfs { get; }
    public bool Supported { get; }
    public bool HasNote => Note.Length > 0;
}
