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
        Converters = { new JsonStringEnumConverter() },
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
        BorrowedBook b => new BookDto(nameof(BorrowedBook), b.Id, b.DisplayName, b.Category, b.Price,
            BorrowerId: b.BorrowerId, DueDate: b.DueDate),
        AvailableBook a => new BookDto(nameof(AvailableBook), a.Id, a.DisplayName, a.Category, a.Price,
            ShelfName: a.ShelfName),
        null => throw new ArgumentNullException(nameof(item)),
        _ => throw new ArgumentException($"This mapper only knows books, not {item.GetType().Name}.", nameof(item)),
    };

    /// <summary>Null when the DTO is missing something a book cannot exist without.</summary>
    public static Book? FromDto(BookDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        if (string.IsNullOrWhiteSpace(dto.Id)) return null;
        if (string.IsNullOrWhiteSpace(dto.DisplayName)) return null;
        if (dto.Price is < 0) return null;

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
                    Price = dto.Price ?? 0,
                    BorrowerId = dto.BorrowerId,
                    DueDate = dto.DueDate ?? default,
                };
            }

            if (string.Equals(kind, nameof(AvailableBook), StringComparison.OrdinalIgnoreCase))
            {
                return new AvailableBook
                {
                    Id = dto.Id,
                    DisplayName = dto.DisplayName,
                    Category = dto.Category ?? default,
                    Price = dto.Price ?? 0,
                    ShelfName = dto.ShelfName ?? "",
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
