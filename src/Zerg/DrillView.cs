using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Zerg.Charts;
using Zerg.Core;

namespace Zerg;

/// <summary>
/// One drill-down, as Views/DrillCard draws it: the Damage section's, over
/// one action's hits, or the Healing section's, over one heal's casts. The
/// two are one card and one of these each, told apart by their words.
///
/// <para><b>The list of hits is kept</b>, not made again on every count: a
/// count that only brought new hits puts them at the top and leaves every
/// other row where it is, so a player scrolling through it in a fight is not
/// thrown back to the top, and a hit is spelled once. Each row's distance
/// from the average is brought up to date, as the average moves with every
/// hit. Anything else (another action, a filter, names hidden or shown, a
/// hit already listed that came out otherwise) makes the list again.</para>
/// </summary>
public sealed partial class DrillView : ObservableObject
{
    public DrillView(DrillWords words, PanelInfo panel, PanelInfo own, ICommand close, ICommand swap, PairPick pick,
                     ColumnSort sort)
    {
        Words = words;
        Sort = sort;
        Panel = panel;
        Own = own;
        CloseCommand = close;
        SwapCommand = swap;
        Pick = pick;
    }

    /// <summary>How this drill-down speaks: of hits or of casts.</summary>
    public DrillWords Words { get; }

    /// <summary>The table it goes with, whose panel shows it under a row
    /// while that table floats.</summary>
    public PanelInfo Panel { get; }

    /// <summary>The drill-down's own panel. While it is out the drill-down
    /// is there alone: not in the main window, not under the table's row.</summary>
    public PanelInfo Own { get; }

    /// <summary>What its own panel's bar calls it: the action it is open
    /// on, or with none picked the card's name.</summary>
    public string BarTitle => Open ? Title : Own.Title;

    public ICommand CloseCommand { get; }
    /// <summary>Makes B the action the drill-down is opened on, and A the other.</summary>
    public ICommand SwapCommand { get; }
    /// <summary>What is set beside the action: the heading's pick button.</summary>
    public PairPick Pick { get; }
    /// <summary>The list's order, as its headings set it: newest first, as it is listed, by none.</summary>
    public ColumnSort Sort { get; }
    /// <summary>The list's columns, which are chosen while the drill-down
    /// floats (its panel's Columns, its headings dragged); in the main
    /// window it stands as written.</summary>
    public TableColumns HitColumns { get; set; } = null!;
    /// <summary>How the chart cuts hits into columns: the heading's Columns
    /// button (Wide, Even, Fine), the section's own, saved.</summary>
    public PairPick? Columns { get; set; }

