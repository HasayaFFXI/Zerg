using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Core;
using Zerg.Core.Layout;

namespace Zerg;

/// <summary>Where a side's run comes from.</summary>
public enum RunSource { None, File, Tab, Live }

/// <summary>A line of a side's picker: a run to take, as the Compare page's
/// list has it (whose, which, how long), or a way to another (with only an
/// extension, or nothing, at its end).</summary>
public sealed class SourceOption(string label, string note, bool enabled, bool chosen, string? mark, Action use,
                                 string character = "")
{
    /// <summary>Whose run: its owner, SemiBold before the name.</summary>
    public string Character { get; } = character;
    public string Label { get; } = label;
    public string Note { get; } = note;
    public bool Enabled { get; } = enabled;
    public bool Chosen { get; } = chosen;
    /// <summary>"A" or "B" where the other side has it already.</summary>
    public string? Mark { get; } = mark;
    public IRelayCommand Command { get; } = new RelayCommand(use, () => enabled);
    public override string ToString() => Label;
}

/// <summary>
/// One side of a comparison: A, the baseline, or B, the run set against it.
/// Each is a source (a saved parse, a View tab, a replay's range, or the
/// live session), named by its file unless the player renames it, and a
/// scope (the whole party, or one character). A rename belongs to the run:
/// a new run in the side is named by its own file again. Nothing of a side
/// is saved.
/// </summary>
public sealed partial class RunSide : ObservableObject
{
    readonly CompareViewModel owner;

    public RunSide(CompareViewModel owner, bool isA)
    {
        this.owner = owner;
        IsA = isA;
    }

    public CompareViewModel Owner => owner;
    public bool IsA { get; }
    public string Letter => IsA ? "A" : "B";

    /// <summary>What the player renamed the run; blank while it is named by its file.</summary>
    [ObservableProperty]
    private string name = "";

    partial void OnNameChanged(string value)
    {
        if (!forgetting) owner.Renamed();
    }

    /// <summary>The player has named the run something other than its file.</summary>
    public bool IsRenamed => !string.IsNullOrWhiteSpace(Name) && Name.Trim() != File;

    /// <summary>The side's own name: the player's, its file's, or "Run A".</summary>
    string Own => IsRenamed ? Name.Trim() : File.Length > 0 ? File : "Run " + Letter;

    /// <summary>The name as drawn, wherever a run is meant: never blank, and
    /// never the other side's (two files of one name are told apart by letter).</summary>
    public string Called
    {
        get
        {
            string own = Own;
            var other = IsA ? owner.B : owner.A;
            return other != null && other.Own == own ? own + " (" + Letter + ")" : own;
        }
    }

    /// <summary>Everything drawn from the name, told again.</summary>
    internal void Restate()
    {
        OnPropertyChanged(nameof(Called));
        OnPropertyChanged(nameof(IsRenamed));
        OnPropertyChanged(nameof(Facts));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(HasRun), nameof(Character), nameof(Facts))]
    private ImportedParse? run;

    public bool IsEmpty => Run == null;
    public bool HasRun => Run != null;

    /// <summary>Whose run it is: the character the addon ran as.</summary>
    public string Character => Run?.Source.Roster.Owner ?? "";

    /// <summary>The run as the Compare page's slot says it: "Hasaya ·
    /// 1:02:13.4", with its file between once the run is renamed.</summary>
    public string Facts => string.Join(" · ", new[] { Character, IsRenamed ? File : "", Length }.Where(s => s.Length > 0));

    /// <summary>The file the run came from: its name until renamed.</summary>
    [ObservableProperty]
    private string file = "";

    partial void OnFileChanged(string value) => owner.Named();
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Facts))]
    private string length = "";
    [ObservableProperty] private bool isLive;
    [ObservableProperty] private string error = "";
    /// <summary>A file is being held over the chip.</summary>
    [ObservableProperty] private bool isOver;
    /// <summary>The picker is open.</summary>
    [ObservableProperty] private bool picking;
    /// <summary>The chip's name is being edited in place.</summary>
    [ObservableProperty] private bool renaming;
    /// <summary>One character of the run as the whole of it; null for the party.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Whole), nameof(One), nameof(ScopeText))]
    private string? scope;

    /// <summary>The one character the side is scoped to, as the chip shows it; "" for the party.</summary>
    public string ScopeText => Scope == null ? "" : owner.NameOf(Scope);

    /// <summary>Scopes the side to one character (the picker's list of them).</summary>
    [RelayCommand]
    void ScopeTo(string who) => Scope = who;

    public bool Whole { get => Scope == null; set { if (value) Scope = null; } }
    public bool One
    {
        get => Scope != null;
        set { if (value && Scope == null) Scope = owner.FirstOf(this); }
    }

    partial void OnScopeChanged(string? value) => owner.Rescoped(this);

    internal RunSource Source { get; set; }
    internal ViewedParse? Tab { get; set; }
    internal string? Path { get; set; }

    /// <summary>How many runs the side has been asked for (and cleared): a
    /// read that finishes after a newer ask is dropped, so a large file
    /// picked first cannot replace a small one picked after it.</summary>
    internal int Asked { get; set; }

    /// <summary>The lines of the picker, made as it opens.</summary>
    public ObservableCollection<SourceOption> Options { get; } = [];
    /// <summary>The run's characters, for One character.</summary>
    public ObservableCollection<string> Characters { get; } = [];

    [RelayCommand]
    void Pick()
    {
        owner.FillPicker(this);
        Picking = true;
        // What is open and on disk now: the lines are made again when it is read.
        owner.ListCandidates();
    }

    /// <summary>The side's run let go (the Compare page's ×, the picker's Clear).</summary>
    [RelayCommand]
    void Clear() => owner.ClearSideCommand.Execute(this);

    /// <summary>The name's field opens on the name as drawn.</summary>
    [RelayCommand]
    void Rename()
    {
        if (!IsRenamed) Name = File;
        Renaming = true;
    }

    /// <summary>A name left blank, or as the file, is the file's again.</summary>
    [RelayCommand]
    void Done()
    {
        Renaming = false;
        if (!IsRenamed && Name.Length > 0) Name = "";
    }

    /// <summary>A file dropped on the chip.</summary>
    public void Take(string path) => owner.UseFile(this, path);

    internal void Show(ImportedParse parse, string file)
    {
        Forget();
        Run = parse;
        File = file;
        Length = Format.Elapsed(parse.Session.Elapsed(parse.Session.PausedAt), tenths: true);
        Error = "";
        Characters.Clear();
        foreach (var n in parse.Source.Roster.Kinds.Where(k => k.Value == "player").Select(k => k.Key).Order(StringComparer.Ordinal))
            Characters.Add(n);
        owner.Named();
    }

    /// <summary>A rename goes with the run it was given to (told again by
    /// <see cref="CompareViewModel.Named"/> once the side holds its next).</summary>
    void Forget()
    {
        if (Name.Length == 0) return;
        forgetting = true;
        Name = "";
        forgetting = false;
    }

    bool forgetting;

    internal void Empty()
    {
        Forget();
        Run = null;
        File = Length = Error = "";
        IsLive = false;
        Source = RunSource.None;
        Tab = null;
        Path = null;
        Characters.Clear();
        Scope = null;
        owner.Named();
    }

    /// <summary>Everything the side holds but its name, to hand to the other.</summary>
    internal (ImportedParse? Run, string File, string Length, bool Live, RunSource Source, ViewedParse? Tab, string? Path, string? Scope, string[] Who) Held =>
        (Run, File, Length, IsLive, Source, Tab, Path, Scope, [.. Characters]);

    internal void Hold((ImportedParse? Run, string File, string Length, bool Live, RunSource Source, ViewedParse? Tab, string? Path, string? Scope, string[] Who) h)
    {
        (Run, File, Length, IsLive, Source, Tab, Path) = (h.Run, h.File, h.Length, h.Live, h.Source, h.Tab, h.Path);
        Characters.Clear();
        foreach (var n in h.Who) Characters.Add(n);
        Scope = h.Scope;
        OnPropertyChanged(nameof(ScopeText));
        OnPropertyChanged(nameof(Whole));
        OnPropertyChanged(nameof(One));
    }

    public override string ToString() => Called;
}

