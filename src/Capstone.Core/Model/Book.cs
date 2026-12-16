using Capstone.Core.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core.Model;

/// <summary>
/// Everything every copy of a book has. Abstract on purpose: a copy is always either on a shelf
/// or out with a customer, never "just a book". The store, the mapper and search all speak IItem,
/// so the kinds below can grow without any of them changing.
/// <para>
/// Lab 12: the properties a person should see carry <see cref="ShowAttribute"/>. The window and
/// <see cref="Details.Describe"/> read those labels at run time; nothing lists them by hand.
/// </para>
/// </summary>
public abstract class Book : IItem
{
    // Backing fields: the properties below check a value, these store it.
    // (C# 14's `field` keyword would hide them; this course builds with C# 13, so they're written out.)
    private readonly string _id = "";
    private readonly string _displayName = "";
    private readonly string _author = "";
    private Money _price = new(0);

    [Show("Catalogue no.", Order = 0)]
    public required string Id
    {
        get => _id;
        init => _id = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A book needs a catalogue number.", nameof(Id))
            : value;
    }

    [Show("Title", Order = 1)]
    public required string DisplayName
    {
        get => _displayName;
        init => _displayName = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A book needs a title.", nameof(DisplayName))
            : value.Trim();
    }

    /// <summary>Who wrote it. Optional: books added before authors were tracked have none ("").</summary>
    [Show("Author", Order = 2)]
    public string Author
    {
        get => _author;
        init => _author = value?.Trim() ?? "";
    }

    [Show("Genre", Order = 3)]
    public Genre Category { get; set; }

    /// <summary>The shelf price, and the most a late fee can reach. Never negative; a free book costs 0.</summary>
    [Show("Price", Order = 4)]
    public Money Price
    {
        get => _price;
        set => _price = value.Amount >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Price), value, "A price can't be negative.");
    }

    /// <summary>Each kind says this differently. That's the whole point of the abstract base.</summary>
    public abstract string Describe();

    /// <summary>The part of the description every kind shares.</summary>
    protected string Card() => $"#{Id} {DisplayName} · {Category} · {Price}";

    /// <summary>Lab 04's switch on the kind: which state is this copy in?</summary>
    public static string Classify(IItem item) => item switch
    {
        null => throw new ArgumentNullException(nameof(item)),
        BorrowedBook => "out",
        AvailableBook => "available",
        _ => "something else",
    };

    public override string ToString() => Describe();
}
