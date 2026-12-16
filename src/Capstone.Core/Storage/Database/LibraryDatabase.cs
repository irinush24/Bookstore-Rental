using System.Diagnostics.CodeAnalysis;
using Capstone.Core.Json;
using Capstone.Core.Model;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SharpQuest.Contracts;

namespace Capstone.Core.Storage.Database;

/// <summary>
/// Lab 11: the library, kept in a SQLite file. Everything <see cref="IItemStore"/> promised still holds,
/// and it survives closing the program.
/// <para>
/// <b>Groups are customers.</b> One customer, many books; one book, one customer or none. A borrowed copy
/// already says who has it, so adding one files it under that customer — creating the customer if needed.
/// </para>
/// <para>
/// Every question is a LINQ query on a <see cref="DbSet{TEntity}"/>, so EF Core turns it into SQL and the
/// database does the searching: <c>FindById</c> is <c>SELECT … WHERE Id = @id</c>, not "load every row and look".
/// </para>
/// </summary>
public sealed class LibraryDatabase : IItemDatabase
{
    private readonly LibraryDbContext _db;

    private LibraryDatabase(LibraryDbContext db) => _db = db;

    /// <summary>
    /// Opens the database in the file at <paramref name="path"/>, creating it and any folder on the way,
    /// and applies every migration it hasn't had. A file that isn't a SQLite database is an
    /// <see cref="InvalidDataException"/>: corrupt is not the same as missing.
    /// </summary>
    public static LibraryDatabase Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var full = Path.GetFullPath(path);
        if (Path.GetDirectoryName(full) is { Length: > 0 } folder)
            Directory.CreateDirectory(folder);   // SQLite makes the file, never the folders on the way to it

        var db = new LibraryDbContext(LibraryDbContext.OptionsFor(full));
        try
        {
            db.Database.Migrate();
            return new LibraryDatabase(db);
        }
        catch (Exception ex) when (IsNotADatabase(ex))
        {
            db.Dispose();
            throw new InvalidDataException($"{Path.GetFileName(full)} isn't a library database.", ex);
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    // ───────── IItemStore ─────────

    public int Count => _db.Books.Count();

    public void Add(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not Book book)
            throw new ArgumentException($"The library only holds books, not {item.GetType().Name}.", nameof(item));

        // Check first: a unique key would refuse it too, but as EF Core's DbUpdateException.
        if (_db.Books.Any(b => b.Id == book.Id))
            throw new ArgumentException($"A book with Id '{book.Id}' is already in the library.", nameof(item));

        var row = ToRow(book);
        row.Position = (_db.Books.Max(b => (int?)b.Position) ?? -1) + 1;

        row.Customer = RowFor(book.Borrower);

        _db.Books.Add(row);
        Save();
    }

    public IItem? FindById(string id) =>
        id is null
            ? null
            : _db.Books.AsNoTracking().Include(b => b.Customer).Where(b => b.Id == id).AsEnumerable().Select(ToBook).FirstOrDefault();

    public IReadOnlyList<IItem> All() =>
        _db.Books.AsNoTracking().Include(b => b.Customer).OrderBy(b => b.Position).AsEnumerable().Select(ToBook).ToList();

    public bool Remove(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        var row = _db.Books.FirstOrDefault(b => b.Id == id);
        if (row is null) return false;

        _db.Books.Remove(row);
        Save();
        return true;
    }

    /// <summary>
    /// Overwrites the stored book with the same Id with <paramref name="item"/>: same row, same position.
    /// A borrowed copy is filed under its borrower (created if needed); an available one under nobody.
    /// </summary>
    public void Replace(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not Book book)
            throw new ArgumentException($"The library only holds books, not {item.GetType().Name}.", nameof(item));

        var row = _db.Books.FirstOrDefault(b => b.Id == book.Id)
            ?? throw new ArgumentException($"There is no book with Id '{book.Id}' to replace.", nameof(item));

