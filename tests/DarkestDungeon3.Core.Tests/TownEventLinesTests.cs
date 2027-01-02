using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public sealed class TownEventLinesTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();

    private static List<string> Lines(TownEvents events, Dd1Buffs buffs, Dd1Lore lore, string id) =>
        TownEventLines.Of(events.Get(id), buffs, lore.Text, c => lore.Text("hero_class_name_" + c), z => z == "crypts" ? "The Sprawl" : lore.Text("dungeon_name_" + z),
            q => lore.Text("town_quest_name_" + q));

    [Fact]
    public void EveryEventSaysWhatItDoesInDd1sWords()
    {
        if (Install == null) return;
        var events = TownEvents.Load(Install);
        var buffs = Dd1Buffs.Load(Install);
        var lore = Dd1Lore.Load(Install);
        foreach (var e in events.Events)
        {
            var lines = Lines(events, buffs, lore, e.Id);
            Assert.True(lines.Count is >= 1 and <= 3, $"{e.Id}: {lines.Count} lines");
            Assert.All(lines, line => Assert.DoesNotMatch(@"[{}_]|%[sd+]|\s\s|^\s*$", line));
            if (Environment.GetEnvironmentVariable("DD3_SHOW") != null) Console.WriteLine($"{e.Id}: {string.Join(" / ", lines)}");
        }
        Assert.Equal(new[] { "Cloister is Free", "Transept is Free", "Penance Hall is Free" }, Lines(events, buffs, lore, "free_abbey"));
        Assert.Equal(new[] { "Bar is Locked", "Gambling Hall costs -50%", "Brothel costs -50%" }, Lines(events, buffs, lore, "lock_bar_discount_tavern"));
        Assert.Equal(new[] { "+33% Resolve XP in The Sprawl on Next Quest", "+15% DMG in The Sprawl on Next Quest" },
            Lines(events, buffs, lore, "embark_party_buff_crypts_buff"));
        Assert.Equal(new[] { "All Treatment Facilities Free" }, Lines(events, buffs, lore, "free_all_activities"));
        Assert.Equal(new[] { "Free Upgrade: Weapon x 1" }, Lines(events, buffs, lore, "upgrade_tag_free_weapon"));
        Assert.Equal(new[] { "Idle Plague Doctors gain 1 Resolve Level" }, Lines(events, buffs, lore, "idle_resolve_level_plague_doctor"));
        Assert.Equal(new[] { "Idle Men-at-Arms gain 1 Resolve Level" }, Lines(events, buffs, lore, "idle_resolve_level_man_at_arms"));
        Assert.Equal(new[] { "Idle Highwaymen gain 1 Resolve Level" }, Lines(events, buffs, lore, "idle_resolve_level_highwayman"));
        Assert.Empty(TownEventLines.Of(null, buffs, lore.Text, null, null, null));
    }

    [Fact]
    public void AnEventForHeroesWhoCannotComeIsNotRolled()
    {
        if (Install == null) return;
        var events = TownEvents.Load(Install);
        var estate = new Core.Campaign.Estate { Week = 40 };
        TownEvent tournament = events.Get("idle_resolve_level_arbalest"), busking = events.Get("idle_resolve_level_jester"),
            cache = events.Get("bonus_recruit_antiquarian"), feast = events.Get("free_tavern");
        static bool Joins(string cls) => cls is "jester" or "vestal";
        Assert.True(events.Eligible(tournament, estate));
        Assert.False(events.Eligible(tournament, estate, Joins));
        Assert.False(events.Eligible(cache, estate, Joins));
        Assert.Equal(events.Eligible(busking, estate), events.Eligible(busking, estate, Joins));
        Assert.Equal(events.Eligible(feast, estate), events.Eligible(feast, estate, Joins));
    }

    [Fact]
    public void ATorchHangsWhereTheEventCounts()
    {
        if (Install == null) return;
        var events = TownEvents.Load(Install);
        var buffs = Dd1Buffs.Load(Install);
        var board = new[] { new QuestOffer { PlotId = "plot_town_invasion_0", Dungeon = QuestBoard.Town }, new QuestOffer { Dungeon = "dd2_city" } };
        string[] Lit(string id) => CampaignRegions.Places.Concat(CampaignRegions.Primary).Where(zone => TownEventLines.Concerns(events.Get(id), buffs, zone, board)).ToArray();
        Assert.Equal(new[] { "crypts", "dd2_city" }, Lit("embark_party_buff_crypts_buff"));         // DD1's Ruins, and the Sprawl that stands for them
        Assert.Equal(new[] { QuestBoard.Town }, Lit("plot_quest_town_invasion_0"));
        Assert.Empty(Lit("free_abbey"));
        Assert.False(TownEventLines.Concerns(null, buffs, "crypts", board));
    }
}
