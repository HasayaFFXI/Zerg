namespace Zerg.Core;

/// <summary>Which rows count, and how they are scoped.</summary>
public sealed class FilterOptions
{
    /// <summary>Puts survivors on this session's clock and drops everything it
    /// does not cover. Null: rows pass with their wall clock, which a second,
    /// re-scoping pass over already-converted rows relies on.</summary>
    public Session? Session { get; init; }
    /// <summary>Drops every row whose actor is a monster. Null: no such drop.</summary>
    public Roster? Roster { get; init; }
    /// <summary>Only rows of one of these characters, by the credited name
    /// (<see cref="Counting.Counts"/>). Null or empty: every character.</summary>
    public IReadOnlySet<string>? Characters { get; init; }
    /// <summary>False drops skillchain rows entirely.</summary>
    public bool Skillchains { get; init; } = true;
    /// <summary>Only rows at one of these targets, by name
    /// (<see cref="Zerg.Core.Targets"/>). Null or empty: every target.</summary>
    public IReadOnlySet<string>? Targets { get; init; }
    /// <summary>Only rows of one of these damage types
    /// (<see cref="DamageTypes.Of"/>). Null or empty: every type.</summary>
    public IReadOnlySet<string>? Types { get; init; }
    /// <summary>Heals only: only heals of one of these spells, by
    /// <see cref="HealEvent.Spell"/>. Null or empty: every spell. (A heal's
    /// <see cref="Targets"/> is who it healed.)</summary>
    public IReadOnlySet<string>? Spells { get; init; }
    /// <summary>Only the rows of this one fight (<see cref="Fight.Holds"/>).
    /// Null: every fight.</summary>
    public Fight? Fight { get; init; }
}

/// <summary>
/// Damage rows → the numbers Zerg draws. No UI here: plain data in, plain data
/// out, and the input is never changed.
///
/// <para><b>Party damage only.</b> A monster's damage is never shown, totalled
/// or charted. Monsters' rows are still read and kept, so the list stays true
/// to the file; they are dropped here, in one rule in one place.</para>
/// </summary>
public static class Counting
{
    /// <summary>A row that is an attempt at damage, hit or not.</summary>
    static bool IsCombat(CombatEvent e) => e.Kind != "defeat";

    /// <summary>
    /// A pet's damage is its owner's. The row names the master, so this is
    /// attribution, not a guess. The row is re-actored (rather than summed
    /// under the owner) because everything downstream keys on the actor, so
    /// this one rewrite is the whole change. The action keeps the pet's name as
    /// a prefix, so the owner's breakdown still separates the two: a
    /// beastmaster and their pet both swing an "Attack", and one average over
    /// both creatures would describe neither. <see cref="CombatEvent.By"/>
    /// keeps who swung.
    ///
    /// A copy, and idempotent: a second pass sees actor == owner and does nothing.
    /// </summary>
    public static CombatEvent Credit(CombatEvent e)
    {
        if (Credited(e.Owner, e.Actor, e.Pet) is not { } by) return e;
        return e with
        {
            Actor = e.Owner!,
            ActorKind = "player",   // the owner came out of a party slot
            By = by,
            Action = Credited(by, e.Action),
        };
    }

    /// <summary>Who acted for <paramref name="owner"/>, when a pet's row or
    /// heal is to be credited to them: the pet, by name; null when there is
    /// nothing to credit (no owner, or the row is the owner's already).
    /// Damage and healing are credited by this one rule.</summary>
    internal static string? Credited(string? owner, string actor, string? pet) =>
        string.IsNullOrEmpty(owner) || actor == owner ? null : !string.IsNullOrEmpty(pet) ? pet : actor;

    /// <summary>The action a credited row is listed under: the pet's name, then its own.</summary>
    internal static string Credited(string by, string action) => by + ": " + action;

