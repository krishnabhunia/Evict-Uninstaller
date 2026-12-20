using Evict.Core.Models;

namespace Evict.Core.Util;

/// <summary>
/// Pure rules for the places a leftover search and cleanup may touch beyond the classic ones: PATH entries,
/// dot-folders in a user profile, empty vendor folders and keys, and what automatic mode may remove unseen.
/// </summary>
public static class LeftoverPlaces
{
    // ───────────────────────────── PATH ─────────────────────────────

    /// <summary>The entries of a PATH value, exactly as written (quotes and variables kept), empty entries dropped.</summary>
    public static IReadOnlyList<string> SplitPath(string? value) =>
        string.IsNullOrEmpty(value)
            ? Array.Empty<string>()
            : value.Split(';').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

    private static string Comparable(string segment) => segment.Trim().Trim('"').TrimEnd('\\', '/');

    /// <summary>
    /// Takes one entry out of a PATH value and leaves every other entry, and their order, as they were.
    /// Returns null when the entry is not in the value (nothing must be written then).
    /// </summary>
    public static string? RemovePathSegment(string? value, string? segment)
    {
        if (string.IsNullOrEmpty(value) || string.IsNullOrWhiteSpace(segment)) return null;
        var target = Comparable(segment);
        if (target.Length == 0) return null;
        var kept = new List<string>();
        bool found = false;
        foreach (var part in value.Split(';'))
        {
            if (part.Trim().Length == 0) continue; // "a;;b" and a trailing ";" carry no entry
            if (string.Equals(Comparable(part), target, StringComparison.OrdinalIgnoreCase)) { found = true; continue; }
            kept.Add(part);
        }
        return found ? string.Join(";", kept) : null;
    }

    /// <summary>PATH entries that point at the program's own folder or into it. <paramref name="expand"/> resolves %VARIABLES%.</summary>
    public static IReadOnlyList<string> PathSegmentsUnder(string? value, string? folder, Func<string, string> expand)
    {
        if (string.IsNullOrWhiteSpace(folder)) return Array.Empty<string>();
        var hits = new List<string>();
        foreach (var segment in SplitPath(value))
        {
            string expanded;
            try { expanded = expand(segment.Trim('"')); } catch { continue; }
            if (expanded.Contains('%')) continue; // an unknown variable: never guess
            if (PathUtil.IsUnder(expanded, folder) && !hits.Contains(segment, StringComparer.OrdinalIgnoreCase)) hits.Add(segment);
        }
        return hits;
    }

    // ───────────────────────────── profile dot-folders ─────────────────────────────

    /// <summary>Shared tool and credential stores in a user profile. Never offered for removal, whatever is uninstalled.</summary>
    private static readonly HashSet<string> SharedDotFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ssh", ".gnupg", ".aws", ".azure", ".kube", ".config", ".cache", ".local", ".nuget", ".dotnet", ".git",
        ".m2", ".gradle", ".npm", ".cargo", ".rustup", ".conda", ".android", ".templateengine", ".docker",
    };

    /// <summary>".name" – a settings folder some programs keep directly in the user profile.</summary>
    public static bool IsDotFolderName(string? leaf) =>
        !string.IsNullOrEmpty(leaf) && leaf.Length > 1 && leaf[0] == '.' && leaf[1] != '.' && !SharedDotFolders.Contains(leaf);

    // ───────────────────────────── empty vendor parents ─────────────────────────────

    private static readonly Environment.SpecialFolder[] MachineContainers =
    {
        Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonProgramFiles,
        Environment.SpecialFolder.CommonProgramFilesX86, Environment.SpecialFolder.CommonApplicationData,
    };

    private static readonly string[] ProfileContainers = { @"\AppData\Local", @"\AppData\Roaming", @"\AppData\LocalLow", @"\AppData\Local\Programs" };

    /// <summary>
    /// The folders that hold one folder per vendor or program: Program Files, Program Files (x86), their Common Files,
    /// ProgramData, and AppData\Local, \Roaming, \LocalLow and \Local\Programs of a profile. Only a folder directly
    /// inside one of these may be removed for being empty.
    /// </summary>
    public static bool IsVendorContainer(string? path) =>
        IsVendorContainer(path, MachineContainers.Select(Environment.GetFolderPath).Where(p => !string.IsNullOrEmpty(p)));

    public static bool IsVendorContainer(string? path, IEnumerable<string> machineContainers)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var p = path.Replace('/', '\\').TrimEnd('\\');
        if (machineContainers.Any(m => string.Equals(m.Replace('/', '\\').TrimEnd('\\'), p, StringComparison.OrdinalIgnoreCase))) return true;
        return ProfileContainers.Any(c => p.EndsWith(c, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly HashSet<string> ProtectedVendorKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Classes", "Microsoft", "Wow6432Node", "Policies", "Clients", "RegisteredApplications", "ODBC",
        "Intel", "Realtek", "NVIDIA Corporation", "AMD", "Dell", "HP", "Lenovo", "Synaptics", "Khronos", "Partner",
    };

    /// <summary>
    /// True for SOFTWARE\&lt;Vendor&gt;, SOFTWARE\WOW6432Node\&lt;Vendor&gt; and &lt;user SID&gt;\Software\&lt;Vendor&gt; – the only
    /// keys that may be removed when they are left completely empty. Windows' own keys and hardware vendors never qualify.
    /// </summary>
    public static bool IsRemovableVendorKey(string? subKey)
    {
        if (string.IsNullOrWhiteSpace(subKey)) return false;
        var parts = subKey.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        int i = 0;
        if (parts.Length > 0 && parts[0].StartsWith("S-1-5-21-", StringComparison.OrdinalIgnoreCase)) i = 1;
        if (parts.Length <= i || !parts[i].Equals("SOFTWARE", StringComparison.OrdinalIgnoreCase)) return false;
        i++;
        if (parts.Length > i + 1 && parts[i].Equals("WOW6432Node", StringComparison.OrdinalIgnoreCase)) i++;
        if (parts.Length != i + 1) return false;
        return !ProtectedVendorKeys.Contains(parts[i]) && !NameNormalizer.ProtectedNames.Contains(parts[i]);
    }

    // ───────────────────────────── automatic mode ─────────────────────────────

    /// <summary>
    /// What "remove leftovers automatically" may remove without showing the list: "Safe" and "Likely" items that can
    /// be put back. "Review" items never. Files and folders only while they go to the Recycle Bin; registry entries are
    /// always backed up first; services and scheduled tasks cannot be put back, so only "Safe" ones go.
    /// </summary>
    public static bool AutoRemovable(LeftoverItem item, bool sendToRecycleBin)
    {
        if (item.Confidence == LeftoverConfidence.High) return true;
        if (item.Confidence != LeftoverConfidence.Medium) return false;
        if (item.IsRegistry) return true;
        return item.IsFileSystem && sendToRecycleBin;
    }
}
