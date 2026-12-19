using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Evict.App.ViewModels;
using Evict.Core.Services;

namespace Evict.App.Views;

public partial class UpdateExclusionsView : UserControl
{
    public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
        nameof(SearchText), typeof(string), typeof(UpdateExclusionsView), new PropertyMetadata("", RefreshFilter));
    public static readonly DependencyProperty SourceFilterProperty = DependencyProperty.Register(
        nameof(SourceFilter), typeof(string), typeof(UpdateExclusionsView), new PropertyMetadata("All", RefreshFilter));
    public static readonly DependencyProperty ReasonFilterProperty = DependencyProperty.Register(
        nameof(ReasonFilter), typeof(string), typeof(UpdateExclusionsView), new PropertyMetadata("All", RefreshFilter));
    public static readonly DependencyProperty RowHeightProperty = DependencyProperty.Register(
        nameof(RowHeight), typeof(double), typeof(UpdateExclusionsView), new PropertyMetadata(36d));

    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    public string SourceFilter { get => (string)GetValue(SourceFilterProperty); set => SetValue(SourceFilterProperty, value); }
    public string ReasonFilter { get => (string)GetValue(ReasonFilterProperty); set => SetValue(ReasonFilterProperty, value); }
    public double RowHeight { get => (double)GetValue(RowHeightProperty); set => SetValue(RowHeightProperty, value); }

    public UpdateExclusionsView()
    {
        InitializeComponent();
        ExcludedList.SelectionChanged += (_, _) => UpdateActions();
        ((INotifyCollectionChanged)ExcludedList.Items).CollectionChanged += (_, _) => UpdateActions();
        DataContextChanged += OnViewModelChanged;
        UpdateActions();
    }

    // Newly excluded programs outside the filter do not raise a visible-items event,
    // but they still change whether Restore all would affect hidden entries.
    private void OnViewModelChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.OldValue is SoftwareUpdaterViewModel previous)
            CollectionChangedEventManager.RemoveHandler(previous.Exclusions, OnExclusionsChanged);
        if (args.NewValue is SoftwareUpdaterViewModel current)
            CollectionChangedEventManager.AddHandler(current.Exclusions, OnExclusionsChanged);
        UpdateActions();
    }

    private void OnExclusionsChanged(object? sender, NotifyCollectionChangedEventArgs args) => UpdateActions();

    private static void RefreshFilter(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var pane = (UpdateExclusionsView)sender;
        if (pane.ExcludedList?.ItemsSource is System.ComponentModel.ICollectionView view)
            view.Refresh();
    }

    private void MatchExclusion(object sender, FilterEventArgs args)
    {
        if (args.Item is not SoftwareUpdateExclusion item) return;
        static bool Matches(string filter, string? value) => string.IsNullOrWhiteSpace(filter)
            || filter == "All"
            || filter.Equals(value, StringComparison.OrdinalIgnoreCase);

        var label = UpgradeItemViewModel.FormatSource(item.Source);
        var query = SearchText?.Trim();
        args.Accepted = (Matches(SourceFilter, label) || Matches(SourceFilter, item.Source))
            && Matches(ReasonFilter, item.Reason)
            && (string.IsNullOrEmpty(query)
                || item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                || label.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.Source?.Contains(query, StringComparison.OrdinalIgnoreCase) == true
                || item.Reason.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private void UpdateActions()
    {
        var shown = ExcludedList.Items.Count;
        var selected = ExcludedList.SelectedItems.Count;
        var total = (DataContext as SoftwareUpdaterViewModel)?.Exclusions.Count ?? 0;
        ToggleVisible.IsEnabled = shown > 0;
        ToggleVisible.IsChecked = selected == 0 ? false : selected == shown ? true : null;
        SelectVisibleButton.Content = shown == total ? "Select all" : "Select visible";
        SelectVisibleButton.IsEnabled = selected < shown;
        RestoreAllButton.IsEnabled = shown > 0 && shown == total;
    }

    private void ToggleVisibleClick(object sender, RoutedEventArgs e)
    {
        if (ExcludedList.SelectedItems.Count == ExcludedList.Items.Count) ExcludedList.UnselectAll();
        else ExcludedList.SelectAll();
    }

    private void SelectVisible(object sender, RoutedEventArgs e) => ExcludedList.SelectAll();
    private void ClearSelection(object sender, RoutedEventArgs e) => ExcludedList.UnselectAll();

    private void RestoreSelected(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SoftwareUpdaterViewModel { CanEditSelection: true } vm) return;
        var selected = ExcludedList.SelectedItems.Cast<SoftwareUpdateExclusion>().ToHashSet();
        var visible = ExcludedList.Items.Cast<SoftwareUpdateExclusion>().Where(selected.Contains).ToArray();
        if (visible.Length > 0) vm.RestoreExclusions(visible);
    }

    private void RestoreAll(object sender, RoutedEventArgs e)
    {
        if (DataContext is SoftwareUpdaterViewModel { CanEditSelection: true } vm && vm.Exclusions.Count == ExcludedList.Items.Count)
            vm.RestoreExclusions(vm.Exclusions.ToArray());
    }
}

public sealed class ExclusionSourceConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        UpgradeItemViewModel.FormatSource(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
