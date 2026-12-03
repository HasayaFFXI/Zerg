using Zerg.Core.Charts;

namespace Zerg.Core.Tests;

/// <summary>
/// Any stat over the Timeline (RULES.md, "Plotting a stat over the
/// Timeline"): the grid, how a tally becomes a line, lanes and the hover
/// table, and that a line read to date ends on its column's figure.
/// </summary>
public class PlotTests
{
    static PlotStat Stat(string key, bool healing = false) => PlotStat.Of(key, healing)!;

    static CombatEvent Swing(double t, string who, bool hit, double dmg = 100, bool crit = false, string kind = "melee") =>
        new() { T = t, Kind = kind, Actor = who, Target = "Crab", Hit = hit, Dmg = hit ? dmg : 0, Crit = crit, Msg = hit ? 1 : 15 };

    // ---------------------------------------------------------------- the grid

    [Fact]
    public void The_grid_is_bins_of_a_second_at_least_from_the_zero()
    {
        var g = TimeGrid.Of([2_500, 9_000], from: 0)!;
        Assert.Equal(0, g.T0);
        Assert.Equal(1000, g.Step);
        Assert.Equal(10, g.Bins);
        Assert.False(g.Live);
        Assert.Equal(10, g.Count);           // the zero and each second's end
        Assert.Equal(3_000, g.Times[3]);
        Assert.Equal(3, g.Bin(2_500));       // the bin that ends at 3 s
        Assert.Equal(2, g.Bin(2_000));       // an event on an end is that end's
        Assert.Equal(9_000, g.Times[^1]);
        Assert.Equal(9, g.Bin(99_000));      // clamped
        Assert.Equal(0, g.Bin(-5));
    }

    [Fact]
    public void A_long_session_has_wider_bins_and_never_more_than_asked()
    {
        var g = TimeGrid.Of([0, 3_600_000], from: 0, maxPoints: 400)!;
        Assert.True(g.Bins <= 401);
        Assert.Equal(9000, g.Step);
        Assert.Equal(0, g.Step % 1000);
    }

    [Fact]
    public void A_live_grid_has_one_more_sample_at_the_clock()
    {
        var g = TimeGrid.Of([1_000, 4_000], from: 0, now: 7_300)!;
        Assert.True(g.Live);
        Assert.Equal(g.Bins + 1, g.Count);
        Assert.Equal(7_300, g.Times[^1]);
        Assert.Equal(4_000, g.TEvent);
    }

    [Fact]
    public void No_events_no_grid() => Assert.Null(TimeGrid.Of([], from: 0));

    [Fact]
    public void What_moves_only_at_an_event_steps_and_what_runs_with_the_clock_is_a_line()
    {
        foreach (var w in PlotStat.Windows)
        {
            Assert.True(Stat("total").Steps(w));
            Assert.True(Stat("kills").Steps(w));
            Assert.True(Stat("mp", healing: true).Steps(w));
            Assert.False(Stat("dps").Steps(w));
            Assert.False(Stat("casts", healing: true).Steps(w));
            Assert.False(Stat("eachWs").Steps(w));
            // A ratio to date moves only at an event; over a window it moves
            // as events leave it too, and is read as a line.
            Assert.Equal(w == 0, Stat("accuracy").Steps(w));
            Assert.Equal(w == 0, Stat("perMp", healing: true).Steps(w));
        }
    }

    // ---------------------------------------------------------------- lines

    static (TimeGrid Grid, Tally Tally) Rows(int seconds, Action<Tally, TimeGrid> fill)
    {
        var g = TimeGrid.Of([0, seconds * 1000.0], from: 0)!;
        var t = new Tally(g.Bins);
        fill(t, g);
        return (g, t);
    }

    [Fact]
    public void A_total_runs_up_and_a_rate_to_date_starts_at_once()
    {
        // 100 damage every second for 30 s, half a second into each.
        var (g, t) = Rows(30, (t, g) => { for (int s = 0; s < 30; s++) t.Num[g.Bin(s * 1000 + 500)] += 100; });
        var total = Plot.Line(Stat("total"), t, g, 0);
        // Each sample is what was dealt by its time: nothing at the zero.
        Assert.Equal(0, total[0]);
        Assert.Equal(100, total[1]);
        Assert.Equal(3000, total[^1]);

        var dps = Plot.Line(Stat("dps"), t, g, 0);
        // Nothing at the zero, a hit over no clock; from the next sample on, a rate.
        Assert.True(double.IsNaN(dps[0]));
        Assert.Equal(100, dps[1], 6);
        Assert.Equal(100, dps[20], 6);
        Assert.Equal(100, dps[29], 6);
    }

