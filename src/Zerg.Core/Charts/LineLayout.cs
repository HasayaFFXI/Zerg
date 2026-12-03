using System.Globalization;

namespace Zerg.Core.Charts;

/// <summary>One line of a cumulative chart, as the layout needs it.</summary>
public interface ILineSeries
{
    string Name { get; }
    /// <summary>One value per grid time. A value that is not finite means
    /// "no data here" and lifts the pen.</summary>
    double[] Values { get; }
    /// <summary>The line stands for several characters at once ("3 others"):
    /// drawn dashed, in a neutral ink instead of anyone's colour.</summary>
    bool Group { get; }
}

/// <summary>
/// One lane of a Timeline: one stat in one unit, its lines against a value
/// axis of its own, on the time axis every lane shares (RULES.md, "Plotting
/// a stat over the Timeline").
/// </summary>
public interface ILineLane
{
    /// <summary>Its name over it, while more than one lane is shown.</summary>
    string Title { get; }
    IReadOnlyList<ILineSeries> Series { get; }
    PlotUnit Unit { get; }
    /// <summary>The value axis is fitted to the lines' spread (a ratio), not
    /// run from zero (an amount).</summary>
    bool Fit { get; }
    /// <summary>A dot per value, no line between them (each one).</summary>
    bool Dots { get; }
}

/// <summary>The lines of a chart with no lanes: one, untitled, of amounts.</summary>
sealed record OneLane(IReadOnlyList<ILineSeries> Series) : ILineLane
{
    public string Title => "";
    public PlotUnit Unit => PlotUnit.Amount;
    public bool Fit => false;
    public bool Dots => false;
}

/// <summary>The dot at a line's last sample.</summary>
public sealed record EndMarker(int Series, double X, double Y)
{
    /// <summary>The lane the line is in.</summary>
    public int Lane { get; init; }
}

/// <summary>
/// The thin line from a marker to a label that was moved clear of its
/// neighbours: out from the marker at (<see cref="X0"/>, <see cref="Y0"/>),
/// across to the label's height at <see cref="X1"/>, then level to
/// <see cref="X2"/>, just short of the text.
/// </summary>
public readonly record struct Elbow(double X0, double Y0, double X1, double X2, double Y1);

/// <summary>
/// The label at a line's end: its text starts at <see cref="X"/>, and
/// <see cref="Y"/> is the text's middle. <see cref="Named"/> is the form that
/// stands in for a legend, a name in the margin right of the plot; without
/// it the text is the line's total alone, beside its own marker.
/// </summary>
public sealed record EndLabel(int Series, double X, double Y, string Text, bool Named)
{
    /// <summary>The line's total, printed after the name where the chart is
    /// wide enough to give up the room; empty where it is not.</summary>
    public string Total { get; init; } = "";
    /// <summary>Where the total ends: the totals are a column of their own,
    /// set against its right-hand edge.</summary>
    public double TotalRight { get; init; }
    /// <summary>The leading line's label, which is drawn stronger.</summary>
    public bool Lead { get; init; }
    /// <summary>From the marker to the label, when the label is not level with it.</summary>
    public Elbow? Elbow { get; init; }
    /// <summary>The lane the line is in.</summary>
    public int Lane { get; init; }
}

/// <summary>One lane as laid out: its plot, its value axis and what is at its lines' ends.</summary>
public sealed class LaneBox
{
    public int Index { get; init; }
    public string Title { get; init; } = "";
    /// <summary>The middle of the title's line; NaN while titles are not shown.</summary>
    public double TitleY { get; init; } = double.NaN;
    public Box Plot { get; init; }
    public PlotUnit Unit { get; init; }
    public bool Dots { get; init; }
    /// <summary>The values at the plot's floor and top.</summary>
    public double Bottom { get; init; }
    public double Top { get; init; } = 1;
    public List<AxisTick> YTicks { get; } = [];
    /// <summary>The lane's floor, on a pixel centre.</summary>
    public double Floor { get; init; }
    /// <summary>The line drawn stronger than the pack; -1 for none.</summary>
    public int Leader { get; set; } = -1;

    public double Py(double v) => Plot.Y + Plot.H - (v - Bottom) / (Top - Bottom) * Plot.H;
}

