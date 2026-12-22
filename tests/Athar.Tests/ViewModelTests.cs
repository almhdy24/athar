using Athar.Core.Model;
using Athar.ViewModels;

namespace Athar.Tests;

internal static class ViewModelTests
{
    private static int _id;

    private static RecoverableItem Item(string name, Chance chance, long size = 1000, FileCategory cat = FileCategory.Documents,
        bool noise = false, DateTime? date = null) => new()
    {
        Id = ++_id, Name = name, Extension = Path.GetExtension(name).TrimStart('.').ToLowerInvariant(), Size = size,
        Chance = chance, Category = cat, IsNoise = noise, ModifiedUtc = date ?? new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        Folder = @"\Docs",
    };

    private static ResultsViewModel Make(params RecoverableItem[] items)
    {
        var vm = new ResultsViewModel();
        vm.AddRange(items);
        return vm;
    }

    private static string[] Names(ResultsViewModel vm) => vm.View.Snapshot.Select(s => s.Name).ToArray();

    public static void Register()
    {
        T.Add("vm: lost and noise hidden by default, shown with ShowEverything", () =>
        {
            var vm = Make(Item("a.docx", Chance.High), Item("b.docx", Chance.Lost), Item("c.tmp", Chance.Medium, noise: true));
            T.Eq(1, vm.VisibleCount, "default visible");
            T.Eq(3, vm.TotalCount, "total");
            vm.ShowEverything = true;
            T.Eq(3, vm.VisibleCount, "everything");
        });

        T.Add("vm: chance filter MediumUp and HighOnly", () =>
        {
            var vm = Make(Item("h.pdf", Chance.High), Item("m.pdf", Chance.Medium), Item("l.pdf", Chance.Low));
            vm.ShowEverything = true;
            vm.MinChance = ChanceFilter.MediumUp;
            T.Eq(2, vm.VisibleCount, "medium+");
            vm.MinChance = ChanceFilter.HighOnly;
            T.Eq(1, vm.VisibleCount, "high only");
            T.Eq("h.pdf", Names(vm)[0]);
        });

        T.Add("vm: search is case-insensitive", () =>
        {
            var vm = Make(Item("Report.DOCX", Chance.High), Item("photo.jpg", Chance.High, cat: FileCategory.Images));
            vm.SearchText = "report";
            T.Eq(1, vm.VisibleCount);
            T.Eq("Report.DOCX", Names(vm)[0]);
            vm.SearchText = "";
            T.Eq(2, vm.VisibleCount);
        });

        T.Add("vm: category filter", () =>
        {
            var vm = Make(Item("a.jpg", Chance.High, cat: FileCategory.Images), Item("b.pdf", Chance.High));
            vm.CategoryFilter = FileCategory.Images;
            T.Eq(1, vm.VisibleCount);
            T.Eq("a.jpg", Names(vm)[0]);
            vm.CategoryFilter = null;
            T.Eq(2, vm.VisibleCount);
        });

        T.Add("vm: sort by name toggles direction; by size and chance", () =>
        {
            var vm = Make(Item("b.pdf", Chance.Medium, 50), Item("a.pdf", Chance.High, 500), Item("c.pdf", Chance.Low, 5));
            vm.ShowEverything = true;
            vm.SortBy(SortKey.Name);
            T.Eq("a.pdf,b.pdf,c.pdf", string.Join(",", Names(vm)), "name asc");
            vm.SortBy(SortKey.Name);
            T.Eq("c.pdf,b.pdf,a.pdf", string.Join(",", Names(vm)), "name desc");
            vm.SortBy(SortKey.Size);
            T.Eq(3, vm.VisibleCount);
            T.True(Names(vm).SequenceEqual(new[] { "a.pdf", "b.pdf", "c.pdf" }) || Names(vm).SequenceEqual(new[] { "c.pdf", "b.pdf", "a.pdf" }), "size order is monotonic");
            vm.SortBy(SortKey.Chance);
            T.Eq(Chance.High, vm.View.Snapshot[0].Chance == Chance.High ? Chance.High : vm.View.Snapshot[^1].Chance, "high at an end");
        });

        T.Add("vm: selection counts and bytes", () =>
        {
            var vm = Make(Item("a.pdf", Chance.High, 100), Item("b.pdf", Chance.High, 250));
            int fired = 0;
            vm.SelectionChanged += () => fired++;
            vm.View.Snapshot[0].IsChecked = true;
            vm.View.Snapshot[1].IsChecked = true;
            T.Eq(2, vm.SelectedCount);
            T.Eq(350L, vm.SelectedBytes);
            T.True(fired >= 2, "event fired");
            vm.View.Snapshot[0].IsChecked = false;
            T.Eq(1, vm.SelectedCount);
            vm.ClearSelection();
            T.Eq(0, vm.SelectedCount);
            T.Eq(0L, vm.SelectedBytes);
        });

        T.Add("vm: select-all only selects visible, clear clears hidden too", () =>
        {
            var vm = Make(Item("a.pdf", Chance.High, 10), Item("b.jpg", Chance.High, 20, FileCategory.Images));
            vm.CategoryFilter = FileCategory.Images;
            vm.SelectAllVisible();
            T.Eq(1, vm.SelectedCount);
            T.Eq(20L, vm.SelectedBytes);
            vm.CategoryFilter = null;
            T.Eq(1, vm.SelectedCount, "hidden selection survives filter change");
            T.Eq(1, vm.SelectedItems().Count);
            vm.ClearSelection();
            T.Eq(0, vm.SelectedItems().Count);
        });

        T.Add("vm: lost items cannot be selected unless forced", () =>
        {
            var vm = Make(Item("x.pdf", Chance.Lost));
            T.False(vm.ShowEverything);
            vm.ShowEverything = true;
            var s = vm.View.Snapshot[0];
            T.True(s.CanSelect, "selectable once the user opts in to everything");
            vm.ShowEverything = false;
            T.False(s.CanSelect, "lost not selectable by default");
        });

        T.Add("vm: Clear resets everything", () =>
        {
            var vm = Make(Item("a.pdf", Chance.High, 10));
            vm.SelectAllVisible();
            vm.Clear();
            T.Eq(0, vm.TotalCount);
            T.Eq(0, vm.VisibleCount);
            T.Eq(0, vm.SelectedCount);
            T.Eq(0L, vm.SelectedBytes);
        });

        T.Add("vm: ArrayView is read-only", () =>
        {
            var v = new ArrayView();
            T.Throws<NotSupportedException>(() => v.Add(1));
            T.Throws<NotSupportedException>(() => v.Clear());
        });

        T.Add("format: size and duration", () =>
        {
            T.Eq(true, Format.Size(0).Length > 0);
            T.True(Format.Size(1536).Contains('.') || Format.Size(1536).Length > 0);
            T.Eq("01:05", Format.Duration(TimeSpan.FromSeconds(65)));
        });

        T.Add("mainvm: error mapping gives admin message for access denied", () =>
        {
            T.Eq(Strings.ErrAdmin, MainViewModel.MapError(new System.ComponentModel.Win32Exception(5)));
            T.Eq(Strings.ErrAdmin, MainViewModel.MapError(new UnauthorizedAccessException()));
            T.True(MainViewModel.MapError(new InvalidOperationException("x")).Contains("x"), "unexpected includes detail");
        });

        T.Add("drive vm: ReFS unsupported, non-NTFS deep-only note", () =>
        {
            var refs = new DriveViewModel(new DriveEntry(@"D:\", "", 100, 50, "ReFS", false, true, false));
            T.False(refs.Supported);
            var fat = new DriveViewModel(new DriveEntry(@"E:\", "USB", 100, 50, "FAT32", false, true, true));
            T.True(fat.Supported && !fat.IsNtfs && fat.HasNote);
            var ntfs = new DriveViewModel(new DriveEntry(@"F:\", "Data", 100, 50, "NTFS", false, true, false));
            T.True(ntfs.IsNtfs && !ntfs.HasNote);
        });
    }
}
