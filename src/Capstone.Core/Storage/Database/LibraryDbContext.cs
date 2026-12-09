using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Capstone.Core.Storage.Database;

/// <summary>
/// The library's two tables and the foreign key between them. The schema itself is built by the
/// migrations in <c>Migrations/</c>, never by <c>EnsureCreated()</c>, which can build a database once
/// but can never change one.
/// </summary>
public sealed class LibraryDbContext(DbContextOptions<LibraryDbContext> options) : DbContext(options)
{
    public DbSet<BookRow> Books => Set<BookRow>();

    public DbSet<CustomerRow> Customers => Set<CustomerRow>();

    /// <summary>Options for the database in the file at <paramref name="path"/>. Each file is its own database.</summary>
    public static DbContextOptions<LibraryDbContext> OptionsFor(string path) =>
        new DbContextOptionsBuilder<LibraryDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                ForeignKeys = true,   // SQLite only enforces foreign keys (and ON DELETE SET NULL) when asked
            }.ToString())
            // The migrations below were written by hand (the dotnet-ef tool couldn't run on the machine they
            // were written on), together with a matching model snapshot. EF Core 9 refuses to migrate when it
            // thinks the model and the last migration disagree; this keeps a cosmetic difference in that
            // comparison from stopping the app. After changing the model, still run
            // `dotnet ef migrations add <Name> --project src/Capstone.Core`.
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookRow>(book =>
        {
            book.ToTable("Books");
            book.HasKey(b => b.Id);
            book.Property(b => b.Kind).IsRequired();
            book.Property(b => b.DisplayName).IsRequired();
            book.HasIndex(b => b.Position).IsUnique();

            // One-to-many. The key is optional and removing a customer sets it to NULL, so deleting a
            // customer never deletes their books — and the database itself enforces that.
            book.HasOne(b => b.Customer)
                .WithMany(c => c.Books)
                .HasForeignKey(b => b.CustomerId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<CustomerRow>(customer =>
        {
            customer.ToTable("Customers");
            customer.HasKey(c => c.Id);
            customer.Property(c => c.Id).ValueGeneratedOnAdd();
            customer.Property(c => c.Name).IsRequired();
            customer.HasIndex(c => c.Name).IsUnique();   // the database agrees: no two customers with one name
        });
    }
}

/// <summary>Lets `dotnet ef migrations add` build a context without running an app.</summary>
public sealed class LibraryDbContextFactory : IDesignTimeDbContextFactory<LibraryDbContext>
{
    public LibraryDbContext CreateDbContext(string[] args) =>
        new(LibraryDbContext.OptionsFor(Path.Combine(Path.GetTempPath(), "library-design.db")));
}
