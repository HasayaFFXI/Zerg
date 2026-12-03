using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zerg.Core;

namespace Zerg;

// The rows the lists in both sections are made of. Each is kept from one
// count to the next and only told what changed, so a new total rewrites one
// cell: a list that was rebuilt on every poll would lose the keyboard focus
// and the scroll position several times a second.

/// <summary>A row that lasts across counts. <see cref="Key"/> says which row
/// it is; it never changes, whatever the row is drawn as.</summary>
public abstract class Row(string key) : ObservableObject
{
    public string Key { get; } = key;

    /// <summary>What a screen reader calls the row: the name as drawn, never
    /// the key, which is a real name even while names are hidden.</summary>
    public abstract override string ToString();
}

/// <summary>One row of the Overview pane's table. By character, a
/// character's heading, and while it is open their targets under it
/// (<see cref="Nested"/>, <see cref="IsTarget"/>); By target, a target's
/// heading (<see cref="IsTarget"/>) and the characters under it. A heading
/// is pressed to show or put away what is under it; a row under one is
/// pressed to tick its box. The box isolates (<see cref="Ticked"/>).</summary>
/// <param name="press">What a press on the row does: fold, or tick.</param>
/// <param name="tick">What a press on the box does.</param>
public sealed partial class ActorRow(string key, Action<string> press, Action<string> tick) : Row(key)
{
    /// <summary>The row names a target: no swatch, no job.</summary>
    public bool IsTarget { get; init; }
    /// <summary>The row is shaded in the neutral slate, not a character's
    /// colour: a target's row, under a character or a heading of its own.</summary>
    public bool Neutral => IsTarget;
    /// <summary>A row under a heading.</summary>
    public bool Nested { get; init; }
    /// <summary>A heading's rows show under it.</summary>
    [ObservableProperty] private bool open;
    /// <summary>After a target's name: how many of it were killed, "(4)"; none for none.</summary>
    [ObservableProperty] private string tag = "";

    /// <summary>Unused by the Overview's rows, whose box says it; kept for
    /// the row style they share with the other tables that pick.</summary>
    [ObservableProperty] private bool isolated;
    /// <summary>Something is isolated and none of this row is counted.</summary>
    [ObservableProperty] private bool dimmed;

    [RelayCommand]
    void Pick() => press(Key);

    bool? ticked = false;
    /// <summary>
    /// The box: true while all of the row counts, null while some of a
    /// heading does, false otherwise. Set by the box (a press, or UI
    /// Automation's toggle), which isolates; what it reads then is what the
    /// count that follows says, given by <see cref="Show"/>, and the box is
    /// told again whatever it set itself to.
    /// </summary>
    public bool? Ticked
    {
        get => ticked;
        set
        {
            tick(Key);
            OnPropertyChanged();
        }
    }

    /// <summary>What the box reads, as the filters now leave the row.</summary>
    public void Show(bool? value)
    {
        if (ticked == value) return;
        ticked = value;
        OnPropertyChanged(nameof(Ticked));
    }

    /// <summary>What the box is called and told the pointer: "Isolate Hasaya at Kirin".</summary>
    [ObservableProperty] private string tickName = "";

    /// <summary>The damage DPS is worked out from, on every clock tick.</summary>
    public double Total { get; set; }

    [ObservableProperty] private string name = "";
    public override string ToString() => Name;
    [ObservableProperty] private Brush? swatch;
    [ObservableProperty] private string job = "";
    [ObservableProperty] private string jobTip = "";
    [ObservableProperty] private bool showJob = true;
    [ObservableProperty] private string damage = "";
    [ObservableProperty] private string share = "";
    [ObservableProperty] private string dps = "";
    [ObservableProperty] private string accuracy = "";
    [ObservableProperty] private string crit = "";
    /// <summary>The average time between their rounds of auto-attacks, in
    /// seconds (<c>Zerg.Core/Delays</c>); a dash with no sample.</summary>
    [ObservableProperty] private string delay = "";
    [ObservableProperty] private string rangedAccuracy = "";
    [ObservableProperty] private string rangedCrit = "";
    [ObservableProperty] private string wsDamage = "";
    [ObservableProperty] private string wsAvg = "";
    [ObservableProperty] private string wsShare = "";
    [ObservableProperty] private string wsAccuracy = "";
    [ObservableProperty] private string scDamage = "";
    [ObservableProperty] private string scShare = "";
    [ObservableProperty] private string petDamage = "";
    [ObservableProperty] private string petAccuracy = "";
    /// <summary>How many times they died in the session; a dash for none.</summary>
    [ObservableProperty] private string deaths = "";

