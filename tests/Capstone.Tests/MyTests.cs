using Capstone.Core.Model;
using Capstone.Core.Reflection;
using Capstone.Core.Storage;
using Capstone.Core.Storage.Database;
using SharpQuest.Contracts;
using Xunit;

namespace Capstone.Core.Tests;

public class MyTests
{
    [Fact]
    public void Library_Add_DuplicateId_ThrowsArgumentException()
    {
        var library = new Library();
        library.Add(new BorrowedBook { Id = "123", DisplayName = "Book 1", BorrowerId = "345" });

        Assert.Throws<ArgumentException>(() => library.Add(new AvailableBook { Id = "123", DisplayName = "Book 2" }));
        Assert.Equal(1, library.Count);
    }

    [Fact]
    public void Customer_Borrow_Null_ThrowsArgumentNullException()
    {
        var customer = new Customer { UserName = "TestUser" };

        Assert.Throws<ArgumentNullException>(() => customer.Borrow(null!));
    }

    [Fact]
    public void Customer_Borrow_ThenReturn_TracksTheBook()
    {
        var customer = new Customer { UserName = "JohnDoe" };
        var book = new AvailableBook { Id = "b1", DisplayName = "The Hobbit" };

        customer.Borrow(book);
        Assert.Single(customer.BorrowedBooks, book);

        customer.Return(book);
        Assert.Empty(customer.BorrowedBooks);
    }

    [Theory]
    [InlineData("100", true)]
    [InlineData("999", false)]
    public void Library_FindById_ReturnsItemOrNull(string id, bool exists)
    {
        var library = new Library();
        library.Add(new AvailableBook { Id = "100", DisplayName = "Moby Dick" });

        Assert.Equal(exists, library.FindById(id) is not null);
    }

    [Fact]
    public void Library_Remove_DeletesItemAndReturnsTrue()
    {
        var library = new Library();
        library.Add(new BorrowedBook { Id = "555", DisplayName = "Dune", BorrowerId = "ana" });

        Assert.True(library.Remove("555"));
        Assert.Equal(0, library.Count);
    }

    [Fact]
    public void Database_BorrowedBook_FilesItUnderItsBorrower_AndSurvivesReopening()
    {
        var path = Path.Combine(Path.GetTempPath(), "bookshop-tests", Guid.NewGuid().ToString("N"), "library.db");
        var due = new DateTime(2026, 12, 24);

        using (var db = LibraryDatabase.Open(path))
            db.Add(new BorrowedBook { Id = "b1", DisplayName = "Dune", BorrowerId = "ana", DueDate = due });

        using (var db = LibraryDatabase.Open(path))
        {
            Assert.Equal("ana", db.GroupOf("b1"));
            Assert.True(db.RemoveGroup("ana"));
            Assert.Null(db.GroupOf("b1"));
            Assert.Equal(due, Assert.IsType<BorrowedBook>(db.FindById("b1")).DueDate);
        }
    }

    [Fact]
    public void Details_ListLabelledProperties_BaseClassFirst()
    {
        var rows = ItemDetails.Describe(new AvailableBook { Id = "b1", DisplayName = "Dune", ShelfName = "A1" });

        Assert.Equal(["Catalogue no.", "Title", "Genre", "Price", "Shelf"], rows.Select(r => r.Label));
        Assert.Equal("A1", rows[^1].Value);
    }

    [Fact]
    public void OurOwnChecks_AllPass()
    {
        var results = CheckRunner.Run(typeof(LibraryChecks), typeof(CheckAttribute));

        Assert.NotEmpty(results);
        Assert.All(results, r => Assert.True(r.Outcome == CheckOutcome.Passed, $"{r.Check}: {r.Message}"));
    }
}