/// <summary>
/// The Compare section: two runs side by side, every figure of the current
/// run (B) against A's whole run. Everything printed comes from a
/// <see cref="CompareSheet"/>; this holds the sides and the player's
/// choices, and hands the sheet's lines to the rows the cards draw.
/// </summary>
public sealed partial class CompareViewModel : ObservableObject
{
    public const string Damage = "Damage", Healing = "Healing";
    public const string ByCharacters = "Characters", ByTargets = "Targets", ByJobs = "Jobs";
    public const string PaceBoth = "Both", PaceGap = "Gap";
    public const string HealsBySpell = "Spell", HealsByCaster = "Caster", HealsByTarget = "Target";

    readonly Settings settings;
    readonly MainViewModel host;
    readonly DispatcherTimer beat;
    CompareSheet? sheet, jobs;
    IReadOnlyList<CompareGroup>? targetGroups;
    int version;
    /// <summary>The last measuring fault logged, so a live side's beat logs it once.</summary>
    string? lastFault;
    bool stale = true;
    /// <summary>A's measurement and B's, with what they were measured under.</summary>
    (ImportedParse? Run, string Key, Measurement M) lastA, lastB;

    public RunSide A { get; }
    public RunSide B { get; }

    /// <summary>Picks a parse off the disk. The main window supplies it.</summary>
    public Func<ParseText?>? Picker { get; set; }

    /// <summary>Compare's own isolation, from the command bar while the
    /// section is on screen: it cuts both runs, by name, and never touches
    /// the live sections' filters or clock.</summary>
    public PickFilter CharacterFilter { get; }
    public PickFilter TargetFilter { get; } = PickFilter.OfTargets(paired: true);
    public PickFilter TypeFilter { get; } = PickFilter.OfTypes(paired: true);
    /// <summary>Compare's healing filters, on the command bar while Healing
    /// is shown: they cut both runs' healing, and no damage, as the
    /// three above cut no healing (RULES.md, "Compare").</summary>
    public PickFilter HealerFilter { get; }
    public PickFilter HealTargetFilter { get; }
    public PickFilter SpellFilter { get; } = PickFilter.OfSpells(paired: true);

    /// <summary>The live panel's columns: chosen in the panel, the only place it is.</summary>
    public TableColumns LiveColumns { get; }
    public TableColumns BarsColumns { get; }
    public TableColumns HealersColumns { get; }
    public TableColumns ActionsColumns { get; }
    public TableColumns HealsColumns { get; }
    public TableColumns FightsColumns { get; }
    public TableColumns SupportColumns { get; }
    public ColumnSort BarsSort { get; }
    public ColumnSort HealersSort { get; }
    public ColumnSort ActionsSort { get; }
    public ColumnSort HealsSort { get; }
    public ColumnSort FightsSort { get; }
    public ColumnSort SupportSort { get; }
    /// <summary>What the Timeline plots, Damage's and Healing's: lanes, each A against B.</summary>
    public TimelinePlot DamagePlot { get; }
    public TimelinePlot HealPlot { get; }

