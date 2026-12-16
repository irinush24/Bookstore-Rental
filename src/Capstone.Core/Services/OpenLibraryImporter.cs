using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Capstone.Core.Model;
using SharpQuest.Contracts;

namespace Capstone.Core.Services;

public sealed class OpenLibraryImporter(HttpClient http)
{
    private sealed record SearchResult(List<Doc> Docs);
    private sealed record Doc(string Key, string? Title, List<string>? Subject,
        [property: JsonPropertyName("author_name")] List<string>? AuthorName);

    public async Task<IReadOnlyList<Book>> SearchAsync(string query, int limit = 20)
    {
        var url = $"https://openlibrary.org/search.json?q={Uri.EscapeDataString(query)}&fields=key,title,subject,author_name&limit={limit}";
        var result = await http.GetFromJsonAsync<SearchResult>(url);

        return (result?.Docs ?? [])
            .Where(d => !string.IsNullOrWhiteSpace(d.Title))   // Book rejects empty titles
            // "/works/OL893415W" -> "OL893415W": stable, never clashes with b1, b2…
            .Select(d => Book.Create(GuessKind(d.Subject), d.Key.Split('/').Last(), d.Title!)! with
            {
                Author = AuthorOf(d) ?? "",                      // co-authors on one line
                Category = GuessGenre(d.Subject),
                Price = new Money(9.99m),                              // Open Library has no prices: pick a default
                ShelfName = "Imported",
            })
            .ToList();
    }

    /// <summary>
    /// Looks up authors for <paramref name="books"/> (meant for ones that have none). Books imported from
    /// Open Library are found by their work ID, in batches; any other book by its title, and only an exact
    /// title match counts, so a near miss stays blank instead of getting a stranger's name.
    /// Returns catalogue number → author, for the books an author was found for.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, string>> FindAuthorsAsync(IEnumerable<Book> books)
    {
        var found = new Dictionary<string, string>();
        var (fromOpenLibrary, others) = Split(books.ToList());

        foreach (var batch in fromOpenLibrary.Chunk(50))
        {
            var keys = string.Join(" OR ", batch.Select(b => $"/works/{b.Id}"));
            var result = await http.GetFromJsonAsync<SearchResult>(
                $"https://openlibrary.org/search.json?q={Uri.EscapeDataString($"key:({keys})")}&fields=key,author_name&limit={batch.Length}");
            foreach (var doc in result?.Docs ?? [])
                if (AuthorOf(doc) is { } author)
                    found[doc.Key.Split('/').Last()] = author;
        }

        foreach (var book in others)
        {
            var result = await http.GetFromJsonAsync<SearchResult>(
                $"https://openlibrary.org/search.json?title={Uri.EscapeDataString(book.DisplayName)}&fields=key,title,author_name&limit=5");
            var match = (result?.Docs ?? []).FirstOrDefault(d =>
                string.Equals(d.Title, book.DisplayName, StringComparison.OrdinalIgnoreCase) && AuthorOf(d) is not null);
            if (match is not null)
                found[book.Id] = AuthorOf(match)!;
        }

        return found;
    }

    // An Open Library work ID looks like OL893415W; this app's own numbers (b1, b2…) never do.
    private static (List<Book> FromOpenLibrary, List<Book> Others) Split(List<Book> books)
    {
        static bool IsWorkId(string id) => id.StartsWith("OL") && id.EndsWith('W') && id[2..^1].All(char.IsDigit);
        return (books.Where(b => IsWorkId(b.Id)).ToList(), books.Where(b => !IsWorkId(b.Id)).ToList());
    }

    private static string? AuthorOf(Doc doc) =>
        doc.AuthorName is { Count: > 0 } names ? string.Join(", ", names) : null;

    private static string GuessKind(List<string>? subjects)
    {
        var s = string.Join(' ', subjects ?? []).ToLowerInvariant();
        return s.Contains("comic") || s.Contains("graphic novel") ? nameof(Comic)
            : s.Contains("textbook") || s.Contains("study guide") ? nameof(Textbook)
            : nameof(Novel);
    }

    private static Genre GuessGenre(List<string>? subjects)
    {
        var s = string.Join(' ', subjects ?? []).ToLowerInvariant();
        return s.Contains("science fiction") ? Genre.ScienceFiction
            : s.Contains("fantasy") ? Genre.Fantasy
            : s.Contains("mystery") || s.Contains("detective") ? Genre.Mystery
            : s.Contains("biography") ? Genre.Biography
            : s.Contains("juvenile") || s.Contains("children") ? Genre.Children
            : Genre.Fiction;
    }
}