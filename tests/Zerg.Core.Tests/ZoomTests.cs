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
