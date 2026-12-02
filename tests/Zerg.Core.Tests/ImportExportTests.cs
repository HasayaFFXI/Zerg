using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Zerg.Core.Tests;

/// <summary>Saving a paused parse, and showing one that was saved.</summary>
public class ImportExportTests
{
    static readonly HashSet<string> Nobody = [];

    /// <summary>A session armed at 8 s whose first counted hit is at 10 s,
    /// with one row before the zero and one inside a pause.</summary>
    static Tracker Paused()
    {
        var t = new Tracker();
        t.Follow("Hasaya_2026.07.30.jsonl");
        t.Feed([Lines.Job("Hasaya", "SAM", "WAR"), Lines.Hit(5, "Hasaya", 999)]);
        t.Start(8_000);
        t.Feed([Lines.Job("Tank", "PLD", "WAR"), Lines.Hit(10, "Tank", 100), Lines.Hit(12, "Hasaya", 300),
                Lines.Heal(13, "Mage", 80)]);
        t.Count(Nobody, true, 20_000);
        t.TogglePause(20_000);
        t.Feed([Lines.Hit(25, "Hasaya", 777)]);
        t.TogglePause(30_000);
        t.Feed([Lines.Hit(32, "Hasaya", 50, kind: "ws", action: "Tachi: Gekko")]);
        t.Count(Nobody, true, 40_000);
        t.TogglePause(40_000);
        return t;
    }

    // -------------------------------------------------------------- export

    [Fact]
    public void A_parse_is_exported_only_once_its_clock_has_stopped()
    {
        var t = new Tracker();
        t.Follow("Hasaya_2026.07.30.jsonl");
        Assert.False(t.CanExport);
        Assert.Null(t.Export(1_000));

        t.Start(8_000);
        Assert.False(t.CanExport);                 // armed: no clock yet
        t.Feed([Lines.Hit(10, "Hasaya", 100)]);
        t.Count(Nobody, true, 12_000);
        Assert.False(t.CanExport);                 // running
        Assert.Null(t.Export(12_000));

        t.TogglePause(15_000);
        Assert.True(t.CanExport);
        Assert.NotNull(t.Export(15_000));

        t.TogglePause(16_000);
        Assert.False(t.CanExport);                 // resumed
    }

    [Fact]
    public void An_export_holds_only_what_the_session_can_count()
    {
        var parse = ParseFile.Import(Paused().Export(40_000)!);

        // Not the row before the zero, nor the one that landed in the pause.
        Assert.Equal([100d, 300d, 50d], parse.Source.Events.Select(e => e.Dmg));
        Assert.Single(parse.Source.Heals);
        // Paused at the last swing, not at the press 8 s later.
        Assert.Equal((10_000d, 32_000d), (parse.Session.StartedAt, parse.Session.PausedAt));
        Assert.Equal([new PauseSpan(20_000, 30_000)], parse.Session.Spans);
        Assert.Equal("Hasaya_2026.07.30.jsonl", parse.File);
        // The jobs travel in the roster: one of them was written before Start.
        Assert.Equal("SAM/WAR", parse.Source.Roster.JobLabel("Hasaya"));
        Assert.Equal("PLD/WAR", parse.Source.Roster.JobLabel("Tank"));
    }

    [Fact]
    public void An_export_keeps_the_job_lines_from_the_one_held_at_the_zero_to_the_end()
    {
        var t = new Tracker();
        t.Follow("Hasaya_2026.07.30.jsonl");
        t.Feed([Lines.Job("Hasaya", "BRD", "THF", t: 2), Lines.Job("Hasaya", "BRD", "BLM", t: 5)]);
        t.Start(8_000);
        t.Feed([Lines.Hit(10, "Hasaya", 100), Lines.Job("Hasaya", "BRD", "WHM", t: 15), Lines.Hit(20, "Hasaya", 50)]);
        t.Count(Nobody, true, 21_000);
        t.TogglePause(21_000);
        t.Feed([Lines.Job("Hasaya", "SAM", "THF", t: 25)]);    // after the end
        var text = t.Export(30_000)!;

        var jobs = JsonNode.Parse(text)!["jobs"]!.AsArray();
        Assert.Equal([5_000d, 15_000d], jobs.Select(j => (double)j!["t"]!));
        var parse = ParseFile.Import(text);
        Assert.Equal("BRD/BLM", parse.Source.Roster.JobLabel("Hasaya"));
        Assert.Equal("BRD/BLM", Tracker.Of(parse).Reader.Roster.JobLabel("Hasaya"));

        // A range cut from the parse later finds the job held at its own start.
        var later = ParseFile.Import(text);
        later.Source.Roster.At = 16_000;
        Assert.Equal("BRD/WHM", later.Source.Roster.JobLabel("Hasaya"));
    }

