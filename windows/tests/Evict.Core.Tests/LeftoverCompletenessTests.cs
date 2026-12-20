using Evict.Core.Models;
using Evict.Core.Services;
using Evict.Core.Util;
using Microsoft.Win32;
using Xunit;

namespace Evict.Core.Tests;

/// <summary>Issue #67: data folders, settings and registry entries must not stay behind after an uninstall.</summary>
public class LeftoverCompletenessTests
{
    // ───────────────────────────── automatic mode ─────────────────────────────

    private static LeftoverItem Item(LeftoverKind kind, LeftoverConfidence confidence, string path = "x") =>
        new() { Kind = kind, Path = path, Confidence = confidence };

    [Theory]
    [InlineData(LeftoverKind.Folder, LeftoverConfidence.High, true, true)]
    [InlineData(LeftoverKind.Folder, LeftoverConfidence.High, false, true)]
    [InlineData(LeftoverKind.Folder, LeftoverConfidence.Medium, true, true)]
    [InlineData(LeftoverKind.Folder, LeftoverConfidence.Medium, false, false)]   // would be deleted for good: shown, not automatic
    [InlineData(LeftoverKind.File, LeftoverConfidence.Medium, false, false)]
    [InlineData(LeftoverKind.RegistryKey, LeftoverConfidence.Medium, true, true)]
    [InlineData(LeftoverKind.RegistryKey, LeftoverConfidence.Medium, false, true)] // registry is always backed up first
    [InlineData(LeftoverKind.RegistryValue, LeftoverConfidence.Medium, false, true)]
    [InlineData(LeftoverKind.Service, LeftoverConfidence.Medium, true, false)]     // cannot be put back
    [InlineData(LeftoverKind.ScheduledTask, LeftoverConfidence.Medium, true, false)]
    [InlineData(LeftoverKind.Service, LeftoverConfidence.High, true, true)]
    [InlineData(LeftoverKind.Folder, LeftoverConfidence.Low, true, false)]
    [InlineData(LeftoverKind.RegistryKey, LeftoverConfidence.Low, true, false)]
    public void Automatic_mode_removes_safe_and_likely_items_that_can_be_put_back(LeftoverKind kind, LeftoverConfidence confidence, bool recycleBin, bool expected)
    {
        Assert.Equal(expected, LeftoverPlaces.AutoRemovable(Item(kind, confidence), recycleBin));
    }

    [Fact]
    public void Automatic_mode_never_takes_review_items()
    {
        var safe = Item(LeftoverKind.Folder, LeftoverConfidence.High, "safe");
        var likelyData = Item(LeftoverKind.Folder, LeftoverConfidence.Medium, "data");
        var likelyKey = Item(LeftoverKind.RegistryKey, LeftoverConfidence.Medium, "key");
        var review = Item(LeftoverKind.Folder, LeftoverConfidence.Low, "review");
        Assert.Equal(new[] { safe, likelyData, likelyKey }, UninstallOrchestrator.AutoCleanItems(new[] { safe, likelyData, likelyKey, review }, sendToRecycleBin: true));
        Assert.Equal(new[] { safe, likelyKey }, UninstallOrchestrator.AutoCleanItems(new[] { safe, likelyData, likelyKey, review }, sendToRecycleBin: false));
    }

    // ───────────────────────────── PATH ─────────────────────────────

