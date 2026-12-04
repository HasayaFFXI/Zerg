# Zerg — changelog

What each version of Zerg was, newest first. The number is in
`Directory.Build.props`; `CLAUDE.md`, "Versions", says when it moves and how
a version is cut. Work that has no version yet goes under "Unreleased" and
takes its number when the version is cut.

## Unreleased

- A character whose job was never reported is called "Anon" while names are hidden ("Anon 2" for a second), and in Compare's By Job, instead of "Unknown job".
- Figures that were cut short are written whole. A drill-down's hit list gives "vs avg" room for +12,345 (it cut +1,359 to "+1,3…"). In a narrow pane the Actions table keeps Hits wide enough for 1,234, Damage for 437,959 and Acc for 100.0% (they read "1,…", "437,9…" and "100.…"), taking the room from the action's name. In Compare's drill-down each run's name is as wide as the longer of the two (up to 160 units), with both ends' pickers in line after it, instead of cut at 96 units ("DynaWindySAM_…"); its figures table heads A's and B's columns with the runs' A and B tags, each run's name on hover, as the Parse tab's two actions are headed. Compare's drill-down stands its six figures in two rows of three where one row has no room for them, and three rows of two in the narrowest pane, as the Parse tab's drill-down does, instead of cutting the last ("±0.0 p"). Compare's Actions table, in a narrow pane, keeps Hits wide enough for 1,234, Damage for 437,959, Acc for 100.0% and Avg, Min and Max for 12,345, each with its change beside it (they read "1…", "149,7…"); its Heals table likewise Casts 123, Healing 437,959 and Max 1,234.
- A plotted rate to date (DPS on the Damage Timeline) runs from the first hit at what is isolated instead of from the session's start: one fight isolated in the Battle Log from that monster's first hit, a target picked by name from the first hit at the first monster of that name. Divided by the whole session clock, a fight late in a session read as a slow climb; it now reads as that fight's rate, high early and settling. Nothing is drawn before that hit. A rate over a window is unchanged.
- A plotted rate to date (DPS, HPS, casts a minute) is drawn from its start instead of ten seconds after, isolated or not, so a fight's opening shows however high it reads.
- A plotted ratio (Accuracy, Crit %, WS accuracy, Overcure % and the rest) is drawn from its first swing or cast, to date or over a window, instead of waiting for 8 swings (4 ranged, 2 weaponskills, 3 cures). A window with nothing in it still draws nothing.
- One fight isolated from the Battle Log has a DPS again: Party DPS, each character's DPS and the Party line are its damage over its kill time, so the Party line reads the Battle Log's figure for that fight, and the band's note says "over its kill time". Under a range dragged by hand it is over the range. A target isolated by name still has none: several pulls have no one clock.
- The Timeline's lines no longer rise before the damage was dealt. Each point stood at the start of the step it counted, holding everything up to the step's end, so a line rose up to a step early: a few seconds zoomed into a fight, half a minute over a whole three-hour session. A point now stands at the end of its step and reads what had been dealt by that instant.
- Damage and healing are drawn as steps on the Timeline: a line holds level and jumps where a hit or a heal lands, instead of sloping up over the seconds before it. So do the other totals and counts (weaponskill, skillchain, burst and pet damage, MP spent, overcure, pet healing, kills) and ratios to date (accuracy, crit %, WS accuracy and average, HP/MP, average a cast, overcure %). Rates (DPS, HPS, casts a minute) and anything over a trailing window stay lines, since they move with the clock. Zoomed into a range (a kill pressed in the Battle Log, or a drag), every hit and heal in view is a step at its own time, so with a fight isolated every line is at 0 up to its first hit. Compare's Timeline and Gap view step the same way.
- The Battle Log no longer makes its death rows again on every count. Each was made without the key it is found by, so on every count every death line was made anew and every kill after it moved, which in a long session kept the window busy for most of every second (a 3½-hour one: about a million row moves where 433 rows were needed). Dragging a replay's range no longer makes its rows again either: rows that went are taken out before any are moved, a death is known by its line in the file rather than by its time (which the range moves), and only the rows in view are made. A step of the drag on a long replay took about a quarter of a second, and now takes under a twentieth.
- The Timeline no longer draws every line again at each step of its live edge. The lines are drawn once a count and their layer stretched along the time axis as it runs; only each line's last stretch is drawn at each step, and the lines are drawn again once the stretch passes a hundredth. It looks the same. A step costs the window about a fifth of the time it did in 2.0.0 with three lanes of eighteen characters. The whole beat of a 3½-hour session, the Timeline on screen, went from 1.7 ms to 0.5 ms in the window and from 4.0 ms to 0.8 ms in the process, against the first form of this change.
- A Timeline is made only while it can be seen: its section on screen, or its panel out. Its ratio lanes (Acc, Crit and the like) no longer copy each row to fold them. On the 3½-hour session the Timeline's part of a count went from 3.3 ms and 4 MB to 1.2 ms and 0.7 MB.
- A count late in a long session takes about half the time it did and allocates under a third as much (the 3½-hour session: 7.6 ms and 3.6 MB a count before, 3.5 ms and 1.1 MB now). The healing, support and enfeeble figures are kept between counts until a heal or a support row comes in or a switch changes. Kills are counted again only for a death line, or while someone who died has not yet acted again. Delay reads only the lines that are new. Every figure is the same as before, checked count by count over that session.

## 2.0.0 — 2026-12-02

