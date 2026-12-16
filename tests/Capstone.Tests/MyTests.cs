using Capstone.Core.Model;
using Capstone.Core.Queries;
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
        var due = new DateOnly(2026, 12, 24);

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

        Assert.Equal(["Catalogue no.", "Title", "Author", "Genre", "Price", "Shelf"], rows.Select(r => r.Label));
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
        library.Add(new AvailableBook { Id = "b1", DisplayName = "Dune", Price = new Money(15) });
        library.Add(new AvailableBook { Id = "b2", DisplayName = "The Hobbit", Price = new Money(12) });
        library.Add(new BorrowedBook { Id = "b3", DisplayName = "1984", BorrowerId = "u1", Price = new Money(10) });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        vm.SortBy("Price");
        Assert.Equal(["b3", "b2", "b1"], vm.Items.Select(i => i.Id));

        vm.SortBy("Price"); // same column again: descending
        Assert.Equal(["b1", "b2", "b3"], vm.Items.Select(i => i.Id));

        vm.Filter = "e"; // Dune, The Hobbit
        Assert.Equal(["b1", "b2"], vm.Items.Select(i => i.Id));

        library.Add(new AvailableBook { Id = "b4", DisplayName = "Emma", Price = new Money(20) });
        Assert.Equal(["b4", "b1", "b2"], vm.Items.Select(i => i.Id));

        vm.SortBy(null); // back to store order
        Assert.Equal(["b1", "b2", "b4"], vm.Items.Select(i => i.Id));
    }

    [Fact]
    public void CatalogueViewModel_AddNewBook_UsesFormAndRejectsBadPrice()
    {
        var library = new Library();
        library.Add(new AvailableBook { Id = "b2", DisplayName = "Dune" });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        Assert.False(vm.AddNewBookCommand.CanExecute(null)); // no title yet

        vm.NewTitle = "Emma";
        vm.NewPrice = "abc";
        vm.AddNewBookCommand.Execute(null);
        Assert.Equal(1, library.Count);

        vm.NewPrice = "9.5";
        vm.NewGenre = Genre.Fiction;
        vm.NewShelf = "Classics";
        vm.AddNewBookCommand.Execute(null);

        var added = Assert.IsType<AvailableBook>(vm.Items.Last());
        Assert.Equal("b3", added.Id); // b2 is taken
        Assert.Equal(("Emma", new Money(9.5m), "Classics"), (added.DisplayName, added.Price, added.ShelfName));
        Assert.Equal("", vm.NewTitle);
    }

    [Fact]
    public void DueDateReminderService_EmailsOnlyCopiesDueWithinTheWindow()
    {
        var today = new DateOnly(2026, 12, 9);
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

    [Fact]
    public void CatalogueViewModel_DueNotices_ListLateAndSoonBooks_SoonestFirst()
    {
        var today = new DateOnly(2026, 12, 10);
        var library = new Library();
        library.Add(new BorrowedBook { Id = "soon", DisplayName = "Soon", BorrowerId = "u1", DueDate = today.AddDays(2) });
        library.Add(new BorrowedBook { Id = "late", DisplayName = "Late", BorrowerId = "u2", DueDate = today.AddDays(-3) });
        library.Add(new BorrowedBook { Id = "later", DisplayName = "Later", BorrowerId = "u3", DueDate = today.AddDays(9) });
        library.Add(new AvailableBook { Id = "shelf", DisplayName = "Shelf" });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        vm.RefreshDueNotices(today);
        Assert.Equal(["Late", "Soon"], vm.DueNotices.Select(n => n.Title));
        Assert.Equal(["Overdue by 3 days", "Due in 2 days"], vm.DueNotices.Select(n => n.When));
        Assert.True(vm.DueNotices.First().IsOverdue);

        library.Remove("late"); // the panel follows the store
        Assert.Equal(["Soon"], vm.DueNotices.Select(n => n.Title));
        Assert.Equal(1, vm.DueCount);
    }

    [Fact]
    public async Task OpenLibraryImporter_TurnsSearchResultsIntoShelvedBooks()
    {
        // Canned Open Library answer, so the test never touches the network
        const string json = """
            { "docs": [
                { "key": "/works/OL893415W", "title": "Dune", "subject": ["Science fiction", "Deserts"], "author_name": ["Frank Herbert"] },
                { "key": "/works/OL1W", "title": "  " },
                { "key": "/works/OL2W", "title": "The Hobbit", "subject": ["Fantasy fiction"] }
            ] }
            """;
        using var http = new HttpClient(new CannedHandler(json));

        var books = await new Capstone.Core.Services.OpenLibraryImporter(http).SearchAsync("anything");

        Assert.Equal(["OL893415W", "OL2W"], books.Select(b => b.Id)); // the blank title is skipped
        Assert.Equal(Genre.ScienceFiction, books[0].Category);
        Assert.Equal(Genre.Fantasy, books[1].Category);
        Assert.Equal("Imported", books[0].ShelfName);
        Assert.Equal("Frank Herbert", books[0].Author);
        Assert.Equal("", books[1].Author);                          // no author_name in the answer
    }

    private sealed class CannedHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            });
    }

    [Fact]
    public void Library_Replace_KeepsPosition_AndRaisesItemReplaced()
    {
        var library = new Library();
        library.Add(new AvailableBook { Id = "b1", DisplayName = "Dune" });
        library.Add(new AvailableBook { Id = "b2", DisplayName = "Emma" });
        (IItem Old, IItem New)? raised = null;
        library.ItemReplaced += (o, n) => raised = (o, n);

        var edited = new AvailableBook { Id = "b1", DisplayName = "Dune Messiah" };
        library.Replace(edited);

        Assert.Same(edited, library[0]);
        Assert.Same(edited, library.FindById("b1"));
        Assert.Equal(2, library.Count);
        Assert.Equal("Dune", raised!.Value.Old.DisplayName);
        Assert.Throws<ArgumentException>(() => library.Replace(new AvailableBook { Id = "nope", DisplayName = "X" }));
    }

    [Fact]
    public void CatalogueViewModel_Edit_SavesFormIntoTheSameBook()
    {
        var library = new Library();
        library.Add(new AvailableBook { Id = "b1", DisplayName = "Dune", ShelfName = "A1", Price = new Money(5) });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        vm.EditItemCommand.Execute(library[0]);
        Assert.True(vm.IsEditing);
        Assert.Equal("Save", vm.SubmitLabel);
        Assert.Equal("Dune", vm.NewTitle);
        Assert.Equal("A1", vm.NewShelf);

        vm.NewTitle = "Dune Messiah";
        vm.NewPrice = "7.5";
        vm.NewGenre = Genre.ScienceFiction;
        vm.AddNewBookCommand.Execute(null);

        var saved = Assert.IsType<AvailableBook>(Assert.Single(library));
        Assert.Equal(("b1", "Dune Messiah", new Money(7.5m), Genre.ScienceFiction, "A1"),
                     (saved.Id, saved.DisplayName, saved.Price, saved.Category, saved.ShelfName));
        Assert.Same(saved, vm.Selected);
        Assert.False(vm.IsEditing);
        Assert.Equal("", vm.NewTitle);
    }

    [Fact]
    public void CatalogueViewModel_Edit_BadPriceOrCancel_ChangesNothing()
    {
        var library = new Library();
        var book = new BorrowedBook { Id = "b3", DisplayName = "1984", BorrowerId = "u1", DueDate = new DateOnly(2026, 12, 1) };
        library.Add(book);
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        vm.EditItemCommand.Execute(book);
        Assert.Equal("Borrower", vm.PlaceLabel);
        Assert.Equal("u1", vm.NewShelf);

        vm.NewPrice = "abc";
        vm.AddNewBookCommand.Execute(null);
        Assert.Same(book, library[0]);   // not saved
        Assert.True(vm.IsEditing);       // still editing, so the typo can be fixed

        vm.NewShelf = "u2";
        vm.CancelEditCommand.Execute(null);
        Assert.Same(book, library[0]);
        Assert.False(vm.IsEditing);
        Assert.Equal("Shelf", vm.PlaceLabel);
    }

    private static Library LibraryOf(int count)
    {
        var library = new Library();
        for (var i = 1; i <= count; i++)
            library.Add(new AvailableBook { Id = $"b{i}", DisplayName = $"Book {i}" });
        return library;
    }

    [Fact]
    public void CatalogueViewModel_Paging_ShowsOnePageAtATime()
    {
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(LibraryOf(23));

        Assert.Equal(23, vm.Count);                  // Items is still the whole list
        Assert.Equal(10, vm.PageItems.Count());
        Assert.Equal(3, vm.PageCount);
        Assert.False(vm.PreviousPageCommand.CanExecute(null));

        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        Assert.Equal(["b21", "b22", "b23"], vm.PageItems.Select(i => i.Id));
        Assert.Equal("21–23 of 23 · page 3 of 3", vm.PageInfo);
        Assert.False(vm.NextPageCommand.CanExecute(null));

        vm.PageSize = 25;                            // a bigger page goes back to page 1
        Assert.Equal((1, 1, 23), (vm.Page, vm.PageCount, vm.PageItems.Count()));
    }

    [Fact]
    public void CatalogueViewModel_Paging_FollowsFilterAndDeletes()
    {
        var library = LibraryOf(11);
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);
        vm.Page = 2;
        Assert.Equal(["b11"], vm.PageItems.Select(i => i.Id));

        library.Remove("b11");                      // page 2 is now empty, so page 1 shows
        Assert.Equal((1, 1), (vm.Page, vm.PageCount));

        vm.Filter = "Book 1";                       // Book 1, Book 10
        Assert.Equal(["b1", "b10"], vm.PageItems.Select(i => i.Id));
    }

    [Fact]
    public void CatalogueViewModel_Paging_AddTurnsToTheNewBooksPage()
    {
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(LibraryOf(10));

        vm.NewTitle = "Fresh";
        vm.AddNewBookCommand.Execute(null);

        Assert.Equal(2, vm.Page);
        Assert.Equal("Fresh", vm.Selected?.DisplayName);
        Assert.Contains(vm.Selected, vm.PageItems);
    }

    [Fact]
    public void Author_SurvivesJsonAndTheDatabase()
    {
        var book = new AvailableBook { Id = "b1", DisplayName = "Dune", Author = " Frank Herbert " };
        Assert.Equal("Frank Herbert", book.Author);

        var mapper = new Capstone.Core.Json.BookMapper();
        Assert.Equal("Frank Herbert", ((Book)mapper.FromJson(mapper.ToJson(book))!).Author);
        Assert.DoesNotContain("author", mapper.ToJson(new AvailableBook { Id = "b2", DisplayName = "Emma" }));

        var path = Path.Combine(Path.GetTempPath(), $"author-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = LibraryDatabase.Open(path))
                db.Add(book);
            using (var db = LibraryDatabase.Open(path))
                Assert.Equal("Frank Herbert", ((Book)db.FindById("b1")!).Author);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public async Task OpenLibraryImporter_FindAuthors_ById_AndByExactTitleOnly()
    {
        // One canned answer per kind of question: the batch lookup by work ID, and the title search.
        using var http = new HttpClient(new RoutingHandler(url => url.Contains("q=key")
            ? """{ "docs": [ { "key": "/works/OL27482W", "author_name": ["J.R.R. Tolkien"] } ] }"""
            : url.Contains("title=Dune")
                ? """{ "docs": [ { "key": "/works/OL1W", "title": "Dune", "author_name": ["Frank Herbert"] } ] }"""
                : """{ "docs": [ { "key": "/works/OL2W", "title": "Harry Potter and the Philosopher's Stone", "author_name": ["J. K. Rowling"] } ] }"""));

        var authors = await new Capstone.Core.Services.OpenLibraryImporter(http).FindAuthorsAsync(
        [
            new AvailableBook { Id = "OL27482W", DisplayName = "The Hobbit" },
            new AvailableBook { Id = "b1", DisplayName = "Dune" },
            new AvailableBook { Id = "b4", DisplayName = "Harry Potter vol. 1" }, // not an exact title: no guess
        ]);

        Assert.Equal("J.R.R. Tolkien", authors["OL27482W"]);
        Assert.Equal("Frank Herbert", authors["b1"]);
        Assert.False(authors.ContainsKey("b4"));
    }

    [Fact]
    public void LibraryDatabase_Replace_UpdatesTheRowInPlace()
    {
        var path = Path.Combine(Path.GetTempPath(), $"replace-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = LibraryDatabase.Open(path))
            {
                db.Add(new AvailableBook { Id = "b1", DisplayName = "Dune" });
                db.Add(new AvailableBook { Id = "b2", DisplayName = "Emma" });
                db.Replace(new BorrowedBook { Id = "b1", DisplayName = "Dune", Author = "Frank Herbert", BorrowerId = "ana" });
            }
            using (var db = LibraryDatabase.Open(path))
            {
                var first = Assert.IsType<BorrowedBook>(db.All()[0]);   // same position, new kind
                Assert.Equal(("Frank Herbert", "ana"), (first.Author, first.BorrowerId));
                Assert.Equal(["b1"], db.ItemsIn("ana").Select(i => i.Id));
                Assert.Throws<ArgumentException>(() => db.Replace(new AvailableBook { Id = "nope", DisplayName = "X" }));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    private sealed class RoutingHandler(Func<string, string> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(answer(request.RequestUri!.ToString()), System.Text.Encoding.UTF8, "application/json"),
            });
    }

    // ───────── Renting, returning and late fees ─────────

    private static readonly DateOnly Due = new(2026, 12, 10);

    private static BorrowedBook Loan(string id, string title, string customer, DateOnly? due, decimal price = 10, string author = "") =>
        new() { Id = id, DisplayName = title, BorrowerId = customer, DueDate = due, Price = new Money(price), Author = author };

    [Theory]
    [InlineData(-3, "0")]    // early
    [InlineData(0, "0")]     // on the due date
    [InlineData(1, "0.50")]  // one day late: the daily rate
    [InlineData(5, "2.50")]
    [InlineData(400, "10")]  // never more than the book's price
    public void Late_fee_is_the_daily_rate_capped_at_the_price(int daysLate, string expected)
    {
        var fee = LateFees.For(Loan("b1", "Dune", "ana", Due), Due.AddDays(daysLate));

        Assert.Equal(new Money(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)), fee);
    }

    [Fact]
    public void A_book_on_the_shelf_or_without_a_due_date_owes_nothing()
    {
        Assert.Equal(0, LateFees.For(new AvailableBook { Id = "b1", DisplayName = "Dune", Price = new Money(10) }, Due).Amount);
        Assert.Equal(0, LateFees.For(Loan("b2", "Emma", "ana", due: null), Due).Amount);
    }

    [Fact]
    public void Renting_and_returning_keeps_the_book_and_its_shelf_and_charges_the_fee()
    {
        var library = new Library();
        library.Add(new AvailableBook
        {
            Id = "b1", DisplayName = "Dune", Author = "Frank Herbert", Category = Genre.ScienceFiction,
            Price = new Money(15.99m, "EUR"), ShelfName = "A1",
        });

        var rented = library.Rent("b1", "ana", Due);
        Assert.Equal(Due.AddDays(14), rented.DueDate);
        Assert.Throws<InvalidOperationException>(() => library.Rent("b1", "bob", Due));

        Assert.Equal(new Money(1.00m, "EUR"), library.Return("b1", Due.AddDays(16)));
        var back = Assert.IsType<AvailableBook>(library["b1"]);
        Assert.Equal(("Dune", "Frank Herbert", Genre.ScienceFiction, new Money(15.99m, "EUR"), "A1"),
                     (back.DisplayName, back.Author, back.Category, back.Price, back.ShelfName));
        Assert.Throws<InvalidOperationException>(() => library.Return("b1", Due));
        Assert.Throws<ArgumentException>(() => library.Rent("b1", " ", Due));
        Assert.Throws<ArgumentException>(() => library.Rent("nope", "ana", Due));
    }

    [Fact]
    public void Rental_queries_answer_the_shops_five_questions()
    {
        var today = Due.AddDays(10);
        IItem[] shelf =
        [
            Loan("b1", "1984", "ana", Due, author: "George Orwell"),                          // 10 days: 5.00
            Loan("b2", "1984", "bob", Due.AddDays(-40), author: "George Orwell"),             // capped: 10.00
            Loan("b3", "Emma", "ana", Due.AddDays(8), author: "Jane Austen"),                 // 2 days: 1.00
            Loan("b4", "Dune", "cora", today, author: "Frank Herbert"),                       // due today: not late
            new AvailableBook { Id = "b5", DisplayName = "Dune", Author = "Frank Herbert" },
        ];

        Assert.Equal(["b2", "b1", "b3"], shelf.Overdue(today).Select(b => b.Id));
        Assert.Equal([("bob", new Money(10)), ("ana", new Money(6))], shelf.FeesOwed(today));
        Assert.Equal(["1984", "Emma"], shelf.TitlesAllOut());
        Assert.Equal(("ana", 2), shelf.LatestCustomer(today));
        Assert.Equal(("George Orwell", 2), shelf.MostRentedAuthor());

        Assert.Null(Array.Empty<IItem>().LatestCustomer(today));
        Assert.Null(Array.Empty<IItem>().MostRentedAuthor());
    }

    [Fact]
    public void Price_currency_due_date_and_shelf_survive_json_and_the_database()
    {
        var book = new BorrowedBook
        {
            Id = "b1", DisplayName = "Dune", BorrowerId = "ana", DueDate = Due, ShelfName = "A1", Price = new Money(0.10m, "EUR"),
        };
        var mapper = new Capstone.Core.Json.BookMapper();
        Assert.Contains("\"2026-12-10\"", mapper.ToJson(book));
        AssertSame(mapper.FromJson(mapper.ToJson(book)));

        var path = Path.Combine(Path.GetTempPath(), $"money-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = LibraryDatabase.Open(path)) db.Add(book);
            using (var db = LibraryDatabase.Open(path)) AssertSame(db.FindById("b1"));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }

        void AssertSame(IItem? item)
        {
            var back = Assert.IsType<BorrowedBook>(item);
            Assert.Equal((book.Price, book.DueDate, book.ShelfName), (back.Price, back.DueDate, back.ShelfName));
        }
    }

    [Theory]
    [InlineData("\"2026-12-10T00:00:00\"", "2026-12-10")]  // saved before due dates were DateOnly
    [InlineData("\"0001-01-01T00:00:00\"", null)]          // how those files said "no due date"
    public void Files_from_before_DateOnly_and_Money_still_load(string dueDate, string? expected)
    {
        var json = $$"""{ "kind": "BorrowedBook", "id": "b1", "displayName": "Dune", "price": 15.99, "borrowerId": "ana", "dueDate": {{dueDate}} }""";

        var book = Assert.IsType<BorrowedBook>(new Capstone.Core.Json.BookMapper().FromJson(json));

        Assert.Equal(expected is null ? null : DateOnly.Parse(expected), book.DueDate);
        Assert.Equal(new Money(15.99m, Money.DefaultCurrency), book.Price);
    }

    [Theory]
    [InlineData("5")]
    [InlineData("\"soon\"")]
    public void A_due_date_that_is_not_a_date_is_rejected_without_throwing(string dueDate)
    {
        var json = $$"""{ "kind": "BorrowedBook", "id": "b1", "displayName": "Dune", "borrowerId": "ana", "dueDate": {{dueDate}} }""";

        Assert.Null(new Capstone.Core.Json.BookMapper().FromJson(json));
    }

    [Fact]
    public void Window_rents_and_returns_the_selected_book()
    {
        var today = Due;
        var library = new Library();
        library.Add(new AvailableBook { Id = "b1", DisplayName = "Dune", Price = new Money(10) });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library, clock: () => today) { Selected = library[0] };

        Assert.False(vm.RentCommand.CanExecute(null));   // no customer yet
        Assert.False(vm.ReturnCommand.CanExecute(null)); // it's on the shelf
        vm.EditItemCommand.Execute(library[0]);          // a half-finished edit must not undo the rental
        vm.RentTo = "ana";
        vm.RentCommand.Execute(null);

        Assert.IsType<BorrowedBook>(vm.Selected);
        Assert.False(vm.IsEditing);
        Assert.Equal("", vm.RentTo);

        today = Due.AddDays(17);                         // 14 days allowed, so 3 late
        Assert.Contains(new Money(1.50m).ToString(), vm.FeeInfo);
        vm.ReturnCommand.Execute(null);

        Assert.IsType<AvailableBook>(library[0]);
        Assert.Contains(new Money(1.50m).ToString(), vm.Status);
        Assert.Equal("Dune", vm.RecentlyReturned);
        Assert.Equal("", vm.FeeInfo);
    }
}
