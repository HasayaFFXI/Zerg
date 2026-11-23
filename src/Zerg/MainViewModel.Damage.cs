using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Charts;
using Zerg.Core;
using Zerg.Core.Charts;

namespace Zerg;

// The Damage section: five tiles and six cards, each drawn from one count.
public sealed partial class MainViewModel
{
    const char KeyGap = (char)1;

    // ----------------------------------------------------------------- tiles

    [ObservableProperty] private string totalText = "0";
    [ObservableProperty] private string totalNote = "";
    /// <summary>What the total is a total of: "Total damage", or with
    /// targets isolated "Damage to Kirin", "Damage to 3 targets"; with
    /// damage types, "Melee damage"; with both, "Melee damage to Kirin".</summary>
    [ObservableProperty] private string totalLabel = Targets.Heading([]);
    /// <summary>With anything isolated, every one of them by name, for the
    /// pointer: the label cuts a long name and counts several.</summary>
    [ObservableProperty] private string? totalTip;
    /// <summary>With anything isolated, what leads the note under the total:
    /// how much of all the damage this is ("48.1% of 227,587 · ").</summary>
    string totalShare = "";
    /// <summary>With targets isolated, why the party's DPS is a dash.</summary>
    [ObservableProperty] private string? dpsTip;
    [ObservableProperty] private string clockText = "00:00";
    [ObservableProperty] private string clockTenths = ".0";
    [ObservableProperty] private string clockNote = None;
    /// <summary>The word in the tag beside the clock, which also colours the
    /// clock: the session's state, or Saved over a parse in the View section.</summary>
    [ObservableProperty] private SessionTag tag;
    [ObservableProperty] private string dpsText = "0.0";
    [ObservableProperty] private string dpsNote = None;
    [ObservableProperty] private string topName = None;
    [ObservableProperty] private string topNote = None;
    [ObservableProperty] private string? topTip;
    [ObservableProperty] private Brush topSwatch = Brushes.Transparent;
    [ObservableProperty] private bool hasTop;
    [ObservableProperty] private string bigText = "0";
    [ObservableProperty] private string bigNote = None;
    /// <summary>The kills of what is isolated, and the party's deaths: the
    /// figure in both sections' bands, "14 / 3".</summary>
    [ObservableProperty] private string killsText = "0";
    [ObservableProperty] private string deathsText = "0";
    [ObservableProperty] private bool hasDeaths;
    /// <summary>Under it, kills an hour, written on the beat as a rate is;
    /// with one fight isolated, how long it took.</summary>
    [ObservableProperty] private string killsNote = None;
    [ObservableProperty] private string? killsTip;
    /// <summary>With one fight isolated, its kill time; the beat leaves the note alone then.</summary>
    string? killedIn;

    // The marks beside three of the figures. Drawn from a count, as the
    // figures' notes are, and never on the draw beat: between two events
    // they stand still, while the rate beside one of them falls.

    /// <summary>There is something for the marks to draw: the clock has
    /// started and damage has been dealt.</summary>
    [ObservableProperty] private bool hasMarks;
    /// <summary>Beside the total: the party's damage in each stretch of the session.</summary>
    [ObservableProperty] private IReadOnlyList<double> totalMark = [];
    /// <summary>How long a stretch is: "per 20 s", longer in a long session.</summary>
    [ObservableProperty] private string totalMarkCaption = BandMarks.Caption(BandMarks.ShortestBucket);
    /// <summary>Beside Party DPS: the party's DPS as it stood at the end of each stretch.</summary>
    [ObservableProperty] private IReadOnlyList<double> dpsMark = [];
    /// <summary>Beside Top DPS: every character's share, largest first, in their colour.</summary>
    [ObservableProperty] private IReadOnlyList<ShareSlice> topMark = [];

    /// <summary>
    /// What a mark is given: the list it already has when the new one says
    /// the same, so a count that changed nothing in it (a toggle, a section
    /// switched) does not redraw it.
    /// </summary>
    static IReadOnlyList<T> Kept<T>(IReadOnlyList<T> had, IReadOnlyList<T>? now) =>
        now is null ? (had.Count == 0 ? had : []) : had.SequenceEqual(now) ? had : now;

    /// <summary>
    /// The Target and Type buttons' lists, with them the By target and By
    /// damage type tables (each filter draws its own, from the same count:
    /// PickFilter.Draw), and what isolating changes in the band of
    /// figures: the total's label and what it is a share of, and, with a
    /// target isolated, the reason the rate beside it is a dash.
    /// </summary>
    void DrawTargets(Snapshot c)
    {
        TargetFilter.Draw(c.Targets, c.AllTargets, NameOf, c.TargetFigures, c.Kills);
        TypeFilter.Draw(c.Types, c.AllTypes, n => n);
        bool isolated = c.Scope.Count > 0,
             any = isolated || c.IsolatedTypes.Count > 0 || c.IsolatedCharacters.Count > 0;
        var by = c.IsolatedCharacters.Select(NameOf).ToList();
        TotalLabel = DamageTypes.Heading(c.IsolatedTypes, c.Scope, c.Tag, by);
        TotalTip = DamageTypes.Told(c.IsolatedTypes, c.Scope.Select(n => NameOf(n) + c.Tag(n)).ToList(), by);
        totalShare = any && c.Whole > 0
            ? Format.Num(c.Totals.Total / c.Whole * 100, 1) + "% of " + Format.Int(c.Whole) + Dot
            : "";
        DpsTip = isolated ? Targets.NoRate("session’s") : null;
    }

    void DrawTiles(Snapshot c)
    {
        var agg = c.Totals;
        int n = agg.Actors.Count;
        bool isolated = c.Scope.Count > 0;
        TotalText = Format.Int(agg.Total);
        DpsNote = isolated ? "no rate for a target" : n > 0 ? n + " dealt damage" : None;

        // Nothing before the clock starts. The rows are the ones the
        // cumulative chart is drawn from, so the bars add up to its lines.
        var pulse = Shown.Session.StartedAt != null ? BandMarks.Pulse(c.Events, c.Elapsed, c.DamageRange?.From ?? 0) : null;
        HasMarks = pulse != null;
        TotalMark = Kept(TotalMark, pulse?.Bars);
        if (pulse != null) TotalMarkCaption = BandMarks.Caption(pulse.Bucket);
        // No running rate either while a target is isolated: the mark goes.
        DpsMark = Kept(DpsMark, isolated ? null : pulse?.Running);
        TopMark = Kept(TopMark, pulse is null ? null
            : agg.Actors.Where(a => a.Total > 0).Select(a => new ShareSlice(a.Total, SwatchOf(a.Name))).ToList());

        // The count lists characters largest first, so the leader is the first.
        // The dot is the hue that character has on every chart.
        HasTop = n > 0;
        (TopSwatch, TopName, TopTip, TopNote) = n > 0
            ? Leader(agg.Actors[0].Name, agg.Actors[0].Share, agg.Total, "damage")
            : NoLeader;

        var best = c.Best;
        BigText = best != null ? Format.Int(best.Max) : "0";
        BigNote = best != null ? NameOf(best.Who) + Dot + best.What : None;
        DrawKills(c);
    }

