using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Evict.App.Controls;
using Evict.Core.Services;

namespace Evict.App.Views;

/// <summary>
/// Explicit version chooser. It never downloads or installs a release merely by opening.
/// Only checksum-backed Windows releases are shown.
/// </summary>
public sealed class VersionHistoryWindow : Window
{
    private readonly UpdateService _updater;
    private readonly ComboBox _direction = new() { Width = 170, Margin = new Thickness(0, 0, 12, 0) };
    private readonly ComboBox _channel = new() { Width = 170 };
    private readonly ListBox _versions = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _details = new() { Content = "ⓘ What's new in selected version", IsEnabled = false, MinWidth = 194, Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _choose = new() { Content = "Continue with selected version", MinWidth = 180, IsEnabled = false };
    private IReadOnlyList<ReleaseInfo> _available = [];

    public ReleaseInfo? SelectedRelease { get; private set; }
    public bool IsRollback => _direction.SelectedIndex == 1;

    public VersionHistoryWindow(UpdateService updater)
    {
        _updater = updater;
        Title = "Evict · Version history";
        Width = 730;
        Height = 610;
        MinWidth = 530;
        MinHeight = 400;
        SetResourceReference(StyleProperty, "Window.Dialog");
        var root = new DockPanel { Margin = new Thickness(22) };
        Content = root;
        App.UiState.ApplyToDialog(this);

        var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var cancel = new Button { Content = "Cancel", MinWidth = 85, Margin = new Thickness(10, 0, 0, 0), IsCancel = true };
        cancel.SetResourceReference(StyleProperty, "Button.Secondary");
        _details.SetResourceReference(StyleProperty, "Button.Secondary");
        _choose.SetResourceReference(StyleProperty, "Button.Primary");
        cancel.Click += (_, _) => Close();
        _choose.Click += (_, _) =>
        {
            if (_versions.SelectedItem is not VersionOption choice) return;
            SelectedRelease = choice.Release;
            DialogResult = true;
        };
        footer.Children.Add(_choose);
        footer.Children.Insert(0, _details);
        _details.Click += (_, _) =>
        {
            if (_versions.SelectedItem is VersionOption choice)
                new ReleaseNotesWindow(choice.Release, _updater.CurrentVersionLabel) { Owner = this }.ShowDialog();
        };
        footer.Children.Add(cancel);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var heading = new StackPanel();
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);
        var title = new DockPanel();
        var theme = new ThemePicker { Compact = true, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(theme, Dock.Right);
        title.Children.Add(theme);
        var titleText = new TextBlock { Text = "Choose an exact version", TextWrapping = TextWrapping.Wrap };
        titleText.SetResourceReference(StyleProperty, "Text.Title");
        title.Children.Add(titleText);
        heading.Children.Add(title);
        var subtitle = new TextBlock
        {
            Text = $"Evict {_updater.CurrentVersionLabel} is installed. Choose a release to review before downloading.",
            Margin = new Thickness(0, 5, 0, 12)
        };
        subtitle.SetResourceReference(StyleProperty, "Text.Subtitle");
        heading.Children.Add(subtitle);

        var filters = new WrapPanel();
        AutomationProperties.SetName(_direction, "Version direction");
        AutomationProperties.SetName(_channel, "Release channel");
        _direction.Items.Add("Newer versions");
        _direction.Items.Add("Previous versions");
        _direction.SelectedIndex = 0;
        _channel.Items.Add("Stable and beta");
        _channel.Items.Add("Stable only");
        _channel.Items.Add("Beta only");
        _channel.SelectedIndex = 0;
        _direction.SelectionChanged += (_, _) => Refresh();
        _channel.SelectionChanged += (_, _) => Refresh();
        filters.Children.Add(_direction);
        filters.Children.Add(_channel);
        heading.Children.Add(filters);

        var content = new DockPanel();
        root.Children.Add(content);
        _status.SetResourceReference(StyleProperty, "Text.Subtitle");
        var statusArea = new ScrollViewer { Content = _status, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 72 };
        DockPanel.SetDock(statusArea, Dock.Bottom);
        content.Children.Add(statusArea);
        _versions.SetResourceReference(StyleProperty, "ListBox.Flat");
        AutomationProperties.SetName(_versions, "Available versions");
        _versions.DisplayMemberPath = nameof(VersionOption.Label);
        _versions.SelectionChanged += (_, _) =>
        {
            _choose.IsEnabled = _versions.SelectedItem is VersionOption;
            _details.IsEnabled = _versions.SelectedItem is VersionOption;
            if (_versions.SelectedItem is VersionOption selected)
            {
                _choose.Content = IsRollback
                    ? $"Review rollback to v{selected.Release.DisplayVersion}"
                    : $"Install v{selected.Release.DisplayVersion}";
                var notes = string.IsNullOrWhiteSpace(selected.Release.Body)
                    ? "No release notes provided."
                    : selected.Release.Body!.Trim();
                _status.Text = $"{(selected.Release.IsPreview ? "Beta / prerelease. " : "")}{notes.Split('\n').FirstOrDefault(x => x.Trim().StartsWith("- "))?.Trim() ?? "Select What's new to read the full implementation details."}  Confirmation is required before downloading.";
            }
        };
        var list = new Border { Child = _versions, Margin = new Thickness(0, 12, 0, 8), Padding = new Thickness(5) };
        list.SetResourceReference(StyleProperty, "Card");
        content.Children.Add(list);
        Loaded += async (_, _) =>
        {
            _status.Text = "Loading releases from GitHub…";
            try
            {
                _available = await _updater.ListVersionsAsync(CancellationToken.None);
                Refresh();
            }
            catch (Exception ex)
            {
                _status.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Danger.Text");
                _status.Text = "Could not load releases: " + ex.Message;
            }
        };
    }

    private void Refresh()
    {
        if (_direction.SelectedIndex < 0 || _channel.SelectedIndex < 0) return;
        _status.ClearValue(TextBlock.ForegroundProperty);
        var older = _direction.SelectedIndex == 1;
        var installedMode = UpdateService.IsInstalledMode();
        var releases = UpdateChecker.SelectVersions(_available, _updater.CurrentVersionLabel, older, includePrereleases: true, installedMode);
        if (_channel.SelectedIndex == 1) releases = releases.Where(r => !r.IsPreview).ToList();
        if (_channel.SelectedIndex == 2) releases = releases.Where(r => r.IsPreview).ToList();
        _versions.ItemsSource = releases.Select(r => new VersionOption(r,
            $"v{r.DisplayVersion}  ·  {(r.IsPreview ? "Beta" : "Stable")}" +
            (r.PublishedAt is { } published ? $"  ·  {published.LocalDateTime:d}" : ""))).ToList();
        _choose.IsEnabled = false;
        _details.IsEnabled = false;
        _choose.Content = "Select a version to continue";
        _status.Text = releases.Count == 0
            ? "No Windows release with a published checksum matches this filter."
            : older && installedMode
                ? "Installed edition rollback requires a manual installer review; the selected release page will open."
                : $"{releases.Count} version(s) with published checksum assets. Select one; the download checksum will be verified before installation.";
    }

    private sealed record VersionOption(ReleaseInfo Release, string Label);
}
