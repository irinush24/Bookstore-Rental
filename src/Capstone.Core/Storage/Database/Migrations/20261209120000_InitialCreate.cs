using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capstone.Core.Storage.Database.Migrations;

/// <summary>
/// The first version of the schema: customers, books, and the foreign key from a book to its customer.
/// Applied by <c>Database.Migrate()</c> on every open, and recorded in <c>__EFMigrationsHistory</c>.
/// </summary>
[DbContext(typeof(LibraryDbContext))]
[Migration("20261209120000_InitialCreate")]
public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Customers",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Customers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Books",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Position = table.Column<int>(type: "INTEGER", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                Category = table.Column<int>(type: "INTEGER", nullable: false),
                Price = table.Column<double>(type: "REAL", nullable: false),
                ShelfName = table.Column<string>(type: "TEXT", nullable: true),
                BorrowerId = table.Column<string>(type: "TEXT", nullable: true),
                DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                CustomerId = table.Column<int>(type: "INTEGER", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Books", x => x.Id);
                table.ForeignKey(
                    name: "FK_Books_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Books_CustomerId",
            table: "Books",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_Books_Position",
            table: "Books",
            column: "Position",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Customers_Name",
            table: "Customers",
            column: "Name",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Books");
        migrationBuilder.DropTable(name: "Customers");
    }

    /// <summary>The model as this migration left it, before AddAuthor (EF Core compares migrations through this).</summary>
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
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