- Compare catches up with the Parse tab:
  - The Overview has a tick box on every row, with the Parse tab's rules: tick a character, a target, or one character at one target, and both runs are cut to it. Everyone stays listed while some are ticked. By target and By job tick too, and a character (or a job) opens to their targets, compared A against B. As on the Parse tab, pressing a line under an open heading ticks its box.
  - Clear stands in the Overview's and Battle Log's headings while anything is isolated, and the heading names what is ("Isolated: Hasaya at Kirin").
  - The Healing Overview has By caster and By target tabs (saved, `compareHealOverviewBy`): a caster opens to the people they healed, a person healed to their casters, and both tick.
  - Healing has its own filters on the command bar, Caster, Target and Spell, which cut the healing alone, as the Damage filters now cut the damage alone. Isolating a character no longer cuts the healing to what they cast.
  - Actions gains Miss (more is red), Min, and a Min · avg · max mark: B's least to greatest hit as a line, its average as a dot and A's as a tick, every row on one scale. Heals gains Min, and Healing by character Pet Healing.
  - Heals is three deep, as the Healing section's tabs: By spell, a caster over each heal over each person it reached; By caster, a caster over each person over each heal; By target, a person over each caster over each heal. A heal of one caster on one person drills down on that person alone ("Cure V on Darthvader"), as in the Healing section.
  - While Healing is shown, a Support pane stands under the Battle Log (in the Damage mode it is not there, and the pane beside it has its room): Buffs and Enfeebles, caster by action by person reached, with Casts, Hit and Miss (grey) and Hit % (coloured).
  - The drill-down has the Parse tab's Distribution columns picker (Wide, Even, Fine) and the table of figures of two actions side by side: Hits, Accuracy, Min, Median, Average, 90th pct, Max, Std dev and Crit rate, beside the chart where there is room.
  - The Timeline has a Plot button: the Parse tab's stats, up to three lanes, each with A's line and B's. The Gap view draws a chart per lane, B − A. What it plots is saved apart from the Parse tab's (`timelines`' `cline` and `chline`).

- Compare names each run by the file it came from ("Hasaya_2026.11.18", a View tab's name, "Live session") instead of "Previous Run" and "This Run": in the runs band, the charts' legends, column headings and hover cards. A run can still be renamed (✎ or F2); its file then shows beside the name, and a new run put in that side is named by its own file again. A name cleared, or set back to the file's, follows the file. Two runs whose files share a name are told apart by "(A)" and "(B)".
- The Damage and Healing Timelines share one range: a stretch dragged on either is the range on both, so switching side keeps the stretch being looked at, and Reset range (or a click outside it) on either lets it go for both. Healing is read over a kill's span when one is pressed in the Battle Log. The two bands' clocks read the same.
- A character's job is the one they held when the session's clock started, not the last job line in the file. A job changed after Pause (or after a replay's range) showed as the job for the whole parse, and so did a sub job changed during the fight. A parse exported now keeps its job lines with their times; one exported before keeps the job it was saved with, so re-export it from Replay to correct it.
- A range picked on a Timeline reads each character's job at its start: the Job column, the job beside a name, the colours (the Timeline's lines included) and the names that stand in for hidden names follow it, and go back to the session's when the range is let go. A character who changed job, main or sub, during the range (or during the session, with no range) has a * after their job, and the Job cell's tooltip lists each job changed to and when, on the session clock.
- Every table shades its rows one way: to the row's damage or healing out of the largest row at its level, in the character's job colour when the row is a character and in a neutral slate when it is not (a target, an action, a heal, a fight, a damage type). The targets under a character in the Overview are slate, not the character's colour; By target's target headings are shaded; in the Healing Overview the people healed are in their own colours, under a caster or as a heading; in the Heals pane a person's line is in their colour and a heal's in slate; the Battle Log is shaded by the damage dealt each kill, not its kill time. The slate is as strong as a job's shade (30% dark, 22% light), where the old grey was 10%.
- Compare shades its rows as the other tables do: a character in their job colour, anything else in slate, instead of run B's band on every row; the Actions headings and By target's headings are shaded too. A Compare row's shade is held a little fainter, so the red and green of its changes stay legible on it. An action used only in run A no longer sets the scale of B's shades. Run colours no longer have a band, so the Settings page's run preview and colour picker no longer give its strength.
- Settings: "Shade actions and heals" is now "Shade targets, actions and heals", switches every slate shade (Filters, the Battle Log and Compare's included), and is on as installed. It is a new key (`shadeNeutral`; `shadeActions` is no longer read), so it starts on for everyone. "Shade characters in their colour" switches every job-colour shade, Compare's included.

- Kill time runs from the party's first damage to the monster, not its first action at it: misses and hits for nothing before the first damage are no longer counted, so a pull opened by a string of misses no longer reads as a slow kill. Kill DPS, the average kill time and Compare's kill times follow.
- Pressing a kill in the Battle Log zooms the Damage Timeline to that fight: its span, from the party's first damage to the monster to the killing blow (where its kill mark stands), becomes the range (with the usual tenth of its length either side in view), as well as isolating the fight. The Battle Log goes on listing every kill while that range stands, so another can be pressed; pressing the kill again, or Clear, lets the fight and its range go. A range dragged by hand afterwards stays when the fight is let go.
- The filter menus (Target, Type and Character; on Healing, Caster, Target and Spell) list largest first, by damage or by healing, instead of alphabetically; Compare's by run B. A menu is ranked as it opens and keeps that order while it is open, so nothing moves under the pointer while a session counts; a target first hit meanwhile is added at the end.
- The command bar's Damage | Healing pair (Parse, a View tab, Compare) is a main choice and looks it: as tall as Start and Pause, its words the body's size, each half as wide as the other, so picking a side moves nothing after it, and a rule stands between it and the filters. The panes' own switches keep their smaller size. The side picked is tinted in its colour, Damage coral and Healing sky blue.
- Every coloured button is drawn one way: a wash of its colour, an edge of it, and its word in it, a little stronger under the pointer. Start (green, red to confirm a restart; greyed out while it waits for the first hit, when pressing it again did nothing), Resume while the clock is paused (green, as Start is), Cancel while Start waits or a restart is asked about (red, as Confirm is), Reset range, Open… and Export range… (amber) were solid fills or a fainter wash; now they match each other and the Damage | Healing pair, in both themes and on a floating panel's bar.
- A range picked on a Timeline is zoomed into once the drag is let go: the chart shows the range and a tenth of its length either side (cut at the session's ends), so a click in that margin still lets the range go. The value axes fit what is in view, a line's marker and name are where it leaves the view, and the lines are drawn on a finer grid for it, down to a second, so a short stretch of a long session reads as closely as a short session does. The view stays put while a range is being dragged. Compare's running totals and Gap view zoom into Compare's range the same way, and a floating Timeline zooms with the range. A replay's range strip does not zoom.
- The Timelines plot more than the running total. A Plot button in each Timeline's heading picks up to three stats, each drawn in a lane of its own, one over the other, on the one clock: on Damage, the running total, weaponskill, skillchain, magic burst and pet damage, DPS, Accuracy, Crit %, ranged accuracy and crit, WS accuracy, WS average, each weaponskill as a dot, and the party's kills; on Healing, the running total, MP spent, overcure (estimate), pet healing, HPS, casts a minute, average a cast, HP/MP, Overcure % (estimate) and each heal as a dot. Rates and ratios read to date or over the last 10, 30 or 60 seconds; lines are per character (per healer, or per person healed) or the party's one line. Each lane has its own axis (ratios fitted to their spread) and its name over it; they share the crosshair, the range and the deaths and kills. The hover card becomes a table with a column a lane. A lane the pane is too short for is put aside until it is taller, and the button says so. Group under 5% has moved into the Plot menu. A floating Timeline has a Plot glyph of its own on its bar (two lanes at most), following the main window's until changed. Each Timeline's choice is saved (`timelines`, `panelTimelines`).
- The section tabs read Parse, View, Compare, Replay. Parse is the session, its damage or its healing, switched by a Damage | Healing pair at the front of the command bar's section group, as in a View tab; it opens on the side it showed last. Replay is a page of its own: the newest event files in the folder, a press on one replaying it in a tab beside the View tabs (a file that will not replay brings the page back with the reason), and a place to drop or browse for any other. The command bar's Replay menu and the View page's Replay… button are gone; the View page asks for parses, though an event file dropped there is still replayed.
- A View tab's command bar no longer has Open another… and Close: another parse is opened from the View tab, and a parse is closed by its tab's ×.
- The View page (before a parse is picked) and the Replay page fill the window under the command bar: one column centred across it, a little above halfway down, with a mark, a title and a line saying what the page is for. The View page's drop zone is the column's width; the Replay page lists its files in a card, a play mark on the line under the pointer, with the drop zone one line under it. A file can be dropped anywhere on either page, and a window too short for the column scrolls.
- The View page lists the parses opened or exported lately, as the Replay page lists event files: a card of up to 8, last opened first, with each one's Character (whose parse), Parse (its name, "· open" after it while it is open in a tab), Time, Length and Size; a press opens it, or picks its tab. A line's menu (Remove from list) or Delete takes it off the list without touching the file. A parse moved or deleted is not listed, but comes back if it does; one kept only in OneDrive's cloud is listed by name and size, without being downloaded. Both pages draw their lists alike, with a Character column first and times to the second ("Nov 18, 21:35:04 – 22:37:15"), under a drop strip with Browse… (the View page's big drop box and its amber Open… are gone), and the page's column is wider for it. The Replay page no longer lists event files with nothing to replay (a login with no fight, or a file from an addon before 2.0.0), except the one being followed, and its times start at the first fight rather than at login. Compare's picker offers the same recent parses (its first 5); the list is a new settings key, `recentParses` (12 kept), which takes in `compareRecent` once.
- Compare opens on a page of its own until both runs are chosen, as the View and Replay pages do: "Compare two runs", the two sides (A, the run compared against, and B, with Swap between them), and a card of runs to fill them: the live session once its clock has started, the parses open in View tabs ("· open", "· replay") and the parses opened or exported lately, each with its Character, Run, Time and Length. Pressing a run fills the next empty side (the live session goes into B first, anything else into A first); a line's A or B button puts it in that side, and a run already in a side shows its letter. A parse or event file dropped anywhere on the page, or found with Browse…, goes into the next empty side, or into a side when dropped on it. A side holding a run shows whose it is, its name and its length (LIVE while it is the live session), with × to clear it and a pencil (or F2) to rename it. B alone no longer shows figures against an empty A, and the command bar's Compare controls appear once both runs are set. A side's picker in the runs band lists the same runs in short lines with Open a parse…, Replay an event file…, Clear and Whole party / One character; its Run name field is gone (rename on the chip with the pencil or F2), and it opens with the keyboard on its first run.
- The section tabs read Damage, Healing, View, Compare, and View is always there: its tab is the View page, where a parse is opened, dropped or replayed, with the parses already open in their own tabs beside the four as before. Picking a parse's tab lights it and leaves View unlit; closing the last one goes back to the View page. Import is gone from the command bar; Replay stays.
- Compare's Timeline picks a range as the Damage and Healing Timelines do: drag across it (or the Gap view) and both runs are compared over that stretch alone, from each run's own first hit, each over its own clock (the band's Length reads Range). One range for Damage and Healing alike; an edge drags alone, the middle carries it, and Reset range or a click outside it gives the whole runs back. The lines stay whole. Taking another run into a side lets the range go.
- Empty panes all say the same way what is missing and what will appear (Overview, Actions, Heals, Filters, Support, Battle Log, Compare's "Choose two runs"). The Drill-down's × puts the action away and leaves the pane open on its empty block; only its fold mark folds it.
- Unfolding a pane gives it no more height than it needs, so Filters no longer squeezes the Overview. Character counts read the same everywhere ("8 dealt damage", "3 healed", "7 characters (A 5)").
- A character's Actions and Heals heading fills its Acc, Avg, Min and Max (or Casts and Avg) instead of blank cells; every table row is 24 units but the Battle Log's.
- Compare's runs are teal (A) and violet (B) as installed; colours already set are kept. The band shows each change beside its figure, and "A" before A's figure.
- One type ramp (six sizes) and one way to draw icons; monospace only for paths, keycaps and the status line.
- Settings: every row has a "Default ..." line with Reset once changed, every picture is captioned Preview, and the title and Done stay in view.
- Wide tables keep their columns together on the left (a share grows to 1.6 times its drawn width at most); band sparklines wait until they have two points; a long Top DPS or Top healer name steps down in size before it is cut; a low-accuracy cell's tooltip says why it is marked.
- The Healing section filters as the Damage section does. Healing by
  character is now its Overview, with By caster and By target tabs: each
  caster with the targets they healed under them, or each target with
  their casters under them. A row is pressed to show what is under it,
  and a box ticked to isolate a caster, a target, or one caster at one
  target ("Isolated: Sylviane at Hasaya"), with one Clear for both. The
  command bar has Caster, Target and Spell menus in the Healing section,
  each listing what the other two leave. Isolating a target counts only
  the heals on them, each cast charged their part of its MP; HPS stays a
  rate. The band's total says what it is of ("Cure IV healing by Sylviane
  to Hasaya"), and a floating panel's bar says it too. The tab is saved in
  settings.json's `healOverviewBy`.
- Every floating panel with a table has its own columns: a Columns button
  on its bar (with the pointer over the panel, beside the opacity slider)
  shows and hides them, and a heading is dragged to move one, as in the
  main window. A panel's columns are its own and change nothing in the main
  window; until one is changed there, a panel stands as the main window's
  table does and follows it, and its menu's last line, Same as the main
  window, puts it back to that. The Overview's and Healing by character's
  strips can now show any of their table's columns (DPS and HPS among them,
  written once a second), starting with the ones they had; in a panel too
  narrow for the columns shown, those at the end of the row go until the
  rest fit, so the order says what stays. A drill-down's list of hits (Action, the amount,
  its mark, vs avg) and Live compare (rate, change) have columns to choose
  while they float, and stand as before in the main window. Saved in
  settings.json's `panelColumns`.
- Overcure: what the cures would have healed past what their targets were
  missing. Overcure and Overcure % in Healing by character (its Party line
  too) and in the Heals table under all three tabs, where a Base column
  says what each heal is measured against (its pointer names a second base
  when the caster had one). Heal lines never carry the target's missing HP,
  so it is estimated: each caster's full amount for a spell is the amount
  their casts keep landing on, and a cast that healed less was cut short
  and is charged the rest. An amount that a day or weather allows, or one
  doubled by Divine Seal, healed whole; the game day is not worked out from
  the clock, as a server may keep its own. A heal with no amount that
  recurs (cast once) is a dash. Worked out from the heal lines the addon
  already writes, so older event files and saved parses have it too.
  Overcure % is in Healing by character's floating panel too, after
  HP/MP.
- Compare's healing: MP Spent, HP/MP, Overcure and Overcure % in Healing by
  character (its Party line too) and in Heals under all three tabs, with
  Base there as well, and Overcure % in the band. HP/MP is coloured more
  being better and Overcure % less; the rest are grey, as healing amounts
  are. By spell and By target now carry every Heals column, not only the
  total. Each run's bases are its own; grouped by job, each character is
  still charged against their own base.
- MP Spent and HP/MP: how much HP a healer's MP bought, so a healer sees
  where MP went to waste. Two columns in Healing by character (its Party
  line too), in the Heals table under all three tabs, and in Healing by
  character's floating panel. A cast costs its list MP (Cure IV 88, Curaga II 120,
  Blue Magic's cures, a Blood Pact's MP charged to its summoner), once
  however many it reached; HP/MP is what those casts healed over that MP,
  and a cure on someone at full health heals nothing and still costs its
  MP. On a person a cast's MP is shared evenly among everyone it reached.
  Heals that cost the player no MP (Chakra, waltzes, a wyvern's breath, an
  automaton's Cure, paid from its own MP) are a dash and left out of both. Worked out from the heal lines the addon already
  writes, so older event files and saved parses have them too.
- Distributions: a drill-down's chart, a pair's and Compare's are no longer
  chunky. A melee Attack has several humps (hits, crits, pDIF bands), and
  the rule that set the number of columns assumed one, so a whole cluster
  of hits could land in one or two wide columns: Derezz's Attack in a
  55-minute parse put 38% of its hits in its first column. The new Even
  rule takes more columns (at least √n), each the same whole number of
  values wide from a whole edge, so no column is taller for holding one
  value more, and a column's hover reads the values it holds ("14 – 24").
  A Columns button in the drill-down's heading (and its pop-out) picks
  Even (the default), Wide (the old rule) or Fine (a column for every ten
  hits, up to 45). Damage and Healing each remember their own, and
  Compare's drill-down follows them.
- The drill-down pops out into a floating panel of its own, in the Damage
  and Healing sections both ("Drill-down", "Heal drill-down"). The bar names
  the action; a strip under it says whose it is and how much, with Compare
  with…, Swap and Close. A menu opened from a panel is solid near-black,
  not a pale film over the game. With nothing picked the panel stays where it is and
  says what to pick. While it is out the main window shows a stand-in, and
  a floating Actions or Heals panel no longer opens it under the row.
- The cumulative charts are now the Timeline, in the Damage and Healing
  sections both. Drag across one to pick a stretch of the session, and
  that section counts it alone: its band (the clock reads "Range", its
  length, with the stretch under it), the Overview, Actions, Filters, the
  Battle Log, the drill-down, Healing by character, Heals and Support. Its
  clock runs from the first hit in it to the last, as a replay's range
  does. The lines stay whole with the range lit over them; another drag
  picks another, and Reset range in the Timeline's heading counts the
  whole session again. Each section has its own range, and each View tab its
  own; a new session drops them. The floating panels are "Timeline" and
  "Healing timeline".
- Replay's range strip is drawn as the Timeline draws a range: dimmed
  outside, a faint amber light inside between two amber rules, no grips
  (the pointer turns to a resize arrow at a handle). The party's damage
  over the file is a smoothed area under a line instead of thin bars.
- The Timeline's range is easier to change: drag an edge of it to move
  that edge alone, drag it by its middle to carry it along as long as it
  is, or click outside it to let it go. The band and the
  tables follow the range while it is dragged, as a replay's do; Esc
  mid-drag puts the old range back. Its heading's All is
  now Reset range, outlined in amber while a range is picked, and beside
  it Export range saves the range alone as a `.zerg` parse, as a replay's
  range is saved: from its first hit to its last, heals, kills and deaths
  included. It can be saved while the session still runs. A click outside
  a replay's range gives the whole file back too.
- A press inside a replay's range while it held the whole file (as it
  does when the file opens) stopped Zerg with an error; it now starts a
  new range there.
- Compare is redesigned. The runs are named "Previous Run" (A) and "This
  Run" (B) everywhere, renamed in place (the name field, ✎ or F2) for the
  session; each run's chip opens its picker (a file, a View tab, a replay,
  the live session, the whole party or one character), and ⇄ Swap (or
  Ctrl+Shift+S) changes them over. Under the band of eight figures, seven
  panes, arranged as the other sections' are: the Overview (By character,
  By target, By job, every column of the Damage section's), Actions,
  Deltas (each character's total damage in each run and the change, opening
  to each action's change, average and uses; an action pressed opens the
  drill-down on it beside Deltas), the cumulative chart (both
  lines with each run's kills, or the gap between them), the Battle Log
  (kills, rate and kill time by kind of monster, a row pressed to isolate
  it) and the drill-down (any action of either run against any other,
  picked per side). By target and By damage type are no longer panes of
  their own: the Overview's By target tab lists the targets, and the
  command bar's Type isolates a type. Every
  compared cell is B's figure with its change on one line, A's under it
  when the Columns menu says so, and a change is coloured only by which
  way it went: no noise markers, grey when it prints as nothing, never on
  counts, Length, Max or healing amounts. Character and target filters
  and Include Skillchains are in the command bar for both runs at once.
  A live run floats as the Live compare panel while it is live, its rates
  the mode's: each character's DPS, or each healer's HPS. Healing
  is compared in the same panes; Support is not compared.
- The mouse wheel scrolls a wide table under the pointer (the Overview,
  Actions, Healing by character, Heals, Compare's tables). The sideways
  scroller round the table took the wheel and handed it to the page, so
  the rows never moved under the wheel, only by their scroll bar.
- Zerg says when the event file on screen was written by a VibeXI addon
  older than the one it expects (2.0.0): "VibeXI addon version is behind
  expected version: 2.0.0, data may be inaccurate or missing", in an amber
  strip under the command bar and again on the status line, for as long as
  that file is on screen. The version is the one the file's first line
  states; a file that states none counts as older, a newer addon does not.
  The followed file and a replay's tab are checked; a saved parse is not.
- The Overview's rows fold instead of isolating. By character, pressing a
  character's row shows the targets they dealt damage to under it, each
  with their figures at it and its share of their damage; By target,
  pressing a target's row shows its characters, as its arrow did. Every
  row has a tick box, which isolates: a heading's box a character (or a
  target) as a press on the row used to, a box under one that character
  at that target. A heading's box is half filled while only some of
  what is under it counts. The boxes set the Character and Target
  filters, so their menus and the Filters pane show the same; the
  pane's note says what is isolated, and its Clear lets both go.
- The command bar's filters come first: Character, Target and Type, then a
  rule, then Include Skillchains, Hide names and Click-through. A narrow
  window wraps the two groups apart.
- A table's columns can be dragged to another place by their headings, in
  the Overview, Actions, the Filters pane's two tabs, the Battle Log,
  Healing by character, Heals and Support. A grouped column (Ranged,
  Weaponskill, Skillchain, Pet) carries its whole group, as dragging the
  group's name does; the first column stays first. A press without a drag
  still sorts. Each of those panes has a Columns menu listing every column
  in the order they stand, a group's columns under its name, which shows
  or hides them all (a dash while only some are shown), and Restore
  default columns. Each table's order and hidden columns are saved
  (settings.json `columns`); the Overview's hidden groups from before are
  kept. A floating panel shows the same order, and is not dragged.
- A paused session is called paused everywhere, as the button that paused
  it is: the band's tag says PAUSED (it said HELD), the clock's note
  "started 21:07:45 · paused" and the total's "paused — not counting". A
  saved parse no longer says "held" under its clock.
- An empty pane says what it lacks, not what the session is doing:
  Support reads "No buffs before the pause" (or "No enfeebles yet"), not
  "Paused — nothing is being counted" over a session that counted plenty.
- A tooltip no longer stays on screen after its section is left. One shown
  under a pointer that never moved (a section changed by a key, the page
  swapped) stood topmost over whatever came next, the game included.
- Compare: the Rename button shows its icon (it showed an empty box), and
  Swap and a cross pair's Clear use the app's icons. Run A's tick on a row
  stands along the row's bottom edge, where it no longer cuts through the
  name or figure above it. A compared heading's Δ is shown under the
  pointer or the keyboard, or while the table is ordered by that change,
  not on every heading at once. A run's length, and the live session in
  the picker, read as a list states a time (0:09, 27:47.0), and a change
  of time in the figure's own notation: +27:47.0, −0:10.0, not +27m 47s.
  A run's name is typed in the text face.
- Chart axes read alike: 5K, 10K, 500K, 1M (they read 5,000, 10.0K,
  500.0K, 1.0M). The drill-down's count axis steps by whole numbers (it
  could read 2, 2, 1, 1), and its Accuracy has a decimal, as the tables'.
- Heals: a caster's HP/MP and Overcure % dash is a dash's grey and weight,
  not the figure's bright SemiBold. A View tab's name is in the tab's own
  face, as the section tabs beside it are.
- One name for each column, in every table: Share (was Damage %, Healing
  %, and % under Weaponskill and Skillchain), Damage or Healing (the
  Actions, Heals and Compare tables said Total), Acc (Accuracy, said in
  full in its tooltip) and Crit (was Crit %). Compare's Overview uses the
  short forms (WS Dmg, Rng Acc, Pet Dmg), and its band says Crit.
- Floating panels' table headings are in sentence case, as docked ones
  are, with the short forms (Dmg, %, WS Dmg, Rng Acc, Dth): capitals are
  kept for a figure's label.
- The command bar stands still between sections, in four zones: the
  session (Start and Pause); File (Export, Import, Replay; Export stays,
  greyed with its reason, in Compare and Settings); the section's own
  (filters, Include Skillchains; in View and Compare the Damage | Healing
  switch first); and Hide names and Click-through, pinned at the right.
  In View the session's slot is the parse open (its Saved or Replay tag,
  its name, Open another…, Close), so Start and Pause no longer stand
  there greyed, and the band under the bar keeps only when, how long and
  who. Compare's Show switch has moved to the bar.
