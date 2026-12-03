using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Core;

namespace Zerg;

/// <summary>
/// One line of a pick button's menu: a target (or a damage type) and what it
/// came to, or the line that leads them, "All targets".
/// </summary>
public sealed partial class PickRow(string key, Action<string> flip) : Row(key)
{
    /// <summary>How long the bar beside a share is, in units.</summary>
    public const double BarLength = 34;

    /// <summary>The line that stands for everything: ticked while nothing is isolated.</summary>
    public bool IsAll => Key == PickFilter.All;

    [ObservableProperty] private string name = "";
    public override string ToString() => Name;
    /// <summary>It is isolated; on the leading line, nothing is.</summary>
    [ObservableProperty] private bool ticked;
    /// <summary>What a screen reader is told of a ticked line: the tick is a mark.</summary>
    [ObservableProperty] private string status = "";

    /// <summary>Over one parse: the damage, and that out of the damage to them all.</summary>
    [ObservableProperty] private string damage = "";
    [ObservableProperty] private string share = "";
    /// <summary>The bar beside the share, in units: this one's damage out
    /// of the largest's. The leading line has none.</summary>
    [ObservableProperty] private double bar;

    /// <summary>Over two runs: the damage in each.</summary>
    [ObservableProperty] private string a = "";
    [ObservableProperty] private string b = "";

    /// <summary>Run by the press, not by the tick: a line of a menu is
    /// chosen, and the tick follows what choosing it did.</summary>
    [RelayCommand]
    void Flip() => flip(Key);
}

/// <summary>
/// One line of the By target or the By damage type table over one parse:
/// a target, or a damage type, with what it came to, and a row to press,
/// which isolates it (or, isolated, lets it go) as its line of the pick
/// button's menu does. Kept from one count to the next and told what
/// changed. What <c>Views/TallyCard</c> draws; the Compare section's rows,
/// which are of two runs, are <see cref="ComparePickRow"/>, and the two
/// kinds of row say <see cref="Isolated"/>, <see cref="Dimmed"/>,
/// <see cref="Tip"/> and <c>PickCommand</c> alike, for the styles they
/// share (<c>SidePick</c> and the three after it, in <c>App.xaml</c>).
/// </summary>
public sealed partial class TallyRow(string key, Action<string> flip) : Row(key)
{
    [ObservableProperty] private string name = "";
    public override string ToString() => Name;
    [ObservableProperty] private string damage = "";
    /// <summary>Out of the damage to them all, or of every type.</summary>
    [ObservableProperty] private string share = "";
    /// <summary>How long the row's shade is, or the bar beside its share:
    /// this one's damage out of the largest's in the table.</summary>
    [ObservableProperty] private double fraction;
    /// <summary>By target only: the party's Accuracy at this target, and its
    /// weaponskills' average and share of the damage to it
    /// (<see cref="Counting.ByTarget"/>); dashes where there is nothing to measure.</summary>
    [ObservableProperty] private string accuracy = "";
    /// <summary>The same Accuracy as a rate, for the low accuracy mark; null for a dash.</summary>
    [ObservableProperty] private double? accuracyRate;
    [ObservableProperty] private string wsAvg = "";
    [ObservableProperty] private string wsShare = "";
    /// <summary>By target only: how long the party took to kill one of this
    /// name, on average; a dash where none was killed.</summary>
    [ObservableProperty] private string killTime = "";
    /// <summary>Damage is isolated to this one, alone or among others.</summary>
    [ObservableProperty] private bool isolated;
    /// <summary>Damage is isolated to others and not this one.</summary>
    [ObservableProperty] private bool dimmed;
    [ObservableProperty] private string tip = "";

    /// <summary>The rows that name no target are a line of the table, with nothing to isolate.</summary>
    public bool CanPick => Key != PickFilter.Rest;

    [RelayCommand(CanExecute = nameof(CanPick))]
    void Pick() => flip(Key);
}

