using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>
/// A sensible player's whole campaign by the mod's own rules, week after week: the board, the provisions, a quest walked to
/// its end, what it pays, and what the money goes into. Fights are won; what they cost is what the bench measured
/// (tools/standin, <c>fights.sh cost</c>). It writes down what the player had and what the player would have liked to buy.
/// </summary>
internal sealed class CampaignWalk
{
    /// <summary>One week, in gold.</summary>
    internal sealed class Week
    {
        public int Purse, Provisions, Relief, Cures, Gear, Skills, Trinkets, Left, Difficulty, Heroes, Dead;
        /// <summary>The Guild's and the smith's own upgrades, and the twelve best heroes' resolve and ranks of steel.</summary>
        public float Guild, Smith, Resolve, Steel;
        /// <summary>The purse did not pay for all the provisions a player packs.</summary>
        public bool ShortOfProvisions;
        /// <summary>Everything a player would like to pay for this week, provisions included.</summary>
        public int Wished;
        public int Found, Gems, Reward;
    }

    /// <summary>DD1's own prices for a trinket, by its rarity.</summary>
    private sealed class Prices : FakeCatalog
    {
        public override int TrinketPrice(string trinketId) => TrinketRarity(trinketId) switch
        {
            "very_common" => 5000, "common" => 7500, "uncommon" => 10000, "rare" => 15000, "very_rare" => 25000, "ancestral" => 50000, _ => 7500,
        };
    }

    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly Buildings Houses = Buildings.Load(Install);
    private static readonly ItemCatalog Items = ItemCatalog.Load(Install);
    private static readonly Provisioner Shop = Provisioner.Load(Install, Items);
    private static readonly Prices Catalog = new();

    // Stress of a fight for each hero, in DD1's points, by the quest's difficulty (168 fights on the bench, 28 December 2026).
    private static float FightStress(int difficulty) => difficulty >= 5 ? 12f : difficulty >= 3 ? 8.5f : 6f;

    private readonly CrawlContent _content;
    private readonly SaveFile _save;
    private readonly Hamlet _hamlet;
    private readonly Rng _rng;

    private Estate Estate => _save.Estate;
    public readonly List<Week> Weeks = new();

    public CampaignWalk(int seed, CrawlContent content)
    {
        _content = content;
        _rng = new Rng(seed * 7919);
        _save = new SaveFile { Estate = Hamlet.NewEstate(seed, Dd1, Houses, Catalog) };
        _hamlet = new Hamlet(_save.Estate, Dd1, Houses, Catalog);
        // The opening raid's own pay: it is played before the first week.
        Estate.OpeningRaidPending = false;
        Estate.Add(Currency.Gold, 5000);
    }

    public CampaignWalk Play(int weeks)
    {
        for (int i = 0; i < weeks; i++)
        {
            var week = new Week { Purse = Estate.Get(Currency.Gold) };
            Recruit();
            Build();
            var (quest, party) = Choose();
            if (quest == null) break;
            var cart = Cart(quest, party, week);
            week.Provisions = cart.Items.Sum(kv => _hamlet.ProvisionPrice(Shop, Items, kv.Key) * kv.Value);
            week.Wished = week.Provisions + Wishes(party);
            Spend(week, party);
            week.Left = Estate.Get(Currency.Gold) - week.Provisions;
            week.Difficulty = quest.Difficulty;
            week.Heroes = Estate.Roster.Count;
            week.Guild = "abcd".Count(c => Estate.Upgrades.Contains("guild.skill_levels:" + c));
            week.Smith = "abcd".Count(c => Estate.Upgrades.Contains("blacksmith.weapon:" + c));
            week.Resolve = (float)Best.Average(h => h.ResolveLevel);
            week.Steel = (float)Best.Average(h => (h.WeaponRank + h.ArmorRank) / 2f);
            Go(week, quest, party, cart);
            Weeks.Add(week);
        }
        return this;
    }

