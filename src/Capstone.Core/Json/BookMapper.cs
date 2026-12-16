using System.Text.Json;
using System.Text.Json.Serialization;
using Capstone.Core.Model;
using SharpQuest.Contracts;

namespace Capstone.Core.Json;

/// <summary>
/// Books to JSON and back, through <see cref="BookDto"/>. The file (Lab 08), the web API (Lab 10)
/// and the database (Lab 11) all go through <see cref="ToDto"/> and <see cref="FromDto"/>, so there
/// is one place that knows which fields a book has.
/// </summary>
public sealed class BookMapper : IItemMapper
{
    /// <summary>
    /// Web defaults: camelCase out, any case in — the same JSON ASP.NET writes, so the API and this
    /// mapper read each other. Genres as words ("Fantasy"), which still accepts the numbers older files have.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(), new DueDateConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToJson(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return JsonSerializer.Serialize(ToDto(item), Options);
    }

    public IItem? FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        BookDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<BookDto>(json, Options);
        }
        catch (JsonException)
        {
            return null; // not JSON, or not an object, or a value of the wrong type
        }

        return dto is null ? null : FromDto(dto);
    }

    public static BookDto ToDto(IItem item) => item switch
    {
        Book b => new BookDto(b.Kind, b.Id, b.DisplayName, b.Category, b.Price.Amount, b.ShelfName,
            DueDate: b.IsOut ? b.DueDate : null, Author: NullIfBlank(b.Author), Currency: b.Price.Currency,
            CustomerId: b.Borrower?.Id),
        null => throw new ArgumentNullException(nameof(item)),
        _ => throw new ArgumentException($"This mapper only knows books, not {item.GetType().Name}.", nameof(item)),
    };

    // No author is left out of the JSON entirely, like the other optional fields.
    private static string? NullIfBlank(string text) => text.Length == 0 ? null : text;

    /// <summary>
    /// Null when the DTO is missing something a book cannot exist without, or is lent to somebody
    /// <paramref name="findCustomer"/> doesn't know. Without it (a book posted to the API) only books on the shelf are accepted.
    /// </summary>
    public static Book? FromDto(BookDto dto, Func<int, Customer?>? findCustomer = null)
    {
        ArgumentNullException.ThrowIfNull(dto);

        if (string.IsNullOrWhiteSpace(dto.Id)) return null;
        if (string.IsNullOrWhiteSpace(dto.DisplayName)) return null;
        if (dto.Price is < 0) return null;

        // No currency: a file from before prices had one.
        var price = new Money(dto.Price ?? 0, string.IsNullOrWhiteSpace(dto.Currency) ? Money.DefaultCurrency : dto.Currency);

        var borrower = dto.CustomerId is { } id ? findCustomer?.Invoke(id) : null;
        if (borrower is null && (dto.CustomerId is not null || !string.IsNullOrWhiteSpace(dto.BorrowerId))) return null;

        // Files from before the kinds were Novel, Textbook and Comic said whether the book was out instead.
        var kind = dto.Kind is null or "AvailableBook" or "BorrowedBook" ? nameof(Novel) : dto.Kind;

        // Null for a kind we don't know.
        return Book.Create(kind, dto.Id, dto.DisplayName) is { } book
            ? book with
            {
                Author = dto.Author ?? "",
                Category = dto.Category ?? default,
                Price = price,
                ShelfName = dto.ShelfName ?? "",
                Borrower = borrower,
                // Older files wrote "no due date" as year 1.
                DueDate = borrower is null || dto.DueDate == DateOnly.MinValue ? null : dto.DueDate,
            }
            : null;
    }
}
