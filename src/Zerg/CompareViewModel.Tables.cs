using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Charts;
using Zerg.Core;
using Zerg.Core.Layout;

namespace Zerg;

/// <summary>Compare's tables, Deltas, the chart, the drill-down and the live panel.</summary>
public sealed partial class CompareViewModel
{
    const string Sep = "\n";

    public ObservableCollection<CompareRow> Bars { get; } = [];
    public ObservableCollection<CompareRow> Healers { get; } = [];
    public CompareRow Party { get; } = new("", CompareRowKind.Party) { Name = "Party" };
    public CompareRow HealParty { get; } = new("", CompareRowKind.Party) { Name = "Party" };
    public ObservableCollection<CompareRow> ActionRows { get; } = [];
    public ObservableCollection<CompareRow> HealRows { get; } = [];
    public ObservableCollection<CompareRow> TallyRows { get; } = [];
    public CompareRow AllMonsters { get; } = new("", CompareRowKind.Party) { Name = "All monsters" };
    public ObservableCollection<DeltaRow> DeltaRows { get; } = [];
    public ObservableCollection<LiveRow> LiveRows { get; } = [];

    readonly HashSet<string> openTargets = [], openCharacters = [], openHealers = [], openActions = [], openDeltas = [];

    // ----------------------------------------------------------- colours

    static Color ColourOf(Identity? id, bool dark) =>
        id is null ? AppTheme.Series(0, dark) : AppTheme.Job(id.ColorJob, dark) ?? AppTheme.Series(id.Slot, dark);

    void Paint(CompareRow row, Identity? id)
    {
        row.Swatch = MainViewModel.Solid(ColourOf(id, AppTheme.IsDark));
    }

    /// <summary>A row's shade: in the character's colour, as the Damage and
    /// Healing tables shade theirs, when the row is a character's
    /// (<paramref name="id"/>); in the neutral slate when it is not. Either
    /// at the strength a Compare row allows (ShadeOn.Compare), which keeps
    /// the red and green of its changes legible.</summary>
    static void Shaded(CompareRow row, Identity? id)
    {
        bool dark = AppTheme.IsDark;
        row.Neutral = id is null;
        row.Shade = MainViewModel.Shade(id is null ? AppTheme.Token("Neutral", dark) : ColourOf(id, dark),
                                        MainViewModel.ShadeOn.Compare, dark);
    }

    static void Tagged(CompareRow row, Core.RunSide side)
    {
        row.Tag = side switch { Core.RunSide.AOnly => "A only", Core.RunSide.BOnly => "B only", _ => "" };
        row.TagA = side == Core.RunSide.AOnly;
    }

    /// <summary>A table's lines in the order its heading asks: by B's figure,
    /// or (a heading's Δ) by the change. Lines in one run only stay last.</summary>
    static List<CompareLine> Ordered(IEnumerable<CompareLine> lines, ColumnSort sort)
    {
        var list = lines.ToList();
        if (sort.By is null) return list;
        SortKey<CompareLine>? KeyOf(string column)
        {
            if (column == "name") return SortKey<CompareLine>.Of(l => (string?)l.Label);
            if (column.EndsWith(".delta", StringComparison.Ordinal))
            {
                var c = column[..^6];
                return SortKey<CompareLine>.Of(l => l[c].Delta);
            }
            return SortKey<CompareLine>.Of(l => l[column].ValueB);
        }
        var both = sort.Order(list.Where(l => l.Side == Core.RunSide.Both), KeyOf);
        var rest = sort.Order(list.Where(l => l.Side != Core.RunSide.Both), KeyOf);
        return [.. both, .. rest];
    }

    // ----------------------------------------------------------- Overview

    void DrawOverview(CompareSheet s)
    {
        Fill(Party, s.Party, null);
        Fill(HealParty, s.HealParty, null);
        HealParty.Job = Party.Job = "";
        DescribeOverview();
        if (IsHealing)
        {
            DrawHealOverview(s);
            return;
        }
        var chars = CharacterFilter.Picked;
        var targets = TargetFilter.Picked;
        bool on = chars.Count > 0 || targets.Count > 0;
        if (OverviewBy == ByTargets)
        {
            targetGroups ??= s.TargetGroups();
            var rows = new List<(string Key, CompareLine Line, bool Head, string Of)>();
            foreach (var g in Ordered(targetGroups.Select(g => g.Head), BarsSort))
            {
                rows.Add(("t:" + g.Key, g, true, g.Key));
                if (openTargets.Contains(g.Key) && targetGroups.FirstOrDefault(x => x.Head.Key == g.Key) is { } group)
                    foreach (var l in Ordered(group.Lines, BarsSort)) rows.Add(("t:" + g.Key + Sep + l.Key, l, false, g.Key));
            }
            Zerg.Rows.Sync(Bars, rows, r => r.Key,
                r => new CompareRow(r.Key, r.Head ? CompareRowKind.Head : CompareRowKind.Line)
                {
                    Subject = r.Head ? r.Of : r.Line.Key, Owner = r.Of, Who = r.Head ? "" : r.Line.Key, Pressed = PressBar,
                    Ticking = r.Head ? x => Boxes.PressAt(x.Owner) : x => Boxes.PressAtBy(x.Owner, x.Who),
                },
                (row, r) =>
                {
                    Fill(row, r.Line, r.Head ? null : s.Ids.GetValueOrDefault(r.Line.Key));
                    row.Nested = !r.Head;
                    row.Open = r.Head && openTargets.Contains(r.Of);
                    if (r.Head)
                    {
                        var tick = Boxes.At(s, r.Of);
                        row.Show(TickOf(tick));
                        row.Dimmed = on && tick == TickState.None;
                        row.TickName = (tick == TickState.All ? "Let go of " : "Isolate ") + r.Of;
                    }
                    else
                    {
                        bool counts = OverviewTicks.Counts(targets, chars, r.Of, r.Line.Key);
                        row.Show(counts);
                        row.Dimmed = on && !counts;
                        row.TickName = (counts ? "Let go of " : "Isolate ") + r.Line.Label + " at " + r.Of;
                    }
                });
            return;
        }

        // By character, or by job: each heading opens to their targets.
        bool byJobs = OverviewBy == ByJobs && jobs != null;
        var source = byJobs ? jobs! : s;
        var lines = new List<(string Key, CompareLine Line, string Who, string At)>();
        foreach (var l in Ordered(source.Characters, BarsSort))
        {
            lines.Add((l.Key, l, l.Key, ""));
            if (!openCharacters.Contains(l.Key)) continue;
            foreach (var t in Ordered(source.TargetsOf(l.Key), BarsSort))
                lines.Add((l.Key + Sep + t.Key, t, l.Key, t.Key));
        }
        var jobsOn = byJobs ? JobsPicked(source) : null;
        Zerg.Rows.Sync(Bars, lines, l => l.Key,
            l => new CompareRow(l.Key, l.At.Length > 0 ? CompareRowKind.Line : CompareRowKind.Head)
            {
                Subject = l.At.Length > 0 ? l.At : l.Who, Owner = l.Who, Who = l.At.Length > 0 ? "" : l.Who, Pressed = PressBar,
                Ticking = byJobs
                    ? l.At.Length > 0 ? x => TickJobAt(x.Owner, x.Subject) : x => TickJob(x.Owner)
                    : l.At.Length > 0 ? x => Boxes.PressWhoAt(x.Owner, x.Subject) : x => Boxes.PressWho(x.Owner),
            },
            (row, l) =>
            {
                if (l.At.Length > 0)
                {
                    // A target under a character: in the slate, not their colour.
                    Fill(row, l.Line, null);
                    row.Nested = true;
                    bool counts = byJobs ? OverviewTicks.Counts(jobsOn!, targets, l.Who, l.At)
                                         : OverviewTicks.Counts(chars, targets, l.Who, l.At);
                    row.Show(counts);
                    row.Dimmed = on && !counts;
                    row.TickName = (counts ? "Let go of " : "Isolate ") + source.Draw(l.Who) + " at " + l.At;
                    return;
                }
                Fill(row, l.Line, source.Ids.GetValueOrDefault(l.Key));
                row.Open = openCharacters.Contains(l.Key);
                var tick = byJobs ? JobTick(source, l.Who) : Boxes.Who(source, l.Who);
                row.Show(TickOf(tick));
                row.Dimmed = on && tick == TickState.None;
                row.TickName = (tick == TickState.All ? "Let go of " : "Isolate ") + l.Line.Label;
            });
    }