    [Fact]
    public void A_rate_to_date_runs_from_its_zero_when_given_one()
    {
        // A fight 100 s into the session: 100 damage a second for 40 s.
        var (g, t) = Rows(140, (t, g) => { for (int s = 100; s < 140; s++) t.Num[g.Bin(s * 1000 + 500)] += 100; });
        var session = Plot.Line(Stat("dps"), t, g, 0);
        var fight = Plot.Line(Stat("dps"), t, g, 0, zero: 100_500);
        // Over the session clock it barely rises; over the fight's it is the fight's.
        Assert.Equal(2000.0 / 120, session[120], 6);
        Assert.Equal(2000 / 19.5, fight[120], 6);
        // No rate before the zero; one at once after it, however high.
        Assert.True(double.IsNaN(fight[50]));
        Assert.True(double.IsNaN(fight[100]));
        Assert.Equal(100 / 0.5, fight[101], 6);
        // A window keeps its own clock.
        Assert.Equal(Plot.Line(Stat("dps"), t, g, 10)[120], Plot.Line(Stat("dps"), t, g, 10, zero: 100_500)[120]);
    }

    [Fact]
    public void A_rate_zero_is_the_first_hit_at_what_is_isolated()
    {
        static CombatEvent At(double t, string target, double id, int line, bool hit, string who = "A") =>
            Swing(t, who, hit) with { Target = target, TargetId = id, Line = line };
        var rows = new List<CombatEvent>
        {
            At(1_000, "Crab", 1, 1, true),
            At(5_000, "Tiger", 2, 2, false),        // a miss opens the pull: no start
            At(6_000, "Tiger", 2, 3, true, "B"),    // whoever lands it
            At(9_000, "Tiger", 3, 4, true),
            At(20_000, "Tiger", 2, 6, true),        // the next life on spawn 2
        };
        var tiger = new HashSet<string> { "Tiger" };
        Assert.Null(Counting.FirstHit(rows, null, null));
        // A name: the first hit at the first of its name.
        Assert.Equal(6_000, Counting.FirstHit(rows, tiger, null));
        // One fight: that life's first hit.
        var second = new Fight("Tiger", 2, 20_000, 1_000, 100, 5, 7);
        Assert.Equal(20_000, Counting.FirstHit(rows, null, second));
        // Nothing landed: its first row.
        Assert.Equal(5_000, Counting.FirstHit(rows.Take(2).ToList(), tiger, null));
    }

    [Fact]
    public void A_rate_over_a_window_counts_only_the_window()
    {
        // 300 a second for the first ten seconds, nothing after.
        var (g, t) = Rows(40, (t, g) => { for (int s = 0; s < 10; s++) t.Num[g.Bin(s * 1000 + 500)] += 300; });
        var last10 = Plot.Line(Stat("dps"), t, g, 10);
        Assert.Equal(300, last10[5], 6);
        Assert.Equal(0, last10[30], 6);
        // A window has no settling: it is full once it is ten seconds wide.
        Assert.False(double.IsNaN(last10[1]));
    }

    [Fact]
    public void A_ratio_is_drawn_from_its_first_event_and_lifted_with_none()
    {
        var acc = Stat("accuracy");
        var (g, t) = Rows(60, (t, g) =>
        {
            for (int s = 0; s < 7; s++) t.Num[g.Bin(s * 1000 + 500)] += 1;
            for (int s = 0; s < 7; s++) { t.Den[g.Bin(s * 1000 + 500)] += 1; t.N[g.Bin(s * 1000 + 500)] += 1; }
            // An eighth, a miss, at 8.5 s.
            t.Den[g.Bin(8500)] += 1;
            t.N[g.Bin(8500)] += 1;
        });
        var line = Plot.Line(acc, t, g, 0);
        Assert.True(double.IsNaN(line[0]));   // nothing swung yet
        Assert.Equal(1, line[1], 9);          // the first swing
        Assert.Equal(1, line[8], 9);          // the eighth, at 8.5 s, is after the sample at 8 s
        Assert.Equal(7.0 / 8, line[9], 9);
        // Over the last ten seconds likewise; by 30 s nobody has swung in
        // it: lifted, not 0%.
        var windowed = Plot.Line(acc, t, g, 10);
        Assert.True(double.IsNaN(windowed[0]));
        Assert.Equal(1, windowed[1], 9);
        Assert.Equal(7.0 / 8, windowed[9], 9);
        Assert.True(double.IsNaN(windowed[30]));
    }