    /// <summary>The Kills / Deaths figure: the kills of what is isolated,
    /// the deaths of the characters who count. Its note is the beat's.</summary>
    void DrawKills(Snapshot c)
    {
        // Over the range of the section on screen: each has its own.
        var (killed, deaths) = IsHealing ? (c.HealKilled, c.HealKills.Deaths) : (c.Killed, c.Kills.Deaths);
        KillsText = Format.Int(killed.Count);
        DeathsText = Format.Int(deaths.Count);
        HasDeaths = deaths.Count > 0;
        killedIn = c.IsolatedFight is { } f && c.Isolated.Count == 0
            ? f.Length is double l ? "killed in " + Format.Elapsed(l, tenths: true) : None
            : null;
        KillsTip = c.Scope.Count > 0
            ? "Kills of " + string.Join(", ", c.Scope.Select(n => n + c.Tag(n))) + ", and the party's deaths"
            : "Monsters the party killed, and the party's deaths";
    }

    /// <summary>Kills an hour of the session clock, as the beat writes it.</summary>
    string KillRate(double seconds) =>
        killedIn ?? (snapshot?.KillRate(seconds) is double r ? Format.Num(r, 1) + " kills per hour" : None);

    /// <summary>
    /// The figure for whoever leads a section: their swatch, their name, a
    /// tooltip with their jobs in full, and the note under it ("SAM/WAR ·
    /// 31.2% of 153,687 damage"). The job is not beside a name that is the
    /// job: it would read "SAM/WAR · SAM/WAR".
    /// </summary>
    (Brush Swatch, string Name, string? Tip, string Note) Leader(string name, double share, double total, string what)
    {
        var job = JobBadge(name);
        return (SwatchOf(name), NameOf(name),
                Roster.JobTitle(name) is { Length: > 0 } title ? title : NameOf(name),
                (job.Length > 0 ? job + Dot : "") + Format.Num(share * 100, 1) + "% of " + Format.Int(total) + " " + what);
    }

    static readonly (Brush Swatch, string Name, string? Tip, string Note) NoLeader = (Brushes.Transparent, None, null, None);

    /// <summary>What the pointer resting on a character's row is told: who,
    /// their jobs in full, and the one figure the table has no column for.</summary>
    string RowTip(string name, string? figure)
    {
        var full = Aliased(name) ? "" : Roster.JobTitle(name);
        return NameOf(name) + (full.Length > 0 ? Dot + full : "") + (figure != null ? Dot + figure : "");
    }

    // ----------------------------------------------------- cumulative damage

    [ObservableProperty] private LineModel? line;
    /// <summary>The same lines in a floating panel's colours. The very same
    /// model while the theme is dark, which is when the two agree.</summary>
    [ObservableProperty] private LineModel? panelLine;
    /// <summary>The session clock, for the chart's live edge.</summary>
    [ObservableProperty] private double edge = double.NaN;
    /// <summary>What an empty chart says: why there is nothing to draw.</summary>
    [ObservableProperty] private string emptyText = "";

    /// <summary>Who the line that stands for several is made of just now, as
    /// their names are drawn; null while there is no such line. The chart
    /// names the line "3 others" and cannot say who: the switch's tooltip
    /// does (<see cref="GroupTip"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupTip))]
    private string? groupMembers;

    /// <summary>One line as it is drawn, with the real name it is keyed by
    /// (null for the line that stands for several).</summary>
    sealed record Drawn(string? Real, LineSeries Series);

    void DrawLine(Snapshot c)
    {
        // Everyone of the whole session, whatever range is picked.
        var agg = DamageRange != null ? Counting.Aggregate(c.Timeline) : c.Totals;
        EmptyText = SessionText.Empty(Shown.Session, Viewing);

        // One line per character, and none for anyone at zero: a resisted
        // debuff makes an actor, not a line along the floor.
        var names = agg.Actors.Where(a => a.Total > 0).Select(a => a.Name).ToList();

        // The left edge is the session's zero and the right edge its clock,
        // running or held, so the axis covers the span DPS is divided by.
        // The whole session, whatever range is picked: the range is drawn
        // over it, and can be picked again from it.
        double? now = Shown.Session.StartedAt != null ? c.Clock : null;
        var cum = Counting.Cumulative(c.Timeline, names, 0, now);

        var lines = cum.Series.Select(s => new Drawn(s.Name, new LineSeries(NameOf(s.Name), s.Values, ColorOf(s.Name)))).ToList();
        string? members = null;
        if (GroupSmallLines && SmallLines.Pick(agg, Roster.Owner) is { Count: > 0 } small)
        {
            var parts = lines.Where(l => small.Contains(l.Real!)).ToList();
            var sum = new double[cum.Times.Length];
            foreach (var p in parts)
                for (int i = 0; i < sum.Length; i++) sum[i] += p.Series.Values[i];
            lines.RemoveAll(parts.Contains);
            lines.Add(new Drawn(null, new LineSeries(SmallLines.Name(parts.Count), sum, default, Group: true)));
            // Largest first, as the table lists them.
            members = string.Join(", ", parts.OrderByDescending(p => p.Series.Values.Length > 0 ? p.Series.Values[^1] : 0)
                                             .Select(p => p.Series.Name));
        }
        GroupMembers = members;
        // Largest total last, so the leading line is drawn on top of the pack.
        lines = lines.OrderBy(l => l.Series.Values.Length > 0 ? l.Series.Values[^1] : 0).ToList();
        // Counting, and the edge is the clock: the chart rules its edge to
        // say so. Every change of the session's state is followed by a count.
        Line = new LineModel(cum.Times, lines.Select(l => l.Series).ToList(), cum.Live == true,
                             Running: cum.Live == true && Shown.Session.Running,
                             Deaths: ChartDeaths(c, lines.Select(l => l.Real).ToList()), Kills: ChartKills(c.TimelineKilled));
        PanelLine = AppTheme.IsDark ? Line : Line with
        {
            Series = lines.Select(l => l.Real != null ? l.Series with { Color = PanelColorOf(l.Real) } : l.Series).ToList(),
        };
    }