    public CompareViewModel(Settings settings, MainViewModel host)
    {
        (this.settings, this.host) = (settings, host);
        A = new RunSide(this, isA: true);
        B = new RunSide(this, isA: false);
        CharacterFilter = PickFilter.OfCharacters(n => sheet?.Draw(n) ?? n, paired: true);
        HealerFilter = PickFilter.OfHealers(n => sheet?.Draw(n) ?? n, paired: true);
        HealTargetFilter = PickFilter.OfHealTargets(n => sheet?.Draw(n) ?? n, paired: true);
        mode = settings.CompareMode == Healing ? Healing : Damage;
        overviewBy = settings.CompareOverviewBy is ByTargets or ByJobs ? settings.CompareOverviewBy : ByCharacters;
        healOverviewBy = settings.CompareHealOverviewBy == ByTargets ? ByTargets : ByCasters;
        showA = settings.CompareShowA;
        paceMode = settings.ComparePace == PaceGap ? PaceGap : PaceBoth;

        BarsColumns = new TableColumns(Tables.CompareBars, settings);
        LiveColumns = TableColumns.OnlyFloating(Tables.Live, settings);
        HealersColumns = new TableColumns(Tables.CompareHealers, settings);
        ActionsColumns = new TableColumns(Tables.CompareActions, settings);
        HealsColumns = new TableColumns(Tables.CompareHeals, settings);
        FightsColumns = new TableColumns(Tables.CompareFights, settings);
        SupportColumns = new TableColumns(Tables.CompareSupport, settings);
        BarsSort = new ColumnSort("cbars", settings);
        HealersSort = new ColumnSort("chbars", settings);
        ActionsSort = new ColumnSort("cactions", settings);
        HealsSort = new ColumnSort("cheals", settings);
        FightsSort = new ColumnSort("cfights", settings);
        SupportSort = new ColumnSort("csupport", settings);
        DamagePlot = new TimelinePlot("cline", healing: false, settings, compared: true);
        HealPlot = new TimelinePlot("chline", healing: true, settings, compared: true);
        foreach (var plot in new[] { DamagePlot, HealPlot })
            plot.Changed += () =>
            {
                OnPropertyChanged(nameof(PaceNote));
                if (sheet is { } s) DrawPace(s);
            };
        foreach (var sort in new[] { BarsSort, HealersSort, ActionsSort, HealsSort, FightsSort, SupportSort })
            sort.Changed += Show;

        foreach (var (filter, word) in new[] { (CharacterFilter, "characters"), (TargetFilter, "targets"), (TypeFilter, "types"),
                                               (HealerFilter, "casters"), (HealTargetFilter, "healed"), (SpellFilter, "spells") })
            filter.Changed += () =>
            {
                Log.Write($"compare {word} " + (filter.IsOn ? filter.Names : "all"));
                Redraw();
            };

        // A View tab opened or closed is a run offered or gone.
        host.Parses.CollectionChanged += (_, _) =>
        {
            if (Active) ListCandidates();
        };

        // A live side is counted again once a second.
        beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        beat.Tick += (_, _) => Beat();
    }

    // -------------------------------------------------------------- switches

    /// <summary>The section is on screen. Off it nothing is drawn, but a
    /// live side goes on being counted while its panel floats.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPanes), nameof(ShowsEmpty))]
    private bool active;

    partial void OnActiveChanged(bool value)
    {
        if (value) ListCandidates();
        if (value && stale) Redraw();
    }

    /// <summary>The bands and panes are on screen: the section is, and both
    /// sides hold a run.</summary>
    public bool ShowsPanes => Active && Ready;

    /// <summary>A side is empty: the Compare page is on screen
    /// (Views/ComparePage), the runs to fill them listed.</summary>
    public bool ShowsEmpty => Active && !Ready;

    // ------------------------------------------------------- the Compare page

    /// <summary>The runs a side can take, as the Compare page lists them and
    /// a side's picker: the live session once its clock has started, the
    /// View tabs, then the parses opened or exported lately that are still
    /// on disk and not open in a tab. Made again when the page opens, a
    /// picker opens, the session starts or the tabs change.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoCandidates))]
    private IReadOnlyList<RecentFile> candidates = [];

    /// <summary>The list has been made once.</summary>
    bool listed;
    /// <summary>The listing asked for last; one finished after a later one is dropped.</summary>
    int listing;

    /// <summary>What the page's list says with nothing in it.</summary>
    public string NoCandidates => listed && Candidates.Count == 0
        ? "No runs yet. The live session, View tabs and parses you open or export are listed here." : "";

    /// <summary>How many recent parses the page lists.</summary>
    const int RecentListed = 8;

    /// <summary>Lists the runs to take. The recent parses' heads are read
    /// off the UI thread, as the View page reads them.</summary>
    internal async void ListCandidates()
    {
        int mine = ++listing;
        var first = new List<RecentFile>();
        if (CanUseCurrent && host.LiveStartedAt is double started) first.Add(RecentFile.OfLive(host.LiveOwner, started));
        var tabs = host.Parses.ToList();
        foreach (var tab in tabs) first.Add(RecentFile.OfTab(tab));
        var paths = settings.RecentParses.Where(p => !tabs.Any(t => t.IsFile(p))).ToList();
        IReadOnlyList<RecentFile> recent;
        try
        {
            recent = await Task.Run(() => MainViewModel.RecentParseFiles(paths, [], RecentListed));
        }
        catch (Exception e)
        {
            recent = [];
            Log.Write($"could not list runs to compare: {e.Message}");
        }
        if (mine != listing) return;
        listed = true;
        Candidates = [.. first, .. recent.Select(RecentFile.OfRecentRun)];
        OnPropertyChanged(nameof(NoCandidates));
        MarkCandidates();
        foreach (var side in new[] { A, B })
            if (side.Picking) FillPicker(side);
    }

