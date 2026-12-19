using System.Text.Json;
using Evict.Core.Models;
using Evict.Core.Services;
using Xunit;

namespace Evict.Core.Tests;

public sealed class SoftwareUpdateExclusionsTests
{
    private static UpgradablePackage Package(string id = "Example.App", string? source = "winget", string version = "2.0") =>
        new() { Id = id, Name = "Example", Source = source, AvailableVersion = version };

    [Fact]
    public void ExclusionSurvivesSettingsRoundTripAndFutureVersions()
    {
        var settings = new AppSettings { SoftwareUpdateExclusions = SoftwareUpdateExclusion.Add([], [Package()]) };
        var loaded = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        Assert.Empty(SoftwareUpdateExclusion.Visible([Package(version: "3.0")], loaded.SoftwareUpdateExclusions));
    }

    [Fact]
    public void SamePackageIdFromAnotherSourceIsStillVisible()
    {
        var exclusions = SoftwareUpdateExclusion.Add([], [Package()]);
        Assert.Single(SoftwareUpdateExclusion.Visible([Package(source: "msstore")], exclusions));
    }

    [Fact]
    public void PackageIdentityIgnoresCaseAndSurroundingWhitespace()
    {
        var exclusions = SoftwareUpdateExclusion.Add([], [Package()]);
        Assert.Empty(SoftwareUpdateExclusion.Visible([Package(" example.app ", " WINGET ")], exclusions));
        Assert.Single(SoftwareUpdateExclusion.Add(exclusions, [Package("EXAMPLE.APP", "WINGET")]));
    }

    [Fact]
    public void MissingAndEmptySourcesRepresentTheSameIdentity()
    {
        var exclusions = SoftwareUpdateExclusion.Add([], [Package(source: null)]);
        Assert.Empty(SoftwareUpdateExclusion.Visible([Package(source: "")], exclusions));
        Assert.Single(SoftwareUpdateExclusion.Visible([Package(source: "winget")], exclusions));
    }

    [Fact]
    public void RestoringOnePackageKeepsTheOtherExcluded()
    {
        var packages = new[] { Package(), Package("Other.App") };
        var exclusions = SoftwareUpdateExclusion.Add([], packages);
        exclusions.RemoveAll(e => e.Matches(packages[0]));
        Assert.Equal("Example.App", Assert.Single(SoftwareUpdateExclusion.Visible(packages, exclusions)).Id);
    }

    [Fact]
    public void RestoringAllReturnsOnlyCurrentlyAvailablePackages()
    {
        var current = new[] { Package() };
        var exclusions = SoftwareUpdateExclusion.Add([], [Package(), Package("Removed.App")]);
        exclusions.Clear();
        Assert.Same(current[0], Assert.Single(SoftwareUpdateExclusion.Visible(current, exclusions)));
    }

    [Fact]
    public void OnlyFinalFailuresFromTheCurrentBatchAreExcluded()
    {
        var batch = Enum.GetValues<SoftwareUpdateOutcome>()
            .Select(outcome => (Package(outcome.ToString()), outcome));
        var added = Assert.Single(SoftwareUpdateExclusion.AddFailures([], batch));
        Assert.Equal("Failed", added.Id);
        Assert.True(added.AutoExcluded);
        Assert.Equal("Update failed", added.Reason);
    }

    [Fact]
    public void AllFailedBatchPreservesManualEntriesAndDeduplicatesByPackageAndSource()
    {
        var manual = SoftwareUpdateExclusion.Add([], [Package()]);
        var failed = new[] { Package(), Package(source: "scoop"), Package(source: " SCOOP "),
            Package("Other.App", "chocolatey"), Package("Other.App", "msstore") };
        var result = SoftwareUpdateExclusion.AddFailures(manual, failed.Select(p => (p, SoftwareUpdateOutcome.Failed)));

        Assert.Single(manual);
        Assert.Equal(4, result.Count);
        Assert.Same(manual[0], result[0]);
        Assert.False(result[0].AutoExcluded);
        Assert.Equal("Manual", result[0].Reason);
        Assert.All(result.Skip(1), e => Assert.True(e.AutoExcluded));
        Assert.Empty(SoftwareUpdateExclusion.Visible(failed, result));
        Assert.Single(SoftwareUpdateExclusion.Visible([Package(source: "msstore")], result));
    }

    [Fact]
    public void AutoExclusionSurvivesRestartAndRestoringDoesNotReplayOldFailures()
    {
        var settings = new AppSettings
        {
            SoftwareUpdateExclusions = SoftwareUpdateExclusion.AddFailures([],
                [(Package(source: ""), SoftwareUpdateOutcome.Failed)])
        };
        var loaded = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        var exclusion = Assert.Single(loaded.SoftwareUpdateExclusions);
        Assert.True(exclusion.AutoExcluded);
        var later = Package(source: null, version: "3.0");
        Assert.Empty(SoftwareUpdateExclusion.Visible([later], loaded.SoftwareUpdateExclusions));
        Assert.Single(SoftwareUpdateExclusion.Visible([Package()], loaded.SoftwareUpdateExclusions));

        loaded.SoftwareUpdateExclusions.Remove(exclusion);
        var next = SoftwareUpdateExclusion.AddFailures(loaded.SoftwareUpdateExclusions,
            [(later, SoftwareUpdateOutcome.Updated)]);
        Assert.Same(later, Assert.Single(SoftwareUpdateExclusion.Visible([later], next)));
    }

    [Fact]
    public void OlderManualEntriesStayManualAndAutomaticExclusionStartsEnabled()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""
            {"SoftwareUpdateExclusions":[{"Id":"Example.App","Name":"Example","Source":"winget"}]}
            """)!;
        Assert.True(settings.AutoExcludeFailedUpdates);
        Assert.False(Assert.Single(settings.SoftwareUpdateExclusions).AutoExcluded);
    }

    [Fact]
    public void OlderSettingsStartWithoutExclusions()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("{\"ParallelUpdates\":2}")!;
        Assert.Empty(settings.SoftwareUpdateExclusions);
        Assert.Equal(2, settings.ParallelUpdates);
    }
}