    /// <summary>
    /// Every drop rule that is not about time, in one place: the credited row,
    /// or null if it does not count. <see cref="Filter"/> and
    /// <see cref="FirstCounted"/> both use it, so the clock can never start on
    /// a row that is then not drawn.
    /// </summary>
    /// <param name="targets">Isolated targets: a row at any other is not
    /// counted. Asked of the row, before its use is folded, so an area attack
    /// that reached an isolated target and two others is one use that dealt
    /// what it dealt to that one. The session's zero and its end are never
    /// asked with this: a clock belongs to the session, not to a target.</param>
    /// <param name="types">Isolated damage types: a row of any other is not
    /// counted. Asked of the row as the file has it, so a pet's row is the
    /// one type "pet" whoever it is credited to. No clock is asked with
    /// this either.</param>
    /// <param name="fight">One fight isolated: a row of any other is not
    /// counted. Asked of the row as the file has it, as a target is. With
    /// targets isolated too, a row of either counts: the fight is one more
    /// thing isolated beside them, as one more name would be.</param>
    /// <param name="characters">Isolated characters: a row of anyone else's
    /// is not counted. Asked of the credited name, so isolating an owner
    /// takes their pet too. No clock is asked with this either.</param>
    public static CombatEvent? Counted(CombatEvent e, Roster? roster,
                                       IReadOnlySet<string>? characters, bool skillchains,
                                       IReadOnlySet<string>? targets = null, IReadOnlySet<string>? types = null,
                                       Fight? fight = null)
    {
        if (!IsCombat(e)) return null;
        if (!skillchains && e.Kind == "skillchain") return null;
        bool named = targets is { Count: > 0 };
        if ((named || fight != null) && !(named && targets!.Contains(e.Target) || fight != null && fight.Holds(e)))
            return null;
        if (types is { Count: > 0 } && !types.Contains(DamageTypes.Of(e))) return null;
        // Asked of the row's own actor, so a pet is judged as the pet it is.
        if (roster != null && roster.IsMob(e.Actor)) return null;
        e = Credit(e);
        if (!Counts(characters, e.Actor)) return null;
        return e;
    }

    /// <summary>The character counts with these isolated: any of them, or
    /// anyone while none is. Damage, heals, support and deaths ask it alike.</summary>
    public static bool Counts(IReadOnlySet<string>? characters, string name) =>
        characters is not { Count: > 0 } || characters.Contains(name);

    /// <summary>
    /// The rows that count, credited, and (with a session) on its clock.
    ///
    /// <para>With a session this is the one place the clock changes: rows before
    /// the zero or inside a pause are dropped, and each survivor is copied with
    /// <c>T</c> moved from wall clock to milliseconds since the zero.
    /// Downstream there is no time of day left.
    /// A session with no zero yet (idle, or armed and waiting) selects nothing.</para>
    /// </summary>
    public static List<CombatEvent> Filter(IReadOnlyList<CombatEvent> events, FilterOptions? opts = null)
    {
        opts ??= new FilterOptions();
        var sn = opts.Session;
        // With nothing isolated nearly every row from the zero on is kept:
        // room for them all at once, not a list doubled a dozen times over.
        // The rows before the zero are the file's first (a session started
        // late in it), and the rows after an end its last (a replay cropped
        // to a range of a long file, at each step of a drag): counted off
        // from the back, those past the end passed over. A row a little out
        // of order only makes the guess a little off.
        bool most = opts.Characters is not { Count: > 0 } && opts.Targets is not { Count: > 0 }
                    && opts.Types is not { Count: > 0 } && opts.Fight == null;
        if (sn != null && sn.StartedAt == null) return [];
        int room = 0;
        if (most)
        {
            room = events.Count;
            if (sn?.StartedAt is double zero)
            {
                room = 0;
                double end = sn.EndedAt ?? double.PositiveInfinity;
                for (int i = events.Count - 1; i >= 0 && events[i].T >= zero; i--)
                    if (events[i].T <= end) room++;
            }
        }
        var output = new List<CombatEvent>(room);

        foreach (var row in events)
        {
            double? el = null;
            if (sn != null)
            {
                el = sn.At(row.T);
                if (el == null) continue;   // before the zero, or in a pause
            }
            var e = Counted(row, opts.Roster, opts.Characters, opts.Skillchains, opts.Targets, opts.Types, opts.Fight);
            if (e == null) continue;
            if (el is double t) e = e with { T = t };
            output.Add(e);
        }
        return output;
    }

