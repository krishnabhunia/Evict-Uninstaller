using System.Windows;
using System.Windows.Controls;

namespace Evict.App.Controls;

public partial class ThemePicker : UserControl
{
    public ThemePicker() => InitializeComponent();

    public bool Compact
    {
        get => CompactSwitch.Visibility == Visibility.Visible;
        set
        {
            Choices.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            CompactSwitch.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void ChooseTheme(object sender, RoutedEventArgs args)
    {
        bool dark = sender == CompactSwitch ? !App.UiState.IsDark : sender == DarkChoice;
        if (dark == App.UiState.IsDark) return;
        var theme = dark ? "Dark" : "Light";
        App.ApplyTheme(theme);
        // Self-cleanup runs without services and must not recreate settings.
        if (App.Services?.Settings is { } settings)
        {
            settings.Current.Theme = theme;
            settings.Save();
        }
    }
}