    void Sync(ObservableCollection<CompareRow> rows, List<CompareLine> lines, CompareSheet s) =>
        Zerg.Rows.Sync(rows, lines, l => l.Key, l => new CompareRow(l.Key, CompareRowKind.Line) { Who = l.Key, Pressed = PressBar },
                       (row, l) => Fill(row, l, s.Ids.GetValueOrDefault(l.Key)));

    void Fill(CompareRow row, CompareLine l, Identity? id)
    {
        row.Name = l.Label;
        row.Job = l.Job;
        row.JobChanged = l.JobChanged;
        row.Fraction = l.Fraction;
        row.TickA = l.TickA;
        row.Cells = l.Cells;
        Tagged(row, l.Side);
        if (id != null) Paint(row, id);
        Shaded(row, id);
    }

    /// <summary>A heading pressed: what is under it shown or put away. Nothing
    /// is measured again. A line under a heading pressed ticks its box, as on
    /// the Parse tab: it isolates.</summary>
    void PressBar(CompareRow row)
    {
        if (!row.IsHead)
        {
            row.Ticking?.Invoke(row);
            return;
        }
        var open = IsHealing ? HealOverviewBy == ByTargets ? openHealed : openHealers
                 : OverviewBy == ByTargets ? openTargets : openCharacters;
        if (!open.Remove(row.Owner)) open.Add(row.Owner);
        if (sheet != null) DrawOverview(sheet);
    }

    /// <summary>Overview's "Show in Actions": the character's actions, opened.</summary>
    public void ShowInActions(CompareRow row)
    {
        openActions.Add(row.Who);
        if (sheet != null) DrawActions(sheet);
    }

    /// <summary>Overview's "Isolate": the character (or caster) alone, in both runs.</summary>
    public void Isolate(CompareRow row)
    {
        if (IsHealing) SetHealPairs([row.Who], []);
        else SetPairs([row.Who], []);
    }

    // ------------------------------------------------- Overview, the boxes

    /// <summary>Something the Overview's boxes set is isolated: a character or a target.</summary>
    [ObservableProperty] private bool overviewOn;
    /// <summary>What the Overview pane says after its title: what is isolated, or what it is.</summary>
    [ObservableProperty] private string overviewNote = "";

    void DescribeOverview()
    {
        if (IsHealing)
        {
            DescribeHealOverview();
            return;
        }
        var chars = CharacterFilter.Picked;
        var targets = TargetFilter.Picked;
        OverviewOn = chars.Count > 0 || targets.Count > 0;
        string Who() => chars.Count == 0 ? "everyone" : chars.Count == 1 ? NameOf(chars.First()) : chars.Count + " characters";
        string At() => targets.Count == 1 ? targets.First() : targets.Count + " targets";
        OverviewNote = OverviewOn
            ? "Isolated: " + Who() + (targets.Count > 0 ? " at " + At() : "")
            : OverviewBy == ByTargets ? "Each target, A against B · tick to isolate"
            : OverviewBy == ByJobs ? "Each job, A against B · tick to isolate"
            : "Each character, A against B · tick to isolate";
    }

    /// <summary>The Overview's Clear: everyone and everything counts again.</summary>
    [RelayCommand]
    void ClearOverview()
    {
        if (IsHealing) SetHealPairs([], []);
        else SetPairs([], []);
    }

    /// <summary>What the boxes set, both filters at once, then one measure of both runs.</summary>
    void SetPairs(IEnumerable<string> characters, IEnumerable<string> targets)
    {
        CharacterFilter.Set(characters);
        TargetFilter.Set(targets);
        Log.Write("compare characters " + (CharacterFilter.IsOn ? CharacterFilter.Names : "all") +
                  "; targets " + (TargetFilter.IsOn ? TargetFilter.Names : "all"));
        Redraw();
    }

    static bool? TickOf(TickState tick) => tick switch { TickState.All => true, TickState.Some => null, _ => false };

    static IReadOnlyCollection<string> TargetsUnder(CompareSheet s, string who) => s.TargetsOf(who).Select(t => t.Key).ToList();

    /// <summary>The Overview's boxes: characters at targets, of both runs as measured.</summary>
    OverviewBoxes<CompareSheet> Boxes => boxes ??= new(
        who: () => CharacterFilter.Picked, at: () => TargetFilter.Picked,
        under: TargetsUnder, listedAt: (s, target) => s.CharactersAt(target),
        current: () => sheet, set: SetPairs);
    OverviewBoxes<CompareSheet>? boxes;

    // By job, a job's box stands for its characters in both runs: the
    // character filter is by name, and a job is isolated while all of
    // them are.

    static IReadOnlyCollection<string> MembersOf(CompareSheet j, string job)
    {
        var names = new List<string>();
        foreach (var m in new[] { j.A, j.B })
            if (m.Present && m.Members.TryGetValue(job, out var mm))
                foreach (var n in mm.Names) if (!names.Contains(n)) names.Add(n);
        return names;
    }

