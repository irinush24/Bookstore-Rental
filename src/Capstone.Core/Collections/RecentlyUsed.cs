namespace Capstone.Core.Collections;

/// <summary>
/// Lab 05: a generic type of our own. The last few things looked at, newest first, never more than
/// <c>capacity</c> of them. It knows nothing about books — the window uses it for titles, a test for numbers.
/// </summary>
public sealed class RecentlyUsed<T>
{
    private readonly List<T> _items = [];
    private readonly int _capacity;

    public RecentlyUsed(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
    }

    public int Count => _items.Count;

    /// <summary>Newest first. A snapshot: pushing later doesn't change a list you already have.</summary>
    public IReadOnlyList<T> Items => _items.ToArray();

    /// <summary>Puts the value at the front. Already there: it moves to the front. Full: the oldest falls off.</summary>
    public void Push(T item)
    {
        var existing = _items.FindIndex(i => EqualityComparer<T>.Default.Equals(i, item));
        if (existing >= 0)
            _items.RemoveAt(existing);
        else if (_items.Count == _capacity)
            _items.RemoveAt(_items.Count - 1);

        _items.Insert(0, item);
    }
}
