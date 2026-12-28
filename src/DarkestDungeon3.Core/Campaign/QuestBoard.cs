using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>Builds the week's quest board from DD1's quest generation tables.</summary>
public static class QuestBoard
{
    private static readonly int[] Difficulties = { 1, 3, 5 };

    /// <param name="extraZones">Toggled-in zones (e.g. DD2 regions). They borrow the Ruins' quest table.</param>
    /// <param name="trinket">Picks the trinket of a rarity, so that the board can show what a quest pays. Without it the
    /// party learns which one it is when it comes home.</param>
    public static List<QuestOffer> Generate(Estate estate, Dd1Campaign dd1, IEnumerable<string> extraZones = null,
                                            Func<string, Rng, string> trinket = null)
    {
        Shrieker.TakeBack(estate, estate.Quests);
        var rng = estate.NextRng();
        int progress = Math.Max(0, estate.QuestsCompleted);

        var zones = CampaignRegions.Open(estate, dd1).ToList();
        if (extraZones != null) zones.AddRange(extraZones.Where(z => !zones.Contains(z) && CampaignRegions.Enabled(estate, z) && CampaignRegions.Unlocked(estate, dd1, z)));
        if (zones.Count == 0) return new List<QuestOffer>();

        int count = Math.Max(zones.Count, At(dd1.QuestsPerVisit, progress, 2));
        var offers = new List<QuestOffer>();

        // Deal zones round-robin from a shuffled order, so every open zone gets work before any gets a second.
        var order = new List<string>(zones);
        rng.Shuffle(order);
        for (int i = 0; i < count; i++) offers.Add(Offer(estate, dd1, order[i % order.Count], progress, rng, trinket));
        offers.AddRange(PlotOffers(estate, dd1, zones));
        return offers;
    }

    /// <summary>Quests for one zone switched on mid-week (an estate option): a couple of regular ones and its boss.</summary>
    public static List<QuestOffer> OffersFor(Estate estate, Dd1Campaign dd1, string zone, int count = 2,
                                             Func<string, Rng, string> trinket = null)
    {
        if (!CampaignRegions.Enabled(estate, zone) || !CampaignRegions.Unlocked(estate, dd1, zone)) return new List<QuestOffer>();
        var rng = estate.NextRng();
        int progress = Math.Max(0, estate.QuestsCompleted);
        var offers = new List<QuestOffer>();
        for (int i = 0; i < count; i++) offers.Add(Offer(estate, dd1, zone, progress, rng, trinket));
        offers.AddRange(PlotOffers(estate, dd1, new[] { zone }).Where(o => o.Dungeon == zone));
        return offers;
    }

    private static QuestOffer Offer(Estate estate, Dd1Campaign dd1, string zone, int progress, Rng rng, Func<string, Rng, string> trinket)
    {
        var table = dd1.QuestTables.TryGetValue(Dungeon.ZoneBase.Of(zone), out var t) ? t : dd1.QuestTables.Values.First();
        var options = At(table, progress, table[table.Count - 1]);
        var (type, length) = PickWeighted(options, rng);
        int zoneLevel = dd1.ZoneLevel(estate.ZoneXp.TryGetValue(zone, out var xp) ? xp : 0);
        int difficulty = PickDifficulty(Dd1Campaign.MaxDifficultyForZoneLevel(zoneLevel), rng);
        return Build(estate, dd1, zone, type, length, difficulty, rng, trinket);
    }

    public const string DarkestDungeon = "darkestdungeon";

    /// <summary>The level one region must have reached before the Darkest Dungeon's quests are offered.</summary>
    public const int DarkestDungeonAt = 6;

    /// <summary>A DD1 plot quest as an offer on the board (its goal, boss, rewards, rules and hand-made map).</summary>
    public static QuestOffer PlotOffer(Estate estate, Dd1Campaign dd1, PlotQuest p)
    {
        var goal = p.GoalIds.Select(g => dd1.Goals.Goals.TryGetValue(g, out var d) ? d : null).FirstOrDefault(g => g != null);
        return new QuestOffer
        {
            Id = "plot:" + p.Id,
            Dungeon = CampaignRegions.StoryRegion(estate, p),
            Type = p.Type,
            Length = Math.Min(3, p.Length),
            Difficulty = p.Difficulty,
            MapSeed = estate.NextSeed(),
            IsPlot = true,
            PlotId = p.Id,
            GoalId = goal?.Id,
            BossId = goal?.MonsterClasses.FirstOrDefault(),
            ResolveXp = p.ResolveXp,
            Rewards = p.Rewards.Select(r => new Reward(r.Type, r.Amount, r.Id)).ToList(),
            CanRetreat = p.CanRetreat,
            RetreatKillCount = p.RetreatKillCount,
            RetreatEnds = p.RetreatEnds,
            SurpriseEnabled = p.SurpriseEnabled,
            ScoutingEnabled = p.ScoutingEnabled,
            ClearsRosterStress = p.ClearsRosterStress,
            RosterBuffsOnFailure = p.RosterBuffsOnFailure.ToList(),
            RosterBuffMinResolve = p.RosterBuffMinResolve,
            MapName = p.MapName,
        };
    }

