using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Evict.App.ViewModels;

namespace Evict.App.Views;

public partial class SoftwareUpdaterView : UserControl
{
    public SoftwareUpdaterView()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateLayoutOptions();
        SizeChanged += (_, _) => UpdateLayoutOptions();
        KeyDown += OnWorkspaceKey;
        ((INotifyCollectionChanged)ProgramsGrid.Items).CollectionChanged += OnProgramsChanged;
        ProgramsGrid.IsVisibleChanged += (_, e) => { if (e.NewValue is false) HideDetails(); };
        Unloaded += (_, _) => HideDetails();
    }

    private void OnProgramsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Details.DataContext is UpgradeItemViewModel item && !ProgramsGrid.Items.Contains(item))
            HideDetails();
    }

    private static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    private void ToolbarSizeChanged(object sender, SizeChangedEventArgs e) => UpdateLayoutOptions();
    private void GridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateLayoutOptions();
        if (e.WidthChanged) RefitProgramColumns();
    }

    // WPF otherwise keeps the last measured width of a hidden star column and
    // squeezes the checkboxes after shrinking a wide window. Retain manual widths.
    private DispatcherOperation? _pendingRefit;
    private void RefitProgramColumns()
    {
        if (_pendingRefit?.Status == DispatcherOperationStatus.Pending) return;
        _pendingRefit = Dispatcher.InvokeAsync(() =>
        {
            foreach (var column in ProgramsGrid.Columns.Where(c => c.Width.IsStar))
                column.Width = new DataGridLength(column.Width.Value, DataGridLengthUnitType.Star);
        }, DispatcherPriority.Loaded);
    }

    // Group headers can retain their previous extent when the window shrinks.
    // Give both flexible columns a finite share of the actual remaining viewport.
    private const double HistoryProgramNaturalWidth = 300;
    private const double HistoryVersionsNaturalWidth = 260;

    private void HistorySizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.WidthChanged) return;
        double flexible = Math.Max(305, e.NewSize.Width - 70 - 154 - 68 - SystemParameters.VerticalScrollBarWidth - 12);
        // Columns sit together at the left (design LS1, option A): Program and Version stop at the width their
        // values need, and the last column (Took) takes the spare width so a click anywhere on a row still counts.
        double versions = Math.Min(HistoryVersionsNaturalWidth, Math.Floor(flexible * .51));
        double program = Math.Min(HistoryProgramNaturalWidth, flexible - versions);
        HistoryProgram.Width = program;
        HistoryVersions.Width = versions;
        HistoryTook.Width = 68 + Math.Max(0, flexible - program - versions);
    }

    private void ViewChanged(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        UpdateLayoutOptions();
        RefitProgramColumns();
    }

    private void UpdateLayoutOptions()
    {
        if (!IsInitialized || HistoryGrid is null) return;
        double width = Toolbar.ActualWidth;
        UpdatesIcon.Visibility = HistoryIcon.Visibility = ExcludedIcon.Visibility = Show(width >= 750);
        FiltersLabel.Visibility = RestoreLabel.Visibility = Show(width >= 790);
        ExpandLabel.Visibility = Show(ActualWidth >= 710);
        OutputLabel.Visibility = RunLabel.Visibility = Show(ActualWidth >= 890);
        ExcludeLabel.Visibility = Show(ActualWidth >= 790);
        SearchBoxHost.HorizontalAlignment = width >= 970 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        SearchBoxHost.Width = width >= 970 ? 268 : double.NaN;

        PackageIdColumn.Visibility = Show(ShowIds.IsChecked == true && ProgramsGrid.ActualWidth >= 930);
        ProgramsGrid.Tag = Show(ProgramsGrid.ActualWidth >= 840);
        Grid.SetColumn(HistoryDetails, ActualWidth >= 1060 ? 1 : 0);
        // Keep the approved 17-row layout where possible. Reserve the header and
        // horizontal grid lines. Short windows scroll instead of shrinking text.
        double height = ProgramsGrid.ActualHeight > 0 ? ProgramsGrid.ActualHeight : ActualHeight - 144;
        double adaptive = Math.Clamp(Math.Floor((height - ProgramsGrid.ColumnHeaderHeight - 3) / 17) - 1, 27, 46);
        double row = Compact.IsChecked == true ? 27 : Comfortable.IsChecked == true ? 48 : adaptive;
        ProgramsGrid.RowHeight = HistoryGrid.RowHeight = ExclusionsPane.RowHeight = row;
    }

    private void CloseFilters(object sender, RoutedEventArgs e) => FilterButton.IsChecked = false;
    private void CloseView(object sender, RoutedEventArgs e) => ViewButton.IsChecked = false;

    private void ClearFilters(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SoftwareUpdaterViewModel vm) return;
        switch (vm.SelectedTab)
        {
            case "History":
                vm.HistoryFilter = "All";
                vm.HistorySearch = "";
                break;
            case "Excluded":
                ExclusionsPane.SourceFilter = ExclusionsPane.ReasonFilter = "All";
                ExclusionsPane.SearchText = "";
                break;
            default:
                vm.ClearFiltersCommand.Execute(null);
                break;
        }
        CloseFilters(sender, e);
    }

    private void ShowDetails(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: UpgradeItemViewModel item }) OpenDetails(item);
    }

    private void OpenDetails(UpgradeItemViewModel item)
    {
        if (DataContext is SoftwareUpdaterViewModel vm) vm.IsOutputOpen = false;
        Details.DataContext = item;
        Details.Visibility = Visibility.Visible;
        CloseDetail.Focus();
    }

    private void CloseDetails(object sender, RoutedEventArgs e) => HideDetails();

    private void HideDetails()
    {
        Details.Visibility = Visibility.Collapsed;
        Details.DataContext = null;
    }

    private void ProgramKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || ProgramsGrid.SelectedItem is not UpgradeItemViewModel item) return;
        OpenDetails(item);
        e.Handled = true;
    }

    private void OnWorkspaceKey(object sender, KeyEventArgs e)
    {
        if (DataContext is not SoftwareUpdaterViewModel vm) return;
        var search = vm.SelectedTab switch { "History" => HistorySearch, "Excluded" => ExcludedSearch, _ => AvailableSearch };
        if ((e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) ||
            (e.Key == Key.OemQuestion && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is not TextBox))
        {
            search.Focus();
            search.SelectAll();
            e.Handled = true;
        }
        if (e.Key != Key.Escape) return;
        if (FilterButton.IsChecked == true || ViewButton.IsChecked == true || InfoButton.IsChecked == true)
            FilterButton.IsChecked = ViewButton.IsChecked = InfoButton.IsChecked = false;
        else if (Details.Visibility == Visibility.Visible) HideDetails();
        else if (vm.IsOutputOpen && vm.SelectedTab == "Updates") vm.IsOutputOpen = false;
        else if (search.Text.Length > 0) search.Clear();
        else return; // The shell restores the sidebar on Escape.
        e.Handled = true;
    }
}
