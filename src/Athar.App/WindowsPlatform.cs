using System.Diagnostics;
using System.IO;
using Athar.Core.IO;
using Athar.ViewModels;
using Microsoft.Win32;

namespace Athar.App;

internal sealed class WindowsPlatform : IPlatform
{
    public IReadOnlyList<DriveEntry> ListDrives()
    {
        string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        var list = new List<DriveEntry>();
        foreach (DriveInfo d in DriveInfo.GetDrives())
        {
            if (d.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
            bool removable = d.DriveType == DriveType.Removable;
            bool system = string.Equals(d.Name, sysRoot, StringComparison.OrdinalIgnoreCase);
            try
            {
                if (!d.IsReady) { list.Add(new DriveEntry(d.Name, "", 0, 0, "", system, false, removable)); continue; }
                list.Add(new DriveEntry(d.Name, d.VolumeLabel, d.TotalSize, d.AvailableFreeSpace, d.DriveFormat, system, true, removable));
            }
            catch (IOException) { list.Add(new DriveEntry(d.Name, "", 0, 0, "", system, false, removable)); }
            catch (UnauthorizedAccessException) { list.Add(new DriveEntry(d.Name, "", 0, 0, "", system, false, removable)); }
        }
        return list;
    }

    public IBlockSource OpenDrive(string root)
    {
        string letter = root.TrimEnd('\\', '/');
        return new RawVolumeSource(@"\\.\" + letter);
    }

    public IBlockSource OpenImage(string path) => new FileImageSource(path);

    public string? PickImageFile()
    {
        var dlg = new OpenFileDialog { Title = "اختر ملف نسخة القرص", Filter = "نسخة قرص (*.img;*.dd;*.raw;*.bin)|*.img;*.dd;*.raw;*.bin|كل الملفات (*.*)|*.*" };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickFolder()
    {
        var dlg = new OpenFolderDialog { Title = "اختر مجلد حفظ الملفات المستردة" };
        return dlg.ShowDialog() == true ? dlg.FolderName : null;
    }

    public string? PickSaveImagePath()
    {
        var dlg = new SaveFileDialog { Title = "حفظ نسخة القرص", Filter = "نسخة قرص (*.img)|*.img", FileName = "athar-disk.img" };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public void OpenInShell(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception) { /* nothing sensible to do; the path is shown in the UI */ }
    }
}