    /// <summary>
    /// The zero an armed session is waiting for: the time of the first row at or
    /// after the Start press that would be counted, or null while none has.
    ///
    /// <para>"Would be counted" is the whole rule, the same test
    /// <see cref="Filter"/> applies: a monster's swing does not start the clock,
    /// nor does a skillchain with skillchains off. Asked without the
    /// characters, targets and types isolated: a clock belongs to the
    /// session, not to what the viewer is looking at in it.</para>
    ///
    /// <para>A miss starts the clock like any other swing. Waiting for damage to
    /// land would put every miss before it outside the session and drop them
    /// from accuracy, the very figure a run of whiffs should move.</para>
    /// </summary>
    public static double? FirstCounted(IReadOnlyList<CombatEvent> events, Session? sn, FilterOptions? opts = null)
    {
        if (sn?.ArmedAt is not double armed || sn.StartedAt != null) return null;
        opts ??= new FilterOptions();
        foreach (var e in events)
        {
            if (e.T < armed) continue;
            if (Counted(e, opts.Roster, null, opts.Skillchains) != null) return e.T;
        }
        return null;
    }

    /// <summary>
    /// Where a rate to date on the damage Timeline starts while targets or a
    /// fight are isolated: the party's first damage at any of them (whoever
    /// dealt it, of any type), or their first row when none did damage; null
    /// with nothing isolated, or nothing at them. One fight isolated is that
    /// monster's first hit; a name, the first hit at the first of its name.
    /// Asked of <paramref name="rows"/> on the session clock, every one
    /// counted, before the characters and types isolated cut them.
    /// </summary>
    public static double? FirstHit(IReadOnlyList<CombatEvent> rows, IReadOnlySet<string>? targets, Fight? fight)
    {
        bool named = targets is { Count: > 0 };
        if (!named && fight == null) return null;
        double hit = double.PositiveInfinity, any = double.PositiveInfinity;
        foreach (var e in rows)
        {
            if (!(named && targets!.Contains(e.Target) || fight != null && fight.Holds(e))) continue;
            if (e.T < any) any = e.T;
            if (e.Hit && e.Dmg > 0 && e.T < hit) hit = e.T;
        }
        return !double.IsPositiveInfinity(hit) ? hit : !double.IsPositiveInfinity(any) ? any : null;
    }

    /// <summary>
    /// An amount per second of <paramref name="seconds"/>; null for an amount
    /// over no time at all, which has no rate. A session runs from its first
    /// row to its last, so a pull of one swing is no time (Session.Snap).
    /// Nothing over no time is a rate of nothing.
    /// </summary>
    public static double? PerSecond(double total, double seconds) =>
        seconds > 0 ? total / seconds : total == 0 ? 0 : null;

    /// <summary>
    /// What a paused session's clock is snapped back to
    /// (<see cref="Session.Snap"/>): the time of the last row the session
    /// covers that would be counted, or null when there is none.
    ///
    /// <para>The same test as the zero's, from the other end: a monster's
    /// swing does not hold the clock open, and a miss does. A heal does not
    /// either, as it does not start one. Asked without the viewer's switches,
    /// though: the zero is latched once and stays, but an end worked out from
    /// the skillchain switch would move with it, and the file an export
    /// writes carries no filters to work it out from again.</para>
    /// </summary>
    public static double? LastCounted(IReadOnlyList<CombatEvent> events, Session sn, FilterOptions? opts = null)
    {
        opts ??= new FilterOptions();
        double? last = null;
        foreach (var e in events)
        {
            if (last is double t && e.T <= t) continue;
            if (sn.At(e.T) == null) continue;
            if (Counted(e, opts.Roster, null, opts.Skillchains) != null) last = e.T;
        }
        return last;
    }

