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

    private static bool IsOverButton(DependencyObject? d)
    {
        while (d != null && d is not DataGridRow)
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase) return true;
            d = d is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(d)
                : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    private static DataGridRow? FindRow(DependencyObject d)
    {
        while (d != null && d is not DataGridRow) d = System.Windows.Media.VisualTreeHelper.GetParent(d);
        return d as DataGridRow;
    }
}
