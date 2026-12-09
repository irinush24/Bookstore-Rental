using Capstone.Core.Model;
using Capstone.Core.Reflection;
using Capstone.Core.Storage;
using SharpQuest.Contracts;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Capstone.Core.ViewModels;

public sealed class CatalogueViewModel : ICatalogueViewModel
{
    private readonly Library _library;
    private readonly Func<IItem, bool>? _confirmRemove;
    private readonly ObservableCollection<IItem> _shown = [];
    private readonly RelayCommand _removeCommand;
    private readonly RelayCommand _deleteItemCommand;
    private readonly RelayCommand _clearFilterCommand;
    private readonly RelayCommand _addCommand;

    /// <summary>Sort keys, one per grid column: each turns a book into the value that column sorts by.</summary>
    private static readonly Dictionary<string, Func<IItem, object?>> SortKeys = new()
    {
        ["Id"] = item => item.Id,
        ["Title"] = item => item.DisplayName,
        ["Genre"] = item => (item as Book)?.Category.ToString(),
        ["Status"] = item => item switch
        {
            AvailableBook a => "available " + a.ShelfName,
            BorrowedBook b => "out " + b.BorrowerId,
            _ => Book.Classify(item),
        },
        ["Price"] = item => (item as Book)?.Price,
    };

    private string _filter = string.Empty;
    private Func<IItem, bool> _matchesFilter = _ => true;
    private Func<IItem, object?>? _sortKey;
    private bool _sortDescending;
    private string _status = string.Empty;
    private IItem? _selected;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <param name="store">The library this view model shows.</param>
    /// <param name="confirmRemove">
    /// Optional hook asked before anything is deleted; returning false cancels the delete.
    /// The window passes a dialog here; tests leave it out, so deletes go straight through.
    /// </param>
    public CatalogueViewModel(IItemStore store, Func<IItem, bool>? confirmRemove = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        _library = (Library)store;
        _confirmRemove = confirmRemove;
        _library.ItemAdded += OnItemAdded;
        _library.ItemRemoved += OnItemRemoved;

        _addCommand = new RelayCommand(
            p => { if (p is IItem item) _library.Add(item); },
            p => p is IItem);

        _removeCommand = new RelayCommand(_ => Delete(Selected), _ => Selected is not null);
        _deleteItemCommand = new RelayCommand(p => Delete(p as IItem), p => p is IItem);
        _clearFilterCommand = new RelayCommand(_ => Filter = string.Empty, _ => !string.IsNullOrEmpty(Filter));

        Refill();
    }

    public IEnumerable<IItem> Items => _shown;

    public ICommand AddCommand => _addCommand;
    public ICommand RemoveCommand => _removeCommand;

    /// <summary>Deletes the item passed as the parameter (used by the per-row delete buttons).</summary>
    public ICommand DeleteItemCommand => _deleteItemCommand;
    public ICommand ClearFilterCommand => _clearFilterCommand;

    public int Count => _shown.Count;

    public int TotalCount => _library.Count;

    /// <summary>A short message about the last thing that happened, e.g. a deletion.</summary>
    public string Status
    {
        get => _status;
        private set
        {
            if (_status == value) return;
            _status = value;
            Announce();
        }
    }

    public string Filter
    {
        get => _filter;
        set
        {
            var wanted = value ?? string.Empty;
            if (wanted == _filter) return;

            _filter = wanted;
            _matchesFilter = MakeFilter(wanted);
            Announce();
            _clearFilterCommand.RaiseCanExecuteChanged();
            Refill();
        }
    }

    /// <summary>The column the list is sorted by, or null for store order.</summary>
    public string? SortColumn { get; private set; }

    public bool SortDescending => _sortDescending;

    /// <summary>
    /// Sorts by the named column (a key of <see cref="SortKeys"/>). Sorting by the same column again
    /// flips the direction; an unknown column goes back to store order.
    /// </summary>
    public void SortBy(string? column)
    {
        if (column is null || !SortKeys.TryGetValue(column, out var key))
        {
            SortColumn = null;
            _sortKey = null;
            _sortDescending = false;
        }
        else
        {
            _sortDescending = column == SortColumn && !_sortDescending;
            SortColumn = column;
            _sortKey = key;
        }

        Announce(nameof(SortColumn));
        Announce(nameof(SortDescending));
        Refill();
    }

    public IItem? Selected
    {
        get => _selected;
        set
        {
            if (ReferenceEquals(_selected, value)) return;

            _selected = value;
            Announce();
            Announce(nameof(Details));
            Announce(nameof(DetailRows));
            _removeCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>
    /// Lab 12: the selected book as labelled rows ("Title: Dune", "Shelf: Sci-Fi 1"…), read from its
    /// [Show] attributes. Empty when nothing is selected.
    /// </summary>
    public IReadOnlyList<DetailRow> DetailRows => Selected is null ? [] : ItemDetails.Describe(Selected);

    public string Details => Selected switch
    {
        Book book => book.Describe(),
        IItem item => item.DisplayName,
        null => "No item selected."
    };

    private void OnItemAdded(IItem item)
    {
        Announce(nameof(TotalCount));
        if (!_matchesFilter(item)) return;

        if (_sortKey is not null)
        {
            Refill(); // keeps the new book in its sorted place
            return;
        }

        _shown.Add(item);
        Announce(nameof(Count));
    }

    private void OnItemRemoved(IItem item)
    {
        Announce(nameof(TotalCount));
        if (_shown.Remove(item))
            Announce(nameof(Count));

        if (ReferenceEquals(Selected, item))
            Selected = null;
    }

    private void Delete(IItem? item)
    {
        if (item is null) return;
        if (_confirmRemove is not null && !_confirmRemove(item)) return;

        // The store raises ItemRemoved, which updates the list, the counts and the selection.
        if (_library.Remove(item.Id))
            Status = $"Deleted “{item.DisplayName}”.";
    }

    private void Refill()
    {
        var previousCount = _shown.Count;

        IEnumerable<IItem> visible = _library.Where(_matchesFilter);
        if (_sortKey is not null)
        {
            visible = _sortDescending
                ? visible.OrderByDescending(_sortKey, Comparer<object?>.Default)
                : visible.OrderBy(_sortKey, Comparer<object?>.Default);
        }

        var selected = Selected;
        _shown.Clear();
        foreach (var item in visible)
            _shown.Add(item);

        if (_shown.Count != previousCount)
        {
            Announce(nameof(Count));
        }

        // Clearing the list makes the grid drop its selection; put it back if the book is still shown.
        Selected = selected is not null && _shown.Contains(selected) ? selected : null;
    }

    /// <summary>The predicate for a search text: which books stay in the list.</summary>
    private static Func<IItem, bool> MakeFilter(string filter) =>
        string.IsNullOrEmpty(filter)
            ? _ => true
            : item => item.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase);

    private void Announce([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
