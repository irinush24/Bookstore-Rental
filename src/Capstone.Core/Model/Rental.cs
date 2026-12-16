namespace Capstone.Core.Model;

/// <summary>
/// A finished rental and what it cost. It keeps the title and the name as they were, not references,
/// so the record survives when the book or the customer is deleted.
/// </summary>
public sealed record Rental
{
    public required string Title { get; init; }
    public string Author { get; init; } = "";
    public required string Customer { get; init; }
    public DateOnly? DueDate { get; init; }
    public required DateOnly ReturnedOn { get; init; }
    public required Money Fee { get; init; }

    public bool WasLate() => ReturnedOn > DueDate;
}
