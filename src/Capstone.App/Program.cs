using Capstone.Core.Reflection;
using Capstone.Core.Services;
using Capstone.Core.Storage;
using Capstone.Core.Storage.Database;

// The console front end: load the shop, list it, warn about overdue copies, keep a SQLite copy, run our own checks.

var library = await new LibraryFile().LoadAsync(LibraryFile.DefaultPath);
Console.WriteLine($"{library.Count} book(s) in {LibraryFile.DefaultPath}:");
foreach (var line in library.DescribeAll())
    Console.WriteLine($"  {line}");

var email = new EmailNotificationService();
library.BookOverdue += email.SendEmail;
library.CheckForOverdueBooks(DateTime.Today);

var dbPath = Path.Combine(Path.GetDirectoryName(LibraryFile.DefaultPath)!, "library.db");
using (var db = LibraryDatabase.Open(dbPath))
{
    foreach (var book in library.Where(b => db.FindById(b.Id) is null))
        db.Add(book);
    Console.WriteLine($"\n{db.Count} book(s) in {dbPath}; customers: {string.Join(", ", db.Groups())}");
}

Console.WriteLine("\nOur own checks:");
foreach (var result in CheckRunner.RunAll(typeof(LibraryChecks).Assembly, typeof(CheckAttribute)))
    Console.WriteLine($"  {result.Outcome,-7} {result.Fixture}.{result.Check}{(result.Message is null ? "" : $" — {result.Message}")}");
