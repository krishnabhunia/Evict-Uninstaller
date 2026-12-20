"""WPF UI contracts for the lists: columns packed to the left, every second row shaded (design LS1, option A).

Programs, Store apps, Browser extensions and the two Updates lists (Available, History). The wide text column
stops at the width its values need, the next columns follow straight after it, and the last column takes the
spare width. These are source-level checks; GitHub Actions additionally builds and tests the native app.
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
INF = float("inf")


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
    """A column as WPF sees it: fixed pixels, or a star weight with its limits (the WPF default minimum is 20)."""
    width = node.get("Width")
    star = width.endswith("*")
    return {
        "header": node.get("Header", ""),
        "star": star,
        "value": float(width[:-1] or 1) if star else float(width),
        "min": float(node.get("MinWidth", 20)),
        "max": float(node.get("MaxWidth", INF)),
    }


def layout(columns: list[dict], available: float) -> list[float]:
    """Column widths for a list of the given width, following WPF's DataGridColumnCollection.ComputeStarColumnWidths."""
    widths = [c["value"] if not c["star"] else 0.0 for c in columns]
    space = available - sum(widths)
    unresolved = [i for i, c in enumerate(columns) if c["star"]]
    space = max(space, sum(columns[i]["min"] for i in unresolved))
    space = min(space, sum(columns[i]["max"] for i in unresolved))
    factors = sum(columns[i]["value"] for i in unresolved)
    partial: list[int] = []
    while unresolved:
        for i in list(unresolved):
            if columns[i]["min"] > space * columns[i]["value"] / factors + 1e-9:
                space = max(0.0, space - columns[i]["min"])
                factors -= columns[i]["value"]
                unresolved.remove(i)
                partial.append(i)
        again = False
        for i in list(unresolved):
            if columns[i]["max"] < space * columns[i]["value"] / factors - 1e-9:
                again = True
                unresolved.remove(i)
                space -= columns[i]["max"]
                factors -= columns[i]["value"]
                widths[i] = columns[i]["max"]
                break
        if again:
            for i in partial:
                unresolved.append(i)
                space += columns[i]["min"]
                factors += columns[i]["value"]
            partial = []
            continue
        for i in partial:
            widths[i] = columns[i]["min"]
        for i in unresolved:
            widths[i] = space * columns[i]["value"] / factors
        break
    return widths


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
    def test_programs_name_stops_at_360_and_the_other_columns_follow_it(self) -> None:
        nodes = grid_columns("ProgramsView.xaml")
        columns = [column(node) for node in nodes]
        self.assertEqual([c["header"] for c in columns], ["", "Name", "Size", "Installed", "Last used", ""])
        name, last = columns[1], columns[-1]
        self.assertEqual((name["star"], name["min"], name["max"]), (True, 220, 360))
        self.assertEqual([(c["star"], c["value"]) for c in columns[2:5]], [(False, 120), (False, 110), (False, 110)])
        # The last column takes the spare width; its button sits at the left, right after "Last used".
        self.assertEqual((last["star"], last["min"], last["max"]), (True, 124, INF))
        self.assertGreater(name["value"], last["value"])
        button = next(node for node in nodes[-1].iter(WPF + "Button"))
        self.assertEqual((button.get("Content"), button.get("HorizontalAlignment")), ("Uninstall", "Left"))

        wide = layout(columns, 1310)
        self.assertEqual(wide[:5], [44, 360, 120, 110, 110])
        self.assertAlmostEqual(sum(wide), 1310)
        # With the details panel open the list is about 960 px wide: still 360 px for the name.
        self.assertEqual(layout(columns, 960)[1], 360)
        # A narrow list gives the room to Name first, then falls back to the minimum widths.
        self.assertEqual(layout(columns, 800)[1:], [292, 120, 110, 110, 124])
        self.assertEqual(layout(columns, 600)[1:], [220, 120, 110, 110, 124])

    def test_store_apps_app_stops_at_340_and_status_takes_the_spare_width(self) -> None:
        columns = [column(node) for node in grid_columns("WindowsAppsView.xaml")]
        self.assertEqual([c["header"] for c in columns], ["", "App", "Publisher", "Version", "Type", "Size", "Status"])
        app, status = columns[1], columns[-1]
        self.assertEqual((app["star"], app["min"], app["max"]), (True, 220, 340))
        self.assertEqual([(c["star"], c["value"]) for c in columns[2:6]], [(False, 180), (False, 120), (False, 90), (False, 90)])
        self.assertEqual((status["star"], status["min"], status["max"]), (True, 200, INF))
        self.assertGreater(app["value"], status["value"])
        wide = layout(columns, 1310)
        self.assertEqual(wide[:6], [44, 340, 180, 120, 90, 90])
        self.assertAlmostEqual(wide[6], 1310 - 864)
        self.assertEqual(layout(columns, 900)[1:], [220, 180, 120, 90, 90, 200])

    def test_updates_available_columns_stop_at_their_values_and_status_takes_the_spare_width(self) -> None:
        columns = [column(node) for node in grid_columns("SoftwareUpdaterView.xaml", 0)]
        self.assertEqual([c["header"] for c in columns],
                         ["Select", "Program", "Package ID", "Installed", "Available", "Source", "Status", ""])
        caps = {c["header"]: c["max"] for c in columns[1:7]}
        self.assertEqual(caps, {"Program": 300, "Package ID": 230, "Installed": 120, "Available": 120, "Source": 100, "Status": INF})
        # The shares and minimum widths of the narrow-window layout are unchanged.
        self.assertEqual([(c["value"], c["min"]) for c in columns[1:7]],
                         [(24, 145), (19, 130), (14, 96), (14, 96), (14, 93), (17, 117)])
        wide = layout(columns, 1310)
        self.assertEqual(wide[:6], [38, 300, 230, 120, 120, 100])
        self.assertAlmostEqual(wide[6], 364)
        narrow = layout(columns, 760)
        self.assertAlmostEqual(sum(narrow), 760)
        self.assertTrue(all(width <= c["max"] + 1e-9 and width >= c["min"] - 1e-9 for width, c in zip(narrow, columns) if c["star"]))

    def test_updates_history_columns_stop_at_their_values_and_took_takes_the_spare_width(self) -> None:
        nodes = grid_columns("SoftwareUpdaterView.xaml", 1)
        self.assertEqual([node.get("Header") for node in nodes], ["When", "Program", "Version", "Result", "Took"])
        self.assertEqual(nodes[-1].get(X + "Name"), "HistoryTook")
        # This list sets its flexible widths in code (group headers keep a stale extent with star columns).
        self.assertFalse(any(node.get("Width") == "*" and node.get(X + "Name") is None for node in nodes))
        behind = read(VIEWS / "SoftwareUpdaterView.xaml.cs")
        self.assertIn("private const double HistoryProgramNaturalWidth = 300;", behind)
        self.assertIn("private const double HistoryVersionsNaturalWidth = 260;", behind)
        self.assertIn("double versions = Math.Min(HistoryVersionsNaturalWidth, Math.Floor(flexible * .51));", behind)
        self.assertIn("double program = Math.Min(HistoryProgramNaturalWidth, flexible - versions);", behind)
        self.assertIn("HistoryTook.Width = 68 + Math.Max(0, flexible - program - versions);", behind)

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

    def test_a_drag_of_a_column_edge_lifts_the_width_limit(self) -> None:
        source = read(APP / "Controls" / "ColumnCaps.cs")
        self.assertIn('RegisterAttached(\n        "LiftOnDrag", typeof(bool), typeof(ColumnCaps)', source)
        self.assertIn("grid.AddHandler(Thumb.DragStartedEvent, DragStarted, handledEventsToo: true);", source)
        self.assertIn("Thumb { TemplatedParent: DataGridColumnHeader { Column: { } column } }", source)
        # Fixed width first, then no limit: a star column without a limit would jump to the full width.
        self.assertRegex(source, r"column\.Width = new DataGridLength\(column\.ActualWidth\);\s*column\.MaxWidth = double\.PositiveInfinity;")
        styles = tree(APP / "Styles" / "DataGrid.xaml")
        self.assertEqual(setter(keyed(styles, "DataGrid.Compact"), "controls:ColumnCaps.LiftOnDrag"), "True")
        available = [node for node in tree(VIEWS / "SoftwareUpdaterView.xaml").iter(WPF + "DataGrid")][0]
        self.assertEqual(available.get("{clr-namespace:Evict.App.Controls}ColumnCaps.LiftOnDrag"), "True")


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
        self.assertIsNone(setter(keyed(styles, "DataGrid.Flat"), "controls:ColumnCaps.LiftOnDrag"))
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
