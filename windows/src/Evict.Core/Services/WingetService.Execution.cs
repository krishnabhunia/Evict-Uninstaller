using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Evict.Core.Models;

namespace Evict.Core.Services;

public sealed partial class WingetService
{
    public const string UnverifiedMessage = "WinGet reported success. The installed version could not be verified. Check for updates again.";

    // Never put package data into a PowerShell program. Start the exact same executable and use
    // the same literal argument string as CMD. Redirect stdin to let WinGet inherit both
    // output handles unchanged from PowerShell, preserving streaming and native encoding.
    private const string PowerShellCommand = """
        -NoLogo -NoProfile -NonInteractive -Command "
        $ErrorActionPreference = 'Stop'
        if ($ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') { exit 9010 }
        $start = [Diagnostics.ProcessStartInfo]::new($env:EVICT_WINGET, $env:EVICT_ARGS)
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $start.RedirectStandardInput = $true
        try { $child = [Diagnostics.Process]::Start($start) }
        catch {
            $cause = $_.Exception.GetBaseException()
            if ($cause -is [ComponentModel.Win32Exception] -and $cause.NativeErrorCode -in 2,3,193) {
                [Console]::Error.WriteLine('EVICT_WINGET_NOT_STARTED')
                exit 9009
            }
            [Console]::Error.WriteLine($cause.Message)
            exit 9010
        }
        $child.StandardInput.Close()
        $child.WaitForExit()
        if ($child.ExitCode -eq 9009) { [Console]::Error.WriteLine('WinGet returned 9009') }
        exit $child.ExitCode
        "
        """;
    private const string CmdCommand = "/d /v:off /s /c \"\"%EVICT_WINGET%\" %EVICT_ARGS%\"";
    private const string NotStarted = "EVICT_WINGET_NOT_STARTED";

    // Escape-free alphabet, anchored at the actual end (not before a final newline).
    private static bool ValidId(string? id) => !string.IsNullOrEmpty(id)
        && Regex.IsMatch(id, @"\A[A-Za-z0-9][A-Za-z0-9._+-]*\z", RegexOptions.CultureInvariant);

    private static bool ValidTarget(UpgradablePackage pkg) => ValidId(pkg.Id) && pkg.Id.Length <= 256
        && (pkg.Source?.ToLowerInvariant() is null or "" or "winget" or "msstore");

    private static string SourceArgs(UpgradablePackage pkg) =>
        string.IsNullOrEmpty(pkg.Source) ? "" : $" --source \"{pkg.Source}\"";

    internal static string BuildUpgradeArguments(UpgradablePackage pkg, bool includeUnknown)
        => $"upgrade --id \"{pkg.Id}\" --exact --silent --accept-package-agreements --accept-source-agreements --disable-interactivity"
            + (includeUnknown ? " --include-unknown" : "") + SourceArgs(pkg);

    public static string? PreviewUpgradeCommand(UpgradablePackage pkg, bool includeUnknown = false)
        => ValidTarget(pkg) ? "winget " + BuildUpgradeArguments(pkg, includeUnknown) : null;

    // File not found, path not found or bad executable format, only before a process exists.
    // Never retry on access denied, policy blocks, timeouts or arbitrary installer output.
    private static bool CanUseBackup(ProcessResult result) =>
        !result.TimedOut && (result.StartErrorCode is 2 or 3 or 193 ||
            (result.StartErrorCode is null && result.ExitCode == 9009 &&
             result.StdErr.Trim() == NotStarted && string.IsNullOrWhiteSpace(result.StdOut)));

    private Task<ProcessResult> RunUpgradeAsync(string winget, string args, bool cmd, CancellationToken ct, Action<string>? onLine)
    {
        var system = Environment.SystemDirectory;
        var shell = cmd ? Path.Combine(system, "cmd.exe")
            : Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe");
        var psi = new ProcessStartInfo(shell, cmd ? CmdCommand : PowerShellCommand)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        psi.Environment["EVICT_WINGET"] = winget;
        psi.Environment["EVICT_ARGS"] = args;
        ct.ThrowIfCancellationRequested();
        onLine?.Invoke($"{(cmd ? "Command Prompt" : "PowerShell")} · winget {args}");
        ct.ThrowIfCancellationRequested();
        return _runShell(psi, ct, TimeSpan.FromMinutes(30), line =>
        {
            if (line != NotStarted) onLine?.Invoke(line);
        });
    }

    private async Task<WingetUpgradeResult> VerifyAsync(string winget, UpgradablePackage pkg, CancellationToken ct, Action<string>? onLine)
    {
        if (SoftwareVersionPolicy.TryParseThree(pkg.AvailableVersion, out var target))
        {
            var args = $"list --id \"{pkg.Id}\" --exact" + SourceArgs(pkg) + " --accept-source-agreements --disable-interactivity";
            onLine?.Invoke($"Verify · winget {args}");
            try
            {
                var result = await _runCaptured(winget, args, ct, TimeSpan.FromMinutes(1), onLine).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                var version = result.Success ? InstalledVersion(result.StdOut, pkg.Id) : null;
                if (SoftwareVersionPolicy.TryParseThree(version, out var installed))
                {
                    if (installed.CompareTo(target) < 0)
                    {
                        var message = $"WinGet still reports {version}. Expected {pkg.AvailableVersion} or newer. Check for updates again.";
                        onLine?.Invoke(message);
                        return new(false, message, OutcomeKnown: false);
                    }
                    onLine?.Invoke($"Installed version {version} confirmed.");
                    return new(true, "Updated.");
                }
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                onLine?.Invoke($"WinGet verification unavailable. {ex.Message}");
            }
        }
        onLine?.Invoke(UnverifiedMessage);
        return new(true, UnverifiedMessage);
    }

    // "winget list" can omit Available and Source. Read only the ID and current version,
    // without depending on localized headings, or confusing an offer with the installed version.
    internal static string? InstalledVersion(string output, string id)
    {
        var lines = Regex.Replace(output, @"\x1B\[[0-?]*[ -/]*[@-~]", "").ReplaceLineEndings("\n").Split('\n');
        for (int i = 1; i < lines.Length; i++)
        {
            var separator = lines[i].Trim();
            if (separator.Length < 10 || !separator.All(c => c == '-')) continue;
            var header = lines[i - 1];
            var columns = Regex.Matches(header, @"\S+");
            if (columns.Count < 3) continue;
            int idStart = DisplayWidth(header[..columns[1].Index]);
            int versionStart = DisplayWidth(header[..columns[2].Index]);
            string? version = null;
            foreach (var line in lines.Skip(i + 1))
            {
                if (!SliceColumns(line, idStart, versionStart).Equals(id, StringComparison.Ordinal)) continue;
                if (version is not null) return null;
                version = SliceColumns(line, versionStart, DisplayWidth(line)).Split(' ')[0];
            }
            return version;
        }
        return null;
    }
}
