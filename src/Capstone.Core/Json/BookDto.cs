using Capstone.Core.Model;

namespace Capstone.Core.Json;

/// <summary>
/// The shape of a book on disk and on the wire. Everything is nullable on purpose: JSON from
/// outside can be missing anything, and the mapper decides what is acceptable.
/// <para>
/// <see cref="Kind"/> says which class to build — the file and the API both need it, because
/// "a book" is abstract. Every field a book carries has a place in this row, or it is lost on
/// the way through, quietly, which is the worst way to lose anything.
/// </para>
/// <para>
/// A borrower is only a <see cref="CustomerId"/> here, so the public API never hands out names or phone numbers.
/// <see cref="BorrowerId"/> is read, never written: files from before customers had records keep a name in it.
/// </para>
/// </summary>
public sealed record BookDto(
    string? Kind,
    string? Id,
    string? DisplayName,
    Genre? Category,
    decimal? Price,
    string? ShelfName = null,
    string? BorrowerId = null,
    DateOnly? DueDate = null,
    string? Author = null,
    string? Currency = null,
    int? CustomerId = null);
