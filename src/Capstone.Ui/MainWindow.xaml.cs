using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Capstone.Core.ViewModels;

namespace Capstone.Ui
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        /// <summary>A click on a column title: the view model sorts with that column's key, the grid only shows the arrow.</summary>
        private void OnSorting(object sender, DataGridSortingEventArgs e)
        {
            e.Handled = true;
            if (DataContext is not CatalogueViewModel vm) return;

            vm.SortBy(e.Column.SortMemberPath);

            foreach (var column in ((DataGrid)sender).Columns)
                column.SortDirection = null;
            e.Column.SortDirection = vm.SortDescending ? ListSortDirection.Descending : ListSortDirection.Ascending;
        }
    }
}