    /// <summary>A second action is set beside the first: the figures are
    /// both sides' in a table, the chart is the two on shared bins, and
    /// every hit carries its side's tag.</summary>
    [ObservableProperty] private bool paired;
    /// <summary>While paired: the figures, A against B.</summary>
    [ObservableProperty] private ActionSpread? spread;
    [ObservableProperty] private PairedHistogramModel? pairHistogram;
    /// <summary>While paired, each side's colour: A the character's own, B
    /// its next shade or the other character's (Shades.Beside).</summary>
    [ObservableProperty] private Brush fillA = Brushes.Gray;
    [ObservableProperty] private Brush fillB = Brushes.Gray;
    [ObservableProperty] private Brush panelFillA = Brushes.Gray;
    [ObservableProperty] private Brush panelFillB = Brushes.Gray;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarTitle))]
    private bool open;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarTitle), nameof(Heading))]
    private string title = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading))]
    private string note = "";

    /// <summary>What the docked pane's heading says after "Drill-down",
    /// on one line: the action, then whose and how much.</summary>
    public string Heading => Title + " \u00B7 " + Note;
    /// <summary>Whose it is, as a swatch before the note.</summary>
    [ObservableProperty] private Brush? swatch;
    [ObservableProperty] private IReadOnlyList<StatTile> tiles = [];
    [ObservableProperty] private HistogramModel? histogram;
    [ObservableProperty] private Color fill = Colors.Gray;
    /// <summary>The same, in a floating panel's colours.</summary>
    [ObservableProperty] private Color panelFill = Colors.Gray;
    [ObservableProperty] private string caption = "";

    /// <summary>Every hit, newest first, or as the list's headings order it.</summary>
    public ObservableCollection<HitRow> Hits { get; } = [];

    /// <summary>What the list was made for, in what order, and the hits in
    /// it, oldest first, with their rows.</summary>
    string? listedFor;
    TableOrder? listedBy;
    readonly List<(double T, double Amount, string Target, bool Crit, int Side)> listed = [];
    readonly List<HitRow> made = [];

    /// <summary>Nothing picked: the card shows its empty block (the pane stays open).</summary>
    public void Close()
    {
        Open = false;
        Unpair();
        if (Hits.Count > 0 || listedFor != null) Forget(null);
    }

    /// <summary>The list is emptied, to be made again for <paramref name="key"/>.</summary>
    void Forget(string? key)
    {
        Hits.Clear();
        listed.Clear();
        made.Clear();
        listedFor = key;
        listedBy = Sort.By;
    }

    /// <summary>
    /// One action's hits (or one heal's casts), drawn. <paramref name="key"/>
    /// says what they are of and how they are drawn: the same key from one
    /// count to the next is a list that may only have grown.
    /// </summary>
    public void Show(string key, string title, string note, Brush swatch, Distribution d,
                     IReadOnlyList<StatTile> tiles, string caption, Color fill, Color panelFill,
                     Func<string, string> nameOf)
    {
        Open = true;
        Unpair();
        Title = title;
        Note = note;
        Swatch = swatch;
        if (d.Count == 0)
        {
            Tiles = Kept(Tiles, [new StatTile(Words.Nothing, "")]);
            Histogram = null;
            Caption = "";
            Forget(key);
            return;
        }
        Tiles = Kept(Tiles, tiles);
        Histogram = HistogramModel.From(d);
        Fill = fill;
        PanelFill = panelFill;
        Caption = caption;
        DrawHits(key, [.. d.Events.Select(e => (e, -1))], [d.Avg], [], nameOf);
    }

    /// <summary>
    /// Two actions side by side: <paramref name="a"/>, the one the drill-down
    /// was opened on, and <paramref name="b"/>, set beside it. The figures and
    /// bins are <paramref name="spread"/>'s; the list is both sides' hits,
    /// newest first, each measured against its own side's average.
    /// </summary>
    /// <param name="fills">A's colour, B's, and the same two in a floating panel's colours.</param>
    public void ShowPair(string key, string title, string note, Brush swatch, Distribution a, Distribution b,
                         ActionSpread spread, (Color A, Color B, Color PanelA, Color PanelB) fills,
                         Func<string, string> nameOf)
    {
        Open = true;
        Paired = true;
        Title = title;
        Note = note;
        Swatch = swatch;
        Spread = spread;
        PairHistogram = PairedHistogramModel.From(spread, "Side A", "Side B", Words.Side);
        Brush[] sides = [MainViewModel.Solid(fills.A), MainViewModel.Solid(fills.B)];
        Brush[] panelSides = [MainViewModel.Solid(fills.PanelA), MainViewModel.Solid(fills.PanelB)];
        (FillA, FillB, PanelFillA, PanelFillB) = (sides[0], sides[1], panelSides[0], panelSides[1]);
        Caption = spread.Caption;
        Tiles = [];
        Histogram = null;

        // Both sides' hits on one clock, oldest first: A's before B's at the
        // same instant, so the order is the same from one count to the next.
        var both = a.Events.Select(e => (e, 0)).Concat(b.Events.Select(e => (e, 1)))
                    .OrderBy(x => x.e.T).ThenBy(x => x.Item2).ToList();
        DrawHits(key, both, [a.Avg, b.Avg], [sides, panelSides], nameOf);
    }

    void Unpair()
    {
        if (!Paired) return;
        Paired = false;
        Spread = null;
        PairHistogram = null;
    }

    static IReadOnlyList<StatTile> Kept(IReadOnlyList<StatTile> had, IReadOnlyList<StatTile> now) =>
        had.SequenceEqual(now) ? had : now;

    /// <param name="events">Every hit, oldest first, with whose it is: -1 over one action, else 0 or 1.</param>
    /// <param name="avgs">The average each is measured against: one, or one a side.</param>
    /// <param name="fills">A pair's tags: the sides' brushes, then the same in a panel's colours.</param>
    void DrawHits(string key, List<(CombatEvent e, int Side)> events, double[] avgs, Brush[][] fills,
                  Func<string, string> nameOf)
    {
        bool grown = key == listedFor && Equals(Sort.By, listedBy) && events.Count >= listed.Count;
        for (int i = 0; grown && i < listed.Count; i++)
            grown = listed[i] == Of(events[i].e, events[i].Side);
        if (!grown) Forget(key);

        // Each with how far it fell from its side's average, out of the
        // furthest any of that side's fell: the length of the small bar beside it.
        var furthest = new double[avgs.Length];
        for (int s = 0; s < avgs.Length; s++)
        {
            int side = avgs.Length == 1 ? -1 : s;
            furthest[s] = RowMarks.Furthest(events.Where(x => x.Side == side).Select(x => x.e.Dmg), avgs[s]);
        }
        static int At(int side) => Math.Max(0, side);
        foreach (var row in Hits) row.Measure(avgs[At(row.SideIndex)], furthest[At(row.SideIndex)]);
        for (int i = listed.Count; i < events.Count; i++)
        {
            var (e, side) = events[i];
            listed.Add(Of(e, side));
            var row = new HitRow(Format.Elapsed(e.T, tenths: true), e.Target.Length > 0 ? nameOf(e.Target) : MainViewModel.None,
                                 e.Dmg, Words.Crits && e.Crit, side,
                                 side >= 0 ? fills[0][side] : null, side >= 0 ? fills[1][side] : null);
            row.Measure(avgs[At(side)], furthest[At(side)]);
            made.Add(row);
            // Newest first.
            if (Sort.By is null) Hits.Insert(0, row);
        }
        // Ordered by a heading, the new among the rest, those that come out
        // equal newest first. Under "vs avg" with two actions side by side
        // a side's average moving moves its hits among the other's.
        if (Sort.By != null) Put(Sort.Order(Enumerable.Reverse(made), KeyOf));
    }

    /// <summary>What each heading of the list orders it by.</summary>
    static SortKey<HitRow>? KeyOf(string column) => column switch
    {
        "amount" => SortKey<HitRow>.Of(r => r.Amount),
        "vsAvg" => SortKey<HitRow>.Of(r => r.Delta),
        _ => null,
    };

    /// <summary>
    /// Makes the list <paramref name="order"/>, moving rows that are out of
    /// place and putting in new ones, so a new hit is one row put in and the
    /// rest stay where they are, as they do in the list's own order.
    /// </summary>
    void Put(List<HitRow> order)
    {
        for (int i = 0; i < order.Count; i++)
        {
            if (i < Hits.Count && ReferenceEquals(Hits[i], order[i])) continue;
            int at = -1;
            for (int j = i + 1; j < Hits.Count && at < 0; j++)
                if (ReferenceEquals(Hits[j], order[i])) at = j;
            if (at >= 0) Hits.Move(at, i);
            else Hits.Insert(i, order[i]);
        }
        while (Hits.Count > order.Count) Hits.RemoveAt(Hits.Count - 1);
    }

    static (double, double, string, bool, int) Of(CombatEvent e, int side) => (e.T, e.Dmg, e.Target, e.Crit, side);
}

