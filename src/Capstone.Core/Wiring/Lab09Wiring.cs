using Capstone.Core.Models;
using Capstone.Core.Models.Books;
using Capstone.Core.ViewModels;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public class Lab09Wiring : ILab09Wiring
{
    public IItemStore CreateStore() => new Library();

    public IItem CreateSample(int seed) => new AvailableBook
    {
        Id = $"book-{seed}",
        DisplayName = $"Book {seed}",
        ShelfName = $"Shelf-{seed}"
    };

    public ICatalogueViewModel CreateViewModel(IItemStore store) => new CatalogueViewModel(store);
}