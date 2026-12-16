using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Capstone.Core.Model;
using Capstone.Core.Services;
using Capstone.Core.Storage;
using Capstone.Core.ViewModels;
using SharpQuest.Contracts;

namespace Capstone.Ui;

public partial class App : Application
{
    // Core decides where the library lives: src/Capstone.Core/Data/library.json
    private static readonly string LibraryPath = LibraryFile.DefaultPath;

    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private IItemStore? _store;
    private Window? _window;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override async void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;

        // Load your saved library from Lab 08
        _store = await LoadOrRecoverAsync();
        Console.WriteLine($"Loaded {_store.Count} book(s) from {LibraryPath}");

        // Seed a few books on first run so the list isn't empty
        if (_store.Count == 0)
        {
            _store.Add(new AvailableBook { Id = "b1", DisplayName = "Dune", ShelfName = "Sci-Fi 1", Price = new Money(15.99m) });
            _store.Add(new AvailableBook { Id = "b2", DisplayName = "The Hobbit", ShelfName = "Fantasy 2", Price = new Money(12.50m) });
            _store.Add(new BorrowedBook { Id = "b3", DisplayName = "1984", BorrowerId = "user-42", Price = new Money(10.00m) });
            await SaveAsync();
        }

        // Write every change straight back to disk, so a delete in the window is a delete in the file
        if (_store is Library library)
        {
            library.ItemAdded += item => { _ = SaveAsync(); };
            library.ItemRemoved += item => { _ = SaveAsync(); };
            library.ItemReplaced += (_, _) => { _ = SaveAsync(); };
        }

        var window = new MainWindow();
        var viewModel = new CatalogueViewModel(_store, item => ConfirmDelete(window, item));
        window.DataContext = viewModel;
        desktop.MainWindow = _window = window;
        window.Show();

        // Once a day while the window is open (and once now): email late and due-soon borrowers, refresh the panel.
        DailyDueCheck(viewModel);
        _dailyTimer.Tick += (_, _) => DailyDueCheck(viewModel);
        _dailyTimer.Start();
    }

    private readonly DispatcherTimer _dailyTimer = new() { Interval = TimeSpan.FromDays(1) };
    private readonly EmailNotificationService _email = new(); // simulated: writes to the console

    private void DailyDueCheck(CatalogueViewModel viewModel)
    {
        if (_store is not Library library) return;

        var today = DateOnly.FromDateTime(DateTime.Today);
        library.BookOverdue += _email.SendEmail;
        try { library.CheckForOverdueBooks(today); }
        finally { library.BookOverdue -= _email.SendEmail; }

        new DueDateReminderService(_email).SendReminders(library, today);
        viewModel.RefreshDueNotices(today);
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

            await AskAsync(null, "Library file damaged",
                $"The saved library could not be read:\n{ex.Message}\n\nIt was moved to:\n{backup}\n\nStarting with a fresh library.",
                "OK");
            return new Library();
        }
    }

    /// <summary>
    /// The view model asks synchronously, but Avalonia dialogs are async:
    /// run a nested dispatcher loop until the dialog closes.
    /// </summary>
    private static bool ConfirmDelete(Window owner, IItem item)
    {
        var answer = AskAsync(owner, "Delete book",
            $"Delete “{item.DisplayName}” from the library?\n\nThis removes it from the saved library and cannot be undone.",
            "Delete", "Cancel", danger: true);

        var frame = new DispatcherFrame();
        answer.ContinueWith(_ => frame.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
        Dispatcher.UIThread.PushFrame(frame);
        return answer.Result;
    }

    /// <summary>A small modal message box. Returns true when the first button was clicked.</summary>
    private static async Task<bool> AskAsync(Window? owner, string title, string message,
        string okText, string? cancelText = null, bool danger = false)
    {
        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            MaxWidth = 480,
            CanResize = false,
            Background = new SolidColorBrush(Color.Parse("#F3F2EC")),
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
        };

        var result = false;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };

        var ok = new Button { Content = okText, IsDefault = cancelText is null };
        if (danger) ok.Classes.Add("danger");
        ok.Click += (_, _) => { result = true; dialog.Close(); };
        buttons.Children.Add(ok);

        if (cancelText is not null)
        {
            // Cancel is the default (Enter / Esc), like the old MessageBox defaulting to No
            var cancel = new Button { Content = cancelText, IsDefault = true, IsCancel = true };
            cancel.Classes.Add("secondary");
            cancel.Click += (_, _) => dialog.Close();
            buttons.Children.Add(cancel);
        }

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(22),
            Spacing = 18,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 13.5, Foreground = new SolidColorBrush(Color.Parse("#2B2E2B")) },
                buttons,
            },
        };

        if (owner is not null)
        {
            await dialog.ShowDialog(owner);
        }
        else
        {
            var closed = new TaskCompletionSource();
            dialog.Closed += (_, _) => closed.TrySetResult();
            dialog.Show();
            await closed.Task;
        }
        return result;
    }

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
            await AskAsync(_window, "Save failed", $"Could not save the library:\n{ex.Message}", "OK");
        }
        finally
        {
            _saveLock.Release();
        }
    }
}
