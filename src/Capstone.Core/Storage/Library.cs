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

    /// <summary>Raised after a book is really in. Only this class can raise it.</summary>
    public event Action<IItem>? ItemAdded;

    /// <summary>Raised after a book is really gone.</summary>
    public event Action<IItem>? ItemRemoved;

    /// <summary>Raised by <see cref="CheckForOverdueBooks"/> for every copy that is late, with who has it.</summary>
    public event Action<BorrowedBook, string>? BookOverdue;

    public int Count => _ordered.Count;

    public void Add(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not Book book)
            throw new ArgumentException($"The library only holds books, not {item.GetType().Name}.", nameof(item));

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
    public void CheckForOverdueBooks(DateTime today)
    {
        foreach (var book in _ordered.OfType<BorrowedBook>().Where(b => b.IsOverdue(today)).ToList())
            BookOverdue?.Invoke(book, book.BorrowerId);
    }
}