/// <summary>One line of a hover card over several lanes: a name, a value in each lane (empty where it has none).</summary>
public sealed record HoverLine(string Name, int Lane, int Series, IReadOnlyList<string> Values);

/// <summary>What the crosshair reads at one grid time.</summary>
public sealed class LineHover
{
    /// <summary>The grid index under the pointer.</summary>
    public int Index { get; init; }
    /// <summary>The crosshair line, on a pixel centre.</summary>
    public double X { get; init; }
    /// <summary>Where the card is anchored.</summary>
    public double AnchorX { get; init; }
    public string Head { get; init; } = "";
    /// <summary>Every line of the first lane with a value at this time, largest first.</summary>
    public List<HoverRow> Rows { get; init; } = [];
    /// <summary>A dot per line with a value, in every lane.</summary>
    public List<EndMarker> Dots { get; init; } = [];
    /// <summary>The lane under the pointer.</summary>
    public int Lane { get; init; }
    /// <summary>With two lanes or more: the lanes' titles, a column each.</summary>
    public IReadOnlyList<string>? Columns { get; init; }
    /// <summary>With two lanes or more: a line per name, its value in each
    /// lane, ordered by the lane under the pointer.</summary>
    public List<HoverLine> Table { get; init; } = [];
}

/// <summary>How a lane's figures are printed, by its unit.</summary>
public static class LaneFormat
{
    /// <summary>A gridline's label; <paramref name="step"/> is the gap between gridlines.</summary>
    public static string Axis(PlotUnit unit, double v, double step) => unit switch
    {
        PlotUnit.Percent => Format.Num(v * 100, step * 100 < 1 ? 1 : 0) + "%",
        PlotUnit.PerMp => Format.Num(v, step < 0.1 ? 2 : step < 1 ? 1 : 0),
        PlotUnit.Rate => v < 1000 ? Format.Num(v, step < 1 ? 1 : 0) : Format.Axis(v),
        _ => Format.Axis(v),
    };

    /// <summary>The figure the hover card prints.</summary>
    public static string Value(PlotUnit unit, double v) => unit switch
    {
        PlotUnit.Percent => Format.Num(v * 100, 1) + "%",
        PlotUnit.PerMp => Format.Num(v, 2),
        PlotUnit.Rate => Format.Num(v, 1),
        _ => Format.Int(v),
    };

    /// <summary>The figure after a name at a line's end.</summary>
    public static string End(PlotUnit unit, double v) => unit switch
    {
        PlotUnit.Percent => Format.Num(v * 100, 1) + "%",
        PlotUnit.PerMp => Format.Num(v, 2),
        PlotUnit.Rate => v < 10_000 ? Format.Num(v, 1) : Format.Compact(v),
        PlotUnit.Count => Format.Int(v),
        _ => Format.Compact(v),
    };
}

/// <summary>
/// Where everything on a cumulative line chart goes: the lanes, both axes'
/// labels, the end markers and end labels, and what the crosshair reads.
/// No drawing here; the chart element paints what this says.
///
/// <para>All series share one time grid, so the crosshair reads every line at
/// the same instant. A Timeline of several stats stands them in lanes, one
/// over the other, each with a value axis of its own and the one time axis
/// under the last (RULES.md, "Plotting a stat over the Timeline"). Lanes the
/// chart is too short for are put aside, never squeezed (<see cref="Fits"/>).</para>
///
/// <para>Only the time axis depends on the grid's last time. A live chart
/// steps that time many times a second (<see cref="Retime"/>), and the plot,
/// the value axes, the markers and the labels are left as a count made
/// them.</para>
/// </summary>
public sealed class LineLayout
{
    /// <summary>The dot at a line's end, and on the crosshair.</summary>
    public const double MarkerRadius = 3;
    /// <summary>A dot of an each-one lane.</summary>
    public const double DotRadius = 2.5;
    /// <summary>From the plot's left edge to a value label, and from its floor
    /// to the top of a time label.</summary>
    public const double YLabelGap = 6, XLabelGap = 4;
    /// <summary>How far a time's tick hangs under the baseline.</summary>
    public const double TickLength = 3;
    /// <summary>The least run of plot a time label is given.</summary>
    public const double TimeLabelRoom = 45;
    /// <summary>The longest a name may run in an end label before it is cut.</summary>
    public const double NameWidth = 96;
    /// <summary>From the plot's right edge to a named label, and from one
    /// label's middle to the next when they are moved apart.</summary>
    public const double LabelLead = 14, LabelPitch = 12;
    /// <summary>Between the names and the column of totals.</summary>
    public const double TotalGap = 6;
    /// <summary>The narrowest plot that still gives up room for the totals
    /// after the names. Under it the labels are names alone.</summary>
    public const double TotalsFrom = 400;
    /// <summary>A label this far from level with its marker, or further, gets
    /// a line back to it.</summary>
    public const double ElbowFrom = 2;
    /// <summary>From a marker's middle to a total printed beside it.</summary>
    public const double BesideMarker = 9;
    /// <summary>The least plot a lane is read at (three gridlines, a handful
    /// of names); the band its title stands in; the gap between two lanes.</summary>
    public const double LaneLeast = 60, TitleBand = 15, LaneGap = 8;
    /// <summary>The first lane's share of the height against each other's 1.</summary>
    public const double FirstShare = 1.5;

