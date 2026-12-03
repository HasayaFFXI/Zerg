using Zerg.Core.Charts;

namespace Zerg.Core.Tests;

/// <summary>A chart zoomed into the range picked on it: the view, the grid
/// made finer for it, and the Timeline and Gap view laid out over it.</summary>
public class ZoomTests
{
    sealed record Line(string Name, double[] Values, bool Group = false) : ILineSeries;

    static double Width(string s, bool bold) => s.Length * 7;

    [Fact]
    public void The_view_is_the_range_and_a_tenth_of_it_either_side()
    {
        var v = Zoom.View(new ClockRange(100_000, 200_000), 0, 600_000);
        Assert.Equal(new ClockRange(90_000, 210_000), v);
    }

    [Fact]
    public void The_view_is_cut_to_what_the_chart_spans()
    {
        // A range from the session's zero has its margin on the right alone.
        Assert.Equal(new ClockRange(0, 66_000), Zoom.View(new ClockRange(0, 60_000), 0, 600_000));
        Assert.Equal(new ClockRange(534_000, 600_000), Zoom.View(new ClockRange(540_000, 600_000), 0, 600_000));
    }

    [Fact]
    public void No_range_or_a_view_of_everything_is_the_whole_span()
    {
        Assert.Null(Zoom.View(null, 0, 600_000));
        Assert.Null(Zoom.View(new ClockRange(5_000, 5_000), 0, 600_000));
        Assert.Null(Zoom.View(new ClockRange(10_000, 590_000), 0, 600_000));
    }

    [Fact]
    public void A_zoomed_grid_gives_its_view_as_many_points_as_a_whole_one()
    {
        Assert.Equal(400, Zoom.Points(3_600_000, null));
        // A minute of an hour: its view (72 s) would want 20,000 over the hour.
        Assert.Equal(Zoom.Most, Zoom.Points(3_600_000, new ClockRange(0, 60_000)));
        Assert.Equal(2000, Zoom.Points(1_800_000, new ClockRange(600_000, 900_000)));
        Assert.Equal(400, Zoom.Points(60_000, new ClockRange(0, 60_000)));
        var grid = TimeGrid.Of([0, 1_800_000], 0, null, 400, new ClockRange(600_000, 900_000))!;
        // Unzoomed, 1800 s in 400 bins is a 5 s step; the five minutes zoomed into get 1 s.
        Assert.Equal(1000, grid.Step);
        Assert.Equal(5000, TimeGrid.Of([0, 1_800_000], 0)!.Step);
    }

    [Fact]
    public void A_zoomed_grid_has_an_edge_on_the_ranges_start_and_every_line_is_at_zero_there()
    {
        // A fight from 3:16:21.9 to 3:16:43.4 of a session three hours and
        // more long: 2 s steps, which from the zero fall at 3:16:20 and
        // 3:16:22, the first hit between them.
        double from = 11_781_900, to = 11_803_400;
        var hits = new List<CombatEvent>();
        for (double t = from; t <= to; t += 700)
            hits.Add(new CombatEvent { T = t, Actor = hits.Count % 2 == 0 ? "A" : "B", Hit = true, Dmg = 100, Kind = "melee" });
        var range = new ClockRange(from, to);
        var grid = TimeGrid.Of(hits.Select(e => e.T), 0, null, 400, range)!;
        Assert.Equal(2000, grid.Step);
        int at = Array.IndexOf(grid.Times, from);
        Assert.True(at > 0);
        Assert.Equal(hits[^1].T, grid.Times[^1]);
        // Zoomed, every hit in view is a sample of its own, between the even
        // ends; outside the view the ends are even, one on the range's start.
        Assert.All(hits, h => Assert.Contains(h.T, grid.Times));
        Assert.Equal(from + 700, grid.Times[at + 1]);
        var view = Zoom.View(range, 0, hits[^1].T)!;
        Assert.All(grid.Times.Where(t => t < view.From).Skip(1), t => Assert.Equal(0, (from - t) % 2000));

        // Every line is at zero up to the range's start, where the first hit
        // is: a step there.
        Assert.Equal(0, Plot.Line(PlotStat.Total, Plot.Damage(PlotStat.Total, hits, grid)["A"], grid, 0)[at - 1]);
        Assert.Equal(100, Plot.Line(PlotStat.Total, Plot.Damage(PlotStat.Total, hits, grid)["A"], grid, 0)[at]);
        Assert.Equal(0, Plot.Line(PlotStat.Total, Plot.Damage(PlotStat.Total, hits, grid)["B"], grid, 0)[at]);
        // Each sample is what was dealt by its time, the last all of it.
        var all = Counting.Cumulative(hits, ["A", "B"], 0, null, 400);
        Assert.Equal(0, all.Series.Sum(s => s.Values[0]));
        Assert.Equal(hits.Count * 100, all.Series.Sum(s => s.Values[^1]));
    }

