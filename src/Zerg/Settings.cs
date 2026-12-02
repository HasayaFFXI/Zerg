using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zerg.Core;

namespace Zerg;

/// <summary>Where a window was: its restored rectangle in physical pixels, as
/// GetWindowPlacement reports it, and whether it was maximized over that.</summary>
public sealed record Placement(int X, int Y, int Width, int Height, bool Maximized);

/// <summary>One table's columns, as the player has them (<see cref="Settings.Columns"/>).</summary>
public sealed class ColumnsKept
{
    /// <summary>The columns and groups in the order they stand, by key; the fixed ones are not listed.</summary>
    public List<string> Order { get; set; } = [];

    /// <summary>The columns hidden, by key.</summary>
    public List<string> Hidden { get; set; } = [];

    internal ColumnsKept Normal()
    {
        Order = Order?.Where(k => k is not null).ToList() ?? [];
        Hidden = Hidden?.Where(k => k is not null).ToList() ?? [];
        return this;
    }
}

/// <summary>What a Timeline plots (<see cref="Settings.Timelines"/>).</summary>
public sealed class TimelineKept
{
    /// <summary>Its lanes, top first, each a stat's key (<c>Zerg.Core/Plot</c>'s
    /// <c>PlotStat</c>). A key the section has not got is let go.</summary>
    public List<string> Lanes { get; set; } = [];

    /// <summary>Whose lines: "Characters", "Party", or (Healing) "Targets".</summary>
    public string Lines { get; set; } = "Characters";

    /// <summary>The window rates and ratios are read over, in seconds; 0 is to date.</summary>
    public int Window { get; set; } = 30;

    internal TimelineKept Normal()
    {
        Lanes = Lanes?.Where(k => k is not null).ToList() ?? [];
        Lines ??= "Characters";
        return this;
    }
}

/// <summary>
/// Everything Zerg remembers between runs, in
/// %LOCALAPPDATA%\VibeXI\zerg\settings.json. Best effort both ways: a missing
/// or unreadable file means defaults, and a failed save is logged and dropped.
///
/// <para><b>The file is the player's</b>, and may have been edited by hand or
/// written by another version. A value of the wrong shape costs that one
/// setting, which goes back to its default (<see cref="LenientJson"/>); a
/// <c>null</c> where a list or a word goes is the empty list or the default
/// word (<see cref="Normal"/>). Nothing in it can stop Zerg starting.</para>
/// </summary>
public sealed class Settings
{
    /// <summary>"Dark", as installed; "Light", or "System" (follow Windows).</summary>
    public string Theme { get; set; } = "Dark";

    /// <summary>The section on screen: "Damage", "Healing", "View" or "Compare".</summary>
    public string Section { get; set; } = "Damage";

    /// <summary>Which side of its parse the View section shows: "Damage" or
    /// "Healing". The parse itself is not kept, as Compare's runs are not.</summary>
    public string ViewMode { get; set; } = "Damage";

    /// <summary>What a Compare row was before its Overview had tabs:
    /// "Character" or "Job". Read once into <see cref="CompareOverviewBy"/>
    /// ("Job" is By job), then no longer written.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CompareBy { get; set; }

    /// <summary>Compare's Overview tab: "Characters", "Targets" or "Jobs".</summary>
    public string CompareOverviewBy { get; set; } = "Characters";

    /// <summary>Compare's Overview tab while Healing is compared: "Casters"
    /// (By caster) or "Targets" (By target), as the Healing section's.</summary>
    public string CompareHealOverviewBy { get; set; } = "Casters";

    /// <summary>Compare's cells carry A's figure on a line under B's.</summary>
    public bool CompareShowA { get; set; }

    /// <summary>Compare's cumulative chart: "Both" lines, or the "Gap" between them.</summary>
    public string ComparePace { get; set; } = "Both";

    /// <summary>The parses Compare last opened, from before there was one list
    /// for the View page and Compare alike. Read once into
    /// <see cref="RecentParses"/>, then no longer written.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? CompareRecent { get; set; }

    /// <summary>The parses last opened (anywhere: the View page, Explorer,
    /// Compare) or exported, whole paths, newest first, at most
    /// <see cref="RecentParsesKept"/>. The View page lists the newest that
    /// are still there, Compare's picker the first few; one gone is passed
    /// over, not forgotten, until newer ones push it off the end.</summary>
    public List<string> RecentParses { get; set; } = [];

    /// <summary>How many <see cref="RecentParses"/> are kept.</summary>
    public const int RecentParsesKept = 12;

