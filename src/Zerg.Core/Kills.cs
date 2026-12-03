using System.Globalization;

namespace Zerg.Core;

/// <summary>
/// One monster the party killed: the fight that ended in its death line.
/// </summary>
/// <param name="Target">The monster, by name.</param>
/// <param name="Id">Its id: a spawn point (<see cref="Kills"/>).</param>
/// <param name="At">When it was killed, on the session clock: the killing
/// blow's time, the last party row at it before the death line.</param>
/// <param name="Length">How long it was fought, in milliseconds: from the
/// party's first damage to it (a miss or a hit for nothing before it is no
/// start; with no damage, its first row) to its death line. Null when no
/// party row reached it.</param>
/// <param name="Damage">What the characters who count dealt it.</param>
/// <param name="After">The line of the death that came before it on the same
/// spawn (or 0): its rows are after that line.</param>
/// <param name="Through">Its own death line: its rows are before it.</param>
public sealed record Fight(string Target, double Id, double At, double? Length, double Damage, int After, int Through)
{
    /// <summary>Its id as XIUI's target bar shows it: "002".</summary>
    public string Code => Kills.Code(Id);

    /// <summary>"Tiger [002]": one monster, one life of it.</summary>
    public string Named => Kills.Named(Target, Id);

    /// <summary>The fight on the session clock: from the party's first row
    /// at it inside the session that did damage (its first row of any kind
    /// when none did) to the killing blow (<see cref="At"/>, where
    /// the kill is marked and listed); to its death line when that is the
    /// first row too, so a one-hit kill has a length. Null when no party row
    /// reached it. A kill pressed in the Battle Log picks it as the Damage
    /// range.</summary>
    public ClockRange? Span { get; init; }

    /// <summary>Its damage over its own length; null with no length.</summary>
    public double? Dps => Length is double l && l > 0 ? Damage / (l / 1000) : null;

    /// <summary>A row of this fight: at this spawn, between the death before
    /// it and its own.</summary>
    public bool Holds(CombatEvent e) => e.Line > After && e.Line < Through && e.TargetId == Id;
}

/// <summary>One of the party who died.</summary>
/// <param name="Name">Who.</param>
/// <param name="At">When, on the session clock.</param>
/// <param name="Next">When they next did something of their own, on the
/// session clock; null when they have not since, or not inside the session.
/// That is all the file says: a death line names who died, and nothing says
/// when they were raised.</param>
public sealed record PartyDeath(string Name, double At, double? Next)
{
    /// <summary>The death line's place in the reader's lines: what tells one
    /// death from another in a list kept between counts, whatever clock it is
    /// read on (a replay's range moves the clock at each step). Not part of
    /// what a death is: the same death read from a parse saved of the
    /// session is on another line, and equal.</summary>
    public int Line { get; init; } = -1;

    /// <summary>Something of their own has been read since the death, inside
    /// the session or not (<see cref="Next"/> is null for one in a pause), so
    /// no line read later can move <see cref="Next"/>. Not part of what a
    /// death is.</summary>
    public bool Acted { get; init; }

    public bool Equals(PartyDeath? other) =>
        other is not null && Name == other.Name && At == other.At && Next == other.Next;

    public override int GetHashCode() => HashCode.Combine(Name, At, Next);
}

/// <summary>The session's kills and the party's deaths.</summary>
public sealed record KillTotals(IReadOnlyList<Fight> Fights, IReadOnlyList<PartyDeath> Deaths)
{
    public static readonly KillTotals None = new([], []);

    /// <summary>How many of this monster, by name, were killed.</summary>
    public int KillsOf(string target) => Fights.Count(f => f.Target == target);

    /// <summary>The average length of the fights with one, in milliseconds;
    /// null with none.</summary>
    public static double? AverageLength(IEnumerable<Fight> fights)
    {
        double sum = 0;
        int n = 0;
        foreach (var f in fights)
            if (f.Length is double l) { sum += l; n++; }
        return n > 0 ? sum / n : null;
    }

    /// <summary>How many times one of the party died.</summary>
    public int DeathsOf(string name) => Deaths.Count(d => d.Name == name);

    /// <summary>The kills whose killing blow, and the deaths whose time, are
    /// inside a range of the session clock (<see cref="ClockRange"/>); all of
    /// them with no range, none with a range nothing fell in.</summary>
    public KillTotals Within(ClockRange? measured, bool whole) =>
        whole ? this
        : measured is null ? None
        : new KillTotals(Fights.Where(f => measured.Holds(f.At)).ToList(),
                         Deaths.Where(d => measured.Holds(d.At)).ToList());
}

/// <summary>
/// Kills and deaths, from the addon's death lines.
///
/// <para><b>A kill is a death line on a monster</b>, and its fight is the
/// party's rows at that monster since the last time it died. The id names a
/// spawn point, not one life: a monster that respawns comes back with the
/// same id, so the death line is what splits one fight on it from the next.
/// A row or a death line at a monster with no id is no fight's: the addon
/// writes one on every line aimed at a monster.</para>
///
/// <para><b>A kill is in the session when its killing blow is</b>: the last
/// party row at it before the death line. The death line comes about a second
/// after that blow, so the last kill of a pull would otherwise fall after the
/// end a paused clock is snapped to. With no party row at it, the death
/// line's own time is asked.</para>
///
/// <para><b>A party death is in the session when its time is</b>, as a heal
/// is: one after the last party damage row is after the end.</para>
/// </summary>
public static class Kills
{
    /// <summary>The last three hex digits of a monster's id, uppercase, as
    /// XIUI's target bar shows them: 17195010 is 0x1066002, "002". The
    /// monster's slot in its zone, so it is unique within a zone only.</summary>
    public static string Code(double id)
    {
        var hex = ((long)id).ToString("X", CultureInfo.InvariantCulture);
        return hex.Length >= 3 ? hex[^3..] : hex.PadLeft(3, '0');
    }