/// <summary>
/// What damage is isolated to, along one line of cut, and the list it is
/// picked from: what a pick button (<c>Views/PickButton</c>) and its menu
/// are drawn from, and, over one parse, the table that lists the same
/// (<c>Views/TallyCard</c>: the Damage section's By target and By damage
/// type panes). There are two kinds, by target (<see cref="OfTargets"/>)
/// and by damage type (<see cref="OfTypes"/>), and the Damage section has
/// one of each, over the session or the parse open in the View section,
/// and the Compare section one of each of its own, over its two runs.
///
/// <para><b>Several can be picked.</b> None picked is everything. The list
/// is largest first (<see cref="Targets.Menu"/>; over two runs, by run B's)
/// and names every one whatever is picked, each with its own total, so one
/// is seen among the rest. It is ranked as the menu opens and holds that
/// order while it is open (<see cref="Held"/>), so the next is picked from
/// the same place while a session counts under it. The
/// table lists the same ones as the Compare section's tables do: targets
/// largest first (<see cref="Targets.Ranked"/>), damage types in that
/// table's own order (<see cref="DamageTypes.Listed"/>).</para>
///
/// <para><b>What is picked is not kept.</b> It is not a setting: a target
/// belongs to the pull it was fought in. Whoever owns this empties it
/// (<see cref="Reset"/>) when what it lists changes hands: Start, a new
/// event file, another parse.</para>
///
/// <para>One that is picked stays on the list while nothing that counts
/// was dealt to it (its character not isolated, skillchains switched off), with
/// dashes: a filter that could not be seen could not be taken off.</para>
/// </summary>
public sealed partial class PickFilter : ObservableObject
{
    /// <summary>The key of the leading line. Nothing that can be picked has
    /// it: a row that names no target cannot be.</summary>
    public const string All = "";
    /// <summary>The key of the table's line for what named nothing to pick
    /// (the rows that name no target). No name is it: no name holds a
    /// control character.</summary>
    public static readonly string Rest = ((char)1).ToString();
    const string None = "—";

    readonly HashSet<string> picked = new(StringComparer.Ordinal);
    readonly Func<string, string> called;
    readonly Func<string, string> busy;
    readonly string idle;
    /// <summary>The words that differ between the two kinds, for a table's row and its pane.</summary>
    readonly Words words;

    /// <param name="Pick">What the pointer is told a press on a table's row does, of a name.</param>
    /// <param name="Rest">What the pointer is told of the line that cannot be picked.</param>
    /// <param name="Note">What a table's pane says after its title while nothing is isolated.</param>
    /// <param name="Order">The lines of a table in the order it lists them,
    /// those picked that came to nothing among them (with no total).</param>
    sealed record Words(string Clear, string ShareTip, Func<string, string> Pick, string Rest, string Note,
                        Func<IReadOnlyList<TargetTotal>, IReadOnlyCollection<string>, List<TargetTotal>> Order);

    PickFilter(bool paired, string word, string allRow, string clearName, string clearTip, string idle,
           Func<string, string> busy, Words words, Func<string, string>? called = null, bool hasFigures = false,
           string amount = "Damage")
    {
        (Paired, Word, AllRow, ClearName, ClearTip, HasFigures) = (paired, word, allRow, clearName, clearTip, hasFigures);
        Amount = amount;
        (this.idle, this.busy, this.called, this.words) = (idle, busy, called ?? (k => k), words);
        tip = idle;
        tableNote = words.Note;
    }

    /// <summary>By target.</summary>
    /// <param name="paired">Over the Compare section's two runs, and not one parse.</param>
    public static PickFilter OfTargets(bool paired) => new(paired, "Target", "All targets",
        "Clear the target filter", "Count every target again",
        "Count only the damage dealt to the targets you pick. Every target counts now.",
        names => "Counting only the damage dealt to " + names + ". No DPS is given meanwhile: the clock is the " +
                 (paired ? "whole run’s" : "session’s") + ", not the time a target was fought.",
        new Words("Clear the isolated targets", "Out of the damage dealt to every target",
                  name => "Count only the damage dealt to " + name, "Damage that named no target",
                  "Party damage by target · select one to isolate it",
                  (list, picked) => Targets.Ranked(list, picked)),
        hasFigures: true);

