using System.Text.Json.Serialization;
using Evict.Core.Models;

namespace Evict.Core.Services;

/// <summary>A persistent exclusion follows a package across versions, but never across sources.</summary>
public sealed record SoftwareUpdateExclusion(string Id, string Name, string? Source)
{
    public bool AutoExcluded { get; init; }
    [JsonIgnore] public string Reason => AutoExcluded ? "Update failed" : "Manual";

    public bool Matches(UpgradablePackage package) => Matches(package.Id, package.Source);
    public bool Matches(string id, string? source) =>
        string.Equals(Id.Trim(), id.Trim(), StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Source?.Trim() ?? "", source?.Trim() ?? "", StringComparison.OrdinalIgnoreCase);

    public static List<SoftwareUpdateExclusion> Add(IEnumerable<SoftwareUpdateExclusion> exclusions,
        IEnumerable<UpgradablePackage> packages) => Add(exclusions, packages, automatic: false);

    /// <summary>Use only the just-completed batch. Replaying history would undo a user's restore.</summary>
    public static List<SoftwareUpdateExclusion> AddFailures(IEnumerable<SoftwareUpdateExclusion> exclusions,
        IEnumerable<(UpgradablePackage Package, SoftwareUpdateOutcome Outcome)> results) =>
        Add(exclusions, results.Where(r => r.Outcome == SoftwareUpdateOutcome.Failed).Select(r => r.Package), automatic: true);

    private static List<SoftwareUpdateExclusion> Add(IEnumerable<SoftwareUpdateExclusion> exclusions,
        IEnumerable<UpgradablePackage> packages, bool automatic)
    {
        var result = exclusions.ToList();
        foreach (var package in packages)
            if (!result.Any(e => e.Matches(package)))
                result.Add(new(package.Id, package.Name, package.Source) { AutoExcluded = automatic });
        return result;
    }

    public static IEnumerable<UpgradablePackage> Visible(IEnumerable<UpgradablePackage> packages,
        IEnumerable<SoftwareUpdateExclusion> exclusions) =>
        packages.Where(p => !exclusions.Any(e => e.Matches(p)));
}
