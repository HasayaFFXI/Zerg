# Zerg — the event contract and the counting rules

What Zerg reads, what it counts, and why each rule is the way it is. The code
is in `src/Zerg.Core`; each rule names the function that holds it, and that
function's own comment has the detail. Read this before changing any number
Zerg prints.

Many rules exist so that a figure here agrees with **the reference parser**:
the in-game parser most players run beside Zerg. The addon copies that
parser's id tables (`addons/VibeXI/vx_enums.lua` in the VibeXI repository names it and says which
table came from where). Agreeing with it is how a figure in Zerg gets checked,
so a rule marked "as the reference parser counts it" is copied, not designed,
and is changed only by measuring against the game.

## One source: the addon's event file

`addons/VibeXI` reads the game's own action packets and appends one JSON object
per line to `%LOCALAPPDATA%\VibeXI\events\<Character>_<date>.jsonl`. That file
is Zerg's only input. There is no chat-log reader and there must not be one:
everything a chat log makes a reader guess (who is a player, which lines are
one area attack, crits, misses against parries, a pet's owner) the packet
states outright, and a second source that disagrees with the first is worse
than one that is right.

Reading the file (`EventFiles`, `EventTail`):

- **The newest `*.jsonl` is followed.** A newer file appearing is a switch:
  state resets and the session goes idle, since a clock still running from
  another character or another day measures a session that is not this one.
- **Byte offsets, not line counts.** A read stops at the last newline and
  reports the next offset, so a half-written line waits for the next poll
  instead of being parsed as a broken one. The addon flushes per event; half a
  JSON object is not parseable.
- **The file is opened sharing read, write and delete.** The addon writes it
  from inside the game, on the game's thread, and must never be blocked.
- **The file is ASCII.** The addon escapes every byte from 0x7F up, so there
  is no encoding to negotiate. A mangled name is fixed in the addon.
- **A file that got shorter is read again from the top.**

## The event contract

One line is one `(action, target, result)` row. A field of the wrong JSON type (a string where a number goes, a number that is not finite, a time no clock can show) makes the line unreadable: it is skipped and counted, never coerced. A missing or null field is its type's empty value:

```json
{"t":1785000000000,"seq":3,"use":41207,"kind":"ws","actor":"Player","actorKind":"player",
 "action":"Tachi: Jinpu","actionId":32,"target":"Goblin Pathfinder","targetKind":"mob",
 "dmg":723,"hit":true,"crit":false,"burst":false,"msg":185}
```

- `kind` is one of `melee ranged ws magic ability mobtp pet skillchain addl
  reaction`. `msg` is the game's raw message id, on every row, so new outcomes
  can be read later without changing the format. `owner` and `pet` appear only
  on a pet's own rows.
- `targetId` is on a row aimed at a monster, from the addon that writes it:
  the monster's id, a spawn point (see "Kills and deaths").
- **`t` is Unix milliseconds**, the PC's clock when the packet arrived, with
  `seq` ordering the lines that share one (every line of one packet does).
  Everything in Zerg is in milliseconds, so it is read as it is. An addon
  before 2.0.0 wrote whole seconds: a hard cutover, not two formats (the
  addon's fallback, a clock that can only give whole seconds, still writes
  milliseconds, ending `000`).
- **A time in the old format's seconds makes its line unreadable**
  (`EventRecord.InSeconds`): 10⁹ up to 10¹², which as seconds is 2001 on
  and as milliseconds January 1970 to September 2001, when no addon wrote.
  Read as milliseconds such a file would be counted, dated 1970; refused,
  its lines are counted as unreadable on the status line, a replay of it
  says "invalid format, check VibeXI version", and the Replay page gives
  it no times. Smaller times are left alone: no addon writes them either,
  but neither are they a misread format.
- The generator `tools/gen-test-events.py` must stay field for field what
  `addons/VibeXI/vx_emit.lua` writes. Diff against `vx_emit.encode` when
  either changes.

Three kinds of line are not rows, and `EventReader` files each elsewhere:

- **`kind:"job"`**: one party member's jobs. It goes on the roster, never in
  the rows: a zero-damage row would land in every count.

  ```json
  {"kind":"job","t":1785000000000,"actor":"Player","main":"SAM","mainId":12,"mainLvl":75,
   "sub":"WAR","subId":1,"subLvl":37}
  ```

  - Written on change, not on a timer, so `EventReader.Reset` keeps the
    roster. A cleared job map would stay empty until somebody changed job.
  - Every line is kept with its time (a second job line is a real change),
    and **a character's job is the one held when what is on screen
    began**: the last line at or before the session's zero, or before the
    start of a range picked on the Timeline (`Roster.At`, set by the
    `Tracker`). The addon goes on writing job lines after Pause, and a job
    changed after the fight, or between a replay's range and the end of the
    file, is not what they fought as. A member whose first line comes after
    that moment (they joined) has their first. With no clock started (idle,
    armed), the newest. Spawn kinds are the opposite, first answer wins,
    because a spawn kind cannot change.
  - **A job changed inside the stretch is marked, not drawn**: "BRD/THF*",
    the Job cell's tooltip listing each job changed to and when, on the
    session clock. A main or a sub job changing is a switch (the label
    names both); a level alone is not. The stretch is the range, or the
    whole session (to its end, or to now while it runs). The Job column,
    the colours and the names in place of names are one answer each, so
    the one held at the start stands for the rest.
  - **A range moves the jobs, colours and hidden names with it.** The range
    is the one picked on the Timelines (one for Damage and Healing),
    measured as the figures' range is, from its first row
    (`Tracker.Count`'s `jobs`). A character is one colour in the whole
    window, its uncut Timeline included.
  - An export keeps the line held at its zero and every later one up to its
    end, each with its `t`, so a range cut from it later finds the job held
    at its own start. A parse's job line with no `t` (exported before times
    were kept) is read as written before everything.
  - The `sub` trio is left out when there is no sub job.
  - It also marks the name as one of ours. For a member who never acts it is
    the only evidence there is.
- **`kind:"heal"`**: one per target of a heal, with `hp` and never `dmg` or
  `hit`, so a heal mistaken for a row would still add nothing.

  ```json
  {"kind":"heal","t":1785000000000,"seq":2,"use":7,"via":"magic","actor":"Catpirate",
   "actorKind":"player","action":"Curaga II","actionId":8,"target":"Player",
   "targetKind":"player","hp":190,"msg":367}
  ```

  Which actions are heals is the addon's decision, by action id, as the
  reference parser decides it. `via` is `magic`, `ability` or `pet`.
- **`kind:"enfeeble"`**: one per monster an enfeeble reached, with `hit`
  and never `dmg`, `crit` or `burst`.

  ```json
  {"kind":"enfeeble","t":1785000000000,"seq":4,"use":7,"via":"magic","actor":"Mage",
   "actorKind":"player","action":"Sleepga","actionId":273,"target":"Goblin Smithy",
   "targetKind":"mob","hit":true,"msg":236}
  ```

  Which actions are enfeebles is the addon's decision, by action id
  (`vx_enfeeble_ids.lua`: what can be aimed at an enemy and deals no
  damage, from the server's tables and scripts). An enfeeble is written
  only this way, never as an action line, landed or not: as one, a resisted
  Sleepga was a dmg-0 magic miss no reader could tell from a resisted
  Stone, and one that landed was not written at all. `hit` is whether it
  took on that monster; resisted, missed and no effect are all `false`.
  `use` is one per cast, shared by every monster it reached. `EventReader`
  files it in the damage row's shape (its kind the line's `via`) in its own
  list, `Enfeebles`. See "Support" below.

- **`kind:"death"`**: a monster the party killed, or one of the party who
  died (`EventReader.Deaths`). No `dmg`, `hit` or `use`.

  ```json
  {"kind":"death","t":1785000000000,"seq":1,"actor":"Player","actorKind":"player",
   "target":"Tiger","targetKind":"mob","targetId":17195010,"msg":6}
  {"kind":"death","t":1785000020000,"seq":1,"target":"Player","targetKind":"player","msg":97}
  ```

  A monster's names the party member who killed it (none with `msg` 20),
  which Zerg reads and does not show: kills are the party's. As a row it
  would be that member's miss, and could start the clock. A player's names
  only who died: nothing a monster does to the party is in the file. One
  with no `target` or no time breaks the contract. See "Kills and deaths".

One kind of row is not damage either, and `EventReader` files it apart:

- **Support: a row one of ours aimed at one of ours** (`EventReader.IsSupport`:
  both `actorKind` and `targetKind` are `player` or `pet`), and not a heal.
  Protect, Haste, Erase, Utsusemi on oneself, an avatar's ward. The addon
  writes them as ordinary rows with `dmg:0`: `hit:false` when the cast had
  no effect (`msg` 75, 323), and `hit:true` when it took effect (230 gains
  the effect, 83 and 341 a status removed, ...). Among the damage rows each
  would be a magic miss that started the clock. Asked of the row's own
  kinds, as it arrives, not of the roster. See "Support" below.

Any other line with no `actor` is no row: it is passed over and not counted
as unreadable. A file begins with a `kind:"meta"` line, the addon's version
and when it loaded (`{"kind":"meta","t":1785000000000,"version":"2.0.0"}`),
which is read that way, and its time is not a record's (`EventFiles.Times`
passes over it).

