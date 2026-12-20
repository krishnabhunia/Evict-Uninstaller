"""Source-level contracts for issue #67: nothing is left behind after an uninstall.

The rules themselves are unit-tested in windows/tests/Evict.Core.Tests/LeftoverCompletenessTests.cs. These checks
keep the wiring in place: what the app says must be what it does, and the safety promises stay in the code.
"""
from __future__ import annotations

import re
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "windows" / "src"
APP = SRC / "Evict.App"
CORE = SRC / "Evict.Core"


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


class AutomaticModeTests(unittest.TestCase):
    def test_settings_text_and_behaviour_agree(self) -> None:
        settings = read(APP / "Views" / "SettingsView.xaml")
        self.assertIn("Only 'Safe' and 'Likely' items are removed automatically", settings)
        wizard = read(APP / "ViewModels" / "UninstallWizardViewModel.cs")
        self.assertIn("UninstallOrchestrator.AutoCleanItems(leftovers, SendToRecycleBin)", wizard)
        self.assertNotIn("Where(i => i.IsHigh)", wizard)  # the old "Safe only" selection

    def test_wizard_checkbox_names_what_is_removed(self) -> None:
        xaml = read(APP / "Views" / "UninstallWizardWindow.xaml")
        self.assertIn("Remove 'Safe' and 'Likely' leftovers automatically", xaml)
        self.assertNotIn("Remove only high-confidence leftovers automatically", xaml)

    def test_review_items_are_never_automatic(self) -> None:
        rules = read(CORE / "Util" / "LeftoverPlaces.cs")
        self.assertIn("if (item.Confidence != LeftoverConfidence.Medium) return false;", rules)
        self.assertIn("return item.IsFileSystem && sendToRecycleBin;", rules)

    def test_force_removals_still_show_the_list(self) -> None:
        wizard = read(APP / "ViewModels" / "UninstallWizardViewModel.cs")
        self.assertIn("UninstallOrchestrator.CanAutoClean(j.Job)", wizard)
        orchestrator = read(CORE / "Services" / "UninstallOrchestrator.cs")
        self.assertIn("job.Program.HasUninstaller && !job.ForceRemoval && job.Outcome == UninstallOutcome.Succeeded", orchestrator)

    def test_items_left_for_review_are_reported(self) -> None:
        wizard = read(APP / "ViewModels" / "UninstallWizardViewModel.cs")
        self.assertIn("LeftForReviewText", wizard)
        self.assertIn('"  left for review: "', wizard)
        self.assertIn("{Binding LeftForReviewText}", read(APP / "Views" / "UninstallWizardWindow.xaml"))


class SearchTests(unittest.TestCase):
    def setUp(self) -> None:
        self.scanner = read(CORE / "Services" / "LeftoverScanner.cs")

    def test_new_places_are_searched(self) -> None:
        for call in ("ScanProfileDotFolders(ctx);", "ScanAppxPackageData(ctx);", "ScanPathEntries(ctx, folder);", "ScanEventLogSources(ctx, folder);"):
            self.assertIn(call, self.scanner)
        self.assertIn("Environment.SpecialFolder.CommonProgramFiles)", self.scanner)
        self.assertIn("Environment.SpecialFolder.CommonProgramFilesX86)", self.scanner)

    def test_dot_folders_are_review_only_and_exact(self) -> None:
        block = self.scanner[self.scanner.index("private static void ScanProfileDotFolders"):self.scanner.index("private static void ScanAppxPackageData")]
        self.assertIn("allowFuzzy: false", block)
        self.assertIn("LeftoverConfidence.Low", block)
        self.assertNotIn("LeftoverConfidence.High", block)
        self.assertNotIn("LeftoverConfidence.Medium", block)
        rules = read(CORE / "Util" / "LeftoverPlaces.cs")
        for shared in ('".ssh"', '".gnupg"', '".aws"', '".azure"', '".kube"', '".docker"', '".config"'):
            self.assertIn(shared, rules)

    def test_path_is_edited_never_deleted(self) -> None:
        cleaner = read(CORE / "Services" / "LeftoverCleaner.cs")
        block = cleaner[cleaner.index("private static string? DeletePathEntry"):cleaner.index("// ───────────────────────────── services / tasks")]
        self.assertIn("LeftoverPlaces.RemovePathSegment(current, item.PathSegment)", block)
        self.assertIn('key.SetValue("Path", updated, kind);', block)
        self.assertNotIn("DeleteValue", block)
        self.assertIn("Refusing to edit a value that is not the PATH variable.", block)
        self.assertIn("LeftoverKind.PathEntry => DeletePathEntry(item),", cleaner)

    def test_path_entries_are_backed_up_as_registry_items(self) -> None:
        models = read(CORE / "Models" / "Leftovers.cs")
        self.assertRegex(models, r"IsRegistry => Kind is [^;]*LeftoverKind\.PathEntry;")

    def test_user_scope_search_stays_out_of_machine_wide_places(self) -> None:
        self.assertIn("if (!ctx.Options.UserScopeOnly)\n        {\n            yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);", self.scanner)
        self.assertIn("SoftwareRoots(ctx.Options.UserScopeOnly)", self.scanner)
        registry = self.scanner[self.scanner.index("private static void ScanRegistry"):self.scanner.index("internal const string MachineEnvironmentKey")]
        self.assertLess(registry.index("if (ctx.Options.UserScopeOnly)"), registry.index("ScanAppPaths(ctx, hive, view, loc, exeNames);"))