    /// <summary>Whether a side holds the run a line offers.</summary>
    static bool Holds(RunSide side, RecentFile line) => side.HasRun && side.Source == line.Source && line.Source switch
    {
        RunSource.Live => true,
        RunSource.Tab => ReferenceEquals(side.Tab, line.Tab),
        RunSource.File => side.Path != null && SamePath(side.Path, line.Path),
        _ => false,
    };

    static bool SamePath(string a, string b)
    {
        try { return string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }

    /// <summary>Each line says which side holds its run.</summary>
    void MarkCandidates()
    {
        foreach (var line in Candidates)
        {
            line.InA = Holds(A, line);
            line.InB = Holds(B, line);
        }
        UseNextCommand.NotifyCanExecuteChanged();
        UseACommand.NotifyCanExecuteChanged();
        UseBCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The side a press on a line fills: the live session goes to
    /// B while B is empty; anything else to A first, then B.</summary>
    RunSide? NextSide(RunSource source) =>
        source == RunSource.Live && B.IsEmpty ? B : A.IsEmpty ? A : B.IsEmpty ? B : null;

    /// <summary>A line pressed: its run into the next empty side.</summary>
    [RelayCommand(CanExecute = nameof(CanUseNext))]
    void UseNext(RecentFile? line)
    {
        if (line != null && NextSide(line.Source) is { } side) Use(side, line);
    }

    bool CanUseNext(RecentFile? line) => line is { Used: false };

    /// <summary>A line's A button: its run into A, whatever A held.</summary>
    [RelayCommand(CanExecute = nameof(CanUseA))]
    void UseA(RecentFile? line)
    {
        if (line != null) Use(A, line);
    }

    bool CanUseA(RecentFile? line) => line is { InA: false };

    [RelayCommand(CanExecute = nameof(CanUseB))]
    void UseB(RecentFile? line)
    {
        if (line != null) Use(B, line);
    }

    bool CanUseB(RecentFile? line) => line is { InB: false };

    void Use(RunSide side, RecentFile line)
    {
        switch (line.Source)
        {
            case RunSource.Live: UseLive(side); break;
            case RunSource.Tab when line.Tab != null: UseTab(side, line.Tab); break;
            case RunSource.File: UseFile(side, line.Path); break;
        }
    }

    /// <summary>Browse… on the Compare page: a parse or an event file, into
    /// the next empty side.</summary>
    [RelayCommand]
    void Browse()
    {
        if (RunPicker?.Invoke() is { } path) TakeFile(path);
    }

    /// <summary>A file dropped on the Compare page, or picked there: into
    /// the next empty side (A while both are). An event file is replayed
    /// in a View tab first.</summary>
    internal void TakeFile(string path) => UseFile(NextSide(RunSource.File) ?? B, path);

    /// <summary>Picks a parse or an event file off the disk. The main window supplies it.</summary>
    public Func<string?>? RunPicker { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDamage), nameof(IsHealing), nameof(BarsTitle), nameof(ActionsTitle),
                              nameof(PaceTitle), nameof(RateWord), nameof(UsesWord), nameof(ActionWord), nameof(ActionsNote),
                              nameof(DrillColumns), nameof(Plot), nameof(PaceNote))]
    private string mode;

    public bool IsHealing => Mode == Healing;
    public bool IsDamage => !IsHealing;
    public string BarsTitle => "Overview";
    public string ActionsTitle => IsHealing ? "Heals" : "Actions";
    public string PaceTitle => "Timeline";
    /// <summary>The Timeline shown: Damage's or Healing's.</summary>
    public TimelinePlot Plot => IsHealing ? HealPlot : DamagePlot;
    /// <summary>The Timeline's note: what its lanes plot.</summary>
    public string PaceNote => Plot.Note + " · drag to pick a range";
    public string RateWord => IsHealing ? "HPS" : "DPS";
    public string UsesWord => IsHealing ? "Casts" : "Uses";
    public string ActionWord => IsHealing ? "Heal" : "Action";
    /// <summary>The Actions (or Heals) pane's note.</summary>
    public string ActionsNote => (IsHealing ? "Each heal" : "Each action") + ", A against B · select one to drill down";

    partial void OnModeChanged(string value)
    {
        settings.CompareMode = value;
        settings.Save();
        CloseDrill();
        Show();
    }

    /// <summary>Overview's tab: By character, By target or By job.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverviewByCharacters), nameof(OverviewByTargets), nameof(OverviewByJobs))]
    private string overviewBy;

    public bool OverviewByCharacters { get => OverviewBy == ByCharacters; set { if (value) OverviewBy = ByCharacters; } }
    public bool OverviewByTargets { get => OverviewBy == ByTargets; set { if (value) OverviewBy = ByTargets; } }
    public bool OverviewByJobs { get => OverviewBy == ByJobs; set { if (value) OverviewBy = ByJobs; } }

    partial void OnOverviewByChanged(string value)
    {
        settings.CompareOverviewBy = value;
        settings.Save();
        if (value == ByJobs && jobs == null) Redraw();
        else Show();
    }

    /// <summary>Overview's tab while Healing is compared: By caster or By target.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HealOverviewByCasters), nameof(HealOverviewByTargets))]
    private string healOverviewBy;

    public const string ByCasters = "Casters";
    public bool HealOverviewByCasters { get => HealOverviewBy != ByTargets; set { if (value) HealOverviewBy = ByCasters; } }
    public bool HealOverviewByTargets { get => HealOverviewBy == ByTargets; set { if (value) HealOverviewBy = ByTargets; } }

    partial void OnHealOverviewByChanged(string value)
    {
        settings.CompareHealOverviewBy = value;
        settings.Save();
        Show();
    }

    /// <summary>Cells carry A's figure on a line under B's.</summary>
    [ObservableProperty] private bool showA;

    partial void OnShowAChanged(bool value)
    {
        settings.CompareShowA = value;
        settings.Save();
    }

