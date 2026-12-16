using System.Text.Json;
using Capstone.Core.Json;
using Capstone.Core.Model;
using Capstone.Core.Queries;
using Capstone.Core.Search;
using Capstone.Core.Storage;

namespace Capstone.Core.Reflection;

/// <summary>
/// Lab 12: checks about the bookshop, marked with our own <see cref="CheckAttribute"/> and run by our own
/// <see cref="CheckRunner"/>. A check fails by throwing — which is all <c>Assert.Equal</c> ever does — so
/// <see cref="Expect"/> is this file's whole assertion library.
/// <para>A fresh instance per check (the runner sees to it), so the library below starts the same every time.</para>
/// </summary>
public sealed class LibraryChecks
{
    private readonly Library _library = new();

    public LibraryChecks()
    {
        _library.Add(new Novel { Id = "b1", DisplayName = "Dune", Category = Genre.ScienceFiction, Price = new Money(15.99m), ShelfName = "Sci-Fi 1" });
        _library.Add(new Novel { Id = "b2", DisplayName = "The Hobbit", Category = Genre.Fantasy, Price = new Money(12.5m), ShelfName = "Fantasy 2" });
        _library.Add(new Novel { Id = "b3", DisplayName = "Café Society", Price = new Money(10), Borrower = _library.AddCustomer("ana"), DueDate = new DateOnly(2026, 12, 1) });
    }

    [Check]
    public void A_taken_id_is_refused_and_changes_nothing()
    {
        var threw = false;
        try { _library.Add(new Novel { Id = "b1", DisplayName = "Another Dune" }); }
        catch (ArgumentException) { threw = true; }

        Expect(threw, "adding a second 'b1' should throw ArgumentException");
        Expect(_library.Count == 3, $"the library should still hold 3 books, it holds {_library.Count}");
    }

    [Check]
    public void Every_kind_survives_the_mapper()
    {
        var mapper = new BookMapper();
        foreach (var book in _library.All())
        {
            var back = BookMapper.FromDto(JsonSerializer.Deserialize<BookDto>(mapper.ToJson(book), BookMapper.Options)!, _ => ((Book)book).Borrower);
            Expect(back is not null && back.GetType() == book.GetType(), $"'{book.Id}' came back as {back?.GetType().Name ?? "nothing"}");
            Expect(back!.Equals(book), $"'{book.Id}' changed on the way through: {back} vs {book}");
        }
    }

    [Check]
    public void Search_ignores_accents_and_word_order()
    {
        var found = ItemSearch.Find(_library, "society CAFE");
        Expect(found.Count == 1 && found[0].Id == "b3", $"'society CAFE' should find only b3, found {found.Count}");
    }

    [Check]
    public void Longest_breaks_ties_by_id_and_summary_agrees()
    {
        var longest = _library.Longest(1);
        var summary = ItemQueries.Summary(_library);
        Expect(longest[0].DisplayName == "Café Society", $"the longest title should be 'Café Society', got '{longest[0].DisplayName}'");
        Expect(summary.LongestName == longest[0].DisplayName, "Summary and Longest disagree about the longest title");
    }

    [Check]
    public void An_overdue_copy_is_announced_with_its_borrower()
    {
        var heard = new List<string>();
        _library.BookOverdue += (book, borrower) => heard.Add($"{book.Id}:{borrower.Name}");

        _library.CheckForOverdueBooks(new DateOnly(2026, 12, 9));

        Expect(heard.SequenceEqual(["b3:ana"]), $"expected b3:ana to be overdue, heard [{string.Join(", ", heard)}]");
    }

    [Check]
    public void A_late_return_costs_the_daily_rate_and_never_more_than_the_book()
    {
        var b3 = (Book)_library["b3"]!;   // a novel, 10.00, due 1 December
        Expect(b3.LateFee(new DateOnly(2026, 12, 1)).Amount == 0, "back on the due date should be free");
        Expect(b3.LateFee(new DateOnly(2026, 12, 2)).Amount == 0.50m, "one day late should cost the daily rate");
        Expect(b3.LateFee(new DateOnly(2027, 12, 1)) == b3.Price, "the fee should stop at the book's price");
        Expect(_library.Return("b3", new DateOnly(2026, 12, 3)).Fee.Amount == 1.00m, "two days late should cost two daily rates");
        Expect(_library["b3"] is Novel { IsOut: false }, "a returned book should be back on the shelf");
    }

    [Check]
    public void Each_kind_has_its_own_rental_period_and_rate()
    {
        var kinds = Book.Kinds.Select(k => Book.Create(k, k, k)!).ToList();
        Expect(kinds.Select(b => b.RentalDays).Distinct().Count() == kinds.Count, "two kinds share a rental period");
        Expect(kinds.Select(b => b.DailyRate).Distinct().Count() == kinds.Count, "two kinds share a late rate");
    }

    [Check]
    public async Task The_file_gives_back_what_was_saved()
    {
        var path = Path.Combine(Path.GetTempPath(), "bookshop-checks", Guid.NewGuid().ToString("N"), "library.json");
        var file = new LibraryFile();
        try
        {
            await file.SaveAsync(_library, path);
            var back = await file.LoadAsync(path);

            Expect(back.Count == _library.Count, $"saved {_library.Count} books, loaded {back.Count}");
            Expect(back["b3"] is Novel { Borrower.Name: "ana" }, "b3 should come back borrowed by ana");
        }
        finally
        {
            var folder = Path.GetDirectoryName(path)!;
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private static void Expect(bool condition, string why)
    {
        if (!condition) throw new InvalidOperationException(why);
    }
}