    HashSet<string> JobsPicked(CompareSheet j)
    {
        var picked = CharacterFilter.Picked;
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (picked.Count == 0) return set;
        foreach (var l in j.Characters)
            if (MembersOf(j, l.Key) is { Count: > 0 } names && names.All(picked.Contains)) set.Add(l.Key);
        return set;
    }

    TickState JobTick(CompareSheet j, string job)
    {
        var names = MembersOf(j, job);
        int some = names.Count(CharacterFilter.Picked.Contains);
        if (some > 0 && some < names.Count) return TickState.Some;
        return OverviewTicks.Heading(JobsPicked(j), TargetFilter.Picked, job, () => TargetsUnder(j, job));
    }

    void TickJob(string job)
    {
        if (jobs is not { } j) return;
        var (outer, targets) = OverviewTicks.PressHeading(JobsPicked(j), TargetFilter.Picked, job, JobTick(j, job));
        var names = MembersOf(j, job);
        var chars = CharacterFilter.Picked.ToHashSet(StringComparer.Ordinal);
        if (!outer.Contains(job)) chars.ExceptWith(names);
        else if (TargetFilter.Picked.Count > 0) chars = names.ToHashSet(StringComparer.Ordinal);
        else chars.UnionWith(names);
        SetPairs(outer.Count == 0 ? [] : chars, targets);
    }

    void TickJobAt(string job, string target)
    {
        if (jobs is not { } j) return;
        var (outer, targets) = OverviewTicks.PressPair(JobsPicked(j), TargetFilter.Picked, job, target, TargetsUnder(j, job),
            j.Characters.Where(l => TargetsUnder(j, l.Key).Contains(target)).Select(l => l.Key));
        SetPairs(outer.SelectMany(o => MembersOf(j, o)).Distinct(), targets);
    }

    // ------------------------------------------------- Overview, healing

    readonly HashSet<string> openHealed = [];
    IReadOnlyList<CompareGroup>? healTargetGroups;

    /// <summary>
    /// The healing Overview, as the Healing section's: By caster, each
    /// caster opening to the people they healed; By target, each person
    /// healed opening to their casters. The boxes set the Caster and
    /// Target filters, by the same rules as the damage Overview's.
    /// </summary>
    void DrawHealOverview(CompareSheet s)
    {
        var casters = HealerFilter.Picked;
        var people = HealTargetFilter.Picked;
        bool on = casters.Count > 0 || people.Count > 0;
        if (HealOverviewBy == ByTargets)
        {
            healTargetGroups ??= s.HealTargetGroups();
            var rows = new List<(string Key, CompareLine Line, bool Head, string Of)>();
            foreach (var g in Ordered(healTargetGroups.Select(g => g.Head), HealersSort))
            {
                rows.Add(("t:" + g.Key, g, true, g.Key));
                if (openHealed.Contains(g.Key) && healTargetGroups.FirstOrDefault(x => x.Head.Key == g.Key) is { } group)
                    foreach (var l in Ordered(group.Lines, HealersSort)) rows.Add(("t:" + g.Key + Sep + l.Key, l, false, g.Key));
            }
            Zerg.Rows.Sync(Healers, rows, r => r.Key,
                r => new CompareRow(r.Key, r.Head ? CompareRowKind.Head : CompareRowKind.Line)
                {
                    Subject = r.Head ? r.Of : r.Line.Key, Owner = r.Of, Who = r.Head ? "" : r.Line.Key, Pressed = PressBar,
                    Ticking = r.Head ? x => HealBoxes.PressAt(x.Owner) : x => HealBoxes.PressAtBy(x.Owner, x.Who),
                },
                (row, r) =>
                {
                    // A person healed and a caster are both characters: each in their colour.
                    Fill(row, r.Line, s.Ids.GetValueOrDefault(r.Line.Key));
                    row.Nested = !r.Head;
                    row.Open = r.Head && openHealed.Contains(r.Of);
                    if (r.Head)
                    {
                        var tick = HealBoxes.At(s, r.Of);
                        row.Show(TickOf(tick));
                        row.Dimmed = on && tick == TickState.None;
                        row.TickName = (tick == TickState.All ? "Let go of " : "Isolate ") + r.Line.Label;
                    }
                    else
                    {
                        bool counts = OverviewTicks.Counts(people, casters, r.Of, r.Line.Key);
                        row.Show(counts);
                        row.Dimmed = on && !counts;
                        row.TickName = (counts ? "Let go of " : "Isolate ") + r.Line.Label + " at " + s.Draw(r.Of);
                    }
                });
            return;
        }

        var lines = new List<(string Key, CompareLine Line, string Who, string At)>();
        foreach (var l in Ordered(s.Healers, HealersSort))
        {
            lines.Add((l.Key, l, l.Key, ""));
            if (!openHealers.Contains(l.Key)) continue;
            foreach (var t in Ordered(s.HealedBy(l.Key), HealersSort))
                lines.Add((l.Key + Sep + t.Key, t, l.Key, t.Key));
        }
        Zerg.Rows.Sync(Healers, lines, l => l.Key,
            l => new CompareRow(l.Key, l.At.Length > 0 ? CompareRowKind.Line : CompareRowKind.Head)
            {
                Subject = l.At.Length > 0 ? l.At : l.Who, Owner = l.Who, Who = l.At.Length > 0 ? "" : l.Who, Pressed = PressBar,
                Ticking = l.At.Length > 0 ? x => HealBoxes.PressWhoAt(x.Owner, x.Subject) : x => HealBoxes.PressWho(x.Owner),
            },
            (row, l) =>
            {
                Fill(row, l.Line, s.Ids.GetValueOrDefault(l.Line.Key));
                if (l.At.Length > 0)
                {
                    row.Nested = true;
                    bool counts = OverviewTicks.Counts(casters, people, l.Who, l.At);
                    row.Show(counts);
                    row.Dimmed = on && !counts;
                    row.TickName = (counts ? "Let go of " : "Isolate ") + s.Draw(l.Who) + " at " + l.Line.Label;
                    return;
                }
                row.Open = openHealers.Contains(l.Key);
                var tick = HealBoxes.Who(s, l.Who);
                row.Show(TickOf(tick));
                row.Dimmed = on && tick == TickState.None;
                row.TickName = (tick == TickState.All ? "Let go of " : "Isolate ") + l.Line.Label;
            });
    }

