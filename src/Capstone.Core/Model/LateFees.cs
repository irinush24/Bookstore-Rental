namespace Capstone.Core.Model;

/// <summary>
/// The shop's rental rules: how long each kind of book may be out, and what a late day costs.
/// "Today" is always a parameter, so a fee can be tested and doesn't change while you look at it.
/// </summary>
public static class LateFees
{
    /// <summary>How long a genre may be out, and its daily rate (in the currency of the book's price).</summary>
    public static (int Days, decimal DailyRate) TermsFor(Genre genre) => genre switch
    {
        Genre.Children => (21, 0.25m),
        Genre.NonFiction or Genre.Biography => (28, 0.75m),
        _ => (14, 0.50m),
    };

    /// <summary>
    /// What is owed if the book came back on <paramref name="today"/>: the daily rate for every day late,
    /// never more than the book's price. On time, on the shelf or without a due date: nothing.
    /// </summary>
    public static Money For(Book book, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(book);
        if (book is not BorrowedBook { DueDate: { } due } || due >= today)
            return book.Price with { Amount = 0 };

        var fee = (today.DayNumber - due.DayNumber) * TermsFor(book.Category).DailyRate;
        return book.Price with { Amount = Math.Min(fee, book.Price.Amount) };
    }
}
