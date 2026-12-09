using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public sealed class Lab06Wiring : ILab06Wiring
{
    private readonly Lab02Wiring _lab02 = new();

    public Type PublisherType => typeof(Library);

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateSample(int seed) => _lab02.CreateSample(seed);

    public Action Subscribe(IItemStore store, Action<IItem> handler)
    {
        var library = (Library)store;
        library.ItemAdded += handler;
        return () => library.ItemAdded -= handler;
    }

    public IReadOnlyList<IItem> Where(IItemStore store, Func<IItem, bool> keep) => ((Library)store).Where(keep).ToList();

    public IReadOnlyList<string> Map(IItemStore store, Func<IItem, string> describe) => ((Library)store).Map(describe).ToList();

    public void ForEach(IItemStore store, Action<IItem> action) => ((Library)store).ForEach(action);
}