    [Fact]
    public void A_zoomed_view_with_more_events_than_the_most_has_the_even_ends_alone()
    {
        var times = Enumerable.Range(0, TimeGrid.MostEvents + 10).Select(i => 600_000 + i * 37.0).ToList();
        times.Add(0);
        var range = new ClockRange(600_000, times.Max());
        var grid = TimeGrid.Of(times, 0, null, 400, range)!;
        Assert.True(grid.Count < TimeGrid.MostEvents);
        Assert.Equal(grid.Count, grid.Times.Distinct().Count());
    }

    [Fact]
    public void A_zoomed_gap_view_that_steps_holds_each_value_to_the_next_sample()
    {
        double[] times = [0, 10_000, 20_000, 30_000];
        double[] gap = [0, 100, -50, 200];
        var l = GapLayout.Compute(times, gap, 600, 200, steps: true);
        var line = Assert.Single(l.Stretches);
        Assert.Equal(7, line.Count);   // a corner before each point but the first
        for (int i = 1; i < line.Count; i += 2)
        {
            Assert.Equal(line[i - 1].Y, line[i].Y);   // level from the point before
            Assert.Equal(line[i + 1].X, line[i].X);   // to the next point's time
        }
    }

    [Fact]
    public void A_zoomed_timeline_spans_its_view_and_scales_to_what_is_in_it()
    {
        double[] times = [0, 10_000, 20_000, 30_000, 40_000, 50_000, 60_000];
        var line = new Line("A", [0, 100, 200, 300, 400, 500, 600]);
        var l = LineLayout.Compute(900, 300, times, [line], false, true, Width, new ClockRange(18_000, 32_000));
        Assert.True(l.Zoomed);
        Assert.Equal(18_000, l.T0);
        Assert.Equal(32_000, l.T1);
        Assert.Equal((2, 3), (l.First, l.Last));
        // Of the samples drawn, the one either side of the view too: 100 to 400.
        Assert.Equal(400, l.YTop);
        // The marker and the label are where the line leaves the view.
        var marker = Assert.Single(l.Markers);
        Assert.Equal(l.Px(30_000), marker.X, 6);
        Assert.Equal("300", Assert.Single(l.Labels).Total);
    }

    [Fact]
    public void A_zoomed_timeline_reads_no_sample_past_its_edges()
    {
        double[] times = [0, 10_000, 20_000, 30_000, 40_000];
        var l = LineLayout.Compute(900, 300, times, [new Line("A", [0, 1, 2, 3, 4])], false, false, Width,
                                   new ClockRange(10_000, 30_000));
        var left = l.Hover(l.Plot.X - 4, l.Plot.Y + 10)!;
        var right = l.Hover(l.Plot.Right + 4, l.Plot.Y + 10)!;
        Assert.Equal(1, left.Index);
        Assert.Equal(3, right.Index);
    }

    [Fact]
    public void A_zoomed_timeline_keeps_its_view_as_the_edge_steps()
    {
        double[] times = [0, 10_000, 20_000];
        var l = LineLayout.Compute(900, 300, times, [new Line("A", [0, 1, 2])], false, false, Width,
                                   new ClockRange(5_000, 15_000));
        l.Retime([0, 10_000, 25_000]);
        Assert.Equal((5_000, 15_000), (l.T0, l.T1));
    }

    [Fact]
    public void A_zoomed_gap_view_spans_its_view_and_names_who_leads_where_it_leaves_it()
    {
        double[] times = [0, 10_000, 20_000, 30_000, 40_000, 50_000];
        double[] gap = [0, 50, -300, 120, 400, 9_000];
        var whole = GapLayout.Compute(times, gap, 600, 200);
        Assert.Equal((0, 50_000), (whole.Start, whole.End));
        Assert.Equal(9_000, whole.Ahead);

        var l = GapLayout.Compute(times, gap, 600, 200, new ClockRange(8_000, 32_000));
        Assert.True(l.Zoomed);
        Assert.Equal((8_000, 32_000), (l.Start, l.End));
        Assert.Equal(120, l.Ahead);
        // Scaled to what is drawn: the view and the sample either side of
        // it (400), not the 9,000 past that.
        Assert.Contains(l.Values, v => v.Label == "+500");
        Assert.All(l.Times, t => Assert.InRange(t.At, l.Left, l.Right));
    }
}
