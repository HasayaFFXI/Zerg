using System.Windows.Media;
using Zerg.Charts;
using Zerg.Core;
using Zerg.Core.Charts;

namespace Zerg;

// What the Timelines plot: any stat, a lane each, on the one clock
// (RULES.md, "Plotting a stat over the Timeline"). Each Timeline's choice is
// a TimelinePlot, changed from its Plot button; its lanes are made here on
// each count from the rows the Timeline is drawn from, so the filters cut
// every lane as they cut the running total, and a range picked on any lane
// is the section's range.
public partial class MainViewModel
{
    /// <summary>What the Damage section's Timeline plots.</summary>
    public TimelinePlot DamagePlot { get; private set; } = null!;
    /// <summary>What the Healing section's Timeline plots.</summary>
    public TimelinePlot HealPlot { get; private set; } = null!;

    void MakePlots()
    {
        DamagePlot = new TimelinePlot("line", healing: false, settings);
        HealPlot = new TimelinePlot("hline", healing: true, settings);
        DamagePlot.Changed += Recount;
        HealPlot.Changed += Recount;
    }

    /// <summary>One line of a lane before it is coloured: whose (by real
    /// name; null for the party or a group), what it is called, its values.</summary>
    sealed record Plotted(string? Real, string Name, double[] Values, bool Group = false, bool Party = false);

    /// <summary>
    /// A stat's lines on <paramref name="grid"/>: the party's alone, a line
    /// per name in <paramref name="names"/> (those with nothing to plot have
    /// none), and those in <paramref name="small"/> as one line that stands
    /// for them. Largest last, so the leading line is drawn on top. A rate
    /// to date is measured from <paramref name="zero"/> (<see cref="Plot.Line"/>).
    /// </summary>
    List<Plotted> PlotLines(PlotStat stat, Dictionary<string, Tally> tallies, TimeGrid grid, int window,
                            IReadOnlyList<string> names, IReadOnlyCollection<string>? small, bool party,
                            double? zero = null)
    {
        var lines = new List<Plotted>();
        double[] Values(Tally t) => Plot.Line(stat, t, grid, window, zero);
        if (party)
        {
            lines.Add(new Plotted(null, "Party", Values(Tally.Sum(tallies.Values, grid.Bins)), Party: true));
            return lines;
        }
        var parts = new List<Tally>();
        foreach (var name in names)
        {
            if (!tallies.TryGetValue(name, out var t)) continue;
            if (small != null && small.Contains(name)) { parts.Add(t); continue; }
            lines.Add(new Plotted(name, NameOf(name), Values(t)));
        }
        // Anyone the rows name who is not in the list (healed, not healing).
        foreach (var (name, t) in tallies)
            if (!names.Contains(name) && (small == null || !small.Contains(name)))
                lines.Add(new Plotted(name, NameOf(name), Values(t)));
        if (parts.Count > 0)
            lines.Add(new Plotted(null, SmallLines.Name(small!.Count), Values(Tally.Sum(parts, grid.Bins)), Group: true));
        lines.RemoveAll(l => LineLayout.LastIndex(l.Values) < 0);
        return lines.OrderBy(l => LineLayout.LastValue(l.Values)).ToList();
    }

    /// <summary>
    /// A Timeline's model: a lane per stat of <paramref name="stats"/>, each
    /// line in its character's colour (<paramref name="colour"/>), the
    /// party's deaths on their own lines in every lane and the kills on the
    /// time axis.
    /// </summary>
    LineModel PlotModel(IReadOnlyList<PlotStat> stats, Func<PlotStat, List<Plotted>> lines, TimeGrid grid, int window,
                        Func<string, Color> colour, Snapshot c, bool running)
    {
        var lanes = stats.Select(stat => new LineLane(
            stat.Title(window),
            lines(stat).Select(l => new LineSeries(l.Name, l.Values, l.Real is { } real ? colour(real) : default, l.Group)
            {
                Key = l.Real,
                Party = l.Party,
            }).ToList(),
            stat.Unit, Fit: stat.Form == PlotForm.Ratio, Dots: stat.Form == PlotForm.Each, Steps: stat.Steps(window))).ToList();
        var deaths = c.TimelineKills.Deaths.Count == 0 ? null
            : c.TimelineKills.Deaths.Select(d => new LineDeath(NameOf(d.Name), d.At, d.Next, null) { Key = d.Name }).ToList();
        return new LineModel(grid.Times, lanes[0].Series, grid.Live, Running: grid.Live && running,
                             Deaths: deaths, Kills: ChartKills(c.TimelineKilled))
        {
            Lanes = lanes,
        };
    }

    /// <summary>The lines of one stat, worked out once a count however many
    /// of the Timeline's models (docked, floating) plot it.</summary>
    static Func<PlotStat, List<Plotted>> Once(Func<PlotStat, List<Plotted>> make)
    {
        var made = new Dictionary<string, List<Plotted>>();
        return stat => made.TryGetValue(stat.Key, out var l) ? l : made[stat.Key] = make(stat);
    }

    /// <summary>The Damage section's Timeline: its lanes, docked and floating,
    /// each only while it can be seen.</summary>
    void DrawDamagePlot(Snapshot c, TimeGrid grid, IReadOnlyList<string> names, IReadOnlyCollection<string>? small,
                        bool docked, bool floating)
    {
        var plot = DamagePlot;
        bool party = plot.Lines == TimelinePlot.ByParty;
        int window = plot.Window;
        var kills = c.TimelineKilled.Select(f => f.At).ToList();
        var lines = Once(stat => stat.PartyOnly
            ? [new Plotted(null, stat.Name, Plot.Line(stat, Plot.Kills(kills, grid), grid, window), Party: true)]
            : PlotLines(stat, Plot.Damage(stat, c.Timeline, grid), grid, window, names, party ? null : small, party,
                        c.RateZero));
        bool running = Shown.Session.Running;
        if (docked) Line = PlotModel(plot.Stats, lines, grid, window, ColorOf, c, running);
        if (floating) PanelLine = PlotModel(plot.Floating!.Stats, lines, grid, window, PanelColorOf, c, running);
    }

    /// <summary>The Healing section's Timeline: per healer, per person
    /// healed, or the party's; docked and floating, each only while it can be seen.</summary>
    void DrawHealPlot(Snapshot c, IReadOnlyList<HealEvent> heals, TimeGrid grid, IReadOnlyList<string> healers,
                      bool docked, bool floating)
    {
        var plot = HealPlot;
        bool party = plot.Lines == TimelinePlot.ByParty, byTarget = plot.Lines == TimelinePlot.ByTarget;
        int window = plot.Window;
        // Per person healed: everyone healed, largest first.
        IReadOnlyList<string> names = byTarget
            ? heals.GroupBy(h => h.Target).OrderByDescending(g => g.Sum(h => double.IsNaN(h.Hp) ? 0 : h.Hp)).Select(g => g.Key).ToList()
            : healers;
        var lines = Once(stat => PlotLines(stat, Plot.Healing(stat, heals, grid, byTarget, c.Overcure), grid, window,
                                           names, null, party));
        bool running = Shown.Session.Running;
        if (docked) HealLine = PlotModel(plot.Stats, lines, grid, window, ColorOf, c, running);
        if (floating) PanelHealLine = PlotModel(plot.Floating!.Stats, lines, grid, window, PanelColorOf, c, running);
    }
}
