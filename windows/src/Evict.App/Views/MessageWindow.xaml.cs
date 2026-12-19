using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Evict.App.Services;

namespace Evict.App.Views;

/// <summary>Evict-owned prompts follow the live theme, text size and active owner.</summary>
public partial class MessageWindow : Window
{
    public int Choice { get; private set; }

    internal MessageWindow(Window? owner, string title, string message, MessageBoxImage image,
        string? heading = null, IReadOnlyList<string>? options = null, int cancelIndex = -1)
    {
        InitializeComponent();
        Title = title;
        Message.Text = message;
        var (caption, glyph) = image switch
        {
            MessageBoxImage.Warning => ("Confirm action", "\uE7BA"),
            MessageBoxImage.Question => ("Confirm", "\uE9CE"),
            MessageBoxImage.Error => ("Error", "\uEA39"),
            _ => ("Information", "\uE946")
        };
        Heading.Text = heading ?? caption;
        Symbol.Text = glyph;
        if (image is MessageBoxImage.Error or MessageBoxImage.Warning)
        {
            var color = image == MessageBoxImage.Error ? "Brush.Danger" : "Brush.Warning";
            SymbolBox.SetResourceReference(Border.BackgroundProperty, color + ".Subtle");
            Symbol.SetResourceReference(TextBlock.ForegroundProperty, color);
        }

        if (options is not null)
        {
            Width = 560;
            Choice = cancelIndex;
            Dismiss.IsCancel = Dismiss.IsDefault = false;
            Footer.Visibility = Visibility.Collapsed;
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var button = new Button
                {
                    Content = new TextBlock { Text = options[i], TextWrapping = TextWrapping.Wrap },
                    Style = (Style)FindResource(i == 0 ? "Button.Primary" : "Button.Secondary"),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, i == 0 ? 16 : 8, 0, 0),
                    IsDefault = i == 0,
                    IsCancel = i == cancelIndex,
                };
                button.Click += (_, _) => { Choice = index; Close(); };
                Options.Children.Add(button);
            }
        }
        else if (image is MessageBoxImage.Question or MessageBoxImage.Warning)
        {
            // Keep the native prompt's safe default. Enter, Escape and Close must never confirm.
            Dismiss.Content = "_No";
            Dismiss.Style = (Style)FindResource("Button.Secondary");
            Accept.Visibility = Visibility.Visible;
            if (image == MessageBoxImage.Warning) Accept.Style = (Style)FindResource("Button.Danger");
        }

        App.UiState.ApplyToDialog(this);
        MaxHeight = SystemParameters.WorkArea.Height - 40;
        if (owner?.IsVisible == true) Owner = owner;
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ContentRendered += (_, _) => Keyboard.Focus(options is null ? Dismiss : Options.Children[0]);
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    // Preserve the standard Windows copy shortcut for messages and error details.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Dialogs.CopyToClipboard($"{Title}\n{Heading.Text}\n\n{Message.Text}");
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }
}