    /// <summary>
    /// Rows → uses. One action is one use however many targets it reached, but
    /// it writes a row per target: unfolded, an AoE weaponskill on three mobs
    /// would count three hits, inflate the swing count accuracy divides by, and
    /// put the splash spread in the histogram.
    ///
    /// <para>The grouping is the addon's, from the packet's own target list.
    /// Damage sums; hit, crit and burst are "any" (a use that hit two targets
    /// and was evaded by a third is one landed hit). A use that reached several
    /// targets reports its target as "3 targets". Rows without a use pass
    /// through, and so does a single-target use, in effect.</para>
    ///
    /// <para>The invariant: folding moves counts, never damage.</para>
    /// </summary>
    public static List<CombatEvent> Collapse(IReadOnlyList<CombatEvent> events)
    {
        var output = new List<CombatEvent>();
        var byUse = new Dictionary<double, int>();   // use → index in output
        var targets = new Dictionary<int, List<string>>();

        foreach (var e in events)
        {
            if (e.Use is not double use) { output.Add(e); continue; }

            if (!byUse.TryGetValue(use, out var i))
            {
                byUse[use] = output.Count;
                targets[output.Count] = [e.Target];
                // A fresh use: who swung is not carried (By is dropped), as a
                // folded use is counted by actor and owner alone.
                output.Add(e with { By = null });
                continue;
            }

            var u = output[i];
            var list = targets[i];
            if (!list.Contains(e.Target)) list.Add(e.Target);
            output[i] = u with
            {
                Dmg = u.Dmg + e.Dmg,
                Hit = u.Hit || e.Hit,
                Crit = u.Crit || e.Crit,
                Burst = u.Burst || e.Burst,
                T = e.T < u.T ? e.T : u.T,   // the use happened when it was announced
            };
        }

        foreach (var (i, list) in targets)
        {
            var u = output[i];
            output[i] = list.Count > 1
                ? u with { Targets = list, Target = list.Count + " targets", TargetKind = "" }
                : u with { Targets = list };
        }
        return output;
    }

    /// <summary>
    /// <see cref="Collapse"/> without the copies: each use's figures, in the
    /// order its first row came, each beside that first row.
    /// </summary>
    internal static List<Use> Fold(IReadOnlyList<CombatEvent> events)
    {
        var output = new List<Use>(events.Count);
        // A use's rows come together, and uses are numbered in the order
        // they are made, so a row is nearly always of the last use or of one
        // newer than any yet: the map of every use to its place is made only
        // once a row is neither, and from then on asked for every row.
        Dictionary<double, int>? byUse = null;   // use → index in output
        double newest = double.NegativeInfinity;
        int last = -1;                           // the newest use's index
        foreach (var e in events)
        {
            if (e.Use is not double use) output.Add(new Use(e));
            else if (byUse == null && last >= 0 && use == newest) output[last] = output[last].With(e);
            else if (byUse == null && use > newest)
            {
                newest = use;
                last = output.Count;
                output.Add(new Use(e));
            }
            else
            {
                if (byUse == null)
                {
                    byUse = new Dictionary<double, int>(events.Count);
                    for (int k = 0; k < output.Count; k++)
                        if (output[k].Row.Use is double u) byUse[u] = k;
                }
                if (byUse.TryGetValue(use, out var i)) output[i] = output[i].With(e);
                else
                {
                    byUse[use] = output.Count;
                    output.Add(new Use(e));
                }
            }
        }
        return output;
    }

    const double MsgShadows = 31, MsgDodge = 32, MsgMobHeal = 373;

    /// <summary>
    /// Did it connect: the accuracy question. True a hit, false a miss, null not
    /// an attempt at all. Not the same question as <c>Hit</c>, which asks
    /// whether damage landed and feeds every total, average and histogram.
    /// <list type="bullet">
    /// <item>31, a shadow absorbed it: a hit, melee or ranged. The swing got
    /// through and a shadow took it.</item>
    /// <item>373, the swing healed the target: a hit, melee only.</item>
    /// <item>32, a perfect dodge: not an attempt, melee only.</item>
    /// </list>
    /// A weaponskill connects when it dealt damage, summed over its targets, so
    /// this takes a folded use. Everything else connects exactly when it hit.
    /// </summary>
    public static bool? Connects(CombatEvent e) => Connects(e.Kind, e.Dmg, e.Msg, e.Hit);

