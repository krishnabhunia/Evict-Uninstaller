using System.Windows;
using System.Windows.Controls;
using Evict.App.ViewModels;

namespace Evict.App.Views;

/// <summary>Picks the search-and-buttons strip (Views/HeaderToolbars.xaml) that the main window shows
/// beside the page tabs. Pages without one get the empty <c>Toolbar.None</c> template.</summary>
public sealed class HeaderToolbarSelector : DataTemplateSelector
{
    public const string None = "Toolbar.None";

    public static string KeyFor(object? page) => page switch
    {
        ProgramsViewModel => "Toolbar.Programs",
        WindowsAppsViewModel => "Toolbar.WindowsApps",
        BrowserExtensionsViewModel => "Toolbar.Extensions",
        _ => None,
    };

    public override DataTemplate SelectTemplate(object? item, DependencyObject container)
    {
        var owner = container as FrameworkElement;
        return owner?.TryFindResource(KeyFor(item)) as DataTemplate
               ?? owner?.TryFindResource(None) as DataTemplate
               ?? new DataTemplate();
    }
}
