namespace Capstone.Core.Model;

/// <summary>
/// Someone who rents books. A customer is never in the store itself; in the Lab 11 database a
/// customer is the "group" side of the relationship: one customer, many borrowed copies.
/// </summary>
public sealed class Customer : IUser
{
    private readonly List<Book> _borrowed = [];

    public required string UserName { get; init; }

    /// <summary>What this customer currently has. A snapshot, so nobody can edit it from outside.</summary>
    public IReadOnlyList<Book> BorrowedBooks => _borrowed.ToArray();

    public void Borrow(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);
        if (!_borrowed.Contains(book))
            _borrowed.Add(book);
    }

    public void Return(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);
        _borrowed.Remove(book);
    }
}
