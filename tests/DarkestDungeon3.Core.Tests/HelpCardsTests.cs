using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HelpCardsTests
{
    private static readonly Dd1Install Dd1 = Dd1TestInstall.Find();
    private static readonly string Texts = File.ReadAllText(Dd1.PathOf("localization", "miscellaneous.string_table.xml"));

    public static IEnumerable<object[]> Cards => HelpCards.All.Select(card => new object[] { card.Id });

    [Theory]
    [MemberData(nameof(Cards))]
    public void EveryCardHasItsPictureAndItsWords(string id)
    {
        var card = HelpCards.Of(id);
        Assert.True(File.Exists(Dd1.PathOf("shared", "tutorial_popup", $"tutorial_popup.{card.Picture}.png")), card.Picture);
        Assert.Contains($"<entry id=\"{card.TitleKey}\">", Texts);
        if (card.Text == null) Assert.Contains($"<entry id=\"{card.TextKey}\">", Texts);
        if (card.Until != null) Assert.Contains(card.Until, Texts);
        Assert.Contains(card.Place, new[] { HelpCards.Town, HelpCards.Quest, HelpCards.Road });
    }

    [Fact]
    public void ACardIsReadOnceAndOnlyInAnEstateThatWantsThem()
    {
        var old = new Estate();
        Assert.Null(HelpCards.Next(old, new[] { "curio" }));
        var estate = new Estate { HelpCards = true };
        Assert.Equal("curio", HelpCards.Next(estate, new[] { "no such card", "curio", "torch" }));
        estate.HelpRead.Add("curio");
        Assert.Equal("torch", HelpCards.Next(estate, new[] { "curio", "torch" }));
        Assert.False(HelpCards.Due(estate, "curio"));
    }

    [Fact]
    public void ANewEstateWantsThemAndKeepsWhatItHasRead()
    {
        var campaign = Dd1Campaign.Load(Dd1);
        var estate = Core.Campaign.Town.Hamlet.NewEstate(5, campaign, Core.Campaign.Town.Buildings.Load(Dd1), new FakeCatalog());
        Assert.True(estate.HelpCards);
        estate.HelpRead.Add("map_nav");
        var back = SaveFile.FromJson(new SaveFile { Estate = estate }.ToJson()).Estate;
        Assert.True(back.HelpCards);
        Assert.Equal(new[] { "map_nav" }, back.HelpRead);
    }

    [Fact]
    public void TheRoadExplainsWhatIsThere()
    {
        string First(RoadView view, params string[] read)
        {
            var estate = new Estate { HelpCards = true };
            foreach (string id in read) estate.HelpRead.Add(id);
            return HelpCards.Next(estate, HelpCards.OnTheRoad(view));
        }
        Assert.Equal("map_nav", First(new RoadView { InRoom = true }));
        Assert.Equal("hallway_nav", First(new RoadView()));
        Assert.Equal("curio", First(new RoadView { Curio = true }));
        Assert.Equal("using_doors", First(new RoadView { AtDoor = true }, "hallway_nav"));
        Assert.Equal("torch", First(new RoadView { Light = 70f }, "hallway_nav"));
        Assert.Null(First(new RoadView { Light = 80f }, "hallway_nav"));
        Assert.Equal("loot", First(new RoadView { Spoils = true, AtDeathsDoor = true }));
        Assert.Null(First(new RoadView { Spoils = true, AtDeathsDoor = true }, "loot"));          // not over a scroll
        Assert.Equal("death_door", First(new RoadView { AtDeathsDoor = true, Curio = true }));
        Assert.Equal("camping", First(new RoadView { Camp = true, InRoom = true }));
    }

    [Fact]
    public void EveryCardHasAMomentOrIsAskedFor()
    {
        var all = new RoadView { Curio = true, TrapSpotted = true, SecretDoor = true, AtDoor = true, QuestDone = true, Firewood = true, Bleeding = true, Blighted = true,
            AtDeathsDoor = true, Afflicted = true, Virtuous = true, Light = 10f, MostStress = 160f, Fallen = 1, Steps = 9, Read = 9 };
        var met = new HashSet<string>(HelpCards.OnTheRoad(all));
        all.InRoom = true;
        met.UnionWith(HelpCards.OnTheRoad(all));
        met.UnionWith(HelpCards.OnTheRoad(new RoadView { Spoils = true }));
        met.UnionWith(HelpCards.OnTheRoad(new RoadView { Camp = true }));
        met.UnionWith(new[] { "combat", "questparty", "supplies" });                               // the driver and the quest map ask for these
        var estate = new Estate { HelpCards = true, Trinkets = { "a" }, Recruits = { new HeroRecord() }, Roster = { new HeroRecord { ResolveLevel = 1, Stress = 5f } } };
        foreach (string house in new[] { null, "sanitarium", "guild", "camping_trainer" }) met.UnionWith(HelpCards.InTown(estate, house));
        for (int i = 0; i < 3; i++) estate.Roster.Add(new HeroRecord());
        met.UnionWith(HelpCards.InTown(estate, null));
        Assert.Empty(HelpCards.All.Select(card => card.Id).Except(met));
    }

    [Theory]
    [InlineData("a {colour_start|notable}b{colour_end} c", "a <color=#notable>b</color> c")]
    [InlineData("{colour_start|x}{colour_start|y}b{colour_end}{colour_end}", "<color=#x><color=#y>b</color></color>")]
    [InlineData("b{colour_end} c \n \n d{colour_start|x}", "b c\n\nd<color=#x></color>")]
    public void Dd1sColoursBecomeThePages(string dd1, string ours) => Assert.Equal(ours, Dd1Format.Coloured(dd1, name => name));
}
