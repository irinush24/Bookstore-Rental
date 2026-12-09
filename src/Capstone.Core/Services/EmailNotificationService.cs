using Capstone.Core.Model;

namespace Capstone.Core.Services;

/// <summary>Lab 06: one of two subscribers to <c>Library.BookOverdue</c>. The library knows neither.</summary>
public sealed class EmailNotificationService
{
    public void SendEmail(BorrowedBook book, string borrowerId) =>
        Console.WriteLine($"Email: Hey {borrowerId}, your copy of '{book.DisplayName}' is overdue!");
}