    /// <summary>The party's deaths as a cumulative chart marks them, each on
    /// its character's line among <paramref name="drawn"/> (by real name, in
    /// the order drawn), or on the axis alone for one with no line.</summary>
    IReadOnlyList<LineDeath>? ChartDeaths(Snapshot c, List<string?> drawn) =>
        c.TimelineKills.Deaths.Count == 0 ? null
        : c.TimelineKills.Deaths.Select(d => new LineDeath(NameOf(d.Name), d.At, d.Next,
                                                    drawn.IndexOf(d.Name) is int i and >= 0 ? i : null)).ToList();

    /// <summary>The kills a cumulative chart ticks: those of what is isolated.</summary>
    static IReadOnlyList<LineKill>? ChartKills(IReadOnlyList<Fight> killed) =>
        killed.Count == 0 ? null : killed.Select(f => new LineKill(f.Named, f.At, f.Length)).ToList();

    // --------------------------------------------------- damage by character

    public ObservableCollection<ActorRow> Actors { get; } = [];
    [ObservableProperty] private bool hasActors;
    /// <summary>The line that closes the table: the party as a whole.</summary>
    public PartyRow Party { get; } = new();
    /// <summary>
    /// The Job column is dropped while names are hidden, not printed twice or
    /// blanked: every character but the owner already has their job where
    /// their name was, and a dash there would say "job unknown".
    /// </summary>
    [ObservableProperty] private bool showJob = true;

    /// <summary>The card as it floats: one short row per character.</summary>
    public ObservableCollection<StripRow> Strip { get; } = [];

    /// <summary>The Character button's menu: everyone who dealt damage, each
    /// with their share of everyone's, of what the target and type filters
    /// leave. And the Healing section's Caster, Target and Spell menus, each
    /// of what the other two leave.</summary>
    void DrawCharacters(Snapshot c)
    {
        var dealt = c.Characters.Where(a => a.Total > 0).Select(a => new TargetTotal(a.Name, a.Total)).ToList();
        CharacterFilter.DrawMenu(dealt, dealt.Sum(t => t.Total));
        var healed = c.Healers.Where(a => a.Total > 0).Select(a => new TargetTotal(a.Name, a.Total)).ToList();
        HealerFilter.DrawMenu(healed, healed.Sum(t => t.Total));
        HealTargetFilter.DrawMenu(c.HealTargets, c.AllHealTargets);
        SpellFilter.DrawMenu(c.HealSpells, c.AllSpells);
    }

    void DrawBars(Snapshot c)
    {
        // Every character, whoever is isolated: one isolated or not is
        // listed with their own figures, as a target is in By target, so
        // the next one is picked from the same place. Nobody at zero,
        // though. A character reaches the count by acting, not by dealing
        // damage (a bard whose only song was resisted is there with 0), and
        // a row of zeroes and dashes is nothing but height; the actions
        // table still shows what they did. One isolated stays, as a picked
        // target does: a filter that could not be seen could not be taken
        // off. Largest first, or as the headings order it; the strip the same.
        var picked = CharacterFilter.Picked;
        var listed = c.Characters.Where(a => a.Total > 0 || picked.Contains(a.Name)).ToList();
        foreach (var n in picked)
            if (!listed.Any(a => a.Name == n)) listed.Add(new ActorTotals { Name = n });
        var actors = BarsSort.Order(listed, column => BarKey(c, column));

        // The row is the bar: each is shaded to its damage out of the
        // leader's, not out of the party's. With ten to eighteen characters
        // nobody is over a fifth of the party, and bars to that scale would
        // all end inside the first two columns; the Damage % beside it
        // carries the share of the whole.
        double top = RowMarks.Largest(actors.Select(a => a.Total));

        ShowJob = !HideNames;
        HasActors = actors.Count > 0;
        DescribeOverview();
        DrawCharacterRows(c, actors, top);

        // The Party line, under the columns it sums. The split columns are
        // the party's own (Aggregate.Party): everyone's swings together,
        // the characters at zero included, not an average of the rows. Of
        // the characters who count: with some isolated, theirs, and its
        // Damage % theirs out of everyone's. The number under Job is how
        // many rows above it count. Its DPS is the party's, written by the
        // draw beat with every row's.
        var party = c.Totals.Party;
        double everyone = c.Characters.Sum(a => a.Total);
        Party.Count = Format.Int(actors.Count(a => !CharacterFilter.Marks(a.Name, "").Dimmed));
        Party.Damage = Format.Int(c.Totals.Total);
        Party.Share = everyone > 0 ? Percent(c.Totals.Total / everyone) : None;
        Party.Accuracy = Percent(party.AutoAcc);
        Party.Crit = Percent(party.AutoCrit);
        Party.RangedAccuracy = Percent(party.RangedAcc);
        Party.RangedCrit = Percent(party.RangedCrit);
        Party.WsDamage = Whole(party.WsTotal);
        Party.WsAvg = Whole(party.WsAvg);
        Party.WsShare = Percent(party.WsShare);
        Party.WsAccuracy = Percent(party.WsAcc);
        Party.ScDamage = Whole(party.ScTotal);
        Party.ScShare = Percent(party.ScShare);
        Party.PetDamage = Whole(party.PetTotal);
        Party.PetAccuracy = Percent(party.PetAcc);
        Party.Deaths = Died(c.Kills.Deaths.Count);

        // Floating, the card is a strip: the row shaded to the share as in
        // the table, at the strength a panel allows the colour, and whichever
        // of the table's columns the panel shows (Tables.Strip). Of those
        // only DPS moves with the clock, and the draw beat writes it once a
        // second (StripRates), not at the draw frequency: the panel's halo
        // lies over the strip and is worked out again whenever anything
        // under it is drawn.
        Rows.Sync(Strip, actors, a => a.Name, a => new StripRow(a.Name), (row, a) =>
        {
            row.Name = NameOf(a.Name);
            row.Job = JobBadge(a.Name);
            row.Fill = PanelShadeOf(a.Name);
            row.Edge = Solid(PanelColorOf(a.Name));
            row.Fraction = RowMarks.Fraction(a.Total, top);
            row.Total = a.Total;
            row.Damage = Format.Int(a.Total);
            row.Share = Format.Num(a.Share * 100, 1) + "%";
            row.Dps = Rate(a.Total, c.Elapsed / 1000);
            row.Accuracy = Percent(a.AutoAcc);
            row.Crit = Percent(a.AutoCrit);
            row.Delay = Seconds(a.Delay);
            row.RangedAccuracy = Percent(a.RangedAcc);
            row.RangedCrit = Percent(a.RangedCrit);
            row.WsDamage = Whole(a.WsTotal);
            row.WsAvg = Whole(a.WsAvg);
            row.WsShare = Percent(a.WsShare);
            row.WsAccuracy = Percent(a.WsAcc);
            row.ScDamage = Whole(a.ScTotal);
            row.ScShare = Percent(a.ScShare);
            row.PetDamage = Whole(a.PetTotal);
            row.PetAccuracy = Percent(a.PetAcc);
            row.Deaths = Died(c.DiedOf(a.Name));
            row.IsOwner = a.Name == Roster.Owner;
            row.Dimmed = CharacterFilter.Marks(a.Name, "").Dimmed;
            row.Tip = RowTip(a.Name, Format.Int(a.Avg) + " avg per action");
        });

        if (OverviewByTarget) DrawTargetRows(c);
    }