    [Fact]
    public void Each_one_is_a_dot_per_bin_at_its_average_and_none_between()
    {
        var (g, t) = Rows(10, (t, g) =>
        {
            t.Num[g.Bin(2200)] += 900; t.Den[g.Bin(2200)] += 1;
            t.Num[g.Bin(2700)] += 1100; t.Den[g.Bin(2700)] += 1;
        });
        var dots = Plot.Line(Stat("eachWs"), t, g, 30);
        Assert.Equal(1000, dots[3]);
        Assert.True(double.IsNaN(dots[2]));
        Assert.True(double.IsNaN(dots[4]));
    }

    [Fact]
    public void Tallies_add_up_to_the_partys()
    {
        var g = TimeGrid.Of([0, 5000], from: 0)!;
        var rows = new[] { Swing(0, "A", true), Swing(1000, "B", true, 50), Swing(1500, "A", false) };
        var by = Plot.Damage(Stat("total"), rows, g);
        var party = Tally.Sum(by.Values, g.Bins);
        Assert.Equal(150, Plot.Line(Stat("total"), party, g, 0)[^1]);
    }

    [Fact]
    public void Accuracy_and_crit_count_melee_alone_and_no_pets()
    {
        var g = TimeGrid.Of([0, 20_000], from: 0)!;
        var rows = new List<CombatEvent>();
        for (int i = 0; i < 10; i++) rows.Add(Swing(i * 1000, "A", hit: i != 3, crit: i < 2));
        rows.Add(Swing(11_000, "A", true, kind: "ws"));
        rows.Add(Swing(12_000, "A", false) with { Owner = "A", Pet = "Carbuncle" });
        var acc = Plot.Line(Stat("accuracy"), Plot.Damage(Stat("accuracy"), rows, g)["A"], g, 0);
        var crit = Plot.Line(Stat("crit"), Plot.Damage(Stat("crit"), rows, g)["A"], g, 0);
        Assert.Equal(0.9, acc[^1], 9);
        Assert.Equal(2.0 / 9, crit[^1], 9);
    }

    [Fact]
    public void Kills_are_counted_where_they_fell()
    {
        var g = TimeGrid.Of([0, 10_000], from: 0)!;
        var line = Plot.Line(Stat("kills"), Plot.Kills([2_000, 7_000, 99_000], g), g, 0);
        // A kill on a sample's time is counted there.
        Assert.Equal(0, line[1]);
        Assert.Equal(1, line[2]);
        Assert.Equal(2, line[^1]);
    }

    // ---------------------------------------------------------------- a real parse

