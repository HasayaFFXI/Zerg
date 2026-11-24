using Zerg.Core.Charts;

namespace Zerg.Core;

/// <summary>How a stat runs over the clock on a Timeline lane.</summary>
public enum PlotForm
{
    /// <summary>A running total: everything up to that time.</summary>
    Total,
    /// <summary>An amount per second (or minute): to date, or over a trailing window.</summary>
    Rate,
    /// <summary>One count over another: to date, or over a trailing window.</summary>
    Ratio,
    /// <summary>A dot per event, at what it was: no line.</summary>
    Each,
    /// <summary>A running count, drawn as steps.</summary>
    Count,
}

/// <summary>What a lane's figures are: how its axis and its hover print them.</summary>
public enum PlotUnit
{
    /// <summary>Damage or HP: 12,345; the axis 12K.</summary>
    Amount,
    /// <summary>An amount a second (or a minute): 312.4.</summary>
    Rate,
    /// <summary>A share, 0 to 1: 94.1%.</summary>
    Percent,
    /// <summary>HP per MP: 3.42.</summary>
    PerMp,
    /// <summary>A count: 14.</summary>
    Count,
}

/// <summary>
/// One stat a Timeline lane can plot (RULES.md, "Plotting a stat over the
/// Timeline"): its key (saved), its name in the Plot menu and over the lane,
/// the group it is listed under, how it runs over time and in what unit.
/// </summary>
/// <param name="Words">The unit as the Plot menu prints it beside the name.</param>
/// <param name="Least">The fewest events a ratio is drawn from: under it
/// the line is lifted, so a window between pulls says nothing instead of
/// 0% or 100%.</param>
/// <param name="PerMinute">A rate per minute instead of per second.</param>
/// <param name="Estimate">Worked out from bases learned over the whole
/// session (Overcure), so a live line can shift as a whole: its name says so.</param>
/// <param name="PartyOnly">The party's alone, whatever the lines are (kills).</param>
public sealed record PlotStat(string Key, string Name, string Group, PlotForm Form, PlotUnit Unit, string Words,
                              int Least = 1, bool PerMinute = false, bool Estimate = false, bool PartyOnly = false)
{
    /// <summary>A rate or a ratio is read to date or over a trailing window.</summary>
    public bool Windowed => Form is PlotForm.Rate or PlotForm.Ratio;

    /// <summary>The lane's title: "DPS · last 30 s", "Running total",
    /// "Overcure % (estimate) · to date". <paramref name="window"/> in
    /// seconds, 0 for to date.</summary>
    public string Title(int window) =>
        Name + (Estimate ? " (estimate)" : "") + (!Windowed ? "" : window > 0 ? " · last " + window + " s" : " · to date");

    /// <summary>The lane's title in fewer words, for a button: "DPS · 30 s", "Total".</summary>
    public string Short(int window) =>
        (Key is "total" or "healTotal" ? "Total" : Name) + (!Windowed ? "" : window > 0 ? " · " + window + " s" : " · to date");

    public static readonly PlotStat Total = new("total", "Running total", "Totals", PlotForm.Total, PlotUnit.Amount, "damage");
    public static readonly PlotStat HealTotal = new("healTotal", "Running total", "Totals", PlotForm.Total, PlotUnit.Amount, "HP");

    /// <summary>What the Damage section's Timeline can plot, in the Plot menu's order.</summary>
    public static readonly IReadOnlyList<PlotStat> Damage =
    [
        Total,
        new("wsDamage", "Weaponskill damage", "Totals", PlotForm.Total, PlotUnit.Amount, "damage"),
        new("scDamage", "Skillchain damage", "Totals", PlotForm.Total, PlotUnit.Amount, "damage"),
        new("burstDamage", "Magic burst damage", "Totals", PlotForm.Total, PlotUnit.Amount, "damage"),
        new("petDamage", "Pet damage", "Totals", PlotForm.Total, PlotUnit.Amount, "damage"),
        new("dps", "DPS", "Rates", PlotForm.Rate, PlotUnit.Rate, "dmg/s"),
        new("accuracy", "Accuracy", "Ratios", PlotForm.Ratio, PlotUnit.Percent, "%", Least: 8),
        new("crit", "Crit %", "Ratios", PlotForm.Ratio, PlotUnit.Percent, "%", Least: 8),
        new("rangedAccuracy", "Ranged accuracy", "Ratios", PlotForm.Ratio, PlotUnit.Percent, "%", Least: 4),
        new("rangedCrit", "Ranged crit %", "Ratios", PlotForm.Ratio, PlotUnit.Percent, "%", Least: 4),
        new("wsAccuracy", "WS accuracy", "Ratios", PlotForm.Ratio, PlotUnit.Percent, "%", Least: 2),
        new("wsAvg", "WS average", "Ratios", PlotForm.Ratio, PlotUnit.Amount, "damage"),
        new("eachWs", "Weaponskills", "Each one", PlotForm.Each, PlotUnit.Amount, "damage"),
        new("kills", "Kills", "Counts", PlotForm.Count, PlotUnit.Count, "count", PartyOnly: true),
    ];

    /// <summary>What the Healing section's Timeline can plot.</summary>
    public static readonly IReadOnlyList<PlotStat> Healing =
    [
        HealTotal,
        new("mp", "MP spent", "Totals", PlotForm.Total, PlotUnit.Amount, "MP"),
        new("overcure", "Overcure", "Totals", PlotForm.Total, PlotUnit.Amount, "HP", Estimate: true),
        new("petHealing", "Pet healing", "Totals", PlotForm.Total, PlotUnit.Amount, "HP"),
        new("hps", "HPS", "Rates", PlotForm.Rate, PlotUnit.Rate, "HP/s"),
        new("casts", "Casts a minute", "Rates", PlotForm.Rate, PlotUnit.Rate, "per min", PerMinute: true),
        new("avgCast", "Average a cast", "Ratios", PlotForm.Ratio, PlotUnit.Amount, "HP"),
        new("perMp", "HP/MP", "Ratios", PlotForm.Ratio, PlotUnit.PerMp, "HP/MP"),
        new("overcurePct", "Overcure %", "Ratios", PlotForm.Ratio, PlotUnit.Percent, "%", Least: 3, Estimate: true),
        new("eachCure", "Heals", "Each one", PlotForm.Each, PlotUnit.Amount, "HP"),
    ];

    /// <summary>The stat a key names in a section's list, or null for one it has not got.</summary>
    public static PlotStat? Of(string? key, bool healing) =>
        (healing ? Healing : Damage).FirstOrDefault(s => s.Key == key);

    /// <summary>The trailing windows a rate or a ratio is read over, in
    /// seconds; 0 is to date.</summary>
    public static readonly IReadOnlyList<int> Windows = [0, 10, 30, 60];
}