    /// <summary>A character's split columns, as their row prints them.</summary>
    static SplitFigures Figures(ActorTotals a) =>
        new(a.AutoAcc, a.AutoCrit, a.RangedAcc, a.RangedCrit, a.WsTotal, a.WsAvg, a.WsShare, a.WsAcc,
            a.ScTotal, a.ScShare, a.PetTotal, a.PetAcc);

    /// <summary>The split columns of a row of the Overview table: a character's, or a target's.</summary>
    static void Split(ActorRow row, SplitFigures f)
    {
        row.AccuracyRate = f.AutoAcc;
        row.RangedAccuracyRate = f.RangedAcc;
        row.WsAccuracyRate = f.WsAcc;
        row.PetAccuracyRate = f.PetAcc;
        row.Accuracy = Percent(f.AutoAcc);
        row.Crit = Percent(f.AutoCrit);
        row.RangedAccuracy = Percent(f.RangedAcc);
        row.RangedCrit = Percent(f.RangedCrit);
        row.WsDamage = Whole(f.WsTotal);
        row.WsAvg = Whole(f.WsAvg);
        row.WsShare = Percent(f.WsShare);
        row.WsAccuracy = Percent(f.WsAcc);
        row.ScDamage = Whole(f.ScTotal);
        row.ScShare = Percent(f.ScShare);
        row.PetDamage = Whole(f.PetTotal);
        row.PetAccuracy = Percent(f.PetAcc);
    }

    // ------------------------------------------------- overview, by character

    /// <summary>The characters whose targets show under their heading, by
    /// real name. Every character starts folded. Not saved: the names are a
    /// session's.</summary>
    readonly HashSet<string> openCharacters = new(StringComparer.Ordinal);

    /// <summary>A character's heading was pressed: their targets shown or
    /// put away. Nothing is counted again: the last count, with more or
    /// fewer of its lines.</summary>
    void FoldCharacter(string key)
    {
        if (!openCharacters.Remove(key)) openCharacters.Add(key);
        if (snapshot is { } c) DrawBars(c);
    }

    /// <summary>One target under a character's heading: their figures at it.</summary>
    readonly record struct AtTarget(string Target, ActorTotals Actor);

    /// <summary>
    /// The targets a character dealt damage to, as the rows under their
    /// heading list them: their figures at each, which are what their row
    /// reads with that target alone isolated (<see cref="TargetGroups"/>).
    /// Every target, isolated or not, as By target lists them; one isolated
    /// that they acted at and dealt nothing stays, to be let go.
    /// </summary>
    List<AtTarget> TargetsOf(Snapshot c, string who)
    {
        var targets = TargetFilter.Picked;
        var list = new List<AtTarget>();
        foreach (var g in c.TargetGroups)
            if (g.Characters.FirstOrDefault(a => a.Name == who) is { } a && (a.Total > 0 || targets.Contains(g.Name)))
                list.Add(new AtTarget(g.Name, a));
        return list;
    }

    /// <summary>The characters who dealt a target damage, as the rows
    /// under its heading list them; one isolated who acted at it and dealt
    /// nothing stays.</summary>
    List<ActorTotals> CharactersAt(Snapshot c, string target)
    {
        var characters = CharacterFilter.Picked;
        return c.TargetGroups.FirstOrDefault(g => g.Name == target) is { } g
            ? g.Characters.Where(a => a.Total > 0 || characters.Contains(a.Name)).ToList()
            : [];
    }

    /// <summary>
    /// The By character tab: each character's heading, pressed to show or
    /// put away their targets, and under it while it is open each target
    /// they dealt damage to. A target's row is their damage to it; its
    /// Damage % is its share of theirs, so the rows under a heading add to
    /// 100%, and it is shaded in their colour to its damage out of their
    /// largest target's. No DPS or deaths there, as in By target. The
    /// heading's figures are as they always were.
    /// </summary>
    void DrawCharacterRows(Snapshot c, List<ActorTotals> actors, double top)
    {
        var lines = new List<(string Key, ActorTotals Actor, AtTarget? At, double Top, double Whole)>();
        foreach (var a in actors)
        {
            lines.Add((a.Name, a, null, top, 0));
            if (!openCharacters.Contains(a.Name)) continue;
            var under = TargetsOf(c, a.Name);
            double most = RowMarks.Largest(under.Select(t => t.Actor.Total));
            double whole = under.Sum(t => t.Actor.Total);
            foreach (var t in BarsSort.Order(under, column => AtTargetKey(c, column)))
                lines.Add((a.Name + PickFilter.Rest + t.Target, a, t, most, whole));
        }

        var chars = CharacterFilter.Picked;
        var targets = TargetFilter.Picked;
        Rows.Sync(Actors, lines, l => l.Key,
            l => l.At is { } at
                ? new ActorRow(l.Key, _ => TickCharacterAt(l.Actor.Name, at.Target), _ => TickCharacterAt(l.Actor.Name, at.Target))
                  { Nested = true, IsTarget = true }
                : new ActorRow(l.Key, FoldCharacter, TickCharacter),
            (row, l) =>
            {
                var a = l.Actor;
                row.Shade = ShadeOf(a.Name);
                row.ShowJob = ShowJob;
                if (l.At is { } at)
                {
                    var t = at.Actor;
                    bool counts = OverviewTicks.Counts(chars, targets, a.Name, at.Target);
                    var killed = c.Kills.KillsOf(at.Target) is int n and > 0 ? " (" + Format.Int(n) + ")" : "";
                    row.Total = t.Total;
                    row.Fraction = RowMarks.Fraction(t.Total, l.Top);
                    row.Show(counts);
                    row.Dimmed = OverviewOn && !counts;
                    row.Name = NameOf(at.Target);
                    row.Tag = killed;
                    row.TickName = (counts ? "Let go of " : "Isolate ") + NameOf(a.Name) + " at " + NameOf(at.Target);
                    row.Tip = NameOf(a.Name) + " at " + NameOf(at.Target) + killed + "\n" + Format.Int(t.Avg) +
                              " avg per action";
                    row.Job = "";
                    row.Damage = Format.Int(t.Total);
                    row.Share = l.Whole > 0 ? Percent(t.Total / l.Whole) : None;
                    row.Dps = None;
                    Split(row, Figures(t));
                    row.Delay = Seconds(t.Delay);
                    row.Deaths = None;
                    return;
                }
                var tick = CharacterTick(c, a.Name);
                row.Total = a.Total;
                row.Fraction = RowMarks.Fraction(a.Total, l.Top);
                row.Open = openCharacters.Contains(a.Name);
                row.Show(TickOf(tick));
                row.Dimmed = OverviewOn && tick == TickState.None;
                row.IsOwner = a.Name == Roster.Owner;
                row.TickName = (tick == TickState.All ? "Let go of " : "Isolate ") + NameOf(a.Name);
                row.Tip = RowTip(a.Name, Format.Int(a.Avg) + " avg per action") + "\n" +
                          (row.Open ? "Select to put away their targets" : "Select to show their targets");
                row.Name = NameOf(a.Name);
                row.Swatch = SwatchOf(a.Name);
                row.Job = Roster.JobLabel(a.Name) is { Length: > 0 } job ? job : None;
                row.JobTip = Roster.JobTitle(a.Name);
                row.Damage = Format.Int(a.Total);
                row.Share = Percent(a.Share);
                row.Dps = Rate(a.Total, c.Elapsed / 1000);
                Split(row, Figures(a));
                row.Delay = Seconds(a.Delay);
                row.Deaths = Died(c.DiedOf(a.Name));
            });
    }