    public string ShowAWords => "Show " + A.Called + "'s figures";

    /// <summary>The cumulative chart: both lines, or the gap between them.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PaceBothOn), nameof(PaceGapOn))]
    private string paceMode;

    public bool PaceBothOn { get => PaceMode == PaceBoth; set { if (value) PaceMode = PaceBoth; } }
    public bool PaceGapOn { get => PaceMode == PaceGap; set { if (value) PaceMode = PaceGap; } }

    partial void OnPaceModeChanged(string value)
    {
        settings.ComparePace = value;
        settings.Save();
        if (sheet != null) DrawPace(sheet);
    }

    // ----------------------------------------------------------------- range

    /// <summary>A stretch dragged across the Timeline (or the Gap view), on
    /// its one clock: milliseconds from each run's first hit. Both runs are
    /// cut to it, in Damage and Healing alike (RULES.md, "Compare"); null for
    /// the whole runs. Goes when a side takes another run. Never saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRange), nameof(RangeText))]
    private ClockRange? range;

    public bool HasRange => Range != null;
    /// <summary>"00:08.0 – 00:14.2", in the Timeline's heading.</summary>
    public string RangeText => Range?.Text ?? "";

    /// <summary>A range dragged across the chart: measured as the drag goes
    /// (at most every <see cref="RangeGap"/>), and at once when it is let go.</summary>
    [RelayCommand]
    void PickRange(Charts.RangePick? pick)
    {
        if (pick == null || (!pick.Settled && pick.Range == Range)) return;
        Range = pick.Range;
        if (pick.Settled) Log.Write($"compare range {pick.Range.Text}");
        RedrawSoon(now: pick.Settled);
    }

    /// <summary>Reset range, or a click outside it: the whole runs again.</summary>
    [RelayCommand]
    void WholeRange()
    {
        if (Range == null) return;
        Range = null;
        Log.Write("compare range cleared");
        Redraw();
    }

    static readonly TimeSpan RangeGap = TimeSpan.FromMilliseconds(250);
    DateTime redrawnAt;
    DispatcherTimer? rangeTimer;

    /// <summary>A redraw now, or as soon as <see cref="RangeGap"/> has gone by
    /// since the last: a drag hands on a range at every step.</summary>
    void RedrawSoon(bool now)
    {
        var since = DateTime.UtcNow - redrawnAt;
        if (now || since >= RangeGap)
        {
            rangeTimer?.Stop();
            redrawnAt = DateTime.UtcNow;
            Redraw();
            return;
        }
        if (rangeTimer is { IsEnabled: true }) return;
        if (rangeTimer == null)
        {
            rangeTimer = new DispatcherTimer(DispatcherPriority.Normal);
            rangeTimer.Tick += (_, _) => RedrawSoon(now: true);
        }
        rangeTimer.Interval = RangeGap - since;
        rangeTimer.Start();
    }

    /// <summary>The Heals pane's tab. Not saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HealsBySpellOn), nameof(HealsByCasterOn), nameof(HealsByTargetOn))]
    private string healsBy = HealsBySpell;

    public bool HealsBySpellOn { get => HealsBy == HealsBySpell; set { if (value) HealsBy = HealsBySpell; } }
    public bool HealsByCasterOn { get => HealsBy == HealsByCaster; set { if (value) HealsBy = HealsByCaster; } }
    public bool HealsByTargetOn { get => HealsBy == HealsByTarget; set { if (value) HealsBy = HealsByTarget; } }

    partial void OnHealsByChanged(string value) => Show();

    public const string SupportByBuffs = "Buffs", SupportByEnfeebles = "Enfeebles";

    /// <summary>The Support pane's tab. Not saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SupportByBuffsOn), nameof(SupportByEnfeeblesOn))]
    private string supportBy = SupportByBuffs;

    public bool SupportByBuffsOn { get => SupportBy == SupportByBuffs; set { if (value) SupportBy = SupportByBuffs; } }
    public bool SupportByEnfeeblesOn { get => SupportBy == SupportByEnfeebles; set { if (value) SupportBy = SupportByEnfeebles; } }

    partial void OnSupportByChanged(string value)
    {
        DescribeNotes();
        if (sheet is { } s && IsHealing) DrawSupport(s);
    }

    /// <summary>The live sections' own setting, not a second one.</summary>
    public bool Skillchains => host.Skillchains;

    /// <summary>Include Skillchains, Hide names, the theme or a drill-down's Columns changed.</summary>
    internal void SharedChanged()
    {
        OnPropertyChanged(nameof(Skillchains));
        Redraw();
    }

    public bool ShadeCharacters => host.ShadeCharacters;
    public bool ShadeNeutral => host.ShadeNeutral;

    internal void ShadingChanged()
    {
        OnPropertyChanged(nameof(ShadeCharacters));
        OnPropertyChanged(nameof(ShadeNeutral));
    }

    public SplitNode Layout => host.CompareLayout;

    internal void LayoutChanged() => OnPropertyChanged(nameof(Layout));

    /// <summary>A run's colour changed: the chart is handed it again.</summary>
    internal void Recolour()
    {
        if (!Active) stale = true;
        else if (sheet is { } s) DrawPace(s);
    }

    // ----------------------------------------------------------------- sides

    [ObservableProperty] private bool hasAny;

    /// <summary>Both sides hold a run: the bands and panes are drawn, not the
    /// Compare page.</summary>
    [ObservableProperty] private bool ready;

    /// <summary>The command bar's Compare controls follow.</summary>
    partial void OnReadyChanged(bool value) => host.ComparingChanged();

    /// <summary>There is a session with a clock to take.</summary>
    public bool CanUseCurrent { get; private set; }

    internal void SessionChanged(bool started)
    {
        if (CanUseCurrent == started) return;
        CanUseCurrent = started;
        OnPropertyChanged(nameof(CanUseCurrent));
        if (Active) ListCandidates();
    }