/// <summary>
/// One shared time grid every line of a Timeline is drawn on, so one
/// crosshair reads them all at one instant: bins of <see cref="Step"/>
/// milliseconds from <see cref="T0"/>, and, while the session is live, one
/// more sample at the live edge (<see cref="T1"/>) that holds nothing of
/// its own (<see cref="Counting.Cumulative"/>).
/// </summary>
public sealed class TimeGrid
{
    /// <summary>One time per sample: the bins' starts, then the live edge.</summary>
    public double[] Times { get; init; } = [];
    public double Step { get; init; }
    public double T0 { get; init; }
    public double T1 { get; init; }
    /// <summary>How many bins; one fewer than <see cref="Times"/> while live.</summary>
    public int Bins { get; init; }
    /// <summary>The last sample is the live edge, not a bin.</summary>
    public bool Live { get; init; }
    /// <summary>The newest event, whatever the edge says.</summary>
    public double TEvent { get; init; }

    public int Count => Times.Length;

    /// <summary>The bin a time falls in, clamped to the grid.</summary>
    public int Bin(double t) => (int)Math.Max(0, Math.Min(Bins - 1, Math.Floor((t - T0) / Step)));

    /// <summary>
    /// How far on the clock sample <paramref name="j"/> has counted: a bin's
    /// end (its events run up to it), the session's end for the last, the
    /// edge for the live sample. A rate to date at the last sample is so the
    /// table's: everything over the whole clock.
    /// </summary>
    public double Reach(int j) => j >= Bins ? T1 : Math.Min(Times[j] + Step, T1);

