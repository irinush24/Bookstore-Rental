using Capstone.Core.Reflection;

namespace Capstone.Core.Model;

/// <summary>A copy that is out with a customer, and the date it is due back.</summary>
public sealed class BorrowedBook : Book
{
    // Backing field: the property below checks a value, this stores it.
    private readonly string _borrowerId = "";

    /// <summary>Who has it. Lab 11 turns this into a real relationship: the customer is a group in the database.</summary>
    [Show("Borrower", Order = 4)]
    public required string BorrowerId
    {
        get => _borrowerId;
        init => _borrowerId = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A borrowed book needs a borrower.", nameof(BorrowerId))
            : value.Trim();
    }

    [Show("Due back", Order = 5)]
    public DateTime DueDate { get; set; }

    /// <summary>Late if the due date has passed. A copy with no due date set is never late.</summary>
    public bool IsOverdue(DateTime today) => DueDate != default && DueDate.Date < today.Date;

    public override string Describe() =>
        $"{Card()} · out with {BorrowerId}" + (DueDate == default ? "" : $", due {DueDate:yyyy-MM-dd}");
}
