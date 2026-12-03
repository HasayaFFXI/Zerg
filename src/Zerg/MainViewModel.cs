using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Core;
using Zerg.Core.Layout;

namespace Zerg;

/// <summary>What the status dot shows: the session's state, unless the event
/// file itself is the news.</summary>
public enum StatusLight { Idle, Armed, Live, Held, Waiting, Error }

/// <summary>
/// The main window's state: the session and its two buttons, the filters, and
/// everything the Damage and Healing sections show, of the session or of the
/// parse opened in the View section. The Compare section has a view model of
/// its own (<see cref="Compare"/>).
///
/// <para>Two things drive it. A poll that brought new lines, or any change to
/// a filter or the session, makes a new count and redraws every card from it
/// (<see cref="Recount"/>). The draw beat, at the draw frequency set on the
/// Settings page, rewrites only what moves with nothing happening: the
/// elapsed time, every DPS, which falls as the time under it grows, and the
/// live edge of the cumulative charts (<see cref="Tick"/>).</para>
///
/// <para><b>An idle poll redraws nothing.</b> Every property raises a change
/// only when its value changes, and the lists keep their rows from one count
/// to the next, so a table is not rebuilt under the pointer for no new data.</para>
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    internal const string Dot = " · ", None = "—";

    readonly Settings settings;
    readonly EventFeed feed;
    /// <summary>The session being followed. Fed by every poll, whatever is on screen.</summary>
    readonly Tracker live = new();
    /// <summary>The session's length as a list states it (Compare's run
    /// picker): <c>0:09</c>, not the band's watched, fixed-width <c>00:09</c>.</summary>
    internal string LiveLength => Format.Elapsed(live.Session.StartedAt != null ? live.Session.Elapsed(Session.Now()) : 0);
    /// <summary>The last count, which the clock re-divides between polls.</summary>
    Snapshot? snapshot;
    /// <summary>What the last count was of: the session, or a saved parse.</summary>
    Tracker? drawn;

    /// <summary>What one parse was being looked into with: its
    /// drill-downs (a heal one for each of the Heals table's three ways) and the
    /// characters, targets, types and fight isolated in it, and the casters,
    /// targets and spells its healing is isolated to.</summary>
    sealed record Looking(DrillOn? Drill, DrillOn? HealDrill, DrillOn? PersonDrill, DrillOn? HealedDrill, string[] Characters,
                          string[] Healers, string[] HealTargets, string[] Spells, string[] Targets, string[] Types, Fight? Fight,
                          ClockRange? Range, Session? RangedOf);

    /// <summary>
    /// What each parse that is not on screen was left being looked into
    /// with, the session's included: switching tabs, or between the session
    /// and a saved parse, puts each back as it was left. Kept for the run
    /// and never saved; a parse's goes when its tab is closed.
    /// </summary>
    readonly Dictionary<Tracker, Looking> looking = new(ReferenceEqualityComparer.Instance);
    string? error;
    bool hasFile;

    // -------------------------------------------------------------- settings

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResetThemeCommand))]
    private string theme;

    /// <summary>The theme Zerg is installed with.</summary>
    const string InstalledTheme = "Dark";

    [RelayCommand(CanExecute = nameof(ThemeSet))]
    void ResetTheme() => Theme = InstalledTheme;
    bool ThemeSet() => Theme != InstalledTheme;

    /// <summary>
    /// The section on screen. Damage and Healing are both counted on every
    /// count whichever is showing, Compare included: a card of either may be
    /// floating over the game, and it has to keep up.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDamage), nameof(IsHealing), nameof(IsView), nameof(IsCompare), nameof(ShowsParse),
                              nameof(FillsPage), nameof(HideNamesTip), nameof(IsSettings), nameof(ShowsSkillchains),
                              nameof(ShowsViewed), nameof(ViewPage), nameof(IsParse), nameof(ParsePage), nameof(IsReplay),
                              nameof(ComparesRuns))]
    private string section;

    public const string DamageSection = "Damage", HealingSection = "Healing", ViewSection = "View", CompareSection = "Compare",
        ReplaySection = "Replay";

    /// <summary>The damage tiles and cards are on screen: the session's, or
    /// those of the parse the View section has open.</summary>
    public bool IsDamage => Section == DamageSection || (Viewing && ViewMode == DamageSection);
    public bool IsHealing => Section == HealingSection || (Viewing && ViewMode == HealingSection);
    public bool IsView => Section == ViewSection;
    public bool IsCompare => Section == CompareSection;
    /// <summary>The Replay page: the newest event files, to replay one in a
    /// tab of its own, and Browse for any other.</summary>
    public bool IsReplay => Section == ReplaySection;
    /// <summary>The session is on screen: the Parse tab, its damage or its
    /// healing (the Damage and Healing sections, switched on the command bar
    /// as a View tab's side is).</summary>
    public bool IsParse => Section is DamageSection or HealingSection;

    /// <summary>The side the Parse tab showed last, which it opens on again.</summary>
    string parseSide = DamageSection;

    /// <summary>The Parse tab is bound to it both ways: checked, it shows
    /// the session on the side it showed last; unchecked, it changes nothing
    /// (another tab has the section).</summary>
    public bool ParsePage
    {
        get => IsParse;
        set
        {
            if (value && !IsParse) Section = parseSide;
            OnPropertyChanged();
        }
    }
    /// <summary>A parse's tiles and cards are on screen, either side of it.</summary>
    public bool ShowsParse => IsDamage || IsHealing;
    /// <summary>The section on screen is made of panes, which take exactly
    /// what the window leaves under whatever stands above them: a parse's
    /// four, or Compare's. The Settings page, and the View page, are as
    /// tall as they are.</summary>
    public bool FillsPage => ShowsParse || IsCompare;

    /// <summary>Include Skillchains is offered: over damage, and in Compare,
    /// whose runs it counts as the live sections do, once it has two.</summary>
    public bool ShowsSkillchains => IsDamage || ComparesRuns;

    /// <summary>Compare is on screen with both its runs: its side and
    /// filters are on the command bar. On the Compare page, with a side
    /// still to fill, they are not: there is nothing yet for them to cut.</summary>
    public bool ComparesRuns => IsCompare && Compare is { Ready: true };

    /// <summary>Compare's sides were filled or let go.</summary>
    internal void ComparingChanged()
    {
        OnPropertyChanged(nameof(ComparesRuns));
        OnPropertyChanged(nameof(ShowsSkillchains));
    }

    /// <summary>Whose session is followed, and when its clock started: the
    /// Compare page's line for it.</summary>
    internal string? LiveOwner => live.Reader.Roster.Owner;
    internal double? LiveStartedAt => live.Session.StartedAt;

    /// <summary>The View section is on screen with a parse open: the command
    /// bar's first group is that parse (its tag and its name) where the
    /// live sections have Start and Pause, and the side it
    /// shows (Damage | Healing) leads the section's own group.</summary>
    public bool ShowsViewed => Viewing;

    /// <summary>Ctrl+Shift+S: Compare's runs change places. Nothing elsewhere.</summary>
    [RelayCommand]
    void SwapRuns()
    {
        if (IsCompare && Compare.SwapCommand.CanExecute(null)) Compare.SwapCommand.Execute(null);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SkillchainsTip))]
    private bool skillchains;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HideNamesTip))]
    private bool hideNames;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupTip))]
    private bool groupSmallLines;

    public string SkillchainsTip => Skillchains
        ? "Skillchains counted: credited to the character whose weaponskill closed each one. Click to leave them out."
        : "Skillchains left out of every total. Click to count them again.";

    /// <summary>Over Compare the switch spares nobody: its two runs may be
    /// two people's, and neither is "you". A parse in the View section keeps
    /// the name of whoever recorded it.</summary>
    public string HideNamesTip => (HideNames, IsCompare, Viewing) switch
    {
        (true, true, _) => "Names hidden: every character in both runs is drawn as their job. Click to show them again.",
        (true, _, true) => "Names hidden: every character but the one who recorded the parse is drawn as their job. " +
                           "Click to show them again.",
        (true, _, _) => "Names hidden: every character but you is drawn as their job. Click to show them again.",
        (false, true, _) => "Replace every character's name with their job, for a screenshot or a stream",
        (false, _, _) => "Replace every other character's name with their job, for a screenshot or a stream",
    };

    /// <summary>What the grouping switch does, and, while there is a line
    /// that stands for several, who is in it: the chart names that line by
    /// how many they are, and nothing else on screen says who.</summary>
    public string GroupTip => GroupSmallLines
        ? "Characters under 5% of the party's damage share one \"others\" line. Your own line is never grouped. " +
          "Click to give everyone a line." +
          (GroupMembers is { Length: > 0 } who ? "\n\nIn that line now: " + who + "." : "")
        : "Every character has their own line. Click to group everyone under 5% of the party's damage into one.";

    // --------------------------------------------------- session and status

    [ObservableProperty] private SessionView view;
    [ObservableProperty] private StatusLight statusLight = StatusLight.Waiting;
    [ObservableProperty] private string statusFile = "waiting for the addon";
    [ObservableProperty] private string statusDetail = "";

    /// <summary>
    /// While the event file on screen was written by an addon older than the
    /// one Zerg expects (<see cref="AddonVersion"/>), what the player is told:
    /// in a strip under the command bar and on the status line, for as long
    /// as that file is the one on screen. Empty otherwise, and neither is drawn.
    /// The followed file, or a replay while its tab is shown; a saved parse
    /// does not say which addon wrote it, so it is never warned about.
    /// </summary>
    [ObservableProperty] private string addonWarning = "";

    /// <summary>The right-hand end of the status line: how many cards are
    /// floating over the game, and whether clicks pass through them. Empty
    /// with none out, and then that end of the line is not drawn.</summary>
    public string StatusPanels
    {
        get
        {
            int n = Panels.OutCount;
            if (n == 0) return "";
            return (n == 1 ? "1 panel out" : n + " panels out") + (Panels.ClickThrough ? ", click-through" : "");
        }
    }

    /// <summary>The last thing on the status line, in the window's lower
    /// right-hand corner: which Zerg this is, "v0.2.0".</summary>
    public string StatusVersion { get; } = "v" + AppInfo.Version;

    // --------------------------------------------------------------- filters

    /// <summary>
    /// Which characters the damage on screen is isolated to, and the list
    /// they are picked from: the Character button on the command bar, and
    /// the rows of the Overview table. Of the session, or of the
    /// parse open in the View section, kept and emptied as the target filter
    /// is (<see cref="Looking"/>). Not saved. It cuts no healing.
    /// </summary>
    public PickFilter CharacterFilter { get; }

    /// <summary>Which casters the healing is isolated to: the Caster button
    /// in the Healing section's command bar, and the boxes of its Overview.
    /// The Healing section's own; it cuts no damage. Kept and emptied as
    /// the damage's filters are.</summary>
    public PickFilter HealerFilter { get; }

    /// <summary>Which targets the healing is isolated to, the people healed:
    /// the Target button in the Healing section's command bar, and the
    /// Overview's boxes beside the casters'. It cuts the heals alone.</summary>
    public PickFilter HealTargetFilter { get; }

    /// <summary>Which spells the healing is isolated to: the Spell button
    /// beside those two. It cuts the heals alone.</summary>
    public PickFilter SpellFilter { get; } = PickFilter.OfSpells();

    /// <summary>
    /// Which targets the damage on screen is isolated to, and the list they
    /// are picked from: the Target button on the command bar, and the rows
    /// of the Filters pane's By target tab, which is this filter's own
    /// table (Views/TallyCard). Of the session,
    /// or of the parse open in the View section, whichever is drawn. Not
    /// saved. Each of those keeps its own (<see cref="Looking"/>), put back
    /// when it is drawn again; the session's is emptied by Start and by a
    /// new event file.
    /// </summary>
    public PickFilter TargetFilter { get; } = PickFilter.OfTargets(paired: false);

    /// <summary>Which damage types it is isolated to: the Type button beside
    /// that one, and the rows of the By damage type tab. The two cut
    /// together, each listing what the other leaves, and are emptied
    /// together.</summary>
    public PickFilter TypeFilter { get; } = PickFilter.OfTypes(paired: false);

    const string FiltersByTargets = "Targets", FiltersByTypes = "Types";

    /// <summary>Which of the Filters pane's tabs is shown: "Targets" (By
    /// target) or "Types" (By damage type). Both tables are kept; only the
    /// tab shown is drawn, the other from the last count when it is shown.
    /// Saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FiltersByTarget), nameof(FiltersShown))]
    private string filtersBy = FiltersByTargets;

    /// <summary>The By target tab is shown.</summary>
    public bool FiltersByTarget => FiltersBy != FiltersByTypes;

    /// <summary>The filter of the tab shown: what the pane's note says and
    /// what its Clear link clears.</summary>
    public PickFilter FiltersShown => FiltersByTarget ? TargetFilter : TypeFilter;

    partial void OnFiltersByChanged(string value)
    {
        settings.FiltersBy = value;
        settings.Save();
        if (snapshot is { } c) DrawTargets(c);
    }

    const string OverviewByCharacters = "Characters", OverviewByTargets = "Targets";

    /// <summary>Which of the Overview pane's tabs is shown: "Characters"
    /// (By character) or "Targets" (By target, the same table under each
    /// target). Saved. Only the tab shown is drawn; the other is drawn from
    /// the last count when it is shown. A floating Overview is the
    /// characters' strip whichever this is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverviewByTarget))]
    private string overviewBy = OverviewByCharacters;

    /// <summary>The By target tab is shown.</summary>
    public bool OverviewByTarget => OverviewBy == OverviewByTargets;

    partial void OnOverviewByChanged(string value)
    {
        settings.OverviewBy = value;
        settings.Save();
        if (snapshot is { } c) DrawBars(c);
    }

    const string HealOverviewByCasters = "Casters", HealOverviewByTargets = "Targets";

    /// <summary>Which of the Healing section's Overview tabs is shown:
    /// "Casters" (By caster, each caster's targets under them) or "Targets"
    /// (By target, each target's casters under them). Saved, as the
    /// Damage section's is; a floating one is the casters' strip either way.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HealOverviewByTarget))]
    private string healOverviewBy = HealOverviewByCasters;

    /// <summary>The Healing section's By target tab is shown.</summary>
    public bool HealOverviewByTarget => HealOverviewBy == HealOverviewByTargets;

    partial void OnHealOverviewByChanged(string value)
    {
        settings.HealOverviewBy = value;
        settings.Save();
        if (snapshot is { } c) DrawHealBars(c);
    }

    // ------------------------------------------------------------- columns

    // Each table's columns: where the player has dragged them, and which
    // its Columns menu has hidden. A change lays the table's rows out
    // again (Views/ColumnSet): no count, no new row. Saved (settings.Columns).
    // By target's and By damage type's are their filters'.

    /// <summary>The Overview's columns.</summary>
    public TableColumns BarsColumns { get; }
    /// <summary>The Actions table's.</summary>
    public TableColumns ActionsColumns { get; }
    /// <summary>The Battle Log's.</summary>
    public TableColumns FightsColumns { get; }
    /// <summary>Healing by character's.</summary>
    public TableColumns HealersColumns { get; }
    /// <summary>The Heals table's.</summary>
    public TableColumns HealsColumns { get; }
    /// <summary>The Support table's.</summary>
    public TableColumns SupportColumns { get; }

    /// <summary>A build before settings.Columns kept the Overview's hidden
    /// groups on their own: they are the Overview's hidden columns now.</summary>
    static void ReadOldHidden(Settings settings)
    {
        if (settings.HiddenColumns is not { } old) return;
        settings.HiddenColumns = null;
        if (old.Count == 0 || settings.Columns.ContainsKey(CharacterColumns.Table.Key)) return;
        settings.Columns[CharacterColumns.Table.Key] = new ColumnsKept { Hidden = old };
    }

    // ------------------------------------------------------------- sorting

    /// <summary>The order of the Overview pane's table and of its strip: of
    /// the characters, or of the targets and the characters under each.</summary>
    public ColumnSort BarsSort { get; }
    /// <summary>The order of each character's actions in the Actions table.
    /// The headings stay in the table's own order: largest first.</summary>
    public ColumnSort ActionsSort { get; }
    /// <summary>The order of the Healing by character table, and of its strip.</summary>
    public ColumnSort HealersSort { get; }
    /// <summary>The order of each character's heals in the Heals table.</summary>
    public ColumnSort HealsSort { get; }

    /// <summary>
    /// A table whose heading was pressed is listed again from the last
    /// count; nothing is counted. The By target and By damage type tables
    /// are each their filter's, and a drill-down's list its own.
    /// </summary>
    void ListOnSort()
    {
        BarsSort.Changed += () => { if (snapshot is { } c) DrawBars(c); };
        ActionsSort.Changed += () => { if (snapshot is { } c) DrawActions(c); };
        HealersSort.Changed += () => { if (snapshot is { } c) DrawHealBars(c); };
        HealsSort.Changed += () => { if (snapshot is { } c) DrawHeals(c); };
        TargetFilter.Sort!.Changed += () => { if (snapshot is { } c) DrawTargets(c); };
        TypeFilter.Sort!.Changed += () => { if (snapshot is { } c) DrawTargets(c); };
        DamageDrill.Sort.Changed += () => { if (snapshot is { } c) DrawDrill(c); };
        HealingDrill.Sort.Changed += () => { if (snapshot is { } c) DrawHealDrill(c); };
    }

    /// <summary>The cards that can float over the game, and their opacity.</summary>
    public PanelSet Panels { get; }

    /// <summary>The Compare section: two saved parses side by side.</summary>
    public CompareViewModel Compare { get; }

    public MainViewModel(Settings settings, EventFeed feed)
    {
        this.settings = settings;
        this.feed = feed;
        MakeSavers();
        CharacterFilter = PickFilter.OfCharacters(NameOf);
        HealerFilter = PickFilter.OfHealers(NameOf);
        HealTargetFilter = PickFilter.OfHealTargets(NameOf);
        Panels = new PanelSet(settings);
        DamageDrill = new DrillView(DrillWords.Damage, Panels[PanelSet.Actions], Panels[PanelSet.Drill],
                                    CloseDrillCommand, SwapDrillCommand, MakeDamagePick(), new ColumnSort("hits", settings));
        HealingDrill = new DrillView(DrillWords.Healing, Panels[PanelSet.HealActions], Panels[PanelSet.HealDrill],
                                     CloseHealDrillCommand, SwapHealDrillCommand, MakeHealPick(), new ColumnSort("casts", settings));
        DamageDrill.Columns = MakeColumnsPick(healing: false);
        DamageDrill.HitColumns = TableColumns.OnlyFloating(Tables.Hits, settings);
        HealingDrill.HitColumns = TableColumns.OnlyFloating(Tables.Casts, settings);
        HealingDrill.Columns = MakeColumnsPick(healing: true);
        BarsSort = new ColumnSort("bars", settings);
        ActionsSort = new ColumnSort("actions", settings);
        HealersSort = new ColumnSort("healers", settings);
        HealsSort = new ColumnSort("heals", settings);
        TargetFilter.Sort = new ColumnSort("targets", settings);
        TypeFilter.Sort = new ColumnSort("types", settings);
        ListOnSort();
        Panels.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(PanelSet.OutCount) or nameof(PanelSet.ClickThrough))
                OnPropertyChanged(nameof(StatusPanels));
            // A Timeline is made only while it can be seen (DrawLine): one
            // coming out is counted for.
            if (e.PropertyName is nameof(PanelSet.OutCount) && drawn != null) Recount();
        };

        theme = settings.Theme;
        // Not the View section: no parse is open yet, and a start is for the session.
        section = settings.Section is HealingSection or CompareSection ? settings.Section : DamageSection;
        if (IsParse) parseSide = section;
        viewMode = settings.ViewMode == HealingSection ? HealingSection : DamageSection;
        skillchains = settings.Skillchains;
        hideNames = settings.HideNames;
        groupSmallLines = settings.GroupSmallLines;
        MakePlots();
        healsBy = settings.HealsBy is HealsByCaster or HealsByTarget ? settings.HealsBy : HealsBySpell;
        supportBy = settings.SupportBy == SupportByEnfeebles ? SupportByEnfeebles : SupportByBuffs;
        filtersBy = settings.FiltersBy == FiltersByTypes ? FiltersByTypes : FiltersByTargets;
        overviewBy = settings.OverviewBy == OverviewByTargets ? OverviewByTargets : OverviewByCharacters;
        healOverviewBy = settings.HealOverviewBy == HealOverviewByTargets ? HealOverviewByTargets : HealOverviewByCasters;
        ReadOldHidden(settings);
        BarsColumns = TableColumns.Strip(CharacterColumns.Table, Tables.Strip, settings);
        ActionsColumns = new TableColumns(Tables.Actions, settings);
        FightsColumns = new TableColumns(Tables.Fights, settings);
        HealersColumns = TableColumns.Strip(Tables.Healers, Tables.HealStrip, settings);
        HealsColumns = new TableColumns(Tables.Heals, settings);
        SupportColumns = new TableColumns(Tables.Support, settings);
        TargetFilter.Columns = new TableColumns(Tables.Targets, settings);
        TypeFilter.Columns = new TableColumns(Tables.Types, settings);
        shadeCharacters = settings.ShadeCharacters;
        shadeNeutral = settings.ShadeNeutral;
        lowAccuracy = LowMark.Clamp(settings.LowAccuracy);
        // As the file has them; AppTheme was given the same two at startup.
        runA = RunColours.Normal(settings.RunA);
        runB = RunColours.Normal(settings.RunB);
        drawFrequency = DrawRate.Clamp(settings.DrawFrequency);
        chord = KeyChord.OrDefault(settings.ClickThroughKey);
        hotKeyText = chord.ToString();
        DescribeFolder();
        view = SessionView.Of(live.Session);
        Compare = new CompareViewModel(settings, this) { Active = IsCompare };
        ReadLayouts();

        CharacterFilter.Changed += () =>
        {
            Log.Write("characters " + (CharacterFilter.IsOn ? string.Join(", ", CharacterFilter.Picked) : "all"));
            Recount();
        };
        HealerFilter.Changed += () =>
        {
            Log.Write("casters " + (HealerFilter.IsOn ? string.Join(", ", HealerFilter.Picked) : "all"));
            Recount();
        };
        HealTargetFilter.Changed += () =>
        {
            Log.Write("healed targets " + (HealTargetFilter.IsOn ? string.Join(", ", HealTargetFilter.Picked) : "all"));
            Recount();
        };
        SpellFilter.Changed += () =>
        {
            Log.Write("spells " + (SpellFilter.IsOn ? SpellFilter.Names : "all"));
            Recount();
        };
        TargetFilter.Changed += () =>
        {
            Log.Write("targets " + (TargetFilter.IsOn ? TargetFilter.Names : "all"));
            Recount();
        };
        TypeFilter.Changed += () =>
        {
            Log.Write("types " + (TypeFilter.IsOn ? TypeFilter.Names : "all"));
            Recount();
        };
        feed.Updated += OnUpdated;
        feed.Failed += OnFailed;
        // A chart's inks restyle themselves; the colours that stand for
        // characters are handed over, so they are handed over again.
        AppTheme.Changed += () =>
        {
            if (snapshot != null) Recount();
            Compare.SharedChanged();
            ThemeShown();
        };
        Recount();
    }

    // --------------------------------------------------------------- theme

    /// <summary>Applied the moment it changes (the theme switches live) and saved.</summary>
    partial void OnThemeChanged(string value)
    {
        settings.Theme = value;
        AppTheme.Apply(settings.ThemeChoice);
        settings.Save();
        Log.Write("theme " + value);
    }

    /// <summary>
    /// The characters listed follow the section: who dealt damage, or who
    /// healed. So this is a count again, though no figure moves. Compare
    /// lists nobody, and draws whatever changed while it was off screen.
    /// Into the View section, or out of it, what is counted changes hands
    /// between the session and the parse picked there. The Settings page is
    /// not saved as the section: the next start opens on the one it was
    /// opened over.
    /// </summary>
    partial void OnSectionChanged(string value)
    {
        if (value == SettingsSection)
        {
            // What is in the folder may have changed since the page was last
            // open, and so may where Windows opens a parse.
            DescribeFolder();
            DescribeParseFiles();
        }
        else
        {
            CancelHotKey();
            settings.Section = value;
            settings.Save();
        }
        if (IsParse) parseSide = value;
        // What is in the folder now, each time the page is opened; and the
        // parses opened or exported lately, each time the View page is.
        if (IsReplay) ListEventFiles();
        if (ViewPage) ListParseFiles();
        Compare.Active = IsCompare;
        MarkTabs();
        Recount();
    }

    // ---------------------------------------------------------------- feed

    void OnUpdated(TailUpdate u)
    {
        error = null;
        hasFile = u.File is not null;
        if (u.File is null)
        {
            DescribeStatus();
            return;
        }

        bool fresh = u.Reset;
        if (fresh)
        {
            // A new file is a new load of the addon or a new character: nothing carries
            // over, and a clock from the old one would measure the wrong session.
            live.Follow(u.File);
            if (!Viewing)
            {
                drill = healDrill = personDrill = healedDrill = null;
                // The targets were the old file's, and what was isolated with
                // them; so were its characters.
                CharacterFilter.Reset();
                HealerFilter.Reset();
                HealTargetFilter.Reset();
                SpellFilter.Reset();
                TargetFilter.Reset();
                TypeFilter.Reset();
                fight = null;
            }
            // With a saved parse on screen, what the session was left with
            // goes instead: it was the old file's.
            else looking.Remove(live);
            Log.Write($"following {u.File}");
            // The Settings page says which file is newest in the folder.
            if (IsSettings) DescribeFolder();
            // The Replay page lists the folder's newest files, this one among them.
            if (IsReplay) ListEventFiles();
        }
        if (u.Skipped > 0) Log.Write($"{u.Skipped} bytes with no line break in {u.File} passed over");
        int unreadable = live.Reader.Unreadable;
        bool opened = live.Reader.Opened;
        live.Feed(u.Records);
        if (live.Reader.Unreadable > unreadable)
            Log.Write($"{live.Reader.Unreadable - unreadable} unreadable line(s) in {u.File} skipped");
        if (!opened && live.Reader.Opened) LogAddon(u.File, live.Reader);

        // A saved parse on screen is not moved by what the addon writes. The
        // lines are kept for the session, which is counted on the way back:
        // an armed one finds its zero then, at the same hit it would have.
        if (!Viewing && (fresh || u.Records.Count > 0)) RecountSoon(fresh);
        else DescribeStatus();
    }

    /// <summary>Which addon wrote a file, as its first line says, once that
    /// line is read; and whether it is older than the one expected.</summary>
    internal static void LogAddon(string file, EventReader reader) =>
        Log.Write($"{file}: addon " + (reader.Addon is { Length: > 0 } v ? v : "version not stated") +
                  (reader.AddonBehind ? ", behind " + AddonVersion.Expected : ""));

    /// <summary>
    /// The least time between two counts that new lines ask for. In a fight
    /// the addon writes several times a second, and the watcher brings a poll
    /// forward for each; a count is the whole session again, so lines that
    /// land inside this wait after a count are counted together at its end.
    /// The clock and the rates are the beat's and do not wait.
    /// </summary>
    static readonly TimeSpan CountGap = TimeSpan.FromMilliseconds(250);
    long countedAt;
    DispatcherTimer? countTimer;

    /// <summary>What the last count cost the UI thread, its tables' layout
    /// and drawing included: from its start until the dispatcher came down
    /// past rendering.</summary>
    TimeSpan countCost = CountGap;
    /// <summary>The gap after the last count that the count waited for ends.</summary>
    TimeSpan waiting;

    /// <summary>
    /// The least time between two counts while a range is dragged (across a
    /// Timeline, or a replay's band): three times what the last count cost,
    /// from 50 ms up to <see cref="CountGap"/>. The tables follow the pointer
    /// as closely as the session's size allows, and two thirds of the
    /// thread are left for the pointer and the range drawn under it.
    /// </summary>
    TimeSpan DragGap => TimeSpan.FromTicks(Math.Clamp(countCost.Ticks * 3, MinDragGap.Ticks, CountGap.Ticks));
    static readonly TimeSpan MinDragGap = TimeSpan.FromMilliseconds(50);

    /// <param name="now">Count at once, whatever the gap (a range let go).</param>
    /// <param name="dragged">Asked for by a range being dragged: the gap is
    /// <see cref="DragGap"/>.</param>
    void RecountSoon(bool now, bool dragged = false)
    {
        var since = Stopwatch.GetElapsedTime(countedAt);
        var gap = dragged ? DragGap : CountGap;
        if (now || since >= gap)
        {
            Recount();
            return;
        }
        // Waiting already: a drag may bring the count forward, never put it back.
        if (countTimer is { IsEnabled: true } && (!dragged || waiting <= gap)) return;
        countTimer ??= new DispatcherTimer(DispatcherPriority.Normal, Dispatcher.CurrentDispatcher);
        countTimer.Stop();
        countTimer.Interval = gap - since;
        waiting = gap;
        countTimer.Tick -= OnCountDue;
        countTimer.Tick += OnCountDue;
        countTimer.Start();
    }

    void OnCountDue(object? sender, EventArgs e)
    {
        countTimer?.Stop();
        Recount();
    }

    void OnFailed(Exception e)
    {
        error = e.Message;
        DescribeStatus();
    }

    // -------------------------------------------------------------- session

    /// <summary>
    /// How long Confirm waits to be pressed. After that the question is taken
    /// back and the pull kept: the second button is Cancel while it is up,
    /// and a Pause that cannot be reached is worse than a Restart that has
    /// to be pressed again.
    /// </summary>
    static readonly TimeSpan AskFor = TimeSpan.FromSeconds(5);
    DispatcherTimer? askTimer;

    /// <summary>
    /// Start arms; during a session it re-arms for the next pull. Over a
    /// measurement the first press only asks, and the pair of buttons is
    /// the answer: this one says Confirm, the second Cancel.
    /// </summary>
    [RelayCommand]
    void Start()
    {
        // A saved parse has no file behind it to measure: that is done from
        // the session's own sections.
        if (Viewing) return;
        bool asking = live.Asking;
        if (!live.First())
        {
            // Still asking: the second half of a double-click is no answer.
            if (asking) return;
            askTimer ??= new DispatcherTimer(AskFor, DispatcherPriority.Background, (_, _) => Lapse(),
                                             Dispatcher.CurrentDispatcher);
            askTimer.Stop();
            askTimer.Start();
            LogSession("restart asked");
            Recount();
            return;
        }
        askTimer?.Stop();
        drill = healDrill = personDrill = healedDrill = null;
        // The next pull has targets of its own, and none yet: a filter kept
        // from this one would count nothing, with nothing listed to untick.
        // The types go with them: one pull's question, not the next one's,
        // and so do a fight and the characters isolated.
        CharacterFilter.Reset();
        HealerFilter.Reset();
        HealTargetFilter.Reset();
        SpellFilter.Reset();
        TargetFilter.Reset();
        TypeFilter.Reset();
        fight = null;
        LogSession("armed");
        Recount();
    }

    /// <summary>Nobody answered: the pull is kept and the pair is itself again.</summary>
    void Lapse()
    {
        askTimer?.Stop();
        // Answered since, or ended by a new event file.
        if (!live.Asking) return;
        live.Withdraw();
        LogSession("restart not confirmed");
        Recount();
    }

    /// <summary>Cancel while a restart is asked about or the session is
    /// armed, otherwise Pause or Resume.</summary>
    [RelayCommand]
    void Second()
    {
        if (Viewing) return;
        bool armed = live.Session.Armed, asking = live.Asking;
        if (armed) drill = healDrill = personDrill = healedDrill = null;
        live.Second();
        if (asking) askTimer?.Stop();
        LogSession(asking ? "restart called off" : armed ? "cancelled"
                 : live.Session.PausedAt != null ? "paused" : "resumed");
        Recount();
    }

    /// <summary>The session's exact times, so a report of a wrong figure can
    /// be replayed against the event file.</summary>
    void LogSession(string what)
    {
        var s = live.Session;
        Log.Write(FormattableString.Invariant(
            $"session {what}: armed {s.ArmedAt}, zero {s.StartedAt}, paused {s.PausedAt}, ended {s.EndedAt}, {s.Spans.Count} pauses before"));
    }

    // -------------------------------------------------------------- filters

    partial void OnSkillchainsChanged(bool value)
    {
        settings.Skillchains = value;
        settings.Save();
        // A drill-down into a skillchain has nothing left to show once the
        // chains are out, so it closes rather than sitting there empty.
        if (!value)
        {
            drill = WithoutChains(drill);
            foreach (var (tracker, l) in looking.ToList())
                looking[tracker] = l with { Drill = WithoutChains(l.Drill) };
        }
        Recount();
        Compare.SharedChanged();
    }

    /// <summary>A display switch and nothing else: every key stays the real
    /// name, so no filter moves and no total can change.</summary>
    partial void OnHideNamesChanged(bool value)
    {
        settings.HideNames = value;
        settings.Save();
        Recount();
        Compare.SharedChanged();
    }

    /// <summary>A display switch on one chart.</summary>
    partial void OnGroupSmallLinesChanged(bool value)
    {
        settings.GroupSmallLines = value;
        settings.Save();
        Recount();
    }

    // ---------------------------------------------------------- the two beats

    /// <summary>Counts the session as it stands and redraws every card from it.</summary>
    void Recount()
    {
        // Whatever was waiting for a count is in this one.
        countTimer?.Stop();
        countedAt = Stopwatch.GetTimestamp();
        var now = Session.Now();
        // A drill-down names a character and an action of what was on
        // screen, and the targets and types picked were its too: when
        // another parse comes on screen (another tab, or the session and a
        // saved parse changing places) they are kept with the one that goes,
        // and the one that comes gets back what it was left with.
        if (!ReferenceEquals(drawn, Shown))
        {
            if (drawn != null)
                looking[drawn] = new(drill, healDrill, personDrill, healedDrill, [.. CharacterFilter.Picked],
                                     [.. HealerFilter.Picked], [.. HealTargetFilter.Picked], [.. SpellFilter.Picked],
                                     [.. TargetFilter.Picked], [.. TypeFilter.Picked], fight,
                                     TimelineRange, rangedOf);
            drawn = Shown;
            looking.Remove(drawn, out var back);
            (drill, healDrill, personDrill, healedDrill) = (back?.Drill, back?.HealDrill, back?.PersonDrill, back?.HealedDrill);
            CharacterFilter.Set(back?.Characters ?? []);
            HealerFilter.Set(back?.Healers ?? []);
            HealTargetFilter.Set(back?.HealTargets ?? []);
            SpellFilter.Set(back?.Spells ?? []);
            TargetFilter.Set(back?.Targets ?? []);
            TypeFilter.Set(back?.Types ?? []);
            fight = back?.Fight;
            (TimelineRange, rangedOf) = (back?.Range, back?.RangedOf);
        }
        KeepRanges();
        // One range for both sections, and the jobs (and so the colours and
        // names in place of names) read at its start.
        var c = snapshot = Shown.Count(CharacterFilter.Only, Skillchains, now, TargetFilter.Only, TypeFilter.Only, fight,
                                       HealerFilter.Only, TimelineRange, TimelineRange, HealTargetFilter.Only, SpellFilter.Only,
                                       TimelineRange);
        if (c.Latched) LogSession("started");
        // A drill-down into an action never used on what is isolated closes,
        // as it does when its character is not among those isolated; one set
        // beside it goes.
        if (c.Scope.Count > 0 || c.IsolatedTypes.Count > 0 || c.IsolatedCharacters.Count > 0 || TimelineRange != null)
            drill = Still(drill, (actor, action) => c.Totals.Actors.Any(a => a.Name == actor && a.Actions.ContainsKey(action)));
        View = SessionView.Of(Shown.Session, Viewing, live.Asking, replay: Viewing && Shown.Replayed);
        DescribeParse();
        Compare.SessionChanged(live.Session.StartedAt != null);

        // A section's tables only while they can be seen (DamageSeen,
        // HealingSeen); the bands, the menus and the Timelines' own checks
        // always.
        bool damage = DamageSeen, healing = HealingSeen;
        DrawCharacters(c);
        DrawTargets(c);
        if (damage) DrawFights(c);
        DrawTiles(c);
        DrawLine(c);
        if (damage)
        {
            DrawBars(c);
            DrawActions(c);
            DrawDrill(c);
        }
        DrawHealing(c, healing);
        Tick(now, damage, healing);
        DescribeStatus();
        // What it cost, once the tables it changed are laid out and drawn.
        long began = countedAt;
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Loaded,
            () => countCost = Stopwatch.GetElapsedTime(began));
    }

    /// <summary>
    /// Whether the Damage section's cards can be seen: it is the section on
    /// screen (or the side of the View tab shown), or one of its cards
    /// floats. A count draws a section's tables only then. Hidden, they
    /// would cost as much as shown: WPF measures and draws whatever changes
    /// under a collapsed element, so on a range dragged across a long
    /// session the section not shown was most of each step. Changing
    /// section, side or tab, and a panel coming out, are counts of their
    /// own, so nothing comes on screen older than the moment it came.
    /// </summary>
    bool DamageSeen => IsDamage || Panels.All.Any(p => p.IsOut && !PanelSet.IsHealing(p.Key) && p.Key != PanelSet.CompareLive);

    /// <summary>The same for the Healing section's cards.</summary>
    bool HealingSeen => IsHealing || Panels.All.Any(p => p.IsOut && PanelSet.IsHealing(p.Key));

    /// <summary>
    /// The main window is where it can be seen: not minimized, and not put
    /// away in the tray. The main window says so. DPS and HPS are printed
    /// nowhere else (a floating panel shows the clock and a total), so while
    /// this is false the beat leaves them alone.
    /// </summary>
    public bool Seen { get; set; } = true;

    /// <summary>
    /// At the draw frequency: the clock, everything divided by it, and the
    /// cumulative charts' live edge. Everything on screen that time alone
    /// moves, and nothing an event moves: that is a count's.
    ///
    /// <para>The rates are rewritten only while the tiles and tables that
    /// print them are on screen. WPF lays out text it is not showing, and
    /// thirty times a second that was 8% of a core for a window in the
    /// tray. So the beat rewrites the damage section's rates while that
    /// section is the one on screen, the healing section's while that one
    /// is, and neither while the window cannot be seen or shows something
    /// else. A count rewrites a section's whenever its cards can be seen,
    /// docked or floating (<see cref="DamageSeen"/>), and changing section
    /// is a count, so a section never comes up with figures older than the
    /// moment it came up.</para>
    /// </summary>
    public void Tick() => Tick(Session.Now(), damage: Seen && IsDamage, healing: Seen && IsHealing);

    void Tick(double now, bool damage, bool healing)
    {
        var s = Shown.Session;
        double ms = s.Elapsed(now);
        // With a range picked both sections are over the range's clock,
        // which time does not move: their figures stand still on the beat.
        bool ranged = TimelineRange != null;
        double secs = (ranged ? snapshot?.Elapsed ?? 0 : ms) / 1000;
        double healSecs = (ranged ? snapshot?.HealElapsed ?? 0 : ms) / 1000;
        var agg = snapshot?.Totals;

        // The word beside the clock, and the clock's colour. A change only
        // when the session's state changes: on every other beat this is the
        // value it already had, and nothing is told or redrawn.
        Tag = View.Tag;
        (ClockLabel, ClockText, ClockTenths, ClockNote) = BandClock(TimelineRange, secs * 1000, s, now, Viewing);
        bool replay = Viewing && Shown.Replayed;
        TotalNote = totalShare + (ranged ? InRange
            : SessionText.TotalNote(s, agg is { Actors.Count: > 0 }, Viewing, replay: replay));
        var heals = snapshot?.Healing;
        HealTotalNote = healTotalShare + (ranged ? InRange
            : SessionText.TotalNote(s, heals is { Actors.Count: > 0 }, Viewing, what: "healing", replay: replay));
        // In both sections' bands, so on either beat.
        if (damage || healing) KillsNote = IsHealing ? HealKillRate(healSecs) : KillRate(secs);

        if (damage)
        {
            // The party's figure and every character's move together or not
            // at all: one falling past a column that stood still would be
            // two right numbers from two different moments.
            // No rate while a target is isolated: a dash, here and in
            // every row (Snapshot.Rate says why).
            DpsText = Rate(agg?.Total ?? 0, secs);
            // A character's target under them has none (a dash, as at any one target).
            foreach (var row in Actors)
                if (!row.Nested) row.Dps = Rate(row.Total, secs);
            // The Party line under the rows is the party's figure again.
            Party.Dps = DpsText;
        }
        if (healing)
        {
            // Healing per second is over the session clock, as damage's is,
            // or over the Healing section's range.
            HpsText = Format.Num(Counting.PerSecond(heals?.Total ?? 0, healSecs) ?? double.NaN, 1);
            // Every row of the tab shown, those under a heading too: a rate
            // whatever is isolated (RULES.md, "Isolating healing").
            foreach (var row in HealOverviewByTarget ? HealTargetRows : Healers)
                row.Hps = Format.Num(Counting.PerSecond(row.Total, healSecs) ?? double.NaN, 1);
            HealParty.Hps = HpsText;
        }
        StripRates(secs, healSecs);

        // The chart's live edge follows the clock; held, it stays where it
        // is. A chart that is not on screen does not redraw for it.
        if (s.Running) Edge = ms;
    }

    /// <summary>The whole second a floating strip's rates were last written at.</summary>
    long stripSecond = -1, healStripSecond = -1;

    /// <summary>
    /// A floating strip's DPS (or HPS), while its panel is out and shows
    /// the column: once a second, not at the draw frequency. The panel's
    /// halo is one effect over the whole strip, worked out again whenever
    /// anything under it is drawn (PanelWindow.Halo), so the strip is
    /// drawn at no more than a count's pace. Whatever the main window
    /// shows: the panel is on screen when it is out.
    /// </summary>
    void StripRates(double secs, double healSecs)
    {
        if (Panels[PanelSet.Bars].IsOut && BarsColumns.Floating.Layout.Shows("dps") && (long)secs != stripSecond)
        {
            stripSecond = (long)secs;
            foreach (var row in Strip) row.Dps = Rate(row.Total, secs);
        }
        if (Panels[PanelSet.HealBars].IsOut && HealersColumns.Floating.Layout.Shows("hps") && (long)healSecs != healStripSecond)
        {
            healStripSecond = (long)healSecs;
            foreach (var row in HealStrip)
                row.Hps = Format.Num(Counting.PerSecond(row.Total, healSecs) ?? double.NaN, 1);
        }
    }

    /// <summary>An amount over the session clock as it is printed: a rate
    /// to one decimal, or a dash while targets are isolated.</summary>
    string Rate(double total, double seconds) =>
        snapshot is { } c ? c.Rate(total, seconds) is double r ? Format.Num(r, 1) : None
        : Format.Num(0, 1);

    void DescribeStatus()
    {
        var addon = Viewing ? viewed!.IsReplay ? viewed.Tracker.Reader : null
                  : hasFile ? live.Reader : null;
        AddonWarning = addon is { AddonBehind: true } ? AddonVersion.Warning : "";

        // A saved parse is what the line is about while one is on screen,
        // whatever the event folder is doing. It was never read line by
        // line, so it has no line count.
        if (Viewing)
        {
            int rows = viewed!.Tracker.Reader.Events.Count;
            StatusLight = StatusLight.Held;
            StatusFile = (viewed.IsReplay ? "replaying" : "viewing") + Dot + viewed.File;
            StatusDetail = Format.Int(rows) + " event" + (rows == 1 ? "" : "s") + Dot +
                           SessionText.Status(viewed.Tracker.Session, imported: true);
            return;
        }
        if (error is not null)
        {
            StatusLight = StatusLight.Error;
            StatusFile = "can't read the event file";
            StatusDetail = error;
            return;
        }
        if (!hasFile)
        {
            StatusLight = StatusLight.Waiting;
            StatusFile = "waiting for the addon";
            StatusDetail = Directory.Exists(feed.Directory)
                ? $"no event file in {feed.Directory} yet. Is VibeXI loaded in game?"
                : $"{feed.Directory} doesn't exist yet. It appears when VibeXI first runs.";
            return;
        }

        int events = Shown.Reader.Rows;
        StatusLight = View.Light switch
        {
            SessionLight.Armed => StatusLight.Armed,
            SessionLight.Live => StatusLight.Live,
            SessionLight.Held => StatusLight.Held,
            _ => StatusLight.Idle,
        };
        StatusFile = Shown.File ?? "";
        int unreadable = Shown.Reader.Unreadable;
        StatusDetail = Format.Int(events) + " event" + (events == 1 ? "" : "s") + Dot +
                       Format.Int(Shown.Lines) + " lines" +
                       (unreadable > 0 ? Dot + Format.Int(unreadable) + " unreadable" : "") +
                       Dot + SessionText.Status(Shown.Session);
    }

    // ------------------------------------------------------- for Compare

    /// <summary>
    /// The session as an opened parse would hold it, for Compare's live
    /// side (<see cref="CompareSheet.Held"/>); null before its clock has
    /// started. A copy, taken here where the session is fed: the session goes
    /// on being measured, and a running clock is frozen in the copy alone.
    /// </summary>
    internal ImportedParse? Current() => CompareSheet.Held(live.Reader, live.Session, live.File, Session.Now());

    // ------------------------------------------------- names and colours

    Roster Roster => Shown.Reader.Roster;

    /// <summary>
    /// The colour a character is drawn in, everywhere: their job's, shaded if
    /// someone slotted before them has the same job. A job with no colour, or
    /// a character with no job on record, takes their own slot's colour.
    /// </summary>
    Color ColorOf(string name) => ColorOf(name, AppTheme.IsDark);

    /// <summary>
    /// The same character on a floating panel. A panel's backdrop is a dark
    /// tint whatever the theme, so it always takes the dark set: under the
    /// light theme the main window's colours are graded for a white page and
    /// would sink into it.
    /// </summary>
    Color PanelColorOf(string name) => ColorOf(name, dark: true);

    Color ColorOf(string name, bool dark)
    {
        if (AppTheme.Job(Roster.JobOf(name)?.Main, dark) is not Color job) return AppTheme.Series(Shown.Cast.SlotOf(name), dark);
        var (r, g, b) = Shades.Step((job.R, job.G, job.B), Shown.Cast.VariantOf(name), !dark);
        return Color.FromRgb(r, g, b);
    }

    internal static SolidColorBrush Solid(Color c) => Inks.Solid(c);

    Brush SwatchOf(string name) => Solid(ColorOf(name));

    // A row's shade: the character's colour at the strength that leaves
    // the quieter ink legible on it (Zerg.Core/RowShade has the rule). The
    // strength is worked out once per colour and surface; the brush is
    // Inks', as every brush is.

    /// <summary>What a shade lies on, which decides how strong it may be.
    /// A Compare row (<see cref="ShadeOn.Compare"/>, and its live panel's,
    /// <see cref="ShadeOn.PanelCompare"/>) carries the red a worse change is
    /// written in and the green of a better one as well as the quieter ink,
    /// so it is as strong as leaves all three legible (RowShade.Changes).</summary>
    internal enum ShadeOn { Row, Heading, Strip, PanelHeading, Compare, PanelCompare }

    static readonly Dictionary<(Color Colour, ShadeOn On, bool Dark), int> ShadeStrengths = [];

    internal static SolidColorBrush Shade(Color c, ShadeOn on, bool dark)
    {
        if (ShadeStrengths.TryGetValue((c, on, dark), out var known)) return Inks.At(c, known);
        // Bounded as the brushes are: a colour picked and dropped goes too.
        if (ShadeStrengths.Count >= 1024) ShadeStrengths.Clear();
        static (byte, byte, byte) Rgb(Color x) => (x.R, x.G, x.B);
        // In a panel, against the panel's own backdrop and ink, which are
        // the same whatever the theme (RowShade.Strip).
        int Table(ShadeOn on) =>
            RowShade.Strength(Rgb(c), Rgb(AppTheme.Token(on == ShadeOn.Heading ? "Bg2" : "Bg1", dark)),
                              Rgb(AppTheme.Token("Text2", dark)),
                              dark ? RowShade.DarkTarget : RowShade.LightTarget, dark ? RowShade.DarkCap : RowShade.LightCap);
        // A panel's red and green are the dark theme's whatever the theme.
        int Changes(bool panel) =>
            RowShade.Changes(Rgb(c), panel ? RowShade.PanelBackdrop : Rgb(AppTheme.Token("Bg1", dark)),
                             Rgb(AppTheme.Token("Crit", panel || dark)), Rgb(AppTheme.Token("Live", panel || dark)));
        int percent = on switch
        {
            ShadeOn.Strip => RowShade.Strip(Rgb(c)),
            ShadeOn.PanelHeading => RowShade.PanelHeading(Rgb(c)),
            ShadeOn.Compare => Math.Min(Table(ShadeOn.Row), Changes(panel: false)),
            ShadeOn.PanelCompare => Math.Min(RowShade.Strip(Rgb(c)), Changes(panel: true)),
            _ => Table(on),
        };
        // The strength is the brush's own, so whatever is filled with it
        // needs no opacity of its own.
        ShadeStrengths[(c, on, dark)] = percent;
        return Inks.At(c, percent);
    }

    /// <summary>The shade behind a character's row in the per-character tables.</summary>
    Brush ShadeOf(string name) => Shade(ColorOf(name), ShadeOn.Row, AppTheme.IsDark);

    /// <summary>The shade behind a character's heading in the Actions and
    /// Heals tables, which lies on the raised surface.</summary>
    Brush HeadingShadeOf(string name) => Shade(ColorOf(name), ShadeOn.Heading, AppTheme.IsDark);

    /// <summary>The same character's shade on a floating panel, behind
    /// their line of a strip.</summary>
    Brush PanelShadeOf(string name) => Shade(PanelColorOf(name), ShadeOn.Strip, dark: true);

    /// <summary>And behind their heading in the Actions and Heals panels,
    /// which lies on the panel's raised surface.</summary>
    Brush PanelHeadingShadeOf(string name) => Shade(PanelColorOf(name), ShadeOn.PanelHeading, dark: true);

    /// <summary>
    /// The name as drawn. Every place that puts a character in front of the
    /// user goes through here, and nothing else does: a name stays real
    /// wherever it is a key (the filters, the drill-down, a colour, the
    /// count itself). If a total ever moves when names are hidden, something
    /// has started keying on a drawn name.
    /// </summary>
    string NameOf(string name) => HideNames && Shown.Cast.AliasOf(name) is { } alias ? alias : name;

    /// <summary>True when the name drawn for this character is their job,
    /// which is when printing the job again beside it would be noise.</summary>
    bool Aliased(string name) => HideNames && Shown.Cast.AliasOf(name) != null;

    /// <summary>The job that rides beside a name, or "" when the name is the job.</summary>
    string JobBadge(string name) => Aliased(name) ? "" : JobText(name);

    /// <summary>"BRD/THF", with a * when the character changed job over
    /// what is on screen; "" with no job on record.</summary>
    string JobText(string name)
    {
        var job = Roster.JobLabel(name);
        return job.Length > 0 && Roster.Switched(name) ? job + Switch : job;
    }

    /// <summary>The mark beside a job that was not the only one held.</summary>
    const string Switch = "*";

    /// <summary>A Job cell: the job, or a dash.</summary>
    string JobCell(string name) => JobText(name) is { Length: > 0 } job ? job : None;

    /// <summary>
    /// A Job cell's tooltip: the jobs in full, and each one changed to
    /// after, at its time on the session clock ("RDM75 / BLM37" over "then
    /// MNK75 / WAR37 at 00:19:17").
    /// </summary>
    string JobTip(string name)
    {
        var tip = Roster.JobTitle(name);
        foreach (var line in Roster.Switches(name))
        {
            var at = line.T is double t && Shown.Session.At(t) is double clock ? " at " + Format.Elapsed(clock) : "";
            tip += "\nthen " + Roster.Title(line.Job) + at;
        }
        return tip;
    }
}