/// <summary>What a drill-down calls what it lists, and the words on its card.</summary>
/// <param name="Unit">"hit", or "cast".</param>
/// <param name="Every">The list's heading: "Every hit".</param>
/// <param name="Amount">Its figure's heading: "Damage", "Healed".</param>
/// <param name="Nothing">The one figure while there is nothing to list.</param>
/// <param name="Pick">The folded heading's note: what to pick.</param>
/// <param name="Away">The folded heading's note while its table floats.</param>
/// <param name="Close">Close's name, to UI Automation.</param>
/// <param name="CloseTip">Close's tooltip.</param>
/// <param name="Chart">The chart's name, to UI Automation.</param>
/// <param name="ChartEmpty">What the chart says with nothing in it.</param>
/// <param name="Crits">A critical one is marked.</param>
/// <param name="Side">What is set beside what: "action", "heal".</param>
public sealed record DrillWords(string Unit, string Every, string Amount, string Nothing, string Pick, string Away,
                                string Close, string CloseTip, string Chart, string ChartEmpty, bool Crits, string Side)
{
    /// <summary>The pick button's first line while two are set side by side.</summary>
    public string Alone => "This " + Side + " alone";
    /// <summary>The pick button with nothing set beside the drill-down's own.</summary>
    public string Nobody => "Compare with…";
    /// <summary>The empty pane's title, and the line under it.</summary>
    public string Empty => $"No {Side} chosen";
    public string EmptyNote => $"Every {Unit}, how they spread, and how the {Side} compares with another appear here.";

    public static readonly DrillWords Damage = new(
        "hit", "Every hit", "Damage", "No hits in range", "Select an action to drill down",
        "Showing in the Actions panel", "Close drill-down", "Put the action away. The pane stays open",
        "Damage distribution chart", "", Crits: true, Side: "action");

    public static readonly DrillWords Healing = new(
        "cast", "Every cast", "Healed", "No casts in range", "Select a heal to drill down",
        "Showing in the Heals panel", "Close heal drill-down", "Put the heal away. The pane stays open",
        "Healing distribution chart", "No casts recorded", Crits: false, Side: "heal");
}