    internal static bool? Connects(string kind, double dmg, double msg, bool hit)
    {
        if (kind == "ws") return dmg > 0;
        if (kind is "melee" or "ranged")
        {
            if (msg == MsgShadows) return true;
            if (kind == "melee" && msg == MsgDodge) return null;
            if (kind == "melee" && msg == MsgMobHeal) return true;
        }
        return hit;
    }

    /// <summary>
    /// Per-character totals with a per-action breakdown inside each, counted per
    /// use.
    ///
    /// <para><paramref name="duration"/> is the session clock in seconds, and
    /// when given it divides every DPS here, the party's and each character's
    /// alike. One denominator is what makes the column add up, and a character
    /// who did nothing for a minute is one whose DPS fell, which is the question
    /// being asked. Without a duration each character's own first-to-last span
    /// is what their DPS divides by.</para>
    /// </summary>
    public static Aggregate Aggregate(IReadOnlyList<CombatEvent> events, double? duration = null)
    {
        // An ordered map keeps the characters in the order they first acted,
        // which is the order a tie keeps once they are sorted.
        var byActor = new OrderedDictionary<string, ActorTotals>(StringComparer.Ordinal);
        double tMin = double.PositiveInfinity, tMax = double.NegativeInfinity;

        foreach (var u in Fold(events))
        {
            var e = u.Row;
            if (!byActor.TryGetValue(e.Actor, out var a)) byActor[e.Actor] = a = new ActorTotals { Name = e.Actor };
            a.Add(u);
            a.Split.Add(u);

            if (!a.Actions.TryGetValue(e.Action, out var act))
                a.Actions[e.Action] = act = new ActionTotals { Name = e.Action, Kind = e.Kind };
            act.Add(u);
        }

        var actors = new List<ActorTotals>(byActor.Count);
        var party = new Split();
        double grand = 0;

        foreach (var a in byActor.Values)
        {
            a.Finish();
            a.ActionList = a.Actions.Values.ToList();
            foreach (var x in a.ActionList) x.Finish();
            a.ActionList.SortByDescending(x => x.Total);
            a.Duration = duration ?? ((a.Last ?? 0) - (a.First ?? 0)) / 1000;
            a.Dps = a.Duration > 0 ? a.Total / a.Duration : 0;
            a.FinishSplit();
            party.Add(a.Split);
            grand += a.Total;
            if (a.First is double f && f < tMin) tMin = f;
            if (a.Last is double l && l > tMax) tMax = l;
            actors.Add(a);
        }

        actors.SortByDescending(x => x.Total);
        foreach (var a in actors)
            a.Share = grand != 0 && !double.IsNaN(grand) ? a.Total / grand : 0;

        return new Aggregate
        {
            Actors = actors,
            Total = grand,
            Duration = duration ?? (double.IsPositiveInfinity(tMin) ? 0 : (tMax - tMin) / 1000),
            Split = party,
            Party = party.Figures(grand),
        };
    }

    /// <summary>
    /// The split columns of the damage dealt to each target, by name: for
    /// each, what the Party line under the per-character table reads with
    /// that target alone isolated (<see cref="Aggregate"/>'s <c>Party</c>),
    /// the By target table's Acc, WS Avg and WS %. A row is asked its target
    /// before its use is folded, as isolating asks it, so a weaponskill that
    /// reached three targets is one use at each, of what it dealt to that
    /// one. Rows that name no target are under "".
    /// </summary>
    public static Dictionary<string, SplitFigures> ByTarget(IReadOnlyList<CombatEvent> events)
    {
        var rows = new Dictionary<string, List<CombatEvent>>(StringComparer.Ordinal);
        foreach (var e in events)
        {
            if (!rows.TryGetValue(e.Target, out var list)) rows[e.Target] = list = [];
            list.Add(e);
        }
        var figures = new Dictionary<string, SplitFigures>(rows.Count, StringComparer.Ordinal);
        foreach (var (name, list) in rows)
        {
            var split = new Split();
            double total = 0;
            foreach (var u in Fold(list))
            {
                split.Add(u);
                if (u.Hit) total += u.Dmg;
            }
            figures[name] = split.Figures(total);
        }
        return figures;
    }

