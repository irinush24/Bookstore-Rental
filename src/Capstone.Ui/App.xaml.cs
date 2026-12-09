using System.IO;
using System.Windows;
using Capstone.Core.Model;
using Capstone.Core.Storage;
using Capstone.Core.ViewModels;
using SharpQuest.Contracts;

namespace Capstone.Ui;

public partial class App : Application
{
    // Core decides where the library lives: src\Capstone.Core\Data\library.json
    private static readonly string LibraryPath = LibraryFile.DefaultPath;

    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private IItemStore? _store;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Load your saved library from Lab 08
        _store = await LoadOrRecoverAsync();

        // Seed a few books on first run so the list isn't empty
        if (_store.Count == 0)
        {
            _store.Add(new AvailableBook { Id = "b1", DisplayName = "Dune", ShelfName = "Sci-Fi 1", Price = 15.99 });
            _store.Add(new AvailableBook { Id = "b2", DisplayName = "The Hobbit", ShelfName = "Fantasy 2", Price = 12.50 });
            _store.Add(new BorrowedBook { Id = "b3", DisplayName = "1984", BorrowerId = "user-42", Price = 10.00 });
            await SaveAsync();
        }

        // Write every change straight back to disk, so a delete in the window is a delete in the file
        if (_store is Library library)
        {
            library.ItemAdded += item => { _ = SaveAsync(); };
            library.ItemRemoved += item => { _ = SaveAsync(); };
        }

        var window = new MainWindow();
        window.DataContext = new CatalogueViewModel(_store, item => ConfirmDelete(window, item));
        window.Show();
    }

    /// <summary>
    /// Loads the library. If the file is unreadable, it is set aside as library.json.bad
    /// (so nothing is lost) and the app starts with an empty library instead of crashing.
    /// </summary>
    private static async Task<IItemStore> LoadOrRecoverAsync()
    {
        try
        {
            return await new LibraryFile().LoadAsync(LibraryPath);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            var backup = LibraryPath + ".bad";
            try { File.Move(LibraryPath, backup, overwrite: true); } catch { /* keep going */ }

            MessageBox.Show(
                $"The saved library could not be read:\n{ex.Message}\n\nIt was moved to:\n{backup}\n\nStarting with a fresh library.",
                "Library file damaged", MessageBoxButton.OK, MessageBoxImage.Warning);
            return new Library();
        }
    }

    private static bool ConfirmDelete(Window owner, IItem item) =>
        MessageBox.Show(
            owner,
            $"Delete “{item.DisplayName}” from the library?\n\nThis removes it from the saved library and cannot be undone.",
            "Delete book",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No) == MessageBoxResult.Yes;

    private async Task SaveAsync()
    {
        if (_store is null) return;

        // One save at a time: two quick deletes must not both write library.json.tmp at once
        await _saveLock.WaitAsync();
        try
        {
            await new LibraryFile().SaveAsync(_store, LibraryPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not save the library:\n{ex.Message}", "Save failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _saveLock.Release();
        }
    }
}
