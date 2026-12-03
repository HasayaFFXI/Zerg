using System.Windows.Media;
using Zerg.Core;
using Zerg.Core.Charts;

namespace Zerg.Charts;

// What the charts are given. They only draw: values, names and colours come
// in, and nothing here knows about sessions, rosters or files.

/// <summary>
/// One line of a cumulative chart: a running total per grid time, in the
/// caller's colour. A value that is not finite means "no data here" and lifts
/// the pen. A <paramref name="Group"/> line stands for several characters at
/// once ("3 others"): it is drawn dashed in a neutral ink and its colour is
/// not used.
/// </summary>
public sealed record LineSeries(string Name, double[] Values, Color Color, bool Group = false) : ILineSeries
{
    /// <summary>Whose line it is, by real name, whatever <see cref="Name"/>
    /// draws: a death is marked on the line of the same key in every lane.
    /// Null for a line that stands for several, or a run.</summary>
    public string? Key { get; init; }

    /// <summary>The party's line: drawn in the figures' ink, which is nobody's colour.</summary>
    public bool Party { get; init; }
}

/// <summary>
/// One lane of a Timeline (<see cref="ILineLane"/>): a stat's lines, in the
/// characters' own colours, against a value axis of its own.
/// <paramref name="Steps"/>: each line holds its value until the next sample
/// and rises (or falls) there, for a figure that moves only when an event
/// comes (<see cref="PlotStat.Steps"/>); otherwise a line runs straight
/// from one sample to the next.
/// </summary>
public sealed record LineLane(string Title, IReadOnlyList<LineSeries> Series, PlotUnit Unit = PlotUnit.Amount,
                              bool Fit = false, bool Dots = false, bool Steps = false) : ILineLane
{
    IReadOnlyList<ILineSeries> ILineLane.Series => Series;
}

/// <summary>
/// The lines of a cumulative chart on their shared time grid (milliseconds on
/// the session clock), drawn in the order given, so the last is on top. When
/// <paramref name="Live"/>, the last grid time is the live edge, not an event,
/// and the chart may move it (<see cref="LineChart.Edge"/>). When
/// <paramref name="Running"/>, the session is counting, and the chart rules
/// its right-hand edge in the colour that says so; a held session's chart
/// can be live (its edge is the held clock) and is not running.
/// <paramref name="Deaths"/> and <paramref name="Kills"/> are marked where
/// they fell: a death on its character's line and on the time axis, a kill
/// on the time axis.
/// </summary>
public sealed record LineModel(double[] Times, IReadOnlyList<LineSeries> Series, bool Live = false, bool Running = false,
                               IReadOnlyList<LineDeath>? Deaths = null, IReadOnlyList<LineKill>? Kills = null)
{
    /// <summary>A Timeline of several stats: its lanes, top first, each on
    /// <see cref="Times"/>. Null: one untitled lane of <see cref="Series"/>
    /// (Compare's runs).</summary>
    public IReadOnlyList<LineLane>? Lanes { get; init; }

    /// <summary>The lanes as drawn.</summary>
    public IReadOnlyList<LineLane> AllLanes => Lanes ?? [new LineLane("", Series)];
}

/// <summary>One of the party who died, as a cumulative chart marks it: an X
/// on their line (<paramref name="Series"/>; null for a character with no
/// line of their own, who has the axis's tick alone), and their line dashed
/// and dimmed from <paramref name="At"/> to <paramref name="Next"/>, when they
/// next acted (null: they have not, and the dash runs to the edge).</summary>
public sealed record LineDeath(string Name, double At, double? Next, int? Series)
{
    /// <summary>Whose death, by real name: marked on the line of that
    /// <see cref="LineSeries.Key"/> in each lane. Null: on line
    /// <see cref="Series"/> of the first lane alone.</summary>
    public string? Key { get; init; }

    /// <summary>The party's line: drawn in the figures' ink, which is nobody's colour.</summary>
    public bool Party { get; init; }
}

/// <summary>A monster killed, as a cumulative chart marks it: a faint tick
/// on the time axis at the killing blow.</summary>
public sealed record LineKill(string Named, double At, double? Length);

/// <summary>One segment of a share bar (<see cref="ShareBar"/>): how much,
/// and the colour it is drawn in. The brush is frozen.</summary>
public sealed record ShareSlice(double Amount, Brush Fill);

/// <summary>
/// A histogram: its bins, the mean to mark, and how many values there are;
/// and, to mark where most of them fell, the quartiles the band runs
/// between and the median (each null for no mark).
/// </summary>
public sealed record HistogramModel(IReadOnlyList<Bin> Bins, double Avg, int Count,
                                    double? Q1 = null, double? Q3 = null, double? Median = null)
{
    public static HistogramModel From(Distribution d) => d.Count > 0
        ? new(d.Bins, d.Avg, d.Count, d.Q1, d.Q3, d.Median)
        : new(d.Bins, d.Avg, d.Count);
}

/// <summary>
/// A histogram of two runs on the bins they share: for each run the mean to
/// mark (null with no hit to average) and how many hits its columns are
/// shares of, and what one of them is called ("hit", "cast"). The runs'
/// colours are the theme's, not the caller's; two actions of one session
/// (the live drill-down) are given theirs by the chart's FillA and FillB.
/// </summary>
/// <param name="NameA">What a screen reader calls side A: "Run A", "Side A".</param>
/// <param name="Side">What a side is, for the chart with nothing in it: "run", "action".</param>
public sealed record PairedHistogramModel(IReadOnlyList<PairBin> Bins, double? AvgA, double? AvgB, int CountA, int CountB,
                                          string Unit = "hit", string NameA = "Run A", string NameB = "Run B",
                                          string Side = "run")
{
    public static PairedHistogramModel From(ActionSpread s) => new(s.Bins, s.AvgA, s.AvgB, s.HitsA, s.HitsB, s.Unit);

    public static PairedHistogramModel From(ActionSpread s, string nameA, string nameB, string side) =>
        new(s.Bins, s.AvgA, s.AvgB, s.HitsA, s.HitsB, s.Unit, nameA, nameB, side);
}