    /// <summary>
    /// Who dealt damage, by name, largest first: the order of
    /// <see cref="Aggregate"/>'s characters, and nothing else of it. Counted
    /// as it counts (per use, a use that landed anywhere dealing all it
    /// dealt), so the two cannot disagree on who comes first.
    /// </summary>
    public static List<string> Ranked(IReadOnlyList<CombatEvent> events)
    {
        var totals = new OrderedDictionary<string, double>(StringComparer.Ordinal);
        var uses = new Dictionary<double, (string Actor, double Dmg, bool Hit)>();
        foreach (var e in events)
        {
            if (!totals.ContainsKey(e.Actor)) totals[e.Actor] = 0;
            if (e.Use is not double use) { if (e.Hit) totals[e.Actor] += e.Dmg; continue; }
            uses[use] = uses.TryGetValue(use, out var u) ? (u.Actor, u.Dmg + e.Dmg, u.Hit || e.Hit) : (e.Actor, e.Dmg, e.Hit);
        }
        foreach (var u in uses.Values)
            if (u.Hit) totals[u.Actor] += u.Dmg;
        return totals.OrderByDescending(p => p.Value).Select(p => p.Key).ToList();
    }

    /// <summary>
    /// Running damage per character, on one shared time grid so one crosshair
    /// reads every line at the same instant. <paramref name="maxPoints"/> caps
    /// the grid (0 means the default, 400).
    ///
    /// <para>Not folded: it only sums damage into time bins, and folding would
    /// move an AoE's later targets back onto the announcement for no gain.</para>
    ///
    /// <para><paramref name="from"/> pins the left edge; on a session clock it is
    /// 0, the zero. Without it the grid starts at the first row, and a pull whose
    /// first swing landed twenty seconds in would draw an axis twenty seconds
    /// shorter than the span DPS is divided by.</para>
    ///
    /// <para><paramref name="now"/> is the live edge: the grid runs to it and
    /// each line is carried flat across the silence, which is what a running
    /// total did during it. The edge is one extra sample at exactly
    /// <paramref name="now"/> rather than another bin, so it can advance without
    /// the step changing.</para>
    /// </summary>
    public static Cumulative Cumulative(IReadOnlyList<CombatEvent> events, IReadOnlyList<string> names,
                                        double? from = null, double? now = null, int maxPoints = 0)
    {
        if (names.Count == 0 || Grid(events, from, now, maxPoints) is not { } grid) return new Cumulative();
        var times = grid.Times;
        int count = grid.Count;

        var idx = new Dictionary<string, int>(StringComparer.Ordinal);
        var series = new List<Series>();
        for (int i = 0; i < names.Count; i++)
        {
            idx[names[i]] = i;
            series.Add(new Series { Name = names[i], Values = new double[count] });
        }

        foreach (var e in events)
        {
            if (!e.Hit || e.Dmg == 0 || double.IsNaN(e.Dmg)) continue;
            if (!idx.TryGetValue(e.Actor, out var si)) continue;
            series[si].Values[grid.Bin(e.T)] += e.Dmg;
        }

        // Bin totals → running totals. The live sample holds no damage of its
        // own, so it carries the run and the tail comes out flat.
        foreach (var s in series)
        {
            double run = 0;
            for (int j = 0; j < count; j++) { run += s.Values[j]; s.Values[j] = run; }
        }

        return new Cumulative
        {
            Times = times, Series = series, Step = grid.Step, T0 = grid.T0, T1 = grid.T1, Live = grid.Live,
            TEvent = grid.TEvent, Grid = grid,
        };
    }

    /// <summary>The grid <see cref="Cumulative"/> draws these rows on, the
    /// one every lane of a Timeline shares (<see cref="TimeGrid"/>); null
    /// with no rows; finer with <paramref name="zoom"/>, the range the
    /// chart is zoomed into.</summary>
    public static TimeGrid? Grid(IReadOnlyList<CombatEvent> events, double? from = null, double? now = null, int maxPoints = 0,
                                 ClockRange? zoom = null) =>
        events.Count == 0 ? null : TimeGrid.Of(events.Select(e => e.T), from, now, maxPoints == 0 ? 400 : maxPoints, zoom);

