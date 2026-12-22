using System.Collections.ObjectModel;
using Athar.Core.Model;

namespace Athar.ViewModels;

public enum SortKey { Chance, Name, Size, Date }
public enum ChanceFilter { Any, MediumUp, HighOnly }

public sealed class CategoryCount : ObservableObject
{
    private int _count;
    private bool _selected;

    public CategoryCount(FileCategory? category) => Category = category;

    public FileCategory? Category { get; }
    public string Name => Category is FileCategory c ? Strings.CategoryName(c) : Strings.CategoryAll;
    public int Count { get => _count; set => Set(ref _count, value); }
    public bool IsSelected { get => _selected; set => Set(ref _selected, value); }
}

/// <summary>
/// Holds every found item and exposes a filtered, sorted, virtualizable view plus selection totals.
/// Filtering runs off the UI thread when a UI context exists (latest request wins).
/// </summary>
public sealed class ResultsViewModel : ObservableObject
{
    private readonly object _gate = new();
    private readonly List<SelectableItem> _all = new();
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private int _version;

    private string _search = "";
    private FileCategory? _category;
    private ChanceFilter _chanceFilter = ChanceFilter.Any;
    private bool _showEverything;
    private SortKey _sortKey = SortKey.Chance;
    private bool _sortDescending = true;
    private int _visibleCount;
    private int _totalCount;
    private int _selectedCount;
    private long _selectedBytes;
    private SelectableItem? _focused;

    public ResultsViewModel()
    {
        Categories.Add(new CategoryCount(null) { IsSelected = true });
        foreach (FileCategory c in Enum.GetValues<FileCategory>()) Categories.Add(new CategoryCount(c));
    }

    public ArrayView View { get; } = new();
    public ObservableCollection<CategoryCount> Categories { get; } = new();

    public event Action? SelectionChanged;

    public string SearchText { get => _search; set { if (Set(ref _search, value)) Refresh(); } }

    public FileCategory? CategoryFilter
    {
        get => _category;
        set
        {
            if (!Set(ref _category, value)) return;
            foreach (var c in Categories) c.IsSelected = c.Category == value;
            Refresh();
        }
    }

    public ChanceFilter MinChance { get => _chanceFilter; set { if (Set(ref _chanceFilter, value)) Refresh(); } }

    public bool ShowEverything
    {
        get => _showEverything;
        set
        {
            if (!Set(ref _showEverything, value)) return;
            lock (_gate) foreach (var s in _all) s.ForceSelectable = value;
            Refresh();
        }
    }

    public SortKey SortKey { get => _sortKey; private set => Set(ref _sortKey, value); }
    public bool SortDescending { get => _sortDescending; private set => Set(ref _sortDescending, value); }

    public int VisibleCount { get => _visibleCount; private set => Set(ref _visibleCount, value); }
    public int TotalCount { get => _totalCount; private set => Set(ref _totalCount, value); }
    public int SelectedCount { get => _selectedCount; private set => Set(ref _selectedCount, value); }
    public long SelectedBytes { get => _selectedBytes; private set => Set(ref _selectedBytes, value); }
    public SelectableItem? Focused { get => _focused; set => Set(ref _focused, value); }

    public void SortBy(SortKey key)
    {
        if (SortKey == key) SortDescending = !SortDescending;
        else { SortKey = key; SortDescending = key is SortKey.Chance or SortKey.Size or SortKey.Date; }
        Refresh();
    }

    public void AddRange(IEnumerable<RecoverableItem> items)
    {
        lock (_gate)
        {
            foreach (var it in items) _all.Add(new SelectableItem(it, OnChecked) { ForceSelectable = _showEverything });
            TotalCount = _all.Count;
        }
        Refresh();
    }

    public void Clear()
    {
        lock (_gate) _all.Clear();
        TotalCount = 0;
        SelectedCount = 0;
        SelectedBytes = 0;
        Focused = null;
        Refresh();
    }

    private void OnChecked(SelectableItem s)
    {
        int d = s.IsChecked ? 1 : -1;
        SelectedCount += d;
        SelectedBytes += d * s.Item.Size;
        SelectionChanged?.Invoke();
    }