    /// <summary>
    /// The grid over events at <paramref name="times"/>; null with none.
    /// <paramref name="from"/> pins the left edge (the session's zero),
    /// <paramref name="now"/> is the live edge, and at most
    /// <paramref name="maxPoints"/> bins of at least a second each; with
    /// <paramref name="zoom"/>, the range the chart is zoomed into, as many
    /// as give its view that many (<see cref="Zoom.Points"/>).
    /// </summary>
    public static TimeGrid? Of(IEnumerable<double> times, double? from = null, double? now = null, int maxPoints = 400,
                               ClockRange? zoom = null)
    {
        if (maxPoints <= 0) maxPoints = 400;
        double t0 = double.PositiveInfinity, t1 = double.NegativeInfinity;
        foreach (var t in times)
        {
            if (t < t0) t0 = t;
            if (t > t1) t1 = t;
        }
        if (double.IsPositiveInfinity(t0)) return null;
        if (from is double f && f < t0) t0 = f;
        var tEvent = t1;
        bool live = now is double n0 && n0 > t1;
        if (live) t1 = now!.Value;
        if (t1 <= t0) t1 = t0 + 1000;
        maxPoints = Zoom.Points(t1 - t0, zoom, maxPoints);

        var step = Math.Max(1000, Math.Ceiling((t1 - t0) / maxPoints / 1000) * 1000);
        int nb = (int)Math.Floor((t1 - t0) / step) + 1;
        // The live sample always gets its slot, even when the last bin lands on
        // now: an animating caller needs it to exist before it can move it.
        int count = nb + (live ? 1 : 0);
        var grid = new double[count];
        for (int i = 0; i < nb; i++) grid[i] = t0 + i * step;
        if (live) grid[nb] = t1;
        return new TimeGrid { Times = grid, Step = step, T0 = t0, T1 = t1, Bins = nb, Live = live, TEvent = tEvent };
    }
}

/// <summary>
/// One line's events counted into a grid's bins, before they are made a
/// line (<see cref="Plot.Line"/>): what is added up (<see cref="Num"/>),
/// what it is over (<see cref="Den"/>, for a ratio or an average), and how
/// many events (<see cref="N"/>, which a ratio needs enough of). Tallies add,
/// so the party's line and an "others" line are sums of characters'.
/// </summary>
public sealed class Tally
{
    public double[] Num { get; }
    public double[] Den { get; }
    public double[] N { get; }

    public Tally(int bins)
    {
        Num = new double[bins];
        Den = new double[bins];
        N = new double[bins];
    }

    public int Bins => Num.Length;

    internal void Add(int bin, double num, double den = 0, double n = 1)
    {
        Num[bin] += num;
        Den[bin] += den;
        N[bin] += n;
    }

    /// <summary>Several tallies as one: the party's, or a group's.</summary>
    public static Tally Sum(IEnumerable<Tally> parts, int bins)
    {
        var sum = new Tally(bins);
        foreach (var p in parts)
            for (int i = 0; i < bins; i++)
            {
                sum.Num[i] += p.Num[i];
                sum.Den[i] += p.Den[i];
                sum.N[i] += p.N[i];
            }
        return sum;
    }
}

/// <summary>
/// Any stat over the Timeline's clock (RULES.md, "Plotting a stat over the
/// Timeline"). The rows are what the Timeline is drawn from: counted,
/// credited, on the session clock, whatever is isolated already cut. Each
/// stat is counted by the rule its column is counted by, so a line read to
/// date ends on its column's figure.
/// </summary>
public static class Plot
{
    /// <summary>A rate to date is not drawn over the first this many
    /// milliseconds (or the first half of a shorter session): one early hit
    /// over a second of clock is no rate anyone fought at.</summary>
    public const double SettleMs = 10_000;