- Every pane's heading is one line: grip, title, a short note (parts
  parted by "·", no full stop, cut short first and whole in its tooltip),
  the pane's switches, fold, pop-out. The Drill-down is called that and
  says the action, whose and how many on its note line, and its Close is
  an × at the end of the heading. Compare's Cumulative chart is called
  Timeline and Healing by character Overview, as in the live sections,
  and each Compare pane has a note.
- Damage by character is the Overview pane, with a switch in its heading
  for two tabs: By character, the table it was, and By target, the same
  table under each target's heading. A heading carries the party's
  figures against that target and how many of it were killed; pressing
  it isolates the target (as its line of the Filters pane's By target
  does), and its arrow shows or puts away the characters under it; every
  target starts with them put away. Each character's
  row under a target is their damage to it, their Damage % their share
  of what it took; pressing one isolates them. No DPS or deaths there.
  Whichever tab was last shown is kept (`overviewBy` in the settings).
  Floating, the pane is the characters' strip, as before.
- The band of figures over the Damage section reads Elapsed, Total damage,
  Party DPS, Kills / Deaths, Top DPS, Biggest hit; over the Healing
  section, in the same way, Elapsed, Total healing, Party HPS, Kills /
  Deaths, Top healer, Biggest heal.
- The Damage section has a new installed layout, live and in a View tab
  alike: the cumulative chart across the top with the Battle Log beside
  it, a third of the page tall; under them the Overview over
  Actions on the left, Filters over the drill-down on the right. A layout
  the player has arranged is kept; Reset layout gives the new one.
