using Avalonia.Controls;
using Avalonia.Data.Converters;
using Capstone.Core.Model;
using Capstone.Core.ViewModels;

namespace Capstone.Ui;

public partial class MainWindow : Window
{
    private const string Up = " ▲", Down = " ▼";

    /// <summary>The status column shows a red "Overdue" badge or an amber "Borrowed" one, never both.</summary>
    public static readonly FuncValueConverter<Book?, bool> IsOverdue = new(Late);
    public static readonly FuncValueConverter<Book?, bool> IsOnTime = new(book => book is { IsOut: true } && !Late(book));

    private static bool Late(Book? book) => book?.IsOverdue(DateOnly.FromDateTime(DateTime.Today)) == true;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>A click on a column title: the view model sorts with that column's key, the header only shows the arrow.</summary>
    private void OnSorting(object? sender, DataGridColumnEventArgs e)
    {
        e.Handled = true;
        if (DataContext is not CatalogueViewModel vm) return;

        vm.SortBy(e.Column.SortMemberPath);

        foreach (var column in BookGrid.Columns)
            if (column.Header is string h)
                column.Header = h.Replace(Up, "").Replace(Down, "");
        if (vm.SortColumn is not null && e.Column.Header is string header)
            e.Column.Header = header + (vm.SortDescending ? Down : Up);
    }
}
