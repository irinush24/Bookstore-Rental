using Capstone.Core.Models;
using Capstone.Core.Models.Books;
using Capstone.Core.Models.ViewModels;
using SharpQuest.Contracts;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Capstone.Core.ViewModels;

public sealed class CatalogueViewModel : ICatalogueViewModel
{
    private readonly Library _library;
    private readonly ObservableCollection<IItem> _shown = [];
    private readonly RelayCommand _removeCommand;
    private readonly RelayCommand _clearFilterCommand;
    private readonly RelayCommand _addCommand;

    private string _filter = string.Empty;
    private IItem? _selected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public CatalogueViewModel(IItemStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _library = (Library)store;
        _library.ItemAdded += OnItemAdded;

        _addCommand = new RelayCommand(
            p => { if (p is IItem item) _library.Add(item); },
            p => p is IItem);

        _removeCommand = new RelayCommand(_ => RemoveSelected(), _ => Selected is not null);
        _clearFilterCommand = new RelayCommand(_ => Filter = string.Empty, _ => !string.IsNullOrEmpty(Filter));

        Refill();
    }

    public IEnumerable<IItem> Items => _shown;

    public ICommand AddCommand => _addCommand;
    public ICommand RemoveCommand => _removeCommand;
    public ICommand ClearFilterCommand => _clearFilterCommand;
    
    public int Count => _shown.Count;
    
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
            _removeCommand.RaiseCanExecuteChanged();
        }
    }

    public string Details => Selected switch
    {
        Book book => book.Describe(),
        IItem item => item.DisplayName,
        null => "No item selected."
    };

    private void OnItemAdded(IItem item)
    {
        if (MatchesFilter(item))
        {
            _shown.Add(item);
            Announce(nameof(Count));
        }
    }

    private void RemoveSelected()
    {
        if (Selected is null) return;

        var toRemove = Selected;
        if (_library.Remove(toRemove.Id))
        {
            _shown.Remove(toRemove);
            Announce(nameof(Count));
            Selected = null;
        }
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

        if(_shown.Count != previousCount)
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