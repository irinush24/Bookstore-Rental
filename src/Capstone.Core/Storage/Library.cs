using System.Collections;
using Capstone.Core.Model;
using SharpQuest.Contracts;

namespace Capstone.Core.Storage;

/// <summary>
/// The store. A list keeps insertion order; a dictionary makes lookups fast.
/// Both have to agree, so every change goes through Add and Remove.
/// Lab 05: it is also a collection — foreach works on it, and it indexes by position and by Id.
/// Lab 06: it announces changes, so anything that cares (the window, the file) can listen
/// without the library knowing about it.
/// </summary>
public sealed class Library : IItemStore, IEnumerable<IItem>
{
    private readonly List<Book> _ordered = [];
    private readonly Dictionary<string, Book> _byId = new(StringComparer.Ordinal);
    private readonly List<Customer> _customers = [];
    private readonly List<Rental> _rentals = [];

    /// <summary>Raised after a book is really in. Only this class can raise it.</summary>
    public event Action<IItem>? ItemAdded;

    /// <summary>Raised after a book is really gone.</summary>
    public event Action<IItem>? ItemRemoved;

    /// <summary>Raised after <see cref="Replace"/> swapped a book for its edited copy: (old, new).</summary>
    public event Action<IItem, IItem>? ItemReplaced;

    /// <summary>Raised by <see cref="CheckForOverdueBooks"/> for every copy that is late, with who has it.</summary>
    public event Action<Book, Customer>? BookOverdue;

    /// <summary>Raised after a customer was added or removed.</summary>
    public event Action? CustomersChanged;

    /// <summary>In the order they joined. A snapshot.</summary>
    public IReadOnlyList<Customer> Customers => _customers.ToArray();

    /// <summary>Every rental that ended, oldest first, with the fee it cost. A snapshot.</summary>
    public IReadOnlyList<Rental> Rentals => _rentals.ToArray();

    public int Count => _ordered.Count;

    public void Add(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not Book book)
            throw new ArgumentException($"The library only holds books, not {item.GetType().Name}.", nameof(item));

        RequireKnownBorrower(book);

        if (!_byId.TryAdd(book.Id, book))
            throw new ArgumentException($"A book with Id '{book.Id}' is already in the library.", nameof(item));

        _ordered.Add(book);

