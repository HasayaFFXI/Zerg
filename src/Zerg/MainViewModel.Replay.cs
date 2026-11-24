using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Core;

namespace Zerg;

/// <summary>One of the newest event files, as the Replay page lists it. A
/// class, not a record: the list is made again each time the page opens, and
/// a list's automation peers are kept by item, so a new line equal to an old
/// one would be handed the old line's peer, whose row is gone.</summary>
/// <param name="followed">The file the session is following now.</param>
public sealed class EventFileEntry(string path, string owner, string when, string length, string size, bool followed)
{
    public string Path { get; } = path;
    public string Owner { get; } = owner;
    public string When { get; } = when;
    public string Length { get; } = length;
    public string Size { get; } = size;
    public bool Followed { get; } = followed;

    /// <summary>The file's own name, which UI Automation calls its line by.</summary>
    public string FileName => System.IO.Path.GetFileName(Path);

    /// <summary>When, and that the file being followed is still being written:
    /// what it holds now.</summary>
    public string WhenText => Followed ? (When.Length > 0 ? When + " · followed" : "being followed") : When;

    public override string ToString() => FileName;
}

// Replay: an addon event file read whole into a View tab of its own, cropped
// to the range wanted, and exported as a parse. The tab is a parse's in every
// other way: its tracker is read only, it is counted and drawn by the code
// that draws the session, and the session goes on underneath. The Replay
// page, the Replay tab's own, is where one is started.
public sealed partial class MainViewModel
{
    /// <summary>How many event files the Replay page lists.</summary>
    const int RecentFiles = 8;

    /// <summary>Picks an event file off the disk, starting in the folder
    /// given. The main window supplies it.</summary>
    public Func<string, string?>? EventPicker { get; set; }

    /// <summary>The newest event files in the folder being followed, as the
    /// Replay page lists them. Read each time the page opens.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoEventFiles))]
    private IReadOnlyList<EventFileEntry> eventFileList = [];

    /// <summary>What the Replay page says in place of a list with nothing in
    /// it; empty while there is a list.</summary>
    public string NoEventFiles => EventFileList.Count == 0 ? "No event files in " + EventsFolder : "";

    void ListEventFiles()
    {
        try
        {
            EventFileList = RecentEventFiles();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            EventFileList = [];
            Log.Write($"could not list event files: {e.Message}");
        }
    }

    /// <summary>The newest event files in the folder being followed: who,
    /// when, how long and how big, from each file's ends alone.</summary>
    IReadOnlyList<EventFileEntry> RecentEventFiles()
    {
        var list = new List<EventFileEntry>();
        foreach (var f in EventFiles.Recent(feed.Directory, RecentFiles))
        {
            var (first, last) = EventFiles.Times(f.FullName);
            string when = "", length = "";
            if (first is double a && last is double b && Format.TryLocal(a, out var from)
                && Format.TryLocal(b, out var to))
            {
                when = from.ToString("MMM d, HH':'mm", CultureInfo.InvariantCulture) + " – " +
                       to.ToString("HH':'mm", CultureInfo.InvariantCulture);
                length = Format.Elapsed(b - a);
            }
            bool followed = string.Equals(f.Name, live.File, StringComparison.OrdinalIgnoreCase);
            list.Add(new EventFileEntry(f.FullName, EventReader.OwnerOf(f.Name) ?? f.Name, when, length, Size(f.Length),
                                        followed));
        }
        return list;
    }

    static string Size(long bytes) =>
        bytes == 0 ? "empty"
        : bytes >= 1024 * 1024 ? Format.Num(bytes / (1024.0 * 1024), 1) + " MB"
        : Format.Int(Math.Max(1, Math.Ceiling(bytes / 1024.0))) + " KB";

    /// <summary>Replays an event file from the Replay page, in a tab of its
    /// own: the tab is shown at once. A file refused brings the Replay page
    /// back, saying why, unless another tab was picked while it was read.</summary>
    [RelayCommand]
    async Task ReplayFile(string? path)
    {
        if (path == null) return;
        await Read(() => ParseDialog.Read(path));
        if (IsView && !Parses.Any(p => p.IsFile(path))) Section = ReplaySection;
    }

