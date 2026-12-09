using System.Globalization;
using System.Text;
using SharpQuest.Contracts;

namespace Capstone.Core.Search;

/// <summary>
/// Lab 03's search: every word of the query has to appear somewhere in the title, in any order,
/// ignoring case and accents ("cafe" finds "Café", "SOSEA" finds "șosea"). A blank query finds everything.
/// </summary>
public static class ItemSearch
{
    /// <summary>Does every word of <paramref name="query"/> appear in <paramref name="text"/>?</summary>
    public static bool Matches(string? text, string query)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (text is null) return false;
        if (string.IsNullOrWhiteSpace(query)) return true;

        var haystack = Fold(text);
        return Fold(query)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .All(word => haystack.Contains(word, StringComparison.Ordinal));
    }

    /// <summary>The store's items whose title matches, in store order. The store itself is untouched.</summary>
    public static IReadOnlyList<IItem> Find(IItemStore store, string query)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(query);

        return store.All().Where(item => Matches(item.DisplayName, query)).ToList();
    }

    /// <summary>Lower case, with every accent taken off: "Ștefan" becomes "stefan".</summary>
    private static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder(decomposed.Length);

        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                plain.Append(c);

        return plain.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }
}
