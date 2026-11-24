using CommunityToolkit.Mvvm.ComponentModel;

namespace Zerg;

/// <summary>
/// A line of a list of recent files or runs (<see cref="Views.RecentFiles"/>):
/// the View page's parses, the Replay page's event files, and the runs the
/// Compare page offers (the live session, the View tabs, recent parses).
/// Whose, which parse or run, when, how long, how big. A class, not a
/// record: a list is made again each time its page opens, and a list's
/// automation peers are kept by item, so a new line equal to an old one
/// would be handed the old line's peer, whose row is gone.
/// </summary>
public sealed partial class RecentFile : ObservableObject
{
    RecentFile(string path, string called, string character, string parse, string parseNote, string time,
               string timeNote, string length, string size, string help)
    {
        Path = path;
        Character = character;
        Parse = parse;
        ParseNote = parseNote;
        Time = time;
        TimeNote = timeNote;
        Length = length;
        Size = size;
        Called = called;
        Help = help;
        Tip = path;
    }

    /// <summary>The whole path: what a press opens. Empty for the live session.</summary>
    public string Path { get; }
    /// <summary>The line's tooltip: its path, or what it is where it has none.</summary>
    public string Tip { get; private init; }
    /// <summary>Whose it is: the parse's owner, or the event file's.</summary>
    public string Character { get; }
    /// <summary>The parse's or run's name, its file's without the extension;
    /// empty for an event file, whose list has no such column.</summary>
    public string Parse { get; }
    /// <summary>After the name, quieter: " · open" while it is open in a
    /// tab, " · replay" for a replay's tab.</summary>
    public string ParseNote { get; }
    /// <summary>When it was recorded, to the second (<see cref="Core.Format.Span"/>).</summary>
    public string Time { get; }
    /// <summary>After the time, quieter: that the file is the one being followed.</summary>
    public string TimeNote { get; }
    public string Length { get; }
    public string Size { get; }

    /// <summary>The file's own name.</summary>
    public string FileName => System.IO.Path.GetFileName(Path);
    /// <summary>What UI Automation calls the line: "Open X.zerg", "Replay X.jsonl", "Use X".</summary>
    public string Called { get; }
    /// <summary>The line's facts, as UI Automation's help text.</summary>
    public string Help { get; }

    public override string ToString() => Called;

    // ------------------------------------------------- a run, for Compare

    /// <summary>Where the run is taken from, for Compare's lines.</summary>
    internal RunSource Source { get; private init; }
    /// <summary>The View tab, for a line of one.</summary>
    internal ViewedParse? Tab { get; private init; }

    /// <summary>Compare's A holds this run already.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Used))]
    private bool inA;
    /// <summary>Compare's B holds this run already.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Used))]
    private bool inB;
    /// <summary>A side holds it: a press on the line, which fills the next
    /// empty side, is not offered.</summary>
    public bool Used => InA || InB;

    /// <summary>"Use DynaTav as A": what UI Automation calls a line's A
    /// button on the Compare page (whose lines are called "Use ...").</summary>
    public string CalledA => Called + " as A";
    public string CalledB => Called + " as B";

    // -------------------------------------------------------------- made

    /// <summary>A parse, as the View page lists it. Its facts are its
    /// head's, where it was read (<paramref name="head"/>, null for a file
    /// left unread or not a parse this Zerg opens).</summary>
    /// <param name="open">It is open in a tab already.</param>
    public static RecentFile OfParse(string path, Core.ParseHead? head, long bytes, bool open)
    {
        string character = head?.Owner ?? "";
        string parse = ParseDialog.Title(System.IO.Path.GetFileName(path));
        string time = head is { } h ? Core.Format.Span(h.StartedAt, h.PausedAt) : "";
        string length = head is { } l ? Core.Format.Elapsed(l.Length) : "";
        string size = Core.Format.Size(bytes);
        return new RecentFile(path, "Open " + System.IO.Path.GetFileName(path), character, parse, open ? " · open" : "",
                              time, "", length, size,
                              Facts(character, parse + (open ? ", open in a tab" : ""), time, length, size))
        {
            Source = RunSource.File,
        };
    }

    /// <summary>An event file, as the Replay page lists it.</summary>
    /// <param name="followed">The file the session is following now: still
    /// being written, so its figures are what it holds now.</param>
    public static RecentFile OfEvents(string path, string owner, string time, string length, long bytes, bool followed)
    {
        string note = followed ? time.Length > 0 ? " · followed" : "being followed" : "";
        string size = Core.Format.Size(bytes);
        return new RecentFile(path, "Replay " + System.IO.Path.GetFileName(path), owner, "", "", time, note, length, size,
                              Facts(owner, "", time + (followed ? (time.Length > 0 ? ", " : "") + "being followed" : ""),
                                    length, size));
    }

    /// <summary>A recent parse as Compare offers it: as the View page lists
    /// it, named for what a press does.</summary>
    internal static RecentFile OfRecentRun(RecentFile parse) =>
        new(parse.Path, "Use " + parse.Parse, parse.Character, parse.Parse, "", parse.Time, "", parse.Length, "",
            parse.Help)
        {
            Source = RunSource.File,
        };

    /// <summary>A View tab as Compare offers it: a parse's, or a replay's
    /// once it has been read.</summary>
    internal static RecentFile OfTab(ViewedParse tab)
    {
        var tracker = tab.Tracker;
        string character = tracker.Reader.Roster.Owner ?? "";
        string time = "", length = "";
        // A replay's run is the range picked in it, as Compare takes it.
        if (tab.Range is { } range)
        {
            if (range.Replay != null)
                (time, length) = (Core.Format.Span(range.From, range.To), Core.Format.Elapsed(range.To - range.From));
        }
        else if (tracker.Session is { StartedAt: double from, PausedAt: double to } session)
        {
            (time, length) = (Core.Format.Span(from, to), Core.Format.Elapsed(session.Elapsed(to)));
        }
        string note = tab.IsReplay ? " · replay" : " · open";
        return new RecentFile(tab.Path ?? "", "Use " + tab.Name, character, tab.Name, note, time, "", length, "",
                              Facts(character, tab.Name + (tab.IsReplay ? ", a replay" : ", open in a tab"), time, length, ""))
        {
            Source = RunSource.Tab,
            Tab = tab,
            Tip = tab.Tip,
        };
    }

    /// <summary>The session being measured, as Compare offers it, once its
    /// clock has started. Its length is not written: it would be out of date
    /// a second later.</summary>
    internal static RecentFile OfLive(string? owner, double startedAt)
    {
        string time = Core.Format.Since(startedAt);
        return new RecentFile("", "Use the live session", owner ?? "", "Live session", "", time, "", "", "",
                              Facts(owner ?? "", "Live session", time, "", ""))
        {
            Source = RunSource.Live,
            Tip = "The session being measured now",
        };
    }

    /// <summary>"Hasaya, DynaTav, Nov 18, 21:35:04 – 22:37:15, length 1:02:13, 2.7 MB":
    /// what is known, in the columns' order.</summary>
    static string Facts(string character, string parse, string time, string length, string size) =>
        string.Join(", ", new[] { character, parse, time, length.Length > 0 ? "length " + length : "", size }
                              .Where(s => s.Length > 0));
}