    /// <summary>What a heading's box reads: ticked, part ticked, empty.</summary>
    static bool? TickOf(TickState tick) => tick switch { TickState.All => true, TickState.Some => null, _ => false };

    /// <summary>What each column orders a character's targets by: their
    /// figures at each. Job, DPS and Deaths have none to give.</summary>
    SortKey<AtTarget>? AtTargetKey(Snapshot c, string column)
    {
        if (column == "name") return SortKey<AtTarget>.Of(t => NameOf(t.Target));
        if (column is "job" or "dps" or "deaths" || BarKey(c, column) is not { } key) return null;
        return key.Figure is { } f ? SortKey<AtTarget>.Of(t => f(t.Actor)) : SortKey<AtTarget>.Of(t => key.Words!(t.Actor));
    }

    // ------------------------------------------------- overview, the boxes

    /// <summary>Something the Overview's boxes set is isolated: a character or a target.</summary>
    [ObservableProperty] private bool overviewOn;
    /// <summary>What the Overview pane says after its title: what is
    /// isolated, or what the tab is and how it is used.</summary>
    [ObservableProperty] private string overviewNote = "";

    void DescribeOverview()
    {
        var chars = CharacterFilter.Picked;
        var targets = TargetFilter.Picked;
        OverviewOn = chars.Count > 0 || targets.Count > 0;
        string Who() => chars.Count == 0 ? "everyone" : chars.Count == 1 ? NameOf(chars.First()) : chars.Count + " characters";
        string At() => targets.Count == 1 ? NameOf(targets.First()) : targets.Count + " targets";
        OverviewNote = OverviewOn
            ? "Isolated: " + Who() + (targets.Count > 0 ? " at " + At() : "")
            : OverviewByTarget
                ? "Party damage by target · select one for its characters, tick to isolate"
                : "Total dealt this session · select a character for their targets, tick to isolate";
    }

    /// <summary>The Overview's Clear: every character and every target count again.</summary>
    [RelayCommand]
    void ClearOverview() => SetPairs([], []);

    /// <summary>
    /// What the boxes set: the characters isolated and the targets isolated,
    /// both at once, then one count. The two filters are the Character and
    /// Target buttons' own, as they always were.
    /// </summary>
    void SetPairs(IEnumerable<string> characters, IEnumerable<string> targets)
    {
        CharacterFilter.Set(characters);
        TargetFilter.Set(targets);
        Log.Write("characters " + (CharacterFilter.IsOn ? string.Join(", ", CharacterFilter.Picked) : "all") +
                  "; targets " + (TargetFilter.IsOn ? TargetFilter.Names : "all"));
        Recount();
    }

    /// <summary>A character's heading box, By character: of their targets listed under them.</summary>
    TickState CharacterTick(Snapshot c, string who) =>
        OverviewTicks.Heading(CharacterFilter.Picked, TargetFilter.Picked, who,
                              () => TargetsOf(c, who).Select(t => t.Target).ToList());

    /// <summary>A target's heading box, By target: of its characters listed under it.</summary>
    TickState TargetTick(Snapshot c, string target) =>
        OverviewTicks.Heading(TargetFilter.Picked, CharacterFilter.Picked, target,
                              () => CharactersAt(c, target).Select(a => a.Name).ToList());

    void TickCharacter(string who)
    {
        if (snapshot is not { } c) return;
        var (chars, targets) = OverviewTicks.PressHeading(CharacterFilter.Picked, TargetFilter.Picked, who,
                                                          CharacterTick(c, who));
        SetPairs(chars, targets);
    }

    void TickCharacterAt(string who, string target)
    {
        if (snapshot is not { } c) return;
        var (chars, targets) = OverviewTicks.PressPair(CharacterFilter.Picked, TargetFilter.Picked, who, target,
            TargetsOf(c, who).Select(t => t.Target), CharactersAt(c, target).Select(a => a.Name));
        SetPairs(chars, targets);
    }

    void TickTarget(string target)
    {
        if (snapshot is not { } c) return;
        var (targets, chars) = OverviewTicks.PressHeading(TargetFilter.Picked, CharacterFilter.Picked, target,
                                                          TargetTick(c, target));
        SetPairs(chars, targets);
    }

    void TickTargetBy(string target, string who)
    {
        if (snapshot is not { } c) return;
        var (targets, chars) = OverviewTicks.PressPair(TargetFilter.Picked, CharacterFilter.Picked, target, who,
            CharactersAt(c, target).Select(a => a.Name), TargetsOf(c, who).Select(t => t.Target));
        SetPairs(chars, targets);
    }

    // ------------------------------------------------- overview, by target

    /// <summary>The Overview pane's By target tab: each target's heading,
    /// and while it is open the characters under it.</summary>
    public ObservableCollection<ActorRow> TargetRows { get; } = [];
    [ObservableProperty] private bool hasTargetRows;
    /// <summary>The targets whose characters show under their heading, by
    /// name. Every target starts folded: a session meets dozens of names, and
    /// their headings alone are the list to read first. Not saved: the names
    /// are a session's.</summary>
    readonly HashSet<string> openTargets = new(StringComparer.Ordinal);