    /// <summary>The row's shade: the character's colour at the strength
    /// that leaves the figures legible on it.</summary>
    [ObservableProperty] private Brush? shade;
    /// <summary>How long the shade is: this character's damage out of the leader's.</summary>
    [ObservableProperty] private double fraction;
    /// <summary>The character whose file this is.</summary>
    [ObservableProperty] private bool isOwner;
    /// <summary>What the pointer resting on the row is told: who, their
    /// job in full, and their average per action.</summary>
    [ObservableProperty] private string tip = "";
    /// <summary>The four accuracies as numbers, 0 to 1, for the low accuracy
    /// mark; null where there is nothing to measure and the cell is a dash.</summary>
    [ObservableProperty] private double? accuracyRate;
    [ObservableProperty] private double? rangedAccuracyRate;
    [ObservableProperty] private double? wsAccuracyRate;
    [ObservableProperty] private double? petAccuracyRate;
}

/// <summary>
/// The line that closes the per-character table: the party as a whole under
/// the columns it sums. Not a row of the list: it stands still under the
/// rows, and there is one.
/// </summary>
public sealed partial class PartyRow : ObservableObject
{
    /// <summary>How many characters the table lists, under Job.</summary>
    [ObservableProperty] private string count = "";
    [ObservableProperty] private string damage = "";
    [ObservableProperty] private string share = "";
    /// <summary>The party's DPS: rewritten on the draw beat with every row's.</summary>
    [ObservableProperty] private string dps = "";
    [ObservableProperty] private string accuracy = "";
    [ObservableProperty] private string crit = "";
    [ObservableProperty] private string rangedAccuracy = "";
    [ObservableProperty] private string rangedCrit = "";
    [ObservableProperty] private string wsDamage = "";
    [ObservableProperty] private string wsAvg = "";
    [ObservableProperty] private string wsShare = "";
    [ObservableProperty] private string wsAccuracy = "";
    [ObservableProperty] private string scDamage = "";
    [ObservableProperty] private string scShare = "";
    [ObservableProperty] private string petDamage = "";
    [ObservableProperty] private string petAccuracy = "";
    [ObservableProperty] private string deaths = "";
}

/// <summary>One character in the strip the per-character card floats as.</summary>
public sealed partial class StripRow(string key) : Row(key)
{
    [ObservableProperty] private string name = "";
    public override string ToString() => Name;
    [ObservableProperty] private string job = "";
    /// <summary>The row's shade: the character's colour as a floating
    /// panel has it, at the strength that leaves the figures legible on it
    /// there (<c>Zerg.Core/RowShade.Strip</c>).</summary>
    [ObservableProperty] private Brush? fill;
    /// <summary>The same colour, solid: the edge at the row's left, which
    /// stands in for a swatch, and the small bar beside the share while
    /// rows are not shaded.</summary>
    [ObservableProperty] private Brush? edge;
    /// <summary>How long the shade is: this character's damage out of the leader's.</summary>
    [ObservableProperty] private double fraction;
    /// <summary>Their damage, which the draw beat divides by the clock for DPS.</summary>
    public double Total { get; set; }
    [ObservableProperty] private string damage = "";
    [ObservableProperty] private string share = "";
    /// <summary>Written by the draw beat, once a second, while the strip shows it.</summary>
    [ObservableProperty] private string dps = "";
    [ObservableProperty] private string accuracy = "";
    [ObservableProperty] private string crit = "";
    [ObservableProperty] private string delay = "";
    [ObservableProperty] private string rangedAccuracy = "";
    [ObservableProperty] private string rangedCrit = "";
    [ObservableProperty] private string wsDamage = "";
    [ObservableProperty] private string wsAvg = "";
    [ObservableProperty] private string wsShare = "";
    [ObservableProperty] private string wsAccuracy = "";
    [ObservableProperty] private string scDamage = "";
    [ObservableProperty] private string scShare = "";
    [ObservableProperty] private string petDamage = "";
    [ObservableProperty] private string petAccuracy = "";
    [ObservableProperty] private string deaths = "";
    /// <summary>The character whose file this is: the one row on every
    /// session, marked so it is found without reading names.</summary>
    [ObservableProperty] private bool isOwner;
    [ObservableProperty] private string tip = "";
    /// <summary>Damage is isolated to others and not this character: the
    /// row is listed, quieter. A panel's row is not pressed.</summary>
    [ObservableProperty] private bool dimmed;
}