class CleanupTests(unittest.TestCase):
    def setUp(self) -> None:
        self.cleaner = read(CORE / "Services" / "LeftoverCleaner.cs")
        self.wizard = read(APP / "ViewModels" / "UninstallWizardViewModel.cs")

    def test_recycle_bin_refusal_never_deletes_by_itself(self) -> None:
        self.assertIn("It was not permanently deleted.", self.cleaner)
        recycle = self.cleaner[self.cleaner.index("if (options.SendToRecycleBin)"):self.cleaner.index("bool scheduled = false;")]
        self.assertNotIn("DeleteFileHard", recycle)
        self.assertNotIn("MoveFileExW", recycle)

    def test_permanent_delete_is_a_choice_in_the_failure_dialog(self) -> None:
        self.assertIn("anything still in use is removed at the next restart (cannot be undone)", self.wizard)
        self.assertIn("await CleanAsync(stuckFiles, sendToRecycleBin: false);", self.wizard)
        self.assertIn("Where(i => i.IsFileSystem)", self.wizard)

    def test_scheduled_items_are_not_failures(self) -> None:
        self.assertIn("result.ScheduledForRestart.Add(item);", self.cleaner)
        self.assertIn("_scheduledForRestart.Count > 0", self.wizard)

    def test_empty_parents_are_removed_without_tree_deletes(self) -> None:
        block = self.cleaner[self.cleaner.index("private static void RemoveEmptyParents"):self.cleaner.index("// ───────────────────────────── files")]
        self.assertIn("Directory.Delete(path, recursive: false);", block)
        self.assertIn("parentKey.DeleteSubKey(leaf, throwOnMissingSubKey: false);", block)
        self.assertNotIn("DeleteSubKeyTree", block)
        self.assertNotIn("recursive: true", block)
        self.assertIn("LeftoverPlaces.IsRemovableVendorKey(subKey)", block)
        self.assertIn("LeftoverPlaces.IsVendorContainer", block)
        self.assertIn("PathUtil.IsProtectedRoot(path, checkProtectedNames: true)", block)


class OtherCleanupWindowsTests(unittest.TestCase):
    """Residual Cleaner and Force Uninstall use the same cleaner: an item waiting for the restart must be shown there too."""

    def test_residual_cleaner_lists_and_records_items_waiting_for_the_restart(self) -> None:
        residual = read(APP / "ViewModels" / "ResidualViewModel.cs")
        self.assertIn("foreach (var line in result.ScheduledLines) Errors.Add(line);", residual)
        self.assertIn("result.ScheduledNote", residual)

    def test_force_uninstall_lists_and_records_items_waiting_for_the_restart(self) -> None:
        force = read(APP / "ViewModels" / "ForceUninstallViewModel.cs")
        self.assertIn("foreach (var item in result.ScheduledForRestart) _scheduledForRestart[item.Path]", force)
        self.assertIn("ShowScheduledForRestart();", force)
        self.assertIn("item(s) in use are deleted at the next restart.", force)
        # A retry clears the list of problems; a new removal run starts with nothing pending.
        self.assertIn("Errors.Clear();\n        _scheduledForRestart.Clear();", force)

    def test_undo_announces_a_restored_path(self) -> None:
        undo = read(CORE / "Services" / "CleanupUndo.cs")
        self.assertIn("if (backup.Items.Any(i => i.Kind == LeftoverKind.PathEntry)) _environmentChanged();", undo)
        self.assertLess(undo.index("if (!regOk) break;"), undo.index("_environmentChanged();"))