    void DescribeHealOverview()
    {
        var casters = HealerFilter.Picked;
        var people = HealTargetFilter.Picked;
        OverviewOn = casters.Count > 0 || people.Count > 0;
        string Who() => casters.Count == 0 ? "everyone" : casters.Count == 1 ? NameOf(casters.First()) : casters.Count + " casters";
        string At() => people.Count == 1 ? NameOf(people.First()) : people.Count + " targets";
        OverviewNote = OverviewOn
            ? "Isolated: " + Who() + (people.Count > 0 ? " at " + At() : "")
            : HealOverviewBy == ByTargets ? "Everyone healed, A against B · tick to isolate"
            : "Each caster, A against B · tick to isolate";
    }

    /// <summary>What the healing boxes set, both filters at once, then one measure of both runs.</summary>
    void SetHealPairs(IEnumerable<string> casters, IEnumerable<string> people)
    {
        HealerFilter.Set(casters);
        HealTargetFilter.Set(people);
        Log.Write("compare casters " + (HealerFilter.IsOn ? HealerFilter.Names : "all") +
                  "; healed " + (HealTargetFilter.IsOn ? HealTargetFilter.Names : "all"));
        Redraw();
    }

    static IReadOnlyCollection<string> HealedUnder(CompareSheet s, string caster) => s.HealedBy(caster).Select(t => t.Key).ToList();

    /// <summary>The healing Overview's boxes: casters at the people they
    /// healed, of both runs as measured.</summary>
    OverviewBoxes<CompareSheet> HealBoxes => healBoxes ??= new(
        who: () => HealerFilter.Picked, at: () => HealTargetFilter.Picked,
        under: HealedUnder, listedAt: (s, person) => s.CastersAt(person),
        current: () => sheet, set: SetHealPairs);
    OverviewBoxes<CompareSheet>? healBoxes;

    // ------------------------------------------------------- isolating notes

    /// <summary>What the Support pane says after its title.</summary>
    [ObservableProperty] private string supportNote = "";
    /// <summary>What the Battle Log says after its title.</summary>
    [ObservableProperty] private string fightsNote = "";

    void DescribeNotes()
    {
        SupportNote = SupportEnfeebles ? "Each enfeeble, A against B · casts, and how often it took"
                                       : "Each buff, removal and ward, A against B · casts, and how often it took";
        FightsNote = TargetFilter.IsOn ? "Isolated: " + TargetFilter.Names : "Kills by monster, A against B";
    }

    // ------------------------------------------------------------ Support

    /// <summary>The Support table, a pane of the Healing mode only: three
    /// deep as the Healing section's.</summary>
    public ObservableCollection<CompareRow> SupportRows { get; } = [];
    /// <summary>Its open headings and lines, by key (the tab's in it).</summary>
    readonly HashSet<string> openSupport = [];

    bool SupportEnfeebles => SupportBy == SupportByEnfeebles;

    void DrawSupport(CompareSheet s)
    {
        var tree = s.SupportTree(SupportEnfeebles);
        var rows = new List<(string Key, CompareRowKind Kind, CompareTree Node, int Depth)>();
        string by = SupportBy + Sep;
        foreach (var h in Ordered(tree.Select(n => n.Line), SupportSort))
        {
            var head = tree.First(n => n.Line.Key == h.Key);
            string headKey = by + h.Key;
            rows.Add(("s:" + headKey, CompareRowKind.Head, head, 0));
            if (!openSupport.Contains(headKey)) continue;
            foreach (var m in Ordered(head.Under.Select(n => n.Line), SupportSort))
            {
                var mid = head.Under.First(n => n.Line.Key == m.Key);
                string midKey = headKey + Sep + m.Key;
                rows.Add((midKey, CompareRowKind.Line, mid, 1));
                if (!openSupport.Contains(midKey)) continue;
                foreach (var l in Ordered(mid.Under.Select(n => n.Line), SupportSort))
                    rows.Add((midKey + Sep + l.Key, CompareRowKind.Line, mid.Under.First(n => n.Line.Key == l.Key), 2));
            }
        }
        Zerg.Rows.Sync(SupportRows, rows, r => r.Key,
            r => new CompareRow(r.Key, r.Kind) { Pressed = PressSupport },
            (row, r) =>
            {
                Fill(row, r.Node.Line, r.Node.Person ? s.Ids.GetValueOrDefault(r.Node.Line.Key) : null);
                row.Nested = r.Depth > 0;
                row.Deep = r.Depth == 2;
                row.CanOpen = r.Depth == 1 && r.Node.Under.Count > 0;
                row.Open = r.Depth < 2 && openSupport.Contains(r.Kind == CompareRowKind.Head ? r.Key[2..] : r.Key);
            });
    }

    void PressSupport(CompareRow row)
    {
        if (!row.IsHead && !row.CanOpen) return;
        var key = row.IsHead ? row.Key[2..] : row.Key;
        if (!openSupport.Remove(key)) openSupport.Add(key);
        if (sheet != null) DrawSupport(sheet);
    }

    // ------------------------------------------------------------ Actions

    void DrawActions(CompareSheet s)
    {
        if (IsHealing)
        {
            DrawHeals(s);
            return;
        }
        var rows = new List<(string Key, CompareRowKind Kind, CompareLine Line, string Owner, string Item, CrossPair? Pair)>();
        foreach (var p in pairs)
            rows.Add(("x:" + p.Key, CompareRowKind.Cross, s.Cross(p), "", "", p));
        foreach (var g in s.Actions)
        {
            rows.Add(("h:" + g.Head.Key, CompareRowKind.Head, g.Head, g.Head.Key, g.Head.Key, null));
            if (!openActions.Contains(g.Head.Key)) continue;
            foreach (var l in Ordered(g.Lines, ActionsSort))
                rows.Add((g.Head.Key + Sep + l.Key, CompareRowKind.Line, l, g.Head.Key, l.Key, null));
        }
        // Min · avg · max: every line on one scale, the greatest hit of
        // either run in the table.
        double scale = rows.Where(r => r.Kind != CompareRowKind.Head)
                           .Select(r => Math.Max(r.Line["max"].ValueA ?? 0, r.Line["max"].ValueB ?? 0)).DefaultIfEmpty(0).Max();
        Zerg.Rows.Sync(ActionRows, rows, r => r.Key,
            r => new CompareRow(r.Key, r.Kind)
            {
                Owner = r.Owner, Subject = r.Item, Pair = r.Pair, Pressed = PressAction,
                Cleared = x => { if (x.Pair is { } p) RemovePair(p); },
            },
            (row, r) =>
            {
                // A character's heading is a character's row; an action and a pair are not.
                Fill(row, r.Line, r.Kind == CompareRowKind.Head ? s.Ids.GetValueOrDefault(r.Owner) : null);
                row.Nested = r.Kind == CompareRowKind.Line && r.Owner.Length > 0;
                row.Open = r.Kind == CompareRowKind.Head && openActions.Contains(r.Owner);
                if (r.Kind == CompareRowKind.Line && r.Owner.Length > 0 && s.Ids.GetValueOrDefault(r.Owner) is { } id)
                    Paint(row, id);
                if (r.Pair is { } p)
                {
                    row.NameA = s.Draw(p.KeyA) + " · " + p.ActionA;
                    row.NameB = s.Draw(p.KeyB) + " · " + p.ActionB;
                }
                Spread(row, r.Kind == CompareRowKind.Head ? null : r.Line, scale);
            });
    }

