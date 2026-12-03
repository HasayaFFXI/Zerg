namespace Zerg.Core.Charts;

/// <summary>
/// A chart over time zoomed into the range picked on it (RULES.md, "A range
/// on the Timeline"): the range and a margin either side, a tenth of its
/// length, inside what the chart has to show. The margin is there to be
/// clicked: a click outside the range lets it go. Zoomed, the chart's grid
/// is made finer (<see cref="Points"/>), so a short range is drawn as
/// closely as a whole session is.
/// </summary>
public static class Zoom
{
    /// <summary>Each side's margin, as a share of the range's length.</summary>
    public const double Margin = 0.10;

    /// <summary>The most grid points a zoomed chart is given over its whole span.</summary>
    public const int Most = 6000;

    /// <summary>
    /// What a chart spanning <paramref name="t0"/> to <paramref name="t1"/>
    /// shows with <paramref name="range"/> picked: the range and its margin,
    /// cut to the span. Null for the whole span: no range, a range of no
    /// length, or one whose view would hold the whole span anyway.
    /// </summary>
    public static ClockRange? View(ClockRange? range, double t0, double t1)
    {
        if (range is not { Length: > 0 } r || !(t1 > t0)) return null;
        double pad = r.Length * Margin;
        double from = Math.Max(t0, r.From - pad), to = Math.Min(t1, r.To + pad);
        if (to <= from || (from <= t0 && to >= t1)) return null;
        return new ClockRange(from, to);
    }

    /// <summary>
    /// How many grid points a chart over <paramref name="span"/> milliseconds
    /// needs for the view of <paramref name="range"/> to get about
    /// <paramref name="points"/> of them; <paramref name="points"/> with no
    /// range, and never more than <see cref="Most"/>.
    /// </summary>
    public static int Points(double span, ClockRange? range, int points = 400)
    {
        if (range is not { Length: > 0 } r || !(span > 0)) return points;
        double view = r.Length * (1 + 2 * Margin);
        double want = Math.Ceiling(span / view * points);
        return (int)Math.Clamp(want, points, Most);
    }
}
