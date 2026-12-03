![Zerg](assets/banner.png)

**Real-time damage and healing analysis for Final Fantasy XI.**

Zerg shows damage and healing as the fight happens,
in a desktop window or in transparent panels over the game.

Recorded sessions can be saved, replayed, compared and shared.

**[Download the latest release](https://github.com/HasayaFFXI/Zerg/releases/latest)**
· requires the [VibeXI](https://github.com/HasayaFFXI/VibeXI) addon, version 2.0.0 or newer

![The Overview panel over the game, its clock, total, and each character's DPS, damage, share, accuracy, critical hit rate, delay and weaponskill figures updating and its rows reordering as a fight progresses](assets/screenshots/live-overlay.gif)

## Getting started

1. **Install the VibeXI addon.** Zerg's data comes from VibeXI, an Ashita v4
   addon. Download `VibeXI-<version>.zip`
   from its [latest release](https://github.com/HasayaFFXI/VibeXI/releases/latest),
   unzip it into your Ashita folder, and load it in game with
   `/addon load vibexi`. The [VibeXI README](https://github.com/HasayaFFXI/VibeXI)
   has the full instructions, including its setting for your server.
   Zerg 2 needs VibeXI 2.0.0 or newer. It tells you if the addon is older.
2. **Install Zerg.** From the
   [latest release](https://github.com/HasayaFFXI/Zerg/releases/latest),
   download either:
   - `Zerg-<version>-setup.exe`, which installs Zerg for the current user
     (no administrator rights needed), or
   - the zip, a portable `Zerg.exe` that runs from any folder.

   Zerg is not code-signed, so Windows may show "Windows protected your PC".
   If it does, select **More info**, then **Run anyway**.
3. **Record a session.** Press **Start** in Zerg before the fight. The clock
   starts at the first hit that counts. Press **Pause** when the fight ends.
   Pressing Start during a session asks for confirmation first, so a
   recording is not discarded by accident.

Zerg has four tabs: **Parse** (the session being recorded), **View** (saved
sessions), **Compare** and **Replay**. Each saved session or replay you open
gets a tab of its own beside them.

## Features

### Overlay panels

Any pane can be popped out of the main window into its own panel and placed
over the game. Panels stay on top, are transparent at an adjustable opacity,
and never take keyboard focus from the game. Each panel has its own columns.
A hot key (Ctrl+Alt+Z by default, changeable in Settings) makes them
click-through, so mouse input passes to the game.

![The Overview panel over the game, listing each character's DPS, damage, share, accuracy, critical hit rate, delay and weaponskill figures](assets/screenshots/overlay.jpg)

![The Actions panel over the game, one character opened to their weaponskills and attacks, its hits, damage, average, max and share counting up as the fight goes on](assets/screenshots/actions-panel.gif)

![The Battle Log panel over the game, each new kill and death arriving at the top with its kill time, damage and DPS, and the kill and death totals counting up](assets/screenshots/battle-log-panel.gif)

![The Healing by character panel over the game, each caster's healing, share, HPS, casts, average, MP spent, HP per MP, overcure, overcure percentage and pet healing counting up](assets/screenshots/healing-panel.gif)

### Session overview

![Zerg 2.0 showing a saved three-hour Dynamis session: the band with elapsed time, total damage, Party DPS, kills and deaths, top DPS and biggest hit; the Timeline plotting running total and accuracy per character with kill and death marks; the Battle Log; the Overview table; one character's actions; the Filters pane; and a weaponskill's drill-down](assets/screenshots/damage-window.png)

The band across the top summarises the session: elapsed time, total damage,
Party DPS, kills and deaths, the top contributor and the biggest single hit.
Damage and Healing are switched at the front of the command bar, and the
Character, Target and Type menus narrow every figure at once.

### Overview

![The Overview, By character: each character's damage, share, DPS, accuracy, critical hit rate and attack delay, then their weaponskill damage, average, share and accuracy, with a Party line that totals them](assets/screenshots/by-character.png)

Each character's damage, share, DPS, accuracy, critical hit rate and
delay (the average time between rounds of auto-attacks), followed by their
weaponskill, skillchain, ranged and pet figures and their deaths. Each row is
shaded to the character's share of the leader, in their job's colour.
Accuracy below a threshold you set is marked, which makes accuracy problems
visible at once.

![The Overview, By target: each target's damage, share, accuracy and weaponskill figures, with one target opened to show the characters who damaged it](assets/screenshots/by-target.png)

**By target** lists the same figures for every target, and each opens to the
characters who fought it. Selecting a character opens their targets. Tick a
row's box to isolate that character, target, or character at one target;
every other pane recalculates.

### Action details

![The Actions table: one character's weaponskills and attacks, with hits, misses, accuracy, damage, average, min, max, a min–average–max bar, and share](assets/screenshots/actions.png)

Expanding a character lists every action they used: hits, misses, accuracy,
total, average, minimum, maximum and share of their damage.

![A drill-down into one weaponskill: min, average, max, median, standard deviation and accuracy, a histogram of its hits, and every individual hit](assets/screenshots/drill-down.png)

Selecting an action opens its drill-down: minimum, average, maximum, median,
standard deviation, accuracy, a histogram of every hit, and a list of each
hit with its time, target and difference from the average. The drill-down
can be popped out as a panel of its own.

![Two different actions side by side: SAM/WAR's Tachi: Jinpu (A) against MNK/WAR's Asuran Fists (B), both on one histogram, with hits, accuracy, min, median, average, 90th percentile, max and standard deviation, and the change from A to B](assets/screenshots/drill-pair.png)

**Compare with…** sets a second action beside the first, from the same
character or any other, on one chart.

### Timeline

![The Timeline zoomed into a one-hour range picked across a three-hour session, plotting running total, accuracy to date and DPS to date per character, with kill and death marks; the band above reads the range's figures and the Battle Log beside it lists only the range's kills](assets/screenshots/timeline-range.png)

The Timeline plots each character across the session: running total by
default, and up to three stats one above the other from its menu (DPS,
accuracy, critical hit rate, weaponskill, skillchain, magic burst and pet
damage, the party's kills, and more). Deaths are marked on the lines.
Characters below 5% of the total can be grouped into one line so the leading
lines stay legible.

Drag across the Timeline to pick a range. The chart zooms into it, and every
figure in the section is recalculated for that stretch alone. **Export
range…** saves it as a session of its own. Damage and Healing share the one
range.

### Battle Log

![The Battle Log: every kill, newest first, with its time, target, kill time, damage and DPS, and a total of 402 kills and 31 deaths](assets/screenshots/battle-log.png)

Every kill, newest first, with its kill time (from the party's first damage
to the killing blow), the damage it took and the party's DPS on it. Deaths
are listed in red. Pressing a kill isolates that fight and zooms the
Timeline to it.

### Damage by target and by type

<p>
<img src="assets/screenshots/filters-target.png" width="49%" alt="The Filters pane, By target: each target's damage, share, accuracy, weaponskill average and share, and kill time">
<img src="assets/screenshots/filters-type.png" width="49%" alt="The Filters pane, By damage type: damage from melee, weaponskills, magic, job abilities, ranged attacks, and counters and spikes">
</p>

The Filters pane breaks damage down by target and by type (melee,
weaponskills, magic, pets, job abilities, ranged attacks, skillchains), one
tab each. Each target also shows the overall accuracy against it, its
weaponskill figures and its average kill time. Selecting a target or a type
isolates it, and every other view recalculates. Use this to evaluate a single
enemy, or to see how much of the damage came from weaponskills.

### Healing

![The Healing section: total healing, Party HPS, kills and deaths, top healer and biggest heal; healing by caster with HPS, casts, MP spent, HP per MP and overcure; the Heals table with one caster's Cure V opened to the characters it reached; Support; a Timeline of MP spent and overcure; and Cure V's drill-down](assets/screenshots/healing.png)

Healing is tracked the same way as damage, in its own section, with its own
Caster, Target and Spell filters:
- **Overview**, by caster or by target: healing, share, HPS, casts, average,
  MP spent, HP per MP, and overcure (what the cures would have healed past
  what their targets were missing).
- **Heals**, by spell, by caster or by target: every cure, waltz and pet heal,
  each with its own drill-down.
- **Timeline**, with its own stats to plot (MP spent, overcure and more).

Its summary band shows total healing, Party HPS, the top healer and the
biggest heal.

![The Support pane: each character's buffs, with casts, hits, misses and hit rate](assets/screenshots/support.png)

**Support** lists buffs, status removals and enfeebles per character, with
how many landed.

### Run comparison

<img src="assets/screenshots/compare-page.png" width="49%" alt="The Compare page: Run A and Run B slots with Swap between them, and a list of runs (the open session and recent saved sessions), each with A and B buttons">

Pick two runs (saved, open, or the session in progress) on the Compare page.

![Two halves of one Dynamis run compared: length, total damage, Party DPS, accuracy, critical hit rate, weaponskill average, kills and deaths, each with its change; the Overview with each character's change; Deltas, what changed most; a Timeline of both runs; and the Battle Log's kills by monster](assets/screenshots/compare-window.png)

Each run is named by its file. Every figure shows B against A, with the
change beside it. **Deltas** ranks what changed most, the Battle Log
compares kills and kill times by monster, and a range dragged on the
Timeline compares just that stretch of each run. Runs can be compared by
character, target or job, for damage or healing.

![One character's actions compared between two runs: hits, accuracy, damage, average and max for A and B with the change in each, and actions only one run used marked "A only" or "B only"](assets/screenshots/compare-actions.png)

Compare a single action's change between runs.

![Tachi: Jinpu compared between two runs: A's and B's hits on one histogram, with hits, average, median, 90th percentile, max and critical hit rate, and a table of the change in each](assets/screenshots/compare-drill.png)

### Replay of recorded sessions

<img src="assets/screenshots/replay-page.png" width="49%" alt="The Replay page: the newest event files with their character, time, length and size, and a drop zone with Browse">

![A replay of a three-and-a-half-hour event file: damage across the whole file, with one hour selected, and the figures for that range](assets/screenshots/replay.png)

Any event file VibeXI has written can be opened in full from the Replay tab,
including sessions for which Start was never pressed. Its damage is plotted
across the whole file, with kills and deaths marked. Drag across it, or type
the times, to select one fight; every figure is recalculated for that range,
which can be exported as a saved session.

### Saved sessions and sharing

<img src="assets/screenshots/view-page.png" width="49%" alt="The View page: recent saved sessions with their character, name, time, length and size, and a drop zone with Browse">

- **Saving.** A paused session can be exported as a `.zerg` file.
- **Opening.** The View tab lists the sessions opened or saved lately. Each
  one opened gets its own tab, so several sessions can be reviewed at once.
  `.zerg` files also open with a double-click once the file association is
  set (the installer offers it), or by dropping them onto Zerg.
- **Sharing.** A `.zerg` file can be sent to anyone who uses Zerg 2.
  Sessions saved by Zerg 1 can't be opened by Zerg 2.
- **Privacy.** **Hide names** replaces other characters' names with their
  jobs, for screenshots and recordings.

### Layout and display

- **Panes.** Every pane can be resized, folded, moved or popped out. Zerg
  remembers the arrangement of each section, and it can be locked.
- **Columns.** Each table's **Columns** menu hides and shows columns, and a
  column can be dragged to another place by its heading.
- **Sorting.** Tables sort by any column heading.
- **Theme.** Light and dark themes.
- **Skillchains.** Skillchain damage can be included or left out.

## License

Zerg is free software under the GNU General Public License, version 3: you
may share and change it under that license's terms. It comes with no
warranty. The full text is in [`LICENSE`](LICENSE).