    /// <summary>A line's min · avg · max mark, out of <paramref name="scale"/>:
    /// B's least to greatest hit, B's average, A's average. NaN where there is none.</summary>
    static void Spread(CompareRow row, CompareLine? l, double scale)
    {
        double Of(double? v) => l != null && v is double x && scale > 0 ? x / scale : double.NaN;
        row.SpreadMin = Of(l?["min"].ValueB);
        row.SpreadMax = Of(l?["max"].ValueB);
        row.SpreadAvg = Of(l?["avg"].ValueB);
        row.SpreadAvgA = Of(l?["avg"].ValueA);
    }

    /// <summary>The heads of the Heals table whose lines are listed; the
    /// lines whose third lines are, by head and line.</summary>
    readonly HashSet<string> openHeals = [], openHealLines = [];
    (CompareSheet Sheet, string By, IReadOnlyList<CompareTree> Tree)? healTree;

    /// <summary>
    /// The Heals table, three deep, as the Healing section's: By spell, a
    /// caster over each heal over each person it reached; By caster, a
    /// caster over each person over each heal; By target, a person healed
    /// over each caster over each heal. Pairs the player made stand first.
    /// </summary>
    void DrawHeals(CompareSheet s)
    {
        if (healTree is not { } t || t.Sheet != s || t.By != HealsBy) healTree = t = (s, HealsBy, s.HealTree(HealsBy));
        var rows = new List<(string Key, CompareRowKind Kind, CompareTree? Node, CompareLine Line, int Depth, string Head, string Mid, CrossPair? Pair)>();
        foreach (var p in healPairs)
            rows.Add(("x:" + p.Key, CompareRowKind.Cross, null, s.CrossHeal(p), 0, "", "", p));
        string by = HealsBy + Sep;
        foreach (var h in Ordered(t.Tree.Select(n => n.Line), HealsSort))
        {
            var head = t.Tree.First(n => n.Line.Key == h.Key);
            rows.Add(("h:" + by + h.Key, CompareRowKind.Head, head, h, 0, h.Key, "", null));
            if (!openHeals.Contains(by + h.Key)) continue;
            foreach (var m in Ordered(head.Under.Select(n => n.Line), HealsSort))
            {
                var mid = head.Under.First(n => n.Line.Key == m.Key);
                string midKey = by + h.Key + Sep + m.Key;
                rows.Add((midKey, CompareRowKind.Line, mid, m, 1, h.Key, m.Key, null));
                if (!openHealLines.Contains(midKey)) continue;
                foreach (var l in Ordered(mid.Under.Select(n => n.Line), HealsSort))
                {
                    var leaf = mid.Under.First(n => n.Line.Key == l.Key);
                    rows.Add((midKey + Sep + l.Key, CompareRowKind.Line, leaf, l, 2, h.Key, m.Key, null));
                }
            }
        }
        Zerg.Rows.Sync(HealRows, rows, r => r.Key,
            r =>
            {
                var (owner, heal, on) = HealDrillOf(r.Depth, r.Head, r.Mid, r.Line.Key);
                return new CompareRow(r.Key, r.Kind)
                {
                    Owner = owner, Subject = owner.Length > 0 ? heal : r.Key, On = on,
                    Pair = r.Pair, Pressed = PressHeal,
                    Cleared = x => { if (x.Pair is { } p) RemovePair(p); },
                };
            },
            (row, r) =>
            {
                Fill(row, r.Line, r.Node is { Person: true } ? s.Ids.GetValueOrDefault(r.Line.Key) : null);
                row.Nested = r.Depth > 0;
                row.Deep = r.Depth == 2;
                row.CanOpen = r.Depth == 1 && r.Node is { Under.Count: > 0 };
                row.Open = r.Kind == CompareRowKind.Head ? openHeals.Contains(by + r.Head)
                         : r.Depth == 1 && openHealLines.Contains(r.Key);
                if (r.Pair is { } p)
                {
                    row.NameA = s.Draw(p.KeyA) + " · " + p.ActionA;
                    row.NameB = s.Draw(p.KeyB) + " · " + p.ActionB;
                }
            });
    }

    /// <summary>
    /// What a line of the Heals table drills down on: a heal of one caster
    /// (a line By spell) on everyone it reached; a heal of one caster on one
    /// person (the third lines of every tab) on that person alone, as the
    /// Healing section's drill-down. Any other line drills on nothing ("").
    /// </summary>
    (string Caster, string Heal, string? On) HealDrillOf(int depth, string head, string mid, string leaf) => (depth, HealsBy) switch
    {
        (1, HealsBySpell) => (head, mid, null),
        (2, HealsBySpell) => (head, mid, leaf),
        (2, HealsByCaster) => (head, leaf, mid),
        (2, HealsByTarget) => (mid, leaf, head),
        _ => ("", "", null),
    };

    void PressHeal(CompareRow row)
    {
        if (row.Pair is { } p)
        {
            OpenDrill(p);
            return;
        }
        if (row.IsHead)
        {
            var key = row.Key[2..];
            if (!openHeals.Remove(key)) openHeals.Add(key);
        }
        else if (row.CanOpen)
        {
            bool open = openHealLines.Add(row.Key);
            if (!open) openHealLines.Remove(row.Key);
            // A heal of one caster opens its drill-down as its people open.
            if (row.Owner.Length > 0 && open) OpenDrill(new CrossPair(row.Owner, row.Subject, row.Owner, row.Subject, row.On));
        }
        else if (row.Owner.Length > 0) OpenDrill(new CrossPair(row.Owner, row.Subject, row.Owner, row.Subject, row.On));
        if (sheet != null) DrawHeals(sheet);
    }

    void PressAction(CompareRow row)
    {
        if (row.IsHead)
        {
            if (!openActions.Remove(row.Owner)) openActions.Add(row.Owner);
            if (sheet != null) DrawActions(sheet);
            return;
        }
        if (row.Pair is { } p) OpenDrill(p);
        else if (row.Owner.Length > 0) OpenDrill(new CrossPair(row.Owner, row.Subject, row.Owner, row.Subject));
    }

