namespace Capstone.Core.Model;

/// <summary>
/// Someone who rents books: the parent side of "a customer has the books they're renting".
/// The books point here (<see cref="Book.Borrower"/>); a second list on this side could only disagree with them.
/// </summary>
public sealed record Customer : IUser
{
    private readonly string _name = "";
    private readonly string _phone = "";

    public required int Id { get; init; }

    public required string Name
    {
        get => _name;
        init => _name = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A customer needs a name.", nameof(Name))
            : value.Trim();
    }

    public string Phone
    {
        get => _phone;
        init => _phone = value?.Trim() ?? "";
    }

    /// <summary>Null for customers from before the shop wrote it down.</summary>
    public DateOnly? MemberSince { get; init; }

    public override string ToString() => Name;
}
