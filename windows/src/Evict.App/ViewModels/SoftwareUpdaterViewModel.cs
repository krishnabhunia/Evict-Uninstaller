using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Evict.App.Services;
using Evict.Core.Models;
using Evict.Core.Services;

namespace Evict.App.ViewModels;

public sealed partial class UpgradeItemViewModel : ObservableObject
{
    public UpgradeItemViewModel(UpgradablePackage pkg) => Package = pkg;
    public UpgradablePackage Package { get; }
    [ObservableProperty] private bool _isSelected = true;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _isUpdating;
    /// <summary>"Failed today 16:41 — why?" from the update history (design SH1·2); empty when there is nothing to say.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastResultNote))]
    private string _lastResultNote = "";
    public bool HasLastResultNote => LastResultNote.Length > 0;
    public Guid? LastHistoryId { get; set; }
    public string Name => Package.Name;
    public string Id => Package.Id;
    public string Installed => Package.InstalledVersion ?? "—";
    public string Available => Package.AvailableVersion ?? "—";
    public string Source => Package.Source ?? "";
    public string OutputLabel => $"{Name} · {SourceLabel}";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputCommand))]
    private string? _commandPreview;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputCommand))]
    private string? _runCommand;
    public string? OutputCommand => RunCommand ?? CommandPreview;
    [ObservableProperty] private string? _terminal;
    public ObservableCollection<string> OutputLines { get; } = new();
}

public sealed partial class SoftwareUpdaterViewModel : ObservableObject, IActivatable
{
    private readonly AppServices _services;
    private readonly ProgramsViewModel? _programs;
    private bool _loaded;
    private IReadOnlyList<UpgradablePackage> _lastPackages = Array.Empty<UpgradablePackage>();
    public ObservableCollection<SoftwareUpdateExclusion> Exclusions { get; } = new();
    public string ExclusionsLabel => $"Excluded software ({Exclusions.Count})";
    public bool CanEditSelection => !IsBusy && !IsUpdating;
    [ObservableProperty] private string? _exclusionError;

    public string AutoExclusionNote => Exclusions.Count(e => e.AutoExcluded) switch
    {
        0 => "",
        1 => "1 program excluded after a failed update",
        var count => $"{count} programs excluded after failed updates",
    };

    public bool AutoExcludeFailedUpdates
    {
        get => _services.Settings.Current.AutoExcludeFailedUpdates;
        set
        {
            if (!CanEditSelection || value == AutoExcludeFailedUpdates) return;
            ExclusionError = _services.Settings.TrySaveUpdateExclusions(Exclusions.ToList(), value)
                ? null : "Could not save the setting. The previous setting still applies.";
            OnPropertyChanged();
        }
    }

    private CancellationTokenSource? _cts;

    public SoftwareUpdaterViewModel(AppServices services, ProgramsViewModel? programs = null)
    {
        _services = services;
        _programs = programs;
        AvailableView = new ListCollectionView(Items) { Filter = MatchesAvailable };
        UpdaterAvailable = _services.SoftwareUpdates.IsAvailable;
        foreach (var exclusion in services.Settings.Current.SoftwareUpdateExclusions ?? new())
            Exclusions.Add(exclusion);
        HookHistory();
    }

    public ObservableCollection<UpgradeItemViewModel> Items { get; } = new();
    // Retain the run's own package objects after rescanning, even when a successful
    // update or an exclusion removes the program from Available.
    [ObservableProperty] private IReadOnlyList<UpgradeItemViewModel> _outputPrograms = [];
    [ObservableProperty] private UpgradeItemViewModel? _outputProgram;
    private bool _hasRun;
    public string OutputCaption => IsUpdating ? "Updating now" : _hasRun ? "Last update run" : "Selected programs";
    public ObservableCollection<string> LogLines { get; } = new();

    private void RefreshOutputPreview()
    {
        if (_hasRun || !IsOutputOpen) return;
        OutputPrograms = SelectedVisible.ToList();
        OutputProgram = OutputPrograms.FirstOrDefault();
    }

    partial void OnIsOutputOpenChanged(bool value) => RefreshOutputPreview();