    /// <summary>A side's name may be another (its file changed): the words
    /// made of the names follow. Either side's may move the other's, which
    /// gives way when the two are alike.</summary>
    internal void Named()
    {
        // Each side is made before the other exists.
        if (A == null || B == null) return;
        A.Restate();
        B.Restate();
        OnPropertyChanged(nameof(ShowAWords));
        OnPropertyChanged(nameof(Status));
        NamesChanged?.Invoke();
    }

    /// <summary>A side was renamed: every place a name is drawn follows.</summary>
    internal void Renamed()
    {
        Named();
        if (sheet is { } s && Active)
        {
            DrawPace(s);
            DrawDrill(s);
            DrawLive(s);
        }
    }

    /// <summary>Raised when a side's name changes, for whatever words a view makes of them.</summary>
    public event Action? NamesChanged;

    internal void Rescoped(RunSide side)
    {
        Log.Write($"compare {side.Letter} scope " + (side.Scope ?? "party"));
        Redraw();
    }

    /// <summary>The first character a side may be scoped to.</summary>
    internal string? FirstOf(RunSide side) => side.Characters.FirstOrDefault();

    /// <summary>The picker's lines: the Compare page's runs, as compact
    /// lines (whose, which, how long; the first few recent parses), then
    /// the ways to another, and Clear. A run the other side holds is
    /// marked with its letter and not offered.</summary>
    internal void FillPicker(RunSide side)
    {
        var other = side.IsA ? B : A;
        side.Options.Clear();
        var lines = Candidates.Where(l => l.Source != RunSource.File)
                              .Concat(Candidates.Where(l => l.Source == RunSource.File).Take(RecentShown));
        foreach (var line in lines)
        {
            bool theirs = Holds(other, line);
            string note = line.Source == RunSource.Live ? "LIVE " + host.LiveLength : line.Length;
            side.Options.Add(new SourceOption(line.Parse, note, !theirs, Holds(side, line), theirs ? other.Letter : null,
                                              () => Use(side, line), line.Character));
        }
        side.Options.Add(new SourceOption("Open a parse…", ".zerg", true, false, null, () => OpenInto(side)));
        side.Options.Add(new SourceOption("Replay an event file…", ".jsonl", host.EventPicker != null, false, null,
                                          () => ReplayInto(side)));
        side.Options.Add(new SourceOption("Clear", "", side.HasRun, false, null, () =>
        {
            Picked(side);
            ClearSide(side);
        }));
    }

    void Picked(RunSide side) => side.Picking = false;

    internal void UseLive(RunSide side)
    {
        Picked(side);
        if (host.Current() is not { } parse) return;
        Held(side, parse, "Live session", RunSource.Live, null, null);
    }

    internal void UseTab(RunSide side, ViewedParse tab)
    {
        Picked(side);
        if (CompareSheet.Held(tab.Tracker.Reader, tab.Tracker.Session, tab.File, Session.Now()) is not { } parse)
        {
            side.Error = "Not read yet";
            return;
        }
        Held(side, parse, ParseDialog.Title(tab.Name), RunSource.Tab, tab, tab.Path);
    }

    /// <summary>A run already held in memory (the session, a View tab) into
    /// a side: no file to read, so it is the side's latest ask at once.</summary>
    void Held(RunSide side, ImportedParse parse, string name, RunSource source, ViewedParse? tab, string? path)
    {
        side.Asked++;
        Take(side, parse, name, source, tab, path);
        Log.Write($"compare {side.Letter} ← {name}");
        Live();
        Redraw();
    }

    internal void UseFile(RunSide side, string path)
    {
        Picked(side);
        if (ParseDialog.IsEventFile(path))
        {
            ReplayPath(side, path);
            return;
        }
        Read(side, ParseDialog.Read(path), RunSource.File, null, path);
    }

    void OpenInto(RunSide side)
    {
        Picked(side);
        if (Picker?.Invoke() is not { } file) return;
        Read(side, file, RunSource.File, null, file.Path);
    }

    void ReplayInto(RunSide side)
    {
        Picked(side);
        if (host.EventPicker?.Invoke(host.EventsFolder) is { } path) ReplayPath(side, path);
    }

    /// <summary>An event file, replayed in a View tab of its own; the side
    /// takes it once it has been read.</summary>
    async void ReplayPath(RunSide side, string path)
    {
        int ask = ++side.Asked;
        if (await host.ReplayQuietly(path) is { } tab && ask == side.Asked) UseTab(side, tab);
    }

