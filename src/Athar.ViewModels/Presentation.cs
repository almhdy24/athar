using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using Athar.Core.Model;

namespace Athar.ViewModels;

public static class Format
{
    public static string Size(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double v = bytes;
        int u = 0;
        while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
        return (u == 0 ? v.ToString("0", CultureInfo.InvariantCulture) : v.ToString(v >= 100 ? "0" : "0.#", CultureInfo.InvariantCulture)) + " " + units[u];
    }

    public static string Date(DateTime? utc)
        => utc is DateTime d ? d.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "";

    public static string Duration(TimeSpan t)
        => t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
}

/// <summary>A row in the results list: the item plus its selection state and display strings.</summary>
public sealed class SelectableItem : ObservableObject
{
    private bool _checked;
    private readonly Action<SelectableItem>? _changed;

    public SelectableItem(RecoverableItem item, Action<SelectableItem>? changed)
    {
        Item = item;
        _changed = changed;
        SizeText = Format.Size(item.Size);
        DateText = Format.Date(item.ModifiedUtc);
        FolderText = item.Folder;
        ChanceText = Strings.ChanceName(item.Chance);
        ChanceGlyph = Strings.ChanceGlyph(item.Chance);
        ReasonText = Strings.ReasonText(item.Reason, item.ReusedRatio);
        CategoryText = Strings.CategoryName(item.Category);
    }

    public RecoverableItem Item { get; }
    public string Name => Item.Name;
    public string SizeText { get; }
    public string DateText { get; }
    public string FolderText { get; }
    public string ChanceText { get; }
    public string ChanceGlyph { get; }
    public string ReasonText { get; }
    public string CategoryText { get; }
    public Chance Chance => Item.Chance;
    public bool CanSelect => Item.Chance != Chance.Lost || ForceSelectable;
    public bool ForceSelectable { get; set; }

    public bool IsChecked
    {
        get => _checked;
        set
        {
            if (value && !CanSelect) value = false;
            if (Set(ref _checked, value)) _changed?.Invoke(this);
        }
    }

    /// <summary>Sets the check state without notifying the owner (used for bulk operations that update totals themselves).</summary>
    internal void SetCheckedSilently(bool value)
    {
        if (value && !CanSelect) value = false;
        if (_checked == value) return;
        _checked = value;
        Raise(nameof(IsChecked));
    }
}

/// <summary>Read-only list over an array that raises Reset: lets a virtualizing ListView show hundreds of thousands of rows.</summary>
public sealed class ArrayView : IList, INotifyCollectionChanged
{
    private SelectableItem[] _items = Array.Empty<SelectableItem>();

    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    public void Replace(SelectableItem[] items)
    {
        _items = items;
        CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    public SelectableItem[] Snapshot => _items;
    public int Count => _items.Length;
    public bool IsReadOnly => true;
    public bool IsFixedSize => true;
    public bool IsSynchronized => false;
    public object SyncRoot => this;

    public object? this[int index]
    {
        get => _items[index];
        set => throw new NotSupportedException();
    }

    public IEnumerator GetEnumerator() => _items.GetEnumerator();
    public bool Contains(object? value) => value is SelectableItem s && Array.IndexOf(_items, s) >= 0;
    public int IndexOf(object? value) => value is SelectableItem s ? Array.IndexOf(_items, s) : -1;
    public void CopyTo(Array array, int index) => _items.CopyTo(array, index);
    public int Add(object? value) => throw new NotSupportedException();
    public void Clear() => throw new NotSupportedException();
    public void Insert(int index, object? value) => throw new NotSupportedException();
    public void Remove(object? value) => throw new NotSupportedException();
    public void RemoveAt(int index) => throw new NotSupportedException();
}