    partial void OnIncludeUnknownChanged(bool value)
    {
        foreach (var item in Items) item.CommandPreview = WingetService.PreviewUpgradeCommand(item.Package, value);
    }

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isUpdating;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string? _scanWarning;
    [ObservableProperty] private bool _updaterAvailable;
    [ObservableProperty] private bool _includeUnknown;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(UpdateButtonText))]
    private int _selectedCount;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private DateTime? _lastChecked;

    public string Summary => IsBusy ? "Checking for updates." : Error != null ? "Updates could not be checked."
        : Items.Count == 0 ? (LastChecked is null ? "Not checked yet." : ScanWarning is not null
            ? "No updates found in the sources checked successfully."
            : Exclusions.Count > 0 ? "No updates available outside your exclusions." : "Everything is up to date.") : $"{Items.Count} update(s) available";

    /// <summary>How many updates run concurrently (setting). MSI-based installers still serialise themselves; WinGet retries those.</summary>
    public IReadOnlyList<KeyValuePair<int, string>> ParallelOptions { get; } = new[]
    {
        new KeyValuePair<int, string>(1, "1 at a time"),
        new KeyValuePair<int, string>(2, "2 at a time"),
        new KeyValuePair<int, string>(3, "3 at a time"),
        new KeyValuePair<int, string>(4, "4 at a time"),
        new KeyValuePair<int, string>(6, "6 at a time"),
    };
    public int ParallelUpdates
    {
        get => Math.Clamp(_services.Settings.Current.ParallelUpdates, 1, 6);
        set { _services.Settings.Current.ParallelUpdates = Math.Clamp(value, 1, 6); _services.Settings.Save(); OnPropertyChanged(); }
    }
    [ObservableProperty] private int _doneCount;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private double _overallProgress;
    public string LastCheckedText => LastChecked is { } d ? "Last checked " + ProgramItemViewModel.Relative(d) : "";

    public void OnActivated()
    {
        UpdaterAvailable = _services.SoftwareUpdates.IsAvailable;
        if (!_loaded && UpdaterAvailable) _ = CheckAsync();
    }

    partial void OnIsBusyChanged(bool value) { RefreshCommands(); OnPropertyChanged(nameof(Summary)); }
    partial void OnIsUpdatingChanged(bool value)
    {
        RefreshCommands();
        OnPropertyChanged(nameof(OutputCaption));
    }

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(CanEditSelection));
        OnPropertyChanged(nameof(CanRetrySelected));
        UpdateSelectedCommand.NotifyCanExecuteChanged();
        SelectAllCommand.NotifyCanExecuteChanged();
        SelectNoneCommand.NotifyCanExecuteChanged();
        ExcludeSelectedCommand.NotifyCanExecuteChanged();
        ExcludeItemCommand.NotifyCanExecuteChanged();
        ManageExclusionsCommand.NotifyCanExecuteChanged();
    }

    partial void OnErrorChanged(string? value) => OnPropertyChanged(nameof(Summary));
    partial void OnScanWarningChanged(string? value) => OnPropertyChanged(nameof(Summary));

    [RelayCommand]
    public async Task CheckAsync()
    {
        UpdaterAvailable = _services.SoftwareUpdates.IsAvailable;
        if (!UpdaterAvailable || IsBusy || IsUpdating) return;
        IsBusy = true;
        Error = null;
        ScanWarning = null;
        StatusText = "Checking WinGet, Chocolatey and Scoop where installed…";
        try
        {
            var scan = await _services.SoftwareUpdates.GetUpgradesAsync(IncludeUnknown, CancellationToken.None);
            _lastPackages = scan.Packages.ToList();
            RebuildItems();
            Error = scan.Error;
            ScanWarning = scan.Warning;
            if (scan.Error is null) LastChecked = DateTime.Now;
            _loaded = scan.Error is null;
            UpdateSelection();
            StatusText = scan.Warning is null ? $"Checked: {scan.CheckedSources} · comparing a.b.c"
                : "Some sources could not be checked: " + scan.Warning;
        }
        catch (Exception ex) { Error = ex.Message; }
        finally
        {
            IsBusy = false;
            ActivityMessage = null;
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(LastCheckedText));
        }
    }

    private void ItemChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UpgradeItemViewModel.IsSelected) && !_changingSelection)
            UpdateSelection();
        if (e.PropertyName == nameof(UpgradeItemViewModel.StatusLabel)
            && (StatusFilter != AllStatuses || !string.IsNullOrWhiteSpace(SearchText)))
            RefreshAvailable();
    }

    private void UpdateSelection()
    {
        SelectedCount = SelectedVisible.Count();
        RefreshOutputPreview();
        OnPropertyChanged(nameof(AllVisibleSelected));
        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(HasNoMatches));
        UpdateSelectedCommand.NotifyCanExecuteChanged();
        ExcludeSelectedCommand.NotifyCanExecuteChanged();
    }

    private void RebuildItems()
    {
        var previous = Items.ToList();
        foreach (var item in previous) item.PropertyChanged -= ItemChanged;
        Items.Clear();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var installed = _programs?.Items.ToLookup(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase);
        foreach (var package in SoftwareUpdateExclusion.Visible(_lastPackages, Exclusions))
        {
            var old = previous.FirstOrDefault(i => i.Id == package.Id && i.Source == (package.Source ?? ""));
            // WinGet may also list apps installed through another manager. Do not preselect
            // duplicate names and installed versions for simultaneous upgrades.
            var first = seen.Add(package.Name.Trim() + "|" + package.InstalledVersion);
            var matches = installed?[package.Name.Trim()];
            var program = matches?.FirstOrDefault(p => p.Version == package.InstalledVersion)
                ?? matches?.FirstOrDefault();
            var item = new UpgradeItemViewModel(package)
            {
                IsSelected = old?.IsSelected ?? first,
                IsDuplicate = !first,
                CommandPreview = WingetService.PreviewUpgradeCommand(package, IncludeUnknown),
                Program = program,
            };
            program?.EnsureIcon();
            if (!first) item.Status = "Also listed by another source; review before selecting.";
            item.PropertyChanged += ItemChanged;
            Items.Add(item);
        }
        UpdateSelection();
        OnPropertyChanged(nameof(Summary));
        RebuildHistory();
    }

    private bool SaveExclusions(List<SoftwareUpdateExclusion> updated)
    {
        if (!_services.Settings.TrySaveUpdateExclusions(updated, AutoExcludeFailedUpdates))
        {
            ExclusionError = "Could not save exclusions. The list is unchanged. Check that Evict's settings folder is writable.";
            return false;
        }
        ExclusionError = null;
        Exclusions.Clear();
        foreach (var exclusion in updated) Exclusions.Add(exclusion);
        OnPropertyChanged(nameof(ExclusionsLabel));
        OnPropertyChanged(nameof(AutoExclusionNote));
        RebuildItems();
        return true;
    }

    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private void ExcludeSelected()
    {
        if (!CanUpdate()) return;
        SaveExclusions(SoftwareUpdateExclusion.Add(Exclusions, SelectedVisible.Select(i => i.Package)));
    }

    public bool RestoreExclusions(IEnumerable<SoftwareUpdateExclusion> selected)
    {
        if (!CanEditSelection) return false;
        var restoring = selected.ToHashSet();
        return SaveExclusions(Exclusions.Where(e => !restoring.Contains(e)).ToList());
    }

    [RelayCommand(CanExecute = nameof(CanEditSelection))]
    private void ManageExclusions()
    {
        if (!CanEditSelection) return;
        new Evict.App.Views.SoftwareUpdateExclusionsWindow
        {
            DataContext = this, Owner = System.Windows.Application.Current.MainWindow
        }.ShowDialog();
    }

    private bool CanUpdate() => SelectedCount > 0 && !IsBusy && !IsUpdating;

    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private async Task UpdateSelectedAsync()
    {
        var targets = SelectedVisible.ToList();
        if (targets.Count == 0) return;
        await RunUpdatesAsync(targets, targets.Count == 1 ? "You · Update 1 program" : $"You · Update {targets.Count} programs");
    }

    /// <summary>Runs each package's source manager; every finished result is saved to history (design SH1·4).</summary>
    private async Task RunUpdatesAsync(List<UpgradeItemViewModel> targets, string startedBy)
    {
        if (targets.Count == 0 || IsBusy || IsUpdating) return;
        bool includeUnknown = IncludeUnknown;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        IsUpdating = true;
        ActivityMessage = null;
        _hasRun = true;
        LogLines.Clear();
        OutputPrograms = targets;
        OutputProgram = targets[0];
        int ok = 0;
        TotalCount = targets.Count; DoneCount = 0; OverallProgress = 0;
        int parallel = Math.Min(ParallelUpdates, targets.Count);
        var live = new Dictionary<UpgradeItemViewModel, SoftwareUpdateHistoryEntry>();
        var output = new Dictionary<UpgradeItemViewModel, List<string>>();
        foreach (var t in targets)
        {
            t.OutputLines.Clear();
            t.Terminal = null;
            t.RunCommand = WingetService.PreviewUpgradeCommand(t.Package, includeUnknown);
            t.AttemptDate = null;
            t.Outcome = SoftwareUpdateOutcome.Waiting;
            t.Status = "Waiting…"; t.IsUpdating = false; t.LastResultNote = "";
            var entry = new SoftwareUpdateHistoryEntry
            {
                Name = t.Name, PackageId = t.Id, Source = t.Source,
                FromVersion = t.Package.InstalledVersion, ToVersion = t.Package.AvailableVersion,
                StartedUtc = DateTime.UtcNow, Outcome = SoftwareUpdateOutcome.Waiting, StartedBy = startedBy,
                Message = "Starts when a slot is free.",
            };
            live[t] = entry;
            output[t] = new List<string>();
            _liveEntries[entry.Id] = entry;
        }
        await Task.Run(() => { foreach (var entry in live.Values) _services.UpdateHistory.Add(entry); });
        RebuildHistory();
        StatusText = parallel > 1 ? $"Updating {targets.Count} programs, {parallel} at a time…" : $"Updating {targets.Count} program(s)…";
        var ui = System.Windows.Application.Current.Dispatcher;
        var gate = new SemaphoreSlim(parallel);

        async Task FinishAsync(UpgradeItemViewModel t, bool success, string msg, bool cancelled, bool outcomeKnown = true)
        {
            var entry = live[t];
            await ui.InvokeAsync(() =>
            {
                bool neverStarted = entry.Outcome == SoftwareUpdateOutcome.Waiting;
                var (outcome, message) = SoftwareUpdateHistory.Describe(t.Name, t.Package.InstalledVersion, success, msg, cancelled);
                if (!neverStarted && !outcomeKnown)
                {
                    outcome = SoftwareUpdateOutcome.Interrupted;
                    message = !cancelled && !string.IsNullOrWhiteSpace(msg) ? msg
                    : "The installer result could not be confirmed. Check for updates again before retrying.";
                }
                else if (neverStarted && cancelled) message = "Cancelled before this queued update started.";
                entry.Outcome = outcome;
                t.Outcome = outcome;
                entry.Message = message;
                entry.FinishedUtc = DateTime.UtcNow;
                lock (output[t]) entry.Output = SoftwareUpdateHistory.TrimOutput(output[t]);
                _liveEntries.Remove(entry.Id);
            });
            await Task.Run(() => _services.UpdateHistory.Add(entry));
        }

        App.Background?.SuspendDetection(true);
        try
        {
            var tasks = targets.Select(async t =>
            {
                bool entered = false;
                try
                {
                    await gate.WaitAsync(ct);
                    entered = true;
                    if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                    await ui.InvokeAsync(() =>
                    {
                        t.IsUpdating = true;
                        t.Outcome = SoftwareUpdateOutcome.Running;
                        t.Status = "Updating…";
                        var entry = live[t];
                        entry.StartedUtc = DateTime.UtcNow;
                        entry.Outcome = SoftwareUpdateOutcome.Running;
                        entry.Message = $"{t.Source} is updating it now.";
                        RebuildHistory();
                        StatusText = $"Updating… {DoneCount} of {TotalCount} done, {targets.Count(i => i.IsUpdating)} running";
                    });
                    await Task.Run(() => _services.UpdateHistory.Add(live[t]));
                    var result = await _services.SoftwareUpdates.UpgradeWithResultAsync(t.Package, ct, line =>
                    {
                        if (string.IsNullOrWhiteSpace(line)) return;
                        var clean = line.Trim();
                        if (clean.All(c => c is '-' or '\\' or '|' or '/' or ' ' or '█' or '▒')) return;
                        lock (output[t]) { output[t].Add(clean); if (output[t].Count > 200) output[t].RemoveAt(0); }
                        ui.BeginInvoke(() =>
                        {
                            LogLines.Add($"[{t.Name}] {clean}");
                            if (LogLines.Count > 600) LogLines.RemoveAt(0);
                            t.OutputLines.Add(clean);
                            if (t.OutputLines.Count > 200) t.OutputLines.RemoveAt(0);
                        });
                    }, includeUnknown: includeUnknown, onTerminal: terminal =>
                        ui.BeginInvoke(() => t.Terminal = terminal));
                    bool success = result.Ok;
                    string msg = result.Message;
                    await ui.InvokeAsync(() =>
                    {
                        t.IsUpdating = false;
                        t.Status = msg;
                        if (success) { ok++; t.IsSelected = false; }
                        DoneCount++;
                        OverallProgress = 100.0 * DoneCount / Math.Max(1, TotalCount);
                        StatusText = $"Updating… {DoneCount} of {TotalCount} done, {targets.Count(i => i.IsUpdating)} running";
                    });
                    await FinishAsync(t, success, msg, cancelled: result.Cancelled, outcomeKnown: result.OutcomeKnown);
                }
                catch (OperationCanceledException)
                {
                    await ui.InvokeAsync(() => { t.IsUpdating = false; t.Status = "Cancelled."; DoneCount++; OverallProgress = 100.0 * DoneCount / Math.Max(1, TotalCount); });
                    await FinishAsync(t, false, "Cancelled.", cancelled: true, outcomeKnown: false);
                }
                catch (Exception ex)
                {
                    await ui.InvokeAsync(() => { t.IsUpdating = false; t.Status = "Failed: " + ex.Message; DoneCount++; OverallProgress = 100.0 * DoneCount / Math.Max(1, TotalCount); });
                    await FinishAsync(t, false, ex.Message, false, outcomeKnown: false);
                }
                finally { if (entered) gate.Release(); }
            }).ToList();
            await Task.WhenAll(tasks);

            // Apply the final outcomes once on the UI thread, before any post-update scan.
            // Exclusions use the original package identity, including a blank source.
            if (AutoExcludeFailedUpdates)
            {
                var updated = SoftwareUpdateExclusion.AddFailures(Exclusions,
                    targets.Select(t => (t.Package, live[t].Outcome)));
                if (updated.Count > Exclusions.Count) SaveExclusions(updated);
            }
            StatusText = SoftwareUpdateHistory.Summary(live.Values.ToList()) ?? "No update results were recorded.";
        }
        catch (OperationCanceledException) { StatusText = "Cancelled."; }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            gate.Dispose();
            IsUpdating = false;
            foreach (var t in Items) t.IsUpdating = false;
            foreach (var t in targets) _liveEntries.Remove(live[t].Id);
            App.Background?.SuspendDetection(false);
            RebuildHistory();
        }
        var resultSummary = StatusText;
        if (ok > 0) await CheckAsync();
        ActivityMessage = resultSummary;
    }

    [RelayCommand]
    private void CancelUpdate()
    {
        if (!IsUpdating || _cts is null) return;
        if (Dialogs.Confirm("Cancel the remaining updates?\n\nQueued updates will be cancelled. An installer already running may continue outside Evict; its result will be shown as Interrupted until checked again."))
            _cts?.Cancel();
    }

    [RelayCommand(CanExecute = nameof(CanEditSelection))]
    private void SelectAll() => SetSelection(AvailableView.Cast<UpgradeItemViewModel>(), true);

    [RelayCommand(CanExecute = nameof(CanEditSelection))]
    private void SelectNone() => SetSelection(Items, false);

    [RelayCommand]
    private void InstallWinget() => Dialogs.OpenUrl("ms-windows-store://pdp/?ProductId=9NBLGGH4NNS1");

    [RelayCommand]
    private void OpenPackagePage(UpgradeItemViewModel? item)
    {
        if (item is null) return;
        var page = item.Source.ToLowerInvariant() switch
        {
            "chocolatey" => "https://community.chocolatey.org/packages/" + Uri.EscapeDataString(item.Id),
            "scoop" => "https://github.com/search?q=" + Uri.EscapeDataString("repo:ScoopInstaller/Main " + item.Id),
            "msstore" => "https://apps.microsoft.com/",
            _ => "https://winget.run/pkg/" + item.Id.Replace('.', '/'),
        };
        Dialogs.OpenUrl(page);
    }
}