**The addon's version is the first line's** (`EventReader.Addon`), checked
against the one Zerg expects (`AddonVersion.Expected`, its own number, not
Zerg's). A newer addon is taken as it is. An older one, a file whose first
line is not a readable meta line (an addon from before it, or the old
format's seconds), a meta line with no `version`, and a version that is not
one to three whole numbers are all behind, and while that file is on screen
(the followed file, or a replay's tab) a strip under the command bar and the
status line say "VibeXI addon version is behind expected version: …, data
may be inaccurate or missing". The reason: an older addon writes less, or
writes it differently, and its file reads as a quieter fight rather than as
an error. Nothing is refused for it; the counting is unchanged. A saved
parse does not record its addon, so it is never warned about.

## `use` is per swing, not per action

The packet has two dimensions, and they mean different things:

- **Several targets, one result each**: an area attack. One use.
- **One target, several results**: a multi-attack round. Two or three real
  swings, each with its own outcome, each its own use.

The addon mints `use` from the result's position, so result 1 across every
target shares an id and result 2 takes the next. `Counting.Collapse` folds the
rows of one use together: damage sums, hit, crit and burst are "any", and a
use on several targets reports `"3 targets"`.

Folding the second case into the first makes a round that landed once and
missed once read as one hit and no miss. The swing count is what accuracy
divides by, so the symptom is a party that never misses.

**The invariant: collapsing moves counts, never damage.**

## Skillchains and additional effects

Both ride on the row that caused them, and each is written as a row of its own
with its own `use`. Sharing the weaponskill's id would fold the chain's damage
into the weaponskill and lose it as a row. A chain's action is
`Skillchain: <name>`. **Include Skillchains** off drops every `skillchain` row
in `Counting.Counted`; the SC columns then print a dash, not 0.

## Party damage only

`Counting.Counted` is the single place a row is dropped for a reason other
than time, and both `Counting.Filter` and `Counting.FirstCounted` go through
it. Two copies would let the clock start on a row that is then not drawn.

- **Monsters' rows are read and kept, and dropped on the actor side.** Anything
  not positively ours (`player` or `pet`) is treated as a monster, so an entity
  the addon could not resolve is left out rather than added. Under-counting a
  stranger beats crediting one. Monsters still appear as targets.
- **Pets are ours, credited to the owner** (`Counting.Credit`). A pet has no
  row or colour of its own. The action keeps the pet's name as a prefix
  (`Fluffikins: Big Scissors`), since pet and master both swing an "Attack"
  and one average over both would describe neither. It copies, so the list
  stays true to the file.
- **Reaction damage counts, and arrives with its ends swapped.** A counter, a
  spikes proc and a Retaliation ride on a packet the monster is the actor of.
  The addon writes them with the reacting character as the actor, as
  `kind:"reaction"`.
- The addon does not record a monster's own swings; a row with a monster
  as its actor is still dropped here, whoever wrote it.

## The per-character table

Every column but Job and DPS is one of the reference parser's columns, counted
its way, with percentages to one decimal. Every figure is rounded on its value, halves away from zero, and a figure that rounds to zero has no sign.

A heading names the figure and the value carries the unit (100.0% needs no
"%" over it), and one figure has one name in every table: Share, Damage (or
Healing), Acc, Crit. Floating panels use the short forms (Dmg, %, WS Dmg,
Rng Acc, Dth), in sentence case like every other table heading.

| Column | What it is |
|---|---|
| Damage | everything counted: pet, and skillchains when the switch is on |
| Share | share of the party total |
| Acc (Accuracy) | own auto-attacks (`melee`: Attack, Offhand Attack) that connected / attempted |
| Crit | own auto-attacks that crit / those that dealt damage |
| Ranged Acc, Ranged Crit | the same two questions over own `ranged` rows alone |
| Delay | the average time from one round of own auto-attacks to the next, in seconds; see "Delay" |
| WS Damage, WS Avg, WS Share, WS Acc | own `ws` rows; Avg over weaponskills that dealt damage; Acc is dealt damage / used |
| SC Damage, SC Share | the chains this character closed; a dash with the switch off |
| Pet Damage, Pet Acc | rows with an `owner`; the pet's melee swings |

- **Accuracy is `Counting.Connects`, not `Hit`.** `Hit` asks whether damage
  landed, and feeds totals, averages and histograms. `Connects` asks whether
  the swing got through: a swing into shadows (31) is a hit, a melee swing that
  healed the target (373) is a hit, a melee Perfect Dodge (32) is not an
  attempt, and a weaponskill connects only if it dealt damage. The Actions
  table's Hits and Miss columns are damage counts, so a shadowed swing is a
  Miss there and a hit in Accuracy. Two questions, two answers.
- **Crit divides by `Hit`, not by `Connects`.** A swing into shadows
  connects but deals nothing and cannot crit; counting it would lower a
  character's crit rate for every shadow the monster had. The swings are the
  same ones Accuracy is over (own auto-attacks; no ranged attack,
  weaponskill, ability or pet), folded per use, so a multi-hit round's
  swings are each their own.
- **Ranged attacks have columns of their own.** A ranged attack's hit and
  crit rates are another weapon's, with another stat behind each; folded
  into Accuracy, a character's one or two shots a fight would move a melee
  figure that has nothing to do with them. Ranged Acc and Ranged Crit ask
  Accuracy's and Crit's questions of `ranged` rows (shadows, 31, a hit;
  crits are message 353, which the addon marks `crit`). A dash for anyone
  who never shot.
- **The Actions table's Acc is `Connects` over that action's uses.** A dash
  with nothing attempted (a melee Perfect Dodge is not an attempt). A
  character's heading has none: over every use of theirs it would be a
  third accuracy beside the per-character table's (auto-attacks alone).
  The heading's Hits and Miss are the rows under it together.
- **A pet's row is the owner's damage, never the owner's swing.** A pet's
  melee must not reach the owner's Accuracy, nor a pet's move WS.
- **Null means "nothing to measure" and prints as a dash.** A mage with no
  weaponskills has no WS Acc; 0% would say they missed every one.
- **Nobody at zero** in the table, the strip or the cumulative lines.
  Reaching the totals takes an action, not damage, and the Actions table
  shows what they did. One isolated stays listed though they dealt nothing,
  so the filter can be seen and let go.
- **The Party line is counted from the party's swings, not from the rows'
  percentages.** The line that closes the table prints the party's own
  Accuracy, weaponskill, skillchain and pet figures, worked out from every
  character's counts added together (`Aggregate.Party`, by `Split.Figures`,
  the one place a split column is worked out, for a row and for the party
  alike): three swings landed out of six is 50%, whatever the rows above
  say. An average of the rows' percentages would weigh a character who
  swung twice like one who swung two hundred times, and would not be the
  figure Compare prints for the same file (`Compare.Measure` already summed
  the counts). It is everyone counted, a character at zero included: their
  misses are the party's swings, though they have no row. The number under
  Job is the rows above it. A dash where nobody had anything to measure.
  The party's DPS there is the one in the band of figures, over the session
  clock.
- **One known difference from the reference parser:** it leaves melee
  additional effects out of its total and Zerg counts every `addl` row, so
  with enspells up Damage reads a little above it.

## Delay

How long a character takes from one round of auto-attacks to the next, on
average (`Delays`), shown in seconds to the millisecond. It is not the
weapon's delay: whatever the character did between two rounds (a
weaponskill, an ability, a spell, a ranged attack) is in it, animation and
all. That is time the weapon was not swinging, and the figure is meant to
show it.

- **A round is one packet**: every `melee` row of one character with the
  same `t`. A double or triple attack, an offhand, a kick attack and a
  Zanshin are rows of one round. Counted as swings they would put a sample
  of 0 between them.
- **A sample runs from one round to the next.** The first round only
  starts one: the file has no engage, and a sample from one would measure
  the walk to the monster. Each round ends a sample and starts the next.
- **Only the character's own rounds.** A pet's melee is never its owner's
  swing, as in Accuracy.
- **A sample is discarded**, and its second round still starts the next
  one, when:
  - **The first round's target died before the second**: its death line
    falls between the two, matched by id (as fights are). That includes
    the round that killed it, and a monster that respawned with the same
    id. The time after a kill is spent finding the next one.
  - **The two rounds were at different targets**: by id, or by name where
    a row has none. A switch, a monster that got away, one somebody else
    killed whose death line the file lacks. The same walk is in it.
  - **The character died between them.**
  - **Either round is outside the session, or a pause lies between
    them.** A pause comes off the clock, but no weapon stopped for it.
  - **It is longer than its ceiling.** The file never says when a
    character was asleep, stunned, out of range, disengaged and engaged
    again, or using an item, and a single such gap in twenty samples moves
    the average by a second. A sample may be up to twice the character's
    typical one, and once more of it for each of their own actions between
    the two rounds (a weaponskill starts the swing over). An action is a
    moment: an area weaponskill on three monsters is one. Typical is the
    lower median of their samples with no action between, or of all their
    samples where none is clean. The lower median, so that of two samples,
    one held up, the other is typical.
- **Paired before anything is isolated.** Rounds are paired over every row
  the reader holds, whatever the viewer's switches, as kills are. Paired
  after a target was isolated, a round at Kirin, a minute at the adds, and
  a round at Kirin again would be one sample a minute long. The ceiling's
  typical sample is the session's too, so a filter cannot change which
  samples count.
- **Then cut by the switches**: a sample is of the targets or the fight
  isolated when both its rounds are (they are at one target, so it is in
  or out whole). A dash while Melee is not among the types isolated, as
  Accuracy is. The characters isolated take nothing away: each row is its
  own character's figure.
- **The Party line has none.** One average over a great katana and a
  dagger describes nobody.
- **The Overview's By target tab** gives each character their samples at
  that target.
- **It starts and ends no clock**, and an export needs nothing new: its
  rows keep their times and ids, and its death lines go with it.

## The session clock

Every number is measured from the session's zero, and there is no other clock
(`Session`).

- **Start arms; the first counted row latches the zero**, at that row's own
  time. Pressing early costs nothing. A stopwatch that must be pressed on the
  frame of the first swing is always a second or two wrong, and every DPS is
  divided by that error.
- **Idle and armed both count nothing.** There is no zero to measure from.
- **What starts the clock is exactly what would be counted**: not a monster's
  swing, not a skillchain with the switch off. Whoever is isolated, any
  party member's swing starts it (see "Isolating characters").
- **A miss starts the clock.** Waiting for damage would put the misses before
  it outside the session and out of accuracy.
- **A heal does not, nor does support.** Only a counted damage row latches; a
  second definition of "counted" would be needed otherwise. A Protect cast
  before the pull is before the zero, and is not counted.
- **The arming time is the press, exactly**: the wire clock is the PC's, to
  the millisecond, so a swing stamped before the press came before it.
- **The latch is sticky.** A later filter change cannot re-date a running
  session. A filter change can latch an armed one, and that row is then the
  first thing counted, so it is the right zero.
- **Pause stops damage and clock together**, and a pause is subtracted, not
  skipped: two swings either side of a three-minute pause come out three
  minutes closer. Reading goes on during a pause; rows are dropped by their
  own timestamps, so poll latency cannot move one across the boundary.
- **A paused clock ends at the last party damage row**, not at the press
  (`Session.Snap`, `Counting.LastCounted`). Pause is pressed some time after
  the last swing, never on it, and that wait would be in every DPS the parse
  is remembered by. The end is that row's own time, and the row is counted:
  a pause holds what lies strictly between its ends, so a row in the very
  millisecond a clock stops is in (`Session.InPause`). The session runs from
  its first row to its last, exactly. A pull of one swing has no length, and
  its rates are a dash (`Counting.PerSecond`): an amount over no time is no
  rate, and nothing over no time is 0.
  - **What ends it is what starts it**: a miss does, a monster's swing and a
    heal do not. A heal after the last damage row is outside the session,
    and is not drawn or exported.
  - **But without the viewer's switches.** Any party row ends it, whoever
    is isolated and skillchain included. The zero is latched once and stays;
    an end worked out from the filters would move with each one, and an
    exported file carries no filters to work it out from again.
  - **Never later than the clock really stopped**: the press. Paused,
    resumed and paused again with nothing swung, the end is still the last
    row, before both pauses.
  - **The press and the pauses are kept as they happened**, and the end is
    worked out from the rows' own times on each read, so a row written
    before the press and polled after it moves the end. Resume puts the
    whole wait back on the clock: the session was not over after all.
  - **Screen, file and Compare read the one end.** An export is written as a
    session paused there. An import whose pause is later than its last row
    is snapped there when read, as a live session would be.
- **The second button is Pause or Cancel, never both.** Cancel calls off
  what has not happened yet: an arming, or a restart still being asked
  about. It never drops a measurement. A session with damage in it is ended
  by Start.
- **Start during a session re-arms**, and drops the rows read so far while
  keeping the read offset, the roster, the colour slots and the filters.
- **While armed, Start is held off.** Nothing has been counted, so pressing
  it again would only move the arming to now, which no player would notice;
  an enabled button that does nothing reads as broken. Cancel calls an
  arming off.
- **Over a started session, Start asks first**, in the pair itself and in no
  window: Start reads Confirm and the second button Cancel, on the main bar,
  every panel bar and the tray menu at once (`Tracker.First`). Start sits
  beside Pause, and reaching for one and pressing the other would drop the
  fight; the press that follows that slip lands on the second button, which
  is Cancel. The session is measured as before while the question is up.
  Unanswered for 5 seconds, the pull is kept and the pair is itself again,
  so Pause is never out of reach for long. A second press within half a
  second of the first is no answer: a double-click is one gesture. Idle or
  armed there is nothing to lose, and Start acts at once.
- **One denominator.** `Counting.Aggregate` divides the party's DPS and each
  character's by the session clock, so the column adds up to the party figure.
- **DPS decays between polls**: the total holds and the clock grows, so the
  elapsed time, the party DPS and each character's DPS are rewritten at the
  draw frequency (30 times a second unless set), together. A party figure
  decaying past a frozen column reads as a bug.
- **The chart's left edge is the zero and its right edge is the clock**, paused
  included. A flat line out to the present is a falling DPS, drawn. The axis
  and the DPS beside it must always describe the same span.
- **The session is not saved.** A restart returns to idle; a clock restored
  from an earlier run would be measuring time nobody was fighting.

## Isolating targets

The Target button counts only the damage dealt to the targets picked
(`Targets`, and one line of `Counting.Counted`). None picked is every target.

- **A target is its name.** Three Goblin Pathfinders are one target, as
  they are one line of the By target table, "Goblin Pathfinder (3)"
  with the kills in brackets. One of them is one fight (below).
- **One fight can be isolated too**, from the Battle Log: the rows of
  that one life of that one monster (`Fight.Holds`), "Damage to Tiger
  [00B]". Alone, it has a DPS of its own (below), and picks the fight's
  span as the Timelines' range (see "A range on the Timeline"). Beside picked targets it adds to
  them: a row of either counts, so Mandragora and one Tiger fight are
  "Damage to 2 targets", every Mandragora and that one Tiger.
- **Several can be picked**, and the list they are picked from is largest
  first (`Targets.Menu`), two that took the same by name, whatever their
  case; over Compare's two runs, by run B's. The list is ranked as it
  opens and holds that order while it is open, a target first hit
  meanwhile coming at the end: a list ranked on every count would move
  under the pointer while a session counts. Every filter's menu goes so,
  the Healing section's by what was healed.
- **The Damage section's By target table picks as well**, and is the same
  filter's: a row pressed is that target's line of the menu chosen. It
  lists the same targets with the same figures, largest first
  (`Targets.Ranked`), as Compare's table does and as a table of damage is
  read; whatever is picked that nothing was dealt to comes after, with
  dashes. Under them, where any row named no target, a line says what
  those came to (`Targets.Unnamed`): it is in the total, and there is
  nothing of it to pick.
- **By target's Acc, WS Avg and WS % are the Party line's with that target
  isolated** (`Counting.ByTarget`, through the same `Split.Figures`):
  the party's auto-attacks at it, its weaponskills' damage over
  those that dealt it damage, and that damage out of what it took. A row
  is asked its target before its use is folded, as isolating asks it, so
  an area weaponskill is one use at each target it reached, of what it
  dealt to that one, and one that dealt one of them nothing is a miss at
  that one. Of the types isolated, as the Damage column is; a dash where
  there is nothing to measure. By damage type has no such columns.
- **The Overview's By target tab is the per-character table under each
  target** (`TargetGroups`). A target's heading is its line of By target
  (the same total, the Party line's figures with it alone isolated) and
  is pressed to show or put away the characters under it. Under it each
  character's row is what their By character row reads with that target
  alone isolated, folded the same way. A heading's Share is its share
  of what every target took; a character's is their share of what that
  target took, from everyone, isolated or not, so the rows under a
  target add to 100% and the row is shaded in their colour to their
  damage out of that target's leader's. The heading is shaded in the
  slate to what the target took out of what the target that took most
  took. It lists every target and every character whatever
  is isolated, as By target and By character do; those none of which
  counts are dimmed. There is no DPS (a target's damage over the session
  clock is no rate anybody dealt, as below) and no deaths (a death is at
  no target). Its boxes isolate, as By character's do (below).
- **The Overview's By character tab has each character's targets under
  them** (the same `TargetGroups`, read the other way): a heading is
  pressed to show or put away their targets, and each target's row is
  their row with that target alone isolated. Its Share is that
  target's share of the character's damage, so the rows under a heading
  add to 100%, and it is shaded in the slate (it is a target, not them)
  to that target out of their largest. No DPS or deaths there either. Every heading starts
  folded, in both tabs; what is open is not saved.
- **The Overview's boxes set the character and target filters, and
  nothing else** (`OverviewTicks`). There is no third filter: "Hasaya at
  Kirin" is Hasaya isolated and Kirin isolated, which every pane, the
  menus, Clear and the total's wording already understand. Two filters
  cut together are always a block, every character isolated at every
  target isolated, and the boxes say what is counted, so they keep to
  it. A heading's box is ticked while every row under it counts (and
  isolated with nothing under the headings isolated, all of it counts,
  whatever it does next), part ticked while some do. Pressed, a ticked
  heading is let go, and what was isolated under the headings with it
  when nothing else is left beside it (or all of that would count for
  everyone); any other becomes all of it, and since that cannot be while
  anything is isolated under the headings, that is let go. A row's box, a pair:
  one not counted joins the block when it shares a side with it (one
  more target for a character isolated beside targets; one more
  character at a target isolated beside characters), and is otherwise
  all that is counted; a counted one goes, taking as little else as the
  block allows (one target of several, one character of several). One
  row unticked under a heading that was all ticked leaves the rest of
  that heading ticked: its other targets (or characters) are isolated
  in its place. A pair from another character and another target is a
  fresh start, not a widened block, because widening both filters would
  count the two crossed pairs nobody ticked.
- **The list names every target whatever is picked**, each with what it took
  from the characters who count (the characters isolated and the
  skillchain switch apply; the targets picked do not). A target nothing landed on is not
  listed, and neither are rows that name no target, which cannot be picked.
  A picked name stays listed, with dashes, while nothing that counts was
  dealt to it: a filter that could not be seen could not be taken off.
- **Asked of the row, before its use is folded.** An area attack that reached
  an isolated target and two others is one use that dealt what it dealt to
  that one: one hit, that damage, that target's name.
- **No rate is given while a target is isolated by name** (`Snapshot.Rate`).
  The clock is the session's. It ran while the party fought everything
  else, so damage to one target over it is no DPS anybody dealt, and a
  name fought in several pulls has no one clock of its own. A dash, not a
  number that reads low: Party DPS and its "running" mark, DPS in every
  row of the per-character table and on its Party line; in Compare, the
  Party DPS figure and its change, and DPS and its change in every row.
- **One fight isolated alone has a DPS: over its kill time**
  (`Snapshot.FightClock`, `Fight.Length`), the party's first damage to it
  to its death line, the clock the Battle Log's DPS is over. So the Party
  line reads the Battle Log's figure for the fight, and each character's
  row their damage to it over the same time. The band's note says so
  ("over its kill time, 0:02.3"). Over its own span as the range (as
  pressing it picks), or no range, that is the clock; under a range of
  another span, the range's, as any range is its own clock. The "running"
  mark stays away: it is over the session's clock. Beside a name isolated
  too there is no clock again, and a dash.
- **Kills an hour are the one rate that stays** (`Snapshot.KillRate`): of
  the targets isolated, over the session clock. A kill is a moment, not an
  amount spread over the fight, so how many fell in an hour of the session
  is as true of one target as of all. With one fight isolated there is one
  kill, and its kill time is given instead.
- **Everything else is counted as it was, of those rows alone**: totals,
  shares (of the isolated damage), accuracy (of the swings at those
  targets), the weaponskill, skillchain and pet columns, the biggest hit,
  the per 20 s bars and the cumulative lines, which are still drawn over the
  whole session clock and lie flat while the target was not being hit.
- **The clock does not move.** The zero and the end are the session's and are
  asked without the targets (`Counting.FirstCounted`, `LastCounted`), as the
  end is asked without the viewer's other switches. Elapsed, and Length in
  Compare, read as they did.
- **The total says what it is a total of**: "Damage to Kirin", "Damage to 3
  targets", with its share of the damage to every target under it.
- **The damage's targets cut no healing.** A heal's target is who it
  healed; the Healing section isolates those with a filter of its own (see
  "Isolating healing").
- **The characters listed are of the targets isolated**, as the types
  are (see "Isolating characters").
- **What is picked is not a setting, and belongs to the parse it was
  picked in.** The session and each parse open in View keep their own
  while another is on screen, and get it back when they come on screen
  again: switching tabs to look at another parse is not a new question
  about this one. The session's is emptied by Start and by a new event
  file, a parse's when its tab is closed; in Compare, when a slot is given
  another parse or cleared. A filter kept for the next pull would count
  nothing, with nothing listed to untick. It is not in an export: filters
  are the viewer's.
- **Compare isolates in both runs at once**, by name, and has a filter of its
  own: its targets are two files', not the session's. By target goes on
  listing every target, largest first, with the isolated ones marked.

## Kills and deaths

From the death lines (`Kills`). A kill is the party's, never a character's:
who landed the killing blow is not shown.

- **A monster's id names a spawn point, not one life.** A monster that
  respawns comes back with the same id, so its death line is what splits
  one fight on it from the next. A fight is the party's rows at that id
  after its last death line (or from the start) up to its own.
- **One monster is shown with its code**, the last three hex digits of
  the id, uppercase, as XIUI's target bar shows them: 17195010 is
  `0x1066002`, "Tiger [002]". It is the monster's slot in its zone, so the
  same code comes back each time that spawn is killed. **Every monster of a
  name is shown with its kills**: "Tiger (10)". Ids are compared whole; the
  code is only shown.
- **A row or death line without an id is no fight's**: it is matched by
  id alone, never by name. Its damage still counts everywhere else.
- **Kill time is the party's first damage to it to its death line**, of
  the wall clock. Misses and hits for nothing before the first damage are
  no start: a pull opened by a miss would otherwise count the time it took
  to land a blow (in one parse, 91 seconds); with no damage at all, its
  first row. Its first row is still where its rows start (`Fight.Holds`). The death line comes about a second after the killing blow;
  it is the only end the file states. A fight's DPS is its damage over its
  kill time: a clock that is the fight's own.
- **A kill is in the session when its killing blow is**: the last party
  row at it before its death line, and it is drawn there. Asked of every
  party row, whatever the viewer's switches, as the session's end is. The
  death line comes after that blow, so the last kill of a pull would
  otherwise fall after the end a paused clock is snapped to. With no party
  row at it, the death line's own time is asked. An export writes a kill's
  line with its blow, after the end if that is where it fell.
- **A fight's damage is what the characters who count dealt it**, as By
  target's is, over the whole fight, as its kill time is: blows before
  the session's zero (a replay cropped mid-fight) or in a pause count
  too, so its DPS is one clock's damage over that clock. An export keeps
  only the rows in the session, so a fight cut by the session's edges
  reads less damage and a shorter kill time in the parse made from it.
- **A party death is in the session when its time is**, as a heal is: one
  after the last party damage row is after the end. While characters are
  isolated, the band counts their deaths alone; the Deaths column is each
  character's own, isolated or not.
- **Nobody is shown as down.** The file says when someone died and nothing
  about when they were raised. What it does say is when they next did
  something of their own (a swing, a cast, a heal, a buff, an enfeeble;
  being healed is not acting), and the cumulative line is dashed from the
  death to there, or to the end where they have not.
- **Deaths start and end no clock**, and are no damage and no attempt.
- **The Overview's Deaths column** is each character's deaths in the
  session; the Party line's, everyone's. Only a player's death line is a
  death: a pet's is not its owner's.
- **Kills an hour** are over the session clock; see "Isolating targets".

## Isolating damage types

The Type button, beside the Target button over the Damage section and in
Compare, counts only the damage of the types picked (`DamageTypes`, and one
more line of `Counting.Counted`); over the Damage section, the rows of the
By damage type table pick as well (Compare has no such table: its Type
button is the one way in). It is the targets' rule along another cut, and what is
said above of picking holds here: several, largest first, held while the
list is open, a list that names them all, kept and emptied with the targets. The Damage section's table lists the types in the order they
have always had (`DamageTypes.Listed`: melee, weaponskills,
skillchains, magic, ...), not by size: they are the same few in every
fight, and are found where they always are.

- **A type is a line of the Damage section's By damage type table**, and
  Compare's Type button cuts by the same lines. A row's type is its
  `kind`, but a pet's rows are the one type "Pet" whatever the pet did
  (`DamageTypes.Of`): the table has always summed them so, and a filter has
  to cut where the table does.
- **A type takes no rate away.** A type is dealt all through a fight, so its
  damage over the run's clock is a DPS somebody dealt: melee DPS, magic DPS.
  The dashes are the targets' alone.
- **Types and targets isolate together, and each list is of what the other
  leaves** (`Tracker.Count`, `Compare.Measure`). With Kirin isolated, the
  types listed are of the damage dealt to Kirin; with Melee isolated, the
  targets listed are of what melee dealt to each, and "All targets" is the
  melee total. Neither list is cut by its own filter, or there would be
  nothing left on it to pick.
- **A type's Share is of every type's damage**, isolated or not. The run's
  total is then only the isolated types', and a share of that would put the
  others over 100%.
- **Figures with nothing left to measure are dashes, as ever**: with
  Weaponskills isolated there is no melee swing to have an Accuracy of.
- **The total says both**: "Melee damage", "Damage of 2 types",
  "Weaponskills damage to Kirin" (`DamageTypes.Heading`).
- **With Include Skillchains off there is no Skillchains line**, and one that
  was picked stays on the menu with dashes, where it can be unticked.
- **Under the total, its share is of everything**: of the damage of every
  type to every target, whatever is isolated.

## Isolating characters

A tick on a character's box in the Overview, or on the Character menu
beside Target, counts only the damage that character dealt
(`Counting.Counts`, one line of `Counting.Counted`): in the band, the
cumulative chart, the Actions table, the Battle Log, By target and By damage
type. Another tick adds a character; unticking one lets it go; Clear
empties it. (The Overview's boxes set the targets isolated too: see
"Isolating targets".) None isolated is everyone. It works as a target does, for
the same reason: "what did these two do" is a question about part of the
fight, asked of the fight, not a change to what the party was.

- **Healing has its own** casters, targets and spells (see "Isolating
  healing"). The two never cut each other. Who healed is not a question
  about who dealt damage, and a damage dealer isolated would leave the
  healing section empty.
- **Everyone stays in the table, with their own figures**; those not
  isolated are dimmed. A row that hid its figures could not be compared
  with, and one taken out could not be pressed back in. A character's
  Share is of everyone's, as a target's is of every target's.
- **The Party line is of those isolated**: how many, their total, their
  share of everyone's, and their Accuracy and rates over their own swings.
- **The total says whose it is**: "Damage by Hasaya", "Melee damage by 2
  characters to Kirin", "Healing by Sylviane", with its share of everyone's
  under it.
- **Each list is of what the others leave.** The characters listed are of
  the damage dealt to the targets and of the types isolated, and in the
  fight isolated; the targets and types listed are of the characters
  isolated. No list is cut by its own filter, or there would be nothing left
  on it to pick.
- **The clock does not move**, as with targets: the zero and the end are
  asked without the characters (`Counting.FirstCounted`, `LastCounted`). A
  filter set afterwards must not re-date a session, and one pull is as long
  whoever is looked at.
- **A rate stays a rate.** The characters isolated were in the fight all
  through it, so their damage over the session clock is a DPS they dealt.
- **Not a setting.** What is isolated belongs to the parse it was asked of,
  kept per parse and emptied by Start and a new event file, as targets are
  and for the same reason: one kept for the next pull would cut that pull's
  totals with nothing to say so but a dimmed row.
- **A floating panel's strip dims, and is not pressed.** A panel lies over
  the game and is often clicked through; a filter set by a stray click
  there would change every total on screen.

## Isolating healing

The Healing section asks its own three questions, as the Damage section asks
its character, target and type: which casters (the Caster button, and the
Overview's boxes), which targets, the people healed (the Target button, and
the boxes beside the casters'), and which spells (the Spell button, a heal
as its line names it, a pet's by its own name). None picked is everything.
They cut no damage, and the damage's cut no healing: who healed whom is not
a question about who dealt damage to what. The words are the Heals pane's:
a caster casts, a target is healed.

- **The Overview is the Damage section's, over the heals**
  (`Tracker.Count`'s `HealGroups`, `OverviewTicks`). By caster, each
  caster's heading has the targets they healed under it; By target, each
  target's heading has their casters under it. A heading is pressed to fold
  what is under it, a box ticked to isolate, by the same rules as the
  damage's boxes (see "Isolating targets"): "Sylviane at Hasaya" is
  Sylviane isolated and Hasaya isolated. The rows under a heading are of
  the spells isolated, every caster at every target, so the next one is
  picked from the same place. A caster's heading is of the targets and
  spells isolated; a target's heading is everything that reached them.
  Under a caster, a row's Share is that target's share of the
  caster's, so the rows add to 100%; under a target, the caster's share of
  what that target got. No pet column under a heading: it is the pet's
  part of the caster's healing, and a row there is one target's.
- **Each list is of what the others leave.** The casters listed are of
  the targets and spells isolated; the targets of the casters and spells;
  the spells of the casters and targets. A target none of the casters
  isolated reached is not listed. One picked stays, with dashes, while
  nothing that counts reached it.
- **Asked of each heal, before its cast is folded.** A Curaga that reached
  an isolated target and four others is one heal on that target, one cast
  that reached them, what it healed them.
- **A cast's MP is shared among everyone it reached, isolated or not**
  (`Healing.Totals`' `reach`). A Curaga II on five charged to one of them
  alone is a fifth of its 120 MP, as that person's MP Spent in the Heals
  table always was; with two of the five isolated, two fifths. HP/MP is
  then what was healed on them over what was spent on them. Charging the
  whole cast to one target would read a Curaga as a poor heal on everyone
  it reached.
- **HPS stays a rate**, whatever is isolated, under a heading too. The
  casters were healing all through the session, so their healing of one
  target over its clock is a rate they healed that target at. Not as the
  damage's targets: a monster is fought for part of the session, a party
  member is in it all through.
- **Support is cut by the casters alone.** A buff's or an enfeeble's
  target is not a person healed, and no spell of a heal is a buff.
- **The total says what it is of**: "Healing by Sylviane", "Cure IV
  healing by Sylviane to Hasaya", "Healing of 2 spells by 2 casters to 3
  targets", with its share of everyone's under it.
- **Not a setting**, as the damage's filters are not: kept per parse and
  emptied by Start and a new event file. The tab shown is saved
  (`healOverviewBy`).
- **A floating panel's strip is the casters'**, either tab, and dims; its
  bar says what is isolated.

## Healing

`Healing.Filter` applies the session window as the damage filter does, and
the casters, targets and spells isolated (see "Isolating healing"), and
credits a pet's heal
to its owner.

- **A pet's heals are its owner's healing**, as its damage is their damage:
  in Healing, its Share, HPS, Casts, Avg, the top healer, the cumulative
  chart and Compare. Pet Healing is the pet's part of Healing, said apart.
  It once left them out, as the reference parser does, and a dragoon whose
  wyvern did all the healing read 0 under Healing beside a five-figure Pet
  Healing.
- **Casts are one per `use`**, however many targets; Avg is total / casts.
- **Overcure is estimated, from the cures alone** (see "Overcure"). The
  packet does not carry the target's missing HP.
- **A cure on a full target healed 0; it did not miss.** The cumulative line
  and the histogram reuse the damage code on a row-shaped copy
  (`Healing.AsEvents`) where every heal is a hit.
- HPS ticks with DPS, over the same clock.
- **The Party line under Healing by character** prints what `Healing.Totals`
  already has for the party: Healing, casts, total over casts, and how much
  of it the pets healed. Nothing new is counted for it.
- **The Heals table lists the heals three ways** (saved as `healsBy`),
  each three lines deep: By spell, character → heal → person reached; By
  caster, character → person healed → heal; By target, person healed →
  character → heal. All come from `Healing.Totals` (`HealAction.Targets`,
  `HealerTotals.Targets`, `HealTotals.Targets`).
  - **On a person, a cast is one that reached them**: a Curaga on five is a
    cast for each of the five, and Avg is what one of those casts healed
    that person. Min and Max are the same per-target figures as a heal's.
  - **A person's line holds the pet's heals on them too**, under the pet's
    name a line further in, so a character's people add up to everything
    under their heading, as their heals do. Share on a second line is out of
    that (the pet's included); on a third, out of the line it is under.
  - **By target, a person's heading is everything that reached them**, pets'
    heals included, and its share is of everything healed, so the headings
    add up to the party's Healing. Unlike a character's heading, the pets'
    part is not said apart: it is what they received,
    whoever's it was. A pet's heals are under its owner, by the pet's name.
  - **A drill-down on a person is of every cast that reached them**, each
    what it healed them alone (`Healing.Distribution` with a target): the
    same cast is one figure here and another, summed over all it reached, in
    the heal's own drill-down. One heal on one person is the same drill-down
    in every way, and so is everything one character cast on one person.

## MP Spent and HP/MP

How much HP a healer's MP bought (`ManaCost`, `Healing.Totals`): columns in
Healing by character, the Heals table and the floating strip.

- **A cast costs its list MP**, looked up by the heal line's `via` and
  `actionId`: a spell by its spell id (Cures, Curagas, Blue Magic's cures),
  a pet's heal by the server's ability id (Healing Ruby, Healing Ruby II,
  Whispering Wind, whose MP is the summoner's). The costs are the server's
  own (LandSandBoat's `spell_list.sql` and `summoner.lua`). The addon writes
  no cost, and need not: the cost is the same for everyone who casts it, and
  a table in Zerg reads older files and saved parses too.
- **The list cost, not what was spent.** Conserve MP, Manafont and Apogee
  change what a cast cost, and nothing in the packet says so. Those casts
  read a little dear. Measuring a character's MP drop could be done only for
  the file's own character, mixed with Refresh ticks.
- **A spell a pet cast costs its owner nothing.** An automaton's Cure IV
  (or any pet's spell) is paid from the pet's own MP, so it is no MP of the
  player's: a dash, and left out of both sides as a free heal is. Its HP is
  still the owner's healing, as every pet heal is. A Blood Pact is the one
  pet heal the player pays for.
- **Once a cast, however many it reached**, as Casts: a Curaga II on five
  is 120 MP and the HP of all five.
- **HP/MP is what the casts that cost MP healed, over that MP.** A heal that
  costs none (Chakra, Reward, a waltz, a wyvern's breath, and Restoral,
  which the server's tables do not have) moves neither side, and is a dash
  in both columns. Otherwise a DRG/WHM's free breaths would make their
  cures look cheap.
- **Waste shows by itself, with nothing estimated.** `hp` is what the
  target got: a cure on someone at full health is 0 and still costs its
  MP, so HP/MP falls. Nothing about anyone's missing HP goes into HP/MP;
  Overcure, beside it, is the estimate.
- **On a person, a cast's MP is shared evenly among everyone it reached**:
  a Curaga II on five is 24 MP on each, so the person who was already full
  reads 0. A second result on the same person is not charged again. The
  people under a heal add up to its MP.

## Overcure

What the cures would have healed past what their targets were missing
(`Overcure`, `Healing.Totals`): Overcure and Overcure % in Healing by
character (its Party line too) and the Heals table, where Base says what
each heal is measured against.

- **A heal line never says what the target was missing**, so this is an
  estimate, not a count. A cure's full amount is fixed for one caster, one
  spell and one target (LandSandBoat's `getCureFinal`: the caster's Cure
  Potency and skill, the target's own cure-received gear), and the server
  then caps it at the target's missing HP. So whatever a cast heals that
  falls short of the full amount was cut short by the target's HP.
- **The full amount is learned, per caster and spell: the base.** It is an
  amount that keeps recurring: three times on two people, twice in one
  cast, or three times and 15 % of one person's casts (a cure only ever
  cast on the tank). The first try at overcure measured every cast against
  the best the spell had done so far, which forgave early casts and charged
  every one after a buffed cast; a recurring amount is neither.
- **Day and weather are amounts too, not overcure.** A Light cure has a
  one-in-three chance per target (each target of a Curaga rolls apart) of
  taking the day and weather (`calculateDayAndWeather`): weather ±0.10 or
  ±0.25, day ±0.10, bonuses added first, kept to 0..1.4. Every amount
  those sums allow on a base is a whole cast. The game day is not worked
  out from the clock, on purpose: a server may keep its own. So every sum
  is allowed, all session. A cast that lands on one by chance (1 in 100 or
  so here) is counted whole.
- **An amount another explains is not a base.** One that is a day/weather or
  sealed amount of a commoner base (landed at least half as often: two casts
  in three are on the base, before capping) goes. A day/weather step may
  explain one away only if it shows in two casters' or spells' cures:
  weather reaches everyone alike, and one seen in a single caster's cures
  is a coincidence (Federal's Cure V 760 is 661 × 1.15, and is his base).
  Two bases can stand (a caster changed gear): the Base cell shows the one
  most casts landed on, and its pointer is told the other ("Also 196").
- **Divine Seal doubles a whole cast**, and the addon does not say so. A
  cast with a result above every unsealed amount and on twice one is sealed,
  every target of it: a whole cast, never a base.
- **A target's gear** shows as an amount they get from a spell and no one
  else does. One that recurs on them often enough is a base of its own; one
  that recurs on them three times but too rarely for that (the rest were cut
  short) is read as gear (between 0.8 and 1.35, and not a day/weather
  step), and their base is the caster's times it. Under a heal, a person's
  line shows their Base only where it differs.
- **A capped cast is charged against the plain base**, never a day/weather
  amount: what the base would have healed that person, less what it
  healed. A cure on someone at full health (0) is charged the whole base.
  With two bases, each is weighed by its share of the whole casts: that
  person's own, and everyone else's worth five casts. A cast above every
  full amount is not charged.
- **Overcure % is Overcure out of what those cures would have healed
  whole**: Overcure over Overcure plus what they healed. A heal with no
  base (cast once, or never the same twice; a Curaga III cast once) has
  no overcure: a dash, and what it healed is left out of both sides.
- **Over the whole session.** The bases are learned from every heal of the
  session, whoever is isolated and whatever range is picked, so a range or
  a filter charges against the same bases. They are learned again as heals
  come in: early in a session a figure can move.
- **Not modelled:** an obi forcing the day and weather, Iridescence,
  Twilight Cape, Rapture, Healer's Roll (whose effect the parses did not
  show), Blue Magic's elements. A capped sealed cure on one target is
  charged against the base, not twice it.

## Support

Buffs, status removals and wards (`Support`), listed in the Healing
section's Support pane. Enfeebles (`EventReader.Enfeebles`) are listed in
the same pane, by the Buffs / Enfeebles switch in its heading, and every
rule here holds for them too, with the monsters an enfeeble reached for
the people a buff reached.

- **Casts, hits and misses, and nothing else.** A buff has no amount:
  there is no total, share, average or rate to give of one, and it is in
  none of Healing's. Healing's Casts and Avg / cast are of heals alone.
- **A cast is one use**, however many it reached: a Protectra on six is one.
  One that took effect and one that had none are both casts.
- **Hit and Miss count the people reached**, not casts: each person a cast
  reached is a hit if it took effect on them and a miss if it had none
  (the addon's `hit`). A Protectra on six that took on four is one cast,
  four hits and two misses. Counting casts instead would make that
  Protectra one hit and hide the two it was wasted on. Hit % is hits out of
  hits and misses; a character's line adds up their actions'. There is no
  low mark on it: an Erase that found nothing to remove is a miss and
  often meant to be.
- **An enfeeble's miss is every monster it did not take on**: one that
  resisted, and one it had no effect on (already asleep, immune). A Sleepga
  on a sleeping monster is a cast spent for nothing, as an Erase that found
  nothing is; one column for both keeps the two views one table.
- **Per person reached**, under an action opened: the same three for each
  person (or pet) it reached. Casts there are the casts that reached them,
  each once however many results it had on them, so a person's Casts can
  be fewer than the action's but never more. Most hits first.
- **A monster reached has no colour and no alias**: only the party's names
  take colour slots and aliases, and asking for a monster's would spend one.
- **Only what the party did, and never a debuff on the party.** A monster's
  Slow on a character is not in the file (the addon writes only actions one
  of ours took), and a support row needs both ends ours. On a target of
  ours the addon writes only actions on its support list, by action id:
  spells and abilities the game lets nobody aim at an enemy. A message
  can't be trusted for this (the server answers Slow with the same message
  as Haste). So a charmed member's Lullaby or attack on the party is never
  written.
- **The session's window and the healers isolated, as heals have them**:
  from the zero to the end, a pause's casts left out, with healers isolated
  the others' too, a
  pet's credited to its owner under the pet's name (`Titan: Earthen Ward`).
- **It starts and ends no clock.** The zero and the end are damage rows'.
- **Exported among the events, as the file has them**, and filed apart again
  when read. Enfeebles go among the events as enfeeble lines, as the addon
  wrote them.
- Compare does not list support.

## Export, import and Compare

- **Export only while paused** (`ParseFile.Export`): a running clock would be
  out of date before the file was written.
- **The file is the addon's own records, replayed.** Rows and job lines are
  stored in the wire format (`t` in milliseconds) and read back through
  `EventReader.Feed`, the same door a live line uses. With them go what the records cannot state:
  the session and the spawn kinds.
- **Death lines go among the events**, as the addon wrote them, and rows
  keep their `targetId`. A kill goes with its killing blow (see "Kills and
  deaths").
- **Every export has an event list and a heal list**, each possibly empty: a
  parse in which nobody healed has `"heals": []` and opens like any other.
  A file without the heal list is refused.
- **Only rows the session covers are written.** Filters are not: what is
  isolated, the skillchain switch and Hide names are the viewer's.
- **An import is locked** (no Start, no Pause) and takes nothing from the live
  session, which goes on being read and measured underneath.
- **An import lives in the View section** and is counted only while that
  section is on screen. The Parse tab (Damage and Healing) is always the session; leaving
  View keeps the parse open for the way back.
- **A file that is not a parse this Zerg reads is refused with one message**,
  whatever the reason (`ParseImportException.Invalid`): "Unable to load
  parse: invalid format, check VibeXI version." The reason
  (`ImportError`) goes to the log. Any reason means the same thing to the
  player, and the likeliest is a file from another version.
- **A parse of format version 1 is refused** (`ImportError.TooOld`): its
  records' times are seconds, which read as milliseconds would be January
  1970. Version 2 is the first with milliseconds; an older Zerg refuses it
  as too new.
- **A parse must have every part a version 2 export writes**: the session's
  `armedAt`, `startedAt`, `pausedAt` and `spans`, and the `kinds` and `jobs`
  lists. A parse missing one was not written by this Zerg.
- **Exports are `.zerg`, never `.jsonl`** (`ParseFile.CanSaveAs`): the newest
  `*.jsonl` in the events folder is what Zerg follows. Detection is by
  content. Files written by the browser build that came before Zerg (`.json`)
  are not supported.
- **The owner travels in the file**, so colour slot 0 and the one name Hide
  names keeps are the exporter's.
- **A compared run is an import measured by the same pipeline**
  (`Compare.Measure`), so a compared figure is the figure Zerg prints when
  that file is imported. Every change is B − A, every percentage that over A.
- **By Job re-actors onto the main job before the totals**, so a job's accuracy
  is over its combined swings. An unreported job is "Unknown job" and is never
  borrowed from the other run.
- **The shorter run's line ends where the run ends.** Carried flat it would
  claim it was still being measured.
- **A run nobody healed in healed 0**, in Healing mode as anywhere: every
  export since heal lines has its heal list, so none is none.
- **An action's two distributions share one set of bins** (`Compare.Spread`;
  a heal's, `Compare.HealSpread`), from the least hit of either run to the greatest, so a column of A's stands
  beside the column of B's for the same damage. The width is the finer of the
  two runs' own Freedman–Diaconis widths (the wider would flatten the tighter
  run), cut by the rule in "Distribution columns", to fewer columns than one
  histogram has (20, 30 under Fine), since each bin holds two.
- **A column there is a share of that run's hits, not a count.** Two runs are
  seldom the same length; by count the longer dwarfs the other whatever their
  shapes. The counts are in the hover card. Each run's figures are
  `Counting.Distribution`'s, the ones that file's own drill-down prints.
- **A heal's distribution is of casts**, each what it healed over everyone it
  reached, pet heals under the pet's name. A run that never cast the heal
  cast it 0 times.
- **Kills per hour, Avg kill time and Deaths** are each run's own (see
  "Kills and deaths"), the change in deaths a count ("+1"); fewer seconds
  and fewer deaths are the good way. The Battle Log counts each run's
  kills of a kind of monster (see "Compare"). A run with no kill reads 0
  kills; its average kill time, with nothing to average, is a dash.

## Replay

An addon event file read whole, cropped to a range and exported (`Replay`,
`Tracker.Replaying`).

- **Every line goes through `EventReader.Feed`**, as a polled line does,
  into one reader. A replay is not a second way of reading the file.
- **A replay is an import**: it lives in a View tab, is read only (no Start,
  no Pause, no new lines) and takes nothing from the live session. The one
  difference is its clock, which is the range picked over it.
- **A range is measured as Start and Pause would have measured it**
  (`Replay.Crop`): armed at its start; its zero the first party row from
  there; paused at its end, and snapped back to the last party row at or
  before it (`Session.Snap`). A row at either end is in the range. The
  handles stand on whole seconds (`ReplayRange.Set`), the step they move
  by. Dragging a handle into a quiet stretch moves no clock.
- **Asked without the viewer's switches.** The zero, the end and the bars
  are of every party row, skillchains included and whoever is
  isolated, as a paused session's end is. The range is picked over rows
  already read; a zero that moved with each filter would re-date the parse,
  and an export carries no filters to work it out from again.
- **One range, one clock.** From its zero to its end, the quiet stretches
  inside it included, as a session left running through them would have it.
  The file is not cut into fights for the player: where one begins and ends
  is the player's to say, with the handles. Its kills and deaths are ticks
  under the bars, at their death lines' times, to say it by.
- **A file with no party damage cannot be replayed**: nothing to measure, so
  it is refused, not opened empty. A range with no party row in
  it counts nothing and cannot be exported.
- **The file is read once.** The live file can be replayed too: what it held
  when it was read, up to its last whole line. Closing the tab and opening
  it again reads it again.
- **An export of a range is an ordinary parse**, made by `Tracker.Export`
  like any other: only the rows the range covers, the roster, and the range
  as a paused session.

## A range on the Timeline

A stretch of the session dragged across either section's Timeline (its
cumulative chart), and both sections counted over it alone (`ClockRange`,
`Tracker.Count`'s `range` and `healRange`, which Zerg gives the same range).

- **One range for Damage and Healing.** Picked on either Timeline, it stands
  on the other: damage, kills, deaths and delay, heals and support are all
  cut to it, so what the healers did is read over the same stretch as what
  the party dealt, and switching side keeps the stretch being looked at.
  Reset range, or a click outside it, on either Timeline lets it go for
  both. The bands' clocks read the same. Each View tab has its own, kept
  with its filters. Never saved. Compare has one of its own, which cuts
  both its runs (see "Compare").
- **Measured as a replay's range is**: its clock runs from the first row the
  session counts at or after its start to the last at or before its end
  (`ClockRange.Measure`), so the quiet either side of a drag is no time
  anyone fought and no rate is divided by it. A row at either end is in it.
  Every DPS and HPS is over that clock, which time does not
  move, so it stands still on the beat while the session runs on.
- **Asked over everyone.** The ends are of every row the session counts,
  whoever is isolated, as the session's zero is; skillchains as the switch
  has them, as the live zero has them. A healing range is measured by the
  party's damage rows too: a heal after its last is after its end, as a heal
  after a session's end is.
- **A range with no row in it counts nothing**, and its clock is 0.
- **Times stay on the session clock.** A row in a range keeps its time, so a
  time in the Battle Log or a drill-down is the time on the Timeline above.
  A kill is in a range when its killing blow is, a death when its time is,
  a delay sample when both its rounds are.
- **The Timeline zooms into it**, once it is let go: the range and a tenth
  of its length either side, cut at the session's ends (`Zoom.View`), so
  there is a margin to click to let it go, and the time axis is that
  stretch's. Its value axes are of what is drawn there (an amount still
  from zero, a ratio fitted), and a line's marker and name are where it
  leaves the view, with its value there. The lines are still the whole
  session's (running totals from its zero, its characters, not the
  range's), on a grid made finer for the view (`Zoom.Points`: the view gets
  as many points as a whole Timeline, a second apart at the finest, at
  most 6,000 over the session), so a short range is drawn as closely as a
  long session. While a drag is under way the view stands, so the clock
  under the pointer never moves; an edge dragged into the margin and let
  go zooms out to hold it. Both Timelines zoom to it. A floating Timeline
  zooms with the range, though it cannot pick one. A replay's range strip does not zoom:
  it is the whole file, to crop from.
- **It goes with its session.** A Start, a new event file or a replay's range
  moved makes another clock, and the range on the old one goes.
- **A kill pressed in the Battle Log picks its fight's span** as the
  range (`Fight.Span`), beside isolating the fight, so the Timeline zooms to
  it with the same margins: from the party's first damage to it inside the
  session (a miss or a hit for nothing before it is no start; with no
  damage at all, its first row) to its killing blow, the kill's time in the Battle Log and its
  mark on the Timeline, so the range's edge stands on the mark (a one-hit
  kill, whose first damage is its killing blow, runs to its death line, so it
  has a length); measured as any range is. It replaces a
  range already picked. While the range is still that span the Battle Log
  lists every kill of the session, not only the range's, so another can be
  pressed; that one's span replaces it, and the fight let go (pressed
  again, or Clear) takes its range with it. A range dragged since is the
  player's: it cuts the list as ever and stays when the fight goes. A kill
  no party row reached in the session has no span and picks no range.
  The range being both sections', the Healing section is read over that
  fight's span too (the fight isolates no heal: only its stretch).
- **Export is not cut by it**: a parse is the session's, or a replay's range.
  **Export range**, in the Timeline's heading, saves the range alone, cut as
  a replay's range is (`Tracker.ExportRange`): the parse starts at the first
  row the range is measured from and is paused at the last, with the
  session's pauses between, and holds everything in that stretch (heals,
  kills and deaths too) whatever is isolated, so it opens reading what the
  range read. A range is in the past, so it can be saved while the session
  still runs; a range with no row in it saves nothing.
- **Counted as it is dragged**, as a replay's range is: both sections are
  counted again at most every 250 ms while the drag goes on, and once more
  when it is let go. Esc, or the pointer taken away mid-drag, puts back the
  range there was before it.
- **Picking it again.** An edge of the range is dragged alone, the other
  where it was; the range is carried by its middle, as long as it was,
  never past either end of the Timeline (a range holding all of it starts
  a new one there instead). A click outside the range, not a drag, lets it go; Reset
  range does too. A replay's range strip is the same: a click outside its
  range gives the whole file back.

## Plotting a stat over the Timeline

Each section's Timeline plots up to three stats, each in a lane of its own,
one over the other on the one clock (`PlotStat`, `Plot`, `TimelinePlot`).
The Plot button in its heading picks them; installed, it is the running
total alone, as it always was.

- **Drawn from the rows the Timeline is drawn from**: counted, credited, on
  the session clock, whatever is isolated already cut, the range not (the
  Timeline stays whole). So every lane is cut by the filters as the running
  total is, and a range dragged on any lane is the Timelines' range.
- **One grid** (`TimeGrid`): bins of a whole second at least, no more than
  400 of them, from the session's zero; while the session runs, one more
  sample at the clock. Every line of every lane is on it, so one crosshair
  reads every lane at one instant. **A sample stands at its bin's end**,
  and holds what came up to that instant (a row on an end is that end's):
  a running total at a time is what had been dealt by then, never a hit
  still to come. Drawn at the bin's start, a line rose up to a step early,
  which a long session's step (30 s over three hours) makes plain once
  zoomed. **Zoomed into a range, every event in view is a sample of its
  own**, between the even ones, which are laid so one falls on the range's
  start: a step stands at the instant each hit or heal came, so an
  isolated fight's lines are all at zero up to its first hit. Past 4,000
  events in view (`TimeGrid.MostEvents`) the even samples alone are
  finer than a pixel there, and are kept. A stat is counted into each bin
  (a `Tally`: what is added up, what it is over, how many events) and made
  a line from the bins (`Plot.Line`).
- **Steps or lines** (`PlotStat.Steps`). Damage and healing land at an
  instant, not spread over the time between, so a figure that moves only
  when an event comes holds still and then jumps: a total or a count (the
  running totals, weaponskill, skillchain, burst and pet damage, MP spent,
  overcure, pet healing, kills), and a ratio or an average to date
  (accuracy, crit %, WS accuracy and average, HP/MP, average a cast,
  overcure %), is drawn as steps, level to each sample and up (or down)
  there. A line drawn straight from sample to sample made a hit look like
  a climb over the seconds before it. What runs with the clock is a line:
  a rate (DPS, HPS, casts a minute) is divided by the time gone, and
  anything over a trailing window moves as events leave it as well as when
  they come. Each one stays a dot.
- **Each stat is counted by the rule its column is**, so a line read to date
  ends on the table's figure (`PlotTests` checks it on a real parse):
  totals and rates add the rows as the running total does, a use that
  reached three targets adding what it dealt each; Accuracy, Crit %,
  Ranged accuracy, Ranged crit %, WS accuracy and WS average fold uses first
  (`Counting.Collapse`) and leave out a pet's rows, as the per-character
  table's split columns do; healing stats count a cast once per line
  however many it reached, its MP once a caster's or shared evenly among
  everyone it reached on a person's line, HP/MP over the heals that cost
  MP, as "MP Spent and HP/MP" says.
- **How each runs over time.** A total runs up from zero. A rate (DPS, HPS,
  casts a minute) and a ratio (accuracy, an average, HP/MP, overcure %) are
  read either to date or over a trailing window of 10, 30 or 60 seconds
  (one window for the whole chart, 30 s installed): a window shows how the
  fight is going now, which the to-date figure hides once a session is
  long. A window is never narrower than a bin. Each one (Weaponskills,
  Heals) is a dot per bin at the bin's average: a weaponskill is an event,
  not a run.
- **A rate to date is drawn from its zero at once**: at the zero itself
  there is no clock to divide by and no rate, and from the next sample on
  there is one, however high it reads. A fight is often over in a few
  seconds, and its opening, a weaponskill early on, is part of how it
  went, so the axis is let take that peak, and the line settles as the
  fight goes on. (It once waited ten seconds, which hid the whole of a
  short fight.)
- **With targets or a fight isolated, a rate to date runs from their first
  hit** (`Counting.FirstHit`, `Snapshot.RateZero`): the party's first
  damage at any of them, whoever dealt it and of whatever type (a miss
  that opens a pull is no start, as in a fight's kill time; their first
  row when nothing landed). One fight isolated is that monster's first
  hit, a name the first hit at the first monster of that name. Over the
  session's clock a fight late in it read as a slow climb, its damage
  over minutes it was not fought: no rate anybody dealt
  ("Isolating targets"). From the first hit the line is that fight's,
  high early and settling. Nothing is drawn before it. For a name the
  tables still give a dash: one fought in several pulls has no one clock,
  and this is a line read over time, not a figure. One fight's line ends
  near its table's DPS, over its kill time, short of the death line's
  second. A rate over a window keeps its window.
- **A ratio is drawn from its first event**, to date or over a window:
  Accuracy from the first swing, 100% or 0% as it may be, settling as
  swings come. A fight of a few seconds may not see eight swings a
  character, and a line that waited for them (as it once did: 8 swings for
  Accuracy and Crit %, 4 ranged, 2 WS accuracy, 3 Overcure %) showed
  nothing of it. With nothing to divide by, a window between pulls with no
  swing in it, the pen lifts: no swing is no accuracy, not 0%. A rate over
  a window with no rows in it is 0: nobody dealt damage.
- **Overcure and Overcure % are estimates** and say so: each cure is
  measured against the caster's base learned over the whole session
  ("Overcure"), so a live line can shift as a whole when a base is learned.
- **Kills are the party's**, whatever the lines are: one line, counted at
  each killing blow.
- **Whose lines.** Per character (per healer on the Healing Timeline), per
  person healed (Healing), or the party's one line, the sums of everyone's
  counts, so the party's accuracy is over everyone's swings, never an
  average of the lines. Group under 5% stands one line for the small
  characters in every lane, counted from their summed counts.
- **Each lane has its own value axis.** An amount or a rate runs from zero;
  a ratio is fitted to its spread, from a round gridline under its least
  to one over its most, the lowest labelled so the fit is never hidden.
  Lanes share the time axis, the crosshair and the range.
- **Lanes are never squeezed**: the first stands one and a half times as
  tall as the others, each at least 60 units; a lane the pane has no room
  for is put aside, and the button says how many ("2 lanes +1"). The
  hover card is a table, a column per lane, its rows in the order of the
  lane under the pointer; a lane with nothing at that instant prints a dash.
- **Saved per Timeline** (`settings.timelines`), lanes, lines and window. A
  floating Timeline plots the docked one's first two lanes until its own
  Plot glyph changes them (`settings.panelTimelines`); then they are its
  own, until "Follow the main window's Timeline". Compare's Timeline is
  unchanged.

## Two actions side by side

- **A pair is two sides, each a character and an action** (in Compare,
  of its run). The same action on both sides is what the tables already
  had; a pair lets the actions differ (Tachi: Shoha against Tachi: Jinpu)
  and the characters too (one SAM's Tachi: Fudo against another's). A is
  the baseline as everywhere: every change is B − A, every percentage that
  over A.
- **Two actions share one set of bins**, by the rule two runs' one action
  does (`Compare.Shared`): the least hit of either to the greatest, the
  finer of the two widths, a column a share of its own side's hits. The
  live drill-down and Compare go through the same code, so a pair binned
  in one is binned the same in the other.
- **The live drill-down's pair is of what the drill-down already counts**:
  each side is `Counting.Distribution` over the session's rows (a heal's,
  over its casts), the figures each side's own drill-down would print.
  Damage leads with Hits and Accuracy, as the single drill-down's figures
  end with accuracy; healing leads with Casts. Every hit in the list is
  measured against its own side's average.
- **A pair goes where its sides go.** It closes with its drill-down; a
  skillchain on either side goes when the chains are switched off (on A,
  the drill-down closes; on B, B goes); with targets or types isolated, a
  B never used on them goes and A stays. Kept per parse with the
  drill-down, never saved.
- **In Compare a pair the player made is a row of its own**, pinned atop
  Actions (or Heals), before every character's rows, and nothing is hidden
  for it: the same-name rows stay. Either side can be any character's
  action in its run ("Compare with…" on an action's row, or the
  drill-down's pickers). Its × clears it. Swap takes each pair with its
  runs (its sides change places). A new run on a side drops them with the
  opened rows.

## Compare

Two runs, A and B, measured by the one pipeline (`Compare.Measure`) and
set side by side (`CompareSheet`). Each is named by the file it came from
(a View tab's name, "Live session" for the live one; "Run A" / "Run B"
while empty) unless renamed, and a rename goes with its run: a new run in
the side is named by its own file again. Two runs of one name are told
apart by their letter, "(A)" and "(B)".

- **Nothing is shown until both sides hold a run** (`CompareViewModel.Ready`).
  B alone used to be shown with A's figures as dashes: half a comparison,
  which is a parse, and View shows parses. Until then the section is the
  Compare page: the two sides and the runs to fill them, the live session
  (once its clock has started), the open View tabs and the parses opened
  or exported lately, plus a drop or Browse for any other. Pressing a run
  fills the next empty side, B first for the live session (it is the run
  set against another), A first for anything else; a line's A or B puts
  it in that side. A run in a side is still offered to the other, so a
  run can be set against itself, one character against the party.
  Recent event files are not offered: a drop or Browse replays one.
- **Every change is against A's final, whole-run figures**: B − A, a
  percentage over A. A live run is measured again each second; its figures
  are its averages so far, against the other run's final ones.
- **Colour says which way, nothing else** (`Change.Of`). Better is green,
  worse red, by the column's good way (`CompareSheet.Better`): more is
  better, except Delay, kill time, Deaths and an action's misses, where
  less is. There is no
  test of noise: a run of two kills is coloured as one of two hundred, and
  the figures beside the change say how much there is behind it.
- **A change that prints as nothing is grey.** Which way it went is read
  off what is printed ("±0.0%"), so a colour never says better or worse
  over two figures that read the same.
- **Totals are coloured** (a party's damage, a character's): with the
  clock beside them, a bigger total is the run that did more.
- **Never coloured**: counts (hits, casts, kills, Support's casts, hits
  and misses), Length, Min, Max, Std dev, and every healing amount. A
  count's change is the run's length as much as its play; a Min or a Max
  is one hit; a tighter spread is steadier, not stronger; how much healing
  a party needed is the monsters', not the healers'. Their changes are
  printed, in grey. A miss is the exception among counts: more of them is
  worse, whatever the length.
- **How well the MP went is coloured**: HP/MP, more being better, and
  Overcure %, less being better (the band, Healing by character, Heals).
  MP Spent, Overcure and Base are amounts, and grey: Base is what a heal
  heals whole, the caster's gear, not how well it was cast.
- **Each run's overcure is its own** ("Overcure"): the bases are learned
  from that run's whole session, whoever is isolated. Grouped by job or
  matched by hand, each heal is still charged against its own caster's
  base (`Overcure.Renamed`): two White Mages of different Cure Potency are
  never measured against one base, and a job's Base is its characters'
  only where they share it. By spell and By target are the party's: a
  spell cast by several has no one base, so Base is a dash there.
- **One clock for the cumulative chart**: both runs from their own zero,
  each line ending where its run ends, with each run's kills on it. Gap
  is B − A on that clock, even about zero.
- **A range picked on it cuts both runs** (`CompareOptions.Range`,
  `Compare.Measure`'s `range`), dragged across either view, as a live
  section's Timeline is (see "A range on the Timeline"): the same stretch
  of that one clock in each run, from each run's first hit, measured as a
  live range is, over every row the run counts whoever is isolated or
  scoped, so each run's figures are over its own clock from the first row
  in it to the last. One range for Damage and Healing: the mode only
  changes which figures are shown, not the stretch they are of. Its
  kills, deaths, heals and delay go by the live range's rules; a kill's
  rate and healing in the Battle Log are its whole fight's, as its length
  is. The lines, kills and deaths on the chart are the whole runs', and
  both views (the running totals and Gap) zoom into the range as a
  section's Timeline does, the Gap's scale of the gap in view. The band's
  Length is then called Range. It goes when a side takes another run (the
  clock it was picked on is gone), not on a swap or a live side's
  recount. No Export range: a range of two runs is no one parse. Never
  saved.
- **Deltas are totals: who did more, and with what.** Each character's
  damage (or healing) in each run and the change, coloured by which way it
  went; under them each action's change in total, B's average with its
  change over A's, and B's uses with how many more or fewer. Totals, never
  rates: the question is how much more or less each did, and the band
  beside it has both runs' lengths. A split of a change into "more uses"
  and "bigger uses" was tried and read badly; the uses and the average
  beside the change say the same plainly.
- **An action of one run only counts as nothing in the other**, so a
  character's change is their actions' changes summed exactly, printed
  figures included (totals are whole numbers). A character in one run
  only, or on another job, has no actions under them: theirs are not one
  set of actions done more or less. Uses are a count and never coloured;
  in healing nothing is.
- **Pressing an action in Deltas opens the drill-down on it**, the same
  action of the same character in both runs, with the accent down its
  row; pressed again it closes. Deltas stays open beside it, so one action
  after another can be looked at, and the other panes stacked with the
  drill-down fold so the distribution has room; closing it unfolds them,
  unless the panes were rearranged meanwhile.
- **The Battle Log is a tally by kind of monster**: each run's kills of
  it, the party's rate on it (its kills' damage over their lengths) and
  the average kill time, with an "All monsters" line. A kind one run never
  killed reads 0 kills there, and dashes. Pressing a row isolates that kind
  as a target, in both runs; pressing it again lets it go.
- **Characters are matched by name.** One in one run only is listed with
  "A only" or "B only" and no change. "Match with…" pairs them with
  someone in the other run only (a renamed character), for the session.
  A job changed between the runs reads "DRK → SAM" after a dot, and is
  compared as a whole.
- **Each side's filters cut their side alone.** Character, Target and
  Type cut the damage; Caster, Target (the people healed) and Spell, on
  the command bar while Healing is shown, cut the healing (and Support, by
  caster), as the Damage and Healing sections' do. Isolating a character
  used to cut both runs' healing to what they cast, so a tank isolated to
  read their damage showed no healing at all: each half of the switch
  keeps its own set, and switching never loses one.
- **Everyone is listed while some are isolated**, as on the Parse tab: the
  Overview's boxes tick a character, a target, or one at the other
  (`OverviewTicks`), and the rows not counted stay listed, unticked. A
  character (or a job) opens to their targets, a caster to the people
  they healed, a person healed to their casters.
- **Heals are three deep, as the Healing section's tabs**: By spell, a
  caster over each heal over each person it reached; By caster, a caster
  over each person over each heal; By target, a person over each caster
  over each heal. A line's share is of the line over it. A caster's heal
  (a line By spell) opens the drill-down on everyone it reached; a heal of
  one caster on one person (a third line, in every tab) opens it on that
  person alone, in both runs, as the Healing section's: each cast, then
  what it healed them. A pair set from such a drill-down is not pinned
  atop Heals, as no line of the table is cut to one person.
- **Support is compared by how often it took.** Buffs (and enfeebles, its
  other tab) caster by action by person reached: casts, hits and misses
  are counts, grey; Hit % is coloured, more being better. It is a pane
  of the Healing mode only: in the Damage mode it is not there, and the
  pane beside it has its room. Compare has no By target or By damage type
  table of its own: the Overview's By target tab lists the targets, and
  the command bar's Type isolates a type.
- **The drill-down's table of figures** is the live drill-down's of two
  actions side by side (`CompareSheet.Sides`): Hits, Accuracy, Min,
  Median, Average, 90th pct, Max, Std dev, Crit rate. Its chart's
  columns are cut by the Parse tab's rule for damage or healing
  ("Distribution columns"). Nothing of a heal is coloured there either.
- **The Timeline plots any stat in lanes**, as the Parse tab's does ("Plotting
  a stat over the Timeline"): the same stats, up to three lanes, each with
  A's line and B's, the party's (a character is plotted by isolating
  them). Each stat is counted by the Plot's rules over the rows the chart
  is drawn from, every sample of everything up to it on the run's clock
  from its first hit, as the running total is, so a lane read to date
  ends on its run's figure (`Compare.Lane`). A lane steps or is a line as
  the Parse tab's does, and zoomed, every hit of either run in view is a
  sample of its own. The Gap view is a chart per lane, B − A, which steps
  with its lane. What is plotted is saved apart from the Parse tab's.
- **No low-accuracy mark and no hit list in Compare.** Red already means
  worse than A, and two runs' hits side by side don't line up.
- **Run names are the session's.** Renamed in place on the side's chip or
  the Compare page's slot (✎ or F2), used everywhere a run is named, never
  saved.

## Distribution columns

How a drill-down's histogram, a pair's and Compare's are cut into columns
(`Cut.Of`, `Binning`). The drill-down's heading has a Columns button for
it, in its pop-out too. What is counted never changes, only the columns.

- **Damage and healing each have their own**, saved (`damageColumns`,
  `healingColumns`): a heal's casts and a melee Attack's hits are shaped
  nothing alike. Compare's drill-down follows the one for its side.
- **Wide is the first rule**: Freedman–Diaconis (2·IQR / n^⅓) alone, the
  range from the least hit to the greatest cut into that many equal
  widths, 6 to 28. A fixed count either flattens a tight weaponskill or
  shatters a wide one.
- **Freedman–Diaconis assumes one hump.** A melee Attack has several
  (normal hits, crits, pDIF bands): its quartiles span the gap between two
  humps and the width comes out wide. Derezz's Attack in `MNK.zerg`, 467
  hits from 3 to 226, got 12 columns of 18.6, the first holding 38% of the
  hits, everything from 3 to 21 including 47 hits of exactly 16. So Even
  and Fine take at least √n columns, or FD's count where that is more.
  Fine also takes a column for every ten hits, to 45, so narrow peaks
  stand out, at the cost of thin columns in a narrow pane.
- **Damage is whole, so Even and Fine columns are whole.** A width of 4.7
  holds 4 values and 5 in turn, and a column holding one more value is
  taller for it: a sawtooth of up to 25%. Their width is raised to a whole
  number (1 at least) and the first edge is the least hit, floored, so
  every column holds as many values; asked for more columns than there
  are values, there is a column a value. Raising the width can leave
  fewer columns than asked for, and the last column is a whole width, so
  the axis can end past the greatest hit.
- **A whole column reads its values**: one holding 14 to 24 reads "14 – 24"
  in its hover, one of a single value just that value. A Wide column reads
  its edges.
- **Even is the default** for both. Wide is kept for whoever prefers the
  old look.

## Colours and names

- **A character is drawn in their job's colour.** The palette is the one
  players already read in game. It is not colourblind-separable (four jobs are
  reds), which is acceptable only because a colour never appears without the
  name and job beside it as text.
- **Two characters on one job are shaded** (`Shades.Step`), ordered by colour
  slot so a shade is stable all session.
- **A table's row is shaded to its share, the same way in every table.**
  The shade's length is the row's damage (or healing) out of the largest
  among the rows at its own level: the characters of a table, the
  targets under one character, the actions under one heading, the
  kills of the Battle Log. The longest is the row's whole width, so the
  differences between rows are as large as they can be drawn; the Share
  figure beside it is the share of the whole. A row that is a character
  (a caster, a person healed, a character under a target) is shaded in
  their colour; any other (a target, an action, a heal, a fight, a damage
  type) in a neutral slate no job is. Two switches on the Settings page
  turn the two kinds off separately; off, a small bar beside the share
  stands for the shade. The colour is the row's subject, not its parent:
  the targets under a character are slate, the people under a healer are
  in their own colours. The Battle Log is shaded by damage too, not by
  kill time: every table answers "how much", and the kill time is a
  column beside it. Why one rule: a colour that meant "this character"
  in one pane and "under this character" in the next could not be read
  at a glance.
- **A shade is as strong as leaves its figures legible** (`RowShade`):
  the quieter ink at 4.5 to one (5.5 on the light theme), capped at 30%
  (22%). The slate takes the cap. In Compare a row also carries the red
  and green of its changes, so its shade, a character's colour or the
  slate, is held to those as well (`RowShade.Changes`: 4.5 to one, never
  over 26%), and comes out fainter than the same colour elsewhere. Run
  B's colour is no longer a band behind Compare's rows: B is the run
  every shade is B's figure of, A's is the tick.
- **A live pair's sides are in characters' colours, Compare's in the
  runs'.** In a live drill-down A is its character's colour and B the
  other character's, unless the two are too close to tell apart (one
  character against themself, or two near colours: under 48 apart in RGB),
  when B is A's next shade that is far enough (`Shades.Beside`). White has
  no lighter shade on the dark page, so a WHM's B is the darker one. The
  tag's letter says which side each is, so the colour is never the only
  mark. In Compare the sides are runs and keep the runs' colours.
- **No job on record, or a job with no colour, falls to the 18 slots**
  (`Cast`). The file's owner is pinned to slot 0 before anyone else is
  slotted; otherwise their hue depends on who swung first. Monsters get no
  slot.
- **Hide names is display only.** Every key stays the real name. If a total
  moves when it is switched, something has started keying on a drawn name.
  Aliases are ordered by slot (`SAM/WAR`, `SAM/WAR 2`), the owner keeps their
  name, a pet keeps its own, and the Job column is dropped, not blanked.

## Known gaps

- Reaction attempts that dealt nothing are not recorded, so a Counter or
  Retaliation row always reads 100% accuracy.
- Monster TP moves and pet abilities are named `#<id>`.
- A few job abilities share an id with a weaponskill (Jump among them). The
  addon writes them as `kind:"ability"` under their own names.
- Absorbed and "no effect" outcomes are misses, except in Accuracy, where a
  swing into shadows is a hit.
- Nothing reports double, triple or quad attack rates.
- MP drain and TP are not read, except as an enfeeble's (Aspir, Absorb-TP)
  took-or-not. Every row carries its `msg`, so adding them is a change to
  the addon's tables, not to the format.