    /// <summary>By damage type. A key is a type as a row has it ("ws"); it
    /// is called what its line of the By damage type table is
    /// ("Weaponskills").</summary>
    /// <param name="paired">Over the Compare section's two runs, and not one parse.</param>
    public static PickFilter OfTypes(bool paired) => new(paired, "Type", "All types",
        "Clear the type filter", "Count every type of damage again",
        "Count only the damage of the types you pick. Every type counts now.",
        names => "Counting only " + names + " damage.",
        new Words("Clear the isolated types", "Out of the damage of every type",
                  name => "Count only " + name + " damage", "Damage that named no type",
                  "Where the party’s damage came from · select a type to isolate it",
                  (list, picked) => DamageTypes.Listed(list, picked)),
        DamageTypes.Label);

    /// <summary>By character: the Character button and the
    /// Overview table's rows. A key is a character's real name;
    /// it is called what <paramref name="called"/> draws it as (their job,
    /// while names are hidden). Its table is that card's, not this one's.</summary>
    /// <param name="paired">Over the Compare section's two runs, and not one
    /// parse: so for this and the three healing filters below, as for
    /// <see cref="OfTargets"/>. A paired filter is drawn by
    /// <see cref="Draw(IReadOnlyList{PairTotal}, double, double)"/>.</param>
    public static PickFilter OfCharacters(Func<string, string> called, bool paired = false) => new(paired, "Character", "All characters",
        "Clear the character filter", "Count every character again",
        "Count only the damage of the characters you pick. Every character counts now.",
        names => "Counting only the damage dealt by " + names + ".",
        new Words("Clear the isolated characters", "Out of the damage of every character",
                  name => "Count only the damage dealt by " + name, "",
                  "Total dealt this session · select a character to isolate them",
                  (list, _) => [.. list]),
        called);

    /// <summary>By caster: the Healing section's (or Compare's) Caster
    /// button and its Overview's boxes. The Healing section's own: it cuts
    /// the healing and the support, and no damage.</summary>
    public static PickFilter OfHealers(Func<string, string> called, bool paired = false) => new(paired, "Caster", "All casters",
        "Clear the caster filter", "Count every caster again",
        "Count only the healing of the casters you pick. Every caster counts now.",
        names => "Counting only the healing done by " + names + ".",
        new Words("Clear the isolated casters", "Out of the healing of every caster",
                  name => "Count only the healing done by " + name, "",
                  "Total healed this session · select a caster to isolate them",
                  (list, _) => [.. list]),
        called, amount: "Healing");

    /// <summary>By target of a heal: who was healed. The
    /// Healing section's Target button and its Overview's boxes. It cuts
    /// the heals alone. A key is a character's real name.</summary>
    public static PickFilter OfHealTargets(Func<string, string> called, bool paired = false) => new(paired, "Target", "All targets",
        "Clear the healed target filter", "Count the healing on every target again",
        "Count only the healing done to the targets you pick. Every target counts now.",
        names => "Counting only the healing done to " + names + ".",
        new Words("Clear the isolated targets", "Out of the healing on every target",
                  name => "Count only the healing done to " + name, "",
                  "Everyone healed · select one to isolate them",
                  (list, _) => [.. list]),
        called, amount: "Healing");

    /// <summary>By spell: the Healing section's (or Compare's) Spell
    /// button. A key is a heal as its line names it (<see cref="HealEvent.Spell"/>).
    /// It cuts the heals alone.</summary>
    public static PickFilter OfSpells(bool paired = false) => new(paired, "Spell", "All spells",
        "Clear the spell filter", "Count every spell again",
        "Count only the healing of the spells you pick. Every spell counts now.",
        names => "Counting only the healing of " + names + ".",
        new Words("Clear the isolated spells", "Out of the healing of every spell",
                  name => "Count only the healing of " + name, "",
                  "Every heal by name · select one to isolate it",
                  (list, _) => [.. list]),
        amount: "Healing");

