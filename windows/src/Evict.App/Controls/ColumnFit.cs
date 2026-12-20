using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Evict.Core.Util;

namespace Evict.App.Controls;

/// <summary>What <see cref="ColumnFit"/> does with a column.</summary>
public enum ColumnRole
{
    /// <summary>Keeps the width written in the XAML.</summary>
    Fixed,
    /// <summary>A wide text column: the XAML width is its natural width; it shrinks to MinWidth on a narrow list.</summary>
    Shrink,
    /// <summary>Takes the width the other columns leave (never below MinWidth), so rows reach the right edge.</summary>
    Fill,
}

/// <summary>
/// Keeps the columns of a list together at the left (design LS1, option A) with plain pixel widths.
/// WPF "star" columns are not used on these lists: with a star column in the grid WPF takes the width for a
/// dragged column from its neighbours, or refuses the drag, so a column edge could not be dragged freely.
/// With pixel widths a drag changes that one column; this class then gives the Fill column what is left,
/// and the list scrolls sideways once the columns are wider than the list.
/// After the first drag the list keeps the user's widths: only the Fill column still follows the window.
/// </summary>
public static class ColumnFit
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(ColumnFit), new PropertyMetadata(false, OnEnabledChanged));

    /// <summary>Pixels kept free beside the vertical scroll bar (History keeps 12 for its group headers).</summary>
    public static readonly DependencyProperty SlackProperty = DependencyProperty.RegisterAttached(
        "Slack", typeof(double), typeof(ColumnFit), new PropertyMetadata(2.0));

    public static readonly DependencyProperty RoleProperty = DependencyProperty.RegisterAttached(
        "Role", typeof(ColumnRole), typeof(ColumnFit), new PropertyMetadata(ColumnRole.Fixed));

    private static readonly DependencyProperty NaturalWidthProperty = DependencyProperty.RegisterAttached(
        "NaturalWidth", typeof(double), typeof(ColumnFit), new PropertyMetadata(double.NaN));

    private static readonly DependencyProperty UserSizedProperty = DependencyProperty.RegisterAttached(
        "UserSized", typeof(bool), typeof(ColumnFit), new PropertyMetadata(false));

    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);
    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);
    public static double GetSlack(DependencyObject element) => (double)element.GetValue(SlackProperty);
    public static void SetSlack(DependencyObject element, double value) => element.SetValue(SlackProperty, value);
    public static ColumnRole GetRole(DependencyObject element) => (ColumnRole)element.GetValue(RoleProperty);
    public static void SetRole(DependencyObject element, ColumnRole value) => element.SetValue(RoleProperty, value);

    private static readonly RoutedEventHandler Loaded = (sender, _) => Refit((DataGrid)sender);
    private static readonly SizeChangedEventHandler SizeChanged = (sender, e) => { if (e.WidthChanged) Refit((DataGrid)sender); };
    private static readonly DragStartedEventHandler DragStarted = OnDragStarted;
    private static readonly DragDeltaEventHandler DragDelta = OnDragDelta;
    private static readonly DragCompletedEventHandler DragCompleted = OnDragCompleted;

    private static void OnEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid grid) return;
        grid.Loaded -= Loaded;
        grid.SizeChanged -= SizeChanged;
        grid.RemoveHandler(Thumb.DragStartedEvent, DragStarted);
        grid.RemoveHandler(Thumb.DragDeltaEvent, DragDelta);
        grid.RemoveHandler(Thumb.DragCompletedEvent, DragCompleted);
        if (e.NewValue is not true) return;
        grid.Loaded += Loaded;
        grid.SizeChanged += SizeChanged;
        // The column header marks these events handled, so ask for handled events too.
        grid.AddHandler(Thumb.DragStartedEvent, DragStarted, handledEventsToo: true);
        grid.AddHandler(Thumb.DragDeltaEvent, DragDelta, handledEventsToo: true);
        grid.AddHandler(Thumb.DragCompletedEvent, DragCompleted, handledEventsToo: true);
    }

    /// <summary>Only the grip of a column header counts; a scroll bar thumb raises the same events.</summary>
    private static bool IsColumnGrip(RoutedEventArgs e) =>
        e.OriginalSource is Thumb { TemplatedParent: DataGridColumnHeader { Column: not null } };

    private static void OnDragStarted(object sender, DragStartedEventArgs e)
    {
        if (IsColumnGrip(e)) ((DataGrid)sender).SetValue(UserSizedProperty, true);
    }

    private static void OnDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (IsColumnGrip(e)) Refit((DataGrid)sender);
    }

    private static void OnDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (!IsColumnGrip(e)) return;
        var grid = (DataGrid)sender;
        Refit(grid);
        // Once more after layout: a double-click on a column edge sizes that column to its content.
        grid.Dispatcher.BeginInvoke(() => Refit(grid), DispatcherPriority.Loaded);
    }

    /// <summary>Sets the Shrink and Fill columns for the list's present width. Call it after a column is shown or hidden.</summary>
    public static void Refit(DataGrid grid)
    {
        if (!GetEnabled(grid) || grid.ActualWidth <= 0) return;
        double viewport = grid.ActualWidth - SystemParameters.VerticalScrollBarWidth - GetSlack(grid);
        var visible = grid.Columns.Where(column => column.Visibility == Visibility.Visible).ToList();
        var fill = visible.FirstOrDefault(column => GetRole(column) == ColumnRole.Fill);
        // After a drag the user's widths stay as they are; only the Fill column follows the window.
        bool userSized = (bool)grid.GetValue(UserSizedProperty);
        var shrink = userSized ? new List<DataGridColumn>() : visible.Where(column => GetRole(column) == ColumnRole.Shrink).ToList();

        double others = visible.Where(column => column != fill && !shrink.Contains(column)).Sum(WidthOf);
        double fillMinimum = fill?.MinWidth ?? 0;
        if (shrink.Count > 0)
        {
            double[] widths = ColumnWidths.Shrink(shrink.Select(NaturalWidthOf).ToArray(), shrink.Select(column => column.MinWidth).ToArray(),
                viewport - others - fillMinimum);
            for (int i = 0; i < shrink.Count; i++)
            {
                SetWidth(shrink[i], widths[i]);
                others += widths[i];
            }
        }
        if (fill != null) SetWidth(fill, ColumnWidths.Fill(viewport, others, fillMinimum));
    }

    /// <summary>The width written in the XAML, remembered the first time the column is fitted.</summary>
    private static double NaturalWidthOf(DataGridColumn column)
    {
        double natural = (double)column.GetValue(NaturalWidthProperty);
        if (!double.IsNaN(natural)) return natural;
        natural = WidthOf(column);
        column.SetValue(NaturalWidthProperty, natural);
        return natural;
    }

    private static double WidthOf(DataGridColumn column)
    {
        DataGridLength width = column.Width;
        if (width.IsAbsolute) return Math.Max(column.MinWidth, Math.Min(column.MaxWidth, width.Value));
        return double.IsNaN(column.ActualWidth) ? 0 : column.ActualWidth;
    }

    private static void SetWidth(DataGridColumn column, double width)
    {
        if (!column.Width.IsAbsolute || Math.Abs(column.Width.Value - width) > 0.5) column.Width = new DataGridLength(width);
    }
}
