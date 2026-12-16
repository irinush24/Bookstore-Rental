using Capstone.Core.Model;

namespace Capstone.Core.Services;

/// <summary>Lab 06: the other subscriber to <c>Library.BookOverdue</c>. Simulated, like the emails. No phone number, no text.</summary>
public sealed class SMSNotificationService(Action<string>? send = null)
{
    private readonly Action<string> _send = send ?? Console.WriteLine;

    public void SendText(Book book, IUser borrower)
    {
        if (borrower.Phone.Length > 0)
            _send($"SMS to {borrower.Phone}: {borrower.Name}, please bring '{book.DisplayName}' back to the shop.");
    }
}