    [Fact]
    public void Removing_a_path_entry_keeps_every_other_entry_and_their_order()
    {
        const string path = @"C:\Windows\system32;C:\Windows;%ProgramFiles%\Foo\bin;C:\Tools";
        Assert.Equal(@"C:\Windows\system32;C:\Windows;C:\Tools", LeftoverPlaces.RemovePathSegment(path, @"%ProgramFiles%\Foo\bin"));
        Assert.Equal(@"C:\Windows\system32;C:\Windows;%ProgramFiles%\Foo\bin", LeftoverPlaces.RemovePathSegment(path, @"c:\tools\"));
    }

    [Fact]
    public void Removing_a_path_entry_that_is_absent_writes_nothing()
    {
        Assert.Null(LeftoverPlaces.RemovePathSegment(@"C:\Windows;C:\Tools", @"C:\Tool"));
        Assert.Null(LeftoverPlaces.RemovePathSegment(@"C:\Windows;C:\Tools", ""));
        Assert.Null(LeftoverPlaces.RemovePathSegment(null, @"C:\Tools"));
        Assert.Null(LeftoverPlaces.RemovePathSegment("", @"C:\Tools"));
    }

    [Fact]
    public void Removing_a_path_entry_handles_quotes_duplicates_and_empty_entries()
    {
        Assert.Equal(@"C:\Windows", LeftoverPlaces.RemovePathSegment("C:\\Windows;;\"C:\\Program Files\\Foo\";C:\\Program Files\\Foo\\;", @"C:\Program Files\Foo"));
        Assert.Equal("", LeftoverPlaces.RemovePathSegment(@"C:\Only\Foo", @"C:\Only\Foo"));
        // A longer entry that merely starts with the same text is a different folder.
        Assert.Equal(@"C:\Program Files\FooBar", LeftoverPlaces.RemovePathSegment(@"C:\Program Files\Foo;C:\Program Files\FooBar", @"C:\Program Files\Foo"));
    }

    [Fact]
    public void Path_entries_are_matched_only_inside_the_program_folder()
    {
        if (!OperatingSystem.IsWindows()) return;
        const string folder = @"C:\Program Files\Foo";
        string Expand(string s) => s.Replace("%ProgramFiles%", @"C:\Program Files", StringComparison.OrdinalIgnoreCase);
        var hits = LeftoverPlaces.PathSegmentsUnder(@"C:\Windows;%ProgramFiles%\Foo\bin;C:\Program Files\FooBar;""C:\Program Files\Foo"";%UNKNOWN%\Foo;C:\Program Files", folder, Expand);
        Assert.Equal(new[] { @"%ProgramFiles%\Foo\bin", @"""C:\Program Files\Foo""" }, hits);
        Assert.Empty(LeftoverPlaces.PathSegmentsUnder(@"C:\Program Files\Foo", null, Expand));
        Assert.Empty(LeftoverPlaces.PathSegmentsUnder(null, folder, Expand));
    }

    // ───────────────────────────── profile dot-folders ─────────────────────────────

    [Theory]
    [InlineData(".myapp", true)]
    [InlineData(".vscode", true)]
    [InlineData(".ssh", false)]
    [InlineData(".SSH", false)]
    [InlineData(".aws", false)]
    [InlineData(".docker", false)]
    [InlineData(".config", false)]
    [InlineData(".", false)]
    [InlineData("..", false)]
    [InlineData("..hidden", false)]
    [InlineData("myapp", false)]
    [InlineData("", false)]
    public void Only_program_dot_folders_qualify(string leaf, bool expected) => Assert.Equal(expected, LeftoverPlaces.IsDotFolderName(leaf));

    [Fact]
    public void A_program_dot_folder_in_the_profile_is_the_only_profile_level_exception()
    {
        if (!OperatingSystem.IsWindows()) return;
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.False(PathUtil.IsProtectedRoot(Path.Combine(profile, ".evict-test-app")));
        Assert.True(PathUtil.IsProtectedRoot(Path.Combine(profile, ".ssh")));
        Assert.True(PathUtil.IsProtectedRoot(Path.Combine(profile, "evict-test-app")));
        Assert.True(PathUtil.IsProtectedRoot(Path.Combine(profile, "Documents")));
        Assert.True(PathUtil.IsProtectedRoot(Path.Combine(profile, "AppData", ".evict-test-app")));
        Assert.True(PathUtil.IsProtectedRoot(Path.Combine(profile, "AppData", "Local")));
        Assert.True(PathUtil.IsProtectedRoot(profile));
    }

    [Fact]
    public void Scanner_lists_an_exactly_named_dot_folder_for_review_and_never_a_shared_one()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        var profile = fixture.CreateDirectory("profile");
        var own = fixture.CreateDirectory("profile/.myapp");
        fixture.CreateDirectory("profile/.ssh");
        fixture.CreateDirectory("profile/.myapplication");
        fixture.CreateDirectory("profile/myapp");
        var target = new ProgramFingerprint { DisplayName = "My App", NameKeys = NameNormalizer.CandidateKeys("My App") };
        var options = new LeftoverScanOptions { ScanRegistry = false, ScanServices = false, ScanScheduledTasks = false, ScanShortcuts = false, ScanAllUserProfiles = false };
        var scan = new LeftoverScanner(() => Array.Empty<InstalledProgram>(), Array.Empty<string>(), new[] { profile }).Scan(target, options, null, CancellationToken.None);
        var item = Assert.Single(scan.Items);
        Assert.Equal(PathUtil.NormalizeForCompare(own), item.Path);
        Assert.Equal(LeftoverConfidence.Low, item.Confidence);
        Assert.Equal(LeftoverKind.Folder, item.Kind);
    }

    [Fact]
    public void Scanner_skips_a_dot_folder_named_like_a_program_that_is_still_installed()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        var profile = fixture.CreateDirectory("profile");
        fixture.CreateDirectory("profile/.myapp");
        var survivor = new InstalledProgram { Id = "other", KeyName = "other", Scope = RegistryScope.Machine64, RegistryPath = "unused", DisplayName = "MyApp" };
        var target = new ProgramFingerprint { DisplayName = "My App", KeyName = "target", Scope = RegistryScope.Machine64, NameKeys = NameNormalizer.CandidateKeys("My App") };
        var options = new LeftoverScanOptions { ScanRegistry = false, ScanServices = false, ScanScheduledTasks = false, ScanShortcuts = false, ScanAllUserProfiles = false };
        var scan = new LeftoverScanner(() => new[] { survivor }, Array.Empty<string>(), new[] { profile }).Scan(target, options, null, CancellationToken.None);
        Assert.Empty(scan.Items);
    }

