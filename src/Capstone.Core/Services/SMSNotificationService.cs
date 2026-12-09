using Capstone.Core.Model;

namespace Capstone.Core.Services;

/// <summary>Lab 06: the other subscriber to <c>Library.BookOverdue</c>.</summary>
public sealed class SMSNotificationService
{
    public void SendText(BorrowedBook book, string borrowerId) =>
        Console.WriteLine($"SMS: {borrowerId}, please bring '{book.DisplayName}' back to the shop.");
}
