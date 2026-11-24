using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Charts;
using Zerg.Core;

namespace Zerg;

// The Timelines' range: a stretch dragged across the Damage section's
// Timeline or the Healing section's, and every figure of both sections
// counted over it alone (RULES.md, "A range on the Timeline"). One range for
// both: picked on either Timeline, it stands on the other, and Reset range on
// either lets it go. Each parse has its own (kept in Looking with the
// filters). Never saved; a range belongs to its session's clock, so a new
// session (a Start, a new event file, a replay's range moved) has none.
public sealed partial class MainViewModel
{
    /// <summary>The range, as dragged; null for the whole session.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTimelineRange), nameof(TimelineRangeText))]
    private ClockRange? timelineRange;

    public bool HasTimelineRange => TimelineRange != null;
    /// <summary>"0:08.0 – 0:14.2", in each Timeline's heading and under the band's clock.</summary>
    public string TimelineRangeText => TimelineRange?.Text ?? "";

    /// <summary>The session the range is on the clock of.</summary>
    Session? rangedOf;

    /// <summary>A range dragged across either Timeline: counted as the drag
    /// goes, as a replay's range is (a count at most every
    /// <see cref="CountGap"/>), and at once when it is let go.</summary>
    [RelayCommand]
    void PickRange(RangePick? pick)
    {
        if (pick == null || (!pick.Settled && pick.Range == TimelineRange)) return;
        TimelineRange = pick.Range;
        if (pick.Settled) Log.Write($"range {pick.Range.Text}");
        RecountSoon(now: pick.Settled);
    }

    /// <summary>Reset range, or a click outside it: both sections count the whole session again.</summary>
    [RelayCommand]
    void WholeRange()
    {
        if (TimelineRange == null) return;
        TimelineRange = null;
        Log.Write("range cleared");
        Recount();
    }

    /// <summary>The range goes when the session it was picked on does:
    /// another session's clock is another clock.</summary>
    void KeepRanges()
    {
        if (ReferenceEquals(rangedOf, Shown.Session)) return;
        rangedOf = Shown.Session;
        TimelineRange = null;
    }

    // ----------------------------------------------------- the band's clock

    /// <summary>What the bands' clock is called: "Elapsed", or "Range" over one.</summary>
    [ObservableProperty] private string clockLabel = "Elapsed";

    /// <summary>Under a total counted over a range.</summary>
    const string InRange = "in the range picked";

    /// <summary>A band's clock: the session's, or over a range its length,
    /// called "Range", with the range dragged under it.</summary>
    static (string Label, string Text, string Tenths, string Note) BandClock(ClockRange? pick, double ms, Session s, double now,
                                                                            bool imported) =>
        pick is null
            ? ("Elapsed", SessionText.Stopwatch(s, now), SessionText.Tenths(s, now), SessionText.ClockNote(s, imported))
            : ("Range", Format.Stopwatch(ms), Format.Tenths(ms), pick.Text);

    /// <summary>Kills an hour of the range in the Healing section, as the beat writes it.</summary>
    string HealKillRate(double seconds) =>
        killedIn ?? (snapshot?.HealKillRate(seconds) is double r ? Format.Num(r, 1) + " kills per hour" : None);
}
