using Capstone.Core.Collections;
using Capstone.Core.Model;
using Capstone.Core.Queries;
using Capstone.Core.Reflection;
using Capstone.Core.Services;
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
    private readonly Func<string, bool>? _confirm;
    private readonly ObservableCollection<IItem> _shown = [];
    private readonly RelayCommand _removeCommand;
    private readonly RelayCommand _deleteItemCommand;
    private readonly RelayCommand _clearFilterCommand;
    private readonly RelayCommand _addCommand;
    private readonly RelayCommand _addNewBookCommand;
    private readonly RelayCommand _editItemCommand;
    private readonly RelayCommand _cancelEditCommand;
    private readonly RelayCommand _previousPageCommand;
    private readonly RelayCommand _nextPageCommand;
    private readonly ObservableCollection<IItem> _pageItems = [];
    private int _page = 1;
    private int _pageSize = 10;

    /// <summary>Sort keys, one per grid column: each turns a book into the value that column sorts by.</summary>
    private static readonly Dictionary<string, Func<IItem, object?>> SortKeys = new()
    {
        ["Id"] = item => item.Id,
        ["Title"] = item => item.DisplayName,
        ["Author"] = item => (item as Book)?.Author,
        ["Genre"] = item => (item as Book)?.Category.ToString(),
        ["Kind"] = item => (item as Book)?.Kind,
        ["Status"] = item => item is Book { Borrower: { } borrower } ? "out " + borrower : "available " + (item as Book)?.ShelfName,
        ["Price"] = item => (item as Book)?.Price.Amount,
    };

    private string _filter = string.Empty;
    private Func<IItem, bool> _matchesFilter = _ => true;
    private Func<IItem, object?>? _sortKey;
    private bool _sortDescending;
    private string _status = string.Empty;
    private IItem? _selected;
    private string _newTitle = string.Empty;
    private string _newAuthor = string.Empty;
    private string _newKind = Book.Kinds[0];
    private Genre _newGenre;
    private string _newPrice = string.Empty;
    private string _newShelf = string.Empty;
    private Book? _editing;

    private readonly ObservableCollection<DueNotice> _dueNotices = [];
    private readonly DueDateReminderService _reminders = new(new EmailNotificationService());
    private DateOnly _today;

    private readonly Func<DateOnly> _clock;
    private readonly RelayCommand _rentCommand;
    private readonly RelayCommand _returnCommand;
    private readonly RecentlyUsed<string> _recentlyReturned = new(3);
    private readonly ObservableCollection<CustomerLine> _customers = [];
    private readonly RelayCommand _addCustomerCommand;
    private readonly RelayCommand _removeCustomerCommand;
    private CustomerLine? _rentTo;
    private CustomerLine? _selectedCustomer;
    private string _newCustomerName = string.Empty;
    private string _newCustomerPhone = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <param name="store">The library this view model shows.</param>
    /// <param name="confirm">
    /// Optional hook shown the question before anything is deleted; returning false cancels the delete.
    /// The window passes a dialog here; tests leave it out, so deletes go straight through.
    /// </param>
    /// <param name="clock">What day it is, asked at every rent and return. Tests pass a fixed day.</param>
    public CatalogueViewModel(IItemStore store, Func<string, bool>? confirm = null, Func<DateOnly>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        _library = (Library)store;
        _confirm = confirm;
        _clock = clock ?? (() => DateOnly.FromDateTime(DateTime.Today));
        _library.ItemAdded += OnItemAdded;
        _library.ItemRemoved += OnItemRemoved;
        _library.ItemReplaced += OnItemReplaced;
        _library.CustomersChanged += RefreshCustomers;

        _addCommand = new RelayCommand(
            p => { if (p is IItem item) _library.Add(item); },
            p => p is IItem);

        _removeCommand = new RelayCommand(_ => Delete(Selected), _ => Selected is not null);
        _deleteItemCommand = new RelayCommand(p => Delete(p as IItem), p => p is IItem);
        _clearFilterCommand = new RelayCommand(_ => Filter = string.Empty, _ => !string.IsNullOrEmpty(Filter));
        _addNewBookCommand = new RelayCommand(_ => SubmitForm(), _ => !string.IsNullOrWhiteSpace(NewTitle));
        _editItemCommand = new RelayCommand(p => StartEdit(p as Book), p => p is Book);
        _cancelEditCommand = new RelayCommand(_ => ClearForm(), _ => IsEditing);
        _previousPageCommand = new RelayCommand(_ => Page--, _ => Page > 1);
        _nextPageCommand = new RelayCommand(_ => Page++, _ => Page < PageCount);

        _rentCommand = new RelayCommand(_ => RentSelected(), _ => Selected is Book { IsOut: false } && RentTo is not null);
        _returnCommand = new RelayCommand(_ => ReturnSelected(), _ => Selected is Book { IsOut: true });
        _addCustomerCommand = new RelayCommand(_ => AddCustomer(), _ => !string.IsNullOrWhiteSpace(NewCustomerName));
        _removeCustomerCommand = new RelayCommand(_ => RemoveCustomer(), _ => SelectedCustomer is not null);

        Refill();
        RefreshDueNotices(_clock());
        RefreshCustomers();
    }

    /// <summary>Rents the selected book to the customer in <see cref="RentTo"/>.</summary>
    public ICommand RentCommand => _rentCommand;

    /// <summary>Takes the selected book back and says what is owed for it.</summary>
    public ICommand ReturnCommand => _returnCommand;

    /// <summary>The customer picked next to the Rent button.</summary>
    public CustomerLine? RentTo
    {
        get => _rentTo;
        set
        {
            if (_rentTo == value) return;
            _rentTo = value;
            Announce();
            _rentCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>The "Customers" panel and the Rent dropdown, by name.</summary>
    public IEnumerable<CustomerLine> Customers => _customers;

    public ICommand AddCustomerCommand => _addCustomerCommand;

    /// <summary>Returns everything the selected customer has, then removes them.</summary>
    public ICommand RemoveCustomerCommand => _removeCustomerCommand;

    public CustomerLine? SelectedCustomer
    {
        get => _selectedCustomer;
        set
        {
            if (_selectedCustomer == value) return;
            _selectedCustomer = value;
            Announce();
            _removeCustomerCommand.RaiseCanExecuteChanged();
        }
    }

    public string NewCustomerName
    {
        get => _newCustomerName;
        set
        {
            if (_newCustomerName == value) return;
            _newCustomerName = value ?? string.Empty;
            Announce();
            _addCustomerCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Optional.</summary>
    public string NewCustomerPhone
    {
        get => _newCustomerPhone;
        set { if (_newCustomerPhone == value) return; _newCustomerPhone = value ?? string.Empty; Announce(); }
    }

    private void AddCustomer()
    {
        try
        {
            var customer = _library.AddCustomer(NewCustomerName, NewCustomerPhone, _clock());
            NewCustomerName = string.Empty;
            NewCustomerPhone = string.Empty;
            Status = $"{customer} is now a customer.";
        }
        catch (ArgumentException ex)
        {
            Status = ex.Message; // the name is taken
        }
    }

    private void RemoveCustomer()
    {
        var customer = SelectedCustomer!.Customer;
        if (_confirm is not null && !_confirm($"Remove {customer}? Any books they still have are returned today.")) return;

        var returned = _library.RemoveCustomer(customer.Id, _clock()) ?? [];
        var fees = returned.TotalFees();
        Status = $"Removed {customer}. Books returned: {returned.Count}." + (fees.Count == 0 ? "" : $" Late fees: {string.Join(", ", fees)}.");
    }

    /// <summary>Rebuilds <see cref="Customers"/>, keeping whoever was picked in the panel and in the dropdown.</summary>
    private void RefreshCustomers()
    {
        var (rentTo, selected) = (RentTo?.Customer.Id, SelectedCustomer?.Customer.Id);

        _customers.Clear();
        foreach (var customer in _library.Customers.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var booksOut = _library.OfType<Book>().Count(b => b.Borrower == customer);
            var fees = _library.Rentals.Where(r => r.Customer == customer.Name).TotalFees();
            _customers.Add(new CustomerLine(customer,
                $"{(customer.Phone.Length == 0 ? "no phone" : customer.Phone)} · since {customer.MemberSince?.ToString("MMM yyyy") ?? "?"}",
                $"{booksOut} out · past late fees: {(fees.Count == 0 ? "none" : string.Join(", ", fees))}"));
        }

        RentTo = _customers.FirstOrDefault(c => c.Customer.Id == rentTo);
        SelectedCustomer = _customers.FirstOrDefault(c => c.Customer.Id == selected);
    }

    /// <summary>What the selected book would cost if it came back today; blank unless it is late.</summary>
    public string FeeInfo => Selected is Book book && book.IsOverdue(_clock())
        ? $"Late fee if returned today: {book.LateFee(_clock())}"
        : string.Empty;

    /// <summary>The trolley by the counter: the last few titles that came back, newest first.</summary>
    public string RecentlyReturned => _recentlyReturned.Count == 0
        ? "Nothing returned yet."
        : string.Join(", ", _recentlyReturned.Items);

    private void RentSelected()
    {
        var rented = _library.Rent(Selected!.Id, RentTo!.Customer.Id, _clock());
        RentTo = null;
        Status = $"“{rented.DisplayName}” is out with {rented.Borrower}, due back {rented.DueDate:dd MMM yyyy}.";
    }

    private void ReturnSelected()
    {
        var rental = _library.Return(Selected!.Id, _clock());
        Status = rental.Fee.Amount == 0
            ? $"“{rental.Title}” is back on time. Nothing to pay."
            : $"“{rental.Title}” is back late. {rental.Customer} owes {rental.Fee}.";
    }

    /// <summary>The side panel: borrowed copies that are late or due back soon, soonest first.</summary>
    public IEnumerable<DueNotice> DueNotices => _dueNotices;

    public int DueCount => _dueNotices.Count;

    /// <summary>
    /// Rebuilds <see cref="DueNotices"/> as of <paramref name="today"/>. Runs at start, whenever a book is
    /// added or removed, and once a day from the window (the day changing alone changes what is due).
    /// </summary>
    public void RefreshDueNotices(DateOnly today)
    {
        _today = today;
        var overdue = _library.Overdue(_today);

        _dueNotices.Clear();
        foreach (var book in overdue.Concat(_reminders.DueSoon(_library, _today)).OrderBy(b => b.DueDate))
            _dueNotices.Add(DueNotice.For(book, _today));

        Announce(nameof(DueCount));
    }

    public IEnumerable<IItem> Items => _shown;

    public ICommand AddCommand => _addCommand;
    public ICommand RemoveCommand => _removeCommand;

    /// <summary>Deletes the item passed as the parameter (used by the per-row delete buttons).</summary>
    public ICommand DeleteItemCommand => _deleteItemCommand;
    public ICommand ClearFilterCommand => _clearFilterCommand;

    /// <summary>
    /// The form's button: adds a new copy, on a shelf, built from the New* fields below; while
    /// <see cref="IsEditing"/>, saves those fields into the book being edited instead.
    /// </summary>
    public ICommand AddNewBookCommand => _addNewBookCommand;

    /// <summary>Loads the book passed as the parameter into the form, to be changed and saved (per-row pencil).</summary>
    public ICommand EditItemCommand => _editItemCommand;

    /// <summary>Leaves edit mode without saving and empties the form.</summary>
    public ICommand CancelEditCommand => _cancelEditCommand;

    /// <summary>
    /// What the grid shows: one page of <see cref="Items"/>. Items itself stays the whole filtered,
    /// sorted list (the Lab 09 contract), and this is a window onto it, kept up to date by RefreshPage.
    /// </summary>
    public IEnumerable<IItem> PageItems => _pageItems;

    /// <summary>The choices in the "per page" dropdown.</summary>
    public IReadOnlyList<int> PageSizes { get; } = [10, 15, 20, 25];

    /// <summary>How many books one page shows. Changing it goes back to page 1.</summary>
    public int PageSize
    {
        get => _pageSize;
        set
        {
            if (value <= 0 || value == _pageSize) return;
            _pageSize = value;
            Announce();
            _page = 1;
            RefreshPage();
        }
    }

    /// <summary>The page shown, from 1. Kept between 1 and <see cref="PageCount"/>.</summary>
    public int Page
    {
        get => _page;
        set
        {
            var wanted = Math.Clamp(value, 1, PageCount);
            if (wanted == _page) return;
            _page = wanted;
            RefreshPage();
        }
    }

    /// <summary>At least 1, so an empty list is "page 1 of 1".</summary>
    public int PageCount => Math.Max(1, (Count + PageSize - 1) / PageSize);

    /// <summary>E.g. "11–20 of 43 · page 2 of 5".</summary>
    public string PageInfo => Count == 0
        ? "No books"
        : $"{(Page - 1) * PageSize + 1}–{Math.Min(Page * PageSize, Count)} of {Count} · page {Page} of {PageCount}";

    public ICommand PreviousPageCommand => _previousPageCommand;
    public ICommand NextPageCommand => _nextPageCommand;

    /// <summary>True while the form holds a book being edited rather than a new one.</summary>
    public bool IsEditing => _editing is not null;

    /// <summary>The form button's text.</summary>
    public string SubmitLabel => IsEditing ? "Save" : "Add";

    /// <summary>The choices in the form's kind dropdown.</summary>
    public IReadOnlyList<string> Kinds => Book.Kinds;

    /// <summary>Decides the rental period and the late rate, so a new book needs one and an edited book can change it.</summary>
    public string NewKind
    {
        get => _newKind;
        set { if (_newKind == value || value is null) return; _newKind = value; Announce(); }
    }

    public IReadOnlyList<Genre> Genres { get; } = Enum.GetValues<Genre>();

    public string NewTitle
    {
        get => _newTitle;
        set
        {
            if (_newTitle == value) return;
            _newTitle = value ?? string.Empty;
            Announce();
            _addNewBookCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Optional: a book may have no author recorded.</summary>
    public string NewAuthor
    {
        get => _newAuthor;
        set { if (_newAuthor == value) return; _newAuthor = value ?? string.Empty; Announce(); }
    }

    public Genre NewGenre
    {
        get => _newGenre;
        set { if (_newGenre == value) return; _newGenre = value; Announce(); }
    }

    /// <summary>Kept as text so a typo becomes a status message instead of a silently ignored edit.</summary>
    public string NewPrice
    {
        get => _newPrice;
        set { if (_newPrice == value) return; _newPrice = value ?? string.Empty; Announce(); }
    }

    public string NewShelf
    {
        get => _newShelf;
        set { if (_newShelf == value) return; _newShelf = value ?? string.Empty; Announce(); }
    }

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
            _page = 1; // a new search starts at its first match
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
        _page = 1;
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
            Announce(nameof(FeeInfo));
            _removeCommand.RaiseCanExecuteChanged();
            _rentCommand.RaiseCanExecuteChanged();
            _returnCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>
    /// Lab 12: the selected book as labelled rows ("Title: Dune", "Shelf: Sci-Fi 1"…), read from its
    /// [Show] attributes. Properties with nothing in them (no borrower, no author) are left out.
    /// </summary>
    public IReadOnlyList<DetailRow> DetailRows =>
        Selected is null ? [] : ItemDetails.Describe(Selected).Where(row => row.Value.Length > 0).ToList();

    public string Details => Selected switch
    {
        Book book => book.Describe(),
        IItem item => item.DisplayName,
        null => "No item selected."
    };

    private void OnItemAdded(IItem item)
    {
        Announce(nameof(TotalCount));
        OnLoansChanged(item);
        if (!_matchesFilter(item)) return;

        if (_sortKey is not null)
        {
            Refill(); // keeps the new book in its sorted place
            return;
        }

        _shown.Add(item);
        Announce(nameof(Count));
        RefreshPage();
    }

    private void OnItemRemoved(IItem item)
    {
        Announce(nameof(TotalCount));
        OnLoansChanged(item);
        if (_shown.Remove(item))
        {
            Announce(nameof(Count));
            RefreshPage(); // the next book moves up into the gap; the last page may vanish
        }

        if (ReferenceEquals(_editing, item))
            ClearForm(); // the book being edited is gone: nothing left to save into

        if (ReferenceEquals(Selected, item))
            Selected = null;
    }

    private void Delete(IItem? item)
    {
        if (item is null) return;
        if (_confirm is not null && !_confirm($"Delete “{item.DisplayName}” from the library?")) return;

        // The store raises ItemRemoved, which updates the list, the counts and the selection.
        if (_library.Remove(item.Id))
            Status = $"Deleted “{item.DisplayName}”.";
    }

    private void OnItemReplaced(IItem old, IItem updated)
    {
        // The form holds the old copy: saving it later would undo this change (a rental, say).
        if (ReferenceEquals(_editing, old)) ClearForm();

        var wasSelected = ReferenceEquals(Selected, old);
        Refill(); // the edit may change where it sorts or whether the search still matches
        if (wasSelected && _pageItems.Contains(updated))
            Selected = updated;
        OnLoansChanged(old, updated);

        // Whoever returned it (the button, or a customer being removed), it goes on the trolley.
        if (old is Book { IsOut: true } && updated is Book { IsOut: false })
        {
            _recentlyReturned.Push(updated.DisplayName);
            Announce(nameof(RecentlyReturned));
        }
    }

    /// <summary>Both side panels are about books that are out, so nothing else needs to refresh them.</summary>
    private void OnLoansChanged(params IItem[] items)
    {
        if (!items.Any(i => i is Book { IsOut: true })) return;
        RefreshDueNotices(_today);
        RefreshCustomers();
    }

    private void StartEdit(Book? book)
    {
        if (book is null) return;

        _editing = book;
        NewTitle = book.DisplayName;
        NewAuthor = book.Author;
        NewGenre = book.Category;
        NewPrice = book.Price.Amount.ToString("0.00");
        NewShelf = book.ShelfName;
        NewKind = book.Kind;
        Selected = book;
        AnnounceEditMode();
        Status = $"Editing “{book.DisplayName}”. Change the fields above, then Save.";
    }

    private void SubmitForm()
    {
        if (!TryReadPrice(out var amount)) return;
        var price = new Money(amount, _editing?.Price.Currency ?? Money.DefaultCurrency);

        if (_editing is null)
        {
            AddNewBook(price);
            return;
        }

        // A loan keeps its due date even if the kind changes: that is the date the customer was told.
        var updated = BookFromForm(_editing.Id, price) with { Borrower = _editing.Borrower, DueDate = _editing.DueDate };
        _library.Replace(updated);
        Status = $"Saved changes to “{updated.DisplayName}”.";
        ClearForm();
    }

    private Book BookFromForm(string id, Money price) => Book.Create(NewKind, id, NewTitle)! with
    {
        Author = NewAuthor, Category = NewGenre, Price = price, ShelfName = NewShelf,
    };

    private bool TryReadPrice(out decimal price)
    {
        price = 0;
        if (string.IsNullOrWhiteSpace(NewPrice) || (decimal.TryParse(NewPrice, out price) && price >= 0))
            return true;

        Status = $"“{NewPrice}” isn't a valid price.";
        return false;
    }

    /// <summary>Empties the form and leaves edit mode.</summary>
    private void ClearForm()
    {
        _editing = null;
        NewTitle = string.Empty;
        NewAuthor = string.Empty;
        NewPrice = string.Empty;
        NewShelf = string.Empty;
        AnnounceEditMode();
    }

    private void AnnounceEditMode()
    {
        Announce(nameof(IsEditing));
        Announce(nameof(SubmitLabel));
        _cancelEditCommand.RaiseCanExecuteChanged();
    }

    private void AddNewBook(Money price)
    {

        // Catalogue numbers follow the seed data (b1, b2…): take the first free one.
        var next = _library.Count + 1;
        while (_library.Any(i => i.Id == $"b{next}")) next++;

        var book = BookFromForm($"b{next}", price);
        _addCommand.Execute(book);
        ShowPageOf(book); // new books go at the end, likely on another page: bring it into view

        Status = $"Added “{book.DisplayName}” as #{book.Id}.";
        NewTitle = string.Empty;
        NewAuthor = string.Empty;
        NewPrice = string.Empty;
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

        RefreshPage();

        // Clearing the list makes the grid drop its selection; put it back if the book is still shown.
        Selected = selected is not null && _pageItems.Contains(selected) ? selected : null;
    }

    /// <summary>
    /// Rebuilds <see cref="PageItems"/> from <see cref="Items"/> for the current page. Left alone when the
    /// page already holds the right books, so adding a book on another page doesn't disturb the grid.
    /// </summary>
    private void RefreshPage()
    {
        _page = Math.Clamp(_page, 1, PageCount);
        var wanted = _shown.Skip((_page - 1) * _pageSize).Take(_pageSize).ToList();

        if (!wanted.SequenceEqual(_pageItems))
        {
            var selected = Selected;
            _pageItems.Clear(); // the grid drops its selection here…
            foreach (var item in wanted)
                _pageItems.Add(item);
            // …so put it back while the book is still on this page; on another page nothing is selected.
            Selected = selected is not null && _pageItems.Contains(selected) ? selected : null;
        }

        Announce(nameof(Page));
        Announce(nameof(PageCount));
        Announce(nameof(PageInfo));
        _previousPageCommand.RaiseCanExecuteChanged();
        _nextPageCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Turns to the page <paramref name="item"/> is on and selects it.</summary>
    private void ShowPageOf(IItem item)
    {
        var index = _shown.IndexOf(item);
        if (index < 0) return;
        Page = index / _pageSize + 1;
        Selected = item;
    }

    /// <summary>The predicate for a search text: which books stay in the list.</summary>
    private static Func<IItem, bool> MakeFilter(string filter) =>
        string.IsNullOrEmpty(filter)
            ? _ => true
            : item => item.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase);

    private void Announce([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