/// <summary>One kill in the Battle Log: one life of one spawn, pressed to
/// isolate that fight.</summary>
public sealed partial class FightRow(string key, Action<string> pick) : Row(key)
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Pressed))] private string when = "";
    /// <summary>The monster's name; its code is beside it, quieter.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Pressed))] private string name = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Pressed))] private string code = "";
    public override string ToString() => Name + (Code.Length > 0 ? " " + Code : "");
    /// <summary>The row's button to UI Automation: one spawn killed twice is
    /// two rows of one name and code, told apart by when.</summary>
    public string Pressed => "Isolate " + this + " killed at " + When;
    [ObservableProperty] private string killTime = "";
    [ObservableProperty] private string damage = "";
    [ObservableProperty] private string dps = "";
    /// <summary>How long the shade is: its kill time out of the longest's,
    /// so a slow kill stands out.</summary>
    [ObservableProperty] private double fraction;
    /// <summary>This fight's rows are counted, alone or beside others.</summary>
    [ObservableProperty] private bool isolated;
    /// <summary>Something else is isolated and this is not.</summary>
    [ObservableProperty] private bool dimmed;
    [ObservableProperty] private string tip = "";

    [RelayCommand]
    void Pick() => pick(Key);
}

/// <summary>One of the party who died, a line of the Battle Log between
/// the kills it fell among.</summary>
public sealed partial class DeathRow(string key) : Row(key)
{
    [ObservableProperty] private string when = "";
    [ObservableProperty] private string name = "";
    public override string ToString() => Name;
    [ObservableProperty] private string tip = "";
}

/// <summary>
/// One line of the actions table: a character's heading, or one of their
/// actions under it.
/// </summary>
public sealed partial class ActionRow(string key, string actor, string? action) : Row(key), IGroupedRow
{
    public string Actor { get; } = actor;
    /// <summary>The action, or null on a character's heading.</summary>
    public string? Action { get; } = action;
    public bool IsHeading => Action == null;

    /// <summary>On a heading the character as drawn; on an action its name.</summary>
    [ObservableProperty] private string name = "";
    [ObservableProperty] private Brush? swatch;
    /// <summary>The swatch in a floating panel's colours.</summary>
    [ObservableProperty] private Brush? panelSwatch;
    [ObservableProperty] private string job = "";
    [ObservableProperty] private string hits = "";
    [ObservableProperty] private string misses = "";
    [ObservableProperty] private string accuracy = "";
    /// <summary>The same accuracy as a rate, for the low accuracy mark; null for a dash.</summary>
    [ObservableProperty] private double? accuracyRate;
    [ObservableProperty] private string total = "";
    [ObservableProperty] private string avg = "";
    [ObservableProperty] private string min = "";
    [ObservableProperty] private string max = "";
    [ObservableProperty] private string share = "";
    /// <summary>The drill-down is open on this action.</summary>
    [ObservableProperty] private bool selected;
    /// <summary>While the drill-down sets two actions side by side: "A" on
    /// the one it was opened on, "B" on the other, "" on the rest.</summary>
    [ObservableProperty] private string side = "";
    /// <summary>That side's colour, for the tag and the edge.</summary>
    [ObservableProperty] private Brush? sideFill;
    /// <summary>The same in a floating panel's colours.</summary>
    [ObservableProperty] private Brush? panelSideFill;
    /// <summary>On a heading: the character's actions are showing under it.</summary>
    [ObservableProperty] private bool open;
    /// <summary>What a screen reader, or a script, calls the row.</summary>
    [ObservableProperty] private string label = "";

