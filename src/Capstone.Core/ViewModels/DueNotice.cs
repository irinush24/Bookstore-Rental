using Capstone.Core.Model;

namespace Capstone.Core.ViewModels;

/// <summary>One row of the "Due back" side panel: a borrowed copy that is late or due back soon.</summary>
public sealed record DueNotice(string Title, string Borrower, DateOnly DueDate, string When, bool IsOverdue)
{
    public static DueNotice For(Book book, DateOnly today)
    {
        var due = book.DueDate ?? throw new ArgumentException("A notice needs a due date.", nameof(book));
        var days = due.DayNumber - today.DayNumber;
        var when = days switch
        {
            <= -30 => $"Presumed lost, {-days} days late",
            < -1 => $"Overdue by {-days} days",
            -1 => "Overdue by 1 day",
            0 => "Due today",
            1 => "Due tomorrow",
            _ => $"Due in {days} days",
        };
        return new DueNotice(book.DisplayName, book.Borrower?.Name ?? "", due, when, days < 0);
    }
}
