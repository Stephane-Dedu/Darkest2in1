using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// What DD1's results page counts in front of the player (raid_results.anim.darkest): the treasure and what it is worth,
/// then the heirlooms, one tile every .3 s.
/// </summary>
public sealed class HomecomingTally
{
    /// <summary>treasure_item_wait.</summary>
    public const float Wait = .3f;

    public readonly struct Tile
    {
        /// <summary>The pack's own key: gold, a gem, trinket:id, a journal page or an heirloom.</summary>
        public readonly string Key;
        public readonly int Amount;
        /// <summary>In gold, for what the Hamlet buys; 0 for what the estate keeps.</summary>
        public readonly int Worth;
        /// <summary>Seconds after the page opened.</summary>
        public readonly float Lands;

        internal Tile(string key, int amount, int worth, float lands) => (Key, Amount, Worth, Lands) = (key, amount, worth, lands);
    }

    public readonly List<Tile> Treasure = new(), Heirlooms = new();

    /// <summary>When the last tile has landed.</summary>
    public float Seconds => Wait * (Treasure.Count + Heirlooms.Count);

    /// <param name="priceOf">What the Hamlet pays for one of a gem.</param>
    public HomecomingTally(HomecomingReport report, Func<string, int> priceOf)
    {
        float next = 0f;
        void Add(List<Tile> row, string key, int amount, int worth)
        {
            if (amount > 0) row.Add(new Tile(key, amount, worth, next += Wait));
        }

        report.Loot.TryGetValue(Currency.Gold, out int gold);
        Add(Treasure, Currency.Gold, gold, gold);
        foreach (var gem in report.Gems.OrderByDescending(g => priceOf(g.Key) * g.Value)) Add(Treasure, gem.Key, gem.Value, priceOf(gem.Key) * gem.Value);
        // The quest's own trinkets are among its rewards; the rest came out of the pack.
        var rewarded = report.Rewards.Where(r => r.Type == "trinket").Select(r => r.Id).ToList();
        foreach (string trinket in report.Trinkets)
            if (!rewarded.Remove(trinket)) Add(Treasure, "trinket:" + trinket, 1, 0);
        foreach (int page in report.JournalPages) Add(Treasure, JournalPages.Key(page), 1, 0);
        foreach (string heirloom in Currency.Heirlooms)
            if (report.Loot.TryGetValue(heirloom, out int amount)) Add(Heirlooms, heirloom, amount, 0);
    }

    /// <summary>The gold counted so far.</summary>
    public int GoldAt(float seconds) => Treasure.Where(t => t.Lands <= seconds).Sum(t => t.Worth);

    /// <summary>The heirlooms counted so far.</summary>
    public int HeirloomsAt(float seconds) => Heirlooms.Where(t => t.Lands <= seconds).Sum(t => t.Amount);

    /// <summary>
    /// A hero's resolve on its badge while the quest's experience comes in: the level, and how full the bar to the next one is.
    /// </summary>
    /// <param name="thresholds">The experience each level starts at.</param>
    /// <param name="progress">0 before the experience, 1 with all of it.</param>
    public static (int Level, float Full) ResolveAt(IReadOnlyList<int> thresholds, HeroResult hero, float progress)
    {
        float xp = hero.ResolveXp - hero.XpGained * (1f - Math.Max(0f, Math.Min(1f, progress)));
        int level = hero.ResolveBefore;
        while (level < hero.ResolveAfter && level + 1 < thresholds.Count && xp >= thresholds[level + 1]) level++;
        if (level + 1 >= thresholds.Count) return (level, 1f);
        float start = thresholds[level], end = thresholds[level + 1];
        return (level, end <= start ? 1f : Math.Max(0f, Math.Min(1f, (xp - start) / (end - start))));
    }
}
