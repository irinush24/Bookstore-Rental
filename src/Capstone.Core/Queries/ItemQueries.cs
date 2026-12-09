using SharpQuest.Contracts;

namespace Capstone.Core.Queries;

/// <summary>
/// Lab 07: five questions about a sequence of items, none of which needs a loop.
/// <see cref="Longest"/> is an extension method, so it reads like a member: <c>library.Longest(3)</c>.
/// </summary>
public static class ItemQueries
{
    /// <summary>The <paramref name="count"/> longest titles, longest first; a tie goes to the smaller Id.</summary>
    public static IReadOnlyList<IItem> Longest(this IEnumerable<IItem> items, int count)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        return items
            .OrderByDescending(i => i.DisplayName.Length)
            .ThenBy(i => i.Id, StringComparer.Ordinal)
            .Take(count)
            .ToList();
    }

    /// <summary>By title, ignoring case; a tie goes to the smaller Id. The sequence given is not reordered.</summary>
    public static IReadOnlyList<IItem> Sorted(IEnumerable<IItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return items
            .OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>One page of <see cref="Sorted"/>: skip that many, then take that many.</summary>
    public static IReadOnlyList<IItem> Page(IEnumerable<IItem> items, int skip, int take)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegative(take);

        return Sorted(items).Skip(skip).Take(take).ToList();
    }

    /// <summary>The whole sequence in one line. Nothing at all is an answer too, not an exception.</summary>
    public static StoreStats Summary(IEnumerable<IItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var list = items.ToList();   // enumerate once: the source might be a query
        if (list.Count == 0)
            return new StoreStats(0, 0, null, 0.0);

        return new StoreStats(
            Count: list.Count,
            DistinctInitials: list.Select(i => char.ToLowerInvariant(i.DisplayName.FirstOrDefault())).Distinct().Count(),
            LongestName: list.Longest(1)[0].DisplayName,   // the same tie-break as Longest, by definition
            AverageNameLength: list.Average(i => i.DisplayName.Length));
    }
}
