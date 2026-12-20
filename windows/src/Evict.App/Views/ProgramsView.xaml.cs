using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Evict.App.ViewModels;

namespace Evict.App.Views;

public partial class ProgramsView : UserControl
{
    public ProgramsView()
    {
        InitializeComponent();
    }

    private void OnIconLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ProgramItemViewModel vm }) vm.EnsureIcon();
    }

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        if (e.Row.Item is ProgramItemViewModel vm) vm.EnsureIcon();
    }

    private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is ProgramsViewModel vm && vm.SelectedItem != null && e.OriginalSource is DependencyObject d && FindRow(d) != null)
        {
            vm.OpenDetails();
        }
    }

    /// <summary>A click on a row opens its details. A right-click only opens the menu, and a click on the
    /// row's checkbox or Uninstall button does its own job, so neither opens the panel.</summary>
    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, Grid) || DataContext is not ProgramsViewModel vm) return;
        var quiet = Mouse.RightButton == MouseButtonState.Pressed
                    || (Mouse.LeftButton == MouseButtonState.Pressed && IsOverButton(Mouse.DirectlyOver as DependencyObject));
        vm.OnRowChosen(quiet);
    }

    /// <summary>A click on a row that is already selected changes no selection, so it is handled here:
    /// after × on the panel, or after a right-click, a click on the same program shows its details.
    /// A row's checkbox and Uninstall button keep the click for themselves and never reach this.</summary>
    private void OnRowMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not ProgramsViewModel vm || e.OriginalSource is not DependencyObject d) return;
        if (FindRow(d) == null || IsOverButton(d)) return;
        vm.OnRowChosen(quiet: false);
    }

    private static bool IsOverButton(DependencyObject? d)
    {
        while (d != null && d is not DataGridRow)
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase) return true;
            d = ParentOf(d);
        }
        return false;
    }

    private static DataGridRow? FindRow(DependencyObject? d)
    {
        while (d != null && d is not DataGridRow) d = ParentOf(d);
        return d as DataGridRow;
    }

    /// <summary>Text inside a cell (a Run) is not a visual, so the visual tree alone cannot be walked from it.</summary>
    private static DependencyObject? ParentOf(DependencyObject d) =>
        d is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
            ? System.Windows.Media.VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d)
            : LogicalTreeHelper.GetParent(d);
}