    private void Recruit()
    {
        foreach (string id in Estate.Recruits.Select(r => r.Id).ToList())
            if (Estate.Roster.Count < 16 && _hamlet.CanRecruit) _hamlet.Recruit(id);
    }

    // Heirlooms: the smith and the Guild first, level by level, then the coach; the rest of the town with what these leave over.
    private void Build()
    {
        string[] first = { "guild.skill_levels", "blacksmith.weapon", "blacksmith.armour", "stage_coach.rostersize" };
        var plan = new[] { "a", "b", "c", "d" }.SelectMany(code => first.Select(tree => (Tree: tree, Code: code)))
            .Concat(Houses.Trees.Trees.SelectMany(tree => tree.Value.Select(level => (Tree: tree.Key, level.Code)))).ToList();
        var saved = new HashSet<string>();
        foreach (var (tree, code) in plan)
        {
            if (Houses.Trees.Find(tree, code) is not { } level || Estate.Upgrades.Contains(level.Key) || level.Cost.Any(c => c.Type == Currency.Gold || saved.Contains(c.Type))) continue;
            if (!_hamlet.BuyUpgrade(tree, code) && first.Contains(tree)) saved.UnionWith(level.Cost.Select(c => c.Type));
        }
    }

    // Three parties that take turns.
    private List<HeroRecord> Best => Estate.Roster.Where(h => h.MissingWeeks == 0).OrderByDescending(h => h.ResolveXp).Take(12).ToList();

    private (QuestOffer, List<HeroRecord>) Choose()
    {
        var able = Estate.Roster.Where(h => h.IsAvailable).ToList();
        foreach (int difficulty in new[] { 5, 3, 1 })
        {
            int least = difficulty == 5 ? 5 : difficulty == 3 ? 3 : 0;
            var fit = able.Where(h => h.ResolveLevel >= least && h.ResolveLevel <= Homecoming.MaxResolveFor(difficulty)).OrderBy(h => h.Stress >= 6 ? 1 : 0).ThenByDescending(h => h.ResolveXp).Take(4).ToList();
            var offers = Estate.Quests.Where(q => q.Difficulty == difficulty && !q.IsPlot).ToList();
            if (fit.Count < 4 || fit.Any(h => h.Stress >= 8) || offers.Count == 0) continue;
            return (offers.OrderBy(q => Math.Abs(q.Length - (Estate.Week < 8 ? 1 : 2))).ThenBy(_ => _rng.Next(100)).First(), fit);
        }
        var tired = able.OrderBy(h => h.Stress).ThenBy(h => h.ResolveLevel).ToList();
        foreach (var quest in Estate.Quests.Where(q => !q.IsPlot).OrderBy(q => q.Difficulty).ThenBy(q => q.Length))
            if (tired.Where(h => Homecoming.WillEmbark(h, quest)).Take(4).ToList() is { Count: > 0 } four) return (quest, four);
        return (null, null);
    }

    // What an experienced player packs for each length.
    private Inventory Cart(QuestOffer quest, IReadOnlyList<HeroRecord> party, Week week)
    {
        int size = Math.Max(1, Math.Min(3, quest.Length));
        var wanted = new (string Key, int[] Amount)[]
        {
            (Supply.Food, new[] { 12, 18, 26 }), (Supply.Torch, new[] { 6, 10, 14 }), (Supply.Shovel, new[] { 2, 3, 4 }), (Supply.Bandage, new[] { 1, 2, 2 }),
            (Supply.Antivenom, new[] { 1, 1, 2 }), (Supply.Herbs, new[] { 1, 2, 2 }), (Supply.Key, new[] { 1, 2, 2 }), (Supply.HolyWater, new[] { 1, 2, 2 }),
        };
        var stock = _hamlet.ProvisionStock(Shop, Items, quest.Length);
        var cart = new Inventory();
        int purse = Estate.Get(Currency.Gold);
        foreach (var (key, amount) in wanted)
        {
            int price = _hamlet.ProvisionPrice(Shop, Items, key);
            int most = Math.Min(amount[size - 1], stock.TryGetValue(key, out int have) ? have : 0);
            week.ShortOfProvisions |= most * price > purse;
            int n = Embark.PurchaseAmount(Dd1, quest, party, cart, Shop, Items, key, most, purse, price);
            if (n <= 0) continue;
            cart.Add(key, n);
            purse -= n * price;
        }
        return cart;
    }