    static Snapshot Saved() => Tracker.Of(ParseFile.Import(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Parses", "MNK.zerg")).ReplaceLineEndings("\n"))).Count(new HashSet<string>(), true);

    [Fact]
    public void Every_damage_line_to_date_ends_on_its_column()
    {
        var c = Saved();
        var g = Counting.Grid(c.Timeline, 0)!;
        double End(string key, string who) =>
            Plot.Damage(Stat(key), c.Timeline, g) is var by && by.TryGetValue(who, out var t)
                ? Plot.Line(Stat(key), t, g, 0)[^1] : double.NaN;

        foreach (var a in c.Totals.Actors)
        {
            Assert.Equal(a.Total, End("total", a.Name), 6);
            if (a.AutoAcc is double acc && a.Split.AutoTries >= 8) Assert.Equal(acc, End("accuracy", a.Name), 9);
            if (a.AutoCrit is double crit && a.Split.AutoLanded >= 8) Assert.Equal(crit, End("crit", a.Name), 9);
            if (a.WsAcc is double wsAcc && a.Split.WsTries >= 2) Assert.Equal(wsAcc, End("wsAccuracy", a.Name), 9);
            if (a.WsAvg is double wsAvg) Assert.Equal(wsAvg, End("wsAvg", a.Name), 6);
        }
        Assert.Equal(c.Totals.Total, Plot.Line(Stat("total"), Tally.Sum(Plot.Damage(Stat("total"), c.Timeline, g).Values, g.Bins), g, 0)[^1], 6);
    }

    [Fact]
    public void Every_healing_line_to_date_ends_on_its_column()
    {
        var c = Saved();
        var g = TimeGrid.Of(c.Heals.Select(h => h.T), 0)!;
        double End(string key, string who) =>
            Plot.Healing(Stat(key, true), c.Heals, g, false, c.Overcure) is var by && by.TryGetValue(who, out var t)
                ? Plot.Line(Stat(key, true), t, g, 0)[^1] : double.NaN;

        Assert.NotEmpty(c.Healers);
        foreach (var h in c.Healers)
        {
            Assert.Equal(h.Total, End("healTotal", h.Name), 6);
            Assert.Equal(h.PetTotal, h.PetTotal > 0 ? End("petHealing", h.Name) : 0, 6);
            if (h.Mp > 0) Assert.Equal(h.Mp, End("mp", h.Name), 6);
            if (h.PerMp is double perMp) Assert.Equal(perMp, End("perMp", h.Name), 9);
            if (h.Avg is double avg) Assert.Equal(avg, End("avgCast", h.Name), 6);
            if (h.Overcure > 0) Assert.Equal(h.Overcure, End("overcure", h.Name), 6);
            var casts = Plot.Healing(Stat("casts", true), c.Heals, g, false)[h.Name];
            Assert.Equal(h.Casts, casts.Num.Sum());
        }
    }

    // ---------------------------------------------------------------- lanes

    sealed record Line(string Name, double[] Values, bool Group = false) : ILineSeries;

    sealed record Lane(string Title, IReadOnlyList<ILineSeries> Series, PlotUnit Unit = PlotUnit.Amount,
                       bool Fit = false, bool Dots = false) : ILineLane;

    static double Width(string s, bool bold) => s.Length * 7;

    [Fact]
    public void Lanes_that_do_not_fit_are_put_aside_never_squeezed()
    {
        Assert.Equal(1, LineLayout.Fits(120, 3, compact: false));
        Assert.Equal(3, LineLayout.Fits(460, 3, compact: false));
        Assert.True(LineLayout.Fits(200, 3, compact: false) < 3);
        Assert.Equal(1, LineLayout.Fits(40, 1, compact: false));   // one lane is always drawn
    }

    [Fact]
    public void Lanes_stand_one_over_the_other_the_first_tallest()
    {
        double[] times = [0, 1000, 2000, 3000];
        var lanes = new ILineLane[]
        {
            new Lane("Running total", [new Line("A", [0, 100, 200, 300]), new Line("B", [0, 50, 60, 70])]),
            new Lane("DPS", [new Line("A", [double.NaN, 100, 100, 100]), new Line("B", [double.NaN, 50, 30, 23])], PlotUnit.Rate),
            new Lane("Accuracy", [new Line("A", [0.9, 0.92, 0.95, 0.94]), new Line("B", [0.8, 0.81, 0.8, 0.82])], PlotUnit.Percent, Fit: true),
        };
        var l = LineLayout.Compute(900, 460, times, lanes, false, true, Width);
        Assert.Equal(3, l.Lanes.Count);
        for (int k = 1; k < 3; k++) Assert.True(l.Lanes[k].Plot.Y > l.Lanes[k - 1].Plot.Bottom);
        Assert.True(l.Lanes[0].Plot.H > l.Lanes[1].Plot.H * 1.3);
        Assert.Equal(l.Lanes[1].Plot.H, l.Lanes[2].Plot.H, 1);
        // Titles while there are two or more lanes.
        Assert.All(l.Lanes, b => Assert.False(double.IsNaN(b.TitleY)));
        // A ratio's axis is fitted to its spread: not from zero.
        Assert.True(l.Lanes[2].Bottom > 0);
        Assert.True(l.Lanes[2].Bottom <= 0.8 && l.Lanes[2].Top >= 0.95);
        // An amount's is.
        Assert.Equal(0, l.Lanes[1].Bottom);

        var one = LineLayout.Compute(900, 460, times, lanes.Take(1).ToList(), false, true, Width);
        Assert.True(double.IsNaN(one.Lanes[0].TitleY));
    }

    [Fact]
    public void A_fitted_axis_counts_in_round_steps_even_when_its_spread_holds_one()
    {
        double[] times = [0, 1000, 2000];
        var lanes = new ILineLane[]
        {
            new Lane("Total", [new Line("A", [0, 1, 2])]),
            new Lane("HP/MP", [new Line("A", [3.62, 4.1, 4.47])], PlotUnit.PerMp, Fit: true),
        };
        var l = LineLayout.Compute(900, 300, times, lanes, false, true, Width);
        var ticks = l.Lanes[1].YTicks.Select(t => t.Value).ToList();
        Assert.Equal([3.5, 4.0, 4.5], ticks);
    }

    [Fact]
    public void The_hover_card_is_a_table_a_column_a_lane_sorted_by_the_lane_under_the_pointer()
    {
        double[] times = [0, 1000, 2000, 3000];
        var lanes = new ILineLane[]
        {
            new Lane("Running total", [new Line("A", [0, 100, 200, 300]), new Line("B", [0, 50, 60, 70])]),
            new Lane("DPS", [new Line("A", [double.NaN, 10, 10, 10]), new Line("B", [double.NaN, 50, 60, 70])], PlotUnit.Rate),
        };
        var l = LineLayout.Compute(900, 400, times, lanes, false, true, Width);
        double x = l.Lanes[0].Plot.X + l.Lanes[0].Plot.W * 0.99;

        var overTotal = l.Hover(x, l.Lanes[0].Plot.Y + 10)!;
        Assert.Equal(["Running total", "DPS"], overTotal.Columns!);
        Assert.Equal(0, overTotal.Lane);
        Assert.Equal(["A", "B"], overTotal.Table.Select(r => r.Name));
        Assert.Equal(["300", "10.0"], overTotal.Table[0].Values);

        var overDps = l.Hover(x, l.Lanes[1].Plot.Y + 10)!;
        Assert.Equal(1, overDps.Lane);
        Assert.Equal(["B", "A"], overDps.Table.Select(r => r.Name));

        // A lane with nothing for a name at that instant prints a dash.
        var early = l.Hover(l.Lanes[0].Plot.X + 1, l.Lanes[0].Plot.Y + 10)!;
        Assert.All(early.Table, r => Assert.Equal("—", r.Values[1]));
    }

    [Fact]
    public void A_single_lane_hover_card_is_the_list_it_always_was()
    {
        double[] times = [0, 1000, 2000];
        var l = LineLayout.Compute(900, 300, times, [new Line("A", [0, 5, 9]), new Line("B", [0, 7, 8])], false, true, Width);
        var h = l.Hover(l.Plot.Right - 1, l.Plot.Y + 10)!;
        Assert.Null(h.Columns);
        Assert.Equal(["A", "B"], h.Rows.Select(r => r.Label));
    }

    [Fact]
    public void A_table_card_is_as_wide_as_its_columns()
    {
        var card = HoverCard.Table(40, [60, 50], [(30, [40, 30]), (45, [20, 25])], [], 300, compact: false);
        var wider = HoverCard.Table(40, [60, 50, 80], [(30, [40, 30, 20]), (45, [20, 25, 70])], [], 300, compact: false);
        Assert.True(wider.Width >= card.Width + 80);
        Assert.Equal(2, card.Shown);
        Assert.Equal(2, card.Rights.Count);
    }

    // ---------------------------------------------------------------- stats

    [Fact]
    public void Every_stat_key_is_its_own_and_found_again()
    {
        foreach (var healing in new[] { false, true })
        {
            var all = healing ? PlotStat.Healing : PlotStat.Damage;
            Assert.Equal(all.Count, all.Select(s => s.Key).Distinct().Count());
            foreach (var s in all) Assert.Same(s, PlotStat.Of(s.Key, healing));
        }
        Assert.Null(PlotStat.Of("dps", healing: true));
        Assert.Equal("DPS · last 30 s", Stat("dps").Title(30));
        Assert.Equal("Accuracy · to date", Stat("accuracy").Title(0));
        Assert.Equal("Total", PlotStat.Total.Short(30));
        Assert.Equal("Overcure % (estimate) · last 60 s", Stat("overcurePct", true).Title(60));
    }
}
