namespace Zerg.Core;

/// <summary>
/// One damage row from the event file: one (action, target, result).
///
/// Times are milliseconds. The file says seconds, and <see cref="EventReader"/>
/// scales them once; nothing downstream scales again. Once
/// <see cref="Counting.Filter"/> has put a row on a session clock, <see cref="T"/>
/// is milliseconds since the session's zero.
///
/// Numbers stay doubles, as the file's JSON numbers are, so nothing read is
/// rounded on the way in.
///
/// Immutable on purpose: every step that changes a row (crediting a pet,
/// moving it onto the session clock, folding a use) makes a copy with
/// <c>with</c>, so the list read from the file stays true to the file.
/// </summary>
public sealed record CombatEvent
{
    public double T { get; init; }
    /// <summary>Orders rows inside one second; not a clock.</summary>
    public double Seq { get; init; }
    /// <summary>One use of an action, shared by every row it produced (an AoE's
    /// targets); null on rows made by hand.</summary>
    public double? Use { get; init; }
    public string Kind { get; init; } = "";
    public string Actor { get; init; } = "";
    public string ActorKind { get; init; } = "";
    public string Action { get; init; } = "";
    public double ActionId { get; init; }
    public string Target { get; init; } = "";
    public string TargetKind { get; init; } = "";
    /// <summary>The monster's id, on a row aimed at one: a spawn point, not
    /// one life (<see cref="Kills"/>). Null on a row aimed at anything else.</summary>
    public double? TargetId { get; init; }
    public double Dmg { get; init; }
    public bool Hit { get; init; }
    public bool Crit { get; init; }
    public bool Burst { get; init; }
    /// <summary>The game's own message id for the result.</summary>
    public double Msg { get; init; }
    /// <summary>Which record of the file (1-based) this came from.</summary>
    public int Line { get; init; }

    /// <summary>On a pet's own rows only: its master.</summary>
    public string? Owner { get; init; }
    /// <summary>On a pet's own rows only: the pet's name.</summary>
    public string? Pet { get; init; }
    /// <summary>Who actually acted, once a pet's row has been credited to its
    /// owner (<see cref="Counting.Credit"/>).</summary>
    public string? By { get; init; }

    /// <summary>On a folded use (<see cref="Counting.Collapse"/>): every target
    /// it reached, in order.</summary>
    public IReadOnlyList<string>? Targets { get; init; }

    /// <summary>A pet's row (the owner field is set, and not empty).</summary>
    public bool IsPets => !string.IsNullOrEmpty(Owner);
}

/// <summary>
/// One heal (one target of one healing action), kept apart from the damage
/// rows so no damage figure can ever count it. <see cref="Hp"/> is the amount.
/// </summary>
public sealed record HealEvent
{
    string? spell;

    public double T { get; init; }
    public double Seq { get; init; }
    public double? Use { get; init; }
    /// <summary>Which kind of heal this is: <c>magic</c>, <c>ability</c> or <c>pet</c>.</summary>
    public string Via { get; init; } = "";
    public string Actor { get; init; } = "";
    public string ActorKind { get; init; } = "";
    public string Action { get; init; } = "";
    public double ActionId { get; init; }
    public string Target { get; init; } = "";
    public string TargetKind { get; init; } = "";
    public double Hp { get; init; }
    public double Msg { get; init; }
    public int Line { get; init; }
    public string? Owner { get; init; }
    public string? Pet { get; init; }
    public string? By { get; init; }

    /// <summary>The heal as its line names it: <see cref="Action"/> as it was
    /// before crediting put the pet's name in front of it.</summary>
    public string Spell { get => spell ?? Action; init => spell = value; }

    public bool IsPets => !string.IsNullOrEmpty(Owner);
}

/// <summary>
/// One death the addon announced: a monster the party killed, or one of the
/// party who died. Kept apart from the damage rows: it has no amount and no
/// use, and among them it would be a miss that could start the clock.
///
/// <para>A monster's death names the party member who killed it, which
/// nothing shows: kills are the party's. A player's names nobody, because
/// nothing a monster does to the party is in the file.</para>
/// </summary>
public sealed record DeathEvent
{
    public double T { get; init; }
    public double Seq { get; init; }
    public string Target { get; init; } = "";
    public string TargetKind { get; init; } = "";
    /// <summary>A monster's id: a spawn point, so the same one dies again
    /// after it respawns. Null on a player's death.</summary>
    public double? TargetId { get; init; }
    /// <summary>The game's message: 6 a monster defeated, 97 a player
    /// defeated, 20 either fell with no killer.</summary>
    public double Msg { get; init; }
    public int Line { get; init; }
    /// <summary>Who killed a monster, one of ours; empty otherwise.</summary>
    public string Actor { get; init; } = "";
    public string ActorKind { get; init; } = "";
    public string? Owner { get; init; }
    public string? Pet { get; init; }

    /// <summary>A monster died, not one of the party.</summary>
    public bool IsKill => TargetKind == "mob";
}

/// <summary>A party member's jobs, from the addon's job lines. <c>NON</c> is
/// the game's "none".</summary>
public sealed record JobInfo(string Main, double MainId, double MainLevel,
                             string Sub, double SubId, double SubLevel)
{
    /// <summary>The game's word for no job.</summary>
    public const string None = "NON";

    /// <summary>A main job was reported, and it is a job.</summary>
    public bool HasMain => !string.IsNullOrEmpty(Main) && Main != None;

    /// <summary>A sub-job was reported, and it is a job.</summary>
    public bool HasSub => !string.IsNullOrEmpty(Sub) && Sub != None;
}

/// <summary>One job line: the jobs, and when they were reported (Unix
/// milliseconds; null if the line had no time).</summary>
public sealed record JobLine(double? T, JobInfo Job);