    /// <summary>Which side of the two runs Compare shows: "Damage" or "Healing".
    /// The runs themselves are not kept: a parse is a megabyte or two.</summary>
    public string CompareMode { get; set; } = "Damage";

    /// <summary>Whether skillchain damage is counted, credited to whoever closed the chain.</summary>
    public bool Skillchains { get; set; } = true;

    /// <summary>Draw every character but the file's owner as their job. Kept
    /// between runs because a stream stays a stream: having to switch it back
    /// on each time is the one way to forget once and show the party's names.</summary>
    public bool HideNames { get; set; }

    /// <summary>The cumulative chart folds everyone under 5% into one line.</summary>
    public bool GroupSmallLines { get; set; } = true;

    /// <summary>
    /// What each Timeline plots where the player has changed it, by its
    /// pane's key ("line", "hline"): its lanes, whose lines, and the window
    /// rates and ratios are read over. A Timeline not here is as installed,
    /// the running total per character.
    /// </summary>
    public Dictionary<string, TimelineKept> Timelines { get; set; } = [];

    /// <summary>A floating Timeline's own lanes, at most two, where they
    /// were changed on the panel; a Timeline not here floats with the
    /// docked one's first two.</summary>
    public Dictionary<string, TimelineKept> PanelTimelines { get; set; } = [];

    /// <summary>How the Heals table lists the heals: "Spell", as installed
    /// (each character, their heals, the people each reached), "Caster"
    /// (each character, the people they healed, the heals on each) or
    /// "Target" (each person healed, who healed them, with what).</summary>
    public string HealsBy { get; set; } = "Spell";

    /// <summary>What the Support table lists: "Buffs", as installed (every
    /// buff, removal and ward) or "Enfeebles" (every enfeeble on a monster).</summary>
    public string SupportBy { get; set; } = "Buffs";

    /// <summary>Which tab the Filters pane shows: "Targets", as installed
    /// (By target), or "Types" (By damage type).</summary>
    public string FiltersBy { get; set; } = "Targets";

    /// <summary>Which tab the Overview pane shows: "Characters", as
    /// installed (By character), or "Targets" (By target).</summary>
    public string OverviewBy { get; set; } = "Characters";

    /// <summary>Which tab the Healing section's Overview shows: "Casters",
    /// as installed (By caster), or "Targets" (By target).</summary>
    public string HealOverviewBy { get; set; } = "Casters";

    /// <summary>What a build before <see cref="Columns"/> kept: the column
    /// groups the Overview's Columns menu had hidden ("ranged", "pet").
    /// Read once into <see cref="Columns"/>' "bars", then no longer
    /// written.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? HiddenColumns { get; set; }

    /// <summary>
    /// Each table's columns where the player has moved or hidden any, by
    /// the table's key ("bars", "actions", "targets", "types", "fights",
    /// "healers", "heals", "support"): the order of its columns and groups,
    /// and the columns hidden, each by key (<c>Zerg.Core/Layout/ColumnTable</c>).
    /// A table not here is as installed. A key a table has not got is let
    /// go, and a column the list leaves out is put back where it is written.
    /// </summary>
    public Dictionary<string, ColumnsKept> Columns { get; set; } = [];

    /// <summary>
    /// A floating panel's columns where the player has moved or hidden any
    /// there, by its table's key as <see cref="Columns"/> has them, and
    /// "hits", "casts" (a drill-down's list) and "live" (Compare's live
    /// panel). A table not here floats as it stands in the main window; a
    /// strip ("bars", "healers") and the three floating alone as installed.
    /// </summary>
    public Dictionary<string, ColumnsKept> PanelColumns { get; set; } = [];

    /// <summary>A character's row is shaded in their colour to the length of
    /// their share, wherever a character has a row or a heading, Compare's
    /// tables included. On as installed. Off, the row is plain and a small
    /// bar stands beside the share's figure. A file from before the key
    /// existed has none and gets the installed look.</summary>
    public bool ShadeCharacters { get; set; } = true;

    /// <summary>Every other row (a target, an action, a heal, a fight, a
    /// damage type) is shaded to its share in the neutral slate. On as
    /// installed. This key replaced <c>shadeActions</c> (off as installed,
    /// and the rows under a character only), which is no longer read, so
    /// every file starts with the neutral shades on.</summary>
    public bool ShadeNeutral { get; set; } = true;

    /// <summary>The low accuracy mark's threshold, in percent: Accuracy,
    /// Ranged Acc, WS Acc, Pet Acc and By target's Acc under it are marked in red, more
    /// strongly the lower they fall. 50 to 100; 90 as installed.</summary>
    public int LowAccuracy { get; set; } = Core.LowMark.Installed;

