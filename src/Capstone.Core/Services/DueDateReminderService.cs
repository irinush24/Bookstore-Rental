using Capstone.Core.Model;
using SharpQuest.Contracts;

namespace Capstone.Core.Services;

/// <summary>
/// Finds the borrowed copies due back within the next <c>daysAhead</c> days (today included, late ones
/// excluded: those get the overdue email) and emails each borrower a reminder.
/// The API's <c>DueDateReminderWorker</c> runs this once a day.
/// </summary>
public sealed class DueDateReminderService(EmailNotificationService email, int daysAhead = 3)
{
    public IReadOnlyList<BorrowedBook> DueSoon(IEnumerable<IItem> items, DateTime today) =>
        items.OfType<BorrowedBook>()
             .Where(b => b.DueDate != default && !b.IsOverdue(today) && b.DueDate.Date <= today.Date.AddDays(daysAhead))
             .ToList();

    /// <returns>How many reminders were sent.</returns>
    public int SendReminders(IEnumerable<IItem> items, DateTime today)
    {
        var due = DueSoon(items, today);
        foreach (var book in due)
            email.SendDueSoonEmail(book, (book.DueDate.Date - today.Date).Days);
        return due.Count;
    }
}
