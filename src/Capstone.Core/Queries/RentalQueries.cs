using Capstone.Core.Model;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.Queries;

/// <summary>The questions the shop asks about its shelf and its past rentals. "Today" is always passed in.</summary>
public static class RentalQueries
{
    /// <summary>Which books are overdue right now? Most overdue first.</summary>
    public static IReadOnlyList<Book> Overdue(this IEnumerable<IItem> items, DateOnly today) =>
        items.OfType<Book>()
            .Where(b => b.IsOverdue(today))
            .OrderBy(b => b.DueDate)
            .ThenBy(b => b.Id, StringComparer.Ordinal)
            .ToList();

    /// <summary>What would each late customer owe today for books still out? Biggest first. Currencies are never mixed.</summary>
    public static IReadOnlyList<(string Customer, Money Owed)> FeesOwed(this IEnumerable<IItem> items, DateOnly today) =>
        items.Overdue(today)
            .Select(b => (b.Borrower!.Name, Fee: b.LateFee(today)))
            .GroupBy(x => (x.Name, x.Fee.Currency))
            .Select(g => (Customer: g.Key.Name, Owed: new Money(g.Sum(x => x.Fee.Amount), g.Key.Currency)))
            .OrderByDescending(x => x.Owed.Amount)
            .ThenBy(x => x.Customer, StringComparer.Ordinal)
            .ToList();

    /// <summary>Which titles have every copy out?</summary>
    public static IReadOnlyList<string> TitlesAllOut(this IEnumerable<IItem> items) =>
        items.OfType<Book>()
            .GroupBy(b => b.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Where(copies => copies.All(b => b.IsOut))
            .Select(copies => copies.Key)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Who is late most often? Counts late returns and books that are late right now.</summary>
    public static (string Customer, int Times)? MostOftenLate(this Library library, DateOnly today) =>
        library.Rentals.Where(r => r.WasLate()).Select(r => r.Customer)
            .Concat(library.Overdue(today).Select(b => b.Borrower!.Name))
            .MostCommon();

    /// <summary>Which author is rented most? Counts finished rentals and books that are out.</summary>
    public static (string Author, int Times)? MostRentedAuthor(this Library library) =>
        library.Rentals.Select(r => r.Author)
            .Concat(library.OfType<Book>().Where(b => b.IsOut).Select(b => b.Author))
            .Where(author => author.Length > 0)
            .MostCommon();

    /// <summary>How much have these rentals brought in late fees? One sum per currency.</summary>
    public static IReadOnlyList<Money> TotalFees(this IEnumerable<Rental> rentals) =>
        rentals.Where(r => r.Fee.Amount > 0)
            .GroupBy(r => r.Fee.Currency)
            .Select(g => new Money(g.Sum(r => r.Fee.Amount), g.Key))
            .ToList();

    private static (string, int)? MostCommon(this IEnumerable<string> names) =>
        names.GroupBy(name => name)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => ((string, int)?)(g.Key, g.Count()))
            .FirstOrDefault();
}
