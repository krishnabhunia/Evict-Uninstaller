using System.Windows;

namespace Evict.App.Views;

public partial class SoftwareUpdateHistorySettingsWindow : Window
{
    public SoftwareUpdateHistorySettingsWindow()
    {
        InitializeComponent();
        App.UiState.ApplyToDialog(this);
        MaxHeight = SystemParameters.WorkArea.Height - 40;
    }

    private void Done(object sender, RoutedEventArgs e) => Close();
}
