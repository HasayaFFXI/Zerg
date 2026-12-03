namespace Zerg.Core;

/// <summary>A damage type, in the order Compare lists them.</summary>
public sealed record KindLabel(string Key, string Label);

/// <summary>The best single hit of a run.</summary>
public sealed record BestHit(double Max, string Who, string What);

/// <summary>Who stands behind a Compare row: the characters, and the job(s) they were on.</summary>
public sealed class Members
{
    public List<string> Names { get; set; } = [];
    public List<string> Jobs { get; set; } = [];
}

/// <summary>One run, measured: everything Compare draws of it.</summary>
public sealed class Measurement
{
    public ImportedParse Run { get; set; } = null!;
    /// <summary><c>actor</c> or <c>job</c>: what a row is.</summary>
    public string By { get; set; } = "actor";
    /// <summary>The counted rows, on the run's clock.</summary>
    public List<CombatEvent> Events { get; set; } = [];
    /// <summary>The same rows under the name their table row has: by job, each
    /// is its character's main job. What <see cref="Agg"/> was counted from.</summary>
    public List<CombatEvent> Rows { get; set; } = [];
    public Aggregate Agg { get; set; } = new();
    /// <summary>Every character's figures, whoever is isolated, of the
    /// targets and types isolated: what the Overview lists, as the Damage
    /// section's lists everyone (<see cref="Snapshot.Characters"/>). The
    /// same as <see cref="Agg"/> while no character is isolated.</summary>
    public Aggregate Everyone { get; set; } = new();
    /// <summary>Every character's rows under their row's name, of the types
    /// isolated, whatever target or character is: what the Overview's
    /// targets are grouped from (<see cref="Zerg.Core.TargetGroups"/>).</summary>
    public List<CombatEvent> Typed { get; set; } = [];
    /// <summary>The characters isolated, under their row's names; null for everyone.</summary>
    public IReadOnlySet<string>? Who { get; set; }
    /// <summary>Every character's deaths, isolated or not (<see cref="Kills"/>
    /// has only those of the characters isolated).</summary>
    public KillTotals AllDeaths { get; set; } = KillTotals.None;
    public OrderedDictionary<string, Members> Members { get; set; } = new(StringComparer.Ordinal);
    /// <summary>The run's clock, frozen at its Pause, in seconds.</summary>
    public double Duration { get; set; }
    public double Total { get; set; }
    /// <summary>Null while targets are isolated: no rate is given for a
    /// target (<see cref="Snapshot.Rate"/>).</summary>
    public double? Dps { get; set; }
    /// <summary>Only the damage dealt to some targets was counted.</summary>
    public bool Isolated { get; set; }
    public double? Accuracy { get; set; }
    public double? WsTotal { get; set; }
    public int WsCount { get; set; }
    public double? WsAvg { get; set; }
    public double? WsAcc { get; set; }
    public double? ScTotal { get; set; }
    public int ScCount { get; set; }
    /// <summary>Rows with any damage.</summary>
    public int Characters { get; set; }
    public BestHit? Best { get; set; }
    /// <summary>Damage by type (a pet's rows are one type, <c>pet</c>):
    /// every type, whichever are isolated.</summary>
    public OrderedDictionary<string, double> Kinds { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Damage by target name: every target, whichever are isolated.</summary>
    public OrderedDictionary<string, double> Targets { get; set; } = new(StringComparer.Ordinal);
    public HealTotals Heal { get; set; } = new();
    /// <summary>Every caster's healing, isolated or not, of the people healed
    /// and spells isolated: what the Overview's casters are (<see cref="Snapshot.Healers"/>).</summary>
    public HealTotals HealEveryone { get; set; } = new();
    /// <summary>The healing of the spells isolated, of every caster to every
    /// person healed: what the rows under the Overview's headings are read
    /// from (<see cref="Snapshot.HealGroups"/>).</summary>
    public HealTotals HealGroups { get; set; } = new();
    /// <summary>The buffs, removals and wards, and the enfeebles, of the
    /// casters isolated, over the same window as the heals, under the
    /// casters' row names (<see cref="Zerg.Core.Support"/>).</summary>
    public SupportTotals Support { get; set; } = SupportTotals.None;
    public SupportTotals Enfeebles { get; set; } = SupportTotals.None;
    /// <summary>Healing as time/amount points for the cumulative line (no pet heals).</summary>
    public List<CombatEvent> HealEvents { get; set; } = [];
    /// <summary>Every heal the run counts, pet heals included, under the name
    /// its table row has: by job, each is its healer's main job.</summary>
    public List<HealEvent> HealRows { get; set; } = [];
    /// <summary>Party healing by spell, pet heals included.</summary>
    public OrderedDictionary<string, double> HealSpells { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Party healing by who received it, pet heals included.</summary>
    public OrderedDictionary<string, double> HealTargets { get; set; } = new(StringComparer.Ordinal);
    /// <summary>The run's kills and the party's deaths (<see cref="Zerg.Core.Kills"/>).</summary>
    public KillTotals Kills { get; set; } = KillTotals.None;
    /// <summary>The kills of the targets isolated; every kill with none.</summary>
    public IReadOnlyList<Fight> Killed { get; set; } = [];
    /// <summary>Each character's delay samples, under the run's own names.</summary>
    public DelayTotals Delays { get; set; } = DelayTotals.None;
    /// <summary>Who stands behind each row's key in the run itself: a
    /// character matched with another run's is keyed by that run's name.</summary>
    public Dictionary<string, string> Original { get; set; } = new(StringComparer.Ordinal);
    /// <summary>The targets and types isolated, as <see cref="Targets.Only"/> gives them.</summary>
    public IReadOnlySet<string>? Only { get; set; }
    public IReadOnlySet<string>? OnlyTypes { get; set; }
    /// <summary>The session-clock time of the run's first counted hit, in ms:
    /// where its line starts on the cumulative chart's one clock.</summary>
    public double First { get; set; }
    /// <summary>The range the run was cut to, on its session clock as
    /// measured (<see cref="ClockRange.Measure"/>); null for the whole run,
    /// or for a range nothing of the run fell in (see <see cref="Ranged"/>).</summary>
    public ClockRange? Cut { get; set; }
    /// <summary>A range was asked for: the figures are of <see cref="Cut"/> alone.</summary>
    public bool Ranged { get; set; }
    /// <summary>The run's whole clock in seconds, whatever the range: where its line ends.</summary>
    public double WholeDuration { get; set; }
    /// <summary>The rows the cumulative chart draws: <see cref="Events"/>,
    /// but over the whole run. The chart stays whole under a range.</summary>
    public List<CombatEvent> LineEvents { get; set; } = [];
    /// <summary>The heal points the chart draws, over the whole run.</summary>
    public List<CombatEvent> LineHeals { get; set; } = [];
    /// <summary>The heals the chart's lanes are drawn from, over the whole
    /// run, of the casters, people and spells isolated, by their own names;
    /// and the overcure bases they are charged against.</summary>
    public List<HealEvent> LineHealRows { get; set; } = [];
    public Overcure? Overcure { get; set; }
    /// <summary>The kills and deaths the chart marks, over the whole run.</summary>
    public IReadOnlyList<Fight> LineKilled { get; set; } = [];
    public IReadOnlyList<PartyDeath> LineDeaths { get; set; } = [];
    /// <summary>False for the side of a comparison that holds no run yet.</summary>
    public bool Present { get; set; } = true;

    /// <summary>A row's delay in milliseconds, from its character's own
    /// samples; none by job.</summary>
    public double? DelayOf(string key) =>
        By == "job" ? null : Delays.Mean(Original.GetValueOrDefault(key, key), Only, OnlyTypes);

    /// <summary>How many times a row's characters died in the run, isolated or not.</summary>
    public int DeathsOf(string key) =>
        By == "job" && Members.TryGetValue(key, out var m) ? m.Names.Sum(AllDeaths.DeathsOf)
        : AllDeaths.DeathsOf(Original.GetValueOrDefault(key, key));

    /// <summary>A run that is not there: every figure a dash.</summary>
    public static Measurement Absent() => new() { Present = false, Run = null! };
}

/// <summary>A row present in either run; a side is null where the key was absent.</summary>
public sealed record Pair<T>(string Key, T? A, T? B) where T : class;

/// <summary>A summed figure for both runs (0 where absent).</summary>
public sealed record PairTotal(string Key, double A, double B);

/// <summary>Two measurements, lined up.</summary>
public sealed class CompareRows
{
    /// <summary>One per character (or job), nobody at zero on both sides, largest first.</summary>
    public List<Pair<ActorTotals>> Rows { get; set; } = [];
    /// <summary>The same of everyone, whoever is isolated (<see cref="Measurement.Everyone"/>):
    /// Overview's lines.</summary>
    public List<Pair<ActorTotals>> Everyone { get; set; } = [];
    public List<Pair<HealerTotals>> Heals { get; set; } = [];
    /// <summary>The same of every caster, isolated or not (<see cref="Measurement.HealEveryone"/>):
    /// Overview's lines.</summary>
    public List<Pair<HealerTotals>> HealEveryone { get; set; } = [];
    public List<PairTotal> HealSpells { get; set; } = [];
    public List<PairTotal> HealTargets { get; set; } = [];
}

/// <summary>A kill or a death on the cumulative chart: whose, and when on
/// its run's clock from the first hit, in ms.</summary>
public sealed record PaceMark(string Name, double At);

/// <summary>Both runs' running party total on one grid, each from its own
/// first hit. The shorter run is NaN past its own end.</summary>
public sealed class Pace
{
    public double[] Times { get; set; } = [];
    public double Step { get; set; }
    public double[] A { get; set; } = [];
    public double[] B { get; set; } = [];
    /// <summary>B − A at each time; NaN where either run has ended.</summary>
    public double[] Gap { get; set; } = [];
    public IReadOnlyList<PaceMark> KillsA { get; set; } = [];
    public IReadOnlyList<PaceMark> KillsB { get; set; } = [];
    public IReadOnlyList<PaceMark> DeathsA { get; set; } = [];
    public IReadOnlyList<PaceMark> DeathsB { get; set; } = [];
}

/// <summary>A histogram bin both runs share, [Lo, Hi): how many of each run's
/// hits fell in it.</summary>
public sealed record PairBin(double Lo, double Hi)
{
    public int A { get; set; }
    public int B { get; set; }
    /// <summary>It holds whole values, Lo to Hi − 1 (<see cref="Cut.Whole"/>).</summary>
    public bool Whole { get; init; }
}

/// <summary>One action of one row in both runs: each run's own hits, and the
/// two on one set of bins. A side is null where the run had no use of it.</summary>
public sealed class Spread
{
    public Distribution? A { get; set; }
    public Distribution? B { get; set; }
    public List<PairBin> Bins { get; set; } = [];
}

/// <summary>B against A: the difference, and that over A (null when A is zero
/// or either side has nothing to measure).</summary>
public sealed record Delta(double? D, double? Pct);

/// <summary>
/// Two exported parses → an A/B comparison.
///
/// <para>A run is an import, measured by exactly the <see cref="Counting.Filter"/>
/// and <see cref="Counting.Aggregate"/> the live view draws with, so a compared
/// figure is the figure Zerg prints when that file is imported. Nothing here
/// counts damage a second way; it only lines two answers up.</para>
///
/// <para>A is the baseline: every delta is B − A, every percentage that over A,
/// so a sign means the same thing in every cell.</para>
/// </summary>
public static class Compare
{
    public static readonly IReadOnlyList<KindLabel> KindLabels =
    [
        new("melee", "Melee"),
        new("ws", "Weaponskills"),
        new("skillchain", "Skillchains"),
        new("magic", "Magic"),
        new("pet", "Pet"),
        new("ability", "Job abilities"),
        new("ranged", "Ranged"),
        new("addl", "Additional effects"),
        new("reaction", "Counters & spikes"),
        new("mobtp", "Other"),
    ];

    public const string UnknownJob = Cast.UnknownJob;

    /// <summary>A character's main job in this run, or <see cref="UnknownJob"/>.
    /// Never borrowed from the other run: someone missing from the party table
    /// in one run was often on a different job in it.</summary>
    static string MainJob(Roster roster, string name)
    {
        return roster.JobOf(name) is { HasMain: true } j ? j.Main : UnknownJob;
    }

    static void Add(OrderedDictionary<string, double> map, string key, double v) =>
        map[key] = map.GetValueOrDefault(key) + v;

    /// <summary>
    /// One run, measured, under <paramref name="options"/> (all of them but
    /// <see cref="CompareOptions.Matches"/> and the scopes, which are each
    /// run's own and given apart). <see cref="CompareOptions.ByJob"/>
    /// re-actors every row onto its character's main job before the
    /// aggregate, so a job's accuracy, WS average and action breakdown are
    /// counted over its combined swings rather than averaged from
    /// per-character figures.
    ///
    /// <para><see cref="CompareOptions.Targets"/> isolates targets, by name, as
    /// <see cref="Tracker.Count"/> does: every damage figure is then of the
    /// damage dealt to those, but for <see cref="Measurement.Targets"/>,
    /// which goes on listing them all. Healing and the run's clock are as
    /// they were.</para>
    ///
    /// <para><see cref="CompareOptions.Types"/> isolates damage types the same way
    /// (<see cref="DamageTypes"/>), and <see cref="Measurement.Kinds"/> goes
    /// on listing them all. <b>Each list is of what the other filter
    /// leaves</b>: with a target isolated, the types are of the damage dealt
    /// to it; with a type isolated, the targets are of what that type dealt
    /// to each. A type takes no rate away.</para>
    ///
    /// <para><see cref="CompareOptions.Characters"/> are by the name their
    /// row has (after <paramref name="rename"/>). <see cref="CompareOptions.Range"/>
    /// is on the cumulative chart's one clock: milliseconds from the run's
    /// first counted hit (<see cref="Measurement.First"/>); every figure is
    /// then of that stretch alone, over its own clock, as a live section's
    /// range is (RULES.md, "A range on the Timeline"), and the chart's rows
    /// stay whole. <see cref="CompareOptions.Healers"/>,
    /// <see cref="CompareOptions.HealTargets"/> and <see cref="CompareOptions.Spells"/>
    /// are the healing's own: they cut no damage, as the characters cut no
    /// healing.</para>
    /// </summary>
    /// <param name="options">What the comparison is of; null for the whole run, everyone.</param>
    /// <param name="scope">One character of this run, by their own name, as
    /// the whole of it; null for the whole party.</param>
    /// <param name="rename">Characters of this run keyed by another name:
    /// a character matched with the other run's by hand ("Match with"), whose
    /// row is then the other's. Not by job.</param>
    public static Measurement Measure(ImportedParse run, CompareOptions? options = null, string? scope = null,
                                      IReadOnlyDictionary<string, string>? rename = null)
    {
        var o = options ?? new CompareOptions();
        bool skillchains = o.Skillchains, byJob = o.ByJob;
        var (targets, types, characters, range) = (o.Targets, o.Types, o.Characters, o.Range);
        var (healers, healed, spells) = (o.Healers, o.HealTargets, o.Spells);
        var roster = run.Source.Roster;
        var sn = run.Session;
        if (byJob) rename = null;
        string Key(string name) => rename != null && rename.TryGetValue(name, out var n) ? n : name;
        // The run's one character, when it is scoped to one: the whole of it.
        var mine = scope != null ? new HashSet<string>([scope], StringComparer.Ordinal) : null;
        var own = Own(characters, rename);
        if (mine != null)
            own = characters is { Count: > 0 } && !characters.Contains(Key(scope!)) ? NoOne : mine;

        var scoped = Counting.Filter(run.Source.Events,
            new FilterOptions { Session = sn, Roster = roster, Skillchains = skillchains, Characters = own });

        var only = Targets.Only(targets);
        var onlyTypes = Targets.Only(types);

        // The chart's rows, and its zero: the first hit of what it draws.
        var line = only != null || onlyTypes != null
            ? Counting.Filter(scoped, new FilterOptions { Targets = only, Types = onlyTypes }) : scoped;
        double first = double.PositiveInfinity;
        foreach (var e in line) if (e.Hit && e.Dmg > 0) { first = e.T; break; }
        if (double.IsInfinity(first)) first = 0;

        // The export's own clock, frozen at its Pause: the fixed denominator
        // the exporter was looking at.
        var wholeSecs = sn.Elapsed(sn.PausedAt) / 1000;
        var secs = wholeSecs;

        // A range on the chart's clock is on this run's session clock from
        // its zero, measured over every row the run counts, whoever is
        // isolated or scoped, as a live section's range is: its clock runs
        // from the first row in it to the last. Nothing in it, nothing counts.
        ClockRange? cut = null;
        if (range is not null)
        {
            var everyone = Counting.Filter(run.Source.Events, new FilterOptions { Session = sn, Roster = roster, Skillchains = skillchains });
            cut = ClockRange.Measure(new ClockRange(first + range.From, first + range.To), everyone);
            scoped = ClockRange.Within(scoped, cut);
            secs = (cut?.Length ?? 0) / 1000;
        }

        // By target and by type over every landed row, each before its own
        // filter and after the other's. Unfolded is right: both only sum,
        // and an area attack's damage belongs to each target.
        var targetRows = onlyTypes != null ? Counting.Filter(scoped, new FilterOptions { Types = onlyTypes }) : scoped;
        var byTarget = Targets.Totals(targetRows);
        var kinds = DamageTypes.Totals(only != null ? Counting.Filter(scoped, new FilterOptions { Targets = only }) : scoped);

        // Everyone's rows, whoever is isolated (the run's one character, if
        // it is scoped to one): the Overview lists every character as the
        // Damage section's does, and groups them by target, of the types
        // isolated, whatever target is.
        bool someone = characters is { Count: > 0 };
        var all = scoped;
        if (someone)
        {
            all = Counting.Filter(run.Source.Events,
                new FilterOptions { Session = sn, Roster = roster, Skillchains = skillchains, Characters = mine });
            if (range is not null) all = ClockRange.Within(all, cut);
        }
        var typed = onlyTypes != null ? Counting.Filter(all, new FilterOptions { Types = onlyTypes }) : all;
        var everyoneRows = only != null ? Counting.Filter(typed, new FilterOptions { Targets = only }) : typed;
        if (only != null || onlyTypes != null)
            scoped = Counting.Filter(scoped, new FilterOptions { Targets = only, Types = onlyTypes });

        var original = new Dictionary<string, string>(StringComparer.Ordinal);
        var members = new OrderedDictionary<string, Members>(StringComparer.Ordinal);
        void Note(string key, string name)
        {
            if (!members.TryGetValue(key, out var m)) members[key] = m = new Members();
            if (!m.Names.Contains(name)) m.Names.Add(name);
            var lab = roster.JobLabel(name);
            if (lab.Length > 0 && !m.Jobs.Contains(lab)) m.Jobs.Add(lab);
        }

        // Each row under the name its table row has: by job, its
        // character's main job; matched by hand, the other run's name.
        Func<CombatEvent, CombatEvent>? rekey = byJob
            ? e =>
            {
                var key = MainJob(roster, e.Actor);
                Note(key, e.Actor);
                return e with { Actor = key };
            }
            : rename is { Count: > 0 }
                ? e =>
                {
                    var key = Key(e.Actor);
                    Note(key, e.Actor);
                    original[key] = e.Actor;
                    return key == e.Actor ? e : e with { Actor = key };
                }
                : null;
        List<CombatEvent> Keyed(List<CombatEvent> list)
        {
            if (rekey != null) return list.Select(rekey).ToList();
            foreach (var e in list) Note(e.Actor, e.Actor);
            return list;
        }

        // Typed first: everyone is noted in the order they first acted,
        // whoever is isolated.
        var typedRows = Keyed(typed);
        var rows = ReferenceEquals(scoped, typed) ? typedRows : Keyed(scoped);
        if (rekey != null && !byJob) scoped = rows;
        var everyRows = ReferenceEquals(everyoneRows, scoped) ? rows
                      : ReferenceEquals(everyoneRows, typed) ? typedRows : Keyed(everyoneRows);

        var agg = Counting.Aggregate(rows, secs);
        var everyAgg = ReferenceEquals(everyRows, rows) ? agg : Counting.Aggregate(everyRows, secs);
        IReadOnlySet<string>? who = null;
        if (someone)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in rows) keys.Add(e.Actor);
            if (!byJob) keys.UnionWith(characters!);
            who = keys;
        }

        // Healing over the same window, of the casters, the people healed and
        // the spells isolated, as the Healing section counts them: its own
        // three filters cut the heals alone, and the characters, targets and
        // types isolated cut the damage alone (RULES.md, "Compare").
        // Re-keyed by job, or matched by hand, the same way.
        var healWho = Own(healers, rename) is { Count: > 0 } hw ? hw : null;
        if (scope != null && healers is { Count: > 0 } && !healers.Contains(Key(scope))) healWho = NoOne;
        var healTo = Own(healed, rename) is { Count: > 0 } ht ? ht : null;
        var onlySpells = Targets.Only(spells);
        var wholeHeals = Healing.Filter(run.Source.Heals, new FilterOptions { Session = sn, Roster = roster });
        var baseHeals = mine == null ? wholeHeals
            : Healing.Filter(run.Source.Heals, new FilterOptions { Session = sn, Roster = roster, Characters = mine });
        // Overcure's bases, learned from the run's whole session as the
        // Healing section learns them: whoever is isolated, each heal is
        // charged against its own caster's.
        var overcure = Overcure.Fit(wholeHeals);
        var wholeOvercure = overcure;
        bool Keep(HealEvent h, bool who, bool to, bool spell) =>
            (!who || healWho == null || healWho.Contains(h.Actor))
            && (!to || healTo == null || healTo.Contains(h.Target))
            && (!spell || onlySpells == null || onlySpells.Contains(h.Spell));
        // The chart's heal points are of the whole run; the figures, of the range.
        var lineHeals = new List<CombatEvent>();
        var lineHealRows = new List<HealEvent>();
        foreach (var h in baseHeals)
            if (Keep(h, true, true, true))
            {
                lineHeals.Add(new CombatEvent { T = h.T, Hit = true, Dmg = h.Hp });
                lineHealRows.Add(h);
            }
        var named = range is not null ? ClockRange.Within(baseHeals, cut) : baseHeals;
        var keyed = named;
        if (byJob)
        {
            keyed = named.Select(h =>
            {
                var key = MainJob(roster, h.Actor);
                Note(key, h.Actor);
                return h with { Actor = key };
            }).ToList();
        }
        else if (rename is { Count: > 0 })
        {
            keyed = named.Select(h =>
            {
                var key = Key(h.Actor);
                Note(key, h.Actor);
                original[key] = h.Actor;
                return key == h.Actor ? h : h with { Actor = key };
            }).ToList();
        }
        // Renamed (by job, or matched by hand), each heal keeps its caster's charge.
        if (!ReferenceEquals(named, keyed)) overcure = overcure.Renamed(named, keyed);
        // The heals each filter leaves, asked of their own names and handed
        // on under their rows' names.
        List<HealEvent> Kept(bool who, bool to, bool spell)
        {
            if ((!who || healWho == null) && (!to || healTo == null) && (!spell || onlySpells == null)) return keyed;
            var list = new List<HealEvent>();
            for (int i = 0; i < named.Count; i++)
                if (Keep(named[i], who, to, spell)) list.Add(keyed[i]);
            return list;
        }
        var hl = Kept(true, true, true);
        // A cast's MP is shared among everyone it reached, isolated or not.
        var reach = healTo != null ? keyed : null;
        var heal = Healing.Totals(hl, overcure, reach);
        // Each list before its own filter and after the others', as the
        // Healing section's: every caster at every person healed, of the
        // spells isolated, for the rows under the Overview's headings; the
        // casters (isolated or not) of the people and spells isolated.
        bool healIsolated = healWho != null || healTo != null;
        var healGroups = !healIsolated ? heal : Healing.Totals(Kept(false, false, true), overcure);
        var healEveryone = healWho == null ? heal
            : healTo == null ? healGroups
            : Healing.Totals(Kept(false, true, true), overcure, reach);

        // Support and enfeebles as the Healing section counts them: of the
        // casters isolated, over the range, whoever was healed or with what.
        SupportTotals SupportOf(List<CombatEvent> source)
        {
            var list = Zerg.Core.Support.Filter(source, new FilterOptions { Session = sn, Roster = roster, Characters = mine });
            if (range is not null) list = ClockRange.Within(list, cut);
            var kept = new List<CombatEvent>(list.Count);
            foreach (var e in list)
                if (healWho == null || healWho.Contains(e.Actor)) kept.Add(rekey != null ? rekey(e) : e);
            return Zerg.Core.Support.Totals(kept);
        }
        var support = SupportOf(run.Source.Support);
        var enfeebles = SupportOf(run.Source.Enfeebles);

        // For Healing mode: the cumulative line; and party healing by
        // receiver (of the casters and spells isolated) and by spell (of
        // the casters and people healed isolated), pet heals included in
        // all three as in the Healing column.
        var healEvents = new List<CombatEvent>();
        foreach (var h in hl) healEvents.Add(new CombatEvent { T = h.T, Hit = true, Dmg = h.Hp });
        var healSpells = new OrderedDictionary<string, double>(StringComparer.Ordinal);
        var healTargets = new OrderedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var h in Kept(true, false, true)) Add(healTargets, h.Target, h.Hp);
        foreach (var h in Kept(true, true, false)) Add(healSpells, h.Spell, h.Hp);