    /// <summary>"Tiger [002]".</summary>
    public static string Named(string target, double id) => target + " [" + Code(id) + "]";

    /// <summary>"Tiger (10)": every monster of that name, and how many were
    /// killed; the name alone when none was.</summary>
    public static string Counted(string target, int kills) =>
        kills > 0 ? target + " (" + Format.Int(kills) + ")" : target;

    /// <summary>Kills an hour over <paramref name="seconds"/> of clock; null
    /// with no clock.</summary>
    public static double? PerHour(int kills, double seconds) => seconds > 0 ? kills / (seconds / 3600) : null;

    /// <summary>
    /// The kills and the party's deaths the session covers. A row's fight is
    /// decided by every party row, whatever the viewer's switches, as the end
    /// of a session is; a fight's damage is what the characters who count
    /// dealt it, as By target's is.
    /// </summary>
    /// <param name="characters">Characters isolated, by name
    /// (<see cref="FilterOptions.Characters"/>): anyone else's damage is no
    /// fight's, and their deaths are not listed. Null or empty: everyone.</param>
    public static KillTotals Count(EventReader reader, Session session,
                                   IReadOnlySet<string>? characters = null, bool skillchains = true)
    {
        if (session.StartedAt == null || reader.Deaths.Count == 0) return KillTotals.None;
        var roster = reader.Roster;
        var rows = reader.Events;
        var deaths = reader.Deaths;

        var open = new Dictionary<double, Open>();
        var lastDeath = new Dictionary<double, int>();
        var fights = new List<Fight>();
        var died = new List<DeathEvent>();
        int i = 0;
        foreach (var d in deaths)
        {
            // Every row before this death line, in file order.
            for (; i < rows.Count && rows[i].Line < d.Line; i++)
            {
                var e = rows[i];
                if (e.TargetKind != "mob" || e.TargetId is not double key
                    || Counting.Counted(e, roster, null, true) == null) continue;
                if (!open.TryGetValue(key, out var o))
                    open[key] = o = new Open { After = lastDeath.GetValueOrDefault(key) };
                o.First ??= e.T;
                o.Last = e.T;
                if (e.Hit && e.Dmg > 0)
                {
                    o.Hurt ??= e.T;
                    if (o.Struck == null && session.At(e.T) is double s) o.Struck = s;
                }
                if (o.FirstAt == null && session.At(e.T) is double a) o.FirstAt = a;
                if (e.Hit && !double.IsNaN(e.Dmg) && Counting.Counted(e, roster, characters, skillchains) != null)
                    o.Damage += e.Dmg;
            }

            if (!d.IsKill)
            {
                if (d.TargetKind == "player") died.Add(d);
                continue;
            }
            if (d.TargetId is not double k) continue;
            open.Remove(k, out var fight);
            int after = fight?.After ?? lastDeath.GetValueOrDefault(k);
            lastDeath[k] = d.Line;
            if (session.At(fight?.Last ?? d.T) is not double at) continue;
            double? length = (fight?.Hurt ?? fight?.First) is double first ? Math.Max(0, d.T - first) : null;
            ClockRange? span = (fight?.Struck ?? fight?.FirstAt) is double from
                ? new ClockRange(from, at > from ? at : Math.Max(at, session.At(d.T) ?? at))
                : null;
            fights.Add(new Fight(d.Target, k, at, length, fight?.Damage ?? 0, after, d.Line) { Span = span });
        }

        var party = new List<PartyDeath>();
        foreach (var d in died)
        {
            if (session.At(d.T) is not double at) continue;
            if (!Counting.Counts(characters, d.Target)) continue;
            var next = NextOf(reader, d.Target, d.Line);
            party.Add(new PartyDeath(d.Target, at, next is double t ? session.At(t) : null) { Line = d.Line, Acted = next is not null });
        }
        return new KillTotals(fights, party);
    }

    sealed class Open
    {
        public int After;
        public double? First, Last;
        /// <summary>The first row's time on the session clock: the first
        /// inside the session.</summary>
        public double? FirstAt;
        /// <summary>The first row that did damage, whoever's: its time, and
        /// on the session clock the first inside the session.</summary>
        public double? Hurt, Struck;
        public double Damage;
    }

    /// <summary>The time of the first thing <paramref name="name"/> did after
    /// line <paramref name="line"/>, of their own (not a pet's): a swing, a
    /// cast, a heal, a buff, an enfeeble. Null when nothing.</summary>
    static double? NextOf(EventReader reader, string name, int line)
    {
        double? next = null;
        int nextLine = int.MaxValue;
        void Look<T>(List<T> list, Func<T, int> lineOf, Func<T, string> actorOf, Func<T, double> timeOf)
        {
            for (int j = After(list, lineOf, line); j < list.Count; j++)
            {
                var x = list[j];
                if (lineOf(x) >= nextLine) return;
                if (actorOf(x) != name) continue;
                next = timeOf(x);
                nextLine = lineOf(x);
                return;
            }
        }
        Look(reader.Events, e => e.Line, e => e.Actor, e => e.T);
        Look(reader.Heals, h => h.Line, h => h.Actor, h => h.T);
        Look(reader.Support, e => e.Line, e => e.Actor, e => e.T);
        Look(reader.Enfeebles, e => e.Line, e => e.Actor, e => e.T);
        return next;
    }

    /// <summary>The first index of a list in file order whose line is after
    /// <paramref name="line"/>.</summary>
    static int After<T>(List<T> list, Func<T, int> lineOf, int line)
    {
        int lo = 0, hi = list.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            if (lineOf(list[mid]) <= line) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }
}