    /// <summary>On a heading: the row's shade, the character's colour at
    /// the strength the raised surface allows.</summary>
    [ObservableProperty] private Brush? shade;
    /// <summary>The same in a floating panel's colours.</summary>
    [ObservableProperty] private Brush? panelShade;
    /// <summary>On a heading, how long the shade is: this character's
    /// damage out of the leader's.</summary>
    [ObservableProperty] private double fraction;
    /// <summary>On an action, how long its share is drawn: its total out of
    /// the largest of this character's actions.</summary>
    [ObservableProperty] private double shareFraction;
    /// <summary>On an action: its least hit, its average and its greatest,
    /// each out of the character's biggest hit of any action.</summary>
    [ObservableProperty] private double spreadMin;
    [ObservableProperty] private double spreadAvg;
    [ObservableProperty] private double spreadMax;

    public override string ToString() => IsHeading ? Name : Label;
}

/// <summary>A line of a table grouped by character: a character's heading,
/// or one of the lines under it.</summary>
public interface IGroupedRow
{
    bool IsHeading { get; }
    /// <summary>A line under an action (the Support table's person reached).</summary>
    bool IsUnder => false;
}

/// <summary>
/// One row of the Healing section's Overview, as <see cref="ActorRow"/> is
/// of the Damage section's: a heading (a caster, or By target a target, the
/// person healed) or a row under one (Nested: a target under a caster, a
/// caster under a target). A heading is pressed to fold what is under it,
/// a row under one to tick its box; the box isolates.
/// </summary>
public sealed partial class HealerRow(string key, Action<string> press, Action<string> tick) : Row(key)
{
    /// <summary>The row names a target, a person healed: no job, and a
    /// heading of its own on the raised surface. A person healed is a
    /// character, with their swatch and shaded in their colour.</summary>
    public bool IsTarget { get; init; }
    /// <summary>A row under a heading.</summary>
    public bool Nested { get; init; }
    /// <summary>A heading's rows show under it.</summary>
    [ObservableProperty] private bool open;

    /// <summary>Unused by the Overview's rows, whose box says it; kept for
    /// the row style they share with the other tables that pick.</summary>
    [ObservableProperty] private bool isolated;
    /// <summary>Something is isolated and none of this row is counted.</summary>
    [ObservableProperty] private bool dimmed;

    [RelayCommand]
    void Pick() => press(Key);

    bool? ticked = false;
    /// <summary>The box, as <see cref="ActorRow.Ticked"/>: set by a press
    /// or UI Automation's toggle, which isolates; told what it reads by
    /// <see cref="Show"/> after the count that follows.</summary>
    public bool? Ticked
    {
        get => ticked;
        set
        {
            tick(Key);
            OnPropertyChanged();
        }
    }

    /// <summary>What the box reads, as the filters now leave the row.</summary>
    public void Show(bool? value)
    {
        if (ticked == value) return;
        ticked = value;
        OnPropertyChanged(nameof(Ticked));
    }

    /// <summary>What the box is called and told the pointer: "Isolate Sylviane at Hasaya".</summary>
    [ObservableProperty] private string tickName = "";

    /// <summary>The healing HPS is worked out from, on every clock tick.</summary>
    public double Total { get; set; }

    [ObservableProperty] private string name = "";
    public override string ToString() => Name;
    [ObservableProperty] private Brush? swatch;
    [ObservableProperty] private string job = "";
    [ObservableProperty] private string jobTip = "";
    [ObservableProperty] private bool showJob = true;
    [ObservableProperty] private string healing = "";
    [ObservableProperty] private string share = "";
    [ObservableProperty] private string hps = "";
    [ObservableProperty] private string casts = "";
    [ObservableProperty] private string avg = "";
    [ObservableProperty] private string mp = "";
    [ObservableProperty] private string perMp = "";
    /// <summary>Overcure and Overcure %: a dash when nothing could be measured.</summary>
    [ObservableProperty] private string overcure = "";
    [ObservableProperty] private string overcurePct = "";
    [ObservableProperty] private string petHealing = "";

