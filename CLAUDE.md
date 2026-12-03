# zerg — working notes

Zerg shows a HorizonXI party's damage and healing, live, as a **native
Windows 11 app**: C# / .NET 10 / WPF, `Zerg.exe`. It reads the event files the
VibeXI addon writes from inside the game. A player runs it with no console
and no browser, and its cards can float over the game as see-through panels
that never take the keyboard.

- `RULES.md` — the event contract and every counting and session rule, with
  its reason. Read it before changing any number Zerg prints.
- `CHANGELOG.md` — what each version was.

## Where it sits

```
FFXI ─▶ VibeXI addon (Lua, in-game; its own repo) ─writes─▶ %LOCALAPPDATA%\VibeXI\events\<Char>-<YYYYMMDDHHMMSS>.jsonl
                                                            │ tails
                                                      Zerg (this repository)
```

The addon (https://github.com/HasayaFFXI/VibeXI) is the only data source; the
bridge is one-way. Zerg shares no code with it or its calculators.

## Working with this user

- **The user handles git.** Don't commit, branch or push unless asked.
- **Verify in the running app**, not just by building ("Verifying a change").
  FFXI is often running behind the windows; grabs may include the game.
- **Ask before visual or behavioural choices** with more than one reasonable
  answer. Mechanical fixes don't need asking.
- **The naming rule.** Nothing in this repository names the browser app Zerg
  replaced or the in-game parser its columns are modelled on. Check:
  `grep -rniE --exclude-dir=.git "damage.?meter|metric[s]" .` outside `bin`,
  `obj` and `dist` must find nothing.
- **The settings file is theirs.** A check that writes
  `%LOCALAPPDATA%\VibeXI\zerg\settings.json` copies it aside first and puts it
  back. The user may change it between your runs: read it before blaming code.
- **Their Zerg is `dist/Zerg/Zerg.exe`** (desktop shortcut `Zerg`), so a
  publish there is what they run. `Zerg (Debug)` opens
  `src/Zerg/bin/Debug/net10.0-windows/Zerg.exe`: after a version change,
  build Debug too. An installed copy (1.5.0) is in
  `%LOCALAPPDATA%\Programs\Zerg`; running a setup exe re-points `Zerg` there.
  Only one
  `Zerg.exe` runs at a time: a second start brings the running one forward and
  exits 0 silently. Never stop a process you didn't start; ask them to close
  it. **After every build of a change, republish `dist/Zerg`** if no
  `Zerg.exe` is running (check the process list first); with one open, say
  so and leave it.
- **The registry is theirs too.** The Settings page's Parse files row writes
  `HKCU\Software\Classes\.zerg` and `Zerg.Parse`, pointing at whichever exe
  pressed it. Look first (`reg query HKCU\Software\Classes\Zerg.Parse /s`) and
  put it back.

## Environment

- **.NET SDK 10.0.401, x64**, in `C:\Program Files\dotnet`. Never use the x86
  SDK under `Program Files (x86)`. Set `DOTNET_CLI_TELEMETRY_OPTOUT=1` in the
  command when running `dotnet`.
- **Python 3.14** for `tools/*.py`. Set `PYTHONIOENCODING=utf-8` when a script
  prints `names`/`text` output (icon-font characters).
- **Windows 11 Home. The screens change from day to day** (one 2560×1600 at
  150 %, or a 3440×1440 primary at 100 % beside it): list them before
  assuming. Grabs at different scales don't compare.
- **Shells: Windows PowerShell 5.1 and Git Bash.** Never edit source with PS
  `Get-Content`/`Set-Content` (mangles UTF-8); use the editor tools. `.ps1`
  files here stay ASCII. Running a `.ps1` is blocked: run inline or pass
  `-ExecutionPolicy Bypass` for that process; don't change the policy.
- **Write scripts with the editor tools.** A here-document in a Bash command
  loses backslashes, and a Bash command over ~8,000 characters is cut short.
  A `\u` escape written through the editor arrives as the raw character
  (write `(char)0x2028`).
- **Inno Setup 6** (6.7.3, for the user alone, `%LOCALAPPDATA%\Programs\Inno
  Setup 6\ISCC.exe`) makes the installer; `tools/package.py` finds it. Its
  help decompiles with `hh.exe -decompile <dir> ISetup.chm`; script classes
  are in `topic_scriptclasses.htm`.
- **OneDrive holds the repo.** A folder delete can fail mid-sync: retry.
- PowerShell screen grabs and window moves are DPI-unaware; use `tools/drive.cs`.

## Commands

```bash
# all tests (under a second once built). The solution builds the app too;
# beside a running Zerg, name the test project instead
dotnet test Zerg.slnx
dotnet test tests/Zerg.Core.Tests

# run it: follows %LOCALAPPDATA%\VibeXI\events, or the folder set on the Settings page
dotnet run --project src/Zerg
dotnet run --project src/Zerg -- --events-dir <dir>

# the build the user's shortcut runs (close their Zerg first; empty dist/Zerg first)
dotnet publish src/Zerg -c Release -r win-x64 --self-contained false -o dist/Zerg

# the players' downloads, in dist/package: Zerg-<version>-win-x64.zip (self-contained
# single exe + packaging/README.txt) and Zerg-<version>-setup.exe (the same, installed
# by packaging/Zerg.iss); unsigned; prints the SHA-256s
python tools/package.py

# play a fixture into the file Zerg is following (press Start first)
python tools/replay.py <fixture.jsonl> <dir>\<live>.jsonl [--squeeze 60] [--extras]

# the synthetic fixture (tools/events/, ignored by git), or a parse ready to open
python tools/gen-test-events.py
python tools/gen-test-events.py --out <dir>\Hasaya_2026.07.30.jsonl
python tools/gen-test-events.py --export <file>.zerg --seed 7 --date 2026-07-31
```

`Zerg.exe` takes `--events-dir <dir>` (that run only; the setting is
unchanged) and `.zerg` paths, each opened in a View tab of its own. A second
launch with paths hands them to the running Zerg over the single-instance pipe
(`Native/SingleInstance`) and exits. Several files opened together from
Explorer are several launches at once: the first to claim the mutex listens
straight away; opens are serialised (`MainViewModel.opening`) and a file asked
for twice is read once.

**Build notes.** Warnings are errors (`Directory.Build.props`). Release builds
name their sources from `/_/` (`DeterministicSourcePaths`), so a stack trace in
the log of a published Zerg reads `/_/src/...`. After scripted
builds run `dotnet build-server shutdown` (a lingering node has held locks). A
running `Zerg.exe` locks its build output: beside one, build the test project
alone, or the app into another folder (`dotnet build src/Zerg/Zerg.csproj -o
<folder>`, which still cannot start while the other runs). That build shares
`obj` with Debug, so a later Debug build can find nothing to do and leave
`bin/Debug` stale: once the other Zerg closes, build Debug with
`--no-incremental` and check `Zerg.Core.dll`'s time.

## Versions

The version lives in one place: `<Version>` in `Directory.Build.props`, applied
to every assembly. `AppInfo.Version` reads it back (log's first line, the
status line's `v1.0.0`). Never keep a copy anywhere else.

`major.minor.patch`; while major is 0: **minor** for anything a player would
notice (a feature, layout, counting rule, settings key, `.zerg` format),
**patch** for a fix to what that version already claimed. Refactors, tests,
tools and notes move nothing. The owner sometimes overrides this; 1.0.0 is
theirs to call.

Independent numbers, not this one: `addon.version` in the addon (written on
the event file's first line, the meta line), `AddonVersion.Expected` (the
addon Zerg is written against; an older one is warned about, `RULES.md`
says how; raised when Zerg comes to rely on what a newer addon writes),
`ParseFile.Version` (`.zerg` format, raised only when an
older Zerg couldn't read the file), `assemblyIdentity version` in
`app.manifest` (leave at 1.0.0.0).

**Cutting a version** (git steps are the user's): change `<Version>`; in
`CHANGELOG.md` turn "Unreleased" into `## <version> — <date>` with a new empty
"Unreleased" above (changes are logged there when made, not at the cut);
`dotnet test Zerg.slnx`; commit; republish `dist/Zerg` (no Zerg open).
**Merging it to main releases it**: `.github/workflows/release.yml` runs when
`Directory.Build.props` changes on main and, if no release has that version,
tests, runs `tools/package.py` on a Windows runner, and publishes the GitHub
Release `zerg-v<version>` (which makes the tag; never tag by hand) with the
setup exe and the zip, the changelog's section as its notes. A version with no
`CHANGELOG.md` section fails it. It can also be run from the Actions tab.

## Layout

```
Directory.Build.props   the version, for every project
LICENSE                 the license (GPL-3.0); the downloads carry it as LICENSE.txt
.github/workflows/release.yml   a new version on main → a GitHub Release
src/Zerg.Core/          net10.0, no UI: everything testable
  EventFiles, EventTail, EventRecord   find and follow the newest *.jsonl; typed, strict reading
  EventReader, Roster, Events          records → damage rows, heals, roster
  AddonVersion                         the VibeXI version expected; is a file's behind
  Session                              the session clock (arm, latch, pause, snapped end)
  Counting, Totals, Healing            filter, credit, aggregate; the Party line
  ManaCost                             a heal's list MP cost by via and id (MP Spent, HP/MP)
  Overcure                             each caster's base for a spell, learned from the
                                       session's cures; what a cut-short cast overcured
  Targets, DamageTypes                 isolating targets and damage types
  Compare, CompareSheet                A/B runs, and everything Compare prints
                                       (Change, Cell, CompareLine, Deltas, the Battle Log)
  Tracker                              the live session (or an opened parse: Tracker.Of);
                                       Count() is the whole pipeline in one call
  ParseFile                            .zerg export / import; Head: a list line's facts
                                       from a parse's first kilobytes
  Replay                               an event file read whole: its bars, a range's session
  Binning                              a distribution's columns (Wide, Even, Fine; Cut.Of)
  Format                               numbers and clocks: one rounding rule, US grouping;
                                       a file's Span (to the second) and Size
  LenientJson                          settings.json read so one bad value costs only itself
  Charts/                              where a chart puts things, no drawing
                                       (GapLayout: Compare's Gap view)
  Layout/                              SplitTree (panes' arrangement, pure functions),
                                       PaneDrops, Columns (table columns), PanelFit
  RowShade, RunColours, Hsv, Cast, Shades, LowMark, RowMarks   colour and mark rules
  SessionView, PanelOpacities, DrawRate, KeyChord
  ClockRange                           a range picked on a Timeline, and its clock
  Plot                                 any stat over the Timeline: PlotStat (the menu's
                                       stats), TimeGrid (the one grid), Tally, Plot.Line
src/Zerg/               net10.0-windows WPF exe
  App.xaml(.cs)         fonts, measures, type styles; startup, single instance, crash dialog
  MainWindow            title bar, command bar, bands, the page, status line; tray, hot key
  MainViewModel(.Damage/.Healing/.Layout/.Parse/.Settings/.Pairs/.Replay/.Timeline/.Plot)   one partial per concern
                        (.Pairs: a drill-down's second action, B, set beside it;
                        .Replay: an event file read into a View tab, cropped;
                        .Timeline: each section's range picked on its Timeline;
                        .Plot: each Timeline's lanes made into its models)
  TimelinePlot          what a Timeline plots (lanes, whose lines, window), and its
                        floating twin; Views/PlotButton is its menu
  CompareViewModel(.Tables)   the Compare section: its runs and switches;
                        (.Tables) every pane's rows, the drill-down, the live panel
  CompareRows           CompareRow, DeltaRow, LiveRow, BandItem: what Compare's rows bind to
  PickFilter            target / type / character filters and their tables
  PairPick              what one side of a pair is set to (Views/PairPicker draws it)
  ReplayRange           a replay tab's range (Views/RangeBand, Charts/RangeStrip);
                        the Replay page is Views/ReplayCard (.Replay lists its files)
  RecentFile            a line of the View, Replay or Compare page's list (a file, a
                        View tab, the live session)
  Rows, DrillView, ViewedParse, Panels, PanelWindow, TrayMenu, EventFeed, Settings,
  AppTheme, Inks, Debouncer, Log
  Views/                one UserControl per card, plus the panels Zerg lays out with
                        (Pane, SplitPanel, PageStack, FigureBand, TabStrip, ...);
                        EmptyPage, RecentFiles (an empty page's list), DropStrip;
                        CompareSection (runs band, figures), ComparePanes (its seven panes),
                        ComparePage (the two sides and the runs, until both are set),
                        CompareLive (the live panel), CompareMarks (DeltaCell, DeltaBar, TickMark)
  Charts/               chart elements that only paint (GapChart: Compare's Gap view;
                        RangeChart: a range dragged across a chart over time)
  Themes/               Dark.xaml, Light.xaml (tokens), Panel.xaml, Controls.xaml (every control's look)
  Native/               Win32: TaskDialog, WindowPlacement, Overlay, SingleInstance,
                        FileAssociation, HotKey, TrayIcon, Metronome, WindowFrame, InFront
tests/Zerg.Core.Tests/  xUnit, Zerg.Core only (SavedParseTests pins a real 55-minute parse)
tools/drive.cs          drive the windows (dotnet run --file tools/drive.cs -- ...)
tools/replay.py, gen-test-events.py, package.py, make-icon.ps1,
  make-wizard-images.ps1 (the installer's pictures, from assets/zerg-1024.png)
packaging/README.txt    what a player reads first
packaging/Zerg.iss      the installer (per user; writes FileAssociation's keys, keep them alike)
packaging/wizard/       its pictures (made by tools/make-wizard-images.ps1; checked in)
```

## How it works

- **The loop.** `EventFeed` polls every 250 ms (a `FileSystemWatcher` only makes
  a poll early). New lines become `EventRecord`s on a pool thread, then rows in
  the `Tracker`. `MainViewModel.Recount()` calls `Tracker.Count(...)`, which
  returns a `Snapshot` everything is drawn from. Counts are coalesced to once
  per 250 ms and incremental (`Tracker.Scoped`), rebuilt only when something
  changes what already-read rows mean (the zero, a pause, the skillchain
  switch, `Roster.Version`). An idle session keeps no rows. A line breaking the
  contract is skipped, logged and counted on the status line.
- **The draw beat.** `Tick()` runs at the draw frequency (`DrawRate`, 30/s
  unless set, 1–60, kept by `Native/Metronome`) and rewrites only what the clock
  moves: the clock, DPS/HPS, a live cumulative chart's edge, and only where it
  is on screen (`MainViewModel.Seen`). Everything an event moves is redrawn by a
  count. **Charts never redraw per frame**: a live Timeline's lines are
  stretched along the time axis at a step (`LineChart`'s `stretch`), and only
  each line's last stretch and the time labels are drawn.
- **Nothing is rebuilt that can be updated.** Rows are kept across counts and
  updated in place (`Rows.Sync`, keyed by real name even when names are
  hidden). `SplitPanel` never takes a child out: a new arrangement only changes
  rectangles. A settings flip (shading, accuracy mark) is a trigger and a
  repaint, never a count or a new row. A drill-down's hit list takes new hits
  at the top.
- **Sections.** `MainViewModel.Section`: Damage, Healing, View, Compare,
  Replay, Settings (never saved; View and Replay aren't restored at a start).
  The tabs are Parse, View, Compare, Replay: Parse (`ParsePage`, `IsParse`)
  is Damage or Healing, switched by a Damage | Healing segment on the
  command bar bound to `Section`, and opens on `parseSide`, the side shown
  last. `IsDamage`/`IsHealing` mean those cards are on screen
  (including View showing that side). The View tab is always there and is
  the View page (`ViewPage`: View on screen, no parse picked), where parses
  are opened or dropped (`Views/OpenPage`): the parses opened or exported
  lately (`ParseFileList`, from `settings.recentParses`, which Compare
  shares; listed again off the UI thread on each visit, each line's
  facts from `ParseFile.Head`, a file only in the cloud left unread, a file
  gone passed over but kept), a line taken off by its menu or Delete
  (`ForgetRecent`). The Replay tab is the Replay page
  (`Views/ReplayCard`, `IsReplay`): the newest event files with something
  to replay (`EventFileList`, listed again on each visit); a
  replay opens a View tab, and a refused one comes back to the page
  (`ReplayFile`). Both lists are a `Views/RecentFiles` card of
  `RecentFile` lines (Character, Parse on View only, Time, Length, Size),
  over a `Views/DropStrip` (Browse… and the drop outline). Both pages, and
  Compare's (`Views/ComparePage`, see Compare), stand in row 4 over the empty page, on
  `Views/EmptyPage` (style `EmptyPage` in App.xaml: a centred column,
  the whole page a drop target; a Group to UI Automation named by its
  title); `ViewCard` is only the open parse's band. View has a tab per opened parse
  (`ViewedParse`, its own read-only `Tracker`); `live` is always fed, `Shown` is
  what's drawn. Each parse and the session keep their own drill-downs and
  filters (`looking`). A replay is a View tab too (`ViewedParse.Range`):
  `Tracker.Replaying`, filled once the file is read off the UI thread
  (`Load`), its session given again on each move of the range (`Crop`,
  from `Replay.Crop`); a `.jsonl` opened or dropped on View is replayed too.
- **Panes.** Each section's cards are `Views/Pane`s in a `Views/SplitPanel`,
  placed by a tree of splits (`Zerg.Core/Layout/SplitTree`, installed trees in
  `PaneLayouts`). Edits (drag a rule, fold, carry a pane by its heading) are
  pure functions making a new tree; the panel raises `RearrangedEvent` →
  `MainViewModel.Rearrange`; saved per section in `settings.layouts`. A saved
  tree is repaired against the build's panes (`SplitTree.Repair`); a pane
  that became another is read as it (`PaneLayouts.Former`: `types` and
  `targets` → `filters`). A renamed pane keeps its key (the Battle Log is
  `fights`). Least pane
  320×132. At ≥700 units wide the page fills the window and doesn't scroll;
  narrower, panes stand in one column and the page scrolls (`PageView`,
  `PageStack`).
- **Tables: the row is the bar**, shaded to its share of the largest row at
  its level at the strength `RowShade` allows: a character's row in their
  colour, any other (target, action, heal, fight, type) in the slate
  `NeutralShadeBrush` (`Neutral` token). A template that draws both kinds
  uses the `ShareShade` style and a row's `Neutral`; `SmallBar.Neutral`
  likewise. Shading settings (`Shading.Characters`, `Shading.Neutral`) are
  set once on a card (`Views/Shading`) and inherited. Columns come from
  `Layout/Columns`; narrow tables drop columns (`Views/Shed`), then scroll.
  **Columns move and hide.** Each table's columns are a
  `Layout/ColumnTable` (`Layout/Tables`, `CharacterColumns.Table`: keys,
  menu names, groups, the first column and a row's blank end fixed); the
  player's order and hidden columns are a `TableColumns` per table
  (`MainViewModel.*Columns`, `PickFilter.Columns`; saved in
  `settings.columns`), giving an immutable `ColumnLayout`. Cells are still
  written in the table's own order: `v:ColumnSet.Table` on the table's
  holder hands the layout down (inherited), `Cells` stands each cell where
  its column stands and collapses hidden ones (a local `Collapsed` over the
  shedding trigger; a cell's own `Visibility` binding is given back), and
  `Shed` needs no room for them (`ColumnLayout.Needs`; a `Less` set writes
  dropped columns as `0`, never leaves them out). Headings drag
  (`Views/ColumnDrag` on the heading `Cells`: a group moves as one); each
  pane's `Views/ColumnsButton` is its menu. A table inside another (the
  drill-down under an action) sets `v:ColumnSet.Layout="{x:Null}"`.
  **A floating panel's columns are its own**: under `Float.On`,
  `ColumnSet` binds the twin `TableColumns.Floating` (saved in
  `settings.panelColumns`; `Float.On`'s callback rebinds), which follows
  the docked table until changed there. The strips' twins are tables of
  their own (`TableColumns.Strip`: `Tables.Strip`, `HealStrip`, every
  column of the table, job fixed and 0 wide); the drill-down's hit list
  and Live compare have columns only floating (`TableColumns.OnlyFloating`:
  `Tables.Hits`, `Casts`, `Live`; docked, no layout). The panel bar's
  Columns is a `ColumnsButton Compact` bound per panel in `PanelWindow`.
  A strip drops the columns it has no room for from the end of the row
  (`ColumnSet.Fit` → inherited `Dropped`, `ColumnLayout.Overflow`; `Cells`
  leaves them out as hidden ones), and its DPS/HPS are written once a
  second (`StripRates`), for the halo.
  A heading that sorts is a `Views/SortHead` round the heading's `TextBlock`
  (the shedding style goes on it); each table's order is a `ColumnSort`
  (saved in `settings.sorts`), rows listed through `Zerg.Core/TableOrder`'s
  `Ordering`; a press redraws from the last count, never counts.
- **Timeline ranges.** The cumulative charts are the Timelines (keys `line`,
  `hline`). A drag across one (`LineChart.PickCommand`) picks a `ClockRange`,
  one for both sections (`MainViewModel.TimelineRange`, picked on either
  Timeline and given as `Tracker.Count`'s `range` and `healRange` both):
  `Tracker.Count` cuts every figure to it and gives the uncut rows for the Timeline (`Snapshot.Timeline`,
  `HealTimeline`, `TimelineKills`). It is handed on as it is dragged
  (`RangePick`, not `Settled`: `RecountSoon` with `dragged`, a count at
  most every `DragGap`, three times what the last count cost, 50 ms up to
  `CountGap`; a replay's range likewise), settled when let go. While it
  moves the Timelines stand as they are (`RangeMoving`): their lines are
  the whole session's whatever the range. An
  edge is dragged alone, the range carried by its middle; a click
  outside the range raises `LineChart.ResetCommand` (Reset range). Once
  let go the chart zooms into it (`RangeChart.ViewOf` → `Zoom.View`, the
  range ±10%; frozen while dragging) and the grid is made finer for it
  (`TimeGrid.Of`'s `zoom`, `Zoom.Points`; Compare's `Pace` likewise):
  `LineLayout`/`GapLayout` take the view, cut lines at the plot's edges and
  put ends where a line leaves it. Export
  range is `Tracker.ExportRange` (cut as `Replay.Crop` cuts). Kept per
  parse in `Looking`, dropped when the session changes (`KeepRanges`).
  Never saved. `RULES.md`, "A range on the Timeline". The jobs (and so
  the colours and hidden names) are read at the start of the range
  (`TimelineRange` → `Tracker.Count`'s `jobs` →
  `Roster.At`/`Until`); a switch inside it is a `*` (`JobText`,
  `Roster.Switches`). The drag itself is
  `Charts/RangeChart`, the base of `LineChart` and `GapChart`. Compare has
  one range for both runs (`CompareViewModel.Range` → `CompareOptions.Range`,
  on the chart's clock from each run's first hit; `Measurement.Line*` keep
  the chart whole), picked on either view, dropped by `Forget`.
- **Plotting stats.** A Timeline plots up to three stats in lanes
  (`TimelinePlot`: `DamagePlot`, `HealPlot`, each with a `Floating` twin of
  two at most; saved in `settings.timelines` / `panelTimelines`). On each
  count `MainViewModel.Plot` makes every lane from the rows the Timeline is
  drawn from (`Plot.Damage`/`Healing` → a `Tally` per line → `Plot.Line` on
  one `TimeGrid`) into a `LineModel` with `Lanes`; one lane is the chart as
  it always was. `LineLayout` stands the lanes (`Fits` puts aside those the
  height has no room for; the chart says how many through `LanesShown`, so
  the button can say "+1") and its hover is a table (`HoverCard.Table`).
  A change in the Plot menu counts the section again. `RULES.md`,
  "Plotting a stat over the Timeline".
- **Filters.** Target, Type and Character (`PickFilter`) cut together;
  each list shows what the others leave. Characters are isolated by the
  Overview's tick boxes (`ActorRow.Ticked`, which set the character and
  target filters together) or from the Character menu. The Healing section
  has its own three, Caster, Target (the people healed) and Spell
  (`HealerFilter`, `HealTargetFilter`, `SpellFilter`; `Tracker.Count`'s
  `healers`, `healTargets`, `spells`), on its command bar; its Overview
  (`Views/HealBarsCard`, By caster / By target, `HealOverviewBy` saved)
  ticks the first two as the Damage Overview does (`SetHealPairs`). None
  of them moves the clock. While a target is isolated every DPS is a dash
  (`MainViewModel.Rate`, which the beat goes through too). Never saved.
  `RULES.md` has the rules. In the Damage section their tables
  (`Views/TallyCard`) are the Filters pane's two tabs (`Views/FiltersCard`);
  `FiltersBy` (saved) says which is seen, and a count draws only that
  tab's table (`PickFilter.Draw`'s `table`; a switch of tab draws it from
  the last count), while the lists the menus read are drawn on every
  count. A section's tables are drawn only while its cards can be seen,
  docked or floating (`MainViewModel.DamageSeen`, `HealingSeen`); changing
  section, side or tab, or a panel coming out, is a count of its own.
- **Overview.** The Damage section's per-character pane (key `bars`,
  `Views/BarsCard`) has two tabs, `OverviewBy` (saved): By character
  (`Actors`: each character, their targets under them while open), and
  By target, the same table under each target's heading (`TargetRows`).
  Rows under a heading come from `Snapshot.TargetGroups`, which is worked
  out only when asked. Both tabs use one row template (`ActorLine`); only
  the tab shown is drawn (the beat writes DPS on `Actors`' headings only).
  A press on a heading folds it (every heading starts folded; not saved),
  a press on a row under one ticks its box; the boxes isolate, by the
  rules in `Zerg.Core/OverviewTicks` (`MainViewModel.SetPairs`).
  Floating, it is the characters' strip either way, with the panel's own
  columns.
- **Compare.** `CompareViewModel` over a `CompareSheet`; redraws only on a
  change and only while on screen (a live side is counted again each
  second). `RULES.md`, "Compare", has its rules. Until both sides hold a
  run (`Ready`; `ShowsEmpty`/`ShowsPanes`, `MainViewModel.ComparesRuns`
  for the command bar's controls) the section is the Compare page
  (`Views/ComparePage`, an `EmptyPage` with `Compares`): a slot a side
  (dropped on, renamed in place, ×), Swap, and `Candidates` in a
  `RecentFiles` card in `Slots` mode (A and B buttons on each line):
  the live session once started, the View tabs, then recent parses read
  off the UI thread (`ListCandidates`; `UseNext`/`UseA`/`UseB`,
  `MarkCandidates` marks what a side holds). A drop on the page or Browse
  (`TakeFile`) fills the next empty side. A side's picker (its chip in
  the runs band) lists the same lines compactly. Then the section is the runs
  band and figures (`Views/CompareSection`) over seven panes in a
  `SplitPanel` (`Views/ComparePanes`, keys `cbars`, `cactions`,
  `cdeltas`, `cpace`, `cfights`, `cfilters`, `cdrill`; older keys are read
  as these by `SplitTree.Repair`). `cfilters` is Support (it kept the key
  of the Filters pane it replaced) and is collapsed in the Damage mode: a
  collapsed pane is absent to `SplitTree.Arrange`, which gives its room
  and rule to its neighbour without changing the tree. A compared cell is a `Views/DeltaCell`
  over a `Core.Cell` (B's figure, the change in its `ChangeTone`, A's
  figure under it while `ShowA`); a row is shaded to B's figure as every
  table is (character colour or slate, held fainter for the red and
  green of its changes: `ShadeOn.Compare`), A's figure a `TickMark`. Runs are named by `RunSide.Called` everywhere (the
  inherited `DeltaCell.NameA`/`NameB` for hover cards). A pair the player
  made (any action against any other) is a `CrossPair`, pinned atop
  Actions. The live panel (`PanelSet.CompareLive`, `Views/CompareLive`) is
  the only Compare card that floats; its run brushes are made for the
  dark panel (`AppTheme.PanelRuns`).
- **Pairs in the drill-down.** A drill-down is a `DrillOn`: an action, and
  while two are side by side the other (B). `CompareSheet.Sides` gives the
  figures, `Compare.Shared` the bins, the same as Compare's. Run colours are settings; `AppTheme` makes
  six frozen brushes from them, swapped in one step.
- **Charts.** `Zerg.Core/Charts` decides where everything goes; `src/Zerg/Charts`
  paints. Give a chart a new immutable model per draw; rebuild models on
  `AppTheme.Changed`. The cumulative chart (the Timeline) is seven layers
  (back, axis, the lines in a stretched container, each line's last
  stretch, range, front, crosshair); the lines are drawn once a count and
  again once the stretch passes a hundredth (`Drift`). The value axis and
  line ends stand between counts, so anything they depend on must join the
  list in `LineChart.Paint`. To UI Automation a chart is one image with a
  one-line summary.
- **Tokens and controls.** Every colour is a token in `Themes/Dark.xaml` /
  `Light.xaml`, asked for with `DynamicResource` (never `StaticResource`); no
  colour is written outside `Themes/`. `ThemeMode="None"`: every stock control's
  look is in `Themes/Controls.xaml`; states are style triggers; every style
  names its focus ring (`ZFocus`, `ZFocusInset`).
- **Colours and names.** `MainViewModel.ColorOf` and `NameOf` are the only
  places a character's colour and name are decided; panels use `PanelColorOf`.
- **Panels.** A floating panel is a second instance of a card with the same
  `DataContext`; `Views/Float.On` (inherited) is the only "floating" signal and
  every difference is a trigger on it. The window is borderless, transparent,
  topmost, a no-activate tool window, moved by hand (`Overlay.Drag`), and must
  never take the keyboard. Its text halo is one `DropShadowEffect`, **never on
  anything that moves with the clock**; bars in a panel don't ease.
- **Title bar.** Zerg's own, via `WindowChrome` (`TakeTitleBar`). Anything
  pressable in it needs `WindowChrome.IsHitTestVisibleInChrome="True"`. A
  maximized window's overhang is measured on every move (`Fit`).
- **Keyboard.** Tab goes through panes in the order they stand in:
  `SplitPanel` sets each pane's `Panel.ZIndex` to its reading order. The title
  bar and command bar are `Local` tab groups ordered by `TabIndex`. Lists whose
  rows can't be pressed don't take the keyboard, on purpose.

## State on disk

Under `%LOCALAPPDATA%\VibeXI\zerg\`:

- `logs\zerg.log` — startup, settings changes, file switches, session changes
  with exact times, crashes. **The first thing to read when something is wrong.**
- `settings.json` — read leniently: a value of the wrong shape reverts to its
  default alone (logged, original copied to `settings.json.bad`); nothing in it
  can stop Zerg starting. Keys are in `src/Zerg/Settings.cs`. Several are saved
  400 ms after a control stops moving (`Debouncer`); closing flushes them.

## Verifying a change

1. **Tests:** `dotnet test Zerg.slnx`. They cover `Zerg.Core` only. A change to
   a counting rule needs its own test and its reason in `RULES.md`.
2. **The running app.** First check for a running Zerg:
   ```powershell
   Get-CimInstance Win32_Process -Filter "Name like 'Zerg%'" | Select ProcessId, CommandLine
   ```
   Zerg counts only what arrives after Start, so play a fixture in:
   ```bash
   : > <dir>/Hasaya_2026.10.03.jsonl
   src/Zerg/bin/Debug/net10.0-windows/Zerg.exe --events-dir <dir> >/dev/null 2>&1 &
   dotnet run --file tools/drive.cs -- click <pid> Start
   python tools/replay.py tools/events/Hasaya_2026.07.30.jsonl <dir>/Hasaya_2026.10.03.jsonl --extras
   # replay.py prints first row time, last row time (Unix ms), row count. Wait until 3 s
   # past the last (~27 s). Pausing earlier cuts the session short silently; a whole
   # one with --extras reads 153,687 damage (150,952 with skillchains off) in 00:23.9
   # (23.9 s). Then one line that counts nothing, so a count happens after the last row:
   printf '{"t":%s}\n' "$(date +%s%3N)" >> <dir>/Hasaya_2026.10.03.jsonl
   dotnet run --file tools/drive.cs -- click <pid> Pause
   ```
   `tools/drive.cs` commands: `front`, `fg`, `snap <png>`, `text` (all text,
   hidden included), `names` (controls shown), `click <name>`, `set <slider>
   <value>`, `type`, `keys`, `enter`, `scroll`, `where`, `hover`, `press`,
   `drag`, `at`, `chord`, `windows`, `tray`, `zoom`. Targets are `<pid>` or
   `h<hwnd>`. Things worth knowing:
   - **Floating panels, menus and tooltips are separate windows.** `windows
     <pid>` lists them (`tool noactivate topmost layered` for a panel); a menu
     and a tooltip both have no title — the menu is the one whose `names` has a
     `MenuItem`.
   - Useful names: a pane is `Group '<title>'`; its heading has `Move <pane>`,
     `Fold <pane>`, `Pop out <pane>`; rules are `Divider between <a> and <b>`
     (`set` moves one); tabs are `"Parse section"`, `"View section"`,
     `"Compare section"`, `"Replay section"`, `"View <file name>"`; Parse's
     segment is `"Damage section"` / `"Healing section"`; a Replay page row
     is `"Replay <file name>"`, a View page row `"Open <file name>"` (its
     facts are its help text; its menu has `Remove from list`); the pages'
     Browse… is `Browse for an event file to replay` / `Browse for a parse
     to view` / `Browse for a run to compare`; the Compare page's lines are
     `Use <run>` (the live one `Use the live session`) with `Use <run> as A`
     / `as B`, its slots' `Clear A`, `Rename A` (and B), and `Swap the runs`
     between them; the gear is `Settings`; a
     character's actions open with `Actions of <character>`.
   - **UI Automation toggles a toggle without clicking it**: bind `IsChecked`
     and act on the change, never a `Click` handler or `Command`.
   - **`front` restores a maximized or snapped window** (`SW_RESTORE`) and does
     not bring Zerg back from the tray properly (use `tray h<hwnd> pick`).
   - **`chord` cannot send Tab**, sends arrows as the number pad's, and takes a
     single key by its character code (`'` is Right). Esc is `chord $'\x1b'`.
   - **A Save dialog ignores `type`**: use `keys h<hwnd> <full path>`, then
     `enter`. `enter` presses the real key at whatever is in front: `fg` first.
   - **The game can hold the pointer and the foreground.** Read the pointer back
     before a real press; keep on-screen runs short. Starting Zerg takes the
     foreground, from the game too.
   - Panels are topmost and cover each other: move them apart before pressing.
   - A UI Automation client makes every layout dearer from then on: don't
     measure CPU after `drive.cs` has read the window.
3. **`logs\zerg.log`** for what the app thought happened.

## Traps already hit

**WPF**
- **Window placement:** `SetWindowPlacement` twice in `SourceInitialized`,
  `WindowState = Maximized` after it. A record off every screen falls back to a
  default place.
- **A missing `DynamicResource` key is silent**; a missing `StaticResource`
  fails when the window is made, not at build. Remove a style after its last
  use; after renaming keys, list keys used against keys defined.
- **A control type with no style in `Themes/Controls.xaml` is drawn in Windows'
  look.** Styles are found by exact type: a subclass must name its style, and a
  class of Zerg's own has none unless it names one. Nothing covers `CheckBox`,
  `ComboBox`, `ListBox`, `TabControl`, `ProgressBar`, `GridSplitter`.
- **A token `Themes/Panel.xaml` lacks is the application's** (light under the
  light theme). Check a new control's keys against that file.
- **An element cannot ask for more than it was offered**: `SplitPanel` sets
  `PageStack.Needs` instead.
- **A user control isn't re-measured because something inside it was**, if its
  root keeps its size.
- **An element that paints itself** (`StateTag`, `Spark`) must not be
  `AffectsRender` on anything the beat sets.
- **Hidden, not Collapsed**, for an element a panel needs to measure.
- **An attached property isn't told a value equal to its default** (hence
  `Grow.Share` defaults to NaN).
- **A context menu raises `Closed` late or never**: watch `IsOpen`. A menu's
  separators look up `MenuItem.SeparatorStyleKey`. A menu wraps anything not a
  `MenuItem`/`Separator` in a `MenuItem`. A menu opened on the menu key's down
  shuts itself: open on key up.
- **A tooltip inherits font, weight and alignment** from its element;
  `ZToolTip` resets them.
- **An inherited attached property reaches a nested table**: `Views/Shed` sets
  its answer outright.
- **A figure wider than its cell is silently ellipsized.** Test long figures.
- **A list's automation peers are kept by item**: a C# record in a list
  that is replaced with equal records gets the old rows' peers, and its
  controls vanish from UI Automation. List classes, not records.
- **A record in a list is named to UI Automation by `ToString()`.** Text in a
  control's template is not a control to UI Automation (`Views/Pane` has its own
  peer). A custom peer must not claim to be a control unconditionally.
- **Tabular figures need `TextFormatter`** (`DrawnText`), not `FormattedText`.
- **`DrawingVisual` layers are hit only where they have ink**: draw a
  transparent rectangle first.
- **`AffectsRender` redraws a chart nobody can see, and WPF lays out text it
  isn't showing.** Guard on `IsVisible` / `Seen`.
- **An effect is recomputed whenever anything in or under it is drawn.** Keep
  effects off anything that moves with the clock; shadows on live charts are
  plain shapes.
- **`DispatcherTimer` can't go faster than ~16/s**; use `Native/Metronome`.
- **At 150 %** a one-unit line blurs and rows round up to whole pixels
  (`PanelFit` works in pixels).
- **Naming a part `Left`/`Top`/`Width`/`Height`, or a method `Drop`/`Name`,
  hides a base member** (CS0108 → build error).
- **Input:** an arrow key a control doesn't use moves focus away (a control
  using arrows keeps all four); `CaptureMouse` raises a mouse move before it
  returns (mark a drag begun first); a `Thumb` takes focus when pressed and
  its drag numbers are relative to itself.
- **Focus, then `UpdateLayout`, then `BringIntoView`**: a scroll viewer keeps
  only the later of two requests.
- **Stretched content with a `MaxWidth` is centred**; use a `Grid` column with
  a `MaxWidth` for "left, up to so wide".
- **A resource dictionary change walks every element in the window**: swap in
  one step.
- **Settings JSON:** a property whose shape may be wrong is a `JsonElement?`;
  computed properties need `[JsonIgnore]`; the relaxed encoder keeps "+".
- **`TASKDIALOGCONFIG` is byte-packed** (160 bytes on x64); dispatcher timers
  don't fire while a task dialog is open.

**Panels and the shell**
- **`DragMove` or answering a hit test as caption/edge activates the window**
  despite `WS_EX_NOACTIVATE`: hence `Overlay.Drag`. If the capture fails, drop
  the drag.
- **A panel's sizing strip is inside it** (6 units); a scroll bar's thumb
  outranks it (`PanelWindow.EdgeUnder`).
- **Windows may hand the foreground to a panel** when Zerg's foreground window
  goes away; `MainWindow.HandOn` takes it back and logs it.
- **A tray menu must be made foreground** (`TrayIcon.Front`), allowed only in
  answer to a real click. A second launch must call `AllowSetForegroundWindow`
  before signalling the first.
- **A hidden main window is not the process's main window.**

**Scratch programs and this machine**
- **An `Application` starts itself**: don't make a `Zerg.App` in a scratch
  program; parse `App.xaml`'s resources into a plain `Application` instead.
- **View models save `settings.json`** on many property sets, some 400 ms later
  from a `Debouncer`: give values through the `Settings` object, stop the
  timers, keep slider values in range.
- **A `Window` never shown lays nothing out**; but a bare `HwndSource` stage
  doesn't follow dictionary swaps, so use an unshown `Window` for that.
- **.NET 10 file-based apps** have reflection JSON off: use `JsonObject`.
- **A background `Zerg.exe` in a pipeline keeps it open**: redirect output.
- **A fault before the main window is up ends Zerg** (exit code 1). An old build
  that failed to start may linger windowless and hold the mutex: check the
  process list.
- **Running the dev build while source is being edited** can catch the tree
  half-changed.

## Status and what's next

- **Current: 2.0.0** (in UAT, 2026-12-02; not yet released, main is
  1.6.0, and 1.7.0 was never released on its own): times in milliseconds, as VibeXI 2.0.0
  writes them (older event files and parses refused; `.zerg` format 2),
  measured spans shown to the tenth (`Format.Elapsed`/`Stopwatch`
  `tenths:`); the Overview pane (By character / By target), the Filters
  pane (By target and By damage type as tabs), characters isolated instead
  of left out, Crit %, Delay (`Zerg.Core/Delay`) and the Ranged columns, the Battle Log, a new
  installed Damage layout; the Parse, View, Compare and Replay tabs and
  their pages, Timeline ranges shared and zoomed, stats plotted in lanes
  (`TimelinePlot`), movable columns, Compare named runs and its catch-up
  with the Parse tab (Overview ticks, healing filters, Support). 1.7.0 was kills and deaths from the addon's
  death lines (`Zerg.Core/Kills`): the band's Kills / Deaths cell, Damage by
  character's Deaths column, the Fights pane (a fight isolated beside
  targets is a union), death and kill marks on the charts and the replay
  strip, Compare's kill figures. 1.6.0 was enfeebles no longer counted as
  damage but listed in the Support pane (its Buffs and Enfeebles switch),
  and a pet's heals counted as its owner's healing. 1.5.0 was the Heals pane's
  By spell, By caster and By target tabs, three lines deep, and Support at
  the top of the Healing section's right column as installed. 1.4.0 was buffs, status removals and
  wards no longer counted as damage but listed in the Healing section's
  Support pane, and the Actions table's Acc column (its share bar gone). 1.3.0 was By
  target's Acc, WS Avg and WS % columns and tables sorted by pressing a
  column heading; 1.2.0 was Replay, an addon event file read whole into a
  View tab, cropped to a range and exported as a parse; 1.1.0 compared two
  different actions side by side; 1.0.0 was the first version for
  distribution, with an installer (`Zerg-<version>-setup.exe`) beside the zip.
  `dist/Zerg` is 2.0.0.
- **Packaging** works (`tools/package.py`: zip and installer). The installer is
  per user (`%LOCALAPPDATA%\Programs\Zerg`, HKCU uninstall entry), ticks the
  desktop shortcut and the `.zerg` association by default, and its finish page
  links VibeXI (that page's box is ticked unless `%LOCALAPPDATA%\VibeXI\events`
  exists). Uninstall asks about `%LOCALAPPDATA%\VibeXI\zerg` (No by default) and
  removes the association only while it opens the uninstalled exe. Testing it
  writes the user's HKCU `.zerg` keys: save and restore them. Not done: a start
  on a clean machine (no .NET, no VibeXI folder), signing (SmartScreen warns;
  the README explains), a place to publish the downloads.
- **Never tested:** a saved main-window placement on a second monitor of
  another scale; most of the UI at 100 % scale; the light theme for the newer
  features (side tables, View tabs).
- **Known loose ends:** three pairs of Damage/Healing cards are still two XAML
  files each (only the drill-down was unified); a new hit arriving at the top of
  a kept list in a live session has not been seen. In a body ~700 units tall the
  Damage section's right column is tight with a drill-down open.
- **Open ideas:** signing; a one-device-pixel hairline; lists that scroll with
  the keyboard; a folded pane's short note; the Snap Layouts flyout on maximize.
  (A reset for a pop-out's own opacity was offered and declined.)