        // After the change, never before: a subscriber that reads Count must see the new number.
        ItemAdded?.Invoke(book);
    }

    /// <summary>
    /// Adds the books one at a time, in order. A null or a duplicate stops the batch with the same
    /// exception <see cref="Add"/> throws; whatever came before it stays added. Returns how many went in.
    /// </summary>
    public int AddAll(params IItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var added = 0;
        foreach (var item in items)
        {
            Add(item);
            added++;
        }
        return added;
    }

    public IItem? FindById(string id) => id is null ? null : _byId.GetValueOrDefault(id);

    /// <summary>The first book whose title is exactly <paramref name="name"/>. A blank name finds nothing.</summary>
    public bool TryFindByName(string? name, out IItem? result)
    {
        result = string.IsNullOrWhiteSpace(name)
            ? null
            : _ordered.FirstOrDefault(b => b.DisplayName == name);
        return result is not null;
    }

    // ToArray copies, so callers get a snapshot rather than a live view of _ordered.
    public IReadOnlyList<IItem> All() => _ordered.ToArray();

    public bool Remove(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!_byId.Remove(id, out var book))
            return false;

        _ordered.Remove(book);
        ItemRemoved?.Invoke(book);
        return true;
    }

    /// <summary>
    /// Swaps the book with the same Id for <paramref name="item"/>, keeping its place in the order.
    /// This is how an edit is saved: a book never changes once it is made.
    /// </summary>
    public void Replace(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not Book book)
            throw new ArgumentException($"The library only holds books, not {item.GetType().Name}.", nameof(item));
        if (!_byId.TryGetValue(book.Id, out var old))
            throw new ArgumentException($"There is no book with Id '{book.Id}' to replace.", nameof(item));
        RequireKnownBorrower(book);

        _byId[book.Id] = book;
        _ordered[_ordered.IndexOf(old)] = book;
        ItemReplaced?.Invoke(old, book);
    }

    /// <summary>A borrower who isn't in <see cref="Customers"/> would be lost the next time the library is saved.</summary>
    private void RequireKnownBorrower(Book book)
    {
        if (book.Borrower is { } borrower && !_customers.Contains(borrower))
            throw new ArgumentException($"'{book.DisplayName}' is lent to '{borrower}', who isn't a customer here.", nameof(book));
    }

    // ───────── Customers ─────────

    /// <summary>Adds someone new under the next free number. Names are unique, ignoring case: the dropdown shows nothing else.</summary>
    public Customer AddCustomer(string name, string phone = "", DateOnly? memberSince = null)
    {
        var customer = new Customer
        {
            Id = _customers.Select(c => c.Id).DefaultIfEmpty(0).Max() + 1, Name = name, Phone = phone, MemberSince = memberSince,
        };
        AddCustomer(customer);
        return customer;
    }

    /// <summary>Adds a customer who already has a number, such as one read from the file.</summary>
    public void AddCustomer(Customer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);
        if (_customers.Any(c => c.Id == customer.Id || string.Equals(c.Name, customer.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"There is already a customer called '{customer.Name}' or numbered {customer.Id}.", nameof(customer));

        _customers.Add(customer);
        CustomersChanged?.Invoke();
    }

    /// <summary>
    /// Returns everything the customer has, then removes them. Gives back those returns, with any fees;
    /// null when there is no such customer. Their past rentals stay.
    /// </summary>
    public IReadOnlyList<Rental>? RemoveCustomer(int customerId, DateOnly today)
    {
        if (_customers.Find(c => c.Id == customerId) is not { } customer) return null;

        var returned = _ordered.Where(b => b.Borrower == customer).ToList().Select(b => Return(b.Id, today)).ToList();
        _customers.Remove(customer);
        CustomersChanged?.Invoke();
        return returned;
    }

    // ───────── Renting ─────────

    /// <summary>
    /// Hands the copy to a customer. It is due back after the rental period of its kind.
    /// Throws <see cref="ArgumentException"/> for an unknown book or customer, and
    /// <see cref="InvalidOperationException"/> when somebody already has it.
    /// </summary>
    public Book Rent(string id, int customerId, DateOnly today)
    {
        var book = Find(id);
        var customer = _customers.Find(c => c.Id == customerId)
            ?? throw new ArgumentException($"There is no customer number {customerId}.", nameof(customerId));
        if (book.IsOut)
            throw new InvalidOperationException($"'{book.DisplayName}' is already out.");

        var rented = book with { Borrower = customer, DueDate = today.AddDays(book.RentalDays) };
        Replace(rented);
        return rented;
    }

    /// <summary>Puts the copy back on its shelf. The result, also kept in <see cref="Rentals"/>, says what the customer owes.</summary>
    public Rental Return(string id, DateOnly today)
    {
        var book = Find(id);
        if (book.Borrower is null)
            throw new InvalidOperationException($"'{book.DisplayName}' isn't out with anyone.");

        var rental = new Rental
        {
            Title = book.DisplayName, Author = book.Author, Customer = book.Borrower.Name,
            DueDate = book.DueDate, ReturnedOn = today, Fee = book.LateFee(today),
        };
        _rentals.Add(rental); // before Replace: its event saves the library, and the fee has to be in that save
        Replace(book with { Borrower = null, DueDate = null });
        return rental;
    }

    /// <summary>Puts back rentals read from the file.</summary>
    public void RestoreRentals(IEnumerable<Rental> rentals) => _rentals.AddRange(rentals);

    private Book Find(string id) =>
        (Book?)FindById(id) ?? throw new ArgumentException($"There is no book with Id '{id}'.", nameof(id));

    /// <summary>By position, in the order books were added.</summary>
    public IItem this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _ordered.Count);
            return _ordered[index];
        }
    }

    /// <summary>By Id. Null when nothing has that Id — same answer as FindById.</summary>
    public IItem? this[string id] => FindById(id);

    /// <summary>Lab 04: every book describes itself, and each kind does it its own way.</summary>
    public IReadOnlyList<string> DescribeAll() => _ordered.Select(b => b.Describe()).ToList();

    /// <summary>
    /// An iterator we wrote. `yield return` hands books out one at a time, as the caller asks for them,
    /// so `foreach (var b in library)` never builds a second list.
    /// </summary>
    public IEnumerator<IItem> GetEnumerator()
    {
        foreach (var book in _ordered)
            yield return book;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Books whose title contains the text, in store order. Lazy, like GetEnumerator.</summary>
    public IEnumerable<IItem> Matching(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        foreach (var book in _ordered)
            if (book.DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase))
                yield return book;
    }

    // ───────── Lab 06: functions as values ─────────

    public void ForEach(Action<IItem> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        foreach (var book in _ordered)
            action(book);
    }

    public IEnumerable<IItem> Where(Func<IItem, bool> keep)
    {
        ArgumentNullException.ThrowIfNull(keep);
        return Filter();

        // A local iterator, so the null check above runs now and not on the first MoveNext.
        IEnumerable<IItem> Filter()
        {
            foreach (var book in _ordered)
                if (keep(book))
                    yield return book;
        }
    }

    public IEnumerable<string> Map(Func<IItem, string> describe)
    {
        ArgumentNullException.ThrowIfNull(describe);
        return Project();

        IEnumerable<string> Project()
        {
            foreach (var book in _ordered)
                yield return describe(book);
        }
    }

    /// <summary>Raises <see cref="BookOverdue"/> for every borrowed copy whose due date is before <paramref name="today"/>.</summary>
    public void CheckForOverdueBooks(DateOnly today)
    {
        foreach (var book in _ordered.Where(b => b.IsOverdue(today)).ToList())
            BookOverdue?.Invoke(book, book.Borrower!);
    }
}
