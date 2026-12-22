using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Athar.Core.IO;
using Athar.Core.Model;
using Athar.ViewModels;

namespace Athar.App;

/// <summary>
/// Documentation helper, used only by CI: <c>Athar.exe --screenshots &lt;outDir&gt; &lt;diskImage&gt; &lt;destDir&gt;</c>.
/// Drives the real UI through a scan of a real NTFS image and a real recovery, rendering each step to PNG.
/// It changes nothing about normal use: without the flag the app never reaches this code.
/// </summary>
internal sealed record TourArgs(string OutDir, string Image, string Destination)
{
    public static TourArgs? Parse(string[] args)
    {
        int i = Array.IndexOf(args, "--screenshots");
        return i >= 0 && args.Length > i + 3 ? new TourArgs(args[i + 1], args[i + 2], args[i + 3]) : null;
    }
}

/// <summary>Real Windows platform, except that the file/folder pickers answer from the command line.</summary>
internal sealed class TourPlatform : IPlatform
{
    private readonly WindowsPlatform _real = new();
    private readonly TourArgs _a;
    public TourPlatform(TourArgs a) => _a = a;
    public IReadOnlyList<DriveEntry> ListDrives() => _real.ListDrives();
    public IBlockSource OpenDrive(string root) => _real.OpenDrive(root);
    public IBlockSource OpenImage(string path) => _real.OpenImage(path);
    public string? PickImageFile() => _a.Image;
    public string? PickFolder() { Directory.CreateDirectory(_a.Destination); return _a.Destination; }
    public string? PickSaveImagePath() => null;
    public void OpenInShell(string path) { }
}

public partial class MainWindow
{
    private async Task RunTourAsync(TourArgs a)
    {
        int code = 0;
        try
        {
            Directory.CreateDirectory(a.OutDir);
            Width = 1280; Height = 800;
            await Settle(800);
            Snap(a, "01-choose-source");

            _vm.OpenImageCommand.Execute(null);
            await Settle(150);
            if (_vm.Step == Step.Scanning) Snap(a, "02-scanning");
            await Until(() => _vm.Step != Step.Scanning, 120_000);
            if (_vm.Step != Step.Results) throw new InvalidOperationException("scan did not reach results: " + _vm.ErrorMessage);
            await Settle(800);
            FocusFirst(s => s.Item.Category == FileCategory.Images && s.Chance == Chance.High);
            await Settle(1200);
            Snap(a, "03-results");

            var images = _vm.Results.Categories.FirstOrDefault(c => c.Category == FileCategory.Images);
            if (images != null)
            {
                CategoryList.SelectedItem = images;
                await Settle(800);
                FocusFirst(s => s.Chance == Chance.High && s.Name.Contains("البحر"));
                await Settle(1200);
                Snap(a, "04-filter-images");
                CategoryList.SelectedIndex = 0;
                await Settle(500);
            }

            _vm.DeepScanCommand.Execute(null);
            await Settle(300);
            if (_vm.DeepRunning) Snap(a, "05-deep-scan-running");
            await Until(() => !_vm.DeepRunning, 300_000);
            await Settle(800);
            Snap(a, "06-after-deep-scan");

            _vm.Results.ShowEverything = true;
            await Settle(800);
            Snap(a, "07-show-everything");
            _vm.Results.ShowEverything = false;
            await Settle(800);

            _vm.SelectAllCommand.Execute(null);
            _vm.BrowseDestinationCommand.Execute(null);
            await Settle(800);
            Snap(a, "08-ready-to-recover");

            _vm.RecoverCommand.Execute(null);
            await Settle(100);
            if (_vm.Step == Step.Recovering) Snap(a, "09-recovering");
            await Until(() => _vm.Step != Step.Recovering, 300_000);
            if (_vm.Step != Step.Done) throw new InvalidOperationException("recovery did not finish: " + _vm.ErrorMessage);
            await Settle(800);
            Snap(a, "10-done");
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(a.OutDir, "tour-error.txt"), ex.ToString());
            code = 1;
        }
        Application.Current.Shutdown(code);
    }

    private void FocusFirst(Func<SelectableItem, bool> pick)
    {
        var s = _vm.Results.View.Snapshot.FirstOrDefault(pick) ?? _vm.Results.View.Snapshot.FirstOrDefault();
        if (s != null) _vm.Results.Focused = s;
    }

    private static async Task Settle(int ms)
    {
        await Task.Delay(ms);
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static async Task Until(Func<bool> cond, int timeoutMs)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!cond())
        {
            if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("tour step timed out");
            await Task.Delay(100);
        }
    }

    /// <summary>Renders the window's client area (as the user sees it, without the OS title bar) at 1.5x.</summary>
    private void Snap(TourArgs a, string name)
    {
        UpdateLayout();
        var root = (FrameworkElement)VisualTreeHelper.GetChild(this, 0);
        // CI screens are 1024x768, which clamps the window; lay the client area out at a typical laptop size instead.
        var size = new Size(1280, 800);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        const double scale = 1.5;
        int w = (int)Math.Ceiling(root.ActualWidth * scale), h = (int)Math.Ceiling(root.ActualHeight * scale);
        var rtb = new RenderTargetBitmap(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Background ?? Brushes.White, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }
        rtb.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var f = File.Create(Path.Combine(a.OutDir, name + ".png"));
        enc.Save(f);
    }
}
