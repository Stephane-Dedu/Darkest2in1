using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HeroTalkTests
{
    [Theory]
    [InlineData(76, 74, null)]
    [InlineData(51, 50, "bark_torch_0")]
    [InlineData(50, 49, null)]
    [InlineData(26, 25, "bark_torch_1")]
    [InlineData(1, 0, "bark_torch_2")]
    [InlineData(100, 0, "bark_torch_2")]   // one word for the worst of it
    [InlineData(20, 80, null)]
    public void The_dark_is_remarked_on_when_a_step_is_reached(float before, float after, string said) =>
        Assert.Equal(said, HeroTalk.OfTheDark(before, after));

    [Fact]
    public void Stress_and_wounds_are_remarked_on_when_a_mark_is_passed()
    {
        Assert.True(HeroTalk.StressMounts(45, 60));
        Assert.True(HeroTalk.StressMounts(74, 76));
        Assert.False(HeroTalk.StressMounts(51, 74));
        Assert.False(HeroTalk.StressMounts(60, 45));
        Assert.True(HeroTalk.BadlyWounded(.5f, .2f));
        Assert.False(HeroTalk.BadlyWounded(.2f, .1f));
        Assert.False(HeroTalk.BadlyWounded(.1f, .8f));
    }

    [Fact]
    public void A_bosss_skill_is_known_by_either_games_name()
    {
        Assert.Equal("monster_attack_light_fuse", HeroTalk.OfTheSkill("light_fuse"));
        Assert.Equal("monster_attack_light_fuse", HeroTalk.OfTheSkill("dd3_brigand_cannon_light_fuse"));
        Assert.Null(HeroTalk.OfTheSkill("bash"));
        Assert.Null(HeroTalk.OfTheSkill(null));
    }

    private static HeroTalk.Camper Camper(string hero, float life = .5f, float stress = 50, string affliction = null) =>
        new() { Hero = hero, Life = life, Stress = stress, Affliction = affliction };

    [Fact]
    public void Round_the_fire_each_speaks_of_how_they_fare()
    {
        var party = new[] { Camper("a", life: .1f), Camper("b", life: 1f), Camper("c", stress: 90), Camper("d", stress: 5) };
        var said = HeroTalk.RoundTheFire(party, firewood: 0, food: 2, chance: 1f, new Rng(1));
        HeroTalk.Remarked Of(string occasion) => said.Single(s => s.Occasion == occasion);
        Assert.Equal(("a", "Stress 1"), (Of("bark_hp_selflow").Hero, Of("bark_hp_selflow").Effect));
        Assert.Equal(("b", null), (Of("bark_hp_selfhigh").Hero, Of("bark_hp_selfhigh").Effect));
        Assert.Equal(("c", "BarkStress"), (Of("bark_stress_selfhigh").Hero, Of("bark_stress_selfhigh").Effect));
        Assert.Equal(("d", null), (Of("bark_stress_selflow").Hero, Of("bark_stress_selflow").Effect));
        Assert.Contains(said, s => s.Occasion == "bark_firewood_low");
        Assert.Contains(said, s => s.Occasion == "bark_provisions_low");
        Assert.DoesNotContain(said, s => s.Occasion is "bark_firewood_high" or "bark_provisions_high" or "bark_companionship");
    }

    [Fact]
    public void The_same_is_not_said_twice_and_a_quiet_fire_has_company()
    {
        var well = Enumerable.Range(0, 4).Select(i => Camper("h" + i, life: 1f, stress: 0)).ToArray();
        for (int seed = 0; seed < 50; seed++)
        {
            var said = HeroTalk.RoundTheFire(well, 1, 8, .5f, new Rng(seed));
            Assert.Equal(said.Count, said.Select(s => s.Occasion).Distinct().Count());
            Assert.True(said.Count >= 3 || said.Any(s => s.Occasion == "bark_companionship"));
        }
        Assert.Contains(HeroTalk.RoundTheFire(well, 1, 8, 1f, new Rng(1)), s => s.Occasion == "bark_party_great_condition");
        Assert.Equal("bark_companionship", HeroTalk.RoundTheFire(well, 1, 8, 0f, new Rng(1)).Single().Occasion);
        Assert.Empty(HeroTalk.RoundTheFire(new HeroTalk.Camper[0], 0, 0, 1f, new Rng(1)));
    }

    [Fact]
    public void The_afflicted_dishearten_the_camp()
    {
        var party = new[] { Camper("a", affliction: "paranoid", stress: 120), Camper("b") };
        var dark = Enumerable.Range(0, 200).Select(seed => HeroTalk.RoundTheFire(party, 1, 8, .5f, new Rng(seed)))
            .Select(said => said.FirstOrDefault(s => s.Occasion == "bark_stress_camp")).ToList();
        Assert.InRange(dark.Count(d => d != null), 70, 130);   // one time in two
        Assert.All(dark.Where(d => d != null), d => Assert.Equal(("a", "paranoid", "BarkStress"), (d.Hero, d.Trait, d.Effect)));
    }

    private static (Crawl, FakeParty) Camped()
    {
        var install = Dd1TestInstall.Find();
        var dd1 = Dd1Campaign.Load(install);
        var state = new ExpeditionState
        {
            Quest = new QuestOffer { Dungeon = "crypts", Type = "explore", Length = 1, Difficulty = 1 }, Seed = 3,
            Map = MapGenerator.Generate(dd1.MapGen.Find("crypts", "short", "explore"), 3, dd1.Props("crypts")), Party = { "a", "b", "c", "d" },
        };
        state.Pack.Add(Supply.Firewood, 1);
        state.Pack.Add(Supply.Food, 8);
        var party = new FakeParty("a", "b", "c", "d");
        var crawl = new Crawl(state, CrawlRules.FromDd1(dd1.Rules), party, CrawlContent.Load(install));
        crawl.Begin();
        return (crawl, party);
    }

    [Fact]
    public void The_party_talks_once_a_camp_and_what_it_hears_weighs_on_it()
    {
        var (crawl, party) = Camped();
        Assert.Empty(crawl.TalkRoundTheFire(new[] { Camper("a") }));   // no camp, no fire
        crawl.MakeCamp();
        Assert.True(crawl.EatMeal(Meal.Full));
        Assert.NotEmpty(crawl.TalkRoundTheFire(new[] { Camper("a", life: 1f, stress: 0) }));
        Assert.Empty(crawl.TalkRoundTheFire(new[] { Camper("a", life: 1f, stress: 0) }));
        var before = party.Stress.ToDictionary(p => p.Key, p => p.Value);
        crawl.Hear(null);
        Assert.Equal(before, party.Stress);
        crawl.Hear("BarkStress");
        Assert.All(before, b => Assert.True(party.Stress[b.Key] > b.Value));
        crawl.BreakCamp();
        Assert.Null(crawl.State.Camp);
    }

    [Fact]
    public void The_chances_are_dd1s()
    {
        var rules = CrawlRules.FromDd1(Dd1Campaign.Load(Dd1TestInstall.Find()).Rules);
        Assert.Equal(.5f, rules.TalkChance);
        Assert.Equal(HeroTalk.Crit, rules.CritTalkChance);
    }
}

