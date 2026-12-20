using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Evict.App.Services;
using Evict.Core.Models;
using Evict.Core.Services;
using Evict.Core.Util;

namespace Evict.App.ViewModels;

public sealed partial class AppxItemViewModel : ObservableObject
{
    public AppxItemViewModel(AppxPackageInfo info) => Info = info;
    public AppxPackageInfo Info { get; }
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private string _status = "";

    public string Name => Info.DisplayName ?? Info.Name;
    public string PackageName => Info.Name;
    public string Publisher => Info.PublisherDisplayName ?? Info.Publisher ?? "—";
    public string Version => Info.Version ?? "—";
    public long SizeSort => Info.SizeBytes ?? -1;
    public string SizeText => SizeFormatter.Format(Info.SizeBytes);
    public string TypeText => Info.IsFramework ? "Framework" : Info.IsSystem ? "System" : string.Equals(Info.SignatureKind, "Store", StringComparison.OrdinalIgnoreCase) ? "Store" : Info.SignatureKind ?? "App";
    public bool IsBloat => Info.IsKnownBloatware;
    public bool IsRemovable => !Info.NonRemovable;
    public string Tag => IsBloat ? "Bloatware" : "";
    public string InstallDateText => Info.InstallDate is { } d ? d.ToString("dd MMM yyyy") : "—";

    public bool Matches(string s) => string.IsNullOrWhiteSpace(s) || Name.Contains(s, StringComparison.OrdinalIgnoreCase)
        || PackageName.Contains(s, StringComparison.OrdinalIgnoreCase) || Publisher.Contains(s, StringComparison.OrdinalIgnoreCase);
}

public sealed partial class WindowsAppsViewModel : ObservableObject, IActivatable
{
    private readonly AppServices _services;
    private bool _loaded;
    private readonly Dictionary<string, string> _lastStatuses = new(StringComparer.OrdinalIgnoreCase);

    public WindowsAppsViewModel(AppServices services)
    {
        _services = services;
        Items = new ObservableCollection<AppxItemViewModel>();
        View = CollectionViewSource.GetDefaultView(Items);
        View.Filter = Filter;
        View.SortDescriptions.Add(new SortDescription(nameof(AppxItemViewModel.Name), ListSortDirection.Ascending));
        _showFrameworks = !services.Settings.Current.HideFrameworkAppx;
        _showSystem = services.Settings.Current.ShowSystemAppx;
    }

    public ObservableCollection<AppxItemViewModel> Items { get; }
    public ICollectionView View { get; }

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private bool _showFrameworks;
    [ObservableProperty] private bool _showSystem;
    [ObservableProperty] private bool _onlyBloatware;
    [ObservableProperty] private bool _allUsers = ElevationHelper.IsElevated;
    [ObservableProperty] private bool _alsoRemoveProvisioned = ElevationHelper.IsElevated;
    [ObservableProperty] private int _selectedCount;
    [ObservableProperty] private bool? _allSelected = false;
    [ObservableProperty] private AppxItemViewModel? _selectedItem;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string _operationResultsText = "";

    public bool IsElevated => ElevationHelper.IsElevated;
    public bool CanChangeScope => IsElevated && !IsBusy;
    public int VisibleCount => View.Cast<object>().Count();
    public int BloatCount => Items.Count(i => i.IsBloat);
    public string Summary => $"{VisibleCount} apps shown · {Items.Count} total · {BloatCount} flagged as bloatware";

    public void OnActivated() { if (!_loaded) _ = RefreshAsync(); }