    /// <summary>
    /// DD1's boss quests appear when a zone reaches their level and stay until beaten. The Darkest Dungeon chain
    /// opens once any zone reaches level 6 (champion bosses), one part at a time.
    /// </summary>
    public static IEnumerable<QuestOffer> PlotOffers(Estate estate, Dd1Campaign dd1, IEnumerable<string> zones)
    {
        if (dd1.Goals == null) yield break;
        var open = new HashSet<string>(zones);
        int bestZoneLevel = 0;
        foreach (var z in open)
            bestZoneLevel = Math.Max(bestZoneLevel, dd1.ZoneLevel(estate.ZoneXp.TryGetValue(z, out var x) ? x : 0));

        var nextDarkest = dd1.Goals.Plot.FirstOrDefault(p => p.Dungeon == DarkestDungeon && p.Progression && !estate.CompletedPlotQuests.Contains(p.Id));
        // Explore plot quests run on DD1's hand-made maps (the Ruins tutorial, tutorial_crypts.dm).
        foreach (var p in dd1.Goals.Plot.Where(p => p.Progression && (p.Type != "explore" || p.MapName != null)))
        {
            if (estate.CompletedPlotQuests.Contains(p.Id)) continue;
            string destination = CampaignRegions.StoryRegion(estate, p);
            bool available = p.Dungeon == DarkestDungeon
                ? p == nextDarkest && bestZoneLevel >= DarkestDungeonAt
                : open.Contains(destination) && dd1.ZoneLevel(estate.ZoneXp.TryGetValue(destination, out var xp) ? xp : 0) >= p.ZoneLevel;
            if (!available) continue;
            yield return PlotOffer(estate, dd1, p);
        }

        // Extra zones (DD2 regions): their two bosses, each one tier at a time, at the zone levels of DD1's bosses, paying
        // what the borrowed DD1 zone's boss quest of that tier pays (its boss-only trinket is the lair boss's own).
        foreach (var zone in open.Where(Dungeon.ZoneBase.IsExtra))
        foreach (var boss in Dungeon.ZoneBase.BossesOf(zone))
        {
            int level = dd1.ZoneLevel(estate.ZoneXp.TryGetValue(zone, out var zx) ? zx : 0);
            for (int tier = 1; tier <= 3; tier++)
            {
                string id = boss.QuestId(zone, tier);
                if (estate.CompletedPlotQuests.Contains(id)) continue;
                if (level < boss.ZoneLevel(tier)) break;
                int difficulty = Difficulties[tier - 1];
                string baseZone = Dungeon.ZoneBase.Of(zone);
                var models = dd1.Goals.Plot.Where(p => p.Dungeon == baseZone && p.Type == "kill_boss" && p.Progression && p.Difficulty == difficulty)
                    .OrderBy(p => p.ZoneLevel).ToList();
                var model = models.Count == 0 ? null : models[Math.Min(boss.Second ? 1 : 0, models.Count - 1)];
                int seed = estate.NextSeed();
                var trophies = boss.Trophies;
                yield return new QuestOffer
                {
                    Id = "plot:" + id,
                    Dungeon = zone,
                    Type = "kill_boss",
                    Length = 2,
                    Difficulty = difficulty,
                    MapSeed = seed,
                    IsPlot = true,
                    PlotId = id,
                    BossId = boss.Key,
                    ResolveXp = model?.ResolveXp ?? 4 << (tier - 1),
                    Rewards = model?.Rewards.Where(r => !IsTrophy(r) || trophies.Count > 0)
                                  .Select(r => new Reward(r.Type, r.Amount, IsTrophy(r) ? new Rng(seed).Pick(trophies) : r.Id)).ToList()
                              ?? new List<Reward> { new(Currency.Gold, 4500 * tier) },
                };
                break;
            }
        }
    }

    /// <summary>The trinket only a DD1 boss leaves, at its strongest ("boss_necromancer").</summary>
    private static bool IsTrophy(Reward reward) =>
        reward.Type == "trinket" && reward.Id?.StartsWith(Core.Expedition.FadedMemory.TrinketPrefix + "boss_", StringComparison.Ordinal) == true;

    public static QuestOffer Build(Estate estate, Dd1Campaign dd1, string zone, string type, int length, int difficulty, Rng rng,
                                   Func<string, Rng, string> trinket = null)
    {
        var quest = new QuestOffer
        {
            Id = Estate.NewId(),
            Dungeon = zone,
            Type = type,
            Length = length,
            Difficulty = difficulty,
            MapSeed = estate.NextSeed(),
            GoalId = dd1.Goals?.For(type, zone)?.Id,
        };

        int gold = dd1.Gold(difficulty, length);
        if (gold > 0) quest.Rewards.Add(new Reward(Currency.Gold, gold));

        var heirlooms = dd1.HeirloomTypes.TryGetValue(Dungeon.ZoneBase.Of(zone), out var h) ? h : Currency.Heirlooms.ToList();
        string heirloom = rng.Pick(heirlooms);
        int amount = dd1.HeirloomAmount(heirloom, difficulty, length);
        if (amount > 0) quest.Rewards.Add(new Reward(heirloom, amount));
        foreach (string rarity in dd1.TrinketRewards(difficulty, length, rng))
            quest.Rewards.Add(new Reward("trinket", 1, trinket?.Invoke(rarity, rng) ?? rarity));
        return quest;
    }

    /// <summary>Mostly the zone's current tier, sometimes an easier one (DD1 keeps lower tiers available).</summary>
    private static int PickDifficulty(int max, Rng rng)
    {
        var allowed = Difficulties.Where(d => d <= max).ToList();
        return allowed.Count > 1 && rng.Chance(0.35) ? rng.Pick(allowed.Take(allowed.Count - 1).ToList()) : allowed.Last();
    }

    private static (string, int) PickWeighted(List<(string Type, int Length, float Chance)> options, Rng rng)
    {
        double roll = rng.NextDouble() * options.Sum(o => o.Chance);
        foreach (var o in options)
        {
            roll -= o.Chance;
            if (roll < 0) return (o.Type, o.Length);
        }
        var last = options[options.Count - 1];
        return (last.Type, last.Length);
    }

    private static T At<T>(IReadOnlyList<T> list, int index, T fallback) =>
        list.Count == 0 ? fallback : list[Math.Min(index, list.Count - 1)];
}