    double[] times = [];
    IReadOnlyList<ILineLane> lanes = [];

    /// <summary>Nothing to draw: no grid, or no lines.</summary>
    public bool Empty { get; private set; }
    public double Width { get; private set; }
    public double Height { get; private set; }
    /// <summary>Every lane's plot together: the span the crosshair and a range cover.</summary>
    public Box Plot { get; private set; }
    /// <summary>The stretch of the clock across the plot: the grid's, or the view zoomed into.</summary>
    public double T0 { get; private set; }
    public double T1 { get; private set; }
    /// <summary>Zoomed into a view (<see cref="Zoom"/>): the lines run on
    /// past the plot's edges and are cut there.</summary>
    public bool Zoomed { get; private set; }
    /// <summary>The first and last grid samples across the plot (inside the
    /// view; the whole grid unzoomed). Last is under First when the view
    /// falls between two samples.</summary>
    public int First { get; private set; }
    public int Last { get; private set; }
    /// <summary>The value at the top of the first lane's plot.</summary>
    public double YTop { get; private set; }
    /// <summary>Every lane's gridlines.</summary>
    public List<AxisTick> YTicks { get; private set; } = [];
    public List<AxisTick> XTicks { get; private set; } = [];
    /// <summary>The time axis's baseline, under the last lane, on a pixel centre.</summary>
    public double AxisY { get; private set; }
    public List<EndMarker> Markers { get; } = [];
    public List<EndLabel> Labels { get; } = [];
    /// <summary>The lanes shown, top first.</summary>
    public List<LaneBox> Lanes { get; } = [];
    /// <summary>The first lane's leader: the largest line that is one
    /// character's. -1 on a chart with no named labels, whose lines are
    /// equals (two runs compared).</summary>
    public int Leader => Lanes.Count > 0 ? Lanes[0].Leader : -1;

    public double Px(double t) => Plot.X + (t - T0) / (T1 - T0) * Plot.W;
    /// <summary>Where a value of the first lane stands.</summary>
    public double Py(double v) => Lanes.Count > 0 ? Lanes[0].Py(v) : Plot.Bottom;

    /// <summary>Index of the last finite sample, or -1. Every live line ends at
    /// its last sample; only a compared run that ended early stops short.</summary>
    public static int LastIndex(double[] values) => LastIndex(values, 0, values.Length - 1);

    /// <summary>Index of the last finite sample from <paramref name="first"/>
    /// to <paramref name="last"/>, or -1: where a line leaves a zoomed view.</summary>
    static int LastIndex(double[] values, int first, int last)
    {
        for (int i = Math.Min(last, values.Length - 1); i >= Math.Max(0, first); i--)
            if (double.IsFinite(values[i])) return i;
        return -1;
    }

    public static double LastValue(double[] values)
    {
        var i = LastIndex(values);
        return i < 0 ? 0 : values[i];
    }

    /// <summary>A line's last value across the plot; 0 for none.</summary>
    double EndValue(double[] values)
    {
        var i = LastIndex(values, First, Last);
        return i < 0 ? 0 : values[i];
    }

