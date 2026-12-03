namespace Zerg.Core.Charts;

/// <summary>One point of the gap line, in the chart's own units.</summary>
public readonly record struct GapPoint(double X, double Y);

/// <summary>A mark under the time axis, or beside the value axis.</summary>
public readonly record struct GapTick(double At, string Label);

/// <summary>
/// Where Compare's Gap view puts things: B − A over the one clock both runs
/// share, the zero line across the middle and the scale even about it, so
/// a run ahead and a run behind read the same size. Each stretch of line
/// is a list of points; a run that has ended lifts the pen. Zoomed into a
/// range (<see cref="Zoom.View"/>), the plot spans the view, the scale is
/// of the gap in view, and the line runs on past the plot's edges to be cut
/// there.
/// </summary>
public sealed class GapLayout
{
    public IReadOnlyList<IReadOnlyList<GapPoint>> Stretches { get; private init; } = [];
    public double ZeroY { get; private init; }
    public double Left { get; private init; }
    public double Right { get; private init; }
    public double Top { get; private init; }
    public double Bottom { get; private init; }
    /// <summary>The times at the plot's left and right edges, in ms: 0 and
    /// the runs' end, or the view zoomed into.</summary>
    public double Start { get; private init; }
    public double End { get; private init; }
    /// <summary>Zoomed: the line is cut at the plot's edges.</summary>
    public bool Zoomed { get; private init; }
    /// <summary>The gap where the line leaves the plot, and where: who is
    /// ahead there is named. Null with no line in view.</summary>
    public double? Ahead { get; private init; }
    public GapPoint AheadAt { get; private init; }
    public IReadOnlyList<GapTick> Times { get; private init; } = [];
    public IReadOnlyList<GapTick> Values { get; private init; } = [];

    /// <summary>The gutter the value labels stand in, and the strip the time labels do.</summary>
    public const double Gutter = 44, Strip = 18, Pad = 8;

    static readonly double[] Steps = [1_000, 2_000, 5_000, 10_000, 15_000, 30_000, 60_000, 120_000, 300_000, 600_000, 900_000, 1_800_000];

    /// <summary>The time the line ends at: its last finite point's; the
    /// grid's end with none.</summary>
    public static double EndOf(IReadOnlyList<double> times, IReadOnlyList<double> gap)
    {
        double end = 0;
        for (int i = 0; i < times.Count && i < gap.Count; i++)
            if (double.IsFinite(gap[i])) end = Math.Max(end, times[i]);
        if (end <= 0) end = times.Count > 0 ? times[^1] : 1000;
        return end <= 0 ? 1000 : end;
    }

    /// <param name="view">The stretch zoomed into (<see cref="Zoom.View"/>);
    /// null for the whole of it, from 0 to <see cref="EndOf"/>.</param>
    /// <param name="unit">What the gap is of, for its scale's labels: a
    /// lane's stat (<see cref="LaneFormat"/>).</param>
    /// <param name="steps">The gap holds until the next sample and moves
    /// there: a corner is put in before each point, level with the one
    /// before it.</param>
    public static GapLayout Compute(IReadOnlyList<double> times, IReadOnlyList<double> gap, double width, double height,
                                    ClockRange? view = null, PlotUnit unit = PlotUnit.Amount, bool steps = false)
    {
        double left = Gutter, right = Math.Max(left + 1, width - Pad), top = Pad, bottom = Math.Max(top + 1, height - Strip);
        bool zoomed = view is { Length: > 0 };
        double start = zoomed ? view!.From : 0, end = zoomed ? view!.To : EndOf(times, gap);
        int n = Math.Min(times.Count, gap.Count);
        // The samples drawn: those in view and the one either side.
        int from = 0, to = n - 1;
        if (zoomed)
        {
            while (from < n - 1 && times[from + 1] <= start) from++;
            while (to > 0 && times[to - 1] >= end) to--;
        }
        double most = 0;
        for (int i = from; i <= to; i++)
            if (double.IsFinite(gap[i])) most = Math.Max(most, Math.Abs(gap[i]));
        double scale = Nice(most);
        double zero = (top + bottom) / 2;
        double X(double t) => left + (right - left) * (zoomed ? (t - start) / (end - start) : Math.Clamp(t / end, 0, 1));
        double Y(double v) => zero - (bottom - top) / 2 * Math.Clamp(v / scale, -1, 1);

        var stretches = new List<IReadOnlyList<GapPoint>>();
        var line = new List<GapPoint>();
        double? ahead = null;
        GapPoint aheadAt = default;
        for (int i = from; i <= to; i++)
        {
            if (!double.IsFinite(gap[i]))
            {
                if (line.Count > 0) stretches.Add(line);
                line = [];
                continue;
            }
            var p = new GapPoint(X(times[i]), Y(gap[i]));
            if (steps && line.Count > 0) line.Add(new GapPoint(p.X, line[^1].Y));
            line.Add(p);
            if (times[i] >= start && times[i] <= end) (ahead, aheadAt) = (gap[i], p);
        }
        if (line.Count > 0) stretches.Add(line);

        double step = Steps.FirstOrDefault(s => (end - start) / s <= 6, Steps[^1]);
        var ticks = new List<GapTick>();
        for (double t = Math.Ceiling(start / step) * step; t <= end + 1; t += step) ticks.Add(new GapTick(X(t), Format.Elapsed(t)));

        return new GapLayout
        {
            Stretches = stretches, ZeroY = zero, Left = left, Right = right, Top = top, Bottom = bottom,
            Start = start, End = end, Zoomed = zoomed, Ahead = ahead, AheadAt = aheadAt, Times = ticks,
            Values = [new GapTick(Y(scale), "+" + LaneFormat.Axis(unit, scale, scale)), new GapTick(zero, "0"),
                      new GapTick(Y(-scale), "−" + LaneFormat.Axis(unit, scale, scale))],
        };
    }

    /// <summary>A round figure at or over <paramref name="v"/>: 1, 2 or 5 of a power of ten.</summary>
    public static double Nice(double v)
    {
        if (!(v > 0)) return 1;
        double p = Math.Pow(10, Math.Floor(Math.Log10(v)));
        foreach (var m in new[] { 1d, 2, 5, 10 }) if (m * p >= v) return m * p;
        return 10 * p;
    }
}
