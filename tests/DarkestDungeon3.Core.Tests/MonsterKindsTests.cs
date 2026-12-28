using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class MonsterKindsTests
{
    [Theory]
    [InlineData("lost_battalion_foot_soldier", "monster,foot_soldier,cadaver,drummer_ally", "unholy")]
    [InlineData("shared_lost_soul", "monster,weak,gaunt", "unholy")]
    [InlineData("shared_ghoul", "monster,ghoul,large", "unholy")]
    [InlineData("shared_death", "monster,boss,large,no_dd_weak", "unholy")]
    [InlineData("shared_dog_rabid", "monster,animal,cadaver,dog", "beast")]          // it is dead too, but DD1's rabid dog is a beast
    [InlineData("plague_eater_livestock", "monster,gentry,animal,livestock", "beast")]
    [InlineData("shared_pillager_mongrel", "monster,pillager,animal,dog", "beast")]
    [InlineData("cave_swine_skiver", "monster,swine,animal", "man,beast")]
    [InlineData("fanatic_flayer", "monster,fanatic,weak", "man")]
    [InlineData("fanatic_librarian", "monster,boss,fanatic,biome_boss", "man")]
    [InlineData("plague_eater_lord", "monster,gentry,large", "man")]
    [InlineData("shared_pillager_melee", "monster,pillager", "man")]
    [InlineData("coven_hateful_virago", "monster,coven,virago", "man")]
    [InlineData("cultist_evangelist", "monster,cultist,cosmic", "eldritch")]
    [InlineData("coastal_docker", "monster,coastal,large", "eldritch")]
    [InlineData("shared_shambler", "monster,boss,cosmic,shambler", "eldritch")]
    [InlineData("shared_collector", "monster,boss,shared_collector", "man,eldritch")]
    [InlineData("courtier_esquire", "monster,courtier,esquire", "")]                 // DD1's bloodsuckers are a kind of their own
    [InlineData("coastal_captain_corpse", "corpse,monster", "")]
    [InlineData("fanatic_librarian_stack_s", "monster,book_stack,inanimate", "")]
    [InlineData("coven_cauldron", "monster,coven,cauldron", "")]
    [InlineData("highwayman", "hero,ranged", "")]
    public void Dd2sEnemiesAreOfDd1sKinds(string id, string tags, string kinds) =>
        Assert.Equal(kinds, string.Join(",", MonsterKinds.Of(id, tags.Split(','))));

    [Fact]
    public void ATrinketHuntsItsKindAndSaysWhoThatIs()
    {
        var hunts = new Dd1Buff { Id = "x", Stat = "combat_stat_multiply", Sub = "damage_low", Amount = .2f, Rule = "monsterType", RuleString = "unholy" };
        var effect = Dd1TrinketEffect.Adapt(hunts);
        Assert.False(effect.Idle);
        Assert.Equal("+20% DMG (vs Unholy)", effect.Text);
        Assert.Contains("m_ConditionType,tag", effect.Condition);
        Assert.Contains("m_ConditionActorType,TARGET", effect.Condition);
        Assert.Contains("m_ConditionString,dd1_unholy", effect.Condition);
        Assert.StartsWith("Unholy: ", Assert.Single(Dd1TrinketEffect.Notes(new[] { effect, effect })));

        var husks = Dd1TrinketEffect.Adapt(new Dd1Buff { Id = "y", Stat = "combat_stat_multiply", Sub = "damage_low", Amount = .2f, Rule = "monsterType", RuleString = "husk" });
        Assert.True(husks.Idle);
        Assert.Empty(Dd1TrinketEffect.Notes(new[] { husks }));
    }

    [Fact]
    public void EveryKindThatIsHuntedHasItsWordAndItsNote()
    {
        foreach (string kind in MonsterKinds.Hunted)
        {
            Assert.NotNull(MonsterKinds.Name(kind));
            Assert.Contains(MonsterKinds.Name(kind) + ": ", MonsterKinds.Note(kind));
        }
        Assert.Equal(4, MonsterKinds.Hunted.Distinct().Count());
        Assert.Null(MonsterKinds.Name("vampire"));
    }
}