    /// <summary>A run into a side, read off the UI thread; whatever goes
    /// wrong is the side's to say, and leaves what it held. Only the side's
    /// latest ask is kept (<see cref="RunSide.Asked"/>).</summary>
    async void Read(RunSide side, ParseText file, RunSource source, ViewedParse? tab, string? path)
    {
        int ask = ++side.Asked;
        try
        {
            var parse = await Task.Run(() => ParseFile.Import(file.Read()));
            if (ask != side.Asked)
            {
                Log.Write($"compare {side.Letter}: {file.Name} dropped, another was asked for meanwhile");
                return;
            }
            Take(side, parse, ParseDialog.Title(file.Name), source, tab, path);
            Log.Write($"compare {side.Letter} ← {file.Name}");
        }
        catch (ParseImportException e)
        {
            if (ask != side.Asked) return;
            side.Error = e.Message;
            Log.Write($"not compared {file.Name}: {e.Reason}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (ask != side.Asked) return;
            side.Error = "Could not open: " + e.Message;
        }
        Live();
        Redraw();
    }

    /// <summary>A run read into a side: what it held goes, and what was
    /// picked over the runs with it.</summary>
    void Take(RunSide side, ImportedParse parse, string name, RunSource source, ViewedParse? tab, string? path)
    {
        side.Show(parse, name);
        (side.Source, side.Tab, side.Path, side.IsLive) = (source, tab, path, source == RunSource.Live);
        side.Scope = null;
        if (source == RunSource.File && path != null) host.RememberParse(path);
        Forget();
        // A parse taken is first among the recent ones now.
        if (Active && source == RunSource.File) ListCandidates();
    }

    /// <summary>How many of the parses opened lately the picker lists.</summary>
    const int RecentShown = 5;

    [RelayCommand]
    void ClearSide(RunSide side)
    {
        side.Asked++;
        side.Empty();
        Forget();
        Live();
        Redraw();
    }

    /// <summary>The sides change places, names with their runs.</summary>
    [RelayCommand]
    void Swap()
    {
        var (na, nb) = (A.Name, B.Name);
        var held = A.Held;
        A.Hold(B.Held);
        B.Hold(held);
        (A.Name, B.Name) = (nb, na);
        // A match is of A's names to B's: with the runs swapped, it is the other way.
        matches = matches.ToDictionary(p => p.Value, p => p.Key, StringComparer.Ordinal);
        for (int i = 0; i < pairs.Count; i++) pairs[i] = pairs[i].Swapped;
        for (int i = 0; i < healPairs.Count; i++) healPairs[i] = healPairs[i].Swapped;
        if (drill is { } d) drill = d.Swapped;
        Log.Write("compare swapped");
        lastA = lastB = default;
        Redraw();
    }

    /// <summary>The rows are about to mean other things: matches and pairs go.</summary>
    void Forget()
    {
        matches.Clear();
        pairs.Clear();
        healPairs.Clear();
        drill = null;
        lastA = lastB = default;
        // A range is on the clock of the runs it was picked over.
        Range = null;
        TargetFilter.Reset();
        TypeFilter.Reset();
        CharacterFilter.Reset();
        HealerFilter.Reset();
        HealTargetFilter.Reset();
        SpellFilter.Reset();
    }

    // ----------------------------------------------------------- live sides

    /// <summary>A live side is counted again each second; the panel shows while one is.</summary>
    void Live()
    {
        bool live = A.IsLive || B.IsLive;
        if (live && !beat.IsEnabled) beat.Start();
        if (!live && beat.IsEnabled) beat.Stop();
        IsLive = live;
        var panel = host.Panels[PanelSet.CompareLive];
        if (live && !panel.IsOut) panel.PopOutCommand.Execute(null);
        if (!live && panel.IsOut) panel.DockCommand.Execute(null);
    }

    [ObservableProperty] private bool isLive;

    /// <summary>A live side's run taken again: a copy of the session's lists
    /// (<see cref="CompareSheet.Held"/>), measured off the UI thread by
    /// <see cref="Redraw"/>.</summary>
    void Beat()
    {
        if (host.Current() is not { } parse) return;
        foreach (var side in new[] { A, B })
            if (side.IsLive)
            {
                side.Run = parse;
                side.Length = Format.Elapsed(parse.Session.Elapsed(parse.Session.PausedAt), tenths: true);
            }
        if (A.IsLive) lastA = default;
        if (B.IsLive) lastB = default;
        Redraw();
    }

    // ----------------------------------------------------- matches and pairs

    /// <summary>A's characters matched by hand with B's: A's name → B's.</summary>
    Dictionary<string, string> matches = new(StringComparer.Ordinal);
    readonly List<CrossPair> pairs = [], healPairs = [];
    CrossPair? drill;

    /// <summary>The other run's characters a line may be matched with.</summary>
    public IReadOnlyList<string> MatchesFor(CompareRow row) =>
        sheet == null || row.Who.Length == 0 ? []
        : row.Tag == "A only" ? sheet.OnlyB
        : row.Tag == "B only" ? sheet.OnlyA
        : [];

    /// <summary>Matches a line in one run only with another in the other.</summary>
    public void Match(CompareRow row, string with)
    {
        if (sheet == null) return;
        // A line in A only is keyed by A's name; one in B only by B's.
        string a = row.Tag == "A only" ? sheet.A.Original.GetValueOrDefault(row.Who, row.Who) : with;
        string b = row.Tag == "A only" ? with : row.Who;
        matches[a] = b;
        Log.Write($"compare match {a} → {b}");
        lastA = default;
        Redraw();
    }

    public bool IsMatched(CompareRow row) => row.Who.Length > 0 && matches.ContainsValue(row.Who);

    public void Unmatch(CompareRow row)
    {
        foreach (var k in matches.Where(p => p.Value == row.Who).Select(p => p.Key).ToList()) matches.Remove(k);
        lastA = default;
        Redraw();
    }

    /// <summary>A pair the player made, pinned atop Actions.</summary>
    public void AddPair(CrossPair p)
    {
        var list = IsHealing ? healPairs : pairs;
        if (p.KeyA == p.KeyB && p.ActionA == p.ActionB) return;
        if (!list.Contains(p)) list.Insert(0, p);
        Show();
    }

    void RemovePair(CrossPair p)
    {
        pairs.Remove(p);
        healPairs.Remove(p);
        Show();
    }

    // --------------------------------------------------------------- drawing

    [ObservableProperty] private IReadOnlyList<BandItem> band = [];

    /// <summary>The status line's words while the section is on screen.</summary>
    public string Status => (A.HasRun ? StatusOf(A) : "") + (A.HasRun && B.HasRun ? "   " : "") + (B.HasRun ? StatusOf(B) : "");

    /// <summary>A side's name, and its file once it is named otherwise.</summary>
    static string StatusOf(RunSide side) => side.IsRenamed ? side.Called + " · " + side.File : side.Called;

    /// <summary>What every count of the two runs is measured under.</summary>
    CompareOptions Options(bool byJob) => new()
    {
        ByJob = byJob,
        Skillchains = host.Skillchains,
        HideNames = host.HideNames,
        Targets = TargetFilter.Only,
        Types = TypeFilter.Only,
        Characters = CharacterFilter.Only,
        Healers = HealerFilter.Only,
        HealTargets = HealTargetFilter.Only,
        Spells = SpellFilter.Only,
        Matches = matches.Count > 0 ? new Dictionary<string, string>(matches, StringComparer.Ordinal) : null,
        ScopeA = A.Scope,
        ScopeB = B.Scope,
        Range = Range,
    };

    static string KeyOf(CompareOptions o) =>
        string.Join("|", o.ByJob, o.Skillchains, string.Join(",", o.Targets ?? new HashSet<string>()),
                    string.Join(",", o.Types ?? new HashSet<string>()), string.Join(",", o.Characters ?? new HashSet<string>()),
                    string.Join(",", o.Healers ?? new HashSet<string>()), string.Join(",", o.HealTargets ?? new HashSet<string>()),
                    string.Join(",", o.Spells ?? new HashSet<string>()),
                    string.Join(",", (o.Matches ?? new Dictionary<string, string>()).Select(p => p.Key + ">" + p.Value)),
                    o.ScopeA, o.ScopeB, o.Range is { } r ? r.From + "-" + r.To : "");

    /// <summary>Measures both runs again (off the UI thread) and draws them.</summary>
    internal async void Redraw()
    {
        HasAny = A.HasRun || B.HasRun;
        Ready = A.HasRun && B.HasRun;
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(ShowsPanes));
        OnPropertyChanged(nameof(ShowsEmpty));
        // The page's lines say which side holds what (a picker marks its own as it opens).
        if (ShowsEmpty) MarkCandidates();
        if (!Active && !IsLive)
        {
            stale = true;
            return;
        }
        stale = false;
        if (!HasAny)
        {
            sheet = jobs = null;
            Show();
            return;
        }
        int asked = ++version;
        var o = Options(false);
        var (ra, rb) = (A.Run, B.Run);
        bool wantJobs = OverviewBy == ByJobs;
        var (la, lb) = (lastA, lastB);
        string key = KeyOf(o);
        (CompareSheet s, CompareSheet? j, Measurement ma, Measurement mb) made;
        try
        {
            made = await Task.Run(() =>
            {
                var ma = la.Run == ra && la.Key == key && la.M != null ? la.M : CompareSheet.MeasureA(ra, o);
                var mb = lb.Run == rb && lb.Key == key && lb.M != null ? lb.M : CompareSheet.MeasureB(rb, o);
                var s = CompareSheet.Of(ma, mb, o);
                var j = wantJobs ? CompareSheet.Of(ra, rb, o with { ByJob = true }) : null;
                return (s, j, ma, mb);
            });
        }
        catch (Exception e)
        {
            // What was drawn last stays. A live side is measured again each
            // second, so one log line per distinct fault, not a dialog a beat.
            if (asked == version && e.ToString() != lastFault)
            {
                lastFault = e.ToString();
                Log.Write("compare could not measure the runs: " + e);
            }
            return;
        }
        lastFault = null;
        if (asked != version) return;
        (lastA, lastB) = ((ra, key, made.ma), (rb, key, made.mb));
        sheet = made.s;
        jobs = made.j;
        targetGroups = null;
        healTargetGroups = null;
        Show();
    }