    /// <summary>"Compare with…" on an action line: the lines to pick B's end from,
    /// for each run, each character, each action.</summary>
    public IReadOnlyList<(bool RunB, string Who, IReadOnlyList<string> Actions)> PairChoices()
    {
        if (sheet is not { } s) return [];
        var list = new List<(bool, string, IReadOnlyList<string>)>();
        foreach (var runB in new[] { false, true })
            foreach (var who in s.CharactersIn(runB, IsHealing))
                list.Add((runB, who, s.ActionsIn(runB, who, IsHealing).Select(x => x.Action).ToList()));
        return list;
    }

    /// <summary>Pins A's end (the line's own action in A) against the end picked.</summary>
    public void CompareWith(CompareRow row, bool runB, string who, string action)
    {
        var p = runB ? new CrossPair(row.Owner, row.Subject, who, action) : new CrossPair(who, action, row.Owner, row.Subject);
        AddPair(p);
        OpenDrill(p);
    }

    public string NameOf(string key) => sheet?.Draw(key) ?? key;
    public string RunName(bool runB) => runB ? B.Called : A.Called;

    // ------------------------------------------------------------- Deltas

    [ObservableProperty] private Cell deltaParty = Cell.Blank;
    /// <summary>The party's bar: its change, drawn to its own length.</summary>
    [ObservableProperty] private double deltaPartyBar;
    [ObservableProperty] private double deltaPartyScale = 1;

    void DrawDeltas(CompareSheet s)
    {
        var d = s.Deltas(IsHealing);
        DeltaParty = d.Party;
        DeltaPartyBar = d.Party.Delta ?? 0;
        DeltaPartyScale = Math.Max(1, Math.Abs(DeltaPartyBar));
        var rows = new List<(string Key, DeltaLine? Line, bool Nested, string Owner)>();
        foreach (var l in d.Lines)
        {
            rows.Add((l.Key, l, false, l.Key));
            if (!openDeltas.Contains(l.Key) || l.Actions.Count == 0) continue;
            rows.Add((l.Key + Sep, null, true, l.Key));
            foreach (var x in l.Actions) rows.Add((l.Key + Sep + x.Key, x, true, l.Key));
        }
        Zerg.Rows.Sync(DeltaRows, rows, r => r.Key,
            r => new DeltaRow(r.Key) { Owner = r.Owner, Subject = r.Nested ? r.Line?.Key ?? "" : "", IsCaption = r.Line == null,
                                       Pressed = PressDelta },
            (row, r) =>
            {
                row.Nested = r.Nested;
                if (r.Line is not { } l) return;
                bool one = l.Side != Core.RunSide.Both;
                row.Name = r.Nested ? l.Label : s.Draw(l.Key);
                row.Tag = l.Side switch { Core.RunSide.AOnly => "A only", Core.RunSide.BOnly => "B only", _ => "" };
                row.TagA = l.Side == Core.RunSide.AOnly;
                row.JobChanged = l.JobChanged;
                (row.Delta, row.Scale) = (l.Delta, d.Scale);
                if (r.Nested)
                {
                    row.Grey = d.Healing;
                    row.Previous = "";
                    row.FigureIsA = l.Side == Core.RunSide.AOnly;
                    row.Figure = row.FigureIsA ? l.Average.A : l.Average.B;
                    row.FigureChange = one ? "" : l.Average.Change.Main;
                    row.FigureTone = l.Average.Change.Tone;
                    (row.Change, row.ChangePercent, row.ChangeTone) = (l.Total.Change.Main, "", l.Total.Change.Tone);
                    (row.Uses, row.UsesChange) = (l.Uses.B, l.Uses.Change.Main);
                }
                else
                {
                    row.Job = (d.Healing ? s.Healers : s.Characters).FirstOrDefault(c => c.Key == l.Key)?.Job ?? "";
                    row.CanOpen = l.Actions.Count > 0;
                    row.Open = openDeltas.Contains(l.Key) && row.CanOpen;
                    row.Grey = d.Healing || one;
                    (row.Previous, row.Figure, row.FigureIsA, row.FigureChange) = (l.Total.A, l.Total.B, false, "");
                    // The plain difference first, its percentage after it.
                    (row.Change, row.ChangePercent, row.ChangeTone) = one
                        ? (CompareSheet.Dash, "", ChangeTone.None)
                        : (l.Total.Change.Sub, l.Total.Change.Main, l.Total.Change.Tone);
                    if (s.Ids.GetValueOrDefault(l.Key) is { } id) row.Swatch = MainViewModel.Solid(ColourOf(id, AppTheme.IsDark));
                }
            });
        MarkDeltas();
    }

    /// <summary>The action the drill-down is open on, where Deltas lists it.</summary>
    void MarkDeltas()
    {
        foreach (var row in DeltaRows)
            row.Isolated = !row.IsCaption && row.Subject.Length > 0 && drill is { } d
                           && d == new CrossPair(row.Owner, row.Subject, row.Owner, row.Subject);
    }

    /// <summary>A character: their actions open or fold. An action: the
    /// drill-down opens on it, beside Deltas; pressed again, it closes.</summary>
    void PressDelta(DeltaRow row)
    {
        if (row.IsCaption) return;
        if (row.Subject.Length > 0)
        {
            if (row.Isolated) CloseDrill();
            else OpenDrill(new CrossPair(row.Owner, row.Subject, row.Owner, row.Subject), fromDeltas: true);
            return;
        }
        if (!row.CanOpen) return;
        if (!openDeltas.Remove(row.Owner)) openDeltas.Add(row.Owner);
        if (sheet != null) DrawDeltas(sheet);
    }

    // -------------------------------------------------------------- chart

    [ObservableProperty] private LineModel? pace;
    /// <summary>The Gap view: B − A, a chart per lane.</summary>
    [ObservableProperty] private IReadOnlyList<GapModel> gaps = [];

