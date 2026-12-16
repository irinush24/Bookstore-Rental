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
        BorrowedBook b => new BookDto(nameof(BorrowedBook), b.Id, b.DisplayName, b.Category, b.Price.Amount,
            ShelfName: NullIfBlank(b.ShelfName), BorrowerId: b.BorrowerId, DueDate: b.DueDate,
            Author: NullIfBlank(b.Author), Currency: b.Price.Currency),
        AvailableBook a => new BookDto(nameof(AvailableBook), a.Id, a.DisplayName, a.Category, a.Price.Amount,
            ShelfName: a.ShelfName, Author: NullIfBlank(a.Author), Currency: a.Price.Currency),
        null => throw new ArgumentNullException(nameof(item)),
        _ => throw new ArgumentException($"This mapper only knows books, not {item.GetType().Name}.", nameof(item)),
    };

    // No author is left out of the JSON entirely, like the other optional fields.
    private static string? NullIfBlank(string text) => text.Length == 0 ? null : text;

    /// <summary>Null when the DTO is missing something a book cannot exist without.</summary>
    public static Book? FromDto(BookDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        if (string.IsNullOrWhiteSpace(dto.Id)) return null;
        if (string.IsNullOrWhiteSpace(dto.DisplayName)) return null;
        if (dto.Price is < 0) return null;

        // No currency: a file from before prices had one.
        var price = new Money(dto.Price ?? 0, string.IsNullOrWhiteSpace(dto.Currency) ? Money.DefaultCurrency : dto.Currency);

        // The JSON decides which kind this is. Files written before Kind existed still read:
        // a row with a borrower is a borrowed copy.
        var kind = dto.Kind ?? (string.IsNullOrWhiteSpace(dto.BorrowerId) ? nameof(AvailableBook) : nameof(BorrowedBook));

        try
        {
            if (string.Equals(kind, nameof(BorrowedBook), StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(dto.BorrowerId)) return null;
                return new BorrowedBook
                {
                    Id = dto.Id,
                    DisplayName = dto.DisplayName,
                    Category = dto.Category ?? default,
                    Price = price,
                    BorrowerId = dto.BorrowerId,
                    // Older files wrote "no due date" as year 1.
                    DueDate = dto.DueDate == DateOnly.MinValue ? null : dto.DueDate,
                    ShelfName = dto.ShelfName ?? "",
                    Author = dto.Author ?? "",
                };
            }

            if (string.Equals(kind, nameof(AvailableBook), StringComparison.OrdinalIgnoreCase))
            {
                return new AvailableBook
                {
                    Id = dto.Id,
                    DisplayName = dto.DisplayName,
                    Category = dto.Category ?? default,
                    Price = price,
                    ShelfName = dto.ShelfName ?? "",
                    Author = dto.Author ?? "",
                };
            }
        }
        catch (ArgumentException)
        {
            return null; // the model refused a value: same answer as a missing one
        }

        return null; // a kind we don't know
    }
}
