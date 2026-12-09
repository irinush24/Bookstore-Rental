using System.Reflection;
using System.Text.Json;
using Capstone.Core.Json;
using SharpQuest.Contracts;

namespace Capstone.Core.Storage;

/// <summary>
/// A library on disk, and back again.
///
/// <para><b>The thing this class exists to not do.</b> The obvious move is
/// <c>JsonSerializer.Serialize(library)</c>. It compiles, it runs, and it writes a file with an Id and
/// a title per book and <i>nothing else</i>, because System.Text.Json writes the declared element type
/// (IItem). A list of <see cref="BookDto"/> says what we actually mean, and the mapper already knows
/// which kind each row is.</para>
/// </summary>
public sealed class LibraryFile
{
    private static readonly JsonSerializerOptions Options = new(BookMapper.Options) { WriteIndented = true };

    /// <summary>
    /// Where the apps keep the library by default: <c>src\Capstone.Core\Data\library.json</c>.
    /// The Core project folder is recorded at build time (see Capstone.Core.csproj), so the path is the
    /// same whichever folder the window or the console app is started from. If that folder isn't there
    /// (the app was copied elsewhere), it falls back to a Data folder next to the executable.
    /// </summary>
    public static string DefaultPath { get; } = Path.Combine(CoreDirectory(), "Data", "library.json");

    private static string CoreDirectory()
    {
        var recorded = typeof(LibraryFile).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "CoreProjectDirectory")?.Value;

        return !string.IsNullOrEmpty(recorded) && Directory.Exists(recorded) ? recorded : AppContext.BaseDirectory;
    }

    /// <summary>Writes the whole store, replacing whatever was there.</summary>
    public async Task SaveAsync(IItemStore store, string path)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Saving into a folder that doesn't exist yet is normal; making the user create it is not.
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } folder)
            Directory.CreateDirectory(folder);

        var rows = store.All().Select(BookMapper.ToDto).ToList();

        // Write next to the real file, then swap: a crash halfway through leaves the old file whole.
        var temporary = path + ".tmp";
        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, rows, Options);
        }
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>
    /// The store as it was saved. Nothing saved yet is an empty library;
    /// a file that isn't a library is an error, because losing data quietly is worse than stopping.
    /// </summary>
    public async Task<Library> LoadAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var library = new Library();
        if (!File.Exists(path))
            return library;                      // the first run of every program ever written

        List<BookDto?>? rows;
        try
        {
            await using var stream = File.OpenRead(path);
            rows = await JsonSerializer.DeserializeAsync<List<BookDto?>>(stream, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} isn't a library file.", ex);
        }

        if (rows is null)
            throw new InvalidDataException($"{Path.GetFileName(path)} holds null instead of a list of books.");

        foreach (var row in rows)
        {
            var book = (row is null ? null : BookMapper.FromDto(row))
                ?? throw new InvalidDataException(
                    $"{Path.GetFileName(path)} has an entry that isn't a book: {row?.Id ?? "(no id)"}.");

            try
            {
                library.Add(book);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"{Path.GetFileName(path)} lists '{book.Id}' twice.", ex);
            }
        }

        return library;
    }
}
