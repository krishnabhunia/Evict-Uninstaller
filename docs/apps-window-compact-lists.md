# Apps window: compact lists (Evict 4.6.0)

Approved design canvas: <https://claude.ai/artifact/PoAMjzxMGmV6w6nhvotCQt> (option B, "balanced"). It covers the three pages of **Apps**: Programs, Store apps and Browser extensions. Windows only.

## What changed

| SrNo. | Part | Before | Now |
|---|---|---|---|
| 1 | Heading | Title (22 px) with the subtitle on a second line | Title (20 px) and subtitle on one line, on the three Apps pages only |
| 2 | Search and buttons | A band of their own inside each page | On the same line as the Programs · Store apps · Browser extensions tabs |
| 3 | Stat cards (Programs) | Four cards: installed, recently installed, large, uninstall issues | Removed; the same counts are on the All, Recently installed, Large and Problems chips |
| 4 | Rows (Programs, Store apps) | 48 px rows, 40 px list header | 44 px rows, 34 px list header; text sizes unchanged (13 px name, 12.5 px second line) |
| 5 | Details panel (Programs) | 370 px wide, always shown, with "Select a program to see its details" when empty | 340 px wide, shown only after a program is clicked; the list has the full width until then |
| 6 | Uninstall, Force Uninstall, Remove entry | At the end of the panel, scrolled out of view on small windows | Fixed at the bottom of the panel; the details above them scroll |
| 7 | Uninstall on each row | 104 px column, the word was cut to "Uninstal" | 124 px column, the whole word |
| 8 | Descriptions (Store apps, Browser extensions) | 13 px text beside the search box | One 12 px line above the list |

Browser extension rows already were about 41 px high, so that list keeps its rows.

## How the details panel behaves

| SrNo. | Action | Result |
|---|---|---|
| 1 | Click a program, or move to it with the arrow keys | The panel opens for that program |
| 2 | Right-click a program | Only the menu opens |
| 3 | Tick a program's checkbox, or press Uninstall on its row | The panel does not open |
| 4 | × on the panel | The panel closes; the program stays selected. A click on that program opens the panel again (4.7.1) |
| 5 | Double-click a program | The panel opens, also after × and when the switch is off |
| 6 | Details switch beside the tabs, off | The panel never opens on a click; double-click still opens it |
| 7 | The selected program leaves the list (filter, search, refresh) | The panel closes and stays closed until a program is clicked; a right-click after that still opens only the menu (4.7.1) |

The selection bar for ticked programs is unchanged: it replaces the count line under the list.

## Where it lives

| SrNo. | Part | Files |
|---|---|---|
| 1 | One-line heading, toolbar beside the tabs | `windows/src/Evict.App/MainWindow.xaml`, `ViewModels/MainViewModel.cs` (`IsCompactHeader`) |
| 2 | The three toolbars | `Views/HeaderToolbars.xaml`, `Views/HeaderToolbarSelector.cs`, merged in `App.xaml` |
| 3 | Compact rows | `Styles/DataGrid.xaml` → `DataGrid.Compact`, `DataGrid.Row.Compact`, `DataGrid.ColumnHeader.Compact` (every other list keeps `DataGrid.Flat`) |
| 4 | Programs page and details panel | `Views/ProgramsView.xaml`, `Views/ProgramsView.xaml.cs`, `ViewModels/ProgramsViewModel.cs` (`IsDetailsOpen`, `IsDetailsVisible`, `OnRowChosen`, `OpenDetails`, `CloseDetails`) |
| 5 | Store apps, Browser extensions | `Views/WindowsAppsView.xaml`, `Views/BrowserExtensionsView.xaml` |
| 6 | Tests | `scripts/tests/test_windows_apps_compact_lists.py` |

## Rows visible

For a maximized 1920 × 1032 window; counts are estimates from the design, not measured on a PC.

| SrNo. | Text size | Before | Now |
|---|---|---|---|
| 1 | 100% | about 12 | about 17 |
| 2 | 120% (default) | 9 | about 13 |
| 3 | 150% | about 5 | about 9 |

## Not verified

The app was compiled and the source-level tests pass, but the pages were not seen running on a Windows PC. Check first: the search box and buttons on the tab line (also in a narrow window and at a large text size), the panel opening and closing, and the whole word "Uninstall" on each row.
