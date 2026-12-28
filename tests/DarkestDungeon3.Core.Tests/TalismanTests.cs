using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The Mountain's templars look into a hero's soul; the three Talismans of the Flame keep that off.</summary>
public class TalismanTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Buffs Buffs = Dd1Buffs.Load(Install);

    [Fact]
    public void TheFirstQuestGivesThree()
    {
        var plot = QuestGoals.Load(Install).Plot;
        Assert.Equal(3, plot.Single(p => p.Id == "plot_darkest_dungeon_1").Rewards.Count(r => r.Type == "trinket" && r.Id == Talismans.Id));
        Assert.DoesNotContain(plot.SelectMany(p => p.Rewards), r => r.Type == Talismans.Unlocks);
    }

    [Fact]
    public void TheEstateIsNeverWithoutThem()
    {
        var estate = new Estate();
        Assert.Equal(0, Talismans.Return(estate));                      // the first quest is not won
        estate.CompletedPlotQuests.Add("plot_darkest_dungeon_1");
        Assert.Equal(3, Talismans.Return(estate));
        Assert.Equal(0, Talismans.Return(estate));
        estate.Trinkets.Remove(Talismans.Id);
        var wearer = new HeroRecord { Id = "a" };
        wearer.Trinkets.Add(Talismans.Id);
        estate.Roster.Add(wearer);
        Assert.Equal(0, Talismans.Return(estate));                      // worn is not lost
        estate.Roster.Clear();
        Assert.Equal(1, Talismans.Return(estate));
        Assert.Equal(3, estate.Trinkets.Count(t => t == Talismans.Id));
    }

    [Fact]
    public void ItsWearerFeelsNothingOfTheTemplarsEye()
    {
        var talisman = Dd1Trinkets.LoadBase(Install).Get("dd_trinket").BuffIds.Select(id => Dd1TrinketEffect.Adapt(Buffs.Get(id))).ToList();
        Assert.All(talisman, effect => Assert.False(effect.Idle));
        Assert.Equal(new[] { "-100% Stress Received (Revelation)", "-100% Damage Taken (Revelation)" }, Dd1TrinketEffect.Lines(talisman));
        Assert.StartsWith("Revelation: the templars", Assert.Single(Dd1TrinketEffect.Notes(talisman)));
        Assert.Contains("m_ConditionString," + Dd1FoeRules.SkillTag(Dd1FoeRules.Eye), talisman.Single(e => e.Stats != null).Condition);
        float At(string skill) => talisman.Sum(e => e.StressAt(new Dd1TrinketEffect.Moment { Skill = skill, Torch = 100f, Life = 1f }));
        Assert.Equal(-1f, At(Dd1FoeRules.Eye));
        Assert.Equal(0f, At("templar_slam"));
        Assert.Equal(0f, At(null));
    }

    /// <summary>DD2 has no trinkets that change a hero's stress, so the rules on DD1's are asked in the moment it comes.</summary>
    [Theory]
    [InlineData("bright_tambourine", 100f, -.25f)]
    [InlineData("bright_tambourine", 60f, 0f)]
    [InlineData("bright_tambourine", 20f, .15f)]
    [InlineData("dark_crown", 20f, -.25f)]
    [InlineData("dark_crown", 80f, 0f)]
    [InlineData("worrystone", 80f, -.1f)]
    public void ATrinketsRuleHoldsForStressToo(string id, float torch, float change)
    {
        var effects = Dd1Trinkets.LoadBase(Install).Get(id).BuffIds.Select(buff => Dd1TrinketEffect.Adapt(Buffs.Get(buff))).Where(e => e != null);
        Assert.Equal(change, effects.Sum(e => e.StressAt(new Dd1TrinketEffect.Moment { Torch = torch, Life = 1f, Rank = 1, Round = 2 })), 3);
    }

    [Theory]
    [InlineData(4, -.15f)]
    [InlineData(3, 0f)]
    public void TheProphetsPieceCalmsWhoeverStandsLast(int rank, float change)
    {
        var effects = Dd1Trinkets.LoadBase(Install).Get("boss_prophet").BuffIds.Select(buff => Dd1TrinketEffect.Adapt(Buffs.Get(buff))).Where(e => e != null);
        Assert.Equal(change, effects.Sum(e => e.StressAt(new Dd1TrinketEffect.Moment { Torch = 80f, Life = 1f, Rank = rank })), 3);
    }
}