    /// <summary>The row's shade, in the character's colour.</summary>
    [ObservableProperty] private Brush? shade;
    /// <summary>How long the shade is: this character's healing out of the leading healer's.</summary>
    [ObservableProperty] private double fraction;
    /// <summary>The character whose file this is.</summary>
    [ObservableProperty] private bool isOwner;
    /// <summary>What the pointer resting on the row is told.</summary>
    [ObservableProperty] private string tip = "";
}

/// <summary>The line that closes the Healing section's per-character table:
/// the party as a whole under the columns it sums.</summary>
public sealed partial class HealPartyRow : ObservableObject
{
    /// <summary>How many characters the table lists, under Job.</summary>
    [ObservableProperty] private string count = "";
    [ObservableProperty] private string healing = "";
    [ObservableProperty] private string share = "";
    /// <summary>The party's HPS: rewritten on the draw beat with every row's.</summary>
    [ObservableProperty] private string hps = "";
    [ObservableProperty] private string casts = "";
    [ObservableProperty] private string avg = "";
    [ObservableProperty] private string mp = "";
    [ObservableProperty] private string perMp = "";
    /// <summary>Overcure and Overcure %: a dash when nothing could be measured.</summary>
    [ObservableProperty] private string overcure = "";
    [ObservableProperty] private string overcurePct = "";
    [ObservableProperty] private string petHealing = "";
}

/// <summary>One character in the strip the healing-by-character card floats as.</summary>
public sealed partial class HealStripRow(string key) : Row(key)
{
    [ObservableProperty] private string name = "";
    public override string ToString() => Name;
    [ObservableProperty] private string job = "";
    /// <summary>The row's shade, in the character's colour as a floating
    /// panel has it, at a panel's strength.</summary>
    [ObservableProperty] private Brush? fill;
    /// <summary>The same colour, solid: the edge at the row's left.</summary>
    [ObservableProperty] private Brush? edge;
    /// <summary>How long the shade is: this character's healing out of the leader's.</summary>
    [ObservableProperty] private double fraction;
    /// <summary>Their healing, which the draw beat divides by the clock for HPS.</summary>
    public double Total { get; set; }
    [ObservableProperty] private string healing = "";
    [ObservableProperty] private string share = "";
    /// <summary>Written by the draw beat, once a second, while the strip shows it.</summary>
    [ObservableProperty] private string hps = "";
    [ObservableProperty] private string casts = "";
    [ObservableProperty] private string avg = "";
    [ObservableProperty] private string mp = "";
    [ObservableProperty] private string perMp = "";
    /// <summary>Overcure and Overcure %: a dash when nothing could be measured.</summary>
    [ObservableProperty] private string overcure = "";
    [ObservableProperty] private string overcurePct = "";
    [ObservableProperty] private string petHealing = "";
    [ObservableProperty] private bool isOwner;
    [ObservableProperty] private string tip = "";
    /// <summary>Healing is isolated to others and not this character.</summary>
    [ObservableProperty] private bool dimmed;
}

