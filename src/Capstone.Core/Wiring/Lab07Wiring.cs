using Capstone.Core.Queries;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public sealed class Lab07Wiring : ILab07Wiring
{
    private readonly Lab02Wiring _lab02 = new();

    public Type ExtensionHost => typeof(ItemQueries);

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateSample(int seed) => _lab02.CreateSample(seed);

    // Deferred: a query over the library itself, answered whenever someone enumerates it.
    public IEnumerable<string> Names(IItemStore store) => ((Library)store).Select(item => item.DisplayName);

    public IReadOnlyList<IItem> Sorted(IEnumerable<IItem> items) => ItemQueries.Sorted(items);

    public IReadOnlyList<IItem> Page(IEnumerable<IItem> items, int skip, int take) => ItemQueries.Page(items, skip, take);

    public IReadOnlyList<IItem> Longest(IEnumerable<IItem> items, int n) => items.Longest(n);

    public StoreStats Summary(IEnumerable<IItem> items) => ItemQueries.Summary(items);
}
