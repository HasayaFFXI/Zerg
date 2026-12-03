using System.Globalization;

namespace Zerg.Core.Tests;

/// <summary>
/// What Compare gained to stand level with the Parse tab: everyone listed
/// while some are isolated, the healing filters (each side's filters cut
/// that side alone), a character's targets, Heals three deep, Support,
/// the drill-down's table of figures and the Timeline's lanes.
/// </summary>
public class CompareCatchUpTests
{
    static readonly HashSet<string> Nobody = [];

    static ImportedParse Run(double end, params string[] lines)
    {
        var t = new Tracker();
        t.Follow("Hasaya_2026.07.30.jsonl");
        t.Start(0);
        t.Feed(lines);
        t.Count(Nobody, true, end * 1000);
        return ParseFile.Import(CompareSheet.Snapshot(t.Reader, t.Session, t.File, end * 1000)!);
    }

    static CompareSheet Sheet(ImportedParse a, ImportedParse b, CompareOptions? o = null) => CompareSheet.Of(a, b, o);

    static string Buff(double t, string actor, string action, string target, int use, bool hit = true) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{{\"t\":{t * 1000},\"seq\":1,\"use\":{use},\"kind\":\"magic\",\"actor\":\"{actor}\",\"actorKind\":\"player\"," +
            $"\"action\":\"{action}\",\"actionId\":46,\"target\":\"{target}\",\"targetKind\":\"player\",\"dmg\":0," +
            $"\"hit\":{(hit ? "true" : "false")},\"crit\":false,\"burst\":false,\"msg\":75}}");

    /// <summary>Two damage dealers on two monsters, two healers on two people.</summary>
    static ImportedParse Party() => Run(60,
        Lines.Hit(10, "Hasaya", 300, target: "Kirin"), Lines.Hit(11, "Hasaya", 100, target: "Byakko"),
        Lines.Hit(12, "Other", 200, target: "Kirin"),
        Lines.Heal(13, "Mage", 500, target: "Hasaya"), Lines.Heal(14, "Mage", 200, target: "Other"),
        Lines.Heal(15, "Cleric", 100, action: "Cure III", target: "Hasaya"),
        Lines.Hit(20, "Hasaya", 100, target: "Kirin"));

    // ------------------------------------------- each side's filters, its own

    [Fact]
    public void Isolating_a_character_cuts_the_damage_and_not_the_healing()
    {
        var run = Party();
        var s = Sheet(run, run, new CompareOptions { Characters = new HashSet<string> { "Hasaya" } });

        Assert.Equal(500, s.A.Total);
        Assert.Equal(800, s.A.Heal.Total);
        // The Overview still lists everyone, as the Damage section's does.
        Assert.Equal(["Hasaya", "Other"], s.Characters.Select(c => c.Key).Order());
    }

    [Fact]
    public void The_healing_filters_cut_the_healing_and_not_the_damage()
    {
        var run = Party();
        var casters = Sheet(run, run, new CompareOptions { Healers = new HashSet<string> { "Mage" } });
        Assert.Equal((700d, 700d), (casters.A.Heal.Total, casters.A.Total));
        // Every caster is still listed beside the one isolated.
        Assert.Equal(["Cleric", "Mage"], casters.Healers.Select(h => h.Key).Order());

        var healed = Sheet(run, run, new CompareOptions { HealTargets = new HashSet<string> { "Hasaya" } });
        Assert.Equal(600, healed.A.Heal.Total);

        var spells = Sheet(run, run, new CompareOptions { Spells = new HashSet<string> { "Cure III" } });
        Assert.Equal(100, spells.A.Heal.Total);
        Assert.Equal(700, spells.A.Total);
    }

    // ---------------------------------------------------------- second levels

    [Fact]
    public void A_character_opens_to_their_targets()
    {
        var run = Party();
        var s = Sheet(run, run);
        var targets = s.TargetsOf("Hasaya");

        Assert.Equal(["Kirin", "Byakko"], targets.Select(t => t.Key));
        Assert.Equal("400", targets[0]["damage"].B);
    }

    [Fact]
    public void Heals_are_three_deep_by_each_tab()
    {
        var run = Party();
        var s = Sheet(run, run);

        var mage = s.HealTree(CompareSheet.HealsBySpell).First(n => n.Line.Key == "Mage");
        var cure = Assert.Single(mage.Under);
        Assert.Equal("Cure IV", cure.Line.Key);
        Assert.Equal(["Hasaya", "Other"], cure.Under.Select(n => n.Line.Key));

        var byCaster = s.HealTree(CompareSheet.HealsByCaster).First(n => n.Line.Key == "Mage");
        Assert.Equal(["Hasaya", "Other"], byCaster.Under.Select(n => n.Line.Key));
        Assert.Equal("Cure IV", Assert.Single(byCaster.Under[0].Under).Line.Key);

        var hasaya = s.HealTree(CompareSheet.HealsByTarget).First(n => n.Line.Key == "Hasaya");
        Assert.Equal(["Mage", "Cleric"], hasaya.Under.Select(n => n.Line.Key));
        Assert.Equal("Cure III", Assert.Single(hasaya.Under[1].Under).Line.Key);
    }

    // ------------------------------------------------------------- columns

    [Fact]
    public void The_new_columns_colour_the_way_the_Parse_tab_reads_them()
    {
        Assert.Equal(-1, CompareSheet.Better("cactions", "misses"));
        Assert.Equal(0, CompareSheet.Better("cactions", "min"));
        Assert.Equal(0, CompareSheet.Better("chbars", "petHealing"));
        Assert.Equal(0, CompareSheet.Better("csupport", "casts"));
        Assert.Equal(1, CompareSheet.Better("csupport", "hitRate"));
    }

    [Fact]
    public void An_action_has_its_misses_and_least_hit()
    {
        var a = Run(30, Lines.Hit(10, "Hasaya", 300), Lines.Hit(11, "Hasaya", 0, hit: false), Lines.Hit(12, "Hasaya", 100));
        var b = Run(30, Lines.Hit(10, "Hasaya", 300), Lines.Hit(12, "Hasaya", 200));
        var attack = Sheet(a, b).Actions.Single().Lines.Single();

        Assert.Equal(("1", "0"), (attack["misses"].A, attack["misses"].B));
        Assert.Equal(ChangeTone.Better, attack["misses"].Change.Tone);
        Assert.Equal(("100", "200"), (attack["min"].A, attack["min"].B));
        // One hit: never coloured.
        Assert.Equal(ChangeTone.Flat, attack["min"].Change.Tone);
    }

    // --------------------------------------------------------------- Support

    [Fact]
    public void Support_is_compared_caster_by_buff_by_person()
    {
        var a = Run(60, Lines.Hit(10, "Hasaya", 100),
                        Buff(11, "Mage", "Protectra", "Hasaya", 900), Buff(11, "Mage", "Protectra", "Other", 900, hit: false));
        var b = Run(60, Lines.Hit(10, "Hasaya", 100),
                        Buff(11, "Mage", "Protectra", "Hasaya", 901), Buff(11, "Mage", "Protectra", "Other", 901));
        var s = Sheet(a, b);

        var mage = Assert.Single(s.SupportTree(enfeebles: false));
        Assert.Equal(("1", "1"), (mage.Line["casts"].A, mage.Line["casts"].B));
        Assert.Equal(("50.0%", "100.0%"), (mage.Line["hitRate"].A, mage.Line["hitRate"].B));
        Assert.Equal(ChangeTone.Better, mage.Line["hitRate"].Change.Tone);
        // Counts are never coloured.
        Assert.Equal(("1", "2", ChangeTone.Flat), (mage.Line["hits"].A, mage.Line["hits"].B, mage.Line["hits"].Change.Tone));
        var protectra = Assert.Single(mage.Under);
        Assert.Equal(["Hasaya", "Other"], protectra.Under.Select(n => n.Line.Key).Order());
        Assert.Empty(s.SupportTree(enfeebles: true));
    }

    // ------------------------------------------------------------ drill-down

    [Fact]
    public void The_drill_down_has_the_table_of_figures()
    {
        var a = Run(30, Lines.Hit(10, "Hasaya", 300), Lines.Hit(12, "Hasaya", 100));
        var b = Run(30, Lines.Hit(10, "Hasaya", 400), Lines.Hit(12, "Hasaya", 200));
        var d = Sheet(a, b).Drill(new CrossPair("Hasaya", "Attack", "Hasaya", "Attack"), healing: false);

        Assert.Equal(["Hits", "Accuracy", "Min", "Median", "Average", "90th pct", "Max", "Std dev"],
                     d.Spread.Lines.Select(l => l.Label));
        var avg = d.Spread.Lines.Single(l => l.Label == "Average");
        Assert.Equal(("200", "300", ChangeTone.Better), (avg.A, avg.B, avg.Change.Tone));
    }

    [Fact]
    public void Nothing_of_a_heal_is_coloured_in_the_drill_down()
    {
        var a = Run(30, Lines.Hit(5, "Hasaya", 10), Lines.Heal(10, "Mage", 300), Lines.Heal(12, "Mage", 100));
        var b = Run(30, Lines.Hit(5, "Hasaya", 10), Lines.Heal(10, "Mage", 500), Lines.Heal(12, "Mage", 400));
        var d = Sheet(a, b).Drill(new CrossPair("Mage", "Cure IV", "Mage", "Cure IV"), healing: true);

        Assert.NotEmpty(d.Spread.Lines);
        Assert.All(d.Spread.Lines, l => Assert.DoesNotContain(l.Change.Tone, new[] { ChangeTone.Better, ChangeTone.Worse }));
    }

    [Fact]
    public void A_heal_on_one_person_drills_down_on_what_reached_them()
    {
        var run = Party();
        var s = Sheet(run, run);
        string Figure(CompareDrill d, string key) => d.Figures.Single(f => f.Key == key).Cell.B;

        var whole = s.Drill(new CrossPair("Mage", "Cure IV", "Mage", "Cure IV"), healing: true);
        Assert.Equal(("2", "350"), (Figure(whole, "hits"), Figure(whole, "avg")));

        var on = new CrossPair("Mage", "Cure IV", "Mage", "Cure IV", On: "Hasaya");
        var hasaya = s.Drill(on, healing: true);
        Assert.Equal(("1", "500"), (Figure(hasaya, "hits"), Figure(hasaya, "avg")));
        // The person is the pair's, swapped or not, and part of its key.
        Assert.Equal("Hasaya", on.Swapped.On);
        Assert.NotEqual(on.Key, (on with { On = null }).Key);
    }

    // -------------------------------------------------------- Timeline lanes

    [Fact]
    public void A_lane_reads_to_its_column_s_figure_on_the_running_total_s_clock()
    {
        var a = Run(60, Lines.Hit(10, "Hasaya", 100), Lines.Hit(14, "Hasaya", 100), Lines.Hit(25, "Hasaya", 100));
        var s = Sheet(a, a);
        var p = s.DamagePace;

        // The running total counted by the Plot's rules is the chart's own line.
        var total = Compare.Lane(s.A, PlotStat.Total, 0, p, healing: false);
        for (int i = 0; i < p.Times.Length; i++)
            Assert.Equal(double.IsFinite(p.A[i]), double.IsFinite(total[i]));
        Assert.Equal(p.A.Where(double.IsFinite), total.Where(double.IsFinite));

        // DPS to date ends on the run's damage over its clock from the first hit.
        var dps = Compare.Lane(s.A, PlotStat.Of("dps", false)!, 0, p, healing: false);
        Assert.Equal(300 / 50.0, dps.Where(double.IsFinite).Last(), 6);
    }

    [Fact]
    public void The_shorter_run_s_rate_lane_ends_on_its_own_clock_not_the_next_sample_s()
    {
        // A ends 52.4 s after its first hit; B runs on for 2,000 s, so the
        // chart's samples are seconds apart and none falls on A's end.
        var a = Run(62.4, Lines.Hit(10, "Hasaya", 100), Lines.Hit(14, "Hasaya", 100), Lines.Hit(25, "Hasaya", 100));
        var b = Run(2010, Lines.Hit(10, "Hasaya", 100), Lines.Hit(2000, "Hasaya", 100));
        var s = Sheet(a, b);
        var p = s.DamagePace;
        Assert.True(p.Step > 1000);
        Assert.DoesNotContain(52400.0, p.Times);

        var dps = Compare.Lane(s.A, PlotStat.Of("dps", false)!, 0, p, healing: false);
        Assert.Equal(300 / 52.4, dps.Where(double.IsFinite).Last(), 6);
        var total = Compare.Lane(s.A, PlotStat.Total, 0, p, healing: false);
        Assert.Equal(300, total.Where(double.IsFinite).Last());
    }

    [Fact]
    public void A_healing_lane_is_drawn_from_the_heals_the_chart_is()
    {
        var a = Run(60, Lines.Hit(10, "Hasaya", 100), Lines.Heal(12, "Mage", 300), Lines.Heal(20, "Mage", 500));
        var s = Sheet(a, a);
        var casts = Compare.Lane(s.A, PlotStat.Of("casts", true)!, 0, s.HealPace, healing: true);
        var total = Compare.Lane(s.A, PlotStat.HealTotal, 0, s.HealPace, healing: true);

        Assert.Equal(800, total.Where(double.IsFinite).Last());
        // Two casts over the 50 s from the first hit: 2.4 a minute.
        Assert.Equal(2.4, casts.Where(double.IsFinite).Last(), 6);
    }
}
