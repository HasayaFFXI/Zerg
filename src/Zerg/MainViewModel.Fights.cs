using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Core;

namespace Zerg;

// The Damage section's Battle Log: every kill of the session, newest
// first, with the party's deaths between them; a kill pressed isolates
// that one fight and picks its span as the Damage range, so the Timeline
// zooms to it.
public sealed partial class MainViewModel
{
    /// <summary>The kills and deaths, newest first: <see cref="FightRow"/>s
    /// and <see cref="DeathRow"/>s, each drawn by its own template.</summary>
    public ObservableCollection<Row> Fights { get; } = [];
    [ObservableProperty] private bool hasFights;
    /// <summary>What the pane says after its title: what a press does, or
    /// which fight is isolated.</summary>
    [ObservableProperty] private string fightsNote = FightsIdle;
    /// <summary>The line under the list: the band's kills and deaths, and
    /// the kill time, damage and DPS over every kill listed.</summary>
    [ObservableProperty] private string fightsCount = "";
    [ObservableProperty] private string fightsKillTime = None;
    [ObservableProperty] private string fightsDamage = None;
    [ObservableProperty] private string fightsDps = None;
    [ObservableProperty] private string? fightsTip;
    /// <summary>A fight is isolated: the pane's Clear is shown.</summary>
    [ObservableProperty] private bool fightIsolated;

    const string FightsIdle = "Every kill, newest first · select one to isolate it";

    /// <summary>The fight isolated, or null. One at a time: pressing another
    /// isolates it instead. Beside the targets isolated, if any (a row of
    /// either counts). Not saved: like a target, it belongs to its pull.</summary>
    Fight? fight;

    static string FightKey(Fight f) => "k" + f.Through.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The Timelines' range is the isolated fight's span, as a press
    /// picked it: the Battle Log still lists every kill, so another can be
    /// pressed. A range dragged by hand cuts the list as ever.</summary>
    bool FightRanged => fight?.Span is { } s && TimelineRange == s;

