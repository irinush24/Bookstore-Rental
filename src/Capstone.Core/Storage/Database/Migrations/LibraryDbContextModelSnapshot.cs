using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace Capstone.Core.Storage.Database.Migrations;

/// <summary>
/// What the model looked like after the last migration. `dotnet ef migrations add` compares the
/// current model with this to work out what the next migration has to change.
/// </summary>
[DbContext(typeof(LibraryDbContext))]
public partial class LibraryDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) => Describe(modelBuilder);

    internal static void Describe(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "9.0.20");

        modelBuilder.Entity("Capstone.Core.Storage.Database.BookRow", b =>
        {
            b.Property<string>("Id")
                .HasColumnType("TEXT");

            b.Property<string>("BorrowerId")
                .HasColumnType("TEXT");

            b.Property<int>("Category")
                .HasColumnType("INTEGER");

            b.Property<int?>("CustomerId")
                .HasColumnType("INTEGER");

            b.Property<string>("DisplayName")
                .IsRequired()
                .HasColumnType("TEXT");

            b.Property<DateTime?>("DueDate")
                .HasColumnType("TEXT");

            b.Property<string>("Kind")
                .IsRequired()
                .HasColumnType("TEXT");

            b.Property<int>("Position")
                .HasColumnType("INTEGER");

            b.Property<double>("Price")
                .HasColumnType("REAL");

            b.Property<string>("ShelfName")
                .HasColumnType("TEXT");

            b.HasKey("Id");

            b.HasIndex("CustomerId");

            b.HasIndex("Position")
                .IsUnique();

            b.ToTable("Books", (string)null);
        });

        modelBuilder.Entity("Capstone.Core.Storage.Database.CustomerRow", b =>
        {
            b.Property<int>("Id")
                .ValueGeneratedOnAdd()
                .HasColumnType("INTEGER");

            b.Property<string>("Name")
                .IsRequired()
                .HasColumnType("TEXT");

            b.HasKey("Id");

            b.HasIndex("Name")
                .IsUnique();

            b.ToTable("Customers", (string)null);
        });

        modelBuilder.Entity("Capstone.Core.Storage.Database.BookRow", b =>
        {
            b.HasOne("Capstone.Core.Storage.Database.CustomerRow", "Customer")
                .WithMany("Books")
                .HasForeignKey("CustomerId")
                .OnDelete(DeleteBehavior.SetNull);

            b.Navigation("Customer");
        });

        modelBuilder.Entity("Capstone.Core.Storage.Database.CustomerRow", b =>
        {
            b.Navigation("Books");
        });
    }
}