    private sealed class Wish
    {
        public string Kind;
        public int Price;
        public Func<bool> Buy;
    }

    private IEnumerable<Wish> Weary(IReadOnlyList<HeroRecord> party) =>
        from hero in Estate.Roster.Where(h => h.IsAvailable && h.Stress >= 4 && !party.Contains(h)).OrderByDescending(h => h.Stress)
        let rest = _hamlet.OpenActivities.Where(a => _hamlet.WhyCantDo(hero, a) is null || _hamlet.WhyCantDo(hero, a) == "Not enough gold.")
            .OrderByDescending(a => (_hamlet.StressRelief(a).Low + _hamlet.StressRelief(a).High) / (float)Math.Max(1, _hamlet.ActivityCost(a)?.Amount ?? 1)).FirstOrDefault()
        where rest != null
        select new Wish { Kind = "rest", Price = _hamlet.ActivityCost(rest)?.Amount ?? 0, Buy = () => _hamlet.StartActivity(hero.Id, rest.Key) };

    private IEnumerable<Wish> Ailing(IReadOnlyList<HeroRecord> party) =>
        from hero in Estate.Roster.Where(h => h.IsAvailable && !party.Contains(h))
        from quirk in hero.Quirks.Where(q => Catalog.IsDisease(q) || !Catalog.IsPositive(q) && hero.Quirks.Count(b => !Catalog.IsPositive(b) && !Catalog.IsDisease(b)) >= 4).Take(1)
        select new Wish { Kind = "cure", Price = _hamlet.TreatmentCost(hero, quirk)?.Amount ?? 0, Buy = () => _hamlet.StartTreatment(hero.Id, quirk) };

    // The four skills a hero fights with; the test catalogue has no names for them, so any four of the class.
    private static IEnumerable<string> Skills(HeroRecord hero) => Enumerable.Range(1, 4).Select(i => hero.ClassId + "_skill_" + i);

    private static bool Dear(string whyNot) => whyNot is null || whyNot == "Not enough gold";

    // Steel and skill for the twelve, the cheapest first.
    private IEnumerable<Wish> Training()
    {
        foreach (var hero in Best)
        {
            foreach (string slot in new[] { Hamlet.Weapon, Hamlet.Armour })
                if (Dear(_hamlet.WhyCantUpgradeEquipment(hero, slot)))
                    yield return new Wish { Kind = "gear", Price = _hamlet.EquipmentCost(hero, _hamlet.NextEquipment(hero, slot)), Buy = () => _hamlet.UpgradeEquipment(hero.Id, slot) };
            foreach (string skill in Skills(hero))
            {
                if (Dear(_hamlet.WhyCantTrainSkill(hero, skill, known: true)))
                    yield return new Wish { Kind = "skill", Price = _hamlet.SkillCost(hero, skill, known: true), Buy = () => _hamlet.TrainSkill(hero.Id, skill, known: true) };
            }
        }
    }