    static (double Top, double Right, double Bottom, double Left) Pads(bool compact) =>
        (compact ? 10 : 14, compact ? 12 : 60, 22, compact ? 40 : 42);

    /// <summary>
    /// How many of <paramref name="lanes"/> a chart <paramref name="height"/>
    /// tall shows, first first: as many as keep <see cref="LaneLeast"/> of
    /// plot each, with a title over each once there are two. Always one.
    /// </summary>
    public static int Fits(double height, int lanes, bool compact)
    {
        var p = Pads(compact);
        double body = height - p.Top - p.Bottom;
        int n = Math.Max(1, lanes);
        while (n > 1 && n * (LaneLeast + TitleBand) + (n - 1) * LaneGap > body) n--;
        return n;
    }

    /// <summary>One lane of lines, untitled: the chart as it was before lanes
    /// (Compare's runs).</summary>
    public static LineLayout Compute(double width, double height, double[] times,
                                     IReadOnlyList<ILineSeries> series, bool compact, bool endLabels,
                                     Func<string, bool, double> labelWidth, ClockRange? view = null) =>
        Compute(width, height, times, [new OneLane(series)], compact, endLabels, labelWidth, view);

    /// <param name="lanes">The lanes, top first; those the height has no
    /// room for are left out (<see cref="Fits"/>).</param>
    /// <param name="compact">Tighter margins, for a chart floating over the game.</param>
    /// <param name="endLabels">Name every line at its end, in place of a
    /// legend. Without it, a chart of four lines or fewer gets its totals
    /// alone, and only when they don't collide.</param>
    /// <param name="labelWidth">The width of a string in the end labels' type;
    /// the second argument asks for the stronger weight the leader's is drawn in.</param>
    /// <param name="view">The stretch of the clock to show, zoomed into a
    /// range (<see cref="Zoom.View"/>); null for the whole grid. Zoomed, the
    /// value axes are of the values in view, and a line's marker and label
    /// are where it leaves the view.</param>
    public static LineLayout Compute(double width, double height, double[] times,
                                     IReadOnlyList<ILineLane> lanes, bool compact, bool endLabels,
                                     Func<string, bool, double> labelWidth, ClockRange? view = null)
    {
        int shown = lanes.Count == 0 ? 0 : Fits(height, lanes.Count, compact);
        lanes = lanes.Take(shown).ToList();
        var l = new LineLayout { times = times, lanes = lanes, Width = width, Height = height };
        l.Span(view);
        int inFirst = l.First, inLast = l.Last;

        var (padTop, padRight, padBottom, padLeft) = Pads(compact);
        // Between a label's end and the chart's own edge. A panel's body has
        // a margin of its own outside the chart.
        double air = compact ? 4 : 10;
        double body = Math.Max(10, height - padTop - padBottom);
        bool titled = lanes.Count > 1;

        // Each lane's height: the first a share and a half, the rest one each.
        var heights = new double[lanes.Count];
        if (lanes.Count > 0)
        {
            double room = body - (titled ? lanes.Count * TitleBand : 0) - (lanes.Count - 1) * LaneGap;
            double shares = FirstShare + (lanes.Count - 1);
            for (int i = 0; i < lanes.Count; i++) heights[i] = Math.Max(10, room * (i == 0 ? FirstShare : 1) / shares);
        }

        // Who is named in each lane, when the lines are: as many as the
        // lane's height has room for at one pitch each, the largest first.
        // An alliance in a short chart keeps its leaders' names; the rest
        // are still lines, and the hover card still reads them all.
        var named = new List<int>[lanes.Count];
        var names = new string[lanes.Count][];
        var leaders = new int[lanes.Count];
        double nameW = 0, totalW = 0;
        bool totals = false, anyNamed = false;
        for (int k = 0; k < lanes.Count; k++)
        {
            var series = lanes[k].Series;
            named[k] = [];
            names[k] = new string[series.Count];
            leaders[k] = -1;
            if (!endLabels || series.Count == 0 || lanes[k].Dots) continue;
            for (int i = 0; i < series.Count; i++)
            {
                if (LastIndex(series[i].Values, inFirst, inLast) < 0) continue;
                named[k].Add(i);
                if (!series[i].Group && (leaders[k] < 0 || l.EndValue(series[i].Values) >= l.EndValue(series[leaders[k]].Values)))
                    leaders[k] = i;
            }
            named[k].SortByDescending(i => l.EndValue(series[i].Values));
            int fit = (int)Math.Floor(heights[k] / LabelPitch) + 1;
            if (named[k].Count > fit) named[k].RemoveRange(fit, named[k].Count - fit);

            foreach (var i in named[k])
            {
                bool lead = i == leaders[k];
                names[k][i] = TextFit.Clip(series[i].Name, NameWidth, s => labelWidth(s, lead));
                nameW = Math.Max(nameW, labelWidth(names[k][i], lead));
                totalW = Math.Max(totalW, labelWidth(LaneFormat.End(lanes[k].Unit, l.EndValue(series[i].Values)), false));
            }
            anyNamed |= named[k].Count > 0;
        }
        if (endLabels && lanes.Any(x => x.Series.Count > 0))
        {
            nameW = Math.Ceiling(nameW);
            totalW = Math.Ceiling(totalW);
            // The right margin is sized to the widest label of any lane, so
            // the lanes' plots line up, and a long name costs plot width
            // instead of being cut off by the edge. The totals are printed
            // too where the plot can spare their column.
            double withNames = LabelLead + nameW + air, withTotals = withNames + TotalGap + totalW;
            totals = anyNamed && width - padLeft - withTotals >= TotalsFrom;
            padRight = totals ? withTotals : withNames;
        }

        double plotW = Math.Max(10, width - padLeft - padRight);
        l.Plot = new Box(padLeft, padTop, plotW, body);

        if (times.Length == 0 || lanes.Count == 0 || lanes.All(x => x.Series.Count == 0))
        {
            l.Empty = true;
            if (lanes.Count > 0) l.Lanes.Add(new LaneBox { Plot = l.Plot, Title = lanes[0].Title });
            return l;
        }

        double y = padTop;
        for (int k = 0; k < lanes.Count; k++)
        {
            var lane = lanes[k];
            double titleY = double.NaN;
            if (titled)
            {
                titleY = y + TitleBand / 2;
                y += TitleBand;
            }
            var plot = new Box(padLeft, y, plotW, heights[k]);
            y += heights[k] + LaneGap;
            var box = Scale(lane, plot, k, titleY, Math.Max(0, Math.Min(inFirst, inLast) - 1), Math.Max(inFirst, inLast) + 1);
            box.Leader = leaders[k];
            l.Lanes.Add(box);
            l.YTicks.AddRange(box.YTicks);
            Ends(l, box, lane, named[k], names[k], endLabels, totals, nameW, totalW);
        }
        var last = l.Lanes[^1].Plot;
        l.Plot = new Box(padLeft, l.Lanes[0].Plot.Y, plotW, last.Bottom - l.Lanes[0].Plot.Y);
        l.YTop = l.Lanes[0].Top;
        l.XTicks = l.TimeTicks();
        l.AxisY = Format.Round(last.Y + last.H) + 0.5;
        return l;
    }

