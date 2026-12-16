using Capstone.Core.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core.Model;

/// <summary>
/// One physical copy. Abstract on purpose: a copy is always a <see cref="Novel"/>, a <see cref="Textbook"/> or a
/// <see cref="Comic"/>, and each kind has its own rental period, late rate and description.
/// <para>
/// Whether it is out is not a kind but a fact about the copy: <see cref="Borrower"/> is null while it is on the shelf.
/// It is a record, so a change is a new copy: <c>book with { Borrower = ana }</c> keeps the kind and everything else.
/// </para>
/// <para>
/// Lab 12: the properties a person should see carry <see cref="ShowAttribute"/>. The window and
/// <see cref="ItemDetails.Describe"/> read those labels at run time; nothing lists them by hand.
/// </para>
/// </summary>
public abstract record Book : IItem
{
    // Backing fields: the properties below check a value, these store it.
    // (C# 14's `field` keyword would hide them; this course builds with C# 13, so they're written out.)
    private readonly string _id = "";
    private readonly string _displayName = "";
    private readonly string _author = "";
    private readonly string _shelfName = "Front desk";
    private readonly Money _price = new(0);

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

    /// <summary>"Novel", "Textbook" or "Comic": the name of the class, which is also what the file and the database store.</summary>
    [Show("Kind", Order = 3)]
    public string Kind => GetType().Name;

    [Show("Genre", Order = 4)]
    public Genre Category { get; init; }

    /// <summary>The shelf price, and the most a late fee can reach. Never negative; a free book costs 0.</summary>
    [Show("Price", Order = 5)]
    public Money Price
    {
        get => _price;
        init => _price = value.Amount >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Price), value, "A price can't be negative.");
    }

    /// <summary>Where it lives, also while it is out. Never blank: a copy with no shelf is at the front desk.</summary>
    [Show("Shelf", Order = 6)]
    public string ShelfName
    {
        get => _shelfName;
        init => _shelfName = string.IsNullOrWhiteSpace(value) ? "Front desk" : value.Trim();
    }

    /// <summary>Who has it. Null means it is on the shelf.</summary>
    [Show("Borrower", Order = 7)]
    public Customer? Borrower { get; init; }

    /// <summary>The last day it can come back without a fee. Null: it is on the shelf, or nobody agreed on a date.</summary>
    [Show("Due back", Order = 8)]
    public DateOnly? DueDate { get; init; }

    public bool IsOut => Borrower is not null;

    /// <summary>How many days this kind may be out.</summary>
    public abstract int RentalDays { get; }

    /// <summary>What each late day costs for this kind, in the currency of <see cref="Price"/>.</summary>
    public abstract decimal DailyRate { get; }

    /// <summary>Each kind says this differently. That's the whole point of the abstract base.</summary>
    public abstract string Describe();

    /// <summary>"Today" is always a parameter, so this can be tested and doesn't change while you look at it.</summary>
    public bool IsOverdue(DateOnly today) => IsOut && DueDate < today;

    /// <summary>
    /// What is owed if it came back on <paramref name="today"/>: the daily rate for every day late,
    /// never more than the price. On time or on the shelf: nothing.
    /// </summary>
    public Money LateFee(DateOnly today)
    {
        if (DueDate is not { } due || !IsOverdue(today))
            return Price with { Amount = 0 };

        return Price with { Amount = Math.Min((today.DayNumber - due.DayNumber) * DailyRate, Price.Amount) };
    }

    /// <summary>The part of the description every kind shares.</summary>
    protected string Card() => $"#{Id} {DisplayName} · {Category} · {Price} · " + (Borrower is null
        ? $"on shelf {ShelfName}"
        : $"out with {Borrower}" + (DueDate is null ? "" : $", due {DueDate:yyyy-MM-dd}"));

    /// <summary>Lab 04's switch on the kind.</summary>
    public static string Classify(IItem item) => item switch
    {
        null => throw new ArgumentNullException(nameof(item)),
        Novel => "for pleasure",
        Textbook => "for study",
        Comic => "for a quick read",
        _ => "something else",
    };

    public static IReadOnlyList<string> Kinds { get; } = [nameof(Novel), nameof(Textbook), nameof(Comic)];

    /// <summary>A new copy of the named kind (any case), or null when there is no such kind. Set the rest using <c>with</c>.</summary>
    public static Book? Create(string kind, string id, string title) => kind.ToLowerInvariant() switch
    {
        "novel" => new Novel { Id = id, DisplayName = title },
        "textbook" => new Textbook { Id = id, DisplayName = title },
        "comic" => new Comic { Id = id, DisplayName = title },
        _ => null,
    };

    // Sealed, or every derived record would generate its own ToString over this one.
    public sealed override string ToString() => Describe();
}
