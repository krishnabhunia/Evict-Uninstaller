# Lists: columns at the left, shaded rows (Evict 4.8.0)

Approved design canvas: <https://claude.ai/artifact/HCA8B153g6Wsyx8bKG1cq9> (LS1, option A). Windows only.

## What was wrong

| SrNo. | Problem | Cause |
|---|---|---|
| 1 | Size, Installed, Last used and Uninstall sat at the right edge, far from the program name | The Name column took all the spare width of the list (about 450 px of empty space on a wide window) |
| 2 | A row was hard to follow across the list | Every row was white |

The column titles and the values were already left-aligned inside their columns; only the place of the columns changed.

## What changed

| SrNo. | List | Columns before | Columns now | Rows |
|---|---|---|---|---|
| 1 | Programs | Name stretched; the rest at the right edge | Name stops at 360 px, then Size, Installed, Last used and Uninstall follow | Every second row shaded |
| 2 | Store apps | App stretched; the rest at the right edge | App stops at 340 px, the rest follow; Status takes the spare width | Every second row shaded |
| 3 | Browser extensions | Already together at the left | No change | Every second row shaded |
| 4 | Updates, Available | Six columns spread across the whole width | Program 300, Package ID 230, Installed 120, Available 120, Source 100 px at most; Status takes the spare width | Every second row shaded |
| 5 | Updates, History | Program and Version stretched | Program 300 and Version 260 px at most; the rest follow | Every second row shaded |

## How it behaves

| SrNo. | Case | Result |
|---|---|---|
| 1 | Wide window | The wide text column stops at its width; the last column holds the spare width, so the shading, the selection and a click reach the right edge of the list |
| 2 | Narrow window, or the details panel open | The columns shrink as before, down to the same minimum widths; nothing is cut that was not cut before |
| 3 | A name longer than its column | It ends with "…" and its tags (Bundleware, Problem, Bloatware, Non-removable) stay beside it; the full name shows on hover. In the History list the hint gives the name above the package ID |
| 4 | Drag a column edge | The column becomes as wide as you drag it (the width limit is lifted on the first drag). The History list sets its widths again when the window is resized, as before |
| 5 | Mouse over a row | A slightly stronger shade than before, because the old hover colour is almost the same as the row shade |
| 6 | Selected row, ticked row | Unchanged colours; they win over the shading |
| 7 | Lists with groups (Browser extensions, History) | The shading starts again in each group |

## Colours

| SrNo. | Theme | Plain row | Shaded row | Mouse over |
|---|---|---|---|---|
| 1 | Light | `#FFFFFF` | `#F1F4F8` | `#E2EAF4` |
| 2 | Dark | `#19212C` | `#232D3B` | `#2C3A4E` |

Every text colour used in the lists keeps a contrast of at least 4.5 : 1 on the shaded row and on the mouse-over shade, in both themes (checked by the tests).

## Not changed

The other lists (Startup, Windows updates, System cleanup, Registry cleaner, Excluded updates, the Info tables, leftover review) keep their columns and plain rows.

## Where it lives

| SrNo. | Part | Files |
|---|---|---|
| 1 | Column widths | `windows/src/Evict.App/Views/ProgramsView.xaml`, `Views/WindowsAppsView.xaml`, `Views/SoftwareUpdaterView.xaml` (`MaxWidth` on the columns; the name cells dock their tags so the name can end with "…"), `Views/SoftwareUpdaterView.xaml.cs` (`HistorySizeChanged`) |
| 2 | Width limit lifted on a drag | `Controls/ColumnCaps.cs` (`ColumnCaps.LiftOnDrag`), set in `DataGrid.Compact` and on the Available list |
| 3 | Row shading | `Styles/DataGrid.xaml` → `DataGrid.Row.Compact`; `Views/SoftwareUpdaterView.xaml` → `Updates.Row`; `Styles/Controls.xaml` → `ListView.Striped` |
| 4 | Colours | `Themes/Light.xaml`, `Themes/Dark.xaml` → `Brush.Row.Alt`, `Brush.Row.Hover.Strong` |
| 5 | Tests | `scripts/tests/test_windows_lists_left_columns_row_shading.py` |

## Not verified

The app was compiled and the source-level tests pass, but the lists were not seen running on a Windows PC. Check first: the place of the columns on a wide and on a narrow window, a drag of the Name column edge, the shading under the mouse and on a selected row, and both themes.
