using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HeroLinesTests
{
    private const string Table = "<root><language id=\"english\">"
        + "<entry id=\"leper+str_afflicted_selfish\"><![CDATA[Alms!]]></entry>\n<entry id=\"leper+str_afflicted_selfish\"><![CDATA[ Mine. ]]></entry>"
        + "<entry id=\"str_afflicted_selfish\"><![CDATA[Me first.]]></entry><entry id=\"str_bark_torch_0\"><![CDATA[So dark...]]></entry>"
        + "<entry id=\"str_ignore_command_abusive\"><![CDATA[NOT VALID<--ERROR in ACTOUT LOGIC]]></entry><entry id=\"hero_name\"><![CDATA[Baldwin]]></entry>"
        + "</language><language id=\"french\"><entry id=\"str_bark_torch_0\"><![CDATA[Il fait noir...]]></entry></language></root>";

    [Fact]
    public void A_class_has_its_own_lines_and_the_others_share_theirs()
    {
        var lines = new HeroLines();
        lines.Read(Table);
        Assert.Equal(4, lines.Count);
        Assert.Contains(lines.Pick("leper", "afflicted", "selfish", new Rng(1)), new[] { "Alms!", "Mine." });
        Assert.Equal("Me first.", lines.Pick("vestal", "afflicted", "selfish", new Rng(1)));
        Assert.Equal("So dark...", lines.Pick("vestal", "bark_torch_0", null, new Rng(1)));
        Assert.Equal("So dark...", lines.Pick("vestal", "bark_torch_0", "selfish", new Rng(1)));
        Assert.Null(lines.Pick("vestal", "ignore_command", "abusive", new Rng(1)));
    }

    [Fact]
    public void Every_hero_of_the_mod_says_something_to_every_verdict()
    {
        var dd1 = Dd1TestInstall.Find();
        var lines = HeroLines.Load(dd1);
        var rules = ResolveStress.Load(dd1, Core.Campaign.Dd1Campaign.Load(dd1).Rules);
        string[] classes = { "abomination", "bounty_hunter", "crusader", "duelist", "flagellant", "grave_robber", "hellion", "highwayman", "jester",
            "leper", "man_at_arms", "occultist", "plague_doctor", "runaway", "shieldbreaker", "sir_vilhelm", "vestal" };
        // The Flagellant knows no other affliction than his rapture (DD2's Toxic here).
        var silent = from c in classes from trait in rules.Traits.Where(t => t.Generated)
            where c != "flagellant" || trait.Virtuous
            where lines.Pick(c, trait.Virtuous ? "virtued" : "afflicted", trait.Id, new Rng(3)) == null
            select c + " " + trait.Id;
        Assert.Empty(silent);
        Assert.NotNull(lines.Pick("flagellant", "afflicted", "berserk", new Rng(3)));
        var alike = classes.Where(c => c != "flagellant" && lines.Pick(c, "afflicted", "paranoid", new Rng(3)) == lines.Pick("nobody", "afflicted", "paranoid", new Rng(3)));
        Assert.Empty(alike);   // nobody makes do with the shared lines there
    }

    private static readonly string[] Heroes = { "abomination", "bounty_hunter", "crusader", "duelist", "flagellant", "grave_robber", "hellion", "highwayman",
        "jester", "leper", "man_at_arms", "occultist", "plague_doctor", "runaway", "shieldbreaker", "sir_vilhelm", "vestal" };

    [Fact]
    public void Dd2s_words_for_the_same_moments_join_dd1s()
    {
        var lines = new HeroLines();
        lines.Add("str_bark_bleeddot", "It won't close!");
        lines.ReadDd2("\uFEFFbark_dot_bleed+leper=My blood <i>flows</i> yet.\r\nbark_dot_bleed=Ah!\nbark_dot_burn=It burns!\n"
            + "bark_dot_blight=Back to the coach!\nbark_stall=\nbark_route_node=This way.\n");
        Assert.Equal(4, lines.Count);
        var leper = Enumerable.Range(0, 60).Select(i => lines.Pick("leper", "bark_bleeddot", null, new Rng(i))).Distinct().ToList();
        Assert.Contains("My blood flows yet.", leper);
        Assert.Contains("It won't close!", leper);   // one line of their own is not enough for a whole expedition
        Assert.Equal("It burns!", lines.Pick("vestal", "bark_firedot", null, new Rng(1)));
        Assert.Null(lines.Pick("vestal", "bark_poisondot", null, new Rng(1)));
    }

    [Fact]
    public void Every_hero_of_the_mod_has_words_for_whatever_their_resolve_makes_them_do()
    {
        var dd1 = Dd1TestInstall.Find();
        var lines = HeroLines.Load(dd1);
        var rules = ResolveStress.Load(dd1, Core.Campaign.Dd1Campaign.Load(dd1).Rules);
        string[] Words(ResolveTrait trait, ResolveAct act) => act.Id != "change_pos" ? new[] { act.Id }
            : Enumerable.Range(0, 20).Select(i => act.MovesBack(new Rng(i)) ? "change_pos_back" : "change_pos_fwd").Distinct().ToArray();
        var silent = from trait in rules.Traits.Where(t => t.Generated)
            from act in trait.Acts.Where(a => a.Chance > 0 && a.Id != "nothing").Concat(trait.Reactions.Values.Where(r => r.Chance > 0))
            from hero in Heroes.Where(h => h != "flagellant")   // DD2's Toxic does none of it
            from words in Words(trait, act).Append("heart_attack")
            where lines.Pick(hero, words, trait.Id, new Rng(3)) == null
            select $"{hero} {trait.Id} {words}";
        Assert.Empty(silent.Distinct());
    }

    [Fact]
    public void Every_hero_of_the_mod_has_words_for_the_road_the_fire_and_a_fight()
    {
        var lines = HeroLines.Load(Dd1TestInstall.Find(), System.IO.Path.Combine(Dd2TestInstall.StreamingAssets(), "Localization", "Sources"));
        string[] occasions = { "bark_startmoving", "bark_stopmoving", "bark_backingup", "bark_torch_0", "bark_torch_1", "bark_torch_2",
            "bark_increasingstress", "bark_bigwound", "bark_bigwound_ally", "bark_deathsdoor", "bark_deathsdoor_ally", "bark_deathsdoorsurvive",
            "bark_deathsdoorsurvive_ally", "bark_bleeddot", "bark_poisondot", "bark_firedot", "bark_stressdot", "combat_wastingtime", "combat_knockback",
            "critbyhero", "bark_curiobad", "bark_curiomeh", "bark_curiogood", "night_ambush_bark_0", "night_ambush_bark_1", "night_ambush_bark_2",
            "night_ambush_bark_3", "bark_hp_selflow", "bark_hp_selfhigh", "bark_stress_selfhigh", "bark_stress_selflow", "bark_party_great_condition",
            "bark_party_poor_condition", "bark_hp_partyhigh", "bark_hp_partylow", "bark_stress_partylow", "bark_stress_partyhigh", "bark_firewood_low",
            "bark_firewood_high", "bark_provisions_low", "bark_provisions_high", "bark_companionship", "monster_attack_unholy_smite",
            "monster_attack_unholy_judgement", "monster_attack_unholy_curse", "monster_attack_obliterate_enraged", "monster_attack_light_fuse",
            "monster_attack_prophet_mark" };
        Assert.Empty(from hero in Heroes from occasion in occasions where lines.Pick(hero, occasion, null, new Rng(3)) == null select hero + " " + occasion);
        // Sir Vilhelm speaks in his own voice where neither game has one for him.
        var vilhelm = Enumerable.Range(0, 40).Select(i => lines.Pick("sir_vilhelm", "ignore_command", "selfish", new Rng(i))).ToList();
        Assert.True(vilhelm.Count(l => l is "No." or "That order dies here." or "My blade stays where it is.") > 15);
    }

    [Fact]
    public void In_the_hamlet_everybody_has_words_for_their_stress_their_affliction_and_their_pastime()
    {
        var dd1 = Dd1TestInstall.Find();
        var lines = HeroLines.Load(dd1);
        string[] occasions = new[] { "low_stress", "medium_stress", "high_stress", "fearful", "selfish", "paranoid", "masochistic", "irrational", "depressed", "abusive",
            "bar", "gambling", "brothel", "meditation", "prayer", "flagellation", "treatment", "disease_treatment" };
        var silent = from c in Heroes from o in occasions where lines.Pick(c, "roster_list_" + o + "_bark", null, new Rng(4)) == null select c + " " + o;
        Assert.Empty(silent);
        Assert.Empty(Heroes.Where(c => lines.Pick(c, Core.Campaign.Town.RosterTalk.OfTheRecruit, null, new Rng(4)) == null));
    }

    [Fact]
    public void The_list_speaks_of_what_is_on_a_heros_mind()
    {
        var calm = new Core.Campaign.HeroRecord { Id = "a", ClassId = "leper", Stress = 1f };
        var broken = new Core.Campaign.HeroRecord { Id = "b", ClassId = "vestal", Stress = 9f, Resolve = new ResolveState { TraitId = "paranoid" } };
        var busy = new Core.Campaign.HeroRecord { Id = "c", ClassId = "jester", Stress = 5f, Activity = "tavern.bar" };
        var gone = new Core.Campaign.HeroRecord { Id = "d", ClassId = "jester", Stress = 9f, MissingWeeks = 2 };
        var seen = new[] { calm, broken, busy, gone };
        for (int seed = 0; seed < 40; seed++)
        {
            var matters = Core.Campaign.Town.RosterTalk.Next(seen, new Rng(seed)).Select(m => m.Hero.Id + " " + m.Occasion).ToList();
            Assert.Equal(new[] { "a roster_list_low_stress_bark", "b roster_list_high_stress_bark", "b roster_list_paranoid_bark", "c roster_list_bar_bark",
                "c roster_list_medium_stress_bark" }, matters.OrderBy(m => m, System.StringComparer.Ordinal));
        }
        Assert.Empty(Core.Campaign.Town.RosterTalk.Next(new[] { gone }, new Rng(1)));
        var first = Enumerable.Range(0, 40).Select(i => Core.Campaign.Town.RosterTalk.Next(seen, new Rng(i)).First().Occasion).Distinct();
        Assert.Equal(5, first.Count());
    }
}
