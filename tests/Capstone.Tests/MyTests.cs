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

    [Fact]
    public void CatalogueViewModel_SortBy_SortsFlipsAndKeepsFilter()
    {
        var library = new Library();
        library.Add(new AvailableBook { Id = "b1", DisplayName = "Dune", Price = 15 });
        library.Add(new AvailableBook { Id = "b2", DisplayName = "The Hobbit", Price = 12 });
        library.Add(new BorrowedBook { Id = "b3", DisplayName = "1984", BorrowerId = "u1", Price = 10 });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        vm.SortBy("Price");
        Assert.Equal(["b3", "b2", "b1"], vm.Items.Select(i => i.Id));

        vm.SortBy("Price"); // same column again: descending
        Assert.Equal(["b1", "b2", "b3"], vm.Items.Select(i => i.Id));

        vm.Filter = "e"; // Dune, The Hobbit
        Assert.Equal(["b1", "b2"], vm.Items.Select(i => i.Id));

        library.Add(new AvailableBook { Id = "b4", DisplayName = "Emma", Price = 20 });
        Assert.Equal(["b4", "b1", "b2"], vm.Items.Select(i => i.Id));

        vm.SortBy(null); // back to store order
        Assert.Equal(["b1", "b2", "b4"], vm.Items.Select(i => i.Id));
    }

    [Fact]
    public void DueDateReminderService_EmailsOnlyCopiesDueWithinTheWindow()
    {
        var today = new DateTime(2026, 12, 9);
        var items = new IItem[]
        {
            new BorrowedBook { Id = "late", DisplayName = "Late", BorrowerId = "u1", DueDate = today.AddDays(-1) },
            new BorrowedBook { Id = "today", DisplayName = "Today", BorrowerId = "u2", DueDate = today },
            new BorrowedBook { Id = "soon", DisplayName = "Soon", BorrowerId = "u3", DueDate = today.AddDays(3) },
            new BorrowedBook { Id = "later", DisplayName = "Later", BorrowerId = "u4", DueDate = today.AddDays(4) },
            new BorrowedBook { Id = "nodate", DisplayName = "No date", BorrowerId = "u5" },
            new AvailableBook { Id = "shelf", DisplayName = "Shelf" },
        };
        var sent = new List<string>();
        var service = new Capstone.Core.Services.DueDateReminderService(new Capstone.Core.Services.EmailNotificationService(sent.Add));

        Assert.Equal(2, service.SendReminders(items, today));
        Assert.Contains("u2", sent[0]);
        Assert.Contains("today", sent[0]);
        Assert.Contains("in 3 days", sent[1]);
    }
}
