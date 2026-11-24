using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Zerg.Core;
using Zerg.Core.Charts;

namespace Zerg.Charts;

/// <summary>
/// The cumulative chart: one line per series on a shared time grid, with end
/// markers, end labels and a crosshair that reads every line at one instant.
///
/// <para>Five layers, in two kinds. Two <b>stand</b> between counts: under the
/// lines, the value axis (gridlines, their labels, the baseline); over them,
/// what is at the lines' ends (the rule that says the session is counting,
/// the markers, the names and the lines back to their markers). They are
/// drawn when the data, the size, the inks or the DPI change, and not when
/// the live edge steps: none of them depends on the time at the edge. On a
/// floating panel their text has a dark outline (<see cref="Chart.Halo"/>),
/// which costs nothing between counts for that reason. Two
/// <b>move</b> with the edge, at the draw frequency: the lines themselves,
/// kept as a bitmap between redraws, and the time axis's labels. The
/// crosshair is a layer of its own, drawn when the pointer reaches another
/// grid time.</para>
///
/// <para>The party's deaths and kills are marked where they fell
/// (<see cref="LineModel.Deaths"/>, <see cref="LineModel.Kills"/>): a death
/// is an X on its character's line, the line dashed and dimmed from it to
/// their next action, and a tick on the time axis; a kill is a fainter tick.
/// All of it is placed by the time axis, so it moves with the edge, on the
/// lines' layer and the axis's.</para>
///
/// <para><b>A range is picked by dragging across it</b> (a Timeline), as
/// <see cref="RangeChart"/> says. Its layer is over the lines, placed by the
/// time axis as they are, so it moves with the edge. The chart zooms into
/// the range picked (<see cref="RangeChart.ViewOf"/>): the view is the
/// layout's span, the value axes are of what is in it, the lines are cut at
/// the plot's edges and drawn only where they cross it, and a line's marker
/// and label are where it leaves the view.</para>
/// </summary>
public sealed class LineChart : RangeChart
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(LineModel),
        typeof(LineChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) =>
        {
            // New data states its own edge; one stepped to earlier belongs to the old data.
            var chart = (LineChart)d;
            chart.edge = double.NaN;
            chart.Fit();
        }));

    /// <summary>How many of the model's lanes the chart has room for
    /// (<see cref="LineLayout.Fits"/>): it says so whenever its height or
    /// its lanes change, for the Plot button to say how many are put aside.
    /// Bind it one way to the source.</summary>
    public static readonly DependencyProperty LanesShownProperty = DependencyProperty.Register(nameof(LanesShown), typeof(int),
        typeof(LineChart), new FrameworkPropertyMetadata(TimelinePlot.Most, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty EndLabelsProperty = DependencyProperty.Register(nameof(EndLabels), typeof(bool),
        typeof(LineChart), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EdgeProperty = DependencyProperty.Register(nameof(Edge), typeof(double),
        typeof(LineChart), new FrameworkPropertyMetadata(double.NaN, (d, e) =>
        {
            // Not AffectsRender: that redraws a chart nobody can see (its
            // section is off screen, the window is in the tray), and at the
            // draw frequency that cost as much as drawing the one on screen.
            // A chart is drawn again when it comes back into view.
            var chart = (LineChart)d;
            chart.edge = (double)e.NewValue;
            if (chart.IsVisible) chart.InvalidateVisual();
        }));

    public static readonly DependencyProperty LiveInkProperty = RegisterInk(nameof(LiveInk), typeof(LineChart));
    public static readonly DependencyProperty LeaderInkProperty = RegisterInk(nameof(LeaderInk), typeof(LineChart));
    public static readonly DependencyProperty DeathInkProperty = RegisterInk(nameof(DeathInk), typeof(LineChart));

    /// <summary>How strong the rule at a counting session's edge is drawn.</summary>
    const double LiveStrength = 0.55;
    /// <summary>How strong a line is drawn between a death and its character's next action.</summary>
    const double DownStrength = 0.45;
    /// <summary>Half an X's width; how tall a death's or a kill's tick stands over the baseline.</summary>
    const double CrossReach = 3.5, MarkTick = 6;

    readonly DrawingVisual back = new(), axis = new();
    readonly DrawingVisual lines = new() { CacheMode = new BitmapCache { SnapsToDevicePixels = true } };
    readonly DrawingVisual front = new(), crosshair = new();
    double edge = double.NaN;
    LineLayout? layout;
    LineHover? hover;

    // What the standing layers were last drawn for. While all of it holds, a
    // redraw is the edge stepping, and they are left alone.
    LineModel? drawnModel;
    double drawnW, drawnH;
    bool drawnCompact, drawnEndLabels;
    string? drawnEmpty;
    ClockRange? drawnView;
    int drawnEpoch = -1;

    // The model's grid with the edge in its last place: one copy for as long
    // as the model lasts, written to on every step.
    double[]? stepped;
    LineModel? steppedOf;

    public LineChart()
    {
        Layers(back, axis, lines, RangeLayer, front, crosshair);
        SetResourceReference(LiveInkProperty, "LiveBrush");
        SetResourceReference(LeaderInkProperty, "Line3Brush");
        SetResourceReference(DeathInkProperty, "CritBrush");
    }

    public LineModel? Model { get => (LineModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }

    public int LanesShown { get => (int)GetValue(LanesShownProperty); set => SetValue(LanesShownProperty, value); }

    /// <summary>Says how many lanes fit, when that changed.</summary>
    void Fit()
    {
        if (Model is not { } m || ActualHeight < 1) return;
        int fits = LineLayout.Fits(ActualHeight, m.AllLanes.Count, Compact);
        if (fits != LanesShown) SetCurrentValue(LanesShownProperty, fits);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (sizeInfo.HeightChanged) Fit();
    }

    /// <summary>Name every line at its end, in the margin right of the plot,
    /// in place of a legend; and draw the line that leads stronger than the
    /// pack.</summary>
    public bool EndLabels { get => (bool)GetValue(EndLabelsProperty); set => SetValue(EndLabelsProperty, value); }

    /// <summary>
    /// The live edge: the session clock, in milliseconds. Setting it moves a
    /// live model's last grid time there and redraws, so the lines run flat
    /// through a quiet stretch instead of standing still and then lurching.
    /// Step it at the draw frequency (<see cref="DrawRate"/>), never per
    /// frame. It is ignored for a model that is not live, and forgotten when
    /// the model changes.
    /// </summary>
    public double Edge { get => (double)GetValue(EdgeProperty); set => SetValue(EdgeProperty, value); }

    protected override PickSpan? Span => layout is { Empty: false } l ? new PickSpan(l.Plot, l.T0, l.T1) : null;

    protected override double Below => LineLayout.TickLength;

    /// <summary>The rule at the right-hand edge while the session is counting.</summary>
    public Brush LiveInk { get => Get(LiveInkProperty); set => SetValue(LiveInkProperty, value); }
    /// <summary>The thin line from a marker to a name that was moved clear of its neighbours.</summary>
    public Brush LeaderInk { get => Get(LeaderInkProperty); set => SetValue(LeaderInkProperty, value); }
    /// <summary>A death: its X and its tick.</summary>
    public Brush DeathInk { get => Get(DeathInkProperty); set => SetValue(DeathInkProperty, value); }

    Brush InkOf(LineSeries s) => s.Group ? Muted : s.Party ? Ink : Solid(s.Color);

    /// <summary>A line of a lane, by the lane's index and its own.</summary>
    static LineSeries SeriesOf(LineModel m, int lane, int series) => m.AllLanes[lane].Series[series];

    protected override void Paint(double w, double h)
    {
        var m = Model;
        if (m == null || w < 1 || h < 1)
        {
            layout = null;
            drawnModel = null;
            Clear(back);
            Clear(axis);
            Clear(lines);
            Clear(RangeLayer);
            Clear(front);
            return;
        }

        var times = Grid(m);
        bool compact = Compact, endLabels = EndLabels;
        var empty = EmptyText;
        // Of the model's grid, not the stepped edge: a view cut short by the
        // edge moves with a count, not with every step.
        var view = m.Times.Length > 0 ? ViewOf(m.Times[0], m.Times[^1]) : null;

        if (layout != null && ReferenceEquals(m, drawnModel) && w == drawnW && h == drawnH && compact == drawnCompact
            && endLabels == drawnEndLabels && empty == drawnEmpty && Epoch == drawnEpoch && view == drawnView)
        {
            // The edge stepped, and nothing else: the time axis is worked
            // out again and the two layers that follow it are drawn.
            if (layout.Empty) return;
            layout.Retime(times);
        }
        else
        {
            // The model is the caller's and may be drawn by another chart too,
            // so the edge is in a copy of its grid (Grid), never in the model.
            layout = LineLayout.Compute(w, h, times, m.AllLanes, compact, endLabels,
                                        (s, bold) => Text(s, LabelSize, bold, bold ? Ink : Ink2).Width, view);
            (drawnModel, drawnW, drawnH, drawnCompact, drawnEndLabels, drawnEmpty, drawnEpoch, drawnView) =
                (m, w, h, compact, endLabels, empty, Epoch, view);
            if (layout.Empty)
            {
                Clear(axis);
                Clear(lines);
                Clear(RangeLayer);
                Clear(front);
                using var e = back.RenderOpen();
                DrawEmpty(e, w, h, "No damage yet");
                return;
            }
            DrawBack(layout);
            DrawFront(layout, m);
        }
        DrawAxis(layout);
        DrawLines(layout, m, times);
        DrawRange();
    }

    /// <summary>The model's grid, with its last time at the edge when the
    /// model is live and the edge has been stepped to somewhere it can be.</summary>
    double[] Grid(LineModel m)
    {
        var times = m.Times;
        if (!m.Live || times.Length == 0 || double.IsNaN(edge) || edge == times[^1]
            || (times.Length >= 2 && edge < times[^2]))
            return times;
        if (stepped == null || !ReferenceEquals(steppedOf, m) || stepped.Length != times.Length)
        {
            stepped = (double[])times.Clone();
            steppedOf = m;
        }
        stepped[^1] = edge;
        return stepped;
    }

    /// <summary>Under the lines: the value axis. It stands between counts.</summary>
    void DrawBack(LineLayout l)
    {
        var plot = l.Plot;
        using var dc = back.RenderOpen();
        var grid = Hairline(GridInk);
        foreach (var t in l.YTicks)
        {
            var y = SnapLine(t.Pos);
            dc.DrawLine(grid, new Point(plot.X, y), new Point(plot.Right, y));
            var text = Text(t.Label, AxisSize, false, Muted);
            Label(dc, text, plot.X - LineLayout.YLabelGap - text.Width, y - text.Height / 2);
        }
        // Each lane's floor; the last is the time axis's baseline. A lane's
        // name over it, in small capitals, while there are two or more.
        foreach (var lane in l.Lanes)
        {
            var floor = SnapLine(lane.Floor);
            dc.DrawLine(Hairline(AxisInk), new Point(plot.X, floor), new Point(plot.Right, floor));
            if (double.IsNaN(lane.TitleY) || lane.Title.Length == 0) continue;
            var title = Text(lane.Title.ToUpperInvariant(), AxisSize - 0.5, true, Ink2);
            Label(dc, title, plot.X, lane.TitleY - title.Height / 2);
        }
    }

    /// <summary>The time axis: a tick and a label per round time. It moves
    /// with the edge, at the draw frequency, so its labels are drawn plain
    /// (Draw, not Label): on a floating panel they are the one piece of the
    /// chart's text without an outline, and the one piece drawn on a beat.</summary>
    void DrawAxis(LineLayout l)
    {
        var plot = l.Plot;
        using var dc = axis.RenderOpen();
        var pen = Hairline(AxisInk);
        var floor = SnapLine(l.AxisY);
        foreach (var t in l.XTicks)
        {
            var x = SnapLine(t.Pos);
            dc.DrawLine(pen, new Point(x, floor), new Point(x, floor + LineLayout.TickLength));
            // The first begins at the plot's edge instead of hanging out
            // under the value axis's labels.
            var text = Text(t.Label, AxisSize, false, Muted);
            Draw(dc, text, Math.Max(plot.X, t.Pos - text.Width / 2), plot.Bottom + LineLayout.XLabelGap);
        }

        // Kills, faint, then deaths over them: a short tick up from the
        // baseline at each, so the time ticks under it stay readable.
        if (Model is not { } m) return;
        var kill = Hairline(Muted);
        foreach (var k in m.Kills ?? [])
            if (Within(l, k.At) is double x)
                dc.DrawLine(kill, new Point(x, floor - MarkTick), new Point(x, floor));
        var death = CachedPen(DeathInk, 8, () => new Pen(DeathInk, 1.5));
        foreach (var d in m.Deaths ?? [])
            if (Within(l, d.At) is double x)
                dc.DrawLine(death, new Point(x, floor - MarkTick), new Point(x, floor));
    }

    /// <summary>Where a time is across the plot, on a pixel centre, or null
    /// when it is outside the plot's span.</summary>
    double? Within(LineLayout l, double t) => t < l.T0 || t > l.T1 ? null : SnapLine(l.Px(t));

    /// <summary>The last grid time at or before <paramref name="t"/>, by its index; -1 for none.</summary>
    static int AtOrBefore(double[] times, double t)
    {
        int i = Array.BinarySearch(times, t);
        return i >= 0 ? i : ~i - 1;
    }

    /// <summary>The lines. They move with the edge. A stretch from one of
    /// the party's deaths to their next action is dashed and dimmed, and
    /// the death an X on the line.</summary>
    void DrawLines(LineLayout l, LineModel m, double[] times)
    {
        using var dc = lines.RenderOpen();
        var deaths = m.Deaths ?? [];
        var all = m.AllLanes;
        // Zoomed, the samples in view and the one either side, whose lines
        // run to the plot's edges and are cut there (with room for a pen's
        // width over and under the lane, where its top and floor are).
        var (from, to) = l.Zoomed ? (Math.Max(0, Math.Min(l.First, l.Last) - 1), Math.Max(l.First, l.Last) + 1)
                                  : (0, times.Length - 1);
        foreach (var box in l.Lanes)
        {
            var lane = all[box.Index];
            if (l.Zoomed) dc.PushClip(new RectangleGeometry(new Rect(box.Plot.X, box.Plot.Y - 3, box.Plot.W, box.Plot.H + 6)));
            if (box.Dots) DrawDots(dc, l, box, lane, times, from, to);
            else DrawLane(dc, l, box, lane, deaths, times, from, to);
            if (l.Zoomed) dc.Pop();
        }
    }

    /// <summary>Which line of a lane a death is marked on: its character's,
    /// by key, or by index in the first lane of a chart without keys.</summary>
    static int? DeathLine(LineDeath d, LineLane lane, int index)
    {
        if (d.Key is { } key)
        {
            for (int i = 0; i < lane.Series.Count; i++)
                if (lane.Series[i].Key == key) return i;
            return null;
        }
        return index == 0 ? d.Series : null;
    }

    /// <summary>An each-one lane: a dot at every value, no line between.</summary>
    void DrawDots(DrawingContext dc, LineLayout l, LaneBox box, LineLane lane, double[] times, int from, int to)
    {
        foreach (var s in lane.Series)
        {
            var ink = InkOf(s);
            int n = Math.Min(Math.Min(times.Length, s.Values.Length), to + 1);
            for (int j = from; j < n; j++)
                if (double.IsFinite(s.Values[j]))
                    dc.DrawEllipse(ink, null, new Point(l.Px(times[j]), box.Py(s.Values[j])),
                                   LineLayout.DotRadius, LineLayout.DotRadius);
        }
    }

    void DrawLane(DrawingContext dc, LineLayout l, LaneBox box, LineLane lane, IReadOnlyList<LineDeath> deaths, double[] times,
                  int from, int to)
    {
        for (int i = 0; i < lane.Series.Count; i++)
        {
            var s = lane.Series[i];
            var down = deaths.Where(d => DeathLine(d, lane, box.Index) == i).ToList();
            // Down between two grid times: after a death, before the next action.
            bool Down(double t0, double t1) => down.Any(d => t0 >= d.At && t1 <= (d.Next ?? double.PositiveInfinity));
            var g = new StreamGeometry();
            var dashed = down.Count > 0 ? new StreamGeometry() : null;
            using (var ctx = g.Open())
            using (var dash = dashed?.Open())
            {
                bool pen = false;
                int n = Math.Min(Math.Min(times.Length, s.Values.Length), to + 1);
                Point last = default;
                for (int j = from; j < n; j++)
                {
                    if (!double.IsFinite(s.Values[j])) { pen = false; continue; }
                    var p = new Point(l.Px(times[j]), box.Py(s.Values[j]));
                    if (pen && dash != null && Down(times[j - 1], times[j]))
                    {
                        dash.BeginFigure(last, false, false);
                        dash.LineTo(p, true, true);
                        ctx.BeginFigure(p, false, false);
                    }
                    else if (pen) ctx.LineTo(p, true, true);
                    else ctx.BeginFigure(p, false, false);
                    pen = true;
                    last = p;
                }
            }
            g.Freeze();
            var ink = InkOf(s);
            dc.DrawGeometry(null, LinePen(ink, s.Group, lead: i == box.Leader), g);
            if (dashed != null)
            {
                dashed.Freeze();
                dc.DrawGeometry(null, DownPen(ink), dashed);
            }
        }

        // The X at each death, on its character's line where the line
        // stood then, ringed in the chart's surface as a marker is.
        var ring = CachedPen(Surface, 9, () => new Pen(Surface, 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        var cross = CachedPen(DeathInk, 10, () => new Pen(DeathInk, 1.75) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        foreach (var d in deaths)
        {
            if (DeathLine(d, lane, box.Index) is not int si || si >= lane.Series.Count || d.At < l.T0 || d.At > l.T1) continue;
            int j = AtOrBefore(times, d.At);
            var values = lane.Series[si].Values;
            // Where the line stood then; a ratio lifted there has no place for an X.
            if (j < 0 || j >= values.Length || !double.IsFinite(values[j])) continue;
            double x = l.Px(d.At), y = box.Py(values[j]), r = CrossReach;
            foreach (var pen in new[] { ring, cross })
            {
                dc.DrawLine(pen, new Point(x - r, y - r), new Point(x + r, y + r));
                dc.DrawLine(pen, new Point(x - r, y + r), new Point(x + r, y - r));
            }
        }
    }

    /// <summary>A line's own colour, dimmed and dashed: its character is
    /// down, as far as the file can say.</summary>
    Pen DownPen(Brush ink) => CachedPen(ink, 11, () =>
    {
        var faint = ink.Clone();
        faint.Opacity *= DownStrength;
        faint.Freeze();
        return new Pen(faint, 1.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            DashCap = PenLineCap.Round,
            DashStyle = new DashStyle([2, 2.5], 0),
        };
    });

    /// <summary>Over the lines: what is at their ends. It stands between counts.</summary>
    void DrawFront(LineLayout l, LineModel m)
    {
        var plot = l.Plot;
        using var dc = front.RenderOpen();

        // The edge of a session that is counting, when the plot runs to it.
        if (m.Running && l.Last == m.Times.Length - 1)
        {
            var x = SnapLine(plot.Right);
            dc.DrawLine(FaintHairline(LiveInk, LiveStrength), new Point(x, plot.Y), new Point(x, plot.Bottom));
        }

        foreach (var mark in l.Markers)
            dc.DrawEllipse(InkOf(SeriesOf(m, mark.Lane, mark.Series)), Ring, new Point(mark.X, mark.Y),
                           LineLayout.MarkerRadius, LineLayout.MarkerRadius);

        var leader = Hairline(LeaderInk);
        foreach (var label in l.Labels)
        {
            if (label.Elbow is { } e)
            {
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(new Point(e.X0, e.Y0), false, false);
                    ctx.LineTo(new Point(e.X1, e.Y1), true, true);
                    ctx.LineTo(new Point(e.X2, e.Y1), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(null, leader, g);
            }

            // The leader's name in the strongest ink; a total, where there
            // is one after the name, in the quietest.
            var text = Text(label.Text, LabelSize, label.Lead, label.Lead ? Ink : Ink2);
            Label(dc, text, label.X, label.Y - text.Height / 2);
            if (label.Total.Length > 0)
            {
                var total = Text(label.Total, LabelSize, false, Muted);
                Label(dc, total, label.TotalRight - total.Width, label.Y - total.Height / 2);
            }
        }
    }

    protected override string Summary()
    {
        if (Model is not { Times.Length: > 0 } m || m.AllLanes[0].Series.Count == 0) return Nothing("No data");
        var summary = LineLayout.Summary(m.Times, m.AllLanes[0].Series.Select(s => (s.Name, s.Values)).ToList());
        if (m.AllLanes.Count > 1)
            summary = string.Join(", ", m.AllLanes.Take(layout?.Lanes.Count ?? 1).Select(x => x.Title)) + ". " + summary;
        int kills = m.Kills?.Count ?? 0, deaths = m.Deaths?.Count ?? 0;
        return kills + deaths == 0 ? summary
            : summary + ". " + Format.Int(kills) + (kills == 1 ? " kill, " : " kills, ") +
              Format.Int(deaths) + (deaths == 1 ? " death" : " deaths");
    }

    protected override Readout? ReadoutAt(Point p)
    {
        // Only over a layout drawn for this model: a new one (a range let
        // go, and with it the zoomed grid) has other samples, and is read
        // once it is drawn.
        hover = ReferenceEquals(drawnModel, Model) ? layout?.Hover(p.X, p.Y) : null;
        if (hover == null || Model is not { } m) return null;
        var rows = hover.Columns != null
            ? hover.Table.Select(r => new ReadoutRow(r.Name, "", InkOf(SeriesOf(m, r.Lane, r.Series))) { Values = r.Values }).ToList()
            : hover.Rows.Select(r => new ReadoutRow(r.Label, r.Value, InkOf(SeriesOf(m, 0, r.Series)))).ToList();
        // What fell in the stretch the crosshair reads: from halfway back to
        // the grid time before it to halfway on to the one after.
        var times = Grid(m);
        int i = hover.Index;
        double from = i > 0 ? (times[i - 1] + times[i]) / 2 : double.NegativeInfinity;
        double to = i < times.Length - 1 ? (times[i] + times[i + 1]) / 2 : double.PositiveInfinity;
        foreach (var k in m.Kills ?? [])
            if (k.At > from && k.At <= to)
                rows.Add(new ReadoutRow(k.Named + " killed", k.Length is double len ? "in " + Format.Elapsed(len, tenths: true) : ""));
        foreach (var d in m.Deaths ?? [])
            if (d.At > from && d.At <= to)
                rows.Add(new ReadoutRow(d.Name + " died", d.Next is double next
                    ? "acted again " + Format.Elapsed(next) : "not acted since", DeathInk));
        return new Readout((hover.Index, hover.Lane), hover.Head, null, rows, hover.AnchorX, p.Y)
        {
            Columns = hover.Columns,
            Lit = hover.Columns != null ? hover.Lane : -1,
        };
    }

    protected override void OnHover(Readout? readout)
    {
        using var dc = crosshair.RenderOpen();
        if (readout == null || hover == null || layout == null || Model is not { } m) return;
        var plot = layout.Plot;
        var x = SnapLine(hover.X);
        dc.DrawLine(DashedHairline(Muted), new Point(x, plot.Y), new Point(x, plot.Bottom));
        foreach (var d in hover.Dots)
            dc.DrawEllipse(InkOf(SeriesOf(m, d.Lane, d.Series)), Ring, new Point(x, d.Y), LineLayout.MarkerRadius, LineLayout.MarkerRadius);
    }
}