public class TalkTurnsTests
{
    private static Speech Line(string line, bool act = false, float patience = 4f, System.Action said = null) =>
        new() { Hero = line, Line = line, Act = act, Patience = patience, Said = said };

    [Fact]
    public void One_speaks_at_a_time_and_the_letters_come_one_by_one()
    {
        var turns = new TalkTurns();
        bool heard = false;
        turns.Ask(Line(new string('a', 40), said: () => heard = true));
        turns.Ask(Line("b"));
        Assert.False(turns.Tick(0f, free: false));   // nobody can be seen
        Assert.Null(turns.Now);
        Assert.True(turns.Tick(0f, free: true));
        Assert.True(heard);
        Assert.Equal('a', turns.Now.Line[0]);
        Assert.Equal(1, turns.Letters);
        turns.Tick(.61f, true);
        Assert.InRange(turns.Letters, 20, 22);
        Assert.Equal(1f, turns.Shown);
        Assert.False(turns.Tick(TalkTurns.Stands(40) - .61f, true));   // it stands .06 s a letter, then fades
        Assert.NotNull(turns.Now);
        Assert.False(turns.Tick(TalkTurns.Out + .01f, true));
        Assert.Null(turns.Now);
        Assert.True(turns.Tick(TalkTurns.Between + .01f, true));
        Assert.Equal("b", turns.Now.Line);
    }

    [Fact]
    public void Who_waits_too_long_says_nothing()
    {
        var turns = new TalkTurns();
        turns.Ask(Line("short", patience: 1f));
        turns.Ask(Line("long", patience: float.MaxValue));
        for (int i = 0; i < 12; i++) turns.Tick(.1f, free: false);
        Assert.True(turns.Tick(0f, true));
        Assert.Equal("long", turns.Now.Line);
        turns.Hurry();
        turns.Tick(TalkTurns.Out + .01f, true);
        Assert.True(turns.Silent);
    }

    [Fact]
    public void An_act_goes_first_and_a_fight_waits_for_it()
    {
        var turns = new TalkTurns();
        for (int i = 0; i < 6; i++) turns.Ask(Line("remark" + i));   // a crowd: the oldest are let go
        turns.Ask(Line("No.", act: true));
        turns.Ask(Line("Never.", act: true));
        Assert.True(turns.Holds);
        turns.Tick(0f, true);
        Assert.Equal("No.", turns.Now.Line);
        Assert.True(turns.Holds);
        turns.Tick(1.21f, true);
        turns.Tick(.21f, true);
        Assert.Equal("Never.", turns.Now.Line);
        turns.Tick(1.01f, true);   // both have been said
        Assert.False(turns.Holds);
        turns.Clear();
        Assert.True(turns.Silent);
        Assert.False(turns.Holds);
    }

    [Fact]
    public void A_remark_holds_a_fight_only_until_it_can_be_read()
    {
        var turns = new TalkTurns();
        turns.Ask(Line(new string('x', 100)));
        Assert.False(turns.Holds);   // it may still be said later
        turns.Tick(0f, true);
        Assert.True(turns.Holds);
        turns.Tick(1.81f, true);
        Assert.False(turns.Holds);
        Assert.NotNull(turns.Now);
    }
}