    /// <summary>How the Damage section's drill-down (and Compare's, on
    /// damage) cuts hits into columns: "Even", as installed; "Wide" or
    /// "Fine" (<see cref="Core.Binning"/>). Set in the drill-down's heading.</summary>
    public string DamageColumns { get; set; } = nameof(Core.Binning.Even);

    /// <summary>The same for the Healing section's, and Compare's on healing.</summary>
    public string HealingColumns { get; set; } = nameof(Core.Binning.Even);

    /// <summary>The colour of Compare's run A, the baseline, as it is
    /// written ("#3987E5"). Null, as installed: the colour the theme in use
    /// has for it (teal). Once set, the one colour serves both themes. It
    /// belongs to the slot: Swap exchanges the parses, not the colours. A
    /// file from before the key existed has none and gets the installed
    /// colour; so does a value that is not a colour.</summary>
    public string? RunA { get; set; }

    /// <summary>The same for run B, the run compared with it (violet as installed).</summary>
    public string? RunB { get; set; }

    /// <summary>What a floating panel's backdrop is drawn at until its own
    /// slider is moved, 15 to 100 percent. Set on the Settings page.</summary>
    public int PanelOpacity { get; set; } = Core.PanelOpacities.Initial;

    /// <summary>The panels whose own slider has been moved, by panel key.
    /// Their value outranks the default.</summary>
    public Dictionary<string, int> PanelOpacities { get; set; } = [];

    /// <summary>The draw frequency: how many times a second everything the
    /// clock moves (the elapsed time, every DPS and HPS, a cumulative chart's
    /// live edge) is redrawn, 1 to 60. Set on the Settings page.</summary>
    public int DrawFrequency { get; set; } = Core.DrawRate.Initial;

    /// <summary>The panels that were floating when Zerg was last closed, by
    /// panel key. They come back at the next start, each where it was.</summary>
    public List<string> OpenPanels { get; set; } = [];

    /// <summary>The keys that switch the floating panels between click-through
    /// and clickable, from any application. Chosen on the Settings page: a chord
    /// another program already holds cannot be had, and this is the way round it.</summary>
    public string ClickThroughKey { get; set; } = Core.KeyChord.Default;

    /// <summary>The folder the addon's event files are looked for in, chosen
    /// on the Settings page. Null is the addon's own
    /// (<see cref="AppInfo.DefaultEventsDir"/>), so a default that moves in
    /// a later build moves for everyone who never chose.</summary>
    public string? EventsDir { get; set; }

    /// <summary>Window placement by name: "main", and "panel:" plus its key
    /// for each floating panel.</summary>
    public Dictionary<string, Placement> Windows { get; set; } = [];

    /// <summary>
    /// How each section's panes are arranged, where that is not as
    /// installed: an object with a tree of splits per section ("Damage",
    /// "Healing", "Compare"), each split a share of its room and each pane
    /// by its key, with which are folded. Zerg.Core/Layout/SplitTree.Json
    /// has the form and reads it (PaneLayouts.Read, PaneLayouts.Write).
    ///
    /// <para>Null, as installed, and then the key is not written at all: a
    /// file from before arrangements were saved has none, and gets the
    /// installed ones. A section it does not mention is as installed.</para>
    ///
    /// <para>Kept as whatever JSON it is, and made sense of by the view
    /// model. Typed any more exactly, one wrong value under it (a file
    /// edited by hand, or cut short) would make the whole settings file
    /// unreadable, and every other setting would be lost with it.</para>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Layouts { get; set; }

    /// <summary>The arrangement is locked: no rule can be dragged and no
    /// pane moved, and the headings' grips are not drawn. Remembered,
    /// because an arrangement locked for being settled should stay locked.
    /// Not as installed.</summary>
    public bool LayoutLocked { get; set; }

    /// <summary>
    /// How each table is listed where a player pressed a column heading, by
    /// the table's key ("bars", "actions", "healers", "heals", "targets",
    /// "types", "hits", "casts"): the column and the way, "damage desc"
    /// (<see cref="TableOrder"/>). A table not here is in its own order. A
    /// value that does not read, or names a column the table does not have,
    /// costs that table its order alone.
    /// </summary>
    public Dictionary<string, string> Sorts { get; set; } = [];