    void FoldTarget(string name)
    {
        if (!openTargets.Remove(name)) openTargets.Add(name);
        // Nothing is counted again: the last count, with more or fewer of its lines.
        if (snapshot is { } c) DrawTargetRows(c);
    }

    /// <summary>
    /// The damage by target, as the per-character table: each target a
    /// heading with the party's figures against it, pressed to show or put
    /// away the characters under it, and under it every character who dealt
    /// it damage. Every target, isolated or not, of what the character and
    /// type filters leave, as By target lists them; one isolated that
    /// nothing reached stays, to be let go. A target's Damage % is its
    /// share of what every target took; a character's is their share of
    /// what this target took, and their row is shaded to their damage out
    /// of its leader's. No DPS: damage to one target over the session clock
    /// is no rate anybody dealt (Snapshot.Rate). No deaths: a death is not
    /// at a target.
    /// </summary>
    void DrawTargetRows(Snapshot c)
    {
        var targets = TargetFilter.Picked;
        var characters = CharacterFilter.Picked;
        // Largest first, as By target lists them, unless a heading orders them.
        var groups = c.TargetGroups.Where(g => g.Total > 0 || targets.Contains(g.Name))
            .OrderByDescending(g => g.Total).ToList();
        foreach (var n in targets)
            if (!groups.Any(g => g.Name == n)) groups.Add(new TargetGroup(n, 0, default, []));
        groups = BarsSort.Order(groups, TargetKey);

        var lines = new List<(string Key, TargetGroup Group, ActorTotals? Actor, double Top)>();
        foreach (var g in groups)
        {
            lines.Add(("t" + PickFilter.Rest + g.Name, g, null, 0));
            if (!openTargets.Contains(g.Name)) continue;
            var listed = CharactersAt(c, g.Name);
            double top = RowMarks.Largest(listed.Select(a => a.Total));
            foreach (var a in BarsSort.Order(listed, column => NestedKey(c, column)))
                lines.Add(("c" + PickFilter.Rest + g.Name + PickFilter.Rest + a.Name, g, a, top));
        }

        double all = c.AllTargets;
        HasTargetRows = lines.Count > 0;
        Rows.Sync(TargetRows, lines, l => l.Key,
            l => l.Actor is { } who
                ? new ActorRow(l.Key, _ => TickTargetBy(l.Group.Name, who.Name), _ => TickTargetBy(l.Group.Name, who.Name))
                  { Nested = true }
                : new ActorRow(l.Key, _ => FoldTarget(l.Group.Name), _ => TickTarget(l.Group.Name)) { IsTarget = true },
            (row, l) =>
            {
                var g = l.Group;
                row.ShowJob = ShowJob;
                row.Dps = None;
                row.Deaths = None;
                if (l.Actor is not { } a)
                {
                    var tick = TargetTick(c, g.Name);
                    var killed = c.Kills.KillsOf(g.Name) is int n and > 0 ? "(" + Format.Int(n) + ")" : "";
                    row.Name = NameOf(g.Name);
                    row.Tag = killed.Length > 0 ? " " + killed : "";
                    row.Open = openTargets.Contains(g.Name);
                    row.Show(TickOf(tick));
                    row.Dimmed = OverviewOn && tick == TickState.None;
                    row.TickName = (tick == TickState.All ? "Let go of " : "Isolate ") + NameOf(g.Name);
                    row.Tip = NameOf(g.Name) + (killed.Length > 0 ? " " + killed : "") + "\n" +
                              (row.Open ? "Select to put away its characters" : "Select to show its characters");
                    row.Damage = Format.Int(g.Total);
                    row.Share = all > 0 ? Percent(g.Total / all) : None;
                    Split(row, g.Party);
                    // As on the Party line: one average over everyone's weapons describes nobody.
                    row.Delay = None;
                    return;
                }
                bool counts = OverviewTicks.Counts(targets, characters, g.Name, a.Name);
                row.Total = a.Total;
                row.Shade = ShadeOf(a.Name);
                row.Fraction = RowMarks.Fraction(a.Total, l.Top);
                row.IsOwner = a.Name == Roster.Owner;
                row.Show(counts);
                row.Dimmed = OverviewOn && !counts;
                row.TickName = (counts ? "Let go of " : "Isolate ") + NameOf(a.Name) + " at " + NameOf(g.Name);
                row.Tip = RowTip(a.Name, Format.Int(a.Avg) + " avg per action at " + NameOf(g.Name));
                row.Name = NameOf(a.Name);
                row.Swatch = SwatchOf(a.Name);
                row.Job = Roster.JobLabel(a.Name) is { Length: > 0 } job ? job : None;
                row.JobTip = Roster.JobTitle(a.Name);
                row.Damage = Format.Int(a.Total);
                row.Share = Percent(a.Share);
                Split(row, Figures(a));
                row.Delay = Seconds(a.Delay);
            });
    }

    /// <summary>What each column orders the targets by: their figures, as
    /// their headings print them. Job, DPS and Deaths have none to give.</summary>
    SortKey<TargetGroup>? TargetKey(string column) => column switch
    {
        "name" => SortKey<TargetGroup>.Of(g => NameOf(g.Name)),
        "damage" or "share" => SortKey<TargetGroup>.Of(g => g.Total),
        "accuracy" => SortKey<TargetGroup>.Of(g => g.Party.AutoAcc),
        "crit" => SortKey<TargetGroup>.Of(g => g.Party.AutoCrit),
        "rangedAccuracy" => SortKey<TargetGroup>.Of(g => g.Party.RangedAcc),
        "rangedCrit" => SortKey<TargetGroup>.Of(g => g.Party.RangedCrit),
        "wsDamage" => SortKey<TargetGroup>.Of(g => g.Party.WsTotal),
        "wsAvg" => SortKey<TargetGroup>.Of(g => g.Party.WsAvg),
        "wsShare" => SortKey<TargetGroup>.Of(g => g.Party.WsShare),
        "wsAccuracy" => SortKey<TargetGroup>.Of(g => g.Party.WsAcc),
        "scDamage" => SortKey<TargetGroup>.Of(g => g.Party.ScTotal),
        "scShare" => SortKey<TargetGroup>.Of(g => g.Party.ScShare),
        "petDamage" => SortKey<TargetGroup>.Of(g => g.Party.PetTotal),
        "petAccuracy" => SortKey<TargetGroup>.Of(g => g.Party.PetAcc),
        _ => null,
    };