- The Fights pane is the Battle Log, in the pane's heading, its floating
  panel and the tray's Panels menu (where it was missing).
- By target and By damage type are one pane, Filters, with a switch in its
  heading for the two tabs: By target as installed, and whichever was last
  shown is kept (`filtersBy` in the settings). The note and the Clear link
  are the shown tab's; while the other tab's filter has something
  isolated, that tab has an amber dot. The pane floats as one panel, tabs
  and all, its bar naming what both filters isolate. A layout saved before
  has Filters where By damage type stood (or By target, whichever came
  first), folded if that was; the two old panels' places and opacities are
  not carried over.
- Damage by character has a Columns menu in its heading: Ranged,
  Weaponskill, Skillchain and Pet, each ticked while its group of columns
  is shown. A group unticked is gone from the headings, the rows and the
  Party line, and the columns left share its room, so a narrow pane drops
  columns later. Kept between runs (`hiddenColumns` in the settings). Not
  in the floating strip, which has none of the groups.
- Damage by character has a Crit % column right of Accuracy: the
  character's own auto-attacks (Attack, Offhand Attack) that crit, out of
  those that dealt damage (a swing into shadows is left out; weaponskills,
  abilities and the pet are not in it). Its Party line is the party's
  swings together; it sorts, and goes with Accuracy in a narrow pane. The
  floating strip has it too, as CRIT% beside ACC%.
