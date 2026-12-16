using Capstone.Core.Model;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

/// <summary>The two kinds of copy, and the other factory every later wiring borrows.</summary>
public sealed class Lab04Wiring : ILab04Wiring
{
    private readonly Lab02Wiring _lab02 = new();

    public Type BaseType => typeof(Book);

    public IReadOnlyList<Type> KindTypes => [typeof(AvailableBook), typeof(BorrowedBook)];

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateOfKind(int kindIndex, int seed) => kindIndex switch
    {
        0 => new AvailableBook
        {
            Id = $"available-{seed}",
            DisplayName = Lab02Wiring.TitleFor(seed),
            Category = Lab02Wiring.GenreFor(seed),
            Price = Lab02Wiring.PriceFor(seed),
            ShelfName = $"Shelf {seed}",
        },
        1 => new BorrowedBook
        {
            Id = $"borrowed-{seed}",
            DisplayName = Lab02Wiring.TitleFor(seed),
            Category = Lab02Wiring.GenreFor(seed),
            Price = Lab02Wiring.PriceFor(seed),
            BorrowerId = $"customer-{seed}",
            DueDate = new DateOnly(2026, 12, 1).AddDays(Math.Abs(seed) % 28),
        },
        _ => throw new ArgumentOutOfRangeException(nameof(kindIndex), kindIndex, $"There are {KindTypes.Count} kinds."),
    };

    public string Describe(IItem item) => ((Book)item).Describe();

    public IReadOnlyList<string> DescribeAll(IItemStore store) => ((Library)store).DescribeAll();

    public string Classify(IItem item) => Book.Classify(item);

    public bool TryFindByName(IItemStore store, string name, out IItem? found) =>
        ((Library)store).TryFindByName(name, out found);

    public int AddAll(IItemStore store, params IItem[] items) => ((Library)store).AddAll(items);
}