    public void SelectAllVisible()
    {
        foreach (var s in View.Snapshot) s.SetCheckedSilently(true);
        RecountSelection();
    }

    public void ClearSelection()
    {
        SelectableItem[] all;
        lock (_gate) all = _all.ToArray();
        foreach (var s in all) s.SetCheckedSilently(false);
        RecountSelection();
    }

    private void RecountSelection()
    {
        int n = 0;
        long bytes = 0;
        lock (_gate)
            foreach (var s in _all)
                if (s.IsChecked) { n++; bytes += s.Item.Size; }
        SelectedCount = n;
        SelectedBytes = bytes;
        SelectionChanged?.Invoke();
    }

    public List<RecoverableItem> SelectedItems()
    {
        lock (_gate) return _all.Where(s => s.IsChecked).Select(s => s.Item).ToList();
    }

    // ------------------------------------------------------------------ filtering

    private sealed record Snapshot(string Search, FileCategory? Category, ChanceFilter Chance, bool Everything, SortKey Key, bool Desc);

    private bool PassesBase(SelectableItem s, Snapshot f)
    {
        RecoverableItem it = s.Item;
        if (!f.Everything)
        {
            if (it.IsNoise || it.Chance == Chance.Lost) return false;
        }
        if (f.Chance == ChanceFilter.MediumUp && it.Chance < Chance.Medium) return false;
        if (f.Chance == ChanceFilter.HighOnly && it.Chance < Chance.High) return false;
        if (f.Search.Length > 0 && it.Name.IndexOf(f.Search, StringComparison.OrdinalIgnoreCase) < 0 &&
            it.Folder.IndexOf(f.Search, StringComparison.OrdinalIgnoreCase) < 0) return false;
        return true;
    }

    private void Refresh()
    {
        int version = Interlocked.Increment(ref _version);
        var f = new Snapshot(_search.Trim(), _category, _chanceFilter, _showEverything, _sortKey, _sortDescending);
        SelectableItem[] all;
        lock (_gate) all = _all.ToArray();

        if (_ui == null)
        {
            Apply(version, Compute(all, f));
            return;
        }
        Task.Run(() => Compute(all, f)).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully) _ui.Post(_ => Apply(version, t.Result), null);
        });
    }

    private (SelectableItem[] Items, int[] Counts) Compute(SelectableItem[] all, Snapshot f)
    {
        var counts = new int[Enum.GetValues<FileCategory>().Length + 1];
        var list = new List<SelectableItem>();
        foreach (var s in all)
        {
            if (!PassesBase(s, f)) continue;
            counts[0]++;
            counts[1 + (int)s.Item.Category]++;
            if (f.Category == null || s.Item.Category == f.Category) list.Add(s);
        }

        Comparison<SelectableItem> cmp = f.Key switch
        {
            SortKey.Name => (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase),
            SortKey.Size => (a, b) => a.Item.Size.CompareTo(b.Item.Size),
            SortKey.Date => (a, b) => Nullable.Compare(a.Item.ModifiedUtc, b.Item.ModifiedUtc),
            _ => (a, b) => a.Item.Chance.CompareTo(b.Item.Chance),
        };
        // stable, deterministic: primary key, then newest first, then name
        list.Sort((a, b) =>
        {
            int c = cmp(a, b);
            if (f.Desc) c = -c;
            if (c != 0) return c;
            c = Nullable.Compare(b.Item.ModifiedUtc, a.Item.ModifiedUtc);
            return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.Ordinal);
        });
        return (list.ToArray(), counts);
    }

    private void Apply(int version, (SelectableItem[] Items, int[] Counts) r)
    {
        if (version != Volatile.Read(ref _version)) return; // a newer request superseded this one
        View.Replace(r.Items);
        VisibleCount = r.Items.Length;
        Categories[0].Count = r.Counts[0];
        foreach (var c in Categories.Skip(1)) c.Count = r.Counts[1 + (int)c.Category!.Value];
    }
}
