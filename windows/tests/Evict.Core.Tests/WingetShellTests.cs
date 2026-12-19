using System.ComponentModel;
using System.Diagnostics;
using Evict.Core.Models;
using Evict.Core.Services;
using Xunit;

namespace Evict.Core.Tests;

public sealed class WingetShellTests
{
    private const string Id = "Fixture.App_x64-2+";
    private const string NotStarted = "EVICT_WINGET_NOT_STARTED";
    private static readonly string Target = Path.GetFullPath("Evict's folder & tools/winget.exe");
    private static readonly ProcessResult Missing = new() { StartErrorCode = 2, ExitCode = -1 };

    private static UpgradablePackage Package(string id = Id, string source = "winget") => new()
    {
        Name = "Fixture", Id = id, Source = source, InstalledVersion = "1.0.0", AvailableVersion = "2.3.4",
    };

    private static string Table(string version = "2.3.4", string id = Id, string source = "winget") =>
        $"{"Name",-12}{"Id",-24}{"Version",-14}Source\n" + new string('-', 58) + "\n"
        + $"{"Fixture",-12}{id,-24}{version,-14}{source}\n";

    private sealed class Fake
    {
        public List<ProcessStartInfo> Shells { get; } = [];
        public List<(string Exe, string Args)> Checks { get; } = [];
        public List<string> Log { get; } = [];
        public ProcessResult Verification { get; init; } = new() { StdOut = Table() };
        public Func<int, ProcessResult> OnLaunch { get; init; } = _ => new();

        public Task<WingetUpgradeResult> Run(UpgradablePackage? pkg = null, CancellationToken ct = default)
        {
            var service = new WingetService(() => Target, (exe, args, _, _, _) =>
            {
                Checks.Add((exe, args));
                return Task.FromResult(Verification);
            }, (shell, _, _, _) =>
            {
                Shells.Add(shell);
                return Task.FromResult(OnLaunch(Shells.Count));
            });
            return service.UpgradeWithResultAsync(pkg ?? Package(), ct, Log.Add);
        }
    }

    [Fact]
    public async Task InstallerBusyAfterCmdDoesNotLaunchAnotherShell()
    {
        var fake = new Fake { OnLaunch = n => n == 1 ? Missing : new ProcessResult { ExitCode = 1618 } };
        var result = await fake.Run().WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(result.Ok);
        Assert.Equal(2, fake.Shells.Count);
    }