    /// <summary>What a menu's figures are: "Damage", or "Healing" for the
    /// Healing section's.</summary>
    public string Amount { get; }

    /// <summary>The list is of two runs, a column each; otherwise of one
    /// parse, with each one's share.</summary>
    public bool Paired { get; }
    /// <summary>The table has Acc, WS Avg and WS % columns: by target, and
    /// not by type, where a type is a column of its own.</summary>
    public bool HasFigures { get; }
    /// <summary>What the button is called, and its menu's first column: "Target", "Type".</summary>
    public string Word { get; }
    /// <summary>The line that leads the menu: "All targets".</summary>
    public string AllRow { get; }
    /// <summary>What the mark that clears is called, and told the pointer.</summary>
    public string ClearName { get; }
    public string ClearTip { get; }

    /// <summary>What the link that clears is called in that table's
    /// heading, where the button's own mark has another name: both can be
    /// on screen, and a script presses each by its name.</summary>
    public string TableClearName => words.Clear;
    /// <summary>What the pointer is told of the table's Share column.</summary>
    public string ShareTip => words.ShareTip;

    /// <summary>What the pointer is told a press on a table's row does
    /// while nothing is isolated: "Count only the damage dealt to Kirin".</summary>
    public string PickTip(string name) => words.Pick(name);

    /// <summary>What the pointer is told of a table's row, whichever
    /// section's table it is in.</summary>
    /// <param name="pick">What a press does while nothing is isolated
    /// (<see cref="PickTip"/>); null for a line that cannot be picked.</param>
    public string RowTip(string name, bool isolated, bool dimmed, string? pick) =>
        pick is null ? words.Rest : TipOf(name, isolated, dimmed, pick);

    /// <summary>What the pointer is told of a row that can be picked, in
    /// any table of any section: <paramref name="pick"/> while nothing is
    /// isolated, and what a press does now while something is.</summary>
    public static string TipOf(string name, bool isolated, bool dimmed, string pick) =>
        isolated ? "Isolated: only this is counted. Press to let it go"
        : dimmed ? "Isolate " + name + " as well"
        : pick;

    /// <summary>What a table's pane says after its title: what the table
    /// is and that its rows pick, or how many of them are isolated.</summary>
    /// <param name="listed">How many lines the table has that can be picked.</param>
    public string NoteOf(int listed) =>
        picked.Count > 0 ? picked.Count + " of " + listed + " isolated · select another to add it" : words.Note;

    /// <summary>What is picked changed, by a press here.</summary>
    public event Action? Changed;

    public ObservableCollection<PickRow> Rows { get; } = [];

    /// <summary>Over one parse, the same as a table: every one largest
    /// first, each a row to press (<c>Views/TallyCard</c>). Empty over two
    /// runs: the Compare section's tables are its sheet's.</summary>
    public ObservableCollection<TallyRow> Table { get; } = [];
    /// <summary>The table's order, as its headings set it; null over two runs, which have no table.</summary>
    public ColumnSort? Sort { get; set; }
    /// <summary>The table's columns, where the player has moved or hidden them; null over two runs.</summary>
    public TableColumns? Columns { get; set; }
    /// <summary>The table has a line: something was dealt, or something is picked.</summary>
    [ObservableProperty] private bool hasTable;
    /// <summary>What the table's pane says after its title (<see cref="NoteOf"/>).</summary>
    [ObservableProperty] private string tableNote;

    /// <summary>What the button says is picked: "All", "Kirin", "Genbu +2".</summary>
    [ObservableProperty] private string label = Targets.Label([]);
    /// <summary>Something is isolated: the button is lit, and can clear.</summary>
    [ObservableProperty] private bool isOn;
    [ObservableProperty] private string tip;
    /// <summary>What goes after a card's name where the button cannot be
    /// seen, on a floating panel's bar: " · Kirin", or "".</summary>
    [ObservableProperty] private string scope = "";