    /// <summary>
    /// The Timeline: a lane per stat the Plot menu holds (<see cref="Plot"/>),
    /// each with A's line and B's, the party's, on the one clock from each
    /// run's first hit (<see cref="Compare.Lane"/>); the deaths and kills
    /// marked in every lane. The Gap view is a chart per lane, B − A.
    /// </summary>
    void DrawPace(CompareSheet s)
    {
        var p = IsHealing ? s.HealPace : s.DamagePace;
        Color ca = AppTheme.Run(a: true), cb = AppTheme.Run(a: false);
        var deaths = p.DeathsA.Select(d => new LineDeath(s.Draw(d.Name) + " · " + A.Called, d.At, null, 0))
                      .Concat(p.DeathsB.Select(d => new LineDeath(s.Draw(d.Name) + " · " + B.Called, d.At, null, 1))).ToList();
        var kills = p.KillsA.Concat(p.KillsB).Select(k => new LineKill(k.Name, k.At, null)).ToList();
        var plot = Plot;
        int window = plot.Window;
        var lanes = new List<LineLane>();
        var gaps = new List<GapModel>();
        var stats = plot.Stats;
        foreach (var stat in stats)
        {
            // The running total is the chart's own line, which the Gap view has always drawn.
            bool total = stat.Key is "total" or "healTotal";
            double[] a = total ? p.A : Compare.Lane(s.A, stat, window, p, IsHealing);
            double[] b = total ? p.B : Compare.Lane(s.B, stat, window, p, IsHealing);
            var series = new List<LineSeries>();
            if (s.HasA) series.Add(new LineSeries(A.Called, a, ca));
            if (s.HasB) series.Add(new LineSeries(B.Called, b, cb));
            lanes.Add(new LineLane(stat.Title(window), series, stat.Unit, Fit: stat.Form == PlotForm.Ratio,
                                   Dots: stat.Form == PlotForm.Each, Steps: stat.Steps(window)));
            if (s.HasA && s.HasB)
            {
                var gap = new double[p.Times.Length];
                for (int i = 0; i < gap.Length; i++)
                    gap[i] = double.IsFinite(a[i]) && double.IsFinite(b[i]) ? b[i] - a[i] : double.NaN;
                gaps.Add(new GapModel(p.Times, gap, B.Called + " ahead", A.Called + " ahead")
                {
                    Unit = stat.Unit,
                    Title = stats.Count > 1 ? stat.Title(window) : "",
                    Steps = stat.Steps(window),
                });
            }
        }
        Pace = new LineModel(p.Times, lanes[0].Series, Deaths: deaths, Kills: kills) { Lanes = lanes };
        Gaps = gaps;
    }

    // ---------------------------------------------------------- Battle Log

    void DrawTally(CompareSheet s)
    {
        var picked = TargetFilter.Picked.ToHashSet();
        Zerg.Rows.Sync(TallyRows, Ordered(s.Tally.Select(TallyAsLine), FightsSort), l => l.Key,
            l => new CompareRow(l.Key, CompareRowKind.Line) { Pressed = PressTally },
            (row, l) =>
            {
                Fill(row, l, null);
                row.Isolated = picked.Contains(l.Key);
                row.Dimmed = picked.Count > 0 && !row.Isolated;
            });
        AllMonsters.Cells = TallyAsLine(s.AllMonsters).Cells;
    }

    CompareLine TallyAsLine(TallyLine t) =>
        new(t.Name, t.Name, Core.RunSide.Both, "", "", "", 0, 0, 0, new Dictionary<string, Cell>(StringComparer.Ordinal)
        {
            ["kills"] = t.Kills, ["dps"] = IsHealing ? t.Hps : t.Dps, ["killTime"] = t.KillTime,
        });

    /// <summary>A kind of monster pressed: both runs cut to it; pressed again, let go.</summary>
    void PressTally(CompareRow row)
    {
        if (TargetFilter.Picked.Count == 1 && TargetFilter.Picked.Contains(row.Key)) TargetFilter.Reset();
        else TargetFilter.Set([row.Key]);
        Redraw();
    }

    // ---------------------------------------------------------- drill-down

    [ObservableProperty] private bool drillOpen;
    [ObservableProperty] private IReadOnlyList<BandItem> drillFigures = [];
    [ObservableProperty] private PairedHistogramModel? drillHistogram;
    /// <summary>The drill-down's table of figures: Hits, Accuracy, Min to Max, Std dev, Crit rate.</summary>
    [ObservableProperty] private IReadOnlyList<SpreadLine> drillLines = [];
    /// <summary>How the drill-down's chart cuts hits into columns: the
    /// Parse tab's drill-down's picker, one rule for damage and one for healing.</summary>
    public PairPick? DrillColumns => IsHealing ? host.HealingDrill.Columns : host.DamageDrill.Columns;
    [ObservableProperty] private string drillTitle = "";
    public PairPick DrillWhoA { get; private set; } = null!;
    public PairPick DrillWhatA { get; private set; } = null!;
    public PairPick DrillWhoB { get; private set; } = null!;
    public PairPick DrillWhatB { get; private set; } = null!;

    /// <summary>What the drill-down opened on, for Reset.</summary>
    CrossPair? drillFrom;
    /// <summary>The layout as the drill-down left it, and the panes it folded.</summary>
    SplitNode? foldedFor;
    string[] folded = [];

    void MakePicks()
    {
        DrillWhoA = new PairPick("Character in " + A.Called, () => WhoGroups(runB: false));
        DrillWhatA = new PairPick("Action in " + A.Called, () => WhatGroups(runB: false));
        DrillWhoB = new PairPick("Character in " + B.Called, () => WhoGroups(runB: true));
        DrillWhatB = new PairPick("Action in " + B.Called, () => WhatGroups(runB: true));
        OnPropertyChanged(nameof(DrillWhoA));
        OnPropertyChanged(nameof(DrillWhatA));
        OnPropertyChanged(nameof(DrillWhoB));
        OnPropertyChanged(nameof(DrillWhatB));
    }

    IReadOnlyList<PairGroup> WhoGroups(bool runB)
    {
        if (sheet is not { } s || drill is not { } d) return [];
        var on = runB ? d.KeyB : d.KeyA;
        var options = s.CharactersIn(runB, IsHealing).Select(who => new PairOption(s.Draw(who), "", who == on, () =>
        {
            // Another character: their biggest action, or the same one if they have it.
            var acts = s.ActionsIn(runB, who, IsHealing);
            var same = runB ? d.ActionB : d.ActionA;
            var act = acts.Any(x => x.Action == same) ? same : acts.FirstOrDefault().Action ?? same;
            SetDrill(runB ? d with { KeyB = who, ActionB = act } : d with { KeyA = who, ActionA = act });
        })).ToList();
        return [new PairGroup(RunName(runB), null, options)];
    }

    IReadOnlyList<PairGroup> WhatGroups(bool runB)
    {
        if (sheet is not { } s || drill is not { } d) return [];
        var who = runB ? d.KeyB : d.KeyA;
        var on = runB ? d.ActionB : d.ActionA;
        var options = s.ActionsIn(runB, who, IsHealing).Select(x => new PairOption(x.Action, Format.Int(x.Count), x.Action == on,
            () => SetDrill(runB ? d with { ActionB = x.Action } : d with { ActionA = x.Action }))).ToList();
        return [new PairGroup(s.Draw(who), null, options)];
    }

    void SetDrill(CrossPair p)
    {
        drill = p;
        // An end set to anything but the pressed action's is a pair, pinned
        // atop Actions; not one cut to a person, which no table's line is.
        if (drillFrom is { } from && p != from && p.On == null && !(p.KeyA == p.KeyB && p.ActionA == p.ActionB)) AddPair(p);
        if (sheet != null) DrawDrill(sheet);
    }