        // The party's figures are the Party line's (Aggregate.Party), summed
        // from the same per-character splits: they agree with the table by
        // construction.
        var party = agg.Party;
        var wholeKills = Zerg.Core.Kills.Count(run.Source, sn, own, skillchains);
        // A kill is in the range when its killing blow is, a death when its time is.
        var kills = wholeKills.Within(cut, whole: range is null);
        var allDeaths = !someone ? kills
            : Zerg.Core.Kills.Count(run.Source, sn, mine, skillchains)
                .Within(cut, whole: range is null);
        IReadOnlyList<Fight> Killed(KillTotals k) => only != null ? k.Fights.Where(f => only.Contains(f.Target)).ToList() : k.Fights;
        // A delay sample is in it when both its rounds are.
        var delays = byJob ? DelayTotals.None : Zerg.Core.Delays.Count(run.Source, sn);
        if (range is not null) delays = delays.Within(sn, cut);

        return new Measurement
        {
            Run = run,
            By = byJob ? "job" : "actor",
            Events = scoped,
            Rows = rows,
            Agg = agg,
            Everyone = everyAgg,
            Typed = typedRows,
            Who = who,
            AllDeaths = allDeaths,
            Members = members,
            Duration = secs,
            Total = agg.Total,
            Dps = only != null ? null : Counting.PerSecond(agg.Total, secs),
            Isolated = only != null,
            Accuracy = party.AutoAcc,
            WsTotal = party.WsTotal,
            WsCount = agg.Split.WsTries,
            WsAvg = party.WsAvg,
            WsAcc = party.WsAcc,
            ScTotal = party.ScTotal,
            ScCount = agg.Split.ScRows,
            Characters = agg.Actors.Count(a => a.Total > 0),
            Best = agg.Best,
            Kinds = kinds,
            Targets = byTarget,
            Heal = heal,
            HealEveryone = healEveryone,
            HealGroups = healGroups,
            Support = support,
            Enfeebles = enfeebles,
            HealEvents = healEvents,
            HealRows = hl,
            HealSpells = healSpells,
            HealTargets = healTargets,
            Kills = kills,
            Killed = Killed(kills),
            Delays = delays,
            Original = original,
            Only = only,
            OnlyTypes = onlyTypes,
            First = first,
            Cut = cut,
            Ranged = range is not null,
            WholeDuration = wholeSecs,
            LineEvents = line,
            LineHeals = lineHeals,
            LineHealRows = lineHealRows,
            Overcure = wholeOvercure,
            LineKilled = Killed(wholeKills),
            LineDeaths = wholeKills.Deaths,
        };
    }

    /// <summary>A set that holds no character's name: isolating it leaves nobody.</summary>
    static readonly IReadOnlySet<string> NoOne = new HashSet<string>(["\u0000"], StringComparer.Ordinal);

    /// <summary>The characters isolated, by the names this run has them
    /// under: a matched character's other name stands for them.</summary>
    static IReadOnlySet<string>? Own(IReadOnlySet<string>? characters, IReadOnlyDictionary<string, string>? rename)
    {
        if (characters is not { Count: > 0 } || rename is not { Count: > 0 }) return characters;
        var own = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in characters) if (!rename.ContainsKey(c)) own.Add(c);
        foreach (var (from, to) in rename) if (characters.Contains(to)) own.Add(from);
        return own.Count > 0 ? own : NoOne;
    }

    /// <summary>The keys of either map, A's first, each with what either side had.</summary>
    static List<(string Key, bool InA, T? A, bool InB, T? B)> PairUp<T>(
        OrderedDictionary<string, T> a, OrderedDictionary<string, T> b)
    {
        var keys = a.Keys.ToList();
        foreach (var k in b.Keys) if (!a.ContainsKey(k)) keys.Add(k);
        return keys.Select(k =>
        {
            bool inA = a.TryGetValue(k, out var va), inB = b.TryGetValue(k, out var vb);
            return (k, inA, va, inB, vb);
        }).ToList();
    }

    static OrderedDictionary<string, T> ByName<T>(IEnumerable<T> list, Func<T, string> name)
    {
        var m = new OrderedDictionary<string, T>(StringComparer.Ordinal);
        foreach (var x in list) m[name(x)] = x;
        return m;
    }

    static double Size(Bucket? x) => x?.Total ?? 0;
    static double Size(HealAction? x) => x?.Total ?? 0;
    /// <summary>Everything a healer put out, pet included: for ordering and the zero test.</summary>
    static double HealSize(HealerTotals? x) => x?.Total ?? 0;

    static List<Pair<T>> Pairs<T>(OrderedDictionary<string, T> a, OrderedDictionary<string, T> b) where T : class =>
        PairUp(a, b).Select(p => new Pair<T>(p.Key, p.A, p.B)).ToList();

    internal static List<PairTotal> Totals(OrderedDictionary<string, double> a, OrderedDictionary<string, double> b)
    {
        var list = PairUp(a, b).Select(p => new PairTotal(p.Key, p.A, p.B)).ToList();
        list.SortByDescending(x => Math.Max(x.A, x.B));
        return list;
    }

    /// <summary>Pieces of the healing under one name each (a spell, a person
    /// healed), each run's, largest first.</summary>
    internal static List<Pair<HealPart>> Parts(IReadOnlyList<HealPart> a, IReadOnlyList<HealPart> b)
    {
        var list = Pairs(ByName(a, x => x.Name), ByName(b, x => x.Name));
        list.SortByDescending(x => Math.Max(x.A?.Total ?? 0, x.B?.Total ?? 0));
        return list;
    }

    /// <summary>Two measurements → rows Compare can print.</summary>
    public static CompareRows Diff(Measurement ma, Measurement mb)
    {
        var rows = Pairs(ByName(ma.Agg.Actors, x => x.Name), ByName(mb.Agg.Actors, x => x.Name))
            .Where(r => Size(r.A) > 0 || Size(r.B) > 0).ToList();
        rows.SortByDescending(x => Math.Max(Size(x.A), Size(x.B)));
        var everyone = ReferenceEquals(ma.Everyone, ma.Agg) && ReferenceEquals(mb.Everyone, mb.Agg) ? rows
            : Pairs(ByName(ma.Everyone.Actors, x => x.Name), ByName(mb.Everyone.Actors, x => x.Name))
                .Where(r => Size(r.A) > 0 || Size(r.B) > 0).ToList();
        if (!ReferenceEquals(everyone, rows)) everyone.SortByDescending(x => Math.Max(Size(x.A), Size(x.B)));

        var heals = Pairs(ByName(ma.Heal.Actors, x => x.Name), ByName(mb.Heal.Actors, x => x.Name))
            .Where(r => HealSize(r.A) > 0 || HealSize(r.B) > 0).ToList();
        heals.SortByDescending(x => Math.Max(HealSize(x.A), HealSize(x.B)));
        var healEveryone = ReferenceEquals(ma.HealEveryone, ma.Heal) && ReferenceEquals(mb.HealEveryone, mb.Heal) ? heals
            : Pairs(ByName(ma.HealEveryone.Actors, x => x.Name), ByName(mb.HealEveryone.Actors, x => x.Name))
                .Where(r => HealSize(r.A) > 0 || HealSize(r.B) > 0).ToList();
        if (!ReferenceEquals(healEveryone, heals)) healEveryone.SortByDescending(x => Math.Max(HealSize(x.A), HealSize(x.B)));

        return new CompareRows
        {
            Rows = rows, Heals = heals,
            Everyone = everyone, HealEveryone = healEveryone,
            HealSpells = Totals(ma.HealSpells, mb.HealSpells),
            HealTargets = Totals(ma.HealTargets, mb.HealTargets),
        };
    }

    /// <summary>
    /// One row's actions, paired, largest first. Only actions that did damage in
    /// at least one run: an Erase or a resisted Stun reaches the aggregate by
    /// being used, and a row of dashes for it is noise. An action that did
    /// damage in one run and none in the other stays; that zero is the news.
    /// </summary>
    public static List<Pair<ActionTotals>> Actions(Pair<ActorTotals> row)
    {
        var la = row.A != null ? ByName(row.A.ActionList, x => x.Name) : new(StringComparer.Ordinal);
        var lb = row.B != null ? ByName(row.B.ActionList, x => x.Name) : new(StringComparer.Ordinal);
        var list = Pairs(la, lb).Where(x => Size(x.A) > 0 || Size(x.B) > 0).ToList();
        list.SortByDescending(x => Math.Max(Size(x.A), Size(x.B)));
        return list;
    }

    /// <summary>
    /// One action of one row, as each run hit with it, on bins the two share so
    /// a column of A's stands beside the column of B's for the same damage.
    /// Each run's hits are <see cref="Counting.Distribution"/>'s, so its figures
    /// are the ones that file's own drill-down prints.
    ///
    /// <para>The bins run from the smallest hit of either run to the largest.
    /// Their width is the finer of the two runs' own Freedman–Diaconis widths:
    /// the wider would flatten the tighter run into a column or two. Cut by
    /// <paramref name="rule"/> as one histogram is (<see cref="Cut.Of"/>), to
    /// fewer columns than a single histogram's (<see cref="Cut.MostPaired"/>),
    /// because every bin holds two columns.</para>
    /// </summary>
    public static Spread Spread(Measurement ma, Measurement mb, string key, string action, Binning rule = Binning.Even) =>
        Spread(ma, mb, key, action, key, action, rule);

    /// <summary>
    /// The same for two actions that need not be one: A's action of one row
    /// against B's of the same row or another ("Tachi: Shoha in A against
    /// Tachi: Jinpu in B", or one character against another). Binned as one
    /// action of both runs is.
    /// </summary>
    public static Spread Spread(Measurement ma, Measurement mb, string keyA, string actionA, string keyB, string actionB,
                                Binning rule = Binning.Even)
    {
        Distribution? Of(Measurement m, string key, string action)
        {
            var d = Counting.Distribution(m.Rows, key, action, rule);
            return d.Swings > 0 ? d : null;
        }
        return Shared(Of(ma, keyA, actionA), Of(mb, keyB, actionB), rule);
    }

    /// <summary>
    /// The same for one heal of one healer: what each cast healed, summed over
    /// everyone it reached, so a Curaga on five is one figure, as it is in a
    /// file's own heal drill-down. A pet's heals are under the pet's name. A
    /// cure on a full target is a cast that healed 0, in the first bin.
    /// </summary>
    public static Spread HealSpread(Measurement ma, Measurement mb, string key, string action, Binning rule = Binning.Even) =>
        HealSpread(ma, mb, key, action, key, action, rule);

    /// <summary>The same for two heals that need not be one, as <see cref="Spread(Measurement, Measurement, string, string, string, string, Binning)"/>;
    /// with <paramref name="on"/>, each cast then what it healed that one
    /// person, as the Healing section's drill-down of a heal on one person.</summary>
    public static Spread HealSpread(Measurement ma, Measurement mb, string keyA, string actionA, string keyB,
                                    string actionB, Binning rule = Binning.Even, string? on = null)
    {
        Distribution? Of(Measurement m, string key, string action)
        {
            var d = Healing.Distribution(m.HealRows, key, action, on, rule);
            return d.Swings > 0 ? d : null;
        }
        return Shared(Of(ma, keyA, actionA), Of(mb, keyB, actionB), rule);
    }

    /// <summary>
    /// Two distributions on one set of bins, whatever they are of: one action
    /// in two runs, two actions of one run, two characters' actions. The live
    /// sections' drill-down puts two actions of one session side by side with
    /// this, so a pair there is binned as a pair here is.
    /// </summary>
    public static Spread Shared(Distribution? a, Distribution? b, Binning rule = Binning.Even)
    {
        var spread = new Spread { A = a, B = b };

        double min = double.PositiveInfinity, max = double.NegativeInfinity, width = 0;
        int most = 0;
        foreach (var d in new[] { a, b })
        {
            if (d == null || d.Count == 0) continue;
            (min, max, most) = (Math.Min(min, d.Min), Math.Max(max, d.Max), Math.Max(most, d.Count));
            var w = Counting.BinWidth(d.Q1, d.Q3, d.Count);
            if (w > 0 && (width == 0 || w < width)) width = w;
        }
        if (most == 0) return spread;

        if (max > min)
        {
            var cut = Cut.Of(rule, min, max, width, most, Cut.MostPaired(rule));
            for (int i = 0; i < cut.Count; i++) spread.Bins.Add(new PairBin(cut.LoOf(i), cut.HiOf(i)) { Whole = cut.Whole });
            if (a != null) foreach (var v in a.Sorted) spread.Bins[cut.At(v)].A++;
            if (b != null) foreach (var v in b.Sorted) spread.Bins[cut.At(v)].B++;
        }
        else
        {
            // Every hit of both runs identical.
            spread.Bins.Add(new PairBin(min, min) { A = a?.Count ?? 0, B = b?.Count ?? 0 });
        }
        return spread;
    }

    /// <summary>One healer's heals, paired by name, largest first.</summary>
    public static List<Pair<HealAction>> HealActions(Pair<HealerTotals> row)
    {
        var la = row.A != null ? ByName(row.A.ActionList, x => x.Name) : new(StringComparer.Ordinal);
        var lb = row.B != null ? ByName(row.B.ActionList, x => x.Name) : new(StringComparer.Ordinal);
        var list = Pairs(la, lb);
        list.SortByDescending(x => Math.Max(Size(x.A), Size(x.B)));
        return list;
    }

    /// <summary>
    /// Both runs' running party total on one grid, so a crosshair reads both at
    /// the same elapsed instant ("where was each run at minute forty"). The grid
    /// runs to the longer run's clock; the shorter run is NaN past its own end
    /// rather than carried flat, because a flat line would claim it was still
    /// being measured, and the chart lifts the pen on NaN.
    /// <paramref name="healing"/> draws the heal points instead of the damage rows.
    /// With <paramref name="zoom"/>, the range the charts are zoomed into,
    /// the grid is finer, so the view gets as many points (<see cref="Charts.Zoom.Points"/>),
    /// and every hit of either run in view is a sample of its own (up to
    /// <see cref="TimeGrid.MostEvents"/>), so a line steps at each hit's time.
    /// </summary>
    public static Pace Pace(Measurement ma, Measurement mb, bool healing = false, int maxPoints = 0, ClockRange? zoom = null)
    {
        if (maxPoints == 0) maxPoints = 400;
        // Each run on its own clock from its first hit: two pulls line up
        // however long each party stood about before the first swing. The
        // whole run, whatever range its figures were cut to.
        static double Span(Measurement m) => m.Present ? Math.Max(0, m.WholeDuration * 1000 - m.First) : 0;
        var end = Math.Max(Span(ma), Span(mb));
        if (end <= 0 || double.IsNaN(end)) end = 1000;
        maxPoints = Charts.Zoom.Points(end, zoom, maxPoints);
        var step = Math.Max(1000, Math.Ceiling(end / maxPoints / 1000) * 1000);
        var even = (int)Math.Ceiling(end / step) + 1;
        var times = new double[even];
        for (int i = 0; i < even; i++) times[i] = Math.Min(i * step, end);
        if (Charts.Zoom.View(zoom, 0, end) is { } view)
        {
            // Each hit in view, on its run's clock, a sample of its own.
            var seen = new HashSet<double>();
            foreach (var m in new[] { ma, mb })
                if (m.Present)
                    foreach (var e in healing ? m.LineHeals : m.LineEvents)
                    {
                        double t = e.T - m.First;
                        if (t >= view.From && t <= view.To && e.Hit && e.Dmg != 0 && seen.Add(t) && seen.Count > TimeGrid.MostEvents) break;
                    }
            if (seen.Count is > 0 and <= TimeGrid.MostEvents)
            {
                seen.UnionWith(times);
                times = [.. seen.Order()];
            }
        }
        int n = times.Length;

        double[] Line(Measurement m)
        {
            var v = new double[n];
            if (!m.Present) { Array.Fill(v, double.NaN); return v; }
            var stop = Span(m);
            foreach (var e in healing ? m.LineHeals : m.LineEvents)
            {
                if (!e.Hit || e.Dmg == 0 || double.IsNaN(e.Dmg)) continue;
                // Into the first sample at or after the hit, so a sample reads
                // the damage done by that instant, never a hit still to come.
                int bin = Array.BinarySearch(times, e.T - m.First);
                v[Math.Clamp(bin < 0 ? ~bin : bin, 0, n - 1)] += e.Dmg;
            }
            double run = 0;
            for (int j = 0; j < n; j++)
            {
                run += v[j];
                // A sample belongs to the run while the bin it closes began
                // before the run's end: the bin that holds the end is drawn.
                v[j] = Begun(times, j, stop) ? run : double.NaN;
            }
            return v;
        }

        static List<PaceMark> Kills(Measurement m) =>
            m.Present ? m.LineKilled.Where(f => f.At >= m.First).Select(f => new PaceMark(f.Target, f.At - m.First)).ToList() : [];
        static List<PaceMark> Deaths(Measurement m) =>
            m.Present ? m.LineDeaths.Where(d => d.At >= m.First).Select(d => new PaceMark(d.Name, d.At - m.First)).ToList() : [];
        var (a, b) = (Line(ma), Line(mb));
        var gap = new double[n];
        for (int i = 0; i < n; i++) gap[i] = double.IsFinite(a[i]) && double.IsFinite(b[i]) ? b[i] - a[i] : double.NaN;
        return new Pace
        {
            Times = times, Step = step, A = a, B = b, Gap = gap,
            KillsA = Kills(ma), KillsB = Kills(mb), DeathsA = Deaths(ma), DeathsB = Deaths(mb),
        };
    }

    /// <summary>The bin sample <paramref name="j"/> closes began before a
    /// run's end (<paramref name="stop"/>), so the sample is the run's.</summary>
    static bool Begun(double[] times, int j, double stop) => j == 0 || times[j - 1] < stop;

    /// <summary>
    /// One run's line of <paramref name="stat"/> on the cumulative chart's
    /// grid (<paramref name="pace"/>), the party's, for a Timeline lane
    /// (RULES.md, "Compare"): counted by the Parse tab's rules
    /// (<see cref="Plot"/>) over the rows the chart is drawn from, a value
    /// per sample of everything up to that sample's time on the run's own
    /// clock from its first hit, as the running total is; NaN past the
    /// run's end. <paramref name="window"/> in seconds, 0 for to date.
    /// </summary>
    public static double[] Lane(Measurement m, PlotStat stat, int window, Pace pace, bool healing)
    {
        int n = pace.Times.Length;
        var v = new double[n];
        Array.Fill(v, double.NaN);
        if (!m.Present || n == 0) return v;
        double step = pace.Step > 0 ? pace.Step : 1000, stop = Math.Max(0, m.WholeDuration * 1000 - m.First);
        // Bin j holds what came after the sample before it and up to sample
        // j's time, an event on it included, as the running total puts it
        // (the first hit in bin 0). A rate to date runs from the first hit (T0).
        // The sample past the run's end, the run's last, reaches only to its
        // end, so its rate is the table's; still rising, as the ones before it
        // stand before the end.
        var times = new double[n];
        for (int i = 0; i < n; i++)
            times[i] = m.First + (pace.Times[i] > stop && Begun(pace.Times, i, stop) ? stop : pace.Times[i]);
        var grid = new TimeGrid
        {
            Times = times, Step = step, T0 = m.First, T1 = m.First + Math.Max(stop, step), Bins = n, TEvent = m.First + stop,
        };
        Tally tally;
        if (stat.PartyOnly) tally = Plot.Kills(m.LineKilled.Select(f => f.At), grid);
        else
        {
            var by = healing ? Plot.Healing(stat, m.LineHealRows, grid, byTarget: false, m.Overcure)
                             : Plot.Damage(stat, m.LineEvents, grid);
            tally = Tally.Sum(by.Values, grid.Bins);
        }
        var line = Plot.Line(stat, tally, grid, window);
        for (int j = 0; j < n; j++)
            v[j] = Begun(pace.Times, j, stop) ? line[j] : double.NaN;
        return v;
    }

    public static Delta Delta(double? a, double? b)
    {
        if (a is not double x || b is not double y) return new Delta(null, null);
        return new Delta(y - x, x != 0 && !double.IsNaN(x) ? (y - x) / Math.Abs(x) : null);
    }
}
