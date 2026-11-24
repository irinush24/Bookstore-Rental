namespace Capstone.Core.Models.Books;

public class BorrowedBook : Book
{    
    public required string BorrowerId { get; set; }

    public DateTime DueDate { get; set; }

    public override string Describe() => $"Borrowed book: {this.DisplayName} ({this.Id})";
}