    void OpenDrill(CrossPair p, bool fromDeltas = false)
    {
        bool was = drill != null;
        drill = drillFrom = p;
        if (DrillWhoA == null) MakePicks();
        if (!was) FoldForDrill(true, fromDeltas);
        if (sheet != null) DrawDrill(sheet);
    }

    [RelayCommand]
    void CloseDrill()
    {
        if (drill == null) return;
        drill = drillFrom = null;
        FoldForDrill(false);
        DrillOpen = false;
        MarkDeltas();
    }

    /// <summary>B back to A's own action: the same action, the same (matched) character.</summary>
    [RelayCommand]
    void ResetDrill()
    {
        if (drill is not { } d) return;
        drill = drillFrom = new CrossPair(d.KeyA, d.ActionA, d.KeyA, d.ActionA, d.On);
        if (sheet != null) DrawDrill(sheet);
    }

    [RelayCommand]
    void SwapDrill()
    {
        if (drill is { } d) SetDrill(d.Swapped);
    }

    /// <summary>Opening a drill-down folds Deltas and the chart and unfolds
    /// the drill-down; closing it gives them back, unless the player has
    /// changed the arrangement in the meantime. Opened from Deltas, it folds
    /// every pane stacked with it but Deltas instead, so Deltas stays beside
    /// it and the distribution has the rest of the column.</summary>
    void FoldForDrill(bool open, bool fromDeltas = false)
    {
        var tree = host.CompareLayout;
        if (open)
        {
            var next = SplitTree.Fold(tree, PaneLayouts.CompareDrill, false);
            if (fromDeltas)
                folded = [.. SplitTree.Stacked(next, PaneLayouts.CompareDrill)
                             .Where(k => k != PaneLayouts.CompareDeltas && SplitTree.Leaf(next, k) is { Folded: false })];
            else
            {
                string[] keys = [PaneLayouts.CompareDeltas, PaneLayouts.ComparePace];
                folded = keys.All(k => SplitTree.Leaf(next, k) is { Folded: false }) ? keys : [];
            }
            foreach (var k in folded) next = SplitTree.Fold(next, k, true);
            host.Rearrange(PaneLayouts.CompareSection, next, "drill-down opened");
            foldedFor = folded.Length > 0 ? host.CompareLayout : null;
            return;
        }
        var back = SplitTree.Fold(tree, PaneLayouts.CompareDrill, true);
        if (foldedFor != null && tree == foldedFor)
            foreach (var k in folded) back = SplitTree.Fold(back, k, false);
        foldedFor = null;
        folded = [];
        host.Rearrange(PaneLayouts.CompareSection, back, "drill-down closed");
    }

    void DrawDrill(CompareSheet s)
    {
        if (drill is not { } d)
        {
            DrillOpen = false;
            return;
        }
        if (DrillWhoA == null) MakePicks();
        var m = s.Drill(d, IsHealing, host.RuleOf(IsHealing));
        DrillFigures = m.Figures.Select(f => new BandItem(f.Key, f.Label, f.Cell)).ToList();
        DrillHistogram = PairedHistogramModel.From(m.Spread, A.Called, B.Called, "side");
        DrillLines = m.Spread.Lines;
        // A heal on one person is named as the Healing section's drill-down names it.
        string on = d.On is { } who ? " on " + s.Draw(who) : "";
        DrillTitle = d.KeyA == d.KeyB && d.ActionA == d.ActionB ? s.Draw(d.KeyB) + " · " + d.ActionB + on : "";
        DrillWhoA!.Label = s.Draw(d.KeyA);
        DrillWhatA!.Label = d.ActionA + on;
        DrillWhoB!.Label = s.Draw(d.KeyB);
        DrillWhatB!.Label = d.ActionB + on;
        DrillOpen = true;
        MarkDeltas();
    }

    // ---------------------------------------------------------- live panel

    [ObservableProperty] private string liveClock = "";
    [ObservableProperty] private Cell liveParty = Cell.Blank;

    /// <summary>The live run's side, for the panel's header: the other's name.</summary>
    public string LiveAgainst => (B.IsLive ? A : B).Called;

    void DrawLive(CompareSheet s)
    {
        OnPropertyChanged(nameof(LiveAgainst));
        if (!IsLive)
        {
            LiveRows.Clear();
            return;
        }
        var live = B.IsLive ? B : A;
        LiveClock = live.Length;
        // The panel follows the mode, as its heading (RateWord) does: the
        // party's and each character's DPS, or the party's and each
        // healer's HPS. It reads B against A whichever side is live.
        var (rate, band, lines) = IsHealing ? ("hps", s.HealBand, s.Healers) : ("dps", s.DamageBand, s.Characters);
        LiveParty = band.Single(c => c.Key == rate).Cell;
        double leader = lines.Select(x => x[rate].ValueB ?? 0).DefaultIfEmpty(0).Max();
        Zerg.Rows.Sync(LiveRows, lines.ToList(), l => l.Key, l => new LiveRow(l.Key), (row, l) =>
        {
            row.Name = l.Label;
            row.Job = l.Job;
            row.Tag = l.Side switch { Core.RunSide.AOnly => "A only", Core.RunSide.BOnly => "B only", _ => "" };
            row.TagA = l.Side == Core.RunSide.AOnly;
            row.Rate = l[rate];
            var colour = ColourOf(s.Ids.GetValueOrDefault(l.Key), dark: true);
            row.Swatch = MainViewModel.Solid(colour);
            // In the character's colour, at the strength a strip over the game
            // allows it with the red and green of the change beside it.
            row.Shade = MainViewModel.Shade(colour, MainViewModel.ShadeOn.PanelCompare, dark: true);
            row.Fraction = leader > 0 ? Math.Clamp((l[rate].ValueB ?? 0) / leader, 0, 1) : 0;
            row.TickA = leader > 0 ? Math.Clamp((l[rate].ValueA ?? 0) / leader, 0, 1) : 0;
        });
    }
}

/// <summary>The Gap view's lines: B − A on the one clock, and what a side
/// ahead is called; a lane's, its stat's unit and title.</summary>
public sealed record GapModel(double[] Times, double[] Gap, string AheadB, string AheadA)
{
    public PlotUnit Unit { get; init; } = PlotUnit.Amount;
    /// <summary>The lane's stat, over it; "" with one lane.</summary>
    public string Title { get; init; } = "";
    /// <summary>Its stat steps (<see cref="PlotStat.Steps"/>), so the gap does too.</summary>
    public bool Steps { get; init; }
}
