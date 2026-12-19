using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Evict.Core.Services;

namespace Evict.App.ViewModels;

public sealed partial class UpgradeItemViewModel
{
    // Use the icon that Apps already caches without launching another inventory scan.
    public ProgramItemViewModel? Program { get; init; }
    public bool IsDuplicate { get; init; }
    public string SourceLabel => FormatSource(Source);
    public static string FormatSource(string? source) => source?.Trim().ToLowerInvariant() switch
    {
        null or "" or "winget" => "WinGet",
        "msstore" => "Microsoft Store",
        "chocolatey" => "Chocolatey",
        "scoop" => "Scoop",
        _ => source,
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusKind))]
    [NotifyPropertyChangedFor(nameof(StatusLabel))]
    private SoftwareUpdateOutcome? _outcome;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusLabel))]
    private DateTime? _attemptDate;

    public string StatusKind => Outcome switch
    {
        SoftwareUpdateOutcome.Running => "Updating",
        SoftwareUpdateOutcome.UpdatedRestartNeeded => "Restart",
        null => IsDuplicate ? "Review" : "Ready",
        _ => Outcome.ToString()!,
    };
    public string StatusLabel => AttemptDate is { } date
        ? StatusKind + " · " + date.ToString("d MMM", CultureInfo.CurrentCulture)
        : StatusKind == "Restart" ? "Restart needed" : StatusKind;

    internal void ApplyHistory(SoftwareUpdateHistoryEntry? last, DateTime now)
    {
        LastHistoryId = last?.Id;
        LastResultNote = SoftwareUpdateHistory.LastResultNote(last, now);
        AttemptDate = HasLastResultNote ? last?.StartedUtc.ToLocalTime() : null;
        // A previous successful update must not mark a newer available version as installed.
        if (Outcome is not (SoftwareUpdateOutcome.Updated or SoftwareUpdateOutcome.UpdatedRestartNeeded))
            Outcome = HasLastResultNote ? last?.Outcome : null;
    }
}

public sealed partial class SoftwareUpdaterViewModel
{
    private const string AllSources = "All sources";
    private const string AllStatuses = "All statuses";
    public IReadOnlyList<string> SourceOptions { get; } = [AllSources, "WinGet", "Microsoft Store", "Chocolatey", "Scoop"];
    public IReadOnlyList<string> StatusOptions { get; } =
        [AllStatuses, "Ready", "Failed", "Interrupted", "Cancelled", "Review", "Waiting", "Updating", "Updated", "Restart"];
    public ICollectionView AvailableView { get; }
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _sourceFilter = AllSources;
    [ObservableProperty] private string _statusFilter = AllStatuses;
    [ObservableProperty] private bool _isListExpanded;
    [ObservableProperty] private bool _isOutputOpen;
    [ObservableProperty] private string? _activityMessage;

    public bool IsFiltered => SourceFilter != AllSources || StatusFilter != AllStatuses;
    public bool HasFilters => IsFiltered || !string.IsNullOrWhiteSpace(SearchText);
    public bool HasNoMatches => Items.Count > 0 && VisibleCount == 0;
    public int VisibleCount => AvailableView.Cast<UpgradeItemViewModel>().Count();
    public bool HasSelection => SelectedCount > 0;
    public string UpdateButtonText => SelectedCount switch
    {
        0 => "Update selected",
        1 => "Update 1 program",
        _ => $"Update {SelectedCount} programs",
    };

    // Hidden rows retain their check state. Both destructive and update actions use the
    // same visible selection as the footer, even if a filter is active during a rescan.
    private IEnumerable<UpgradeItemViewModel> SelectedVisible =>
        AvailableView.Cast<UpgradeItemViewModel>().Where(i => i.IsSelected);

    private bool _changingSelection;
    public bool? AllVisibleSelected
    {
        get => SelectedCount == 0 ? false : SelectedCount == VisibleCount ? true : null;
        set
        {
            if (value is { } check) SetSelection(AvailableView.Cast<UpgradeItemViewModel>(), check);
        }
    }

    private void SetSelection(IEnumerable<UpgradeItemViewModel> rows, bool check)
    {
        if (!CanEditSelection || _changingSelection) return;
        _changingSelection = true;
        try { foreach (var row in rows) row.IsSelected = check; }
        finally { _changingSelection = false; }
        UpdateSelection();
    }

    private bool MatchesAvailable(object row)
    {
        if (row is not UpgradeItemViewModel item) return false;
        if (SourceFilter != AllSources && item.SourceLabel != SourceFilter) return false;
        if (StatusFilter != AllStatuses && item.StatusKind != StatusFilter) return false;
        if (string.IsNullOrWhiteSpace(SearchText)) return true;
        var text = SearchText.Trim();
        bool Matches(string value) => value.Contains(text, StringComparison.OrdinalIgnoreCase);
        return Matches(item.Name) || Matches(item.Id) || Matches(item.Installed) || Matches(item.Available)
            || Matches(item.Source) || Matches(item.SourceLabel) || Matches(item.StatusLabel);
    }

    partial void OnSearchTextChanged(string value) => RefreshAvailable();
    partial void OnSourceFilterChanged(string value) => RefreshAvailable();
    partial void OnStatusFilterChanged(string value) => RefreshAvailable();
    partial void OnStatusTextChanged(string value) => ActivityMessage = value;

    private void RefreshAvailable()
    {
        AvailableView.Refresh();
        OnPropertyChanged(nameof(IsFiltered));
        OnPropertyChanged(nameof(HasFilters));
        UpdateSelection();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        SearchText = "";
        SourceFilter = AllSources;
        StatusFilter = AllStatuses;
    }

    [RelayCommand] private void ToggleExpand() => IsListExpanded = !IsListExpanded;
    [RelayCommand] private void ToggleOutput() => IsOutputOpen = !IsOutputOpen;

    [RelayCommand(CanExecute = nameof(CanEditSelection))]
    private void ExcludeItem(UpgradeItemViewModel? item)
    {
        if (item is null || !CanEditSelection || !AvailableView.Contains(item)) return;
        SaveExclusions(SoftwareUpdateExclusion.Add(Exclusions, [item.Package]));
    }
}