    [Fact]
    public async Task PowerShellReceivesExactTargetAsDataAndChecksInstalledVersionOnce()
    {
        var fake = new Fake();
        var result = await fake.Run();
        Assert.True(result.Ok);
        Assert.Contains(fake.Log, line => line.Contains("2.3.4") && line.Contains("confirmed"));
        var ps = Assert.Single(fake.Shells);
        Assert.Equal("powershell.exe", Path.GetFileName(ps.FileName), ignoreCase: true);
        if (OperatingSystem.IsWindows()) Assert.True(Path.IsPathFullyQualified(ps.FileName));
        Assert.False(ps.UseShellExecute);
        Assert.Contains("-NoProfile", ps.Arguments);
        Assert.Contains("-NonInteractive", ps.Arguments);
        Assert.DoesNotContain(Id, ps.Arguments);
        Assert.DoesNotContain(Target, ps.Arguments);
        Assert.Equal(Target, ps.Environment["EVICT_WINGET"]);
        var args = $"upgrade --id \"{Id}\" --exact --silent --accept-package-agreements --accept-source-agreements --disable-interactivity --source \"winget\"";
        Assert.Equal(args, ps.Environment["EVICT_ARGS"]);
        Assert.Equal("winget " + args, WingetService.PreviewUpgradeCommand(Package()));
        Assert.Contains(fake.Log, line => line.Contains("PowerShell"));
        Assert.Contains(fake.Log, line => line.Contains(args));
        var check = Assert.Single(fake.Checks);
        Assert.Equal(Target, check.Exe);
        Assert.StartsWith($"list --id \"{Id}\" --exact", check.Args);
        Assert.Contains("--source \"winget\"", check.Args);
        Assert.Contains("--disable-interactivity", check.Args);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfirmedPreLaunchFailureUsesCmdOnceWithIdenticalTarget(bool missingPowerShell)
    {
        var preLaunch = missingPowerShell ? Missing : new ProcessResult { ExitCode = 9009, StdErr = NotStarted + "\r\n" };
        var fake = new Fake
        {
            OnLaunch = n => n == 1 ? preLaunch : new(),
            Verification = new() { StdOut = Table(source: "msstore") },
        };
        Assert.True((await fake.Run(Package(source: "msstore"))).Ok);
        Assert.Equal(2, fake.Shells.Count);
        var cmd = fake.Shells[1];
        Assert.Equal("cmd.exe", Path.GetFileName(cmd.FileName), ignoreCase: true);
        if (OperatingSystem.IsWindows()) Assert.True(Path.IsPathFullyQualified(cmd.FileName));
        Assert.Equal(Target, cmd.Environment["EVICT_WINGET"]);
        Assert.Equal(fake.Shells[0].Environment["EVICT_ARGS"], cmd.Environment["EVICT_ARGS"]);
        Assert.Contains("--source \"msstore\"", cmd.Environment["EVICT_ARGS"]);
        Assert.DoesNotContain(Target, cmd.Arguments);
        Assert.DoesNotContain(Id, cmd.Arguments);
        Assert.Contains(fake.Log, line => line.Contains("Command Prompt"));
        Assert.Single(fake.Checks);
    }

    [Theory]
    [InlineData(0x8A150108, "", "installer failed")]
    [InlineData(0x8A15010C, "", "cancelled")]
    [InlineData(0x8A150109, "", "restart required")]
    [InlineData(9009, "", "")]
    [InlineData(9009, "installing", NotStarted)]
    [InlineData(1, "", NotStarted)]
    public async Task WinGetExitCannotTriggerSecondInstaller(uint code, string output, string error)
    {
        var fake = new Fake { OnLaunch = _ => new() { ExitCode = unchecked((int)code), StdOut = output, StdErr = error } };
        var result = await fake.Run();
        Assert.Single(fake.Shells);
        Assert.Empty(fake.Checks);
        Assert.Equal(code == 0x8A150109, result.Ok);
        Assert.Equal(code == 0x8A15010C, result.Cancelled);
        if (code == 0x8A150108) Assert.Contains("0x8A150108", result.Message);
    }

    [Theory]
    [InlineData("access")]
    [InlineData("policy")]
    [InlineData("timeout")]
    [InlineData("uncertain")]
    [InlineData("both missing")]
    public async Task InterruptedOrDeniedExecutionNeverRetriesAnInstaller(string reason)
    {
        var fake = new Fake { OnLaunch = _ => reason switch
        {
            "access" => new() { StartErrorCode = 5, ExitCode = -1 },
            "policy" => new() { StartErrorCode = 1260, ExitCode = -1 },
            "timeout" => new() { TimedOut = true, ExitCode = 9009, StdErr = NotStarted },
            "uncertain" => throw new Win32Exception(2),
            _ => Missing,
        } };
        var result = await fake.Run();
        Assert.False(result.Ok);
        Assert.False(result.OutcomeKnown);
        Assert.Equal(reason == "both missing" ? 2 : 1, fake.Shells.Count);
        Assert.Empty(fake.Checks);
    }

    [Fact]
    public async Task CancellationBetweenAttemptsPreventsCmd()
    {
        using var cts = new CancellationTokenSource();
        var fake = new Fake { OnLaunch = _ => { cts.Cancel(); return Missing; } };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fake.Run(ct: cts.Token));
        Assert.Single(fake.Shells);
        Assert.Empty(fake.Checks);
    }