        var fresh = ToRow(book);
        row.Kind = fresh.Kind;
        row.DisplayName = fresh.DisplayName;
        row.Author = fresh.Author;
        row.Category = fresh.Category;
        row.Price = fresh.Price;
        row.Currency = fresh.Currency;
        row.ShelfName = fresh.ShelfName;
        row.DueDate = fresh.DueDate;
        // By key: without loading the old customer, setting the navigation to null would change nothing.
        row.CustomerId = null;
        row.Customer = RowFor(book.Borrower);
        Save();
    }

    /// <summary>Makes this database hold the same customers and books as <paramref name="library"/>.</summary>
    public void MirrorFrom(Library library)
    {
        ArgumentNullException.ThrowIfNull(library);

        // An empty library may be a missing file, and that must never empty this copy too.
        if (library.Count > 0)
        {
            foreach (var gone in All().Where(b => library.FindById(b.Id) is null))
                Remove(gone.Id);
            foreach (var gone in Groups().Except(library.Customers.Select(c => c.Name)))
                RemoveGroup(gone);
        }
        foreach (var customer in library.Customers)
            SaveCustomer(customer);

        var mapper = new BookMapper();
        foreach (var book in library)
        {
            var stored = FindById(book.Id);
            if (stored is null)
                Add(book);
            else if (mapper.ToJson(stored) != mapper.ToJson(book))
                Replace(book); // changed in the file since the last copy (an edit, a new author…)
        }
    }

    // ───────── Groups: customers ─────────

    public IReadOnlyList<string> Groups() =>
        _db.Customers.AsNoTracking().OrderBy(c => c.Id).Select(c => c.Name).ToList();

    public void AddGroup(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (_db.Customers.Any(c => c.Name == name))   // SQLite compares text exactly, so this is case-sensitive
            throw new ArgumentException($"There is already a customer called '{name}'.", nameof(name));

        _db.Customers.Add(new CustomerRow { Name = name });
        Save();
    }

    /// <summary>Writes the customer's phone and joining date, creating the customer if the name is new.</summary>
    public void SaveCustomer(Customer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);

        RowFor(customer);
        Save();
    }

    public bool RemoveGroup(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var customer = CustomerNamed(name);
        if (customer is null) return false;

        // Their books go back on the shelf. ON DELETE SET NULL would clear the key by itself, but not the due date.
        foreach (var book in _db.Books.Where(b => b.CustomerId == customer.Id).ToList())
        {
            book.CustomerId = null;
            book.DueDate = null;
        }

        _db.Customers.Remove(customer);
        Save();
        return true;
    }

    public void Assign(string itemId, string group)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(group);

        var book = _db.Books.FirstOrDefault(b => b.Id == itemId)
                   ?? throw new ArgumentException($"There is no book '{itemId}'.", nameof(itemId));
        var customer = CustomerNamed(group)
                       ?? throw new ArgumentException($"There is no customer called '{group}'.", nameof(group));

        // One foreign key per book: pointing it here takes the book out of whichever list it was in.
        book.CustomerId = customer.Id;
        Save();
    }

    public string? GroupOf(string itemId) =>
        itemId is null
            ? null
            : _db.Books.AsNoTracking()
                .Where(b => b.Id == itemId)
                .Select(b => b.Customer == null ? null : b.Customer.Name)
                .FirstOrDefault();

    public IReadOnlyList<IItem> ItemsIn(string group) =>
        group is null
            ? []
            : _db.Books.AsNoTracking()
                .Include(b => b.Customer)
                .Where(b => b.Customer != null && b.Customer.Name == group)
                .OrderBy(b => b.Position)
                .AsEnumerable()
                .Select(ToBook)
                .ToList();

    public void Dispose() => _db.Dispose();

    // ───────── Rows and books ─────────

    private CustomerRow? CustomerNamed(string name) => _db.Customers.FirstOrDefault(c => c.Name == name);

    /// <summary>The tracked row with this customer's name, brought up to date, or a new one. The name is what is unique here.</summary>
    [return: NotNullIfNotNull(nameof(customer))]
    private CustomerRow? RowFor(Customer? customer)
    {
        if (customer is null) return null;

        // Keeps the customer's own number when it is free, so both copies of the shop agree on it.
        var row = CustomerNamed(customer.Name)
            ?? _db.Customers.Add(new CustomerRow
            {
                Id = _db.Customers.Any(c => c.Id == customer.Id) ? 0 : customer.Id, Name = customer.Name,
            }).Entity;
        row.Phone = customer.Phone;
        row.MemberSince = customer.MemberSince;
        return row;
    }

    /// <summary>Writes, then forgets what it tracked, so the next question is answered by the file and nothing else.</summary>
    private void Save()
    {
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private static BookRow ToRow(Book book)
    {
        var dto = BookMapper.ToDto(book);
        return new BookRow
        {
            Id = book.Id,
            Kind = dto.Kind!,
            DisplayName = book.DisplayName,
            Category = book.Category,
            Price = book.Price.Amount,
            Currency = book.Price.Currency,
            ShelfName = dto.ShelfName,
            DueDate = dto.DueDate,
            Author = dto.Author,
        };
    }

    /// <summary>A row back into a book, through the same mapper the file and the API use.</summary>
    private static Book ToBook(BookRow row) =>
        BookMapper.FromDto(new BookDto(row.Kind, row.Id, row.DisplayName, row.Category, row.Price,
            row.ShelfName, DueDate: row.DueDate, Author: row.Author, Currency: row.Currency, CustomerId: row.CustomerId),
            _ => row.Customer is { } c ? new Customer { Id = c.Id, Name = c.Name, Phone = c.Phone, MemberSince = c.MemberSince } : null)
        ?? throw new InvalidDataException($"The row for '{row.Id}' doesn't describe a book.");

    /// <summary>SQLite's "file is not a database" (26) or "database disk image is malformed" (11), however deep it is wrapped.</summary>
    private static bool IsNotADatabase(Exception ex)
    {
        for (Exception? e = ex; e is not null; e = e.InnerException)
            if (e is SqliteException { SqliteErrorCode: 26 or 11 })
                return true;
        return false;
    }
}