- The Overview has a Delay column right of Crit %: the average time from
  one round of a character's auto-attacks to their next, in seconds to the
  millisecond (4.812). A round is one packet, so a double attack or an
  offhand is not a round of its own. Weaponskills, job abilities, spells
  and ranged attacks between two rounds are part of it. A sample is not
  counted when the first round's target died before the next, the two
  rounds were at different targets, the character died or the session was
  paused between them, or it is far longer than that character's usual
  (more than twice it, and once more for each action between). By target
  gives each character their delay at that target; target headings and
  the Party line have none. It sorts, and goes with Accuracy and Crit % in
  a narrow pane. The floating strip has it as DELAY beside CRIT%. RULES.md,
  "Delay", has every rule.
- Accuracy is auto-attacks alone: ranged attacks are no longer in it, in
  Damage by character, the floating strip, By target's Acc or Compare's
  Accuracy. They have a Ranged group of their own in Damage by character,
  right of Crit %: Acc (with the low accuracy mark) and Crit %, counted as
  Accuracy and Crit % are, a dash for anyone who never shot. It goes first
  in a narrow pane, with Skillchain, Pet and Deaths. The floating strip
  has them as R.ACC% and R.CRIT%.
- The band of character buttons under the command bar (Characters, All,
  None) is gone, and characters are no longer left out: they are
  isolated, as targets are. Pressing a row of Damage by character counts
  only that character's damage; another press adds one, pressing an
  isolated row lets it go, and the pane's Clear link empties it. The
  others stay listed with their own figures, dimmed; the band's total
  reads "Damage by Hasaya" with its share of everyone's. A Character menu
  beside Target does the same, with each character's damage and share.
  Healing by character does the same for the Healing section, apart from
  the damage ("Healing by Sylviane"). Isolating moves no clock. It is not
  saved: Start and a new event file empty it, and each parse in View keeps
  its own. A floating panel's strip dims the others but is not pressed.
  The old `excluded` and `charactersOpen` settings are no longer read.