    // ───────────────────────────── Windows (Store) apps ─────────────────────────────

    [Fact]
    public void Windows_app_fingerprint_carries_the_package_family_and_a_readable_name()
    {
        var named = LeftoverScanner.FingerprintForAppx(new AppxPackageInfo
        {
            Name = "VendorCo.SuperNotes", PackageFullName = "VendorCo.SuperNotes_1.0.0.0_x64__abc123", PackageFamilyName = "VendorCo.SuperNotes_abc123",
            DisplayName = "Super Notes", PublisherDisplayName = "Vendor Co",
        });
        Assert.Equal("Super Notes", named.DisplayName);
        Assert.Equal("VendorCo.SuperNotes_abc123", named.PackageFamilyName);
        Assert.Null(named.InstallLocation);   // WindowsApps is Windows' own: never an item, never a reference
        Assert.Null(named.KeyName);
        Assert.NotEmpty(named.NameKeys);

        var unnamed = LeftoverScanner.FingerprintForAppx(new AppxPackageInfo { Name = "VendorCo.SuperNotes", PackageFullName = "VendorCo.SuperNotes_1.0.0.0_x64__abc123" });
        Assert.Equal("SuperNotes", unnamed.DisplayName);
        Assert.Null(unnamed.PackageFamilyName);
    }