    /// <summary>Keys this build doesn't know, written by a newer one, kept
    /// as they were so going back a version and forward again loses nothing.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary><see cref="Theme"/> as the choice it names; anything else is
    /// dark, as installed. Not saved: computed.</summary>
    [JsonIgnore]
    internal ThemeChoice ThemeChoice => Theme switch
    {
        "Light" => ThemeChoice.Light,
        "System" => ThemeChoice.System,
        _ => ThemeChoice.Dark,
    };

    /// <summary><see cref="DamageColumns"/> or <see cref="HealingColumns"/>
    /// as the rule it names; anything else is Even, as installed.</summary>
    internal Core.Binning Binning(bool healing) => (healing ? HealingColumns : DamageColumns) switch
    {
        nameof(Core.Binning.Wide) => Core.Binning.Wide,
        nameof(Core.Binning.Fine) => Core.Binning.Fine,
        _ => Core.Binning.Even,
    };

    // ---------------------------------------------------------------- file

    static string FilePath => Path.Combine(AppInfo.DataDir, "settings.json");

    static readonly JsonSerializerOptions Json = LenientJson.Options(new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // The file is for a person to read: "Ctrl+Alt+Z" is written as
        // that, not with its plus signs escaped.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    public static Settings Load()
    {
        string text;
        try
        {
            text = File.ReadAllText(FilePath);
        }
        catch (FileNotFoundException) { return new Settings(); }
        catch (DirectoryNotFoundException) { return new Settings(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write($"settings: can't read {FilePath} ({e.Message}); using defaults");
            return new Settings();
        }

        bool lost = false;
        var settings = LenientJson.Read<Settings>(text, Json, (key, why) =>
        {
            Log.Write($"settings: {key} could not be read ({why}); it is back to its default");
            lost = true;
        });
        if (settings is null)
        {
            Log.Write($"settings: {FilePath} is not a settings file; using defaults");
            lost = true;
        }
        // Kept for a bug report: the next save overwrites the original.
        if (lost)
        {
            try { File.Copy(FilePath, FilePath + ".bad", overwrite: true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return (settings ?? new Settings()).Normal();
    }

    /// <summary>
    /// Every list and word there, whatever the file said: JSON's <c>null</c>
    /// is read into a list or a string as null, and nothing downstream
    /// expects one. Null entries inside a list go too.
    /// </summary>
    internal Settings Normal()
    {
        var installed = new Settings();
        Theme ??= installed.Theme;
        DamageColumns ??= installed.DamageColumns;
        HealingColumns ??= installed.HealingColumns;
        Section ??= installed.Section;
        ViewMode ??= installed.ViewMode;
        HealsBy ??= installed.HealsBy;
        SupportBy ??= installed.SupportBy;
        FiltersBy ??= installed.FiltersBy;
        OverviewBy ??= installed.OverviewBy;
        HealOverviewBy ??= installed.HealOverviewBy;
        if (CompareBy is not null)
        {
            CompareOverviewBy = CompareBy == "Job" ? "Jobs" : "Characters";
            CompareBy = null;
        }
        CompareOverviewBy ??= installed.CompareOverviewBy;
        CompareHealOverviewBy ??= installed.CompareHealOverviewBy;
        ComparePace ??= installed.ComparePace;
        RecentParses = [.. (RecentParses ?? []).Concat(CompareRecent ?? [])
                           .Where(n => !string.IsNullOrWhiteSpace(n))
                           .Distinct(StringComparer.OrdinalIgnoreCase).Take(RecentParsesKept)];
        CompareRecent = null;
        CompareMode ??= installed.CompareMode;
        ClickThroughKey ??= installed.ClickThroughKey;
        OpenPanels = OpenPanels?.Where(n => n is not null).ToList() ?? [];
        HiddenColumns = HiddenColumns?.Where(n => n is not null).ToList();
        Columns = Columns?.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value.Normal()) ?? [];
        PanelColumns = PanelColumns?.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value.Normal()) ?? [];
        PanelOpacities ??= [];
        Sorts = Sorts?.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value) ?? [];
        Timelines = Timelines?.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value.Normal()) ?? [];
        PanelTimelines = PanelTimelines?.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value.Normal()) ?? [];
        Windows = Windows?.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value) ?? [];
        return this;
    }

    /// <summary>Written to a temporary file and moved into place, so a crash or
    /// a full disk mid-write never leaves half a settings file.</summary>
    public void Save()
    {
        var tmp = FilePath + ".tmp";
        try
        {
            Directory.CreateDirectory(AppInfo.DataDir);
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write($"settings: can't save {FilePath} ({e.Message})");
        }
    }
}