    // What is left over: a good trinket from the wagon until every one of the twelve wears two, a good trait locked in.
    private IEnumerable<Wish> Luxury(IReadOnlyList<HeroRecord> party)
    {
        int good = Estate.Trinkets.Concat(Estate.Roster.SelectMany(h => h.WornTrinkets)).Count(t => Catalog.TrinketPrice(t) >= 15000);
        foreach (string trinket in Estate.WagonStock.Where(t => Catalog.TrinketPrice(t) >= 15000).OrderByDescending(Catalog.TrinketPrice).Take(Math.Max(0, 24 - good)).ToList())
            yield return new Wish { Kind = "trinket", Price = _hamlet.WagonPrice(trinket), Buy = () => _hamlet.BuyTrinket(trinket) };
        foreach (var hero in Best.Where(h => h.IsAvailable && h.ResolveLevel >= 3 && !party.Contains(h)))
            if (hero.Quirks.FirstOrDefault(q => Catalog.IsPositive(q) && _hamlet.WhyCantLock(hero, q) == null) is { } gift && Estate.Roster.All(h => h.Activity != "sanitarium.treatment"))
                yield return new Wish { Kind = "cure", Price = _hamlet.TreatmentCost(hero, gift)?.Amount ?? 0, Buy = () => _hamlet.StartTreatment(hero.Id, gift) };
    }

    private int Wishes(IReadOnlyList<HeroRecord> party) => Weary(party).Concat(Ailing(party)).Concat(Training()).Concat(Luxury(party)).Sum(w => w.Price);

    private void Spend(Week week, IReadOnlyList<HeroRecord> party)
    {
        int reserve = week.Provisions + 500;
        void All(Func<IEnumerable<Wish>> wishes, int keep)
        {
            var refused = new HashSet<string>();
            while (wishes().Where(w => !refused.Contains(w.Kind + w.Price) && Estate.Get(Currency.Gold) - keep >= w.Price).OrderBy(w => w.Kind == "trinket" ? -w.Price : w.Price).FirstOrDefault() is { } wish)
            {
                int was = Estate.Get(Currency.Gold);
                if (!wish.Buy()) { refused.Add(wish.Kind + wish.Price); continue; }
                int paid = was - Estate.Get(Currency.Gold);
                switch (wish.Kind)
                {
                    case "rest": week.Relief += paid; break;
                    case "cure": week.Cures += paid; break;
                    case "gear": week.Gear += paid; break;
                    case "skill": week.Skills += paid; break;
                    default: week.Trinkets += paid; break;
                }
            }
        }
        All(() => Weary(party), reserve);
        All(() => Ailing(party), reserve);
        All(Training, reserve);
        All(() => Luxury(party), reserve + 4000);
    }

    private void Go(Week week, QuestOffer quest, List<HeroRecord> party, Inventory cart)
    {
        string why = Embark.PrepareDeparture(_save, _hamlet, quest, party, cart, Shop, Items, () => true);
        if (why != null) throw new InvalidOperationException(why);
        var state = _save.Expedition;
        var heroes = new FakeParty(party.Select(h => h.Id).ToArray());
        foreach (var hero in party) heroes.Stress[hero.Id] = hero.Stress;
        var walk = new QuestWalk(new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), heroes, _content), values: Items).Play();
        state.Retreated = _rng.Chance(.08f);
        var outcomes = party.Select(hero => new HeroOutcome
        {
            HeroId = hero.Id,
            Stress = heroes.Stress[hero.Id] + ResolveStress.Units(walk.Fights * FightStress(quest.Difficulty) * (.5f + (float)_rng.NextDouble())),
            Died = _rng.Chance(quest.Difficulty >= 5 ? .06f : quest.Difficulty >= 3 ? .045f : .03f), CauseOfDeath = "a blade",
        }).ToList();
        int before = Estate.Get(Currency.Gold);
        var report = Homecoming.Report(Estate, Dd1, state, outcomes, Items, r => Catalog.RandomTrinket(r, _rng), catalog: Catalog);
        week.Gems = report.GemGold;
        week.Reward = report.Rewards.Where(r => r.Type == Currency.Gold).Sum(r => r.Amount);
        week.Found = Estate.Get(Currency.Gold) - before - week.Gems - week.Reward;
        week.Dead = outcomes.Count(o => o.Died);
        _save.Expedition = null;
    }
}
