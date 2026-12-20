using System.Windows;

namespace Evict.App.Controls;

/// <summary>
/// Switches on the short lines between the column titles of a list (design LS2, option B). A line marks a column
/// edge that can be dragged with the mouse. Set <c>HeaderGrip.Lines="True"</c> on the list; the value is inherited
/// by the grips in its column headers (styles <c>Header.Grip.Right</c> and <c>Header.Grip.Left</c>).
/// </summary>
public static class HeaderGrip
{
    public static readonly DependencyProperty LinesProperty = DependencyProperty.RegisterAttached(
        "Lines", typeof(bool), typeof(HeaderGrip), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetLines(DependencyObject element) => (bool)element.GetValue(LinesProperty);
    public static void SetLines(DependencyObject element, bool value) => element.SetValue(LinesProperty, value);
}
