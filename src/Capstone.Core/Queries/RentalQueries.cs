using Capstone.Core.Model;
using SharpQuest.Contracts;

namespace Capstone.Core.Queries;

/// <summary>The five questions the shop asks about its own shelf. "Today" is always passed in.</summary>
public static class RentalQueries
{
    /// <summary>Which books are overdue right now? Most overdue first.</summary>
    public static IReadOnlyList<BorrowedBook> Overdue(this IEnumerable<IItem> items, DateOnly today) =>
        items.OfType<BorrowedBook>()
            .Where(b => b.IsOverdue(today))
            .OrderBy(b => b.DueDate)
            .ThenBy(b => b.Id, StringComparer.Ordinal)
            .ToList();

    /// <summary>What does each late customer owe? Biggest debt first. Different currencies are never added together.</summary>
    public static IReadOnlyList<(string Customer, Money Owed)> FeesOwed(this IEnumerable<IItem> items, DateOnly today) =>
        items.Overdue(today)
            .Select(b => (b.BorrowerId, Fee: LateFees.For(b, today)))
            .GroupBy(x => (x.BorrowerId, x.Fee.Currency))
            .Select(g => (Customer: g.Key.BorrowerId, Owed: new Money(g.Sum(x => x.Fee.Amount), g.Key.Currency)))
            .OrderByDescending(x => x.Owed.Amount)
            .ThenBy(x => x.Customer, StringComparer.Ordinal)
            .ToList();

    /// <summary>Which titles have every copy out?</summary>
    public static IReadOnlyList<string> TitlesAllOut(this IEnumerable<IItem> items) =>
        items.GroupBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Where(copies => copies.All(c => c is BorrowedBook))
            .Select(copies => copies.Key)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Who has the most late books right now? Returned books leave no trace, so this isn't a history.</summary>
    public static (string Customer, int LateBooks)? LatestCustomer(this IEnumerable<IItem> items, DateOnly today) =>
        items.Overdue(today)
            .GroupBy(b => b.BorrowerId)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => ((string, int)?)(g.Key, g.Count()))
            .FirstOrDefault();

    /// <summary>Which author has the most copies out?</summary>
    public static (string Author, int CopiesOut)? MostRentedAuthor(this IEnumerable<IItem> items) =>
        items.OfType<BorrowedBook>()
            .Where(b => b.Author.Length > 0)
            .GroupBy(b => b.Author)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => ((string, int)?)(g.Key, g.Count()))
            .FirstOrDefault();
}