    /// <summary>
    /// A lane's value axis. An amount runs from zero to its largest value
    /// anywhere (not its last: a line can end early, and a running total
    /// peaks wherever it stops); a ratio is fitted to its spread, from a
    /// round gridline under its least to one over its most, the lowest
    /// labelled, so the fit is never hidden.
    /// <para>Of the samples from <paramref name="from"/> to
    /// <paramref name="to"/>: zoomed, those in view and the one either side,
    /// whose lines run to the plot's edges.</para>
    /// </summary>
    static LaneBox Scale(ILineLane lane, Box plot, int index, double titleY, int from, int to)
    {
        double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
        foreach (var s in lane.Series)
            for (int i = from; i <= to && i < s.Values.Length; i++)
            {
                var v = s.Values[i];
                if (!double.IsFinite(v)) continue;
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
        // Three gridlines, not five, once the plot is short enough that five
        // would sit closer together than their labels are tall.
        int want = plot.H < 200 ? 3 : 5;
        double bottom, top;
        List<double> ticks;
        if (lane.Fit && double.IsFinite(lo))
        {
            if (hi - lo < 1e-9)
            {
                double pad = lane.Unit == PlotUnit.Percent ? 0.05 : Math.Max(1, Math.Abs(hi) * 0.1);
                lo -= pad;
                hi += pad;
            }
            if (lane.Unit == PlotUnit.Percent) lo = Math.Max(0, lo);
            double step = Ticks.Step(lo, hi, want);
            bottom = Math.Floor(lo / step + 1e-9) * step;
            top = Math.Ceiling(hi / step - 1e-9) * step;
            if (top <= bottom) top = bottom + step;
            ticks = [];
            for (var v = bottom; v <= top + step * 1e-9; v += step) ticks.Add(Format.Round(v / step) * step);
        }
        else
        {
            double vmax = double.IsFinite(hi) && hi > 0 ? hi : 1;
            ticks = Ticks.Nice(0, vmax, want, least: lane.Unit == PlotUnit.Count ? 1 : 0);
            bottom = 0;
            top = Math.Max(vmax, ticks[^1]);
        }

        var box = new LaneBox
        {
            Index = index, Title = lane.Title, TitleY = titleY, Plot = plot, Unit = lane.Unit, Dots = lane.Dots,
            Bottom = bottom, Top = top, Floor = Format.Round(plot.Y + plot.H) + 0.5,
        };
        double gap = ticks.Count >= 2 ? ticks[1] - ticks[0] : top - bottom;
        foreach (var v in ticks)
            box.YTicks.Add(new AxisTick(v, Format.Round(box.Py(v)) + 0.5, LaneFormat.Axis(lane.Unit, v, gap)));
        return box;
    }

    /// <summary>A lane's end markers and end labels.</summary>
    static void Ends(LineLayout l, LaneBox box, ILineLane lane, List<int> named, string[] names,
                     bool endLabels, bool totals, double nameW, double totalW)
    {
        var series = lane.Series;
        var plot = box.Plot;
        var times = l.times;
        if (lane.Dots) return;   // each one: the dots are the marks, the hover names them
        for (int i = 0; i < series.Count; i++)
        {
            var li = LastIndex(series[i].Values, l.First, l.Last);
            if (li < 0) continue;
            l.Markers.Add(new EndMarker(i, l.Px(times[li]), box.Py(series[i].Values[li])) { Lane = box.Index });
        }

        if (endLabels)
        {
            // Where two would collide they are moved apart instead of
            // dropped: downwards in order, then settled back up from the
            // floor if that pushed the last one off the plot. There is room:
            // no more are named than the plot has pitches for.
            var floor = plot.Y + plot.H;
            var tags = named.Select(i => (Series: i, Y: box.Py(l.EndValue(series[i].Values)))).ToList();
            tags.SortBy(t => t.Y);
            for (int i = 1; i < tags.Count; i++)
                tags[i] = tags[i] with { Y = Math.Max(tags[i].Y, tags[i - 1].Y + LabelPitch) };
            if (tags.Count > 0 && tags[^1].Y > floor)
            {
                tags[^1] = tags[^1] with { Y = floor };
                for (int i = tags.Count - 2; i >= 0; i--)
                    tags[i] = tags[i] with { Y = Math.Min(tags[i].Y, tags[i + 1].Y - LabelPitch) };
            }

            double edge = plot.X + plot.W, tx = edge + LabelLead;
            foreach (var t in tags)
            {
                var v = series[t.Series].Values;
                // A line back to the marker for a label that was moved, but
                // only from a marker at the plot's edge: a line that stopped
                // early has its marker somewhere inside the plot.
                double my = box.Py(l.EndValue(v));
                bool atEdge = LastIndex(v, l.First, l.Last) == l.Last;
                l.Labels.Add(new EndLabel(t.Series, tx, t.Y, names[t.Series], Named: true)
                {
                    Total = totals ? LaneFormat.End(lane.Unit, l.EndValue(v)) : "",
                    TotalRight = totals ? tx + nameW + TotalGap + totalW : 0,
                    Lead = t.Series == box.Leader,
                    Elbow = atEdge && Math.Abs(t.Y - my) > ElbowFrom
                        ? new Elbow(edge + MarkerRadius + 1, my, edge + 8, edge + LabelLead - 2, t.Y)
                        : null,
                    Lane = box.Index,
                });
            }
        }
        else if (series.Count <= 4)
        {
            var labels = new List<(int Series, double X, double Y, string Text)>();
            for (int i = 0; i < series.Count; i++)
            {
                var v = series[i].Values;
                // Beside its own end marker: the plot's right edge, unless the
                // line stopped early.
                int li = LastIndex(v, l.First, l.Last);
                if (li < 0) continue;
                labels.Add((i, l.Px(times[li]), box.Py(v[li]), LaneFormat.End(lane.Unit, v[li])));
            }
            labels.SortBy(t => t.Y);
            bool collide = false;
            for (int i = 1; i < labels.Count; i++)
                if (labels[i].Y - labels[i - 1].Y < LabelPitch) { collide = true; break; }
            if (!collide)
                foreach (var t in labels)
                    l.Labels.Add(new EndLabel(t.Series, t.X + BesideMarker, t.Y, t.Text, Named: false) { Lane = box.Index });
        }
    }

    /// <summary>
    /// The grid's times have changed and nothing else has: a live chart's
    /// edge has stepped on. Only the time axis is worked out again (the
    /// span, and so <see cref="Px"/>, the time labels and what the crosshair
    /// reads). The plot, the value axes, the markers and the labels stand,
    /// which is right while every line runs to the grid's last time, as
    /// every line of a live chart does: its marker is at the plot's edge
    /// whatever that time is. Zoomed, the view stands, and the lines move
    /// under it.
    /// </summary>
    public void Retime(double[] times)
    {
        this.times = times;
        if (Empty || times.Length == 0 || Zoomed) return;
        T0 = times[0];
        T1 = times[^1];
        if (T1 == T0) T1 = T0 + 1000;
        Last = times.Length - 1;
        XTicks = TimeTicks();
    }

    /// <summary>The stretch across the plot, and the samples in it: the
    /// view, or the whole grid.</summary>
    void Span(ClockRange? view)
    {
        if (times.Length == 0) return;
        if (view is { Length: > 0 } v)
        {
            (T0, T1, Zoomed) = (v.From, v.To, true);
            int i = Array.BinarySearch(times, v.From);
            First = i >= 0 ? i : ~i;
            int j = Array.BinarySearch(times, v.To);
            Last = Math.Min(times.Length - 1, j >= 0 ? j : ~j - 1);
            return;
        }
        T0 = times[0];
        T1 = times[^1];
        if (T1 == T0) T1 = T0 + 1000;
        (First, Last) = (0, times.Length - 1);
    }

    List<AxisTick> TimeTicks()
    {
        // A label to every 45 units or more of plot: the longest ("1:00:00")
        // still has air either side. At least three: asked for two over a
        // 4:58 pull, the step rounds up to five minutes and the only tick
        // left is 0:00.
        var ticks = new List<AxisTick>();
        foreach (var t in Ticks.Time(T0, T1, Math.Max(3, Math.Floor(Plot.W / TimeLabelRoom))))
            ticks.Add(new AxisTick(t, Format.Round(Px(t)) + 0.5, Format.Elapsed(t)));
        return ticks;
    }

    /// <summary>
    /// What the crosshair reads with the pointer at (<paramref name="mx"/>,
    /// <paramref name="my"/>), or null when the pointer is more than 8 px
    /// outside the plot. The crosshair sits on the nearest grid time, found
    /// by time: the grid is even but for a live chart's last sample, which is
    /// the edge, however near the bin before it. It runs through every lane.
    /// </summary>
    public LineHover? Hover(double mx, double my)
    {
        if (Empty) return null;
        var plot = Plot;
        if (mx < plot.X - 8 || mx > plot.X + plot.W + 8 || my < plot.Y - 8 || my > plot.Y + plot.H + 8) return null;

        int idx = Nearest(T0 + (mx - plot.X) / plot.W * (T1 - T0));
        // Zoomed, never a sample past the plot's edges.
        if (Zoomed && First <= Last) idx = Math.Clamp(idx, First, Last);
        var px = Px(times[idx]);
        var x = Format.Round(px) + 0.5;

        // The lane under the pointer: the one whose plot (or title) holds
        // it, or the nearest.
        int under = 0;
        double best = double.PositiveInfinity;
        foreach (var b in Lanes)
        {
            double top = double.IsNaN(b.TitleY) ? b.Plot.Y : b.TitleY - TitleBand / 2;
            double d = my < top ? top - my : my > b.Plot.Bottom ? my - b.Plot.Bottom : 0;
            if (d < best) (best, under) = (d, b.Index);
        }

        var dots = new List<EndMarker>();
        var first = new List<int>();
        for (int k = 0; k < Lanes.Count; k++)
        {
            var series = lanes[k].Series;
            for (int i = 0; i < series.Count; i++)
            {
                var v = series[i].Values[idx];
                if (!double.IsFinite(v)) continue;   // a compared run past its own end; a ratio lifted
                if (k == 0) first.Add(i);
                dots.Add(new EndMarker(i, x, Lanes[k].Py(v)) { Lane = k });
            }
        }
        var lane0 = lanes[0].Series;
        first.SortByDescending(i => lane0[i].Values[idx]);

        List<HoverLine> table = [];
        IReadOnlyList<string>? columns = null;
        if (Lanes.Count > 1)
        {
            columns = Lanes.Select(b => b.Title).ToList();
            // A name's value in each lane, by its name: the lanes are drawn
            // from one list of characters, so a name is one line in each.
            var by = new Dictionary<string, (int Lane, int Series, string[] Values, double Key)>(StringComparer.Ordinal);
            var order = new List<string>();
            for (int k = 0; k < Lanes.Count; k++)
            {
                var series = lanes[k].Series;
                for (int i = 0; i < series.Count; i++)
                {
                    var v = series[i].Values[idx];
                    if (!double.IsFinite(v)) continue;
                    var name = series[i].Name;
                    if (!by.TryGetValue(name, out var row))
                    {
                        // A lane with nothing for this name here (a ratio
                        // lifted, no dot in this bin) says so with a dash.
                        row = (k, i, Enumerable.Repeat("—", Lanes.Count).ToArray(), double.NegativeInfinity);
                        order.Add(name);
                    }
                    row.Values[k] = LaneFormat.Value(Lanes[k].Unit, v);
                    if (k == under) row.Key = v;
                    by[name] = row;
                }
            }
            table = order.OrderByDescending(n => by[n].Key)
                         .Select(n => new HoverLine(n, by[n].Lane, by[n].Series, by[n].Values)).ToList();
        }

        return new LineHover
        {
            Index = idx,
            X = x,
            AnchorX = px,
            Head = Format.Elapsed(times[idx]),
            Rows = first.Select(i => new HoverRow(lane0[i].Name, LaneFormat.Value(lanes[0].Unit, lane0[i].Values[idx]), i)).ToList(),
            Dots = dots,
            Lane = under,
            Columns = columns,
            Table = table,
        };
    }

    /// <summary>
    /// What the chart shows, in a sentence for a screen reader: "3 lines over
    /// 00:24. Highest: Player, 12,345". The time is the session clock at the
    /// grid's end, as the readout over the chart prints it.
    /// </summary>
    public static string Summary(double[] times, IReadOnlyList<(string Name, double[] Values)> series)
    {
        if (times.Length == 0 || series.Count == 0) return "No data";
        // The line that ends highest, and where it ends.
        string? top = null;
        double most = double.NegativeInfinity;
        foreach (var (name, values) in series)
        {
            double last = double.NaN;
            for (int i = values.Length - 1; i >= 0 && !double.IsFinite(last); i--) last = values[i];
            if (double.IsFinite(last) && last > most) (top, most) = (name, last);
        }
        string lines = series.Count == 1 ? "1 line" : series.Count.ToString(CultureInfo.InvariantCulture) + " lines";
        string over = lines + " over " + Format.Stopwatch(times[^1]);
        return top is null ? over : $"{over}. Highest: {top}, {Format.Int(most)}";
    }

    /// <summary>The grid time nearest <paramref name="t"/>, by its index.</summary>
    int Nearest(double t)
    {
        int i = Array.BinarySearch(times, t);
        if (i >= 0) return i;
        i = ~i;   // the first time past t
        if (i == 0) return 0;
        if (i >= times.Length) return times.Length - 1;
        return t - times[i - 1] <= times[i] - t ? i - 1 : i;
    }
}
