using Capstone.Core.Model;

namespace Capstone.Core.Services;

/// <summary>
/// Lab 06: one of two subscribers to <c>Library.BookOverdue</c>. The library knows neither.
/// Emails are simulated: each one is a line handed to <c>send</c> (the console unless told otherwise).
/// </summary>
public sealed class EmailNotificationService(Action<string>? send = null)
{
    private readonly Action<string> _send = send ?? Console.WriteLine;

    public void SendEmail(BorrowedBook book, string borrowerId) =>
        _send($"Email: Hey {borrowerId}, your copy of '{book.DisplayName}' is overdue!");

    /// <summary>A reminder for a copy that is not late yet but is due back in <paramref name="daysLeft"/> days.</summary>
    public void SendDueSoonEmail(BorrowedBook book, int daysLeft) =>
        _send($"Email: Hi {book.BorrowerId}, '{book.DisplayName}' is due back " +
              (daysLeft == 0 ? "today" : daysLeft == 1 ? "tomorrow" : $"in {daysLeft} days") +
              $" ({book.DueDate:yyyy-MM-dd}).");
}