    /// <summary>The characters under a target: as the per-character table
    /// orders them, but by nothing for DPS and Deaths, which they print as dashes.</summary>
    SortKey<ActorTotals>? NestedKey(Snapshot c, string column) =>
        column is "dps" or "deaths" ? null : BarKey(c, column);

    /// <summary>
    /// What each column of the Overview table is ordered by:
    /// what it prints, a dash being nothing. Damage % and DPS are the damage
    /// over one whole and one clock, so they go as Damage does; while a
    /// target is isolated every DPS is a dash, and the order is the table's own.
    /// </summary>
    SortKey<ActorTotals>? BarKey(Snapshot c, string column) => column switch
    {
        "name" => SortKey<ActorTotals>.Of(a => NameOf(a.Name)),
        "job" => SortKey<ActorTotals>.Of(a => Roster.JobLabel(a.Name)),
        "damage" or "share" => SortKey<ActorTotals>.Of(a => a.Total),
        "dps" => SortKey<ActorTotals>.Of(a => c.Rate(a.Total, 1)),
        "accuracy" => SortKey<ActorTotals>.Of(a => a.AutoAcc),
        "crit" => SortKey<ActorTotals>.Of(a => a.AutoCrit),
        "delay" => SortKey<ActorTotals>.Of(a => a.Delay),
        "rangedAccuracy" => SortKey<ActorTotals>.Of(a => a.RangedAcc),
        "rangedCrit" => SortKey<ActorTotals>.Of(a => a.RangedCrit),
        "wsDamage" => SortKey<ActorTotals>.Of(a => a.WsTotal),
        "wsAvg" => SortKey<ActorTotals>.Of(a => a.WsAvg),
        "wsShare" => SortKey<ActorTotals>.Of(a => a.WsShare),
        "wsAccuracy" => SortKey<ActorTotals>.Of(a => a.WsAcc),
        "scDamage" => SortKey<ActorTotals>.Of(a => a.ScTotal),
        "scShare" => SortKey<ActorTotals>.Of(a => a.ScShare),
        "petDamage" => SortKey<ActorTotals>.Of(a => a.PetTotal),
        "petAccuracy" => SortKey<ActorTotals>.Of(a => a.PetAcc),
        "deaths" => SortKey<ActorTotals>.Of(a => c.DiedOf(a.Name) is int n and > 0 ? (double?)n : null),
        _ => null,
    };

    /// <summary>What each column of a character's actions is ordered by. A
    /// use that never missed has a dash for Miss, and goes after those that did.</summary>
    static SortKey<ActionTotals>? ActionKey(string column) => column switch
    {
        "name" => SortKey<ActionTotals>.Of(x => x.Name),
        "hits" => SortKey<ActionTotals>.Of(x => x.Hits),
        "misses" => SortKey<ActionTotals>.Of(x => x.Misses != 0 ? (double?)x.Misses : null),
        "accuracy" => SortKey<ActionTotals>.Of(x => Tried(x)),
        "total" or "share" => SortKey<ActionTotals>.Of(x => x.Total),
        "avg" => SortKey<ActionTotals>.Of(x => x.Avg),
        "min" => SortKey<ActionTotals>.Of(x => x.Min),
        "max" => SortKey<ActionTotals>.Of(x => x.Max),
        _ => null,
    };

    // A figure with nothing to measure is a dash, never zero: a mage with no
    // weaponskills has no weaponskill accuracy, and 0% would say every one missed.
    static string Percent(double? x) => x is double v ? Format.Num(v * 100, 1) + "%" : None;
    static string Whole(double? x) => x is double v ? Format.Int(v) : None;
    /// <summary>Milliseconds as seconds to the millisecond: 4.812.</summary>
    static string Seconds(double? ms) => ms is double v ? Format.Num(v / 1000, 3) : None;
    /// <summary>Deaths: a dash for none, so the column's red is only where someone died.</summary>
    static string Died(int n) => n > 0 ? Format.Int(n) : None;
    /// <summary>An action's accuracy, or null with nothing
    /// attempted (a melee Perfect Dodge is not an attempt).</summary>
    static double? Tried(Bucket b) => b.Tries != 0 ? b.Accuracy : null;

    // --------------------------------------------------------------- actions

    public ObservableCollection<ActionRow> Actions { get; } = [];
    [ObservableProperty] private bool hasActions;
    /// <summary>The characters whose actions are showing under their heading,
    /// by real name. Everyone starts as a heading alone: an alliance is
    /// eighteen characters, and a few hundred lines with all of them open.</summary>
    readonly HashSet<string> openActions = new(StringComparer.Ordinal);

    /// <summary>Selecting a character shows their actions under the heading;
    /// selecting them again puts the actions away.</summary>
    [RelayCommand]
    void ToggleActions(ActionRow row)
    {
        if (!row.IsHeading) return;
        if (!openActions.Remove(row.Actor)) openActions.Add(row.Actor);
        // Nothing is counted again: the last count, with more or fewer of its lines.
        if (snapshot is { } c) DrawActions(c);
    }

