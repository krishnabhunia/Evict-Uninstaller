"""WPF UI contracts for the lines between the column titles (design LS2, option B).

A short line in the list header marks each column edge that can be dragged with the mouse; about 10 px around
it take the mouse. The five lists of design LS1 have them: Programs, Store apps, Browser extensions and the two
Updates lists. These are source-level checks; GitHub Actions additionally builds and tests the native app.
"""
from __future__ import annotations

import unittest
import xml.etree.ElementTree as ET
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / "windows" / "src" / "Evict.App"
VIEWS = APP / "Views"
WPF = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
X = "{http://schemas.microsoft.com/winfx/2006/xaml}"
LINES = "{clr-namespace:Evict.App.Controls}HeaderGrip.Lines"


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def tree(path: Path) -> ET.Element:
    return ET.parse(path).getroot()


def keyed(root: ET.Element, key: str) -> ET.Element:
    return next(node for node in root.iter() if node.get(X + "Key") == key)


def setter(style: ET.Element, prop: str) -> str | None:
    return next((node.get("Value") for node in style if node.tag == WPF + "Setter" and node.get("Property") == prop), None)


def named(root: ET.Element, name: str) -> ET.Element:
    return next(node for node in root.iter() if node.get(X + "Name") == name)


def luminance(colour: str) -> float:
    parts = [int(colour[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    red, green, blue = [p / 12.92 if p <= 0.03928 else ((p + 0.055) / 1.055) ** 2.4 for p in parts]
    return 0.2126 * red + 0.7152 * green + 0.0722 * blue


def contrast(first: str, second: str) -> float:
    high, low = sorted((luminance(first), luminance(second)), reverse=True)
    return (high + 0.05) / (low + 0.05)


class HeaderLineTests(unittest.TestCase):
    def setUp(self) -> None:
        self.controls = tree(APP / "Styles" / "Controls.xaml")
        self.grid = tree(APP / "Styles" / "DataGrid.xaml")

    def test_the_line_is_short_and_shows_only_on_lists_that_ask_for_it(self) -> None:
        grip = keyed(self.controls, "Header.Grip.Right")
        self.assertEqual((setter(grip, "Width"), setter(grip, "HorizontalAlignment"), setter(grip, "Cursor")), ("6", "Right", "SizeWE"))
        line = named(grip, "Line")
        # Option B: a short line, not the full height of the header (34 px on the Apps lists, 32 px on Updates).
        self.assertEqual((line.get("Width"), line.get("Height"), line.get("VerticalAlignment")), ("1", "16", "Center"))
        self.assertEqual(line.get("HorizontalAlignment"), "Right")
        self.assertEqual(line.get("Background"), "{DynamicResource Brush.Header.Grip}")
        self.assertEqual(line.get("Visibility"), "Collapsed")
        shown = next(node for node in grip.iter(WPF + "Trigger") if node.get("Property") == "controls:HeaderGrip.Lines")
        self.assertEqual([(s.get("TargetName"), s.get("Property"), s.get("Value")) for s in shown], [("Line", "Visibility", "Visible")])
        source = read(APP / "Controls" / "HeaderGrip.cs")
        self.assertIn('"Lines", typeof(bool), typeof(HeaderGrip), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits)', source)

    def test_the_line_turns_orange_under_the_mouse_and_while_dragging(self) -> None:
        grip = keyed(self.controls, "Header.Grip.Right")
        states = []
        for trigger in grip.iter(WPF + "MultiTrigger"):
            conditions = {c.get("Property"): c.get("Value") for c in trigger.iter(WPF + "Condition")}
            setters = {s.get("Property"): s.get("Value") for s in trigger if s.tag == WPF + "Setter"}
            self.assertEqual(conditions.pop("controls:HeaderGrip.Lines"), "True")
            self.assertEqual(setters, {"Width": "3", "Background": "{DynamicResource Brush.Accent}"})
            states += list(conditions.items())
        self.assertEqual(states, [("IsMouseOver", "True"), ("IsDragging", "True")])

    def test_both_sides_of_a_column_edge_can_be_grabbed(self) -> None:
        header = keyed(self.grid, "DataGrid.ColumnHeader")
        # WPF knows these two names: the right grip drags this column, the left grip drags the column before it.
        self.assertEqual(named(header, "PART_RightHeaderGripper").get("Style"), "{StaticResource Header.Grip.Right}")
        self.assertEqual(named(header, "PART_LeftHeaderGripper").get("Style"), "{StaticResource Header.Grip.Left}")
        left = keyed(self.controls, "Header.Grip.Left")
        self.assertEqual((setter(left, "Width"), setter(left, "HorizontalAlignment"), setter(left, "Cursor")), ("0", "Left", "SizeWE"))
        wide = next(node for node in left.iter(WPF + "Trigger") if node.get("Property") == "controls:HeaderGrip.Lines")
        self.assertEqual([(s.get("Property"), s.get("Value")) for s in wide], [("Width", "5")])
        # 6 px before the line and 5 px after it: about 10 px around the line.
        self.assertEqual(int(setter(keyed(self.controls, "Header.Grip.Right"), "Width")) + 5, 11)

    def test_no_line_where_nothing_can_be_dragged(self) -> None:
        header = keyed(self.grid, "DataGrid.ColumnHeader")
        filler = next(node for node in header.iter(WPF + "Trigger") if node.get("Property") == "DisplayIndex")
        self.assertEqual(filler.get("Value"), "-1")
        self.assertEqual(sorted((s.get("TargetName"), s.get("Value")) for s in filler),
                         [("PART_LeftHeaderGripper", "Collapsed"), ("PART_RightHeaderGripper", "Collapsed")])
        gridview = keyed(self.controls, "GridViewHeader")
        self.assertEqual(named(gridview, "PART_HeaderGripper").get("Style"), "{StaticResource Header.Grip.Right}")
        roles = {node.get("Value") for node in gridview.iter(WPF + "Trigger") if node.get("Property") == "Role"}
        self.assertEqual(roles, {"Padding", "Floating"})
        # The checkbox column and the last column of each list cannot be resized, so WPF hides their grips.
        for view, index in (("ProgramsView.xaml", 0), ("WindowsAppsView.xaml", 0), ("SoftwareUpdaterView.xaml", 0), ("SoftwareUpdaterView.xaml", 1)):
            columns = list([node for node in tree(VIEWS / view).iter(WPF + "DataGrid")][index].iter(WPF + "DataGridTemplateColumn"))
            fill = [c for c in columns if c.get("{clr-namespace:Evict.App.Controls}ColumnFit.Role") == "Fill"]
            self.assertEqual([c.get("CanUserResize") for c in fill], ["False"], view)
            if index == 0:
                self.assertEqual(columns[0].get("CanUserResize"), "False", view)
        extensions = tree(VIEWS / "BrowserExtensionsView.xaml")
        first = next(extensions.iter(WPF + "GridViewColumn"))
        style = next(first.iter(WPF + "Style"))
        self.assertEqual((style.get("BasedOn"), setter(style, "controls:HeaderGrip.Lines")), ("{StaticResource GridViewHeader}", "False"))

    def test_the_five_lists_have_lines_and_the_other_lists_do_not(self) -> None:
        self.assertEqual(setter(keyed(self.grid, "DataGrid.Compact"), "controls:HeaderGrip.Lines"), "True")
        self.assertEqual(setter(keyed(self.controls, "ListView.Striped"), "controls:HeaderGrip.Lines"), "True")
        for key, root in (("DataGrid.Flat", self.grid), ("ListView.Flat", self.controls), ("ListView.Rows", self.controls)):
            self.assertIsNone(setter(keyed(root, key), "controls:HeaderGrip.Lines"), key)
        updates = [node for node in tree(VIEWS / "SoftwareUpdaterView.xaml").iter(WPF + "DataGrid")]
        self.assertEqual([(grid.get(X + "Name"), grid.get(LINES)) for grid in updates], [("ProgramsGrid", "True"), ("HistoryGrid", "True")])
        users = sorted(path.name for path in VIEWS.glob("*.xaml") if 'HeaderGrip.Lines="True"' in read(path))
        self.assertEqual(users, ["SoftwareUpdaterView.xaml"])
        self.assertEqual(sorted(path.name for path in VIEWS.glob("*.xaml") if "DataGrid.Compact" in read(path)), ["ProgramsView.xaml", "WindowsAppsView.xaml"])
        self.assertEqual(sorted(path.name for path in VIEWS.glob("*.xaml") if "ListView.Striped" in read(path)), ["BrowserExtensionsView.xaml"])

    def test_the_line_can_be_seen_on_the_header_in_both_themes(self) -> None:
        for theme, colour in (("Light.xaml", "#74859A"), ("Dark.xaml", "#6B7C93")):
            brushes = {node.get(X + "Key"): node.get("Color") for node in tree(APP / "Themes" / theme).iter(WPF + "SolidColorBrush")}
            self.assertEqual(brushes["Brush.Header.Grip"], colour, theme)
            self.assertGreaterEqual(contrast(colour, brushes["Brush.Header.Background"]), 3.0, theme)
            self.assertGreaterEqual(contrast(brushes["Brush.Accent"], brushes["Brush.Header.Background"]), 3.0, theme)


if __name__ == "__main__":
    unittest.main()
