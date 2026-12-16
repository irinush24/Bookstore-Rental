using Capstone.Core.Reflection;

namespace Capstone.Core.Model;

/// <summary>A copy that is out with a customer, and the date it is due back.</summary>
public sealed class BorrowedBook : Book
{
    // Backing field: the property below checks a value, this stores it.
    private readonly string _borrowerId = "";

    /// <summary>Who has it. Lab 11 turns this into a real relationship: the customer is a group in the database.</summary>
    [Show("Borrower", Order = 5)]
    public required string BorrowerId
    {
        get => _borrowerId;
        init => _borrowerId = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A borrowed book needs a borrower.", nameof(BorrowerId))
            : value.Trim();
    }

    /// <summary>The last day it can come back without a fee. Null: nobody agreed on a date, so it is never late.</summary>
    [Show("Due back", Order = 6)]
    public DateOnly? DueDate { get; set; }

    /// <summary>The shelf it was taken from, so a return can put it back there. "" when nobody wrote it down.</summary>
    public string ShelfName { get; init; } = "";

    /// <summary>Late if the due date has passed. A copy with no due date set is never late.</summary>
    public bool IsOverdue(DateOnly today) => DueDate < today;

    public override string Describe() =>
        $"{Card()} · out with {BorrowerId}" + (DueDate is null ? "" : $", due {DueDate:yyyy-MM-dd}");
}
