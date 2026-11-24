using System.Windows;
using Capstone.Core.Models.Books;
using Capstone.Core.Repositories;
using Capstone.Core.ViewModels;

namespace Capstone.Ui;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Load your saved library from Lab 08
        var store = await BookRepository.LoadAsync("library.json");

        // Seed a few books on first run so the list isn't empty
        if (store.Count == 0)
        {
            store.Add(new AvailableBook { Id = "b1", DisplayName = "Dune", ShelfName = "Sci-Fi 1", Price = 15.99 });
            store.Add(new AvailableBook { Id = "b2", DisplayName = "The Hobbit", ShelfName = "Fantasy 2", Price = 12.50 });
            store.Add(new BorrowedBook { Id = "b3", DisplayName = "1984", BorrowerId = "user-42", Price = 10.00 });
        }

        // Create the ViewModel
        var viewModel = new CatalogueViewModel(store);

        // Create the Window, attach the ViewModel ONCE, and show it
        var window = new MainWindow
        {
            DataContext = viewModel
        };
        window.Show();
    }
}