    void DrawActions(Snapshot c)
    {
        // One scale, shaded or not: a row's share is drawn to its value
        // over the largest of its siblings. A heading's is the character's
        // damage out of the leader's, as in the table above; an action's is
        // its total out of that character's largest action (Most).
        var items = new List<(ActorTotals Actor, ActionTotals? Action, double Most)>();
        double top = RowMarks.Largest(c.Totals.Actors.Select(a => a.Total));
        foreach (var a in c.Totals.Actors)
        {
            items.Add((a, null, top));
            if (!openActions.Contains(a.Name)) continue;
            double most = RowMarks.Largest(a.ActionList.Select(x => x.Total));
            foreach (var act in ActionsSort.Order(a.ActionList, ActionKey)) items.Add((a, act, most));
        }
        HasActions = items.Count > 0;
        var fills = FillsOf(drill);

        static string Key((ActorTotals Actor, ActionTotals? Action, double Most) i) =>
            i.Action == null ? i.Actor.Name : i.Actor.Name + KeyGap + i.Action.Name;

        Rows.Sync(Actions, items, Key, i => new ActionRow(Key(i), i.Actor.Name, i.Action?.Name), (row, i) =>
        {
            var (a, act, most) = i;
            if (act == null)
            {
                row.Name = NameOf(a.Name);
                row.Swatch = SwatchOf(a.Name);
                row.PanelSwatch = Solid(PanelColorOf(a.Name));
                row.Shade = HeadingShadeOf(a.Name);
                row.PanelShade = PanelHeadingShadeOf(a.Name);
                row.Fraction = RowMarks.Fraction(a.Total, most);
                row.Job = JobBadge(a.Name);
                row.Hits = Format.Int(a.Hits);
                row.Misses = a.Misses != 0 ? Format.Int(a.Misses) : None;
                // Their figures over every action, so no cell is left blank:
                // accuracy over every use, and their average, least and
                // greatest hit of any kind.
                row.AccuracyRate = Tried(a);
                row.Accuracy = Percent(row.AccuracyRate);
                row.Total = Format.Int(a.Total);
                row.Avg = a.Hits != 0 ? Format.Int(a.Avg) : None;
                row.Min = a.Hits != 0 ? Format.Int(a.Min) : None;
                row.Max = a.Hits != 0 ? Format.Int(a.Max) : None;
                row.Share = Format.Num(a.Share * 100, 1) + "%";
                row.Open = openActions.Contains(a.Name);
                row.Label = "Actions of " + NameOf(a.Name);
                return;
            }
            row.Name = act.Name;
            row.Hits = Format.Int(act.Hits);
            row.Misses = act.Misses != 0 ? Format.Int(act.Misses) : None;
            row.AccuracyRate = Tried(act);
            row.Accuracy = Percent(row.AccuracyRate);
            row.Total = Format.Int(act.Total);
            row.Avg = Format.Int(act.Avg);
            row.Min = Format.Int(act.Min);
            row.Max = Format.Int(act.Max);
            row.Share = Format.Num(a.Total != 0 ? act.Total / a.Total * 100 : 0, 1) + "%";
            row.ShareFraction = RowMarks.Fraction(act.Total, most);
            // Least to greatest with the average between, on a line as long
            // as the character's biggest hit of any action.
            (row.SpreadMin, row.SpreadAvg, row.SpreadMax) = RowMarks.Spread(act.Min, act.Avg, act.Max, a.Max);
            (row.Selected, row.Side, row.SideFill, row.PanelSideFill) = MarkOf(drill, fills, a.Name, act.Name);
            row.Label = NameOf(a.Name) + ", " + act.Name;
        });
    }

    // ------------------------------------------------------------ drill-down

    /// <summary>The action the drill-down is open on, by the character's real
    /// name, and the one set beside it.</summary>
    DrillOn? drill;

    /// <summary>The drill-down just opened: the window brings it into view.</summary>
    public event Action? DrillOpened;

    /// <summary>What the drill-down card draws (Views/DrillCard).</summary>
    public DrillView DamageDrill { get; }

    /// <summary>Selecting an action opens its drill-down; selecting it again
    /// closes it. With Ctrl, one more is set beside the open one, or taken
    /// away again.</summary>
    [RelayCommand]
    void Drill(ActionRow row)
    {
        if (row.Action == null) return;
        if (PairedByPress(ref drill, row.Actor, row.Action))
        {
            Recount();
            return;
        }
        bool same = drill is { } d && d.IsA(row.Actor, row.Action);
        drill = same ? null : new DrillOn(row.Actor, row.Action);
        Recount();
        if (drill != null)
        {
            OpenDrillPane(Zerg.Core.Layout.PaneLayouts.DamageSection, Zerg.Core.Layout.PaneLayouts.Drill);
            DrillOpened?.Invoke();
        }
    }

    [RelayCommand]
    void CloseDrill()
    {
        drill = null;
        Recount();
    }

    void DrawDrill(Snapshot c)
    {
        DescribePick(DamageDrill.Pick, drill, DrillWords.Damage);
        if (drill is not { } on)
        {
            DamageDrill.Close();
            return;
        }
        if (on.Paired)
        {
            var a = Counting.Distribution(c.Events, on.Actor, on.Action, DamageRule);
            var b = Counting.Distribution(c.Events, on.ActorB!, on.ActionB!, DamageRule);
            var (title, who) = Heading(on);
            DamageDrill.ShowPair(DrillKey(on), title,
                                 who + Dot + Versus(a.Count, b.Count) + " hits" + Dot + Versus(a.Total, b.Total) + " total damage",
                                 SwatchOf(on.Actor), a, b, CompareSheet.Sides(a, b, healing: false, DamageRule), SidesOf(on), NameOf);
            return;
        }

        // Folded per use, like every count: an area attack is one figure, what
        // the action hit for, not a point per target.
        var d = Counting.Distribution(c.Events, on.Actor, on.Action, DamageRule);
        var note = NameOf(on.Actor) + Dot + Format.Int(d.Count) + " hit" + (d.Count == 1 ? "" : "s") +
                   (d.Misses != 0 ? Dot + d.Misses.ToString(CultureInfo.InvariantCulture) + " miss" + (d.Misses == 1 ? "" : "es") : "") +
                   Dot + Format.Int(d.Total) + " total damage";
        // The same question the per-character table's Accuracy asks, so
        // drilling into "Attack" agrees with that cell.
        var tiles = DrillTiles(d, new StatTile("Accuracy", Format.Num(d.Accuracy * 100, 1) + "%"));
        var caption = DrillCaption("Damage distribution", d) +
                      (d.Crits != 0 ? Dot + Format.Num(d.CritRate * 100, 0) + "% crit" : "") +
                      (d.Bursts != 0 ? Dot + d.Bursts.ToString(CultureInfo.InvariantCulture) + " magic burst" : "");
        DamageDrill.Show(DrillKey(on), on.Action, note, SwatchOf(on.Actor), d, tiles, caption,
                         ColorOf(on.Actor), PanelColorOf(on.Actor), NameOf);
    }

    /// <summary>What a drill-down's list is of, and how it is drawn: a list
    /// with the same key may only have grown since the last count.</summary>
    string DrillKey(DrillOn on) =>
        on.Actor + KeyGap + on.Action + KeyGap + on.ActorB + KeyGap + on.ActionB + KeyGap + HideNames;

    /// <summary>The six figures over a drill-down: five of the spread, and
    /// one of the section's own.</summary>
    static IReadOnlyList<StatTile> DrillTiles(Distribution d, StatTile last) =>
    [
        new("Min", Format.Int(d.Min)),
        new("Average", Format.Int(d.Avg)),
        new("Max", Format.Int(d.Max)),
        new("Median", Format.Int(d.Median)),
        new("Std dev", Format.Int(d.Stdev)),
        last,
    ];

    /// <summary>The line under a drill-down's chart, as far as the two sections share it.</summary>
    static string DrillCaption(string what, Distribution d) =>
        what + Dot + d.Bins.Count.ToString(CultureInfo.InvariantCulture) + " bins" + Dot +
        "IQR " + Format.Int(d.Q1) + "–" + Format.Int(d.Q3) + Dot +
        "90th percentile " + Format.Int(d.P90);
}