/// <summary>
/// One line of the heals table: a character's heading, or one of their heals
/// under it.
/// </summary>
public sealed partial class HealRow(string key, string actor, string? action, bool under = false)
    : Row(key), IGroupedRow
{
    public string Actor { get; } = actor;
    /// <summary>What the line is (a heal, a person healed, or one heal on one
    /// person, as MainViewModel.HealPick words it), or null on a character's
    /// heading.</summary>
    public string? Action { get; } = action;
    public bool IsHeading => Action == null;
    /// <summary>The third line: under a heal, a person it reached; under a
    /// person, a heal that reached them.</summary>
    public bool IsUnder { get; } = under;

    /// <summary>On a heading the character as drawn; on a heal its name, on
    /// a person theirs as drawn.</summary>
    [ObservableProperty] private string name = "";
    [ObservableProperty] private Brush? swatch;
    /// <summary>The swatch in a floating panel's colours.</summary>
    [ObservableProperty] private Brush? panelSwatch;
    /// <summary>A line shaded in the neutral slate: a heal. A person's line
    /// is shaded in their colour (<c>Shade</c>, <c>PanelShade</c>), as a
    /// heading is. Told on every draw: a line keeps its key when By caster
    /// turns its people and heals about.</summary>
    [ObservableProperty] private bool neutral;
    [ObservableProperty] private string job = "";
    /// <summary>On a heading: how much of the character's total their pet
    /// healed ("incl. 420 pet"), or "" with none.</summary>
    [ObservableProperty] private string pet = "";
    [ObservableProperty] private string casts = "";
    [ObservableProperty] private string total = "";
    [ObservableProperty] private string avg = "";
    [ObservableProperty] private string min = "";
    [ObservableProperty] private string max = "";
    [ObservableProperty] private string share = "";
    /// <summary>MP Spent, and HP/MP: on a person, their part of each cast's MP.</summary>
    [ObservableProperty] private string mp = "";
    [ObservableProperty] private string perMp = "";
    /// <summary>On one heal: the amount its overcure is measured against, a
    /// dash with none; elsewhere "" (and under a heal, a person whose gear
    /// makes it another).</summary>
    [ObservableProperty] private string @base = "";
    /// <summary>What the Base cell tells the pointer: the caster's other
    /// bases ("Also 196"), or null for no tooltip.</summary>
    [ObservableProperty] private string? baseTip;
    [ObservableProperty] private string overcure = "";
    [ObservableProperty] private string overcurePct = "";
    /// <summary>The drill-down is open on this heal.</summary>
    [ObservableProperty] private bool selected;
    /// <summary>"A", "B" or "", as an action row's.</summary>
    [ObservableProperty] private string side = "";
    [ObservableProperty] private Brush? sideFill;
    [ObservableProperty] private Brush? panelSideFill;
    /// <summary>On a heading: the character's heals are showing under it. On
    /// a heal or a person: the line under it is.</summary>
    [ObservableProperty] private bool open;
    /// <summary>What a screen reader, or a script, calls the row.</summary>
    [ObservableProperty] private string label = "";

    /// <summary>On a heading: the row's shade, in the character's colour.</summary>
    [ObservableProperty] private Brush? shade;
    /// <summary>The same in a floating panel's colours.</summary>
    [ObservableProperty] private Brush? panelShade;
    /// <summary>On a heading, how long the shade is: this character's
    /// healing out of the leading healer's.</summary>
    [ObservableProperty] private double fraction;
    /// <summary>On a heal, how long its share is drawn: its total out of
    /// the largest of this character's heals.</summary>
    [ObservableProperty] private double shareFraction;

    public override string ToString() => IsHeading ? Name : Label;
}

/// <summary>One line of the Support table: a character's heading, an
/// action under it, or a person the action reached under that. Every
/// character's actions are always listed; an action is pressed to list the
/// people it reached.</summary>
public sealed partial class SupportRow(string key, string actor, string? action, string? target = null)
    : Row(key), IGroupedRow
{
    public string Actor { get; } = actor;
    /// <summary>The action, or null on a character's heading.</summary>
    public string? Action { get; } = action;
    /// <summary>The person reached, by real name, or null.</summary>
    public string? Target { get; } = target;
    public bool IsHeading => Action == null;
    public bool IsUnder => Target != null;

    /// <summary>On an action, whether its people are listed under it.</summary>
    [ObservableProperty] private bool open;

    /// <summary>On a heading the character as drawn; on an action its name.</summary>
    [ObservableProperty] private string name = "";
    [ObservableProperty] private Brush? swatch;
    /// <summary>The swatch in a floating panel's colours.</summary>
    [ObservableProperty] private Brush? panelSwatch;
    [ObservableProperty] private string job = "";
    [ObservableProperty] private string casts = "";
    /// <summary>The people it took effect on, and those it had none on.</summary>
    [ObservableProperty] private string hits = "";
    [ObservableProperty] private string misses = "";
    /// <summary>Hits out of everyone reached.</summary>
    [ObservableProperty] private string hitRate = "";
    /// <summary>What a screen reader, or a script, calls the row.</summary>
    [ObservableProperty] private string label = "";

    public override string ToString() => Label;
}

/// <summary>A small labelled figure.</summary>
public sealed record StatTile(string Label, string Value)
{
    /// <summary>What a screen reader calls it: a list names each of its
    /// items by this.</summary>
    public override string ToString() => Value.Length > 0 ? Label + " " + Value : Label;
}

