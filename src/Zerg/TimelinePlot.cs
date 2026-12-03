using CommunityToolkit.Mvvm.ComponentModel;
using Zerg.Core;

namespace Zerg;

/// <summary>
/// What one Timeline plots (RULES.md, "Plotting a stat over the Timeline"):
/// its lanes, top first, each a stat (<see cref="PlotStat"/>); whose lines
/// they are; and the window its rates and ratios are read over. The Plot
/// button (<c>Views/PlotButton</c>) changes it; each change is saved
/// (<see cref="Settings.Timelines"/>) and the section counted again.
///
/// <para>A floating Timeline has a twin (<see cref="Floating"/>) whose lanes
/// are its own once changed on the panel, at most two; until then they are
/// the docked one's first two. Lines and the window are the docked one's.</para>
///
/// <para>Compare's Timelines (<see cref="Compared"/>) have no twin, and their
/// lines are always the two runs' party lines: a character is plotted by
/// isolating them, which cuts both runs.</para>
/// </summary>
public sealed partial class TimelinePlot : ObservableObject
{
    /// <summary>The most lanes a docked Timeline stands; a floating one's.</summary>
    public const int Most = 3, MostFloating = 2;

    public const string ByCharacter = "Characters", ByParty = "Party", ByTarget = "Targets";

    readonly Settings settings;
    readonly TimelinePlot? docked;
    readonly int most;
    List<string> lanes;

    /// <summary>The pane's key: "line" or "hline".</summary>
    public string Key { get; }
    /// <summary>The Healing section's: its stats, and lines per target too.</summary>
    public bool Healing { get; }
    /// <summary>The floating twin; null on a twin.</summary>
    public TimelinePlot? Floating { get; }
    /// <summary>Compare's: each lane A against B, no choice of lines.</summary>
    public bool Compared { get; }
    /// <summary>A twin whose lanes are its own (changed on the panel).</summary>
    public bool Own => docked == null || lanes.Count > 0;

    /// <summary>Anything plotted changed: count the section again.</summary>
    public event Action? Changed;

    public TimelinePlot(string key, bool healing, Settings settings, bool compared = false) : this(key, healing, settings, null, compared)
    {
    }

