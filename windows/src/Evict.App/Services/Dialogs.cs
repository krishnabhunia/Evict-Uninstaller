using System.Diagnostics;
using System.Windows;
using Evict.App.Views;
using Evict.Core.Services;

namespace Evict.App.Services;

/// <summary>Thin wrappers around themed prompts and the shell so view models stay free of UI plumbing.</summary>
public static class Dialogs
{
    private static Window? Owner => Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;

    public static bool Confirm(string message, string title = AppPaths.ProductName, bool destructive = false) =>
        new MessageWindow(Owner, title, message, destructive ? MessageBoxImage.Warning : MessageBoxImage.Question)
            .ShowDialog() == true;

    public static void Info(string message, string title = AppPaths.ProductName) =>
        new MessageWindow(Owner, title, message, MessageBoxImage.Information).ShowDialog();

    public static void Error(string message, string title = AppPaths.ProductName) =>
        new MessageWindow(Owner, title, message, MessageBoxImage.Error).ShowDialog();

    /// <summary>
    /// A question with several answers, one button per answer (stacked, so longer labels fit). The first answer is the
    /// highlighted default. Returns the chosen index; closing the window counts as <paramref name="cancelIndex"/>
    /// (the last answer when not given).
    /// </summary>
    public static int Choose(string heading, string message, IReadOnlyList<string> options, int cancelIndex = -1, string title = AppPaths.ProductName)
    {
        if (options.Count == 0) return -1;
        if (cancelIndex < 0 || cancelIndex >= options.Count) cancelIndex = options.Count - 1;
        var window = new MessageWindow(Owner, title, message, MessageBoxImage.Question, heading, options, cancelIndex);
        window.ShowDialog();
        return window.Choice;
    }

    public static void OpenFolder(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            else if (File.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            else Info("The folder no longer exists:\n" + path);
        }
        catch (Exception ex) { Error("Could not open folder: " + ex.Message); }
    }

    public static void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("ms-", StringComparison.OrdinalIgnoreCase)) url = "https://" + url;
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) { Error("Could not open link: " + ex.Message); }
    }

    /// <summary>Opens regedit positioned at the given key (uses Regedit's LastKey setting).</summary>
    public static void OpenRegistryKey(string fullPath)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit");
            key?.SetValue("LastKey", fullPath);
            Process.Start(new ProcessStartInfo("regedit.exe") { UseShellExecute = true });
        }
        catch (Exception ex) { Error("Could not open Registry Editor: " + ex.Message); }
    }

    public static void CopyToClipboard(string? text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try { Clipboard.SetText(text); } catch { /* clipboard busy */ }
    }
}
