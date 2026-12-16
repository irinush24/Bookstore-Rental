using Capstone.Core.Model;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

/// <summary>The three kinds of copy, and the other factory every later wiring borrows.</summary>
public sealed class Lab04Wiring : ILab04Wiring
{
    private readonly Lab02Wiring _lab02 = new();

    public Type BaseType => typeof(Book);

    public IReadOnlyList<Type> KindTypes => [typeof(Novel), typeof(Textbook), typeof(Comic)];

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateOfKind(int kindIndex, int seed)
    {
        var kind = KindTypes[kindIndex].Name;
        return Book.Create(kind, $"{kind.ToLowerInvariant()}-{seed}", Lab02Wiring.TitleFor(seed))! with
        {
            Category = Lab02Wiring.GenreFor(seed),
            Price = Lab02Wiring.PriceFor(seed),
            ShelfName = $"Shelf {seed}",
        };
    }

    public string Describe(IItem item) => ((Book)item).Describe();

    public IReadOnlyList<string> DescribeAll(IItemStore store) => ((Library)store).DescribeAll();

    public string Classify(IItem item) => Book.Classify(item);

    public bool TryFindByName(IItemStore store, string name, out IItem? found) =>
        ((Library)store).TryFindByName(name, out found);

    public int AddAll(IItemStore store, params IItem[] items) => ((Library)store).AddAll(items);
}
