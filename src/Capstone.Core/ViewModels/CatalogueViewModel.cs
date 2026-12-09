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

    private string _filter = string.Empty;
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
            Announce();
            _clearFilterCommand.RaiseCanExecuteChanged();
            Refill();
        }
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
        if (MatchesFilter(item))
        {
            _shown.Add(item);
            Announce(nameof(Count));
        }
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

        _shown.Clear();
        foreach (var item in _library)
        {
            if (MatchesFilter(item))
                _shown.Add(item);
        }

        if (_shown.Count != previousCount)
        {
            Announce(nameof(Count));
        }

        if (Selected is not null && !_shown.Contains(Selected))
        {
            Selected = null;
        }
    }

    private bool MatchesFilter(IItem item) =>
        string.IsNullOrEmpty(_filter) ||
        item.DisplayName.Contains(_filter, StringComparison.OrdinalIgnoreCase);

    private void Announce([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
