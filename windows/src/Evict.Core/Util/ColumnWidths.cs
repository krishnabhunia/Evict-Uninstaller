namespace Evict.Core.Util;

/// <summary>
/// Width rules for a list whose columns sit together at the left (design LS1): the wide text columns have a
/// natural width and shrink only when the list is too narrow, and one column takes the width that is left.
/// Every width is a plain pixel width, so a drag of a column edge with the mouse changes that column alone.
/// </summary>
public static class ColumnWidths
{
    /// <summary>
    /// Widths for the columns that may shrink. With enough room each keeps its natural width; otherwise they
    /// shrink in proportion, and none goes below its minimum (the list then scrolls sideways).
    /// </summary>
    public static double[] Shrink(IReadOnlyList<double> natural, IReadOnlyList<double> minimum, double room)
    {
        int count = natural.Count;
        var widths = new double[count];
        double wanted = 0;
        for (int i = 0; i < count; i++) wanted += natural[i];
        if (wanted <= room)
        {
            for (int i = 0; i < count; i++) widths[i] = natural[i];
            return widths;
        }

        var open = new List<int>(count);
        for (int i = 0; i < count; i++) open.Add(i);
        double left = room;
        while (open.Count > 0)
        {
            double sum = 0;
            foreach (int i in open) sum += natural[i];
            double share = sum > 0 ? Math.Max(0, left) / sum : 0;
            int pinned = open.FindIndex(i => natural[i] * share < minimum[i]);
            if (pinned < 0)
            {
                foreach (int i in open) widths[i] = Math.Floor(natural[i] * share);
                break;
            }
            // This column cannot shrink that far: it gets its minimum and the others share what is left.
            int column = open[pinned];
            widths[column] = Math.Min(minimum[column], natural[column]);
            left -= widths[column];
            open.RemoveAt(pinned);
        }
        return widths;
    }

    /// <summary>Width of the column that takes the spare width: what the other columns leave, never below its minimum.</summary>
    public static double Fill(double viewport, double others, double minimum) =>
        Math.Max(minimum, Math.Floor(viewport - others));
}
