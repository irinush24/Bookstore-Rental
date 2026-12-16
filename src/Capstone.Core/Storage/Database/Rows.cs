using Capstone.Core.Model;

namespace Capstone.Core.Storage.Database;

/// <summary>
/// One book as a row in the <c>Books</c> table. Not the domain class: a row has public setters and a
/// parameterless constructor because EF Core needs them, and the domain classes refuse both on purpose.
/// <see cref="LibraryDatabase"/> turns rows into books through the same <c>BookMapper</c> the file and the API use.
/// </summary>
public sealed class BookRow
{
    public string Id { get; set; } = "";

    /// <summary>The order books were added in. A table has no order of its own; this column gives it one.</summary>
    public int Position { get; set; }

    /// <summary>Which class to build when the row is read back: "AvailableBook" or "BorrowedBook".</summary>
    public string Kind { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>Null for books with no author recorded.</summary>
    public string? Author { get; set; }

    public Genre Category { get; set; }

    public decimal Price { get; set; }

    public string Currency { get; set; } = Money.DefaultCurrency;

    public string? ShelfName { get; set; }

    public string? BorrowerId { get; set; }

    public DateOnly? DueDate { get; set; }

    /// <summary>The foreign key. Nullable, because a book can be in no customer's list at all.</summary>
    public int? CustomerId { get; set; }

    public CustomerRow? Customer { get; set; }
}

/// <summary>
/// One customer — the "group" side of Lab 11's one-to-many: one customer, many books;
/// one book, one customer or none.
/// </summary>
public sealed class CustomerRow
{
    /// <summary>AUTOINCREMENT, so it never goes backwards: ordering by it is ordering by creation.</summary>
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public List<BookRow> Books { get; set; } = [];
}