- Times are milliseconds, as VibeXI writes them from its 2.0.0 on, and an
  older Zerg cannot read them. An event file from an older addon (whole
  seconds) is not read: its lines are counted as unreadable, a replay of
  it says "invalid format, check VibeXI version", and the Replay page
  does not list it. The session runs from its first
  counted row to its last, exactly: Start arms at the press itself (not
  the start of its second), and Pause ends the clock at the last party
  row (not the end of that row's second), so a pull reads a little shorter
  and its DPS a little higher than before. A pull of one swing has no
  length, and its DPS and HPS are a dash. A replay's range holds the rows
  at its ends.
- Parses are format version 2, their times in milliseconds. A parse of
  version 1 is refused, as is one missing any part of its session (armed,
  started, paused, the pauses) or its kinds or jobs.
- Nothing from before the addon's 2.0 is read any more. A kill is matched
  to its target by id alone: a row or death line without one is no fight's
  (a parse saved before ids shows no kills). Compare reads 0 healing and 0
  kills where a run has none, instead of dashes.
- A file that cannot be opened as a parse, for whatever reason, is refused
  with one message: "Unable to load parse: invalid format, check VibeXI
  version." (in View and in Compare; why goes to the log).
- Times that measure something read to the tenth of a second, cut, never
  rounded up: the Elapsed clock over Damage and Healing, its tenths drawn
  smaller (00:23.9), and the floating panel's clock the same way; kill
  times in the Battle Log (with its average, fastest and slowest), By
  target and the band's "killed in"; the drill-down's list of hits
  (0:23.8, its time column a little wider so 1:02:07.4 fits); Compare's
  Length, Avg kill time and kill times by target, a change in time under a
  minute in tenths too (−47.5s); a parse's or replay's length. Times of
  day, the Battle Log's When, the charts' axes and readouts, the tray menu
  and the replay range stay in whole seconds. A panel's text halo is now on
  each part of its bar rather than the whole bar, so the clock's tenths
  redraw only the clock's.

## 1.7.0 — 2026-11-02

- Kills and deaths, from the addon's new death lines. The band over Damage
  and Healing has a Kills / Deaths cell: "14 / 3", deaths in red, and the
  kills an hour under it. Damage by character has a Deaths column at its
  right, red when not 0, its Party line the total, and the floating strip
  has it too. A new Fights pane, between Damage by character and Actions,
  lists every kill newest first: when, the monster with its code as XIUI's
  target bar shows it ("Tiger [00B]"), its kill time, the damage and the
  DPS over that fight, with a line for each party death between them.
  Pressing a fight isolates it, alone or beside targets picked with the
  Target button; the band then reads "killed in 0:42". By target names
  each monster with its kills, "Tiger (10)", and has a Kill time column.
  The cumulative charts mark a death with a red X on that character's line,
  dashed until they next act, and tick the time axis for kills (faint) and
  deaths (red), with both in the hover card. A replay's range strip ticks
  them too, and its band says how many the range holds. Compare adds Kills
  per hour, Avg kill time and Deaths, and By target "Tiger (9 · 10)" with
  each run's kill time. A layout saved before gains the Fights pane over
  Actions. Needs the addon that writes death lines and target ids; a file
  from before has no kills (dashes in Compare), and one with death lines
  but no ids matches fights by name.

## 1.6.0 — 2026-11-02

- Enfeebles: a Sleep, Slow, Stun, Dispel, Lullaby, Light Shot or a pact's
  Nightmare is no longer counted as damage. One that was resisted or had no
  effect was read as a magic attack that missed: it was listed in Actions
  at 0 % accuracy, could start the clock, and one that landed was not in the
  file at all. The addon now writes every enfeeble on a monster as a line of
  its own, landed or not, and the Support pane lists them: a Buffs and
  Enfeebles switch in its heading picks which. Enfeebles are counted as buffs
  are: casts by character and action, and under an action the monsters it
  reached, how many it took on (Hit) and how many resisted it or it had no
  effect on, an already sleeping one say (Miss). They start and end no
  clock and are in no damage figure. The switch is saved. Needs the addon
  that writes them; an event file from before it still has the resisted
  ones as misses.
- Healing: a pet's heals are now its owner's healing, as a pet's damage is
  their damage. A dragoon whose wyvern did the healing had 0 under Healing,
  no share, no line on the chart and no HPS, with the figure only under Pet
  Healing. Now Healing, Healing %, HPS, Casts, Avg / cast, the top healer,
  the healing total and the cumulative chart all count it, in Compare too;
  Pet Healing still says how much of it was the pet's. In the Heals pane a
  character's heading reads "incl. 420 pet" where it read "+ 420 pet".

## 1.5.0 — 2026-10-30

- Heals: three tabs in the pane's heading list the heals three lines deep.
  By spell, as before, is each character's heals, and pressing a heal lists
  the people it reached under it. By caster is each character's people
  healed, and pressing a person lists the heals that reached them, a pet's
  among them under its name. By target is everyone healed, with everything
  that reached them (pets' heals included) and its share of all healing;
  pressing a person lists who healed them, and pressing a character lists
  their heals on that person. Pressing a line opens the drill-down too, and
  pressing it again puts both away. A person's drill-down is every cast that
  reached them, each what it healed them; a line a step further in drills
  on that one heal on that one person. A person's Casts are the casts that
  reached them, and a third line's Share is out of the line it is under.
  The tab is saved, and each keeps its own drill-down and open lines.
- Healing section: as installed, Support stands at the top of the right
  column and Cumulative healing under it, over the drill-down. A layout
  already rearranged keeps its own until it is reset.

## 1.4.0 — 2026-10-30

- Support: buffs, status removals and wards (Protect, Haste, Erase, an
  avatar's ward) are no longer counted as damage. Anything one of the party
  did to one of the party that was not a heal was read as a magic attack
  that missed: it could start the clock and hold it open, and it was
  listed in Actions as a spell that missed. An older addon's Protect and
  Shell even counted 40 damage each. They now have a pane of their own in
  the Healing section, Support, which lists how many times each character
  cast each one, and nothing else: they are not healing either, so they are
  in no total, average or rate. They start no clock and end none, and are
  counted over the same session as heals. Support can float like the other
  cards. Parses saved before this open with their buffs moved to Support.
  Beside Casts, Hit and Miss say on how many of the people reached it
  took effect and on how many it had none (an Erase that found nothing,
  a Protect on someone with a stronger one), and Hit % is the share it
  took on. In a narrow pane Miss and Hit % go. Pressing an action (or
  Enter or Space on it) lists everyone it reached under it, pets too,
  each with the casts that reached them, their hits, misses and Hit %;
  pressing it again puts them away.
  The count is as complete as the addon that wrote the file: an addon
  before the one that writes support which took effect wrote only the
  casts that had none (an Erase that found nothing to remove).
- The Actions table has an Acc column after Miss: each action's accuracy,
  counted as a character's Accuracy is (a swing into shadows got through,
  a weaponskill only if it dealt damage), with the low accuracy mark. A
  character's heading now reads their Hits and Miss over all their
  actions. Acc sorts, and goes with Miss and Min in a narrow pane. Share
  is the figure alone: the small bar beside it is gone.
- Zerg no longer looks for the addon's `meta` lines, which the addon has
  stopped writing. Event files from an older addon, which have them, read
  as before.

## 1.3.0 — 2026-10-26

- The By target pane has three more columns: Acc, the party's melee and
  ranged accuracy at each target; WS Avg, the average of the weaponskills
  that dealt it damage; and WS %, the part of what it took that came from
  weaponskills. Each reads what the Party line reads with that target
  isolated. Acc has the low accuracy mark, as a character's Accuracy does,
  at the threshold set on the Settings page. In a pane too narrow for them
  they go, and the table is the three columns it was.
- Columns sort. Press a column heading in Damage by character, Healing by
  character, Actions, Heals, By target, By damage type or a drill-down's
  list of hits: largest first (names A to Z), again for the other way, a
  third time for the table's usual order. A caret beside the heading says
  which column and which way; the headings take the keyboard (Enter or
  Space). Dashes go last either way, and rows that come out equal keep
  their usual order. In Actions and Heals the characters stay largest
  first and their actions or heals are sorted under them; By target keeps
  the line for unnamed damage last; a drill-down's Damage and vs avg sort
  its hits, newest first being its usual order. A floating panel lists its
  rows as the docked table does. Each table's order is kept in
  settings.json (`sorts`).

## 1.2.0 — 2026-10-21

- Replay: an addon event file can be read whole into a View tab of its
  own, cropped to the stretch wanted and exported as an ordinary parse.
  Replay on the command bar lists the newest files in the events folder
  (whose, when, how long, how big) and Browse for any other; Replay on the
  empty View section, or a `.jsonl` dropped or opened there, does the same.
  The tab is marked with a play sign and its clock tag reads REPLAY. Under
  its band a range band shows the party's damage over the whole file, with
  two handles to drag (or the times typed, or Left and Right on the
  keyboard), and Whole file to take all of it. Everything below counts
  only the range, its clock started and ended as Start and Pause would
  have. Export range… saves the range as a `.zerg`. A file with no party
  damage is refused.

## 1.1.0 — 2026-10-18

- Zerg is free software under the GNU General Public License, version 3
  (`LICENSE`). The zip and the installer carry it as
  `LICENSE.txt` beside `Zerg.exe` and `README.txt`, and setup shows it on a
  page of its own, to read before going on (nothing to accept).
- Zerg starts dark unless told otherwise: the installed theme is Dark, not
  System. A settings file that already names a theme keeps it; one with no
  theme, or a theme Zerg doesn't know, gets Dark.
- Two different actions can be compared, the same character's or two
  characters'. In the Damage and Healing sections (and a View tab), Ctrl
  and a press on a second action's row, or the drill-down heading's new
  pick button, sets it beside the open one: the drill-down becomes the two
  side by side, A and B, with both on one chart on shared bins, a table of
  their figures with the change B against A, and every hit tagged with its
  side. A is the character's colour, B the other character's or A's next
  shade; Swap trades them. In Compare an opened action has a pick button
  for each run's side: choosing another action for B (any character's) or
  A makes a pair, a row of its own at the top of that row's actions
  ("Tachi: Shoha ⇄ Tachi: Jinpu"), opened onto the two runs' spread, with
  Unpair to take it away. Swap A ↔ B carries the pairs over.

## 1.0.0 — 2026-10-18

- Zerg comes with an installer, `Zerg-<version>-setup.exe`, beside the
  zip. It installs for the signed-in user alone, with no administrator
  asked for, in `%LOCALAPPDATA%\Programs\Zerg` unless another folder is
  picked. It makes a Start menu shortcut, and offers a desktop shortcut
  and opening `.zerg` files with Zerg, both ticked. Its last page says the
  VibeXI addon is needed and links to it. Zerg is uninstalled from
  Windows' Installed apps, which asks whether to remove the settings and
  logs too (no by default) and takes back the `.zerg` association while
  it opens that Zerg. `tools/package.py` makes both downloads.
- Damage by character narrows with its pane, as By damage type does,
  instead of scrolling sideways under 900 units. Its columns give up room
  down to what their figures need; past that the table drops columns a
  group at a time from the right: Pet and Skillchain first, then
  Weaponskill and Accuracy, leaving Character, Job, Damage, Damage % and
  DPS. It scrolls only in a pane too narrow even for those five.
- The Settings page's samples name their second character PlayerB.

## 0.3.0 — 2026-10-14

- A `.zerg` parse opens from Explorer with a double-click, in the View
  section, and such files carry Zerg's icon, once "Open .zerg files with
  Zerg" is pressed on the Settings page (Parse files). A Zerg already
  running opens the parse and comes forward. `Zerg.exe <file>.zerg` does
  the same from a command line.
- More than one parse can be open at once. Each parse opened (Import, the
  View band's Open another…, a dropped file, a file from Explorer) gets a
  tab of its own in the title bar, named by the parse, with a mark that
  closes it; a click on a tab shows that parse. Opening a file that is
  already open brings its tab forward. Each tab keeps its own Damage |
  Healing side, and a new one opens on the side picked last. The band's
  Replace… is gone; its Close closes the tab on screen, and the tab beside
  it comes forward. When the tabs outgrow the title bar their names are
  cut short to fit. Each tab, and the session, keeps its own drill-downs
  and isolated targets and types: switching away and back finds them as
  they were left.
- Several `.zerg` files selected in Explorer and opened together (Enter,
  or Open) each open in a tab of their own, whether Zerg was running or
  not. A file that will not open is named in the View band. `Zerg.exe`
  takes several files on its command line too.
- A parse's tab can be dragged along the title bar to put the tabs in
  another order: the others step aside as it passes, and the tab dragged
  becomes the one shown. Esc while dragging puts it back. With a tab
  focused, Ctrl+Shift+Left and Right move it one place.

## 0.2.3 — 2026-10-14

- Zerg comes as a download for players: one `Zerg.exe` that needs no .NET
  installed, in a zip with a README (`tools/package.py` makes it).
- Parses saved by the browser build that came before Zerg (`.json`) no
  longer open, and the Open dialog offers `.zerg` only. A parse in which
  nobody healed still opens. An export no longer carries the unused
  `manual` key; a `.zerg` that has it opens as before.
- Figures follow one rounding rule (halves away from zero, on the value):
  1.005 is 1.00 to two places, and nothing prints as "-0".
- An event line whose fields are of the wrong JSON type is skipped and
  counted ("· 3 unreadable" on the status line), never read as damage.
- Compare colours a change only when its printed figure moved ("±0.0%" is
  flat).
- Faster counting in long sessions; the drill-down's hit list keeps its
  scroll position as hits arrive; a hand-edited settings file loses only the
  value that is wrong.

## 0.2.2 — 2026-10-09

- Two more panes in the Damage section, and so in the View section's
  damage side: By damage type and By target, what each type came to and
  what each target took, with its share. A row is pressed to isolate what
  it names, as its line of the Type or Target button's menu does, and the
  two stay in step; the rows that are not isolated are dimmed, and the
  pane's heading has Clear. Both can be popped out, folded and moved like
  any pane. They stand in the right-hand column, under the chart and over
  the drill-down.
- An arrangement of the Damage section saved before this keeps everything
  in it and gains the two panes beside its drill-down. More generally, a
  pane a saved arrangement lacks is now put beside the pane it is
  installed beside, not under everything else.

## 0.2.1 — 2026-10-08

- A Target button, on the command bar over the Damage section and beside
  Include Skillchains in Compare: counts only the damage dealt to the
  targets picked from its menu, one or several, listed alphabetically. In
  Compare a row of the By target table can be pressed to the same end. What
  is picked is not saved, and Start clears it.
- A Type button beside it, in both places, and in Compare the rows of the
  By damage type table pressed the same way: counts only the damage of the
  types picked. The two filters work together, and each lists what the
  other leaves.
- Two counting rules added: isolating targets, with no DPS while one is
  isolated, and isolating damage types (`RULES.md`).

## 0.2.0 — 2026-10-08

The redesign of the UI: every colour and control is Zerg's own.

- A title bar of Zerg's own with the sections as tabs, and one command bar.
- A band of five figures with small marks and the state tag; the characters
  as one line of chips.
- Each section is four flush panes that the player resizes, folds and
  moves; each section's arrangement is remembered, and can be locked.
- Dense tables in which the row is the bar, with grouped headings, a mark
  on low accuracy and a Party line.
- Charts that name their lines at their ends.
- Compare as bands over panes, its rows shaded in the two runs' colours,
  which are settings.
- A Settings page of ruled rows, with a colour picker.
- Panels whose bars are all figures until the pointer is over them.
- New settings: `shadeCharacters`, `shadeActions`, `lowAccuracy`, `runA`,
  `runB`, `layouts`, `layoutLocked`.
- One counting rule added: the Party line (`RULES.md`).
- The version, at the right-hand end of the status line.

## 0.1.0 — 2026-10-05

The first native build: a Windows app in place of the browser build, reading
the event files the VibeXI addon writes. Damage, Healing and Compare, a
Settings page, and cards that float over the game as see-through panels.
