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
        int progress = Progress(estate);

        var zones = CampaignRegions.Open(estate, dd1).ToList();
        if (extraZones != null) zones.AddRange(extraZones.Where(z => !zones.Contains(z) && CampaignRegions.Enabled(estate, z) && CampaignRegions.Unlocked(estate, dd1, z)));
        if (zones.Count == 0) return new List<QuestOffer>();

        // DD1 puts at most four of them in one region. On the first visit its tutorial in the Ruins is one of the two.
        var plots = PlotOffers(estate, dd1, zones).ToList();
        int count = At(dd1.QuestsPerVisit, progress, 2) - (progress == 0 ? plots.Count : 0);
        count = Math.Max(zones.Count, Math.Min(count, zones.Count * dd1.QuestsPerRegion));
        var offers = new List<QuestOffer>();

        // Deal zones round-robin from a shuffled order, so every open zone gets work before any gets a second.
        var order = new List<string>(zones);
        rng.Shuffle(order);
        for (int i = 0; i < count; i++) offers.Add(Offer(estate, dd1, order[i % order.Count], progress, rng, trinket));
        offers.AddRange(plots);
        if (trinket != null) NameTrinkets(plots, trinket);
        return offers;
    }

    /// <summary>The row of DD1's tables. They count visits to the town, and the first one comes after the Old Road, DD1's quest one.</summary>
    private static int Progress(Estate estate) => Math.Max(0, estate.QuestsCompleted - 1);

    /// <summary>Quests for one zone switched on mid-week (an estate option): a couple of regular ones and its boss.</summary>
    public static List<QuestOffer> OffersFor(Estate estate, Dd1Campaign dd1, string zone, int count = 2,
                                             Func<string, Rng, string> trinket = null)
    {
        if (!CampaignRegions.Enabled(estate, zone) || !CampaignRegions.Unlocked(estate, dd1, zone)) return new List<QuestOffer>();
        var rng = estate.NextRng();
        int progress = Progress(estate);
        var offers = new List<QuestOffer>();
        for (int i = 0; i < count; i++) offers.Add(Offer(estate, dd1, zone, progress, rng, trinket));
        offers.AddRange(PlotOffers(estate, dd1, new[] { zone }).Where(o => o.Dungeon == zone));
        if (trinket != null) NameTrinkets(offers, trinket);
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

    /// <summary>The Hamlet's own streets, where DD1's brigands are fought when they come down on it ("Brigand Incursion!").</summary>
    public const string Town = "town";

    /// <summary>The level one of DD1's own dungeons must have reached before the Darkest Dungeon's quests are offered. DD2's
    /// regions open it with their masters' trophies (<see cref="LairLine"/>).</summary>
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
            TorchBurns = p.TorchBurns,
            ClearsRosterStress = p.ClearsRosterStress,
            RosterBuffsOnFailure = p.RosterBuffsOnFailure.ToList(),
            RosterBuffMinResolve = p.RosterBuffMinResolve,
            MapName = p.MapName,
        };
    }

    /// <summary>
    /// DD1's boss quests appear when a zone reaches their level and stay until beaten; so do the bosses of DD2's regions, in
    /// the order of <see cref="LairLine"/>. The Darkest Dungeon's quests come one at a time.
    /// </summary>
    public static IEnumerable<QuestOffer> PlotOffers(Estate estate, Dd1Campaign dd1, IEnumerable<string> zones)
    {
        if (dd1.Goals == null) yield break;
        var open = new HashSet<string>(zones);
        var nextDarkest = dd1.Goals.Plot.FirstOrDefault(p => p.Dungeon == DarkestDungeon && p.Progression && !estate.CompletedPlotQuests.Contains(p.Id));
        // Explore plot quests run on DD1's hand-made maps (the Ruins tutorial, tutorial_crypts.dm).
        foreach (var p in dd1.Goals.Plot.Where(p => p.Progression && (p.Type != "explore" || p.MapName != null)))
        {
            if (estate.CompletedPlotQuests.Contains(p.Id)) continue;
            string destination = CampaignRegions.StoryRegion(estate, p);
            bool available = p.Dungeon == DarkestDungeon
                ? p == nextDarkest && LairLine.MountainReady(estate, dd1, open)
                : open.Contains(destination) && LairLine.Level(estate, dd1, destination) >= p.ZoneLevel;
            if (!available) continue;
            yield return PlotOffer(estate, dd1, p);
        }

        foreach (var zone in open.Where(Dungeon.ZoneBase.IsExtra))
        foreach (var boss in Dungeon.ZoneBase.BossesOf(zone))
            foreach (int tier in boss.Tiers.Where(t => !estate.CompletedPlotQuests.Contains(boss.QuestId(zone, t))).Take(1))
                if (LairLine.Ready(estate, zone, boss, tier, LairLine.Level(estate, dd1, zone))) yield return LairOffer(estate, dd1, zone, boss, tier);
    }

    // It pays what DD1's boss quest of that level pays in the borrowed dungeon: an old boss's own, the others' by their place.
    private static QuestOffer LairOffer(Estate estate, Dd1Campaign dd1, string zone, Dungeon.LairBoss boss, int tier)
    {
        int difficulty = Difficulties[tier - 1], seed = estate.NextSeed();
        var models = dd1.Goals.Plot.Where(p => p.Dungeon == Dungeon.ZoneBase.Of(zone) && p.Type == "kill_boss" && p.Progression).OrderBy(p => p.ZoneLevel).ToList();
        var his = boss.Altar ? models.Where(p => IsAbout(dd1, p, boss.Monster)).ToList() : null;
        var model = his?.FirstOrDefault(p => p.Difficulty == difficulty)
            ?? models.Where(p => p.Difficulty == difficulty).Skip(boss.Second ? 1 : 0).FirstOrDefault() ?? models.LastOrDefault(p => p.Difficulty == difficulty);
        var rewards = (model?.Rewards ?? new List<Reward> { new(Currency.Gold, 4500 * tier) }).Where(r => !IsBossTrinket(r))
            .Select(r => new Reward(r.Type, r.Amount, r.Id)).ToList();
        // DD1's bosses leave their own trinket at their strongest, and so do these. An altar's gives it whenever he falls.
        if (boss.Trinkets.Count > 0 && (boss.Altar || tier == boss.Tiers.Max())) rewards.Add(new Reward("trinket", 1, new Rng(seed).Pick(boss.Trinkets)));
        return new QuestOffer
        {
            Id = "plot:" + boss.QuestId(zone, tier),
            Dungeon = zone,
            Type = "kill_boss",
            Length = 2,
            Difficulty = difficulty,
            MapSeed = seed,
            IsPlot = true,
            PlotId = boss.QuestId(zone, tier),
            BossId = boss.Key,
            Tale = his?.FirstOrDefault()?.Id,
            ResolveXp = model?.ResolveXp ?? 4 << (tier - 1),
            Rewards = rewards,
        };
    }

    /// <summary>
    /// DD1's letters show which trinket a quest pays. Its story quests come with a rarity only: here it is drawn, by the
    /// quest's own seed, so that nothing else of the week changes. Tells how many were.
    /// </summary>
    public static int NameTrinkets(IEnumerable<QuestOffer> board, Func<string, Rng, string> trinket)
    {
        int named = 0;
        foreach (var quest in board)
        {
            Rng rng = null;
            foreach (var reward in quest.Rewards.Where(r => r.Type == "trinket" && Expedition.LootDrop.IsTrinketRarity(r.Id)))
                if (trinket(reward.Id, rng ??= new Rng(quest.MapSeed)) is { } id) { reward.Id = id; named++; }
        }
        return named;
    }

    private static bool IsAbout(Dd1Campaign dd1, PlotQuest quest, string family) => quest.GoalIds.Any(id =>
        dd1.Goals.Goals.TryGetValue(id, out var goal) && goal.MonsterClasses.Any(m => Expedition.Dd1Bestiary.Split(m).Family == family));

    /// <summary>The trinket only a DD1 boss leaves, at its strongest ("boss_necromancer").</summary>
    private static bool IsBossTrinket(Reward reward) =>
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