    [Fact]
    public void Scanner_finds_a_removed_windows_apps_data_by_package_family_and_demotes_name_matches()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        var profile = fixture.CreateDirectory("profile");
        var data = fixture.CreateDirectory("profile/AppData/Local/Packages/VendorCo.SuperNotes_abc123");
        fixture.CreateDirectory("profile/AppData/Local/Packages/VendorCo.SuperNotesPro_abc123");
        fixture.CreateDirectory("profile/AppData/Local/Packages/OtherCo.Other_zzz999");
        var roots = fixture.CreateDirectory("roots");
        var named = fixture.CreateDirectory("roots/Super Notes");
        var target = LeftoverScanner.FingerprintForAppx(new AppxPackageInfo
        {
            Name = "VendorCo.SuperNotes", PackageFullName = "VendorCo.SuperNotes_1.0.0.0_x64__abc123", PackageFamilyName = "VendorCo.SuperNotes_abc123", DisplayName = "Super Notes",
        });
        var options = new LeftoverScanOptions { ScanRegistry = false, ScanServices = false, ScanScheduledTasks = false, ScanShortcuts = false, ScanAllUserProfiles = false, UserScopeOnly = true };
        var scan = new LeftoverScanner(() => Array.Empty<InstalledProgram>(), new[] { roots }, new[] { profile }).Scan(target, options, null, CancellationToken.None);
        Assert.Equal(2, scan.Items.Count);
        Assert.Contains(scan.Items, i => i.Path == PathUtil.NormalizeForCompare(data) && i.Confidence == LeftoverConfidence.High);
        Assert.Contains(scan.Items, i => i.Path == PathUtil.NormalizeForCompare(named) && i.Confidence == LeftoverConfidence.Low);
    }

    [Fact]
    public void Scanner_ignores_a_package_family_that_is_not_a_plain_folder_name()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        var profile = fixture.CreateDirectory("profile");
        fixture.CreateDirectory("profile/AppData/Local/Packages/Other_abc");
        var options = new LeftoverScanOptions { ScanRegistry = false, ScanServices = false, ScanScheduledTasks = false, ScanShortcuts = false, ScanAllUserProfiles = false };
        foreach (var family in new[] { @"..\Other_abc", "Other", @"x\Other_abc" })
        {
            var target = new ProgramFingerprint { DisplayName = "Zzqx Unmatched", PackageFamilyName = family, NameKeys = NameNormalizer.CandidateKeys("Zzqx Unmatched") };
            var scan = new LeftoverScanner(() => Array.Empty<InstalledProgram>(), Array.Empty<string>(), new[] { profile }).Scan(target, options, null, CancellationToken.None);
            Assert.Empty(scan.Items);
        }
    }

    // ───────────────────────────── empty vendor folder / key ─────────────────────────────

    [Theory]
    [InlineData(@"SOFTWARE\Vendor", true)]
    [InlineData(@"Software\Vendor", true)]
    [InlineData(@"SOFTWARE\WOW6432Node\Vendor", true)]
    [InlineData(@"S-1-5-21-1-2-3-1001\Software\Vendor", true)]
    [InlineData(@"SOFTWARE", false)]
    [InlineData(@"SOFTWARE\WOW6432Node", false)]
    [InlineData(@"SOFTWARE\Vendor\Program", false)]
    [InlineData(@"SOFTWARE\Microsoft", false)]
    [InlineData(@"SOFTWARE\WOW6432Node\Microsoft", false)]
    [InlineData(@"SOFTWARE\Classes", false)]
    [InlineData(@"SOFTWARE\Policies", false)]
    [InlineData(@"SOFTWARE\NVIDIA Corporation", false)]
    [InlineData(@"SOFTWARE\Google", false)]
    [InlineData(@"SYSTEM\Vendor", false)]
    [InlineData(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", false)]
    [InlineData("", false)]
    public void Only_a_vendor_key_directly_under_software_may_go_when_empty(string subKey, bool expected) =>
        Assert.Equal(expected, LeftoverPlaces.IsRemovableVendorKey(subKey));

    [Theory]
    [InlineData(@"C:\Program Files", true)]
    [InlineData(@"C:\Program Files\", true)]
    [InlineData(@"c:\program files\common files", true)]
    [InlineData(@"C:\ProgramData", true)]
    [InlineData(@"C:\Users\Someone\AppData\Roaming", true)]
    [InlineData(@"C:\Users\Someone\AppData\Local", true)]
    [InlineData(@"C:\Users\Someone\AppData\LocalLow", true)]
    [InlineData(@"C:\Users\Someone\AppData\Local\Programs", true)]
    [InlineData(@"D:\Stuff\Tools", false)]
    [InlineData(@"C:\Users\Someone\Documents", false)]
    [InlineData(@"C:\Users\Someone", false)]
    [InlineData(@"C:\Program Files\Vendor", false)]
    [InlineData("", false)]
    public void Only_folders_that_hold_one_folder_per_vendor_count_as_containers(string path, bool expected) =>
        Assert.Equal(expected, LeftoverPlaces.IsVendorContainer(path, new[] { @"C:\Program Files", @"C:\Program Files\Common Files", @"C:\ProgramData" }));

    [Fact]
    public void An_empty_vendor_folder_goes_and_one_that_still_holds_something_stays()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        var empty = fixture.CreateDirectory("EmptyVendor");
        var withFile = fixture.CreateDirectory("VendorWithFile");
        File.WriteAllText(Path.Combine(withFile, "licence.txt"), "keep");
        var withFolder = fixture.CreateDirectory("VendorWithOtherProgram");
        fixture.CreateDirectory("VendorWithOtherProgram/OtherProgram");

        Assert.True(LeftoverCleaner.TryRemoveEmptyFolder(empty, _ => true));
        Assert.False(Directory.Exists(empty));
        Assert.False(LeftoverCleaner.TryRemoveEmptyFolder(withFile, _ => true));
        Assert.True(File.Exists(Path.Combine(withFile, "licence.txt")));
        Assert.False(LeftoverCleaner.TryRemoveEmptyFolder(withFolder, _ => true));
        Assert.True(Directory.Exists(Path.Combine(withFolder, "OtherProgram")));
        Assert.False(LeftoverCleaner.TryRemoveEmptyFolder(Path.Combine(fixture.Root, "missing"), _ => true));
    }

    [Fact]
    public void An_empty_folder_outside_the_vendor_containers_is_never_removed()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        var program = fixture.CreateDirectory("MyFolder/Program");
        File.WriteAllText(Path.Combine(program, "app.dat"), "x");
        var item = new LeftoverItem { Kind = LeftoverKind.Folder, Path = program, Confidence = LeftoverConfidence.High };
        var result = new LeftoverCleaner().Clean(new[] { item }, new CleanupOptions { SendToRecycleBin = false, ScheduleLockedForReboot = false }, null, CancellationToken.None);
        Assert.Equal(1, result.Removed);
        Assert.False(Directory.Exists(program));
        Assert.True(Directory.Exists(Path.Combine(fixture.Root, "MyFolder")));   // a temp folder is not Program Files / AppData
        Assert.Empty(result.EmptyParentsRemoved);
    }

    [Fact]
    public void Protected_folders_are_never_removed_for_being_empty()
    {
        if (!OperatingSystem.IsWindows()) return;
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.False(LeftoverCleaner.TryRemoveEmptyFolder(Path.Combine(profile, "AppData", "Local"), _ => true));
        Assert.False(LeftoverCleaner.TryRemoveEmptyFolder(Path.Combine(profile, "AppData", "Local", "Programs"), _ => true));
        Assert.False(LeftoverCleaner.TryRemoveEmptyFolder(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), _ => true));
        Assert.True(Directory.Exists(Path.Combine(profile, "AppData", "Local")));
    }

    [Fact]
    public void A_key_that_is_not_a_vendor_key_is_refused_before_the_registry_is_opened()
    {
        Assert.False(LeftoverCleaner.TryRemoveEmptyVendorKey(RegistryHive.CurrentUser, RegistryView.Registry64, @"SOFTWARE\Microsoft"));
        Assert.False(LeftoverCleaner.TryRemoveEmptyVendorKey(RegistryHive.CurrentUser, RegistryView.Registry64, @"SOFTWARE"));
        Assert.False(LeftoverCleaner.TryRemoveEmptyVendorKey(RegistryHive.CurrentUser, RegistryView.Registry64, @"Environment"));
    }

    // ───────────────────────────── in use → next restart ─────────────────────────────

    [Fact]
    public void An_item_scheduled_for_the_next_restart_is_neither_removed_nor_failed()
    {
        var gone = Item(LeftoverKind.File, LeftoverConfidence.High, "gone.txt");
        var inUse = Item(LeftoverKind.File, LeftoverConfidence.High, "in-use.dll");
        var stuck = Item(LeftoverKind.File, LeftoverConfidence.High, "stuck.txt");
        var cleaner = new LeftoverCleaner((path, _, _) => path switch
        {
            "gone.txt" => new(null, Removed: true),
            "in-use.dll" => new(null, Scheduled: true),
            _ => new("Could not send this item to the Recycle Bin."),
        });
        var result = cleaner.Clean(new[] { gone, inUse, stuck }, new CleanupOptions(), null, CancellationToken.None);
        Assert.Equal(new[] { gone }, result.RemovedItems);
        Assert.Equal(new[] { inUse }, result.ScheduledForRestart);
        Assert.Equal(1, result.Removed);
        Assert.Equal(1, result.Failed);
        Assert.Equal(stuck, Assert.Single(result.Errors).Item);
    }

    [Fact]
    public void A_refused_recycle_never_becomes_a_permanent_delete_or_a_restart_delete_by_itself()
    {
        using var fixture = new Fixture();
        var file = Path.Combine(fixture.Root, "keep.txt");
        File.WriteAllText(file, "keep");
        bool permanentCalled = false;
        var result = LeftoverCleaner.DeletePathDetailed(file, false, new CleanupOptions { SendToRecycleBin = true, ScheduleLockedForReboot = true },
            recycle: _ => 32, permanentDelete: (_, _, _) => permanentCalled = true);
        Assert.NotNull(result.Error);
        Assert.False(result.Removed);
        Assert.False(result.Scheduled);
        Assert.False(permanentCalled);
        Assert.True(File.Exists(file));
    }

    // ───────────────────────────── PATH entries are registry items ─────────────────────────────

    [Fact]
    public void A_path_entry_is_backed_up_and_counted_with_the_registry_items()
    {
        var entry = new LeftoverItem
        {
            Kind = LeftoverKind.PathEntry, Path = @"HKCU\Environment\Path → C:\Program Files\Foo\bin", Confidence = LeftoverConfidence.High,
            Hive = RegistryHive.CurrentUser, SubKey = "Environment", ValueName = "Path", PathSegment = @"C:\Program Files\Foo\bin",
        };
        Assert.True(entry.IsRegistry);
        Assert.False(entry.IsFileSystem);
        Assert.True(LeftoverPlaces.AutoRemovable(entry, sendToRecycleBin: false));
    }

    [Fact]
    public async Task Undoing_a_path_entry_tells_running_programs_that_path_is_back()
    {
        var entry = new LeftoverItem { Kind = LeftoverKind.PathEntry, Path = @"HKCU\Environment\Path → C:\Foo", Hive = RegistryHive.CurrentUser, SubKey = "Environment", ValueName = "Path", PathSegment = @"C:\Foo" };
        var key = new LeftoverItem { Kind = LeftoverKind.RegistryKey, Path = @"HKCU\Software\Fixture" };

        int broadcasts = 0;
        var withPath = new CleanupResult { RegistryBackupFile = "with-path.reg" };
        withPath.RemovedItems.Add(entry);
        withPath.RemovedItems.Add(key);
        var undo = new CleanupUndo((_, _) => Task.FromResult(new RecycleBinService.RestoreResult()), _ => Task.FromResult((true, "restored")), () => broadcasts++);
        undo.BeginIfFirst();
        undo.Record(new[] { entry, key }, withPath, sentToRecycleBin: true);
        Assert.True((await undo.UndoAsync()).Ok);
        Assert.Equal(1, broadcasts);

        var keysOnly = new CleanupResult { RegistryBackupFile = "keys-only.reg" };
        keysOnly.RemovedItems.Add(key);
        undo.Record(new[] { key }, keysOnly, sentToRecycleBin: true);
        Assert.True((await undo.UndoAsync()).Ok);
        Assert.Equal(1, broadcasts);   // no PATH in that backup: nothing to announce
    }

    [Fact]
    public async Task A_failed_registry_restore_announces_nothing()
    {
        var entry = new LeftoverItem { Kind = LeftoverKind.PathEntry, Path = @"HKCU\Environment\Path → C:\Foo", Hive = RegistryHive.CurrentUser, SubKey = "Environment", ValueName = "Path", PathSegment = @"C:\Foo" };
        int broadcasts = 0;
        var result = new CleanupResult { RegistryBackupFile = "with-path.reg" };
        result.RemovedItems.Add(entry);
        var undo = new CleanupUndo((_, _) => Task.FromResult(new RecycleBinService.RestoreResult()), _ => Task.FromResult((false, "import failed")), () => broadcasts++);
        undo.BeginIfFirst();
        undo.Record(new[] { entry }, result, sentToRecycleBin: true);
        Assert.False((await undo.UndoAsync()).Ok);
        Assert.Equal(0, broadcasts);
        Assert.True(undo.CanUndo);
    }

    [Fact]
    public void Items_waiting_for_the_restart_have_a_line_and_a_history_note()
    {
        var result = new CleanupResult();
        Assert.Empty(result.ScheduledLines);
        Assert.Equal("", result.ScheduledNote);
        result.ScheduledForRestart.Add(Item(LeftoverKind.File, LeftoverConfidence.High, @"C:\Program Files\Foo\in-use.dll"));
        Assert.Equal(new[] { @"C:\Program Files\Foo\in-use.dll: in use – Windows deletes it at the next restart." }, result.ScheduledLines);
        Assert.Equal(" 1 item(s) in use are deleted at the next restart.", result.ScheduledNote);
    }

    private sealed class Fixture : IDisposable
    {
        public string Root { get; } = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "evict-leftover-complete-" + Guid.NewGuid().ToString("N"))).FullName;
        public string CreateDirectory(string name) => Directory.CreateDirectory(Path.Combine(Root, name.Replace('/', Path.DirectorySeparatorChar))).FullName;
        public void Dispose()
        {
            try { if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true); } catch { /* temp folder */ }
        }
    }
}