    /// <summary>The keys picked.</summary>
    public IReadOnlyCollection<string> Picked => picked;

    /// <summary>Everything picked as it is called, in order: "Genbu, Kirin".</summary>
    public string Names => string.Join(", ", Targets.SortedBy(picked, called).Select(called));

    /// <summary>What a count is handed: the keys picked, or null for everything.</summary>
    public IReadOnlySet<string>? Only => Targets.Only(picked);

    void Flip(string key)
    {
        if (key == All)
        {
            if (picked.Count == 0) return;
            picked.Clear();
        }
        else if (!picked.Remove(key)) picked.Add(key);
        Said();
        Changed?.Invoke();
    }

    /// <summary>Everything counts again.</summary>
    [RelayCommand]
    void Clear() => Flip(All);


    /// <summary>
    /// Empties what is picked without saying so: for the owner, which is
    /// about to count again anyway. True when anything was picked.
    /// </summary>
    public bool Reset()
    {
        if (picked.Count == 0) return false;
        picked.Clear();
        Said();
        return true;
    }

    /// <summary>
    /// Puts back what was picked when this list was last on screen, without
    /// saying so: for the owner, which is about to count again anyway. Keys
    /// the next count does not list stay picked, as a pick that came to
    /// nothing does.
    /// </summary>
    public void Set(IEnumerable<string> keys)
    {
        picked.Clear();
        picked.UnionWith(keys);
        Said();
    }

    void Said()
    {
        Label = Targets.Label(picked.Select(called).ToList());
        IsOn = picked.Count > 0;
        Scope = IsOn ? " · " + Label : "";
        Tip = IsOn ? busy(Names) : idle;
        foreach (var row in Rows) Tick(row);
        foreach (var row in Table) Mark(row);
        TableNote = NoteOf(pickable);
    }

    /// <summary>How many lines the table, or the menu where the table is
    /// another card's, has that can be picked, as last drawn.</summary>
    int pickable;

    /// <summary>What a row of another card's table that picks is told, as
    /// what is picked leaves it: the Damage and Healing by character tables'.</summary>
    public (bool Isolated, bool Dimmed, string Tip) Marks(string key, string name)
    {
        bool isolated = picked.Contains(key), dimmed = picked.Count > 0 && !isolated;
        return (isolated, dimmed, TipOf(name, isolated, dimmed, PickTip(name)));
    }

    void Tick(PickRow row)
    {
        row.Ticked = row.IsAll ? picked.Count == 0 : picked.Contains(row.Key);
        row.Status = row.Ticked && !row.IsAll ? "isolated" : "";
    }

    /// <summary>A table's row, as what is picked leaves it: isolated,
    /// dimmed beside the isolated, or neither. Its name is set first.</summary>
    void Mark(TallyRow row)
    {
        row.Isolated = row.CanPick && picked.Contains(row.Key);
        row.Dimmed = picked.Count > 0 && !row.Isolated;
        row.Tip = RowTip(row.Name, row.Isolated, row.Dimmed, row.CanPick ? PickTip(row.Name) : null);
    }

    /// <summary>The menu is open: its lines keep their order (<see cref="Targets.Menu"/>'s
    /// <c>held</c>). Set by the pick button as it opens and shuts it.</summary>
    public bool Held
    {
        get => held;
        set
        {
            if (held == value) return;
            held = value;
            // Shut, it is ranked again now, and not at the next count: a
            // paused session may not count again before it is next opened.
            // Only the lines it has are moved: none is made or dropped.
            if (!held && Rows.Count > 0)
                Zerg.Rows.Sync(Rows, [All, .. Targets.Menu(Rows.Where(r => !r.IsAll).Select(r => r.Key), menuBy, called)],
                               k => k, k => new PickRow(k, Flip), (_, _) => { });
        }
    }
    bool held;

    /// <summary>What each line of the menu came to as last drawn (run B's,
    /// over two runs): what the menu is ranked by.</summary>
    Dictionary<string, double> menuBy = new(StringComparer.Ordinal);