class WindowsAppsTests(unittest.TestCase):
    def setUp(self) -> None:
        self.apps = read(APP / "ViewModels" / "WindowsAppsViewModel.cs")
        self.wizard = read(APP / "ViewModels" / "UninstallWizardViewModel.cs")

    def test_search_runs_only_after_a_successful_removal(self) -> None:
        self.assertIn("if (appRemoved && !t.Info.IsFramework) removed.Add(", self.apps)
        # A failed removal of the provisioned copy must not hide the leftovers of an app that is already gone.
        loop = self.apps[self.apps.index("(success, msg) = await _services.Appx.RemoveAsync("):self.apps.index("RemoveProvisionedAsync(")]
        self.assertIn("appRemoved = success;", loop)
        self.assertIn("LeftoverScanner.FingerprintForAppx(app.Info)", self.apps)

    def test_history_row_keeps_a_failed_step_of_the_removal(self) -> None:
        factory = self.wizard[self.wizard.index("public static UninstallWizardViewModel ForRemovedWindowsApps"):self.wizard.index("private bool _leftoversOnly;")]
        self.assertIn("app.FullySucceeded ? JobStatus.Completed : JobStatus.CompletedWithWarnings", factory)
        self.assertIn('$"Windows app: {app.Note} Found', factory)
        self.assertIn("removed.Add((t, entry.Id, entry.Timestamp, msg, success));", self.apps)

    def test_one_account_removal_searches_one_account(self) -> None:
        self.assertIn("bool everyAccount = allUsers && IsElevated;", self.apps)
        self.assertIn("UserScopeOnly = !everyAccount,", self.apps)

    def test_store_app_leftovers_always_show_the_list(self) -> None:
        factory = self.wizard[self.wizard.index("public static UninstallWizardViewModel ForRemovedWindowsApps"):self.wizard.index("private bool _leftoversOnly;")]
        self.assertIn("vm.AutoClean = false;", factory)
        self.assertIn("vm.ShowLeftoverLists(", factory)
        self.assertNotIn("CleanAsync", factory)

    def test_windows_apps_folder_is_never_a_leftover(self) -> None:
        scanner = read(CORE / "Services" / "LeftoverScanner.cs")
        fingerprint = scanner[scanner.index("public static ProgramFingerprint FingerprintForAppx"):scanner.index("/// <summary>Fingerprint for Force Uninstall of an arbitrary folder")]
        self.assertNotIn("InstallLocation", fingerprint)
        program = self.apps[self.apps.index("withLeftovers.Add(new RemovedWindowsApp(new InstalledProgram"):self.apps.index("}, scan, historyId, timestamp, note, fullySucceeded));")]
        self.assertNotIn("InstallLocation", program)


class HistoryTests(unittest.TestCase):
    def test_closing_the_leftover_list_is_recorded(self) -> None:
        wizard = read(APP / "ViewModels" / "UninstallWizardViewModel.cs")
        self.assertIn("public void OnClosedAtLeftoverList()", wizard)
        self.assertIn("The leftover list was closed without removing anything.", wizard)
        window = read(APP / "Views" / "UninstallWizardWindow.xaml.cs")
        self.assertIn("vm.OnClosedAtLeftoverList();", window)
        self.assertLess(window.index("return;"), window.index("vm.OnClosedAtLeftoverList();"))


class DocsTests(unittest.TestCase):
    def test_feature_row_and_doc_exist(self) -> None:
        features = read(ROOT / "docs" / "FEATURES.md")
        self.assertRegex(features, r"\| 48 \| Leftovers: nothing left behind \|.*\| 4\.10\.0 \| Yes \| Not yet \|")
        self.assertTrue((ROOT / "docs" / "leftovers-complete-removal.md").exists())


if __name__ == "__main__":
    unittest.main()
