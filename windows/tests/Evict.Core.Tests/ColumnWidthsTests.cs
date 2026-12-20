using Evict.Core.Util;
using Xunit;

namespace Evict.Core.Tests;

/// <summary>
/// Column widths of the lists (design LS1, option A). The numbers are the widths written in the XAML of
/// Programs, Store apps and the two Updates lists; a 17 px scroll bar and 2 px of slack leave 1291 of 1310 px.
/// </summary>
public class ColumnWidthsTests
{
    private static double[] Shrink(double[] natural, double[] minimum, double room) => ColumnWidths.Shrink(natural, minimum, room);

    [Theory]
    // list width, name width, Uninstall (fill) width
    [InlineData(1310, 360, 547)] // wide: Name keeps 360 px, the last column takes the rest
    [InlineData(960, 360, 197)]  // details panel open: still 360 px
    [InlineData(800, 273, 124)]  // narrow: Name gives way first
    [InlineData(600, 220, 124)]  // too narrow: minimum widths, the list scrolls sideways
    public void Programs_keeps_the_name_at_360_until_the_list_is_too_narrow(double list, double name, double fill)
    {
        const double fixedColumns = 44 + 120 + 110 + 110;
        double viewport = list - 17 - 2;
        double[] widths = Shrink([360], [220], viewport - fixedColumns - 124);
        Assert.Equal(name, widths[0]);
        Assert.Equal(fill, ColumnWidths.Fill(viewport, fixedColumns + widths[0], 124));
    }

    [Fact]
    public void Store_apps_keeps_the_app_at_340_and_status_takes_the_rest()
    {
        const double fixedColumns = 44 + 180 + 120 + 90 + 90;
        double[] wide = Shrink([340], [220], 1291 - fixedColumns - 200);
        Assert.Equal(340, wide[0]);
        Assert.Equal(1291 - fixedColumns - 340, ColumnWidths.Fill(1291, fixedColumns + 340, 200));
        Assert.Equal(220, Shrink([340], [220], 900 - 19 - fixedColumns - 200)[0]);
    }

    [Fact]
    public void Updates_columns_keep_their_widths_on_a_wide_list()
    {
        double[] natural = [300, 230, 120, 120, 100];
        double[] minimum = [145, 130, 96, 96, 93];
        double room = 1291 - 76 - 117;
        Assert.Equal(natural, Shrink(natural, minimum, room));
        Assert.Equal(1291 - 76 - 870, ColumnWidths.Fill(1291, 76 + 870, 117));
    }

    [Fact]
    public void Updates_columns_shrink_together_and_stop_at_their_minimum()
    {
        // 760 px list without Package ID: Source reaches its 93 px first, the others share what is left.
        double[] natural = [300, 120, 120, 100];
        double[] minimum = [145, 96, 96, 93];
        double room = 760 - 19 - 76 - 117;
        double[] widths = Shrink(natural, minimum, room);
        Assert.Equal(new double[] { 252, 101, 101, 93 }, widths);
        Assert.True(widths.Sum() <= room);
        for (int i = 0; i < widths.Length; i++) Assert.InRange(widths[i], minimum[i], natural[i]);
    }

    [Fact]
    public void Columns_never_go_below_their_minimum_even_without_room()
    {
        Assert.Equal(new double[] { 150, 155 }, Shrink([300, 260], [150, 155], 100));
        Assert.Equal(new double[] { 150, 155 }, Shrink([300, 260], [150, 155], -40));
        Assert.Equal(68, ColumnWidths.Fill(500, 900, 68));
    }

    [Fact]
    public void History_columns_share_the_room_like_before()
    {
        // 70 (When) + 154 (Result) fixed, 68 minimum for Took, 12 px slack: 900 px list.
        double room = 900 - 17 - 12 - 224 - 68;
        double[] widths = Shrink([300, 260], [150, 155], room);
        Assert.Equal(new double[] { 300, 260 }, widths);
        double[] tight = Shrink([300, 260], [150, 155], 400);
        Assert.Equal(new double[] { 214, 185 }, tight);
    }

    [Fact]
    public void No_columns_gives_no_widths()
    {
        Assert.Empty(Shrink([], [], 500));
    }
}
