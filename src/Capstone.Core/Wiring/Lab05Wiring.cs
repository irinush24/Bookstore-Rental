using Capstone.Core.Collections;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public sealed class Lab05Wiring : ILab05Wiring
{
    private readonly Lab02Wiring _lab02 = new();

    public Type CollectionType => typeof(Library);

    public Type GenericDefinition => typeof(RecentlyUsed<>);

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateSample(int seed) => _lab02.CreateSample(seed);

    public IItem At(IItemStore store, int index) => ((Library)store)[index];

    public IItem? ById(IItemStore store, string id) => ((Library)store)[id];

    public IReadOnlyList<IItem> EachInOrder(IItemStore store)
    {
        var items = new List<IItem>();
        foreach (var item in (Library)store)   // foreach over the store itself
            items.Add(item);
        return items;
    }

    public IEnumerable<IItem> Matching(IItemStore store, string text) => ((Library)store).Matching(text);

    public IReadOnlyList<T> Recent<T>(int capacity, params T[] pushed)
    {
        var recent = new RecentlyUsed<T>(capacity);
        foreach (var value in pushed)
            recent.Push(value);
        return recent.Items;
    }
}