    /// <summary>
    /// Damage rows → a tally per character (by credited name), for one stat.
    /// Totals and rates add the rows as the running total does (a use that
    /// reached three targets adds what it dealt each); ratios and each-one
    /// dots fold uses first (<see cref="Counting.Collapse"/>), as the table's
    /// split columns do.
    /// </summary>
    public static Dictionary<string, Tally> Damage(PlotStat stat, IReadOnlyList<CombatEvent> rows, TimeGrid grid)
    {
        var by = new Dictionary<string, Tally>(StringComparer.Ordinal);
        Tally Of(string name) => by.TryGetValue(name, out var t) ? t : by[name] = new Tally(grid.Bins);

        if (stat.Form is PlotForm.Total or PlotForm.Rate)
        {
            foreach (var e in rows)
            {
                if (!e.Hit || e.Dmg == 0 || double.IsNaN(e.Dmg)) continue;
                bool counts = stat.Key switch
                {
                    "wsDamage" => e.Kind == "ws" && !e.IsPets,
                    "scDamage" => e.Kind == "skillchain",
                    "burstDamage" => e.Burst,
                    "petDamage" => e.IsPets,
                    _ => true,
                };
                if (counts) Of(e.Actor).Add(grid.Bin(e.T), e.Dmg);
            }
            return by;
        }

        foreach (var u in Counting.Collapse(rows))
        {
            if (u.IsPets) continue;   // every ratio here is the character's own
            var o = Counting.Connects(u);
            int bin = grid.Bin(u.T);
            switch (stat.Key)
            {
                case "accuracy" when u.Kind == "melee" && o is bool a:
                    Of(u.Actor).Add(bin, a ? 1 : 0, 1);
                    break;
                case "crit" when u.Kind == "melee" && u.Hit:
                    Of(u.Actor).Add(bin, u.Crit ? 1 : 0, 1);
                    break;
                case "rangedAccuracy" when u.Kind == "ranged" && o is bool r:
                    Of(u.Actor).Add(bin, r ? 1 : 0, 1);
                    break;
                case "rangedCrit" when u.Kind == "ranged" && u.Hit:
                    Of(u.Actor).Add(bin, u.Crit ? 1 : 0, 1);
                    break;
                case "wsAccuracy" when u.Kind == "ws":
                    Of(u.Actor).Add(bin, o == true ? 1 : 0, 1);
                    break;
                case "wsAvg" or "eachWs" when u.Kind == "ws" && o == true:
                    Of(u.Actor).Add(bin, u.Dmg, 1);
                    break;
            }
        }
        return by;
    }

    /// <summary>The party's kills, at each killing blow.</summary>
    public static Tally Kills(IEnumerable<double> at, TimeGrid grid)
    {
        var t = new Tally(grid.Bins);
        foreach (var k in at)
            if (k >= grid.T0 && k <= grid.T1) t.Add(grid.Bin(k), 1);
        return t;
    }