/// <summary>
/// One hit in the drill-down's list, or one cast in the heal drill-down's.
/// Kept in the list from count to count (<see cref="DrillView"/>): what it
/// was never changes, and how far it fell from the average moves with the
/// average.
/// </summary>
/// <param name="Crit">A critical hit, marked with a spark beside the figure.</param>
/// <param name="side">While two actions are set side by side, whose it is:
/// 0 for A, 1 for B; -1 in a drill-down over one.</param>
public sealed partial class HitRow(string time, string target, double amount, bool crit, int side = -1,
                                   Brush? sideFill = null, Brush? panelSideFill = null) : ObservableObject
{
    public string Time { get; } = time;
    public string Target { get; } = target;
    public double Amount { get; } = amount;
    public string Damage { get; } = Format.Int(amount);
    public bool Crit { get; } = crit;
    public int SideIndex { get; } = side;
    /// <summary>"A", "B", or "" over one action.</summary>
    public string Side { get; } = side switch { 0 => "A", 1 => "B", _ => "" };
    public Brush? SideFill { get; } = sideFill;
    public Brush? PanelSideFill { get; } = panelSideFill;

    /// <summary>"+120" or "−45": from the average.</summary>
    [ObservableProperty] private string vsAvg = "";
    /// <summary>How far it fell from the average, out of the furthest any
    /// hit in the list fell: over it up to 1, under it down to -1.</summary>
    [ObservableProperty] private double offset;
    /// <summary>How far it fell from the average, as "vs avg" prints it: what the list is ordered by under that heading.</summary>
    public double Delta { get; private set; }

    /// <summary>Measured again against the list's average and its furthest.</summary>
    internal void Measure(double avg, double furthest)
    {
        var delta = Delta = Amount - avg;
        VsAvg = (delta >= 0 ? "+" : "−") + Format.Int(Math.Abs(delta));
        Offset = RowMarks.Offset(Amount, avg, furthest);
    }

    /// <summary>What a screen reader calls the row: what it reads across,
    /// and that a hit was critical in a word, since the spark is a mark.</summary>
    public override string ToString() =>
        $"{(Side.Length > 0 ? Side + ", " : "")}{Time}, {Target}, {Damage}{(Crit ? " critical" : "")}, {VsAvg} against the average";
}

static class Rows
{
    /// <summary>
    /// Makes <paramref name="rows"/> match <paramref name="items"/>, in order,
    /// keeping every row whose key is still there: kept rows are updated where
    /// they stand or moved, new ones are made, and the rest are dropped.
    ///
    /// <para>The rows that go are dropped first, so a row gone from near the
    /// top leaves the rest where they stand, in order. Found the other way
    /// round, every row after it was moved up one by one, and a move takes a
    /// row's element out of the window and puts it back, to be laid out and
    /// drawn again: a Battle Log of a few hundred lines took a quarter of a
    /// second a step of a range's drag.</para>
    /// </summary>
    public static void Sync<TRow, TItem>(ObservableCollection<TRow> rows, IReadOnlyList<TItem> items,
                                         Func<TItem, string> key, Func<TItem, TRow> make, Action<TRow, TItem> update)
        where TRow : Row
    {
        var keys = new string[items.Count];
        var wanted = new HashSet<string>(items.Count, StringComparer.Ordinal);
        for (int i = 0; i < items.Count; i++) wanted.Add(keys[i] = key(items[i]));
        for (int j = rows.Count - 1; j >= 0; j--)
            if (!wanted.Contains(rows[j].Key)) rows.RemoveAt(j);

        for (int i = 0; i < items.Count; i++)
        {
            var k = keys[i];
            if (i >= rows.Count || rows[i].Key != k)
            {
                int at = -1;
                for (int j = i + 1; j < rows.Count && at < 0; j++)
                    if (rows[j].Key == k) at = j;
                if (at >= 0) rows.Move(at, i);
                else rows.Insert(i, make(items[i]));
            }
            update(rows[i], items[i]);
        }
        while (rows.Count > items.Count) rows.RemoveAt(rows.Count - 1);
    }
}