    /// <summary>Every key on the menu: those that have an amount, and those
    /// picked, largest first (<see cref="Targets.Menu"/>), in the order they
    /// stand while it is open.</summary>
    List<string> Listed(IEnumerable<string> hit) =>
        [All, .. Targets.Menu(hit.Concat(picked), menuBy, called,
                              held ? Rows.Where(r => !r.IsAll).Select(r => r.Key).ToList() : null)];

    /// <summary>
    /// The list over one parse: each one's damage, and its share of the
    /// damage to them all.
    /// </summary>
    /// <param name="whole">The damage to them all: the first line's figure.</param>
    /// <param name="draw">A name as it is drawn (a player's, while names are hidden).</param>
    /// <param name="figures">Each one's Accuracy and weaponskill figures, by
    /// key (<see cref="Counting.ByTarget"/>), for a table that has them.</param>
    /// <param name="kills">The session's kills, for a list of targets: each
    /// name with how many of it were killed, "Tiger (10)", and their average
    /// kill time.</param>
    /// <param name="table">Whether the table is drawn as well as the menu:
    /// not while it cannot be seen. Its rows would be measured and drawn
    /// all the same, hidden (WPF lays out what changes under a collapsed
    /// element), and it is drawn from the last count when it comes on screen.</param>
    public void Draw(IReadOnlyList<TargetTotal> list, double whole, Func<string, string> draw,
                     IReadOnlyDictionary<string, SplitFigures>? figures = null, KillTotals? kills = null,
                     bool table = true)
    {
        string Named(string k) => Kills.Counted(draw(called(k)), kills?.KillsOf(k) ?? 0);
        double? KillTime(string k) => kills is null ? null : KillTotals.AverageLength(kills.Fights.Where(f => f.Target == k));
        var by = list.ToDictionary(t => t.Name, t => t.Total, StringComparer.Ordinal);
        double most = RowMarks.Largest(by.Values);
        menuBy = by;
        Zerg.Rows.Sync(Rows, Listed(by.Keys), k => k, k => new PickRow(k, Flip), (row, k) =>
        {
            Tick(row);
            if (row.IsAll)
            {
                row.Name = AllRow;
                row.Damage = Format.Int(whole);
                row.Share = whole > 0 ? "100%" : None;
                row.Bar = 0;
                return;
            }
            row.Name = Named(k);
            bool hit = by.TryGetValue(k, out var v);
            row.Damage = hit ? Format.Int(v) : None;
            row.Share = hit && whole > 0 ? Format.Num(v / whole * 100, 1) + "%" : None;
            row.Bar = hit ? PickRow.BarLength * RowMarks.Fraction(v, most) : 0;
        });
        if (!table) return;

        // The same as a table, in the table's order (a target's by what it
        // took, a type's its own), whatever is picked that came to nothing
        // among them, then what named nothing to pick. A row is kept from
        // one count to the next and moved when its place changes. Ordered
        // by a heading, the line that names nothing stays last.
        var lines = words.Order(list, picked);
        if (Sort != null) lines = Sort.Order(lines, column => KeyOf(column, draw, figures, KillTime));
        double rest = Targets.Unnamed(list, whole);
        if (rest > 0) lines.Add(new TargetTotal(Rest, rest));
        Zerg.Rows.Sync(Table, lines, t => t.Name, t => new TallyRow(t.Name, Flip), (row, t) =>
        {
            bool hit = !double.IsNaN(t.Total);
            row.Name = row.CanPick ? Named(t.Name) : None;
            row.Damage = hit ? Format.Int(t.Total) : None;
            row.Share = hit && whole > 0 ? Format.Num(t.Total / whole * 100, 1) + "%" : None;
            row.Fraction = hit ? RowMarks.Fraction(t.Total, most) : 0;
            SplitFigures? f = figures != null && figures.TryGetValue(row.CanPick ? t.Name : "", out var x) ? x : null;
            row.Accuracy = Percent(f?.AutoAcc);
            row.AccuracyRate = f?.AutoAcc;
            row.WsAvg = f?.WsAvg is double avg ? Format.Int(avg) : None;
            row.WsShare = Percent(f?.WsShare);
            row.KillTime = row.CanPick && KillTime(t.Name) is double ms ? Format.Elapsed(ms, tenths: true) : None;
            Mark(row);
        });
        HasTable = Table.Count > 0;
        pickable = Table.Count(r => r.CanPick);
        TableNote = NoteOf(pickable);
    }