    /// <summary>Picks any event file to replay.</summary>
    [RelayCommand]
    Task BrowseReplay() => EventPicker?.Invoke(EventsFolder) is { } path ? ReplayFile(path) : Task.CompletedTask;

    /// <summary>A file dropped on the Replay page. A parse (.zerg) opens as
    /// it would on the View page.</summary>
    public void TakeReplay(string path) => _ = ReplayFile(path);

    /// <summary>Replays an event file for Compare: in a View tab of its own,
    /// as Replay does, without leaving the section on screen. The tab, once
    /// read; null if the file was refused.</summary>
    internal async Task<ViewedParse?> ReplayQuietly(string path)
    {
        await Read(() => ParseDialog.Read(path));
        return Parses.FirstOrDefault(p => p.IsFile(path));
    }

    /// <summary>
    /// Reads an event file into a tab of its own. The tab opens at once and
    /// shows how far the read has got; the file is read off the UI thread,
    /// as the addon may still be writing it, and the cards fill in when it
    /// is done, the range all of it. A file with no party row in it is
    /// refused, the tab closed: there is nothing to start a clock.
    /// </summary>
    async Task<bool> ReplayNow(ParseText file, bool clears)
    {
        if (file.Path is not { } path) return false;
        ViewedParse? tab = null;
        var range = new ReplayRange(settled => Cropped(tab!, settled));
        tab = new ViewedParse(Tracker.Replaying(file.Name), file.Name, path, range, viewMode, Pick);
        if (clears) ViewError = "";
        Parses.Add(tab);
        Log.Write($"replaying {file.Name} ({Parses.Count} open)");
        HasParse = true;
        Pick(tab);

        var read = new Progress<(int Lines, int Of)>(p => range.Read(p.Lines, p.Of));
        IProgress<(int, int)> told = read;
        try
        {
            var replay = await Task.Run(() =>
            {
                var lines = EventFiles.ReadAll(path);
                return Replay.Read(lines, file.Name, n => told.Report((n, lines.Count)), range.Stopping);
            }, range.Stopping);
            if (replay.Reader.Opened) LogAddon(file.Name, replay.Reader);
            if (!(replay.Damage > 0))
            {
                CloseParse(tab);
                // Lines it could not read, and nothing else: most likely an
                // addon of another version (times in seconds, say).
                ViewError = replay.Reader.Unreadable > 0
                    ? file.Name + ": unable to replay: invalid format, check VibeXI version."
                    : file.Name + ": nothing to replay. It holds " + Format.Int(replay.Lines) + " line" +
                      (replay.Lines == 1 ? "" : "s") + " and no party damage.";
                Log.Write($"not replayed {file.Name}: no party damage in {replay.Lines} lines, " +
                          $"{replay.Reader.Unreadable} unreadable");
                return true;
            }
            tab.Loaded(replay);
            tab.Tracker.Load(replay, null);
            Log.Write($"replayed {file.Name}: {replay.Lines} lines, {replay.Reader.Events.Count} rows");
            // The range is the whole file, and the count follows from it.
            range.Loaded(replay);
        }
        catch (OperationCanceledException)
        {
            Log.Write($"replay of {file.Name} called off");
            CloseParse(tab);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            CloseParse(tab);
            ViewError = "Could not read " + file.Name + ": " + e.Message;
            Log.Write($"not replayed {file.Name}: {e.Message}");
        }
        return true;
    }

    /// <summary>
    /// The range moved: the replay's tracker is measured over it, and counted
    /// again while it is on screen. While a handle is being dragged the
    /// counts are as frequent as a live session's at most; let go, at once.
    /// </summary>
    void Cropped(ViewedParse tab, bool settled)
    {
        if (tab.Range is not { Replay: { } replay } range) return;
        tab.Tracker.Crop(replay.Crop(range.From, range.To));
        if (settled) Log.Write($"range of {tab.File}: {Format.Clock(range.From)} to {Format.Clock(range.To)}");
        if (Viewing && ReferenceEquals(viewed, tab)) RecountSoon(now: settled);
    }
}