    /// <summary>
    /// Heals → a tally per caster, or per person healed with
    /// <paramref name="byTarget"/>, for one stat, by the Healing tables'
    /// rules: a cast once per line however many it reached; a cast's MP once
    /// a caster's, shared evenly among everyone it reached on a person's;
    /// HP/MP over the heals that cost MP; overcure against the session's
    /// bases (<paramref name="overcure"/>).
    /// </summary>
    public static Dictionary<string, Tally> Healing(PlotStat stat, IReadOnlyList<HealEvent> heals, TimeGrid grid,
                                                    bool byTarget, Overcure? overcure = null)
    {
        var by = new Dictionary<string, Tally>(StringComparer.Ordinal);
        Tally Of(string name) => by.TryGetValue(name, out var t) ? t : by[name] = new Tally(grid.Bins);

        // How many people each cast reached, for a person's share of its MP.
        var reached = new Dictionary<double, HashSet<string>>();
        if (byTarget && stat.Key is "mp" or "perMp")
            foreach (var h in heals)
                if (h.Use is double u)
                {
                    if (!reached.TryGetValue(u, out var set)) reached[u] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.Add(h.Target);
                }
        var casts = new HashSet<(string, double)>();

        foreach (var h in heals)
        {
            var key = byTarget ? h.Target : h.Actor;
            var v = double.IsNaN(h.Hp) ? 0 : h.Hp;
            int bin = grid.Bin(h.T);
            // A new cast on this line: the first result of its use here.
            bool cast = h.Use is not double use || casts.Add((key, use));
            switch (stat.Key)
            {
                case "healTotal" or "hps":
                    if (v > 0) Of(key).Add(bin, v);
                    break;
                case "petHealing":
                    if (h.IsPets && v > 0) Of(key).Add(bin, v);
                    break;
                case "casts":
                    if (cast) Of(key).Add(bin, 1);
                    break;
                case "avgCast":
                    Of(key).Add(bin, v, cast ? 1 : 0, cast ? 1 : 0);
                    break;
                case "mp" or "perMp":
                    if (ManaCost.Of(h) is not double cost) break;
                    double part = !byTarget ? (cast ? cost : 0)
                        : h.Use is double uu && reached.TryGetValue(uu, out var who) ? cost / who.Count : cost;
                    if (stat.Key == "mp") { if (part > 0) Of(key).Add(bin, part); }
                    else Of(key).Add(bin, v, part, cast ? 1 : 0);
                    break;
                case "overcure":
                    if (overcure?.Of(h) is double oc && oc > 0) Of(key).Add(bin, oc);
                    break;
                case "overcurePct":
                    // Overcure out of what the measured heals would have healed whole.
                    if (overcure?.Of(h) is double o) Of(key).Add(bin, o, o + v);
                    break;
                case "eachCure":
                    Of(key).Add(bin, v, 1);
                    break;
            }
        }
        return by;
    }

    /// <summary>
    /// A tally made a line, one value per grid sample (a value that is not
    /// finite lifts the pen). <paramref name="window"/> is in seconds, 0 for
    /// to date; a window shorter than a grid step is a step.
    /// </summary>
    public static double[] Line(PlotStat stat, Tally tally, TimeGrid grid, int window)
    {
        int count = grid.Count, bins = grid.Bins;
        var values = new double[count];
        // Prefix sums over the bins: [k] is everything before bin k.
        var num = new double[bins + 1];
        var den = new double[bins + 1];
        var n = new double[bins + 1];
        for (int k = 0; k < bins; k++)
        {
            num[k + 1] = num[k] + tally.Num[k];
            den[k + 1] = den[k] + tally.Den[k];
            n[k + 1] = n[k] + tally.N[k];
        }

        double settle = Math.Min(SettleMs, (grid.T1 - grid.T0) / 2);
        double span = Math.Max(window * 1000.0, grid.Step);
        // The window's first bin only moves on as the samples do, so it is
        // carried from one sample to the next (a zoomed grid has thousands).
        int first = 0;
        for (int j = 0; j < count; j++)
        {
            // The bins sample j has counted: through its own, or all of
            // them at the live edge, which holds nothing of its own.
            int last = Math.Min(j, bins - 1);
            double reach = grid.Reach(j);
            if (window > 0 && stat.Windowed)
                while (first < last && grid.Times[first] < reach - span - 1e-6) first++;
            double sum = num[last + 1] - num[first], over = den[last + 1] - den[first], events = n[last + 1] - n[first];

            values[j] = stat.Form switch
            {
                PlotForm.Total or PlotForm.Count => num[last + 1],
                PlotForm.Rate => Rate(sum, reach - grid.Times[first], window == 0 && reach - grid.T0 < settle) *
                                 (stat.PerMinute ? 60 : 1),
                PlotForm.Ratio => events >= stat.Least && over > 0 ? sum / over : double.NaN,
                // A dot per bin with something in it, at its average; none at the live edge.
                _ => j < bins && tally.Den[j] > 0 ? tally.Num[j] / tally.Den[j] : double.NaN,
            };
        }
        return values;

        static double Rate(double sum, double ms, bool unsettled) => unsettled || ms <= 0 ? double.NaN : sum / (ms / 1000);
    }
}