    /// <summary>Linear interpolation between the two nearest ranks; 0 when empty.</summary>
    public static double Quantile(IReadOnlyList<double> sorted, double q)
    {
        if (sorted.Count == 0) return 0;
        var pos = (sorted.Count - 1) * q;
        int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
        if (lo == hi) return sorted[lo];
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }

    /// <summary>The Freedman–Diaconis bin width for <paramref name="n"/> values
    /// with these quartiles, or 0 when they have no spread to take one from.</summary>
    public static double BinWidth(double q1, double q3, int n) =>
        q3 - q1 > 0 && n > 0 ? 2 * (q3 - q1) / Math.Pow(n, 1.0 / 3) : 0;

    /// <summary>
    /// Every hit of one character's action (<paramref name="action"/> null: all
    /// of them), with summary figures and a histogram. Folded first, so an AoE
    /// is one figure, what the action hit for, not one point per target.
    /// The columns follow <paramref name="rule"/> (<see cref="Cut.Of"/>): a
    /// fixed count either flattens a tight weaponskill or shatters a wide one.
    /// </summary>
    public static Distribution Distribution(IReadOnlyList<CombatEvent> events, string actor, string? action,
                                            Binning rule = Binning.Even)
    {
        var picked = new List<CombatEvent>();
        int misses = 0, crits = 0, bursts = 0, tries = 0, lands = 0;

        // Every row of a use is one actor's and one action's, so the rows can
        // be picked before they are folded, and only those are.
        var mine = events.Where(e => e.Actor == actor && (action == null || e.Action == action)).ToList();
        foreach (var e in Collapse(mine))
        {
            // The same accuracy rule as the per-character table, so drilling
            // into "Attack" agrees with that character's Accuracy cell.
            if (Connects(e) is bool o) { tries++; if (o) lands++; }
            if (!e.Hit) { misses++; continue; }
            picked.Add(e);
            if (e.Crit) crits++;
            if (e.Burst) bursts++;
        }

        var sorted = picked.Select(e => e.Dmg).ToList();
        sorted.Sort();
        int n = sorted.Count;

        double sum = 0;
        for (int i = 0; i < n; i++) sum += sorted[i];
        var avg = n != 0 ? sum / n : 0;

        double varc = 0;
        for (int i = 0; i < n; i++) varc += (sorted[i] - avg) * (sorted[i] - avg);
        var stdev = n > 1 ? Math.Sqrt(varc / (n - 1)) : 0;

        var min = n != 0 ? sorted[0] : 0;
        var max = n != 0 ? sorted[n - 1] : 0;
        var q1 = Quantile(sorted, 0.25);
        var q3 = Quantile(sorted, 0.75);

        var bins = new List<Bin>();
        if (n > 0 && max > min)
        {
            var cut = Cut.Of(rule, min, max, BinWidth(q1, q3, n), n, Cut.Most(rule));
            for (int i = 0; i < cut.Count; i++) bins.Add(new Bin(cut.LoOf(i), cut.HiOf(i)) { Whole = cut.Whole });
            for (int i = 0; i < n; i++) bins[cut.At(sorted[i])].Count++;
        }
        else if (n > 0)
        {
            bins.Add(new Bin(min, min) { Count = n });   // every hit identical
        }

        return new Distribution
        {
            Actor = actor,
            Action = action,
            Events = picked,
            Sorted = sorted,
            Bins = bins,
            Count = n,
            Misses = misses,
            Swings = n + misses,
            Tries = tries,
            Accuracy = tries != 0 ? (double)lands / tries : 0,
            Crits = crits,
            CritRate = n != 0 ? (double)crits / n : 0,
            Bursts = bursts,
            Total = sum,
            Min = min,
            Max = max,
            Avg = avg,
            Median = Quantile(sorted, 0.5),
            Q1 = q1,
            Q3 = q3,
            P90 = Quantile(sorted, 0.9),
            Stdev = stdev,
        };
    }
}