    /// <summary>Draws everything from the runs as last measured.</summary>
    void Show()
    {
        if (sheet is not { } s)
        {
            Band = [];
            Bars.Clear(); Healers.Clear(); ActionRows.Clear(); HealRows.Clear(); TallyRows.Clear();
            SupportRows.Clear(); DeltaRows.Clear(); LiveRows.Clear();
            Pace = null; Gaps = [];
            return;
        }
        Band = (IsHealing ? s.HealBand : s.DamageBand).Select(b => new BandItem(b.Key, b.Label, b.Cell)).ToList();
        TargetFilter.Draw(s.TargetList, s.A.Targets.Values.Sum(), s.B.Targets.Values.Sum());
        TypeFilter.Draw(s.TypeList, s.A.Kinds.Values.Sum(), s.B.Kinds.Values.Sum());
        CharacterFilter.Draw(s.Characters.Select(c => new PairTotal(c.Key, c["damage"].ValueA ?? 0, c["damage"].ValueB ?? 0)).ToList(),
                             s.A.Everyone.Total, s.B.Everyone.Total);
        HealerFilter.Draw(s.Healers.Select(c => new PairTotal(c.Key, c["healing"].ValueA ?? 0, c["healing"].ValueB ?? 0)).ToList(),
                          s.A.HealEveryone.Total, s.B.HealEveryone.Total);
        HealTargetFilter.Draw(s.HealTargetList, s.A.HealTargets.Values.Sum(), s.B.HealTargets.Values.Sum());
        SpellFilter.Draw(s.SpellList, s.A.HealSpells.Values.Sum(), s.B.HealSpells.Values.Sum());
        if (drill is { } d && !Has(s, d)) drill = null;
        DrawOverview(s);
        DrawActions(s);
        DrawDeltas(s);
        DrawPace(s);
        DrawTally(s);
        DescribeNotes();
        if (IsHealing) DrawSupport(s);
        DrawDrill(s);
        DrawLive(s);
    }

    /// <summary>Either end of a drill-down is still something one of the runs did.</summary>
    bool Has(CompareSheet s, CrossPair p) =>
        s.ActionsIn(false, p.KeyA, IsHealing).Any(x => x.Action == p.ActionA)
        || s.ActionsIn(true, p.KeyB, IsHealing).Any(x => x.Action == p.ActionB);
}
