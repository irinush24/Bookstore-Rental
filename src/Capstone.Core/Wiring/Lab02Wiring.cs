using Capstone.Core.Json;
using Capstone.Core.Model;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

/// <summary>
/// The sample factory every later wiring borrows: one place that knows what a typical book looks like.
/// The same seed always gives the same Id; different seeds give different Ids.
/// </summary>
public sealed class Lab02Wiring : ILab02Wiring
{
    private static readonly string[] Titles =
    [
        "Dune", "The Hobbit", "Moby Dick", "Pride and Prejudice", "Frankenstein",
        "Dracula", "Middlemarch", "Persuasion", "Great Expectations", "Wuthering Heights",
    ];

    private static readonly Genre[] Genres = Enum.GetValues<Genre>();

    public IItemStore CreateStore() => new Library();

    public IItemMapper CreateMapper() => new BookMapper();

    public IItem CreateSample(int seed) => new AvailableBook
    {
        Id = $"book-{seed:000}",
        DisplayName = TitleFor(seed),
        Category = GenreFor(seed),
        Price = PriceFor(seed),
        ShelfName = $"Shelf {(char)('A' + Math.Abs(seed) % 26)}{Math.Abs(seed) % 10}",
    };

    // Shared with Lab04Wiring, so a "sample" and "one of each kind" look like the same shop.
    internal static string TitleFor(int seed) => $"{Titles[Math.Abs(seed) % Titles.Length]} copy {seed}";

    internal static Genre GenreFor(int seed) => Genres[Math.Abs(seed) % Genres.Length];

    internal static Money PriceFor(int seed) => new(5 + Math.Abs(seed) % 20 + 0.5m);
}
