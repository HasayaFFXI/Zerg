using System.Globalization;

namespace Zerg.Core;

/// <summary>
/// Who is who: every name seen, what kind of entity it is, and each party
/// member's jobs.
///
/// The addon reads each entity's spawn flags and states its kind outright
/// (player, pet, mob, npc, or other for one it could not resolve), so this is
/// a lookup, not a guess.
///
/// The maps keep the order names were first seen, which is the order an
/// export writes them in.
/// </summary>
public sealed class Roster
{
    /// <summary>Kinds whose damage counts as the party's. Everything else is the enemy.</summary>
    public static bool IsOurs(string? kind) => kind is "player" or "pet";

    /// <summary>The character the event file belongs to, from its name.</summary>
    public string? Owner { get; set; }

    /// <summary>name → player, pet, mob, npc or other.</summary>
    public OrderedDictionary<string, string> Kinds { get; } = new(StringComparer.Ordinal);

    /// <summary>name → every job line of that character's, in the order
    /// they were written (which is time order).</summary>
    public OrderedDictionary<string, List<JobLine>> Jobs { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The moment a character's job is read at: the start of what is on
    /// screen, the session's zero or the start of the range picked on the
    /// Timeline of the side shown (<see cref="Tracker"/> sets it). Null while
    /// no clock has started, and then the newest line is the answer.
    ///
    /// <para>A job is the one held when the stretch began, not the newest:
    /// the addon goes on writing job lines after Pause, and a character
    /// changing job after the fight (or between a replay's range and the
    /// file's end) is not what they fought as. One job a character, never a
    /// list: the Job column, the colours and the names in place of names are
    /// one answer each, and a change inside the stretch is marked
    /// (<see cref="Switched"/>), not drawn.</para>
    /// </summary>
    public double? At { get; set; }

    /// <summary>Where the stretch <see cref="At"/> starts ends (Unix
    /// milliseconds), for <see cref="Switches"/>; null while it is still
    /// running, when every later line is in it.</summary>
    public double? Until { get; set; }

    /// <summary>Goes up whenever <see cref="Kinds"/> changes, so whatever was
    /// worked out from who is a monster knows when to work it out again.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// First real answer wins. A target the addon could not resolve arrives as
    /// <c>other</c> (named "Unknown"), and one of those never overwrites a
    /// name already classified from a good lookup; a spawn classification
    /// cannot change, so a later <c>other</c> is a failed lookup, not news.
    /// </summary>
    public void Note(string? name, string? kind)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(kind)) return;
        Kinds.TryGetValue(name, out var had);
        if (kind == "other" && !string.IsNullOrEmpty(had)) return;
        if ((string.IsNullOrEmpty(had) || had == "other") && had != kind)
        {
            Kinds[name] = kind;
            Version++;
        }
    }

    /// <summary>
    /// Every line is kept, with its time (<paramref name="t"/>; null for a
    /// line that had none, read as before everything). The addon writes a
    /// job line only when the job changed, so a second one for the same
    /// character is a real change, and which one is theirs depends on when
    /// it is asked about (<see cref="At"/>).
    /// </summary>
    public void NoteJob(string? name, JobInfo? job, double? t = null)
    {
        if (string.IsNullOrEmpty(name) || job is null) return;
        if (!Jobs.TryGetValue(name, out var lines)) Jobs[name] = lines = [];
        lines.Add(new JobLine(t, job));
    }

    /// <summary>
    /// The job held at <see cref="At"/>: the last line written at or before
    /// it. Someone whose first line came after it (they joined during the
    /// session) has their first. With no <see cref="At"/>, the newest.
    /// </summary>
    public JobInfo? JobOf(string name)
    {
        if (!Jobs.TryGetValue(name, out var lines) || lines.Count == 0) return null;
        if (At is not double at) return lines[^1].Job;
        return lines[Held(lines, at) ?? 0].Job;
    }

    /// <summary>
    /// The jobs a character changed to after <see cref="At"/>, up to
    /// <see cref="Until"/>, in order: a main or a sub job changing is a
    /// switch (the label names both), a level alone is not. None while no
    /// clock has started.
    /// </summary>
    public IReadOnlyList<JobLine> Switches(string name)
    {
        if (At is not double at || !Jobs.TryGetValue(name, out var lines) || lines.Count == 0) return [];
        int i = Held(lines, at) ?? 0;
        var was = lines[i].Job;
        List<JobLine>? later = null;
        for (i++; i < lines.Count; i++)
        {
            if (lines[i].T is double t && Until is double end && t > end) break;
            var j = lines[i].Job;
            if (j.Main == was.Main && j.Sub == was.Sub) continue;
            (later ??= []).Add(lines[i]);
            was = j;
        }
        return later ?? (IReadOnlyList<JobLine>)[];
    }

    /// <summary>The character held more than one job over the stretch.</summary>
    public bool Switched(string name) => Switches(name).Count > 0;

    /// <summary>The index of the last line at or before <paramref name="at"/>, or null.</summary>
    static int? Held(List<JobLine> lines, double at)
    {
        for (int i = lines.Count - 1; i >= 0; i--)
            if (lines[i].T is not double t || t <= at) return i;
        return null;
    }

    /// <summary>
    /// The lines that say what a character was from <paramref name="from"/>
    /// to <paramref name="to"/>: the one held at <paramref name="from"/> (or
    /// the first, if none was) and every one after it up to
    /// <paramref name="to"/>. What an export keeps, so a range cut from the
    /// parse later still finds the job held at its own start.
    /// </summary>
    public static IEnumerable<JobLine> Spanning(List<JobLine> lines, double? from, double? to)
    {
        int first = from is double f ? Held(lines, f) ?? 0 : 0;
        for (int i = first; i < lines.Count; i++)
        {
            if (i > first && to is double end && lines[i].T is double t && t > end) yield break;
            yield return lines[i];
        }
    }

    /// <summary>
    /// "WAR/NIN", "WAR" with no sub-job, or "" if no job was ever reported:
    /// the honest answer for a trust, a pet, or anyone the party table never
    /// listed. Callers draw "" as a dash rather than inventing a job.
    /// </summary>
    public string JobLabel(string name)
    {
        var j = JobOf(name);
        if (j is not { HasMain: true }) return "";
        return j.HasSub ? j.Main + "/" + j.Sub : j.Main;
    }

    /// <summary>The same pair with levels, for a tooltip: "WAR75 / NIN37".</summary>
    public string JobTitle(string name) => Title(JobOf(name));

    /// <summary>One job line's pair with levels: "WAR75 / NIN37", or "".</summary>
    public static string Title(JobInfo? j)
    {
        if (j is not { HasMain: true }) return "";
        var s = j.Main + Level(j.MainLevel);
        if (j.HasSub) s += " / " + j.Sub + Level(j.SubLevel);
        return s;
    }

    static string Level(double level) =>
        level != 0 && double.IsFinite(level) ? level.ToString(CultureInfo.InvariantCulture) : "";

    /// <summary>
    /// Anything not positively ours counts as a monster, so an entity the addon
    /// could not resolve is left out of the party's totals rather than quietly
    /// added to them. Under-counting a stranger beats crediting one.
    /// </summary>
    public bool IsMob(string name) => !IsOurs(Kinds.GetValueOrDefault(name));
}
