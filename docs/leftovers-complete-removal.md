# Leftovers: nothing left behind after an uninstall

Issue #67. After a program or app is uninstalled, its data and settings folders and its registry entries must not stay.

## What changed

| SrNo. | Area | Before | Now |
|---|---|---|---|
| 1 | Automatic mode | Removed only "Safe" items, although Settings said "Safe" and "Likely" | Removes "Safe" and "Likely" items. "Review" items always stay and are listed in the log |
| 2 | Search | Program Files, ProgramData, AppData, registry, shortcuts, services, tasks | Also `C:\Users\<user>\.name` folders, `Program Files\Common Files`, PATH entries and event-log sources |
| 3 | Empty vendor folder / key | `Vendor` stayed after `Vendor\Program` was removed | An empty `Vendor` folder and an empty `SOFTWARE\<Vendor>` key are removed too |
| 4 | Items in use | Left in place; the only choices were retry, undo or keep | The same dialog also offers "Delete permanently – anything still in use is removed at the next restart" |
| 5 | Store apps | Removed by Windows only, no search | A leftover search runs after the removal and the list opens when something is found |
| 6 | Closing the leftover list | Nothing removed, no History row, no log line | Nothing removed, but the run is in History and the log |

## Rules that keep it safe

| SrNo. | Rule |
|---|---|
| 1 | Automatic mode removes a "Likely" file or folder only while "Send to Recycle Bin" is on. With it off, only "Safe" files and folders go automatically. |
| 2 | Registry entries are exported to a .reg backup before they are deleted, in every mode. An entry that cannot be backed up is not deleted. |
| 3 | Services and scheduled tasks cannot be put back, so automatic mode removes only "Safe" ones. |
| 4 | Force removals and Store apps always show the list. Nothing is removed for them without a review. |
| 5 | A profile dot-folder is listed only on an exact name match, always as "Review" (not ticked). `.ssh`, `.aws`, `.azure`, `.kube`, `.docker`, `.config` and other shared stores are never listed. |
| 6 | A PATH entry is offered only when it points into the program's own folder. Only that entry is taken out; the variable, its other entries and their order stay. |
| 7 | An event-log source is offered only when its message file lies in the program's folder. |
| 8 | A vendor folder is removed only when it is completely empty and sits directly in Program Files, Common Files, ProgramData or AppData. A vendor key only when it has no subkey and no value and sits directly under `SOFTWARE`. Windows' own and hardware vendors' keys never. |
| 9 | When the Recycle Bin refuses an item, nothing is deleted permanently unless the permanent option is chosen in the dialog. |
| 10 | Store app removed for this account only: only this user's AppData and registry are searched. Removed for all accounts as administrator: all profiles and machine-wide places. Items carrying the app's package family name are "Safe"; items found by name only are "Review". |

## Where the code is

| SrNo. | File | What |
|---|---|---|
| 1 | `Evict.Core/Util/LeftoverPlaces.cs` | Pure rules: PATH entries, dot-folders, vendor containers and keys, what automatic mode may remove |
| 2 | `Evict.Core/Services/LeftoverScanner.cs` | New searches; `FingerprintForAppx`; `UserScopeOnly` |
| 3 | `Evict.Core/Services/LeftoverCleaner.cs` | PATH entry removal, "scheduled for restart" result, empty vendor folder/key |
| 4 | `Evict.App/ViewModels/UninstallWizardViewModel.cs` | Automatic mode, permanent-delete choice, Store-app leftovers, History on close |
| 5 | `Evict.App/ViewModels/WindowsAppsViewModel.cs` | Search after a Store app is removed |
| 6 | `tests/Evict.Core.Tests/LeftoverCompletenessTests.cs`, `scripts/tests/test_windows_leftovers_complete.py` | Tests |