    partial void OnSearchTextChanged(string value) => Apply();
    partial void OnShowFrameworksChanged(bool value) { _services.Settings.Current.HideFrameworkAppx = !value; _services.Settings.Save(); Apply(); }
    partial void OnShowSystemChanged(bool value) { _services.Settings.Current.ShowSystemAppx = value; _services.Settings.Save(); Apply(); }
    partial void OnOnlyBloatwareChanged(bool value) => Apply();
    partial void OnAllUsersChanged(bool value) { if (!IsBusy) _ = RefreshAsync(); }
    partial void OnIsBusyChanged(bool value)
    {
        RemoveSelectedCommand.NotifyCanExecuteChanged();
        RefreshCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanChangeScope));
    }

    private void Apply()
    {
        View.Refresh();
        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(Summary));
        UpdateSelection();
    }

    private bool Filter(object o)
    {
        if (o is not AppxItemViewModel a) return false;
        if (!a.Matches(SearchText)) return false;
        if (!ShowFrameworks && a.Info.IsFramework) return false;
        if (!ShowSystem && a.Info.IsSystem && !a.IsBloat) return false;
        if (OnlyBloatware && !a.IsBloat) return false;
        return true;
    }

    private bool CanRefresh() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public async Task RefreshAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        Error = null;
        StatusText = "Querying Windows apps (PowerShell)…";
        try
        {
            var progress = new Progress<ProgressReport>(r => StatusText = r.Message);
            var (packages, error) = await _services.Appx.GetPackagesAsync(AllUsers, progress, CancellationToken.None);
            foreach (var i in Items) i.PropertyChanged -= ItemChanged;
            Items.Clear();
            foreach (var p in packages)
            {
                var vm = new AppxItemViewModel(p);
                if (_lastStatuses.TryGetValue(p.PackageFullName, out var status)) vm.Status = status;
                vm.PropertyChanged += ItemChanged;
                Items.Add(vm);
            }
            if (packages.Count == 0 && error != null) Error = error;
            _loaded = true;
            Apply();
            OnPropertyChanged(nameof(BloatCount));
            StatusText = "";
        }
        catch (Exception ex)
        {
            Error = ex.Message;
        }
        finally { IsBusy = false; }
    }

    private void ItemChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppxItemViewModel.IsSelected)) UpdateSelection();
    }

    private bool _sync;
    private void UpdateSelection()
    {
        if (_sync) return;
        _sync = true;
        try
        {
            SelectedCount = Items.Count(i => i.IsSelected);
            var visible = View.Cast<AppxItemViewModel>().ToList();
            int sel = visible.Count(v => v.IsSelected);
            AllSelected = visible.Count == 0 || sel == 0 ? false : sel == visible.Count ? true : null;
        }
        finally { _sync = false; }
        RemoveSelectedCommand.NotifyCanExecuteChanged();
    }

    partial void OnAllSelectedChanged(bool? value)
    {
        if (_sync || value is null) return;
        _sync = true;
        try { foreach (var v in View.Cast<AppxItemViewModel>()) v.IsSelected = value.Value && v.IsRemovable; }
        finally { _sync = false; }
        UpdateSelection();
    }

    [RelayCommand]
    private void SelectBloatware()
    {
        _sync = true;
        try { foreach (var v in View.Cast<AppxItemViewModel>()) v.IsSelected = v.IsBloat && v.IsRemovable; }
        finally { _sync = false; }
        UpdateSelection();
    }

    private bool CanRemove() => SelectedCount > 0 && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private async Task RemoveSelectedAsync()
    {
        var targets = Items.Where(i => i.IsSelected).ToList();
        if (targets.Count == 0) return;
        bool allUsers = AllUsers;
        bool removeProvisioned = AlsoRemoveProvisioned && IsElevated;
        var names = string.Join("\n", targets.Take(12).Select(t => "  • " + t.Name)) + (targets.Count > 12 ? $"\n  … and {targets.Count - 12} more" : "");
        if (!Dialogs.Confirm($"Remove {targets.Count} Windows app(s)?\n\n{names}\n\nStore apps can be reinstalled from the Microsoft Store." +
                             (allUsers ? "\n\nRemoval applies to all user accounts." : "\n\nRemoval applies to the current user account.") +
                             (removeProvisioned ? "\n\nProvisioned copies will also be removed so they do not return for new user accounts." : ""), destructive: true))
            return;

        IsBusy = true;
        _lastStatuses.Clear();
        OperationResultsText = "";
        var results = new List<string>();
        var removed = new List<(AppxItemViewModel App, Guid HistoryId, DateTime Timestamp, string Note, bool FullySucceeded)>();
        var withLeftovers = new List<RemovedWindowsApp>();
        int ok = 0, fail = 0;
        try
        {
            foreach (var t in targets)
            {
                StatusText = $"Removing {t.Name}…";
                t.Status = "Removing…";
                bool success;
                // The app itself is gone, whatever the optional removal of its provisioned copy does afterwards.
                bool appRemoved = false;
                string msg;
                try
                {
                    (success, msg) = await _services.Appx.RemoveAsync(t.Info, allUsers, CancellationToken.None);
                    appRemoved = success;
                    if (success && removeProvisioned && !t.Info.IsFramework)
                    {
                        var (provisionedOk, pmsg) = await _services.Appx.RemoveProvisionedAsync(t.Info, CancellationToken.None);
                        msg += " " + pmsg;
                        success &= provisionedOk;
                    }
                }
                catch (Exception ex) { success = false; msg = "Failed: " + ex.Message; }
                t.Status = msg;
                _lastStatuses[t.Info.PackageFullName] = msg;
                results.Add(t.Name + ": " + msg);
                OperationResultsText = string.Join(Environment.NewLine, results);
                if (success) ok++; else fail++;
                var entry = new UninstallHistoryEntry
                {
                    ProgramName = t.Name, Publisher = t.Publisher, Version = t.Version, Method = UninstallMethod.Standard,
                    Succeeded = success, Notes = "Windows app: " + msg, InstallLocation = t.Info.InstallLocation,
                };
                _services.History.Add(entry);
                // Frameworks are shared by other apps and keep no data of their own: nothing to search for.
                if (appRemoved && !t.Info.IsFramework) removed.Add((t, entry.Id, entry.Timestamp, msg, success));
            }
            StatusText = $"Removed {ok} app(s)" + (fail > 0 ? $", {fail} failed." : ".");

            // Windows removed the app. What it left behind (data folders, settings keys) is searched now and shown for review.
            bool everyAccount = allUsers && IsElevated;
            foreach (var (app, historyId, timestamp, note, fullySucceeded) in removed)
            {
                StatusText = $"Searching for leftovers of {app.Name}…";
                try
                {
                    var scan = await _services.Scanner.ScanAsync(LeftoverScanner.FingerprintForAppx(app.Info), WindowsAppScanOptions(everyAccount), null, CancellationToken.None);
                    Log.Info($"Windows app {app.Info.PackageFullName}: {scan.Items.Count} leftover item(s) found.");
                    if (scan.Items.Count == 0) continue;
                    withLeftovers.Add(new RemovedWindowsApp(new InstalledProgram
                    {
                        Id = "appx:" + app.Info.PackageFullName, DisplayName = app.Name, KeyName = app.Info.PackageFullName, Scope = RegistryScope.User,
                        RegistryPath = "", Publisher = app.Publisher, DisplayVersion = app.Info.Version,
                    }, scan, historyId, timestamp, note, fullySucceeded));
                }
                catch (Exception ex)
                {
                    Log.Warn($"Leftover search for Windows app {app.Info.PackageFullName} failed: {ex.Message}");
                    results.Add(app.Name + ": the leftover search did not finish – " + ex.Message);
                    OperationResultsText = string.Join(Environment.NewLine, results);
                }
            }
        }
        finally
        {
            IsBusy = false;
        }
        await RefreshAsync();
        StatusText = $"Completed {ok} app removal(s)" + (fail > 0 ? $", {fail} need attention - see Last removal results." : ".");
        if (withLeftovers.Count > 0)
        {
            var wizard = UninstallWizardViewModel.ForRemovedWindowsApps(_services, withLeftovers);
            var window = new Views.UninstallWizardWindow { DataContext = wizard, Owner = System.Windows.Application.Current.MainWindow };
            window.ShowDialog();
        }
        else if (removed.Count > 0) StatusText += " No leftovers were found.";
    }

    /// <summary>
    /// Removed for every account (administrator): machine-wide places and all profiles are searched. Removed for this
    /// account only: other accounts may still use the app, so only this user's AppData and registry are searched.
    /// A Windows app registers no services, scheduled tasks or shortcuts that outlive it.
    /// </summary>
    private LeftoverScanOptions WindowsAppScanOptions(bool everyAccount) => new()
    {
        ScanAllUserProfiles = everyAccount && _services.Settings.Current.ScanAllUserProfiles,
        UserScopeOnly = !everyAccount,
        ScanServices = false,
        ScanScheduledTasks = false,
        ScanShortcuts = false,
    };

    [RelayCommand]
    private void OpenInstallFolder(AppxItemViewModel? item) => Dialogs.OpenFolder((item ?? SelectedItem)?.Info.InstallLocation);

    [RelayCommand]
    private void OpenInStore(AppxItemViewModel? item)
    {
        var t = item ?? SelectedItem;
        if (t?.Info.PackageFamilyName is { } pfn) Dialogs.OpenUrl("ms-windows-store://pdp/?PFN=" + pfn);
    }

    [RelayCommand]
    private void CopyPackageName(AppxItemViewModel? item) => Dialogs.CopyToClipboard((item ?? SelectedItem)?.Info.PackageFullName);
}
