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
        library.Add(new Novel { Id = "123", DisplayName = "Book 1" });

        Assert.Throws<ArgumentException>(() => library.Add(new Comic { Id = "123", DisplayName = "Book 2" }));
        Assert.Equal(1, library.Count);
    }

    [Theory]
    [InlineData("100", true)]
    [InlineData("999", false)]
    public void Library_FindById_ReturnsItemOrNull(string id, bool exists)
    {
        var library = new Library();
        library.Add(new Novel { Id = "100", DisplayName = "Moby Dick" });

        Assert.Equal(exists, library.FindById(id) is not null);
    }

    [Fact]
    public void Library_Remove_DeletesItemAndReturnsTrue()
    {
        var library = new Library();
        library.Add(new Novel { Id = "555", DisplayName = "Dune" });

        Assert.True(library.Remove("555"));
        Assert.Equal(0, library.Count);
    }

    [Fact]
    public void Database_BorrowedBook_FilesItUnderItsBorrower_AndSurvivesReopening()
    {
        var path = Path.Combine(Path.GetTempPath(), "bookshop-tests", Guid.NewGuid().ToString("N"), "library.db");
        var due = new DateOnly(2026, 12, 24);

        using (var db = LibraryDatabase.Open(path))
            db.Add(Loan("b1", "Dune", "ana", due));

        using (var db = LibraryDatabase.Open(path))
        {
            Assert.Equal("ana", db.GroupOf("b1"));
            Assert.Equal(due, ((Book)db.FindById("b1")!).DueDate);
            Assert.True(db.RemoveGroup("ana"));      // deleting a customer returns their books
            Assert.Null(db.GroupOf("b1"));
            Assert.Equal((false, null), (((Book)db.FindById("b1")!).IsOut, ((Book)db.FindById("b1")!).DueDate));
        }
    }

    [Fact]
    public void Details_ListLabelledProperties_BaseClassFirst()
    {
        var rows = ItemDetails.Describe(new Novel { Id = "b1", DisplayName = "Dune", ShelfName = "A1" });

        Assert.Equal(["Catalogue no.", "Title", "Author", "Kind", "Genre", "Price", "Shelf", "Borrower", "Due back"], rows.Select(r => r.Label));
        Assert.Equal("A1", rows.Single(r => r.Label == "Shelf").Value);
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
        library.Add(new Novel { Id = "b1", DisplayName = "Dune", Price = new Money(15) });
        library.Add(new Novel { Id = "b2", DisplayName = "The Hobbit", Price = new Money(12) });
        library.Add(new Textbook { Id = "b3", DisplayName = "1984", Price = new Money(10) });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        vm.SortBy("Price");
        Assert.Equal(["b3", "b2", "b1"], vm.Items.Select(i => i.Id));

        vm.SortBy("Price"); // same column again: descending
        Assert.Equal(["b1", "b2", "b3"], vm.Items.Select(i => i.Id));

        vm.Filter = "e"; // Dune, The Hobbit
        Assert.Equal(["b1", "b2"], vm.Items.Select(i => i.Id));

        library.Add(new Novel { Id = "b4", DisplayName = "Emma", Price = new Money(20) });
        Assert.Equal(["b4", "b1", "b2"], vm.Items.Select(i => i.Id));

        vm.SortBy(null); // back to store order
        Assert.Equal(["b1", "b2", "b4"], vm.Items.Select(i => i.Id));
    }

    [Fact]
    public void CatalogueViewModel_AddNewBook_UsesFormAndRejectsBadPrice()
    {
        var library = new Library();
        library.Add(new Novel { Id = "b2", DisplayName = "Dune" });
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

        var added = Assert.IsType<Novel>(vm.Items.Last());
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
            Loan("late", "Late", "u1", today.AddDays(-1)),
            Loan("today", "Today", "u2", today),
            Loan("soon", "Soon", "u3", today.AddDays(3)),
            Loan("later", "Later", "u4", today.AddDays(4)),
            Loan("nodate", "No date", "u5", due: null),
            new Novel { Id = "shelf", DisplayName = "Shelf" },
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
        var library = LibraryWith("u1", "u2", "u3");
        library.Add(Loan("soon", "Soon", "u1", today.AddDays(2)));
        library.Add(Loan("late", "Late", "u2", today.AddDays(-3)));
        library.Add(Loan("later", "Later", "u3", today.AddDays(9)));
        library.Add(new Novel { Id = "shelf", DisplayName = "Shelf" });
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
        library.Add(new Novel { Id = "b1", DisplayName = "Dune" });
        library.Add(new Novel { Id = "b2", DisplayName = "Emma" });
        (IItem Old, IItem New)? raised = null;
        library.ItemReplaced += (o, n) => raised = (o, n);

        var edited = new Novel { Id = "b1", DisplayName = "Dune Messiah" };
        library.Replace(edited);

        Assert.Same(edited, library[0]);
        Assert.Same(edited, library.FindById("b1"));
        Assert.Equal(2, library.Count);
        Assert.Equal("Dune", raised!.Value.Old.DisplayName);
        Assert.Throws<ArgumentException>(() => library.Replace(new Novel { Id = "nope", DisplayName = "X" }));
    }

    [Fact]
    public void CatalogueViewModel_Edit_SavesFormIntoTheSameBook()
    {
        var library = new Library();
        library.Add(new Novel { Id = "b1", DisplayName = "Dune", ShelfName = "A1", Price = new Money(5) });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        vm.EditItemCommand.Execute(library[0]);
        Assert.True(vm.IsEditing);
        Assert.Equal("Save", vm.SubmitLabel);
        Assert.Equal("Dune", vm.NewTitle);
        Assert.Equal("A1", vm.NewShelf);

        vm.NewTitle = "Dune Messiah";
        vm.NewPrice = "7.5";
        vm.NewGenre = Genre.ScienceFiction;
        vm.NewKind = "Comic";
        vm.AddNewBookCommand.Execute(null);

        var saved = Assert.IsType<Comic>(Assert.Single(library));
        Assert.Equal(("b1", "Dune Messiah", new Money(7.5m), Genre.ScienceFiction, "A1"),
                     (saved.Id, saved.DisplayName, saved.Price, saved.Category, saved.ShelfName));
        Assert.Same(saved, vm.Selected);
        Assert.False(vm.IsEditing);
        Assert.Equal("", vm.NewTitle);
    }

    [Fact]
    public void CatalogueViewModel_Edit_BadPriceOrCancel_ChangesNothing()
    {
        var library = LibraryWith("u1");
        var book = Loan("b3", "1984", "u1", new DateOnly(2026, 12, 1));
        library.Add(book);
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library);

        vm.EditItemCommand.Execute(book);
        Assert.Equal("Front desk", vm.NewShelf);

        vm.NewPrice = "abc";
        vm.AddNewBookCommand.Execute(null);
        Assert.Same(book, library[0]);   // not saved
        Assert.True(vm.IsEditing);       // still editing, so the typo can be fixed

        vm.NewShelf = "A2";
        vm.CancelEditCommand.Execute(null);
        Assert.Same(book, library[0]);
        Assert.False(vm.IsEditing);
    }

    private static Library LibraryOf(int count)
    {
        var library = new Library();
        for (var i = 1; i <= count; i++)
            library.Add(new Novel { Id = $"b{i}", DisplayName = $"Book {i}" });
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
        var book = new Novel { Id = "b1", DisplayName = "Dune", Author = " Frank Herbert " };
        Assert.Equal("Frank Herbert", book.Author);

        var mapper = new Capstone.Core.Json.BookMapper();
        Assert.Equal("Frank Herbert", ((Book)mapper.FromJson(mapper.ToJson(book))!).Author);
        Assert.DoesNotContain("author", mapper.ToJson(new Novel { Id = "b2", DisplayName = "Emma" }));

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
            new Novel { Id = "OL27482W", DisplayName = "The Hobbit" },
            new Novel { Id = "b1", DisplayName = "Dune" },
            new Novel { Id = "b4", DisplayName = "Harry Potter vol. 1" }, // not an exact title: no guess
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
                db.Add(new Novel { Id = "b1", DisplayName = "Dune" });
                db.Add(new Novel { Id = "b2", DisplayName = "Emma" });
                db.Replace(new Comic { Id = "b1", DisplayName = "Dune", Author = "Frank Herbert", Borrower = Person("ana"), DueDate = Due });
            }
            using (var db = LibraryDatabase.Open(path))
            {
                var first = Assert.IsType<Comic>(db.All()[0]);   // same position, new kind
                Assert.Equal(("Frank Herbert", "ana"), (first.Author, first.Borrower?.Name));
                Assert.Equal(["b1"], db.ItemsIn("ana").Select(i => i.Id));
                db.Replace(first with { Borrower = null, DueDate = null });
                Assert.Null(db.GroupOf("b1"));       // returned
                Assert.Throws<ArgumentException>(() => db.Replace(new Novel { Id = "nope", DisplayName = "X" }));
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

    /// <summary>The same name always gives an equal customer, so a loan and a library can agree on who has it.</summary>
    private static Customer Person(string name) => new() { Id = name[0] * 1000 + name[^1], Name = name };

    private static Library LibraryWith(params string[] customers)
    {
        var library = new Library();
        foreach (var name in customers) library.AddCustomer(Person(name));
        return library;
    }

    private static Novel Loan(string id, string title, string customer, DateOnly? due, decimal price = 10, string author = "") =>
        new() { Id = id, DisplayName = title, Borrower = Person(customer), DueDate = due, Price = new Money(price), Author = author };

    [Fact]
    public void Each_kind_has_its_own_period_rate_and_description()
    {
        var kinds = Book.Kinds.Select(k => Book.Create(k, "b1", "Dune")! with { Price = new Money(10) }).ToList();

        Assert.Equal([14, 28, 7], kinds.Select(b => b.RentalDays));
        Assert.Equal([1.00m, 1.50m, 0.50m], kinds.Select(b => (b with { Borrower = Person("ana"), DueDate = Due }).LateFee(Due.AddDays(2)).Amount));
        Assert.Equal(3, kinds.Select(b => b.Describe()).Distinct().Count());
        Assert.Null(Book.Create("Magazine", "b1", "Dune"));
    }

    [Theory]
    [InlineData(-3, "0")]    // early
    [InlineData(0, "0")]     // on the due date
    [InlineData(1, "0.50")]  // one day late: the daily rate
    [InlineData(5, "2.50")]
    [InlineData(400, "10")]  // never more than the book's price
    public void Late_fee_is_the_daily_rate_capped_at_the_price(int daysLate, string expected)
    {
        var fee = Loan("b1", "Dune", "ana", Due).LateFee(Due.AddDays(daysLate));

        Assert.Equal(new Money(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)), fee);
    }

    [Fact]
    public void A_book_on_the_shelf_or_without_a_due_date_owes_nothing()
    {
        Assert.Equal(0, new Novel { Id = "b1", DisplayName = "Dune", Price = new Money(10) }.LateFee(Due).Amount);
        Assert.Equal(0, Loan("b2", "Emma", "ana", due: null).LateFee(Due).Amount);
    }

    [Fact]
    public void Renting_and_returning_keeps_the_book_and_its_shelf_and_charges_the_fee()
    {
        var library = new Library();
        var (ana, bob) = (library.AddCustomer("ana").Id, library.AddCustomer("bob").Id);
        var shelved = new Novel
        {
            Id = "b1", DisplayName = "Dune", Author = "Frank Herbert", Category = Genre.ScienceFiction,
            Price = new Money(15.99m, "EUR"), ShelfName = "A1",
        };
        library.Add(shelved);

        Assert.Equal(Due.AddDays(14), library.Rent("b1", ana, Due).DueDate);
        Assert.Throws<InvalidOperationException>(() => library.Rent("b1", bob, Due));

        Assert.Equal(new Money(1.00m, "EUR"), library.Return("b1", Due.AddDays(16)).Fee);
        Assert.Equal(shelved, library["b1"]);
        Assert.Throws<InvalidOperationException>(() => library.Return("b1", Due));
        Assert.Throws<ArgumentException>(() => library.Rent("b1", 99, Due));
        Assert.Throws<ArgumentException>(() => library.Rent("nope", ana, Due));
    }

    [Fact]
    public void Deleting_a_customer_returns_their_books_and_keeps_the_fees()
    {
        var library = LibraryWith("ana", "bob");
        library.Add(Loan("b1", "Dune", "ana", Due));
        library.Add(Loan("b2", "Emma", "bob", Due));

        var returned = library.RemoveCustomer(Person("ana").Id, Due.AddDays(3));

        Assert.Equal(new Money(1.50m), Assert.Single(returned!).Fee);
        Assert.Equal((false, null), (((Book)library["b1"]!).IsOut, ((Book)library["b1"]!).DueDate));
        Assert.Equal("bob", ((Book)library["b2"]!).Borrower?.Name);
        Assert.Equal(["bob"], library.Customers.Select(c => c.Name));
        Assert.Equal("ana", Assert.Single(library.Rentals).Customer);
        Assert.Null(library.RemoveCustomer(99, Due));
    }

    [Fact]
    public void Customers_are_unique_and_a_book_cannot_be_lent_to_a_stranger()
    {
        var library = new Library();
        var ana = library.AddCustomer(" Ana ", " 0700 ", Due);

        Assert.Equal((1, "Ana", "0700", (DateOnly?)Due), (ana.Id, ana.Name, ana.Phone, ana.MemberSince));
        Assert.Throws<ArgumentException>(() => library.AddCustomer("ANA"));
        Assert.Throws<ArgumentException>(() => library.AddCustomer("  "));
        Assert.Throws<ArgumentException>(() => library.Add(Loan("b1", "Dune", "bob", Due)));
    }

    [Fact]
    public void Rental_queries_count_past_and_current_rentals()
    {
        var today = Due.AddDays(10);
        var library = LibraryWith("ana", "bob", "cora");
        library.AddAll(
            Loan("b1", "1984", "ana", Due, author: "George Orwell"),                          // 10 days: 5.00
            Loan("b2", "1984", "bob", Due.AddDays(-40), author: "George Orwell"),             // capped: 10.00
            Loan("b3", "Emma", "ana", Due.AddDays(8), author: "Jane Austen"),                 // 2 days: 1.00
            Loan("b4", "Dune", "cora", today, author: "Frank Herbert"),                       // due today: not late
            new Novel { Id = "b5", DisplayName = "Dune", Author = "Frank Herbert", Price = new Money(10) });

        Assert.Equal(["b2", "b1", "b3"], library.Overdue(today).Select(b => b.Id));
        Assert.Equal([("bob", new Money(10)), ("ana", new Money(6))], library.FeesOwed(today));
        Assert.Equal(["1984", "Emma"], library.TitlesAllOut());
        Assert.Equal(("ana", 2), library.MostOftenLate(today));
        Assert.Equal(("George Orwell", 2), library.MostRentedAuthor());

        // Returned books still count: bob catches up with two late returns, and Dune with three rentals.
        library.Return("b2", today);
        library.Return("b4", today.AddDays(2));
        library.Rent("b5", Person("bob").Id, today.AddDays(-30));
        library.Return("b5", today);
        library.Rent("b5", Person("bob").Id, today.AddDays(-30));

        Assert.Equal(("bob", 3), library.MostOftenLate(today));
        Assert.Equal(("Frank Herbert", 3), library.MostRentedAuthor());
        Assert.Equal([new Money(10 + 1 + 8)], library.Rentals.TotalFees());

        Assert.Null(new Library().MostOftenLate(today));
        Assert.Null(new Library().MostRentedAuthor());
    }

    [Fact]
    public void Price_due_date_shelf_and_customer_survive_the_database()
    {
        var ana = new Customer { Id = 7, Name = "ana", Phone = "0700", MemberSince = Due };
        var book = new Textbook
        {
            Id = "b1", DisplayName = "Dune", Borrower = ana, DueDate = Due, ShelfName = "A1", Price = new Money(0.10m, "EUR"),
        };
        // The public JSON carries the customer's number, never the name or the phone.
        var json = new Capstone.Core.Json.BookMapper().ToJson(book);
        Assert.Contains("\"2026-12-10\"", json);
        Assert.Contains("\"customerId\":7", json.Replace(" ", ""));
        Assert.DoesNotContain("ana", json);

        var path = Path.Combine(Path.GetTempPath(), $"money-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = LibraryDatabase.Open(path)) db.Add(book);
            using (var db = LibraryDatabase.Open(path)) Assert.Equal(book, db.FindById("b1"));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void Database_copy_follows_deletions_but_an_empty_library_never_empties_it()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mirror-{Guid.NewGuid():N}.db");
        var library = LibraryWith("ana", "bob");
        library.Add(Loan("b1", "Dune", "ana", Due));
        library.Add(Loan("b2", "Emma", "bob", Due));
        library.Add(new Comic { Id = "b3", DisplayName = "Maus" });
        try
        {
            using var db = LibraryDatabase.Open(path);
            db.MirrorFrom(library);
            Assert.Equal(library.All(), db.All());

            library.Remove("b1");                                   // deleted while it was out
            library.RemoveCustomer(Person("bob").Id, Due);
            db.MirrorFrom(library);
            Assert.Equal(library.All(), db.All());
            Assert.Equal(["ana"], db.Groups());

            db.MirrorFrom(new Library());                           // library.json is missing
            Assert.Equal(["b2", "b3"], db.All().Select(b => b.Id));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    private static async Task<Library> LoadText(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"library-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, json);
            return await new LibraryFile().LoadAsync(path);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Customers_and_fees_are_saved_by_the_same_save_as_the_return()
    {
        var path = Path.Combine(Path.GetTempPath(), $"library-{Guid.NewGuid():N}.json");
        var library = new Library();
        var ana = library.AddCustomer("ana", "0700", Due);
        library.Add(new Comic { Id = "b1", DisplayName = "Maus", Price = new Money(10) });
        library.Add(new Novel { Id = "b2", DisplayName = "Dune" });
        library.Rent("b1", ana.Id, Due);
        library.Rent("b2", ana.Id, Due);

        // The window saves from this event, so the fee has to be there by then.
        Task save = Task.CompletedTask;
        library.ItemReplaced += (_, _) => save = new LibraryFile().SaveAsync(library, path);
        library.Return("b1", Due.AddDays(9));
        await save;

        try
        {
            var back = await new LibraryFile().LoadAsync(path);
            Assert.Equal(library.Customers, back.Customers);
            Assert.Equal(library.All(), back.All());
            Assert.Equal(library.Rentals, back.Rentals);
            Assert.Equal(new Money(0.50m), Assert.Single(back.Rentals).Fee);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("\"2026-12-10T00:00:00\"", "2026-12-10")]  // saved before due dates were DateOnly
    [InlineData("\"0001-01-01T00:00:00\"", null)]          // how those files said "no due date"
    public async Task Files_from_before_kinds_and_customers_still_load(string dueDate, string? expected)
    {
        var library = await LoadText($$"""
            [ { "kind": "BorrowedBook", "id": "b1", "displayName": "Dune", "price": 15.99, "borrowerId": "ana", "dueDate": {{dueDate}} },
              { "kind": "BorrowedBook", "id": "b2", "displayName": "Emma", "borrowerId": "ana" },
              { "kind": "AvailableBook", "id": "b3", "displayName": "1984", "shelfName": "A1" } ]
            """);

        Assert.Equal("ana", Assert.Single(library.Customers).Name);
        Assert.Equal([true, true, false], library.OfType<Book>().Select(b => b.IsOut));
        var book = Assert.IsType<Novel>(library["b1"]);

        Assert.Equal(expected is null ? null : DateOnly.Parse(expected), book.DueDate);
        Assert.Equal(new Money(15.99m, Money.DefaultCurrency), book.Price);
    }

    [Theory]
    [InlineData("5")]
    [InlineData("\"soon\"")]
    public void A_due_date_that_is_not_a_date_is_rejected_without_throwing(string dueDate)
    {
        var json = $$"""{ "kind": "Novel", "id": "b1", "displayName": "Dune", "dueDate": {{dueDate}} }""";

        Assert.Null(new Capstone.Core.Json.BookMapper().FromJson(json));
    }

    [Theory]
    [InlineData("""{ "customers": null, "books": [], "rentals": [] }""")]
    [InlineData("""{ "customers": [], "rentals": [] }""")]
    [InlineData("""{ "customers": [ { "id": 1, "name": " " } ], "books": [], "rentals": [] }""")]
    [InlineData("""{ "customers": [], "books": [ { "kind": "Novel", "id": "b1", "displayName": "Dune", "customerId": 5 } ], "rentals": [] }""")]
    public async Task A_damaged_library_is_refused_instead_of_losing_customers(string json) =>
        await Assert.ThrowsAsync<InvalidDataException>(() => LoadText(json));

    [Fact]
    public void Window_rents_and_returns_the_selected_book()
    {
        var today = Due;
        var library = new Library();
        library.Add(new Novel { Id = "b1", DisplayName = "Dune", Price = new Money(10) });
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library, clock: () => today) { Selected = library[0] };

        Assert.False(vm.RentCommand.CanExecute(null));   // no customer yet
        Assert.False(vm.ReturnCommand.CanExecute(null)); // it's on the shelf
        vm.EditItemCommand.Execute(library[0]);          // a half-finished edit must not undo the rental
        vm.NewCustomerName = "ana";
        vm.AddCustomerCommand.Execute(null);
        vm.RentTo = Assert.Single(vm.Customers);
        vm.RentCommand.Execute(null);

        Assert.True(((Book)vm.Selected!).IsOut);
        Assert.StartsWith("1 out", Assert.Single(vm.Customers).Rentals);
        Assert.False(vm.IsEditing);
        Assert.Null(vm.RentTo);

        today = Due.AddDays(17);                         // 14 days allowed, so 3 late
        Assert.Contains(new Money(1.50m).ToString(), vm.FeeInfo);
        vm.ReturnCommand.Execute(null);

        Assert.False(((Book)library[0]).IsOut);
        Assert.Contains(new Money(1.50m).ToString(), Assert.Single(vm.Customers).Rentals);
        Assert.Contains(new Money(1.50m).ToString(), vm.Status);
        Assert.Equal("Dune", vm.RecentlyReturned);
        Assert.Equal("", vm.FeeInfo);
    }

    [Fact]
    public void Window_removes_a_customer_only_after_confirmation()
    {
        var library = LibraryWith("ana");
        library.Add(Loan("b1", "Dune", "ana", Due));
        var answer = false;
        var vm = new Capstone.Core.ViewModels.CatalogueViewModel(library, _ => answer, () => Due.AddDays(1));

        Assert.False(vm.RemoveCustomerCommand.CanExecute(null));
        vm.SelectedCustomer = Assert.Single(vm.Customers);
        vm.RemoveCustomerCommand.Execute(null);
        Assert.Single(library.Customers);

        answer = true;
        vm.RemoveCustomerCommand.Execute(null);
        Assert.Empty(vm.Customers);
        Assert.False(((Book)library[0]).IsOut);
        Assert.Equal("Dune", vm.RecentlyReturned);
        Assert.Contains(new Money(0.50m).ToString(), vm.Status);
    }
}
