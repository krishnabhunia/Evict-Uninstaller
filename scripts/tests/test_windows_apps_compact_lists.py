"""WPF UI contracts for the compact Apps window (design AL2, option B).

Programs, Store apps and Browser extensions give the list the room: no stat cards, search and
buttons beside the page tabs, 44 px rows, and a details panel that opens only for a clicked program.
These are source-level checks; GitHub Actions additionally builds and tests the native app.
"""
from __future__ import annotations

import re
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / "windows" / "src" / "Evict.App"
VIEWS = APP / "Views"
WPF = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
X = "{http://schemas.microsoft.com/winfx/2006/xaml}"


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def tree(path: Path) -> ET.Element:
    return ET.parse(path).getroot()


def keyed(root: ET.Element, key: str) -> ET.Element:
    return next(node for node in root.iter() if node.get(X + "Key") == key)


def setter(style: ET.Element, prop: str) -> str | None:
    return next((node.get("Value") for node in style.iter(WPF + "Setter") if node.get("Property") == prop), None)


class AppsWindowCompactListTests(unittest.TestCase):
    def test_programs_has_no_stat_cards_and_no_toolbar_of_its_own(self) -> None:
        text = read(VIEWS / "ProgramsView.xaml")
        root = tree(VIEWS / "ProgramsView.xaml")
        self.assertFalse(any(node.tag == WPF + "UniformGrid" for node in root.iter()))
        for label in ("INSTALLED PROGRAMS", "RECENTLY INSTALLED", "LARGE PROGRAMS", "UNINSTALL ISSUES"):
            self.assertNotIn(label, text)
        self.assertNotIn("TextBox.Search", text)
        self.assertNotIn("Select a program to see its details", text)
        # The four counts stay on the filter chips.
        for binding in ("CountAll", "CountRecent", "CountLarge", "CountInfrequent", "CountBundleware", "CountBroken"):
            self.assertEqual(text.count("{Binding " + binding + "}"), 1, binding)

    def test_compact_rows_keep_the_fonts_and_leave_other_lists_alone(self) -> None:
        styles = tree(APP / "Styles" / "DataGrid.xaml")
        self.assertEqual(setter(keyed(styles, "DataGrid.Row"), "MinHeight"), "48")
        self.assertEqual(setter(keyed(styles, "DataGrid.Flat"), "ColumnHeaderHeight"), "40")
        self.assertEqual(setter(keyed(styles, "DataGrid.Row.Compact"), "MinHeight"), "44")
        compact = keyed(styles, "DataGrid.Compact")
        self.assertEqual(compact.get("BasedOn"), "{StaticResource DataGrid.Flat}")
        self.assertEqual(setter(compact, "ColumnHeaderHeight"), "34")
        self.assertEqual(setter(compact, "RowStyle"), "{StaticResource DataGrid.Row.Compact}")
        self.assertEqual(setter(keyed(styles, "Cell.Primary"), "FontSize"), "13")
        self.assertEqual(setter(keyed(styles, "Cell.Secondary"), "FontSize"), "12.5")
        for view in ("ProgramsView.xaml", "WindowsAppsView.xaml"):
            grids = [node for node in tree(VIEWS / view).iter(WPF + "DataGrid")]
            self.assertEqual([grid.get("Style") for grid in grids], ["{StaticResource DataGrid.Compact}"], view)
        # Only the two Apps lists use the compact style.
        users = sorted(path.name for path in VIEWS.glob("*.xaml") if "DataGrid.Compact" in read(path))
        self.assertEqual(users, ["ProgramsView.xaml", "WindowsAppsView.xaml"])

    def test_uninstall_column_fits_the_whole_word(self) -> None:
        root = tree(VIEWS / "ProgramsView.xaml")
        columns = [node for node in root.iter(WPF + "DataGridTemplateColumn")]
        last = columns[-1]
        self.assertTrue(any(node.get("Content") == "Uninstall" for node in last.iter(WPF + "Button")))
        # Since design LS1 the column also takes the spare width of the list, so the 124 px is its minimum.
        self.assertGreaterEqual(float(last.get("MinWidth")), 124)
        self.assertGreaterEqual(float(last.get("Width")), 124)

    def test_details_panel_opens_for_a_clicked_program_and_pins_its_buttons(self) -> None:
        root = tree(VIEWS / "ProgramsView.xaml")
        panel = next(node for node in root.iter(WPF + "Border") if "IsDetailsVisible" in node.get("Visibility", ""))
        self.assertEqual(panel.get("Width"), "340")
        commands = lambda node: [b.get("Command", "") for b in node.iter(WPF + "Button")]
        scroll = next(node for node in panel.iter(WPF + "ScrollViewer"))
        pinned = ("UninstallOneCommand", "ForceUninstallCommand", "RemoveEntryCommand")
        for name in pinned:
            self.assertTrue(any(name in command for command in commands(panel)), name)
            self.assertFalse(any(name in command for command in commands(scroll)), name + " must not scroll away")
        self.assertTrue(any("CloseDetailsCommand" in command for command in commands(panel)))
        grid = next(node for node in root.iter(WPF + "DataGrid"))
        self.assertEqual(grid.get("SelectionChanged"), "OnSelectionChanged")

        model = read(APP / "ViewModels" / "ProgramsViewModel.cs")
        self.assertIn("public bool IsDetailsVisible => ShowDetails && IsDetailsOpen && SelectedItem != null;", model)
        self.assertRegex(model, r"public void OnRowChosen\(bool quiet\)\s*\{\s*if \(!quiet && SelectedItem != null\) IsDetailsOpen = true;")
        self.assertRegex(model, r"private void CloseDetails\(\) => IsDetailsOpen = false;")
        behind = read(VIEWS / "ProgramsView.xaml.cs")
        # A right-click opens only the menu; a row's checkbox or Uninstall button does not open the panel.
        self.assertIn("Mouse.RightButton == MouseButtonState.Pressed", behind)
        self.assertIn("ButtonBase", behind)
        self.assertIn("vm.OpenDetails();", behind)

    def test_details_reopen_on_the_selected_row_and_reset_when_the_selection_is_lost(self) -> None:
        root = tree(VIEWS / "ProgramsView.xaml")
        grid = next(node for node in root.iter(WPF + "DataGrid"))
        # A click on the row that is already selected raises no SelectionChanged.
        self.assertEqual(grid.get("MouseLeftButtonUp"), "OnRowMouseUp")
        behind = read(VIEWS / "ProgramsView.xaml.cs")
        handler = behind[behind.index("private void OnRowMouseUp"):behind.index("private static bool IsOverButton")]
        self.assertIn("FindRow(d) == null || IsOverButton(d)", handler)
        self.assertIn("vm.OnRowChosen(quiet: false);", handler)
        self.assertNotIn("RightButton", handler)  # a right-click still opens only the menu
        model = read(APP / "ViewModels" / "ProgramsViewModel.cs")
        changed = model[model.index("partial void OnSelectedItemChanged"):model.index("partial void OnSelectedTabChanged")]
        self.assertIn("if (value == null) IsDetailsOpen = false;", changed)
        self.assertIn("value?.EnsureIcon();", changed)

    def test_search_and_buttons_sit_beside_the_tabs(self) -> None:
        bars = tree(VIEWS / "HeaderToolbars.xaml")
        expected = {
            "Toolbar.Programs": ("SearchText", "RefreshCommand", "ShowDetails", "ToggleWidgetCommand"),
            "Toolbar.WindowsApps": ("SearchText", "RefreshCommand"),
            "Toolbar.Extensions": ("SearchText", "RefreshCommand", "ShowBuiltIn"),
        }
        for key, bindings in expected.items():
            body = ET.tostring(keyed(bars, key), encoding="unicode")
            self.assertIn("TextBox.Search", body, key)
            for binding in bindings:
                self.assertIn(binding, body, f"{key}: {binding}")
        self.assertEqual(len(list(keyed(bars, "Toolbar.None"))), 0)
        self.assertIn('Source="Views/HeaderToolbars.xaml"', read(APP / "App.xaml"))

        shell = tree(APP / "MainWindow.xaml")
        host = next(node for node in shell.iter(WPF + "ContentControl") if "HeaderToolbars" in node.get("ContentTemplateSelector", ""))
        self.assertEqual(host.get("Content"), "{Binding CurrentPage}")
        self.assertIn("IsCompactHeader", host.get("Visibility", ""))
        self.assertEqual(host.get("HorizontalAlignment"), "Right")

        selector = read(VIEWS / "HeaderToolbarSelector.cs")
        for model, key in (("ProgramsViewModel", "Toolbar.Programs"), ("WindowsAppsViewModel", "Toolbar.WindowsApps"),
                           ("BrowserExtensionsViewModel", "Toolbar.Extensions")):
            self.assertRegex(selector, re.escape(model) + r'\s*=>\s*"' + re.escape(key) + '"')
        for view in ("WindowsAppsView.xaml", "BrowserExtensionsView.xaml"):
            self.assertNotIn("TextBox.Search", read(VIEWS / view), view)
            self.assertNotIn("RefreshCommand", read(VIEWS / view), view)

    def test_one_line_heading_only_on_the_three_apps_pages(self) -> None:
        model = read(APP / "ViewModels" / "MainViewModel.cs")
        self.assertIn("public bool IsCompactHeader => CurrentKey is PageKey.Programs or PageKey.WindowsApps or PageKey.BrowserExtensions;", model)
        self.assertIn("[NotifyPropertyChangedFor(nameof(IsCompactHeader))] private PageKey _currentKey", model)
        shell = read(APP / "MainWindow.xaml")
        self.assertIn('FontSize="22"', shell)  # every other page keeps its heading
        self.assertIn('FontSize="20"', shell)
        self.assertEqual(shell.count("{Binding CurrentSubtitle}"), 2)

    def test_store_apps_and_extensions_keep_their_filters_and_descriptions(self) -> None:
        apps = read(VIEWS / "WindowsAppsView.xaml")
        for binding in ("OnlyBloatware", "ShowSystem", "ShowFrameworks", "SelectBloatwareCommand", "AllUsers",
                        "AlsoRemoveProvisioned", "StatusText", "IsBusy", "RemoveSelectedCommand", "OperationResultsText"):
            self.assertIn(binding, apps)
        self.assertIn("Apps marked non-removable by Windows are greyed out.", apps)
        extensions = read(VIEWS / "BrowserExtensionsView.xaml")
        # Since design LS1 the list uses ListView.Striped: ListView.Flat rows with every second row shaded.
        for binding in ("StatusText", "IsBusy", "RemoveSelectedCommand", "ListView.Striped"):
            self.assertIn(binding, extensions)
        self.assertIn("Removal requires the browser to be closed.", extensions)


if __name__ == "__main__":
    unittest.main()