    TimelinePlot(string key, bool healing, Settings settings, TimelinePlot? docked, bool compared = false)
    {
        Key = key;
        Healing = healing;
        Compared = compared;
        this.settings = settings;
        this.docked = docked;
        most = docked == null ? Most : MostFloating;
        var kept = (docked == null ? settings.Timelines : settings.PanelTimelines).GetValueOrDefault(key);
        lanes = kept?.Lanes.Where(k => PlotStat.Of(k, healing) != null).Distinct().Take(most).ToList() ?? [];
        if (docked == null)
        {
            if (lanes.Count == 0) lanes = [Installed.Key];
            lines = compared || kept?.Lines is ByParty ? ByParty : kept?.Lines is ByTarget && healing ? ByTarget : ByCharacter;
            window = PlotStat.Windows.Contains(kept?.Window ?? -1) ? kept!.Window : 30;
            if (!compared)
            {
                Floating = new TimelinePlot(key, healing, settings, this);
                Floating.Changed += () => Changed?.Invoke();
            }
        }
        else
        {
            docked.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(Stats) or nameof(Lines) or nameof(Window)) Refresh();
            };
        }
    }

    PlotStat Installed => Healing ? PlotStat.HealTotal : PlotStat.Total;
    string InstalledLines => Compared ? ByParty : ByCharacter;

    /// <summary>Every stat this Timeline can plot, in the menu's order.</summary>
    public IReadOnlyList<PlotStat> Choices => Healing ? PlotStat.Healing : PlotStat.Damage;

    /// <summary>The lanes' stats, top first.</summary>
    public IReadOnlyList<PlotStat> Stats =>
        (Own ? lanes : docked!.lanes.Take(most)).Select(k => PlotStat.Of(k, Healing)!).ToList();

    /// <summary>More lanes can be added.</summary>
    public bool CanAdd => Stats.Count < most;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Note), nameof(Hint))]
    private string lines = ByCharacter;

    /// <summary>The window rates and ratios are read over, in seconds; 0 is to date.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Note), nameof(Button))]
    private int window;

    /// <summary>How many lanes the chart has room for just now (it says,
    /// on each size). The rest are put aside, and the button says how many.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Button), nameof(ButtonTip))]
    private int shown = Most;

    /// <summary>Lines and the window are the docked Timeline's.</summary>
    string LinesNow => docked?.Lines ?? Lines;
    public int WindowShown => docked?.Window ?? Window;

    /// <summary>The button's words: the lane ("DPS · 30 s"), or how many
    /// ("3 lanes"), and how many are put aside for room ("Total +2").</summary>
    public string Button
    {
        get
        {
            var stats = Stats;
            int on = Math.Clamp(Shown, 1, stats.Count);
            var words = on == 1 ? stats[0].Short(WindowShown) : on + " lanes";
            return on < stats.Count ? words + " +" + (stats.Count - on) : words;
        }
    }

    public string ButtonTip
    {
        get
        {
            var stats = Stats;
            int aside = stats.Count - Math.Clamp(Shown, 1, stats.Count);
            return "Choose what the Timeline plots: up to " + most + " stats, a lane each, on one clock" +
                   (aside > 0 ? ". " + aside + (aside == 1 ? " lane is" : " lanes are") +
                                " put aside until the pane is taller" : "");
        }
    }

    /// <summary>
    /// The pane's note: what is plotted, in words. "Running total per
    /// character", "DPS over the last 30 s, Accuracy to date, per character".
    /// </summary>
    public string Note
    {
        get
        {
            var stats = Stats;
            var what = string.Join(", ", stats.Select(s => s.Name + (s.Estimate ? " (estimate)" : "") +
                (!s.Windowed ? "" : WindowShown > 0 ? " over the last " + WindowShown + " s" : " to date")));
            if (Compared) return what + ", A against B";
            var whose = LinesNow switch
            {
                ByParty => "for the party",
                ByTarget => "per person healed",
                _ => Healing ? "per healer" : "per character",
            };
            return what + (stats.Count == 1 && stats[0].Key is "total" or "healTotal" ? " " : ", ") + whose;
        }
    }

    public string Hint => Note + ". Hover for every line at one instant. Drag across it to count only that stretch " +
                          "of the session; drag an edge of the range to move that edge alone. Reset range, or a click " +
                          "outside the range, counts all of it again.";

    // ------------------------------------------------------------ changes

    /// <summary>Lane <paramref name="lane"/> plots <paramref name="key"/>;
    /// one past the last adds a lane. A stat already in another lane moves
    /// here instead of being plotted twice.</summary>
    public void Set(int lane, string key)
    {
        if (PlotStat.Of(key, Healing) == null) return;
        var now = Stats.Select(s => s.Key).ToList();
        if (lane < 0 || lane > now.Count || (lane == now.Count && now.Count >= most)) return;
        if (lane < now.Count && now[lane] == key) return;
        int was = now.IndexOf(key);
        if (lane == now.Count) now.Add(key);
        else now[lane] = key;
        if (was >= 0 && was != lane) now.RemoveAt(was);
        Put(now);
    }

    /// <summary>Lane <paramref name="lane"/> is taken away; the last one stays.</summary>
    public void Remove(int lane)
    {
        var now = Stats.Select(s => s.Key).ToList();
        if (now.Count <= 1 || lane < 0 || lane >= now.Count) return;
        now.RemoveAt(lane);
        Put(now);
    }

    /// <summary>As installed: the running total per character, to date
    /// windows at 30 s; a twin follows the docked Timeline again.</summary>
    public void Restore()
    {
        if (docked != null)
        {
            lanes = [];
            settings.PanelTimelines.Remove(Key);
            settings.Save();
            Refresh();
            Changed?.Invoke();
            return;
        }
        lanes = [Installed.Key];
        restoring = true;
        Lines = InstalledLines;
        Window = 30;
        restoring = false;
        settings.Timelines.Remove(Key);
        settings.Save();
        Refresh();
        Changed?.Invoke();
    }

    public bool IsInstalled => docked != null ? !Own
        : lanes.Count == 1 && lanes[0] == Installed.Key && Lines == InstalledLines && Window == 30;

    void Put(List<string> keys)
    {
        lanes = keys;
        Save();
        Refresh();
        Changed?.Invoke();
    }

    /// <summary>Put back as installed: nothing to save one step at a time.</summary>
    bool restoring;

    partial void OnLinesChanged(string value)
    {
        if (restoring) return;
        Save();
        Changed?.Invoke();
    }

    partial void OnWindowChanged(int value)
    {
        if (restoring) return;
        Save();
        Changed?.Invoke();
    }

    void Save()
    {
        if (docked != null) settings.PanelTimelines[Key] = new TimelineKept { Lanes = [.. lanes], Lines = docked.Lines, Window = docked.Window };
        else settings.Timelines[Key] = new TimelineKept { Lanes = [.. lanes], Lines = Lines, Window = Window };
        settings.Save();
    }

    void Refresh()
    {
        OnPropertyChanged(nameof(Stats));
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(Button));
        OnPropertyChanged(nameof(ButtonTip));
        OnPropertyChanged(nameof(Note));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(Lines));
        OnPropertyChanged(nameof(Window));
    }
}
