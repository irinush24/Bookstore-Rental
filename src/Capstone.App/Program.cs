using Capstone.Core.Json;
using Capstone.Core.Model;
using Capstone.Core.Queries;
using Capstone.Core.Reflection;
using Capstone.Core.Services;
using Capstone.Core.Storage;
using Capstone.Core.Storage.Database;

// The console front end: load the shop, list it, warn about overdue copies, keep a SQLite copy, run our own checks.

var library = await new LibraryFile().LoadAsync(LibraryFile.DefaultPath);

// dotnet run --project src/Capstone.App -- import "tolkien"   adds Open Library's matches, then fills in missing authors
// dotnet run --project src/Capstone.App -- import              only fills in missing authors
// Changes go to library.json; the SQLite copy below then picks them up.
if (args is ["import", .. var rest] && rest.Length <= 1)
{
    using var http = new HttpClient();
    http.DefaultRequestHeaders.UserAgent.ParseAdd("BookstoreRental/1.0"); // Open Library asks clients to identify themselves
    var importer = new OpenLibraryImporter(http);
    try
    {
        if (rest is [var query])
        {
            var added = 0;
            foreach (var book in await importer.SearchAsync(query))
                if (library.FindById(book.Id) is null) { library.Add(book); added++; }
            Console.WriteLine($"Imported {added} new book(s) from Open Library for “{query}”.");
        }

        var authorless = library.OfType<Book>().Where(b => b.Author.Length == 0).ToList();
        var authors = await importer.FindAuthorsAsync(authorless);
        foreach (var book in authorless)
        {
            if (!authors.TryGetValue(book.Id, out var author)) continue;
            // Same book with only the author changed: through the mapper, so every other field (and the kind) is kept.
            library.Replace(BookMapper.FromDto(BookMapper.ToDto(book) with { Author = author })!);
            Console.WriteLine($"  author: {book.DisplayName} → {author}");
        }
        Console.WriteLine($"Found authors for {authors.Count} of {authorless.Count} book(s) that had none.\n");
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
    {
        Console.WriteLine($"Open Library stopped answering, so the import is incomplete: {ex.Message}\n");
    }
    finally
    {
        // Whatever got done is kept, so the file and the SQLite copy below never disagree.
        await new LibraryFile().SaveAsync(library, LibraryFile.DefaultPath);
    }
}

Console.WriteLine($"{library.Count} book(s) in {LibraryFile.DefaultPath}:");
foreach (var line in library.DescribeAll())
    Console.WriteLine($"  {line}");

var email = new EmailNotificationService();
library.BookOverdue += email.SendEmail;
var today = DateOnly.FromDateTime(DateTime.Today);
library.CheckForOverdueBooks(today);

Console.WriteLine("\nFive questions about the shop today:");
Console.WriteLine("  Overdue, most overdue first:");
foreach (var book in library.Overdue(today))
    Console.WriteLine($"    {book.DisplayName} · {book.BorrowerId} · due {book.DueDate:yyyy-MM-dd} · owes {LateFees.For(book, today)}");
Console.WriteLine($"  Fees owed: {string.Join(", ", library.FeesOwed(today).Select(f => $"{f.Customer} {f.Owed}"))}");
Console.WriteLine($"  Every copy out: {string.Join(", ", library.TitlesAllOut())}");
Console.WriteLine($"  Most late books: {(library.LatestCustomer(today) is { } late ? $"{late.Customer} ({late.LateBooks})" : "nobody")}");
Console.WriteLine($"  Most rented author: {(library.MostRentedAuthor() is { } top ? $"{top.Author} ({top.CopiesOut} out)" : "nobody")}");

var dbPath = Path.Combine(Path.GetDirectoryName(LibraryFile.DefaultPath)!, "library.db");
using (var db = LibraryDatabase.Open(dbPath))
{
    var mapper = new BookMapper();
    foreach (var book in library)
    {
        var stored = db.FindById(book.Id);
        if (stored is null)
            db.Add(book);
        else if (mapper.ToJson(stored) != mapper.ToJson(book))
            db.Replace(book); // changed in the file since the last copy (an edit, a new author…)
    }
    Console.WriteLine($"\n{db.Count} book(s) in {dbPath}; customers: {string.Join(", ", db.Groups())}");
}

Console.WriteLine("\nOur own checks:");
foreach (var result in CheckRunner.RunAll(typeof(LibraryChecks).Assembly, typeof(CheckAttribute)))
    Console.WriteLine($"  {result.Outcome,-7} {result.Fixture}.{result.Check}{(result.Message is null ? "" : $" — {result.Message}")}");
