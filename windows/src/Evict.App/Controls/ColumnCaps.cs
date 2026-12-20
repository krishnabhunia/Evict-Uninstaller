using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Evict.App.Controls;

/// <summary>
/// Lists keep their columns packed to the left by giving the wide text column a MaxWidth (design LS1, option A):
/// on a wide window the column stops at that width and the last column takes the spare room. WPF applies the same
/// MaxWidth to a drag of the column edge, so the first drag turns the column into a fixed-width one at its current
/// size and lifts the cap. From then on the user can make that column as wide as they like.
/// </summary>
public static class ColumnCaps
{
    public static readonly DependencyProperty LiftOnDragProperty = DependencyProperty.RegisterAttached(
        "LiftOnDrag", typeof(bool), typeof(ColumnCaps), new PropertyMetadata(false, OnLiftOnDragChanged));

    public static bool GetLiftOnDrag(DependencyObject element) => (bool)element.GetValue(LiftOnDragProperty);
    public static void SetLiftOnDrag(DependencyObject element, bool value) => element.SetValue(LiftOnDragProperty, value);

    private static readonly DragStartedEventHandler DragStarted = OnDragStarted;

    private static void OnLiftOnDragChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid grid) return;
        grid.RemoveHandler(Thumb.DragStartedEvent, DragStarted);
        // The column header marks the event handled, so ask for handled events too.
        if (e.NewValue is true) grid.AddHandler(Thumb.DragStartedEvent, DragStarted, handledEventsToo: true);
    }

    private static void OnDragStarted(object sender, DragStartedEventArgs e)
    {
        // Only the grip of a column header counts; a scroll bar thumb also raises this event.
        if (e.OriginalSource is not Thumb { TemplatedParent: DataGridColumnHeader { Column: { } column } }) return;
        if (!column.CanUserResize || double.IsPositiveInfinity(column.MaxWidth)) return;
        column.Width = new DataGridLength(column.ActualWidth);
        column.MaxWidth = double.PositiveInfinity;
    }
}