    /// <summary>
    /// The menu alone, for a filter whose table is another card's (by
    /// character, by healer): each one's damage, or healing, and its share
    /// of <paramref name="whole"/>. What it is called is asked again each
    /// time, so the button and the menu follow names being hidden.
    /// </summary>
    public void DrawMenu(IReadOnlyList<TargetTotal> list, double whole)
    {
        var by = list.ToDictionary(t => t.Name, t => t.Total, StringComparer.Ordinal);
        double most = RowMarks.Largest(by.Values);
        menuBy = by;
        Zerg.Rows.Sync(Rows, Listed(by.Keys), k => k, k => new PickRow(k, Flip), (row, k) =>
        {
            if (row.IsAll)
            {
                row.Name = AllRow;
                row.Damage = Format.Int(whole);
                row.Share = whole > 0 ? "100%" : None;
                row.Bar = 0;
                return;
            }
            row.Name = called(k);
            bool hit = by.TryGetValue(k, out var v);
            row.Damage = hit ? Format.Int(v) : None;
            row.Share = hit && whole > 0 ? Format.Num(v / whole * 100, 1) + "%" : None;
            row.Bar = hit ? PickRow.BarLength * RowMarks.Fraction(v, most) : 0;
        });
        pickable = Rows.Count - 1;
        Said();
    }

    static string Percent(double? x) => x is double v ? Format.Num(v * 100, 1) + "%" : None;

    /// <summary>What each column of the table is ordered by: what it
    /// prints, a dash (a pick that came to nothing) being nothing. Share is
    /// the damage over one whole, so it goes as Damage does.</summary>
    SortKey<TargetTotal>? KeyOf(string column, Func<string, string> draw, IReadOnlyDictionary<string, SplitFigures>? figures,
                                Func<string, double?> killTime)
    {
        SplitFigures? Of(TargetTotal t) => figures != null && figures.TryGetValue(t.Name, out var f) ? f : null;
        return column switch
        {
            "name" => SortKey<TargetTotal>.Of(t => draw(called(t.Name))),
            "damage" or "share" => SortKey<TargetTotal>.Of(t => t.Total),
            "accuracy" => SortKey<TargetTotal>.Of(t => Of(t)?.AutoAcc),
            "wsAvg" => SortKey<TargetTotal>.Of(t => Of(t)?.WsAvg),
            "wsShare" => SortKey<TargetTotal>.Of(t => Of(t)?.WsShare),
            "killTime" => SortKey<TargetTotal>.Of(t => killTime(t.Name)),
            _ => null,
        };
    }

    /// <summary>The list over two runs: each one's damage in each.</summary>
    /// <param name="wholeA">The damage to them all in run A.</param>
    public void Draw(IReadOnlyList<PairTotal> list, double wholeA, double wholeB)
    {
        var by = list.ToDictionary(t => t.Key, StringComparer.Ordinal);
        // Ranked by run B's, the run measured against A.
        menuBy = list.ToDictionary(t => t.Key, t => t.B, StringComparer.Ordinal);
        Zerg.Rows.Sync(Rows, Listed(by.Keys), k => k, k => new PickRow(k, Flip), (row, k) =>
        {
            Tick(row);
            if (row.IsAll)
            {
                (row.Name, row.A, row.B) = (AllRow, Format.Int(wholeA), Format.Int(wholeB));
                return;
            }
            row.Name = called(k);
            (row.A, row.B) = by.TryGetValue(k, out var t) ? (Format.Int(t.A), Format.Int(t.B)) : (None, None);
        });
    }
}