    [Theory]
    [InlineData("Fixture.App & echo", "winget")]
    [InlineData("Fixture.App\" --all", "winget")]
    [InlineData("Fixture.%VAR%", "msstore")]
    [InlineData("Fixture.App\n", "winget")]
    [InlineData("--all", "winget")]
    [InlineData(Id, "winget|other")]
    [InlineData(Id, "msstore\" --all")]
    [InlineData(Id, "unrecognized")]
    public async Task InvalidPackageDataDoesNotReachAnyProcess(string id, string source)
    {
        var fake = new Fake();
        Assert.Null(WingetService.PreviewUpgradeCommand(Package(id, source)));
        var result = await fake.Run(Package(id, source));
        Assert.False(result.Ok);
        Assert.False(result.OutcomeKnown);
        Assert.Empty(fake.Shells);
        Assert.Empty(fake.Checks);
    }

    [Fact]
    public async Task OldInstalledVersionCannotBeConfirmedByAvailableVersion()
    {
        var fake = new Fake { Verification = new() { StdOut =
            $"{"Name",-12}{"Id",-24}{"Version",-14}{"Available",-14}Source\n" + new string('-', 72) + "\n"
            + $"{"Fixture",-12}{Id,-24}{"1.0.0",-14}{"2.3.4",-14}winget\n" } };
        var result = await fake.Run();
        Assert.False(result.Ok);
        Assert.False(result.OutcomeKnown);
        Assert.Single(fake.Shells);
        Assert.Single(fake.Checks);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrAmbiguousEvidenceLeavesWinGetSuccessExplicitlyUnverified(bool ambiguous)
    {
        string table = ambiguous ? Table() + $"{"Fixture",-12}{Id,-24}{"1.0.0",-14}winget\n" : Table(id: "Other.Package");
        var fake = new Fake { Verification = new() { StdOut = table } };
        var result = await fake.Run();
        Assert.True(result.Ok);
        Assert.Equal(WingetService.UnverifiedMessage, result.Message);
        Assert.Single(fake.Shells);
        Assert.Single(fake.Checks);
    }

    [Fact]
    public async Task WindowsPowerShellReportsMissingExecutableBeforeCmdIsOffered()
    {
        if (!OperatingSystem.IsWindows()) return;
        var target = Path.Combine(Path.GetTempPath(), $"missing-winget-{Guid.NewGuid():N}.exe");
        var shells = new List<string>();
        var lines = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var service = new WingetService(() => target,
            (_, _, _, _, _) => throw new InvalidOperationException("No package was started."),
            (shell, ct, _, onLine) =>
            {
                shells.Add(Path.GetFileName(shell.FileName));
                return shells.Count == 1
                    ? ProcessRunner.RunCapturedAsync(shell, ct, TimeSpan.FromSeconds(45), onLine)
                    : Task.FromResult(Missing);
            });

        var result = await service.UpgradeWithResultAsync(Package(), CancellationToken.None, lines.Enqueue);
        Assert.Equal(new[] { "powershell.exe", "cmd.exe" }, shells);
        Assert.False(result.OutcomeKnown);
        Assert.DoesNotContain(NotStarted, lines);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WindowsShellForwardsFirstArgumentAndNativeExitCode(bool useBackup)
    {
        if (!OperatingSystem.IsWindows()) return;
        // choice.exe rejects 'upgrade' with exit 255 before it can prompt. Never invoke the real package manager.
        var standIn = Path.Combine(Environment.SystemDirectory, "choice.exe");
        var calls = 0;
        var lines = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var service = new WingetService(() => standIn,
            (_, _, _, _, _) => throw new InvalidOperationException("A rejected command must not be verified."),
            (shell, ct, _, onLine) =>
            {
                if (++calls == 1 && useBackup)
                    shell.FileName = Path.Combine(Path.GetTempPath(), $"missing-powershell-{Guid.NewGuid():N}.exe");
                return ProcessRunner.RunCapturedAsync(shell, ct, TimeSpan.FromSeconds(45), onLine);
            });
        var result = await service.UpgradeWithResultAsync(Package(), CancellationToken.None, lines.Enqueue);

        Assert.Equal(useBackup ? 2 : 1, calls);
        Assert.False(result.Ok);
        Assert.True(result.OutcomeKnown, result.Message);
        Assert.Contains("0x000000FF", result.Message);
        Assert.Contains(lines, line => line.Contains("upgrade") && !line.Contains(Id));
    }
}