    [Fact]
    public void A_parse_whose_job_lines_have_no_time_reads_them_as_before_everything()
    {
        var text = Paused().Export(40_000)!;
        var doc = JsonNode.Parse(text)!.AsObject();
        foreach (var j in doc["jobs"]!.AsArray()) j!.AsObject().Remove("t");
        var parse = ParseFile.Import(doc.ToJsonString());
        Assert.Equal("SAM/WAR", parse.Source.Roster.JobLabel("Hasaya"));
        Assert.Equal("PLD/WAR", parse.Source.Roster.JobLabel("Tank"));
    }

    [Fact]
    public void An_export_is_named_for_its_owner_and_when_the_pull_began()
    {
        var began = new DateTimeOffset(2026, 7, 30, 21, 30, 45, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 7, 30, 21, 30, 45)));
        double ms = began.ToUnixTimeMilliseconds();

        Assert.Equal("Hasaya_parse_2026.07.30_2130.zerg", ParseFile.SuggestedName("Hasaya", ms));
        // Nothing a file name cannot hold, and nothing at all for no owner.
        Assert.Equal("Has-a_ya_parse_2026.07.30_2130.zerg", ParseFile.SuggestedName("Has-a_ya/..\\:*?", ms));
        Assert.Equal("parse_2026.07.30_2130.zerg", ParseFile.SuggestedName(null, ms));
        Assert.Equal("parse_2026.07.30_2130.zerg", ParseFile.SuggestedName("", ms));
    }

    [Fact]
    public void An_export_is_never_saved_as_an_event_file()
    {
        Assert.True(ParseFile.CanSaveAs(@"C:\parses\Hasaya_parse_2026.07.30_2130.zerg"));
        Assert.True(ParseFile.CanSaveAs(@"C:\parses\old.json"));
        Assert.False(ParseFile.CanSaveAs(@"C:\events\Hasaya_2026.07.30.jsonl"));
        Assert.False(ParseFile.CanSaveAs(@"C:\events\SNEAKY.JSONL"));
    }

    // -------------------------------------------------------------- import

    [Fact]
    public void An_import_counts_exactly_as_the_session_it_was_exported_from()
    {
        var live = Paused();
        var shown = Tracker.Of(ParseFile.Import(live.Export(40_000)!));

        // Counted long afterwards: its clock is the export's, not today's.
        var a = live.Count(Nobody, true, 40_000);
        var b = shown.Count(Nobody, true, 9_999_999);

        Assert.True(shown.Imported);
        Assert.Equal(12_000, b.Elapsed);
        Assert.Equal((a.Totals.Total, a.Elapsed, a.Healing.Total), (b.Totals.Total, b.Elapsed, b.Healing.Total));
        Assert.Equal(a.Totals.Actors.Select(x => (x.Name, x.Total, x.Dps)), b.Totals.Actors.Select(x => (x.Name, x.Total, x.Dps)));
        Assert.Equal(a.Events.Select(e => (e.T, e.Actor, e.Dmg)), b.Events.Select(e => (e.T, e.Actor, e.Dmg)));
        // The viewer's own filters apply to it.
        Assert.Equal(350, shown.Count(new HashSet<string> { "Hasaya" }, true).Totals.Total);
        Assert.Equal(450, shown.Count(Nobody, true).Totals.Total);
    }

    [Fact]
    public void An_imports_owner_is_the_exporters()
    {
        var shown = Tracker.Of(ParseFile.Import(Paused().Export(40_000)!));
        shown.Count(Nobody, true);

        Assert.Equal("Hasaya", shown.Reader.Roster.Owner);
        // Slot 0, though Tank swung first.
        Assert.Equal(0, shown.Cast.Slots["Hasaya"]);
        Assert.Equal(1, shown.Cast.Slots["Tank"]);
    }

    [Fact]
    public void An_import_is_a_finished_recording()
    {
        var shown = Tracker.Of(ParseFile.Import(Paused().Export(40_000)!));
        var before = shown.Count(Nobody, true);

        shown.Start(50_000);
        shown.Second(60_000);
        shown.TogglePause(70_000);
        shown.Cancel();
        shown.Follow("Other_2026.08.01.jsonl");
        shown.Feed([Lines.Hit(33, "Hasaya", 5000)]);

        var after = shown.Count(Nobody, true, 99_000);
        Assert.Equal((before.Totals.Total, before.Elapsed), (after.Totals.Total, after.Elapsed));
        Assert.Equal(32_000, shown.Session.PausedAt);
        Assert.Equal("Hasaya_2026.07.30.jsonl", shown.File);
        Assert.Equal(0, shown.Lines);
    }

    [Fact]
    public void An_import_exports_again_as_the_file_it_came_from()
    {
        var original = Paused().Export(40_000)!;
        var shown = Tracker.Of(ParseFile.Import(original));
        shown.Count(Nobody, true);

        Assert.True(shown.CanExport);
        var again = shown.Export(77_000)!;

        // The same document, but for when it was written.
        static string Undated(string text) => Regex.Replace(text, "\"exported\": \"[^\"]*\"", "\"exported\": \"\"");
        Assert.NotEqual(original, again);
        Assert.Equal(Undated(original), Undated(again));
    }

    [Fact]
    public void A_parse_without_a_heal_list_is_refused()
    {
        var t = Paused();
        var doc = JsonNode.Parse(ParseFile.Export(t.Reader, t.Session, now: 40_000))!.AsObject();
        doc.Remove("heals");

        var e = Assert.Throws<ParseImportException>(() => ParseFile.Import(doc.ToJsonString()));
        Assert.Equal(ImportError.NoEvents, e.Reason);
        // Whatever the reason, the player is told the one thing.
        Assert.Equal("Unable to load parse: invalid format, check VibeXI version.", e.Message);
    }

    [Fact]
    public void A_parse_with_no_healing_in_it_imports()
    {
        var t = new Tracker();
        t.Follow("Hasaya_2026.07.30.jsonl");
        t.Start(8_000);
        t.Feed([Lines.Hit(10, "Hasaya", 100), Lines.Hit(12, "Hasaya", 300)]);
        t.Count(Nobody, true, 20_000);
        t.TogglePause(20_000);

        var text = t.Export(20_000)!;
        Assert.Contains("\"heals\": []", text);

        var shown = Tracker.Of(ParseFile.Import(text)).Count(Nobody, true);
        Assert.Equal(400, shown.Totals.Total);
        Assert.Equal(0, shown.Healing.Total);
    }

    [Fact]
    public void An_export_has_no_manual_overrides()
    {
        var t = Paused();
        var doc = JsonNode.Parse(ParseFile.Export(t.Reader, t.Session, now: 40_000))!.AsObject();

        Assert.False(doc.ContainsKey("manual"));
        Assert.True(doc.ContainsKey("heals"));
    }

    // ------------------------------------------------------------- wording

    [Fact]
    public void An_import_says_which_day_it_began_and_holds_both_buttons_off()
    {
        var shown = Tracker.Of(ParseFile.Import(Paused().Export(40_000)!));
        var began = DateTimeOffset.FromUnixTimeMilliseconds(10_000).ToLocalTime();

        Assert.Equal("started " + began.ToString("yyyy'-'MM'-'dd HH':'mm':'ss", CultureInfo.InvariantCulture),
                     SessionText.Status(shown.Session, imported: true));
        Assert.Equal("started " + began.ToString("HH':'mm':'ss", CultureInfo.InvariantCulture), SessionText.Status(shown.Session));

        var view = SessionView.Of(shown.Session, imported: true);
        Assert.False(view.StartEnabled);
        Assert.False(view.SecondEnabled);
        Assert.Equal(StartLook.Locked, view.StartLook);
        Assert.Contains("Switch to the Parse tab", view.StartTip);
        Assert.Equal("saved parse — read only",SessionText.TotalNote(shown.Session, anyone: true, imported: true));
        Assert.Equal("Nothing to show in this parse", SessionText.Empty(shown.Session, imported: true));
    }

    // ---------------------------------------------------------------- head

    static ParseHead? HeadOf(string text) => ParseFile.Head(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)));

    [Fact]
    public void A_parses_head_says_what_its_import_says()
    {
        var text = Paused().Export(40_000)!;
        var parse = ParseFile.Import(text);
        var head = HeadOf(text)!;

        Assert.Equal("Hasaya", head.Owner);
        Assert.Equal(parse.Session.StartedAt, head.StartedAt);
        Assert.Equal(parse.Session.PausedAt, head.PausedAt);
        Assert.Equal(parse.Session.Elapsed(parse.Session.PausedAt), head.Length);
        Assert.Equal(parse.Source.Roster.Kinds.Count(k => k.Value == "player"), head.Party);
        // With a byte order mark, as an editor may save it.
        Assert.Equal(head, HeadOf("﻿" + text));
    }

    [Fact]
    public void A_saved_parses_head_is_read_from_its_first_kilobytes()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Parses", "MNK.zerg");
        var parse = ParseFile.Import(File.ReadAllText(path));
        var head = ParseFile.Head(path)!;

        Assert.Equal("Hasaya", head.Owner);
        Assert.Equal(3_336_000, head.Length);
        Assert.Equal(parse.Session.StartedAt, head.StartedAt);
        Assert.Equal(parse.Source.Roster.Kinds.Count(k => k.Value == "player"), head.Party);
    }

    [Fact]
    public void Anything_but_a_parse_this_Zerg_opens_has_no_head()
    {
        var text = Paused().Export(40_000)!;
        var doc = JsonNode.Parse(text)!.AsObject();

        Assert.Null(HeadOf(""));
        Assert.Null(HeadOf("not json"));
        Assert.Null(HeadOf("{\"kind\":\"meta\",\"t\":40,\"version\":\"2.0.0\"}\n{\"kind\":\"job\",\"t\":100,\"actor\":\"A\"}\n"));
        // Cut short before its records begin.
        Assert.Null(HeadOf(text[..text.IndexOf("\"jobs\"", StringComparison.Ordinal)]));
        // Another version's.
        doc["version"] = 1;
        Assert.Null(HeadOf(doc.ToJsonString()));
        doc["version"] = 3;
        Assert.Null(HeadOf(doc.ToJsonString()));
        doc["version"] = 2;
        Assert.NotNull(HeadOf(doc.ToJsonString()));
        // A clock still running is no parse Zerg wrote.
        doc["session"]!["pausedAt"] = null;
        Assert.Null(HeadOf(doc.ToJsonString()));
        // A head longer than any Zerg writes.
        var padded = JsonNode.Parse(text)!.AsObject();
        padded["file"] = new string('x', ParseFile.HeadReach);
        Assert.Null(HeadOf(padded.ToJsonString()));
        Assert.Null(ParseFile.Head(Path.Combine(Path.GetTempPath(), "zerg-tests", "gone.zerg")));
    }

    // ------------------------------------------------- the addon file's order

    static string Swing(double t, string actor, double dmg, double id) =>
        FormattableString.Invariant(
            $"{{\"t\":{t * 1000},\"seq\":1,\"use\":{(int)(t * 10)},\"kind\":\"melee\",\"actor\":\"{actor}\",\"actorKind\":\"player\",\"action\":\"Attack\",\"actionId\":0,\"target\":\"Tiger\",\"targetKind\":\"mob\",\"targetId\":{id},\"dmg\":{dmg},\"hit\":true,\"crit\":false,\"burst\":false,\"msg\":1}}");

    static string Killed(double t, double id) =>
        FormattableString.Invariant(
            $"{{\"kind\":\"death\",\"t\":{t * 1000},\"seq\":2,\"actor\":\"Hasaya\",\"actorKind\":\"player\",\"target\":\"Tiger\",\"targetKind\":\"mob\",\"targetId\":{id},\"msg\":6}}");

    static string Died(double t, string who) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{{\"kind\":\"death\",\"t\":{t * 1000},\"seq\":2,\"target\":\"{who}\",\"targetKind\":\"player\",\"msg\":97}}");

    /// <summary>A session armed at 8 s with a bit of everything: jobs, a
    /// heal, a support row, a kill, a healer who dies at 15 s and only cures
    /// after, a pause from 20 s to 30 s with a row inside it, and a row before
    /// the zero. Left running unless <paramref name="pause"/>.</summary>
    static Tracker Busy(bool pause)
    {
        var t = new Tracker();
        t.Follow("Hasaya_2026.07.30.jsonl");
        t.Feed([Lines.Job("Hasaya", "SAM", "WAR"), Lines.Hit(5, "Hasaya", 999)]);
        t.Start(8_000);
        t.Feed([Lines.Job("Mage", "WHM", "BLM", t: 9), Swing(10, "Hasaya", 100, 17195010), Lines.Heal(11, "Mage", 80, target: "Hasaya"),
                Lines.Hit(12, "Mage", 0, kind: "magic", action: "Protect", targetKind: "player", target: "Hasaya"),
                Swing(13, "Hasaya", 300, 17195010), Killed(14, 17195010), Died(15, "Mage"),
                Lines.Heal(18, "Mage", 120, target: "Hasaya")]);
        t.Count(Nobody, true, 20_000);
        t.TogglePause(20_000);
        t.Feed([Swing(25, "Hasaya", 777, 17195011)]);
        t.TogglePause(30_000);
        t.Feed([Swing(32, "Hasaya", 50, 17195011), Lines.Heal(33, "Mage", 60, target: "Hasaya")]);
        t.Count(Nobody, true, 40_000);
        if (pause) t.TogglePause(40_000);
        return t;
    }

    [Fact]
    public void An_opened_parse_reads_its_heals_where_the_addon_wrote_them()
    {
        var t = Busy(pause: true);
        var parse = ParseFile.Import(t.Export(40_000)!);
        var r = parse.Source;

        // The heals keep their place among the rows: the cure at 11 s
        // between the swings at 10 s and 13 s, the one at 18 s after the death.
        int Line(double at) => r.Heals.Single(h => h.T == at).Line;
        Assert.InRange(Line(11_000), r.Events[0].Line + 1, r.Events[1].Line - 1);
        Assert.True(Line(18_000) > r.Deaths.Single(d => d.TargetKind == "player").Line);

        // So the healer who died acts again at their next cure, as live, and
        // not at the first cure in the parse (which came before they died).
        var live = Kills.Count(t.Reader, t.Session).Deaths.Single();
        var opened = Kills.Count(r, parse.Session).Deaths.Single();
        Assert.Equal(("Mage", parse.Session.At(18_000)), (opened.Name, opened.Next));
        Assert.Equal(live, opened);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_held_copy_is_what_its_snapshot_reads_back(bool paused)
    {
        var t = Busy(paused);
        const double now = 41_000;
        var read = ParseFile.Import(CompareSheet.Snapshot(t.Reader, t.Session, t.File, now)!);
        var held = CompareSheet.Held(t.Reader, t.Session, t.File, now)!;
        Same(read, held, now);
    }

    [Fact]
    public void A_held_copy_of_a_real_parse_is_what_its_snapshot_reads_back()
    {
        var saved = ParseFile.Import(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Parses", "MNK.zerg")));
        var s = saved.Session;
        double now = s.PausedAt!.Value;
        var read = ParseFile.Import(CompareSheet.Snapshot(saved.Source, s, saved.File, now)!);
        var held = CompareSheet.Held(saved.Source, s, saved.File, now)!;
        Same(read, held, now);
    }

    /// <summary>Two runs that hold the same thing: written out, they are the
    /// same text, and measured, the same figures.</summary>
    static void Same(ImportedParse read, ImportedParse held, double now)
    {
        Assert.Equal(ParseFile.Export(read.Source, read.Session, file: read.File, now: now),
                     ParseFile.Export(held.Source, held.Session, file: held.File, now: now));
        Assert.Equal((read.Session.ArmedAt, read.Session.StartedAt, read.Session.PausedAt, read.Session.EndedAt),
                     (held.Session.ArmedAt, held.Session.StartedAt, held.Session.PausedAt, held.Session.EndedAt));
        Assert.Equal(read.Session.Spans, held.Session.Spans);
        Assert.Equal((read.File, read.Exported, read.Skipped), (held.File, held.Exported, held.Skipped));

        var (a, b) = (Compare.Measure(read), Compare.Measure(held));
        Assert.Equal((a.Duration, a.Total, a.Dps, a.Accuracy, a.WsTotal, a.ScTotal, a.Characters),
                     (b.Duration, b.Total, b.Dps, b.Accuracy, b.WsTotal, b.ScTotal, b.Characters));
        Assert.Equal(a.Agg.Actors.Select(x => (x.Name, x.Total)), b.Agg.Actors.Select(x => (x.Name, x.Total)));
        Assert.Equal((a.Heal.Total, a.Heal.Casts, a.Heal.Mp, a.Heal.Overcure, a.Heal.Lines),
                     (b.Heal.Total, b.Heal.Casts, b.Heal.Mp, b.Heal.Overcure, b.Heal.Lines));
        Assert.Equal(a.Kills.Fights.Select(f => (f.Named, f.At, f.Length, f.Damage)),
                     b.Kills.Fights.Select(f => (f.Named, f.At, f.Length, f.Damage)));
        Assert.Equal(a.Kills.Deaths, b.Kills.Deaths);
        Assert.Equal((a.Support.Casts, a.Enfeebles.Casts), (b.Support.Casts, b.Enfeebles.Casts));
    }
}