    void DrawFights(Snapshot c)
    {
        bool ranged = FightRanged;
        var kills = ranged ? c.TimelineKills : c.Kills;
        // Newest first; a death and a kill at the same moment, the death
        // after it, as it is read top down from the latest.
        var lines = kills.Fights.Select(f => (At: f.At, Fight: (Fight?)f, Death: (PartyDeath?)null))
            .Concat(kills.Deaths.Select(d => (At: d.At, Fight: (Fight?)null, Death: (PartyDeath?)d)))
            .OrderByDescending(x => x.At).ThenBy(x => x.Death != null)
            .ToList();
        // Each kill shaded to the damage dealt it out of the most any kill
        // took, as every other row of a table is shaded to its share.
        double most = RowMarks.Largest(kills.Fights.Select(f => f.Damage));
        var isolated = new HashSet<int>((ranged ? c.TimelineKilled : c.Killed).Select(f => f.Through));
        bool any = c.Scope.Count > 0;

        // A row is made with the key it is found by: a row whose key is not
        // its line's is never kept, and is made again on every count. A
        // death is known by its line in the file, not by its time: that is
        // on the session's clock, which a replay's range moves at each step.
        static string Key((double At, Fight? Fight, PartyDeath? Death) x) =>
            x.Fight is { } f ? FightKey(f) : "d" + x.Death!.Line.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Rows.Sync(Fights, lines, Key,
            x => x.Fight != null ? new FightRow(Key(x), PickFight) : new DeathRow(Key(x)),
            (row, x) =>
            {
                if (row is FightRow r && x.Fight is { } f)
                {
                    r.When = Format.Elapsed(f.At);
                    r.Name = f.Target;
                    r.Code = "[" + f.Code + "]";
                    r.KillTime = f.Length is double l ? Format.Elapsed(l, tenths: true) : None;
                    r.Damage = Format.Int(f.Damage);
                    r.Dps = f.Dps is double d ? Format.Num(d, 1) : None;
                    r.Fraction = RowMarks.Fraction(f.Damage, most);
                    r.Isolated = any && isolated.Contains(f.Through);
                    r.Dimmed = any && !r.Isolated;
                    r.Tip = r.Isolated && fight?.Through == f.Through
                        ? "Isolated: only this fight is counted. Press to let it go"
                        : r.Isolated ? f.Named + ", killed at " + r.When + ": isolated with every " + f.Target
                        : fight != null ? "Isolate this fight instead: " + f.Named + ", killed at " + r.When + Zooms(f)
                        : r.Dimmed ? "Isolate this fight as well: " + f.Named + ", killed at " + r.When + Zooms(f)
                        : "Count only the damage of this fight: " + f.Named + ", killed at " + r.When + Zooms(f);
                }
                else if (row is DeathRow d && x.Death is { } death)
                {
                    d.When = Format.Elapsed(death.At);
                    d.Name = NameOf(death.Name) + " died";
                    d.Tip = NameOf(death.Name) + " died at " + d.When + (death.Next is double next
                        ? ". Acted again at " + Format.Elapsed(next)
                        : ". Has not acted since");
                }
            });
        HasFights = Fights.Count > 0;

        // Under the list: the kills listed together.
        int n = kills.Fights.Count;
        FightsCount = Format.Int(n) + (n == 1 ? " kill" : " kills") + Dot +
                      Format.Int(kills.Deaths.Count) + (kills.Deaths.Count == 1 ? " death" : " deaths");
        var timed = kills.Fights.Where(f => f.Length is > 0).ToList();
        FightsKillTime = KillTotals.AverageLength(kills.Fights) is double avg ? Format.Elapsed(avg, tenths: true) : None;
        FightsDamage = n > 0 ? Format.Int(kills.Fights.Sum(f => f.Damage)) : None;
        FightsDps = timed.Count > 0
            ? Format.Num(timed.Sum(f => f.Damage) / (timed.Sum(f => f.Length!.Value) / 1000), 1)
            : None;
        FightsTip = timed.Count > 0
            ? "Average kill time " + FightsKillTime + ", fastest " + Format.Elapsed(timed.Min(f => f.Length!.Value), tenths: true) +
              ", slowest " + Format.Elapsed(timed.Max(f => f.Length!.Value), tenths: true) +
              ". DPS is the damage over the kill times added up"
            : null;

        FightIsolated = fight != null;
        FightsNote = c.IsolatedFight is { } one ? one.Named + " isolated · select it again to let it go" : FightsIdle;
    }

    static string Zooms(Fight f) => f.Span != null ? ". The Timeline zooms to it" : "";

    /// <summary>A kill pressed: its fight isolated and its span picked as
    /// the Timelines' range (replacing any; the Healing section is cut to
    /// it too), or both let go if it was.</summary>
    void PickFight(string key)
    {
        var listed = FightRanged ? snapshot?.TimelineKills : snapshot?.Kills;
        if (listed?.Fights.FirstOrDefault(f => FightKey(f) == key) is not { } f) return;
        bool ranged = FightRanged;
        fight = fight?.Through == f.Through ? null : f;
        Log.Write("fight " + (fight is { } on ? on.Named + " through line " + on.Through : "let go"));
        if (fight?.Span is { } span)
        {
            TimelineRange = span;
            Log.Write($"range {span.Text}");
        }
        else if (ranged) LetRangeGo();
        Recount();
    }

    /// <summary>The range a press picked goes with its fight; one dragged
    /// since is the player's, and stays.</summary>
    void LetRangeGo()
    {
        TimelineRange = null;
        Log.Write("range cleared");
    }

    /// <summary>The fight isolated let go.</summary>
    [RelayCommand]
    void ClearFight()
    {
        if (fight is null) return;
        bool ranged = FightRanged;
        fight = null;
        Log.Write("fight let go");
        if (ranged) LetRangeGo();
        Recount();
    }
}
