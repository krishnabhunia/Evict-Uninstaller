# Lists: columns at the left, shaded rows (Evict 4.8.0, column drag fixed in 4.8.1)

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
| 1 | Wide window | The wide text column has its own width; the last column holds the spare width, so the shading, the selection and a click reach the right edge of the list |
| 2 | Narrow window, or the details panel open | The columns shrink as before, down to the same minimum widths; nothing is cut that was not cut before |
| 3 | A name longer than its column | It ends with "…" and its tags (Bundleware, Problem, Bloatware, Non-removable) stay beside it; the full name shows on hover. In the History list the hint gives the name above the package ID |
| 4 | Drag a column edge | That one column becomes wider or narrower and the columns after it move along; no other column changes its width. The last column gives up its spare width first, and when the columns are wider than the list, the list scrolls sideways. After a drag the list keeps your widths until the page is opened again (4.8.1) |
| 5 | Mouse over a row | A slightly stronger shade than before, because the old hover colour is almost the same as the row shade |
| 6 | Selected row, ticked row | Unchanged colours; they win over the shading |
| 7 | Lists with groups (Browser extensions, History) | The shading starts again in each group |

## Colours

| SrNo. | Theme | Plain row | Shaded row | Mouse over |
|---|---|---|---|---|
| 1 | Light | `#FFFFFF` | `#F1F4F8` | `#E2EAF4` |
| 2 | Dark | `#19212C` | `#232D3B` | `#2C3A4E` |

Every text colour used in the lists keeps a contrast of at least 4.5 : 1 on the shaded row and on the mouse-over shade, in both themes (checked by the tests).

## Why 4.8.0 could not be dragged (fixed in 4.8.1)

4.8.0 kept the columns at the left with WPF "star" widths (a column that takes a share of the spare width) and a width limit on the name column. With a star column in a list, WPF does not simply widen the column you drag: it takes the width from the columns to its right, and only from columns that can be resized themselves. The last column of Programs cannot be resized, so "Last used" could not be widened at all, and a wider Name squeezed Size, Installed and Last used. 4.8.1 uses plain pixel widths on these four lists and sets the two special columns in code (`ColumnFit`): the wide text column shrinks only when the list is too narrow, and the last column takes what is left.

## Lines between the column titles (4.9.0)

Approved design canvas: <https://claude.ai/artifact/J6WQnh3bh7dNz1CP9hy4DK> (LS2, option B).

| SrNo. | Part | What you see |
|---|---|---|
| 1 | Header of the five lists | A short line (16 px high) between the column titles. The rows have no vertical lines |
| 2 | Where a line stands | Only at a column edge that can be dragged: none after the checkbox column, none after the last column |
| 3 | Mouse on a line | The line turns orange and thicker and the pointer becomes the resize pointer |
| 4 | Where the mouse can grab | About 10 px around the line: the end of one title and the start of the next (Browser extensions: 6 px before the line) |
| 5 | Other lists | No lines, as before |

How it is made: `Styles/Controls.xaml` has the two grips `Header.Grip.Right` and `Header.Grip.Left`; the header templates (`DataGrid.ColumnHeader`, `GridViewHeader`) use them. A list switches the lines on with `controls:HeaderGrip.Lines="True"` (`Controls/HeaderGrip.cs`), set in `DataGrid.Compact`, in `ListView.Striped` and on the two Updates lists. WPF hides the grip of a column that cannot be resized, and the line is part of the grip, so a line never stands where a drag would do nothing. Tests: `scripts/tests/test_windows_lists_header_lines.py`.

## Not changed

The other lists (Startup, Windows updates, System cleanup, Registry cleaner, Excluded updates, the Info tables, leftover review) keep their columns and plain rows.

## Where it lives

| SrNo. | Part | Files |
|---|---|---|
| 1 | Column widths | `windows/src/Evict.App/Views/ProgramsView.xaml`, `Views/WindowsAppsView.xaml`, `Views/SoftwareUpdaterView.xaml` (plain pixel widths; the name cells dock their tags so the name can end with "…") |
| 2 | Widths and dragging | `Controls/ColumnFit.cs` (`ColumnFit.Enabled` on the list, `ColumnFit.Role="Shrink"` or `"Fill"` on a column), set in `DataGrid.Compact` and on the two Updates lists; the width rules are in `windows/src/Evict.Core/Util/ColumnWidths.cs` |
| 3 | Row shading | `Styles/DataGrid.xaml` → `DataGrid.Row.Compact`; `Views/SoftwareUpdaterView.xaml` → `Updates.Row`; `Styles/Controls.xaml` → `ListView.Striped` |
| 4 | Colours | `Themes/Light.xaml`, `Themes/Dark.xaml` → `Brush.Row.Alt`, `Brush.Row.Hover.Strong` |
| 5 | Tests | `scripts/tests/test_windows_lists_left_columns_row_shading.py`, `windows/tests/Evict.Core.Tests/ColumnWidthsTests.cs` |

## Not verified

The app was compiled and the source-level tests pass, but the lists were not seen running on a Windows PC. Check first: the place of the columns on a wide and on a narrow window, a drag of the Name column edge, the shading under the mouse and on a selected row, and both themes.
