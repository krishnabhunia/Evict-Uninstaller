"""WPF UI contracts for the lists: columns packed to the left, every second row shaded (design LS1, option A).

Programs, Store apps, Browser extensions and the two Updates lists (Available, History). The wide text column
has the width its values need, the next columns follow straight after it, and the last column takes the spare
width. Every width is a plain pixel width, so each column edge can be dragged with the mouse; the width rules
themselves are unit-tested in windows/tests/Evict.Core.Tests/ColumnWidthsTests.cs.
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
FIT = "{clr-namespace:Evict.App.Controls}"


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def tree(path: Path) -> ET.Element:
    return ET.parse(path).getroot()


def keyed(root: ET.Element, key: str) -> ET.Element:
    return next(node for node in root.iter() if node.get(X + "Key") == key)


def setter(style: ET.Element, prop: str) -> str | None:
    return next((node.get("Value") for node in style.iter(WPF + "Setter") if node.get("Property") == prop), None)


def grid_columns(view: str, index: int = 0) -> list[ET.Element]:
    grid = [node for node in tree(VIEWS / view).iter(WPF + "DataGrid")][index]
    return list(grid.iter(WPF + "DataGridTemplateColumn"))


def column(node: ET.Element) -> dict:
    """A list column: its pixel width, its minimum (the WPF default is 20) and what ColumnFit does with it."""
    return {
        "header": node.get("Header", ""),
        "width": float(node.get("Width")),  # fails on a star width: these lists have none
        "min": float(node.get("MinWidth", 20)),
        "role": node.get(FIT + "ColumnFit.Role", "Fixed"),
        "resizable": node.get("CanUserResize", "True") == "True",
    }


def luminance(colour: str) -> float:
    parts = [int(colour[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    red, green, blue = [p / 12.92 if p <= 0.03928 else ((p + 0.055) / 1.055) ** 2.4 for p in parts]
    return 0.2126 * red + 0.7152 * green + 0.0722 * blue


def contrast(first: str, second: str) -> float:
    high, low = sorted((luminance(first), luminance(second)), reverse=True)
    return (high + 0.05) / (low + 0.05)


def brushes(theme: str) -> dict[str, str]:
    return {node.get(X + "Key"): node.get("Color") for node in tree(APP / "Themes" / theme).iter(WPF + "SolidColorBrush")}


def trigger_list(style: ET.Element) -> list[tuple[str, str, str]]:
    """(property, value, background brush) of the plain triggers of a style or template, in their order."""
    found = []
    for node in style.iter(WPF + "Trigger"):
        background = next((s.get("Value") for s in node.iter(WPF + "Setter") if s.get("Property") == "Background"), "")
        found.append((node.get("Property"), node.get("Value"), background))
    return found


SHADED = [
    ("ItemsControl.AlternationIndex", "1", "{DynamicResource Brush.Row.Alt}"),
    ("IsMouseOver", "True", "{DynamicResource Brush.Row.Hover.Strong}"),
    ("IsSelected", "True", "{DynamicResource Brush.Row.Selected}"),
]


class ListColumnsAtTheLeftTests(unittest.TestCase):
    def shape(self, columns: list[dict]) -> list[tuple]:
        return [(c["header"], c["width"], c["min"], c["role"]) for c in columns]

    def one_fill_at_the_end(self, columns: list[dict], after: int = 0) -> None:
        """One column takes the spare width; it is not dragged itself, every other text column is."""
        fills = [c for c in columns if c["role"] == "Fill"]
        self.assertEqual(len(fills), 1)
        self.assertIs(columns[len(columns) - 1 - after], fills[0])
        self.assertFalse(fills[0]["resizable"])
        self.assertEqual(fills[0]["width"], fills[0]["min"])
        for c in columns:
            if c["role"] == "Shrink":
                self.assertTrue(c["resizable"], c["header"])
                self.assertGreater(c["width"], c["min"], c["header"])

    def test_programs_name_is_360_and_the_other_columns_follow_it(self) -> None:
        nodes = grid_columns("ProgramsView.xaml")
        columns = [column(node) for node in nodes]
        self.assertEqual(self.shape(columns), [
            ("", 44, 20, "Fixed"), ("Name", 360, 220, "Shrink"), ("Size", 120, 20, "Fixed"),
            ("Installed", 110, 20, "Fixed"), ("Last used", 110, 20, "Fixed"), ("", 124, 124, "Fill")])
        self.one_fill_at_the_end(columns)
        # The last column takes the spare width; its button sits at the left, right after "Last used".
        button = next(node for node in nodes[-1].iter(WPF + "Button"))
        self.assertEqual((button.get("Content"), button.get("HorizontalAlignment")), ("Uninstall", "Left"))

    def test_store_apps_app_is_340_and_status_takes_the_spare_width(self) -> None:
        columns = [column(node) for node in grid_columns("WindowsAppsView.xaml")]
        self.assertEqual(self.shape(columns), [
            ("", 44, 20, "Fixed"), ("App", 340, 220, "Shrink"), ("Publisher", 180, 20, "Fixed"), ("Version", 120, 20, "Fixed"),
            ("Type", 90, 20, "Fixed"), ("Size", 90, 20, "Fixed"), ("Status", 200, 200, "Fill")])
        self.one_fill_at_the_end(columns)

    def test_updates_available_columns_have_the_width_of_their_values(self) -> None:
        columns = [column(node) for node in grid_columns("SoftwareUpdaterView.xaml", 0)]
        self.assertEqual(self.shape(columns), [
            ("Select", 38, 38, "Fixed"), ("Program", 300, 145, "Shrink"), ("Package ID", 230, 130, "Shrink"),
            ("Installed", 120, 96, "Shrink"), ("Available", 120, 96, "Shrink"), ("Source", 100, 93, "Shrink"),
            ("Status", 117, 117, "Fill"), ("", 38, 38, "Fixed")])
        self.one_fill_at_the_end(columns, after=1)
        behind = read(VIEWS / "SoftwareUpdaterView.xaml.cs")
        # Showing or hiding Package ID fits the columns again.
        self.assertIn("private void RefitProgramColumns() => ColumnFit.Refit(ProgramsGrid);", behind)
        self.assertRegex(behind, r"PackageIdColumn\.Visibility = packageId;\s*RefitProgramColumns\(\);")

    def test_updates_history_columns_have_the_width_of_their_values(self) -> None:
        nodes = grid_columns("SoftwareUpdaterView.xaml", 1)
        columns = [column(node) for node in nodes]
        self.assertEqual(self.shape(columns), [
            ("When", 70, 70, "Fixed"), ("Program", 300, 150, "Shrink"), ("Version", 260, 155, "Shrink"),
            ("Result", 154, 154, "Fixed"), ("Took", 68, 68, "Fill")])
        self.one_fill_at_the_end(columns)
        grid = [node for node in tree(VIEWS / "SoftwareUpdaterView.xaml").iter(WPF + "DataGrid")][1]
        self.assertEqual(grid.get(FIT + "ColumnFit.Slack"), "12")  # the room this list always kept for its group headers
        # One rule for all four lists: the widths are no longer worked out in this view's own code.
        self.assertNotIn("HistorySizeChanged", read(VIEWS / "SoftwareUpdaterView.xaml") + read(VIEWS / "SoftwareUpdaterView.xaml.cs"))

    def test_every_column_edge_can_be_dragged_with_the_mouse(self) -> None:
        # A star column makes WPF take the width for a dragged column from its neighbours, or refuse the drag
        # (4.8.0). So the four lists have pixel widths only, and ColumnFit gives the Fill column what is left.
        for view, index in (("ProgramsView.xaml", 0), ("WindowsAppsView.xaml", 0), ("SoftwareUpdaterView.xaml", 0), ("SoftwareUpdaterView.xaml", 1)):
            for node in grid_columns(view, index):
                self.assertNotIn("*", node.get("Width"), f"{view}: {node.get('Header')}")
                self.assertNotEqual(node.get("Width"), "Auto", view)
                if node.get("MaxWidth") is not None:
                    self.assertEqual(node.get("MaxWidth"), node.get("Width"), view)  # only the 38 px button columns
        styles = tree(APP / "Styles" / "DataGrid.xaml")
        self.assertEqual(setter(keyed(styles, "DataGrid.Compact"), "controls:ColumnFit.Enabled"), "True")
        for grid in tree(VIEWS / "SoftwareUpdaterView.xaml").iter(WPF + "DataGrid"):
            self.assertEqual(grid.get(FIT + "ColumnFit.Enabled"), "True", grid.get(X + "Name"))

        source = read(APP / "Controls" / "ColumnFit.cs")
        for event in ("DragStarted", "DragDelta", "DragCompleted"):
            self.assertIn(f"grid.AddHandler(Thumb.{event}Event, {event}, handledEventsToo: true);", source)
        self.assertIn("Thumb { TemplatedParent: DataGridColumnHeader { Column: not null } }", source)
        # A drag marks the list, and from then on only the Fill column is set: the user's widths stay.
        self.assertIn("if (IsColumnGrip(e)) ((DataGrid)sender).SetValue(UserSizedProperty, true);", source)
        self.assertIn("var shrink = userSized ? new List<DataGridColumn>()", source)
        self.assertIn("ColumnWidths.Shrink(", source)
        self.assertIn("ColumnWidths.Fill(viewport, others, fillMinimum)", source)
        # Pixel widths only: the helper never sets a star or automatic width.
        self.assertIn("column.Width = new DataGridLength(width);", source)
        self.assertNotIn("DataGridLengthUnitType", source)
        self.assertFalse((APP / "Controls" / "ColumnCaps.cs").exists())
        for path in list(APP.rglob("*.xaml")) + list(APP.rglob("*.cs")):
            if "bin" in path.parts or "obj" in path.parts:
                continue
            self.assertNotIn("ColumnCaps", read(path), path.name)

    def test_a_long_name_ends_with_dots_and_keeps_its_tags_in_the_narrower_column(self) -> None:
        # A horizontal StackPanel gives its text endless width, so the text cannot end with "…" and pushes the tags
        # out of the column. A left-aligned DockPanel docks the tags first and gives the name the width that is left.
        cases = (("ProgramsView.xaml", 1, ["Problem", "Bundleware"], ["{Binding Name}"]),
                 ("WindowsAppsView.xaml", 1, ["Non-removable", "Bloatware"], ["{Binding Name}", "{Binding PackageName}"]))
        for view, index, tags, names in cases:
            cell = grid_columns(view)[index]
            dock = next(node for node in cell.iter(WPF + "DockPanel"))
            self.assertEqual(dock.get("HorizontalAlignment"), "Left", view)
            children = list(dock)
            docked = [child for child in children if child.get(WPF + "DockPanel.Dock") or child.get("DockPanel.Dock")]
            self.assertEqual([next(child.iter(WPF + "TextBlock")).get("Text") for child in docked], tags, view)
            self.assertTrue(all((child.get("DockPanel.Dock") or child.get(WPF + "DockPanel.Dock")) == "Right" for child in docked), view)
            # The name is the last child, so it fills what the tags leave.
            texts = [children[-1]] if children[-1].tag == WPF + "TextBlock" else list(children[-1].iter(WPF + "TextBlock"))
            self.assertEqual([text.get("Text") for text in texts], names, view)
            for text in texts:
                self.assertEqual(text.get("ToolTip"), text.get("Text"), view)  # the whole name on hover
                self.assertIsNone(text.get("MaxWidth"), view)                  # a wider column shows more of the name
            for panel in cell.iter(WPF + "StackPanel"):
                if panel.get("Orientation") == "Horizontal":
                    self.assertEqual([n.get("Text") for n in panel.iter(WPF + "TextBlock") if n.get("Text") in names], [], view)
        # Updates, History: the hint gives the whole name above the package ID.
        program = grid_columns("SoftwareUpdaterView.xaml", 1)[1]
        hint = next(node for node in program.iter(WPF + "TextBlock.ToolTip"))
        self.assertEqual([node.get("Text") for node in hint.iter(WPF + "TextBlock")], ["{Binding Name}", "{Binding PackageId}"])

    def test_browser_extensions_columns_already_sit_at_the_left(self) -> None:
        root = tree(VIEWS / "BrowserExtensionsView.xaml")
        widths = [node.get("Width") for node in root.iter(WPF + "GridViewColumn")]
        self.assertEqual(widths, ["40", "340", "100", "80", "100", "110", "80", "220"])


class ListRowShadingTests(unittest.TestCase):
    def test_programs_and_store_apps_shade_every_second_row(self) -> None:
        styles = tree(APP / "Styles" / "DataGrid.xaml")
        self.assertEqual(setter(keyed(styles, "DataGrid.Compact"), "AlternationCount"), "2")
        # Shade first, then hover, then selected: a later trigger wins in WPF.
        self.assertEqual(trigger_list(keyed(styles, "DataGrid.Row.Compact")), SHADED)

    def test_updates_lists_shade_every_second_row(self) -> None:
        root = tree(VIEWS / "SoftwareUpdaterView.xaml")
        row = keyed(root, "Updates.Row")
        self.assertEqual(trigger_list(row)[:3], SHADED)
        # The ticked-row and current-row rules still come after the shading.
        order = [node.tag.replace(WPF, "") for node in next(node for node in row if node.tag == WPF + "Style.Triggers")]
        self.assertEqual(order, ["Trigger", "Trigger", "Trigger", "DataTrigger", "MultiDataTrigger"])
        self.assertNotIn("{DynamicResource Brush.Row.Hover}", ET.tostring(row, encoding="unicode"))
        grids = [node for node in root.iter(WPF + "DataGrid")]
        self.assertEqual([grid.get(X + "Name") for grid in grids], ["ProgramsGrid", "HistoryGrid"])
        for grid in grids:
            self.assertEqual(grid.get("AlternationCount"), "2", grid.get(X + "Name"))
            self.assertEqual(grid.get("RowStyle"), "{StaticResource Updates.Row}")

    def test_browser_extensions_shade_every_second_row(self) -> None:
        controls = tree(APP / "Styles" / "Controls.xaml")
        striped = keyed(controls, "ListView.Striped")
        self.assertEqual(striped.get("BasedOn"), "{StaticResource ListView.Flat}")
        self.assertEqual(setter(striped, "AlternationCount"), "2")
        self.assertEqual(trigger_list(striped), SHADED)
        # Same row as the plain list: padding, divider line and the column presenter.
        plain = keyed(controls, "ListView.Flat")
        item = lambda style: next(node for node in style.iter(WPF + "Style") if node.get("TargetType") == "ListViewItem")
        self.assertEqual(setter(item(striped), "Padding"), setter(item(plain), "Padding"))
        border = lambda style: next(node for node in style.iter(WPF + "Border")).attrib
        self.assertEqual(border(striped), border(plain))
        self.assertEqual(len(list(striped.iter(WPF + "GridViewRowPresenter"))), 1)
        users = sorted(path.name for path in VIEWS.glob("*.xaml") if "ListView.Striped" in read(path))
        self.assertEqual(users, ["BrowserExtensionsView.xaml"])

    def test_other_lists_keep_plain_rows(self) -> None:
        styles = tree(APP / "Styles" / "DataGrid.xaml")
        plain = [("IsMouseOver", "True", "{DynamicResource Brush.Row.Hover}"), ("IsSelected", "True", "{DynamicResource Brush.Row.Selected}")]
        self.assertEqual(trigger_list(keyed(styles, "DataGrid.Row")), plain)
        self.assertIsNone(setter(keyed(styles, "DataGrid.Flat"), "controls:ColumnFit.Enabled"))
        controls = tree(APP / "Styles" / "Controls.xaml")
        for key in ("ListView.Flat", "ListView.Rows"):
            style = keyed(controls, key)
            own = [node for node in style if node.tag == WPF + "Setter" and node.get("Property") == "AlternationCount"]
            self.assertEqual(own, [], key)
            self.assertNotIn("Brush.Row.Alt", ET.tostring(style, encoding="unicode"), key)
        # The shade is used by the three row styles of the five lists and nowhere else.
        users = sorted(str(path.relative_to(APP)).replace("\\", "/") for path in APP.rglob("*.xaml")
                       if "bin" not in path.parts and "obj" not in path.parts and "Brush.Row.Alt}" in read(path))
        self.assertEqual(users, ["Styles/Controls.xaml", "Styles/DataGrid.xaml", "Views/SoftwareUpdaterView.xaml"])
        excluded = read(VIEWS / "UpdateExclusionsView.xaml")
        self.assertIn('BasedOn="{StaticResource DataGrid.Row}"', excluded)
        self.assertNotIn("Updates.Row", excluded)

    def test_the_shades_are_clear_and_keep_the_text_readable_in_both_themes(self) -> None:
        text = ("Brush.Text.Primary", "Brush.Text.Secondary", "Brush.Text.Tertiary", "Brush.Accent.Text",
                "Brush.Danger.Text", "Brush.Success", "Brush.Warning", "Brush.Info")
        expected = {"Light.xaml": ("#F1F4F8", "#E2EAF4"), "Dark.xaml": ("#232D3B", "#2C3A4E")}
        for theme, (shade, hover) in expected.items():
            colours = brushes(theme)
            self.assertEqual((colours["Brush.Row.Alt"], colours["Brush.Row.Hover.Strong"]), (shade, hover), theme)
            for background in (shade, hover):
                for key in text:
                    self.assertGreaterEqual(contrast(background, colours[key]), 4.5, f"{theme}: {key} on {background}")
            # The shade can be told from a plain row, hover from the shade, and neither is the selected colour.
            self.assertGreaterEqual(contrast(shade, colours["Brush.Card.Background"]), 1.08, theme)
            self.assertGreaterEqual(contrast(hover, shade), 1.08, theme)
            self.assertNotIn(colours["Brush.Row.Selected"], (shade, hover), theme)


if __name__ == "__main__":
    unittest.main()
