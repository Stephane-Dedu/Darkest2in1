using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Campaign.Town;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>DD1's provisioner (<c>campaign/provision/provision.json</c>): stock, free items, food warnings.</summary>
public sealed class Provisioner
{
    private JArray _byLength = new(), _byClass = new(), _stock = new(), _confirm = new();
    private ItemCatalog _items;

    public static Provisioner Load(Dd1Install dd1, ItemCatalog items)
    {
        var path = dd1.PathOf("campaign", "provision", "provision.json");
        var d = File.Exists(path) ? JObject.Parse(File.ReadAllText(path)) : new JObject();
        return new Provisioner
        {
            _items = items,
            _byLength = d["raid_starting_length_inventory_item_lists"] as JArray ?? new JArray(),
            _byClass = d["raid_starting_hero_class_item_lists"] as JArray ?? new JArray(),
            _stock = d["default_store_inventory_item_lists"] as JArray ?? new JArray(),
            _confirm = d["confirm_datas"] as JArray ?? new JArray(),
        };
    }

    private static IEnumerable<(string Key, int Amount)> Items(JToken list) =>
        (list as JArray ?? new JArray()).Select(i => (ItemCatalog.KeyOf((string)i["type"], (string)i["id"]), (int?)i["amount"] ?? 0))
                                        .Where(i => i.Item2 > 0);

    /// <summary>Free supplies for the quest length (firewood) and for each hero's class (a DD1 namesake's item).</summary>
    public Inventory FreeItems(int length, IEnumerable<string> heroClasses)
    {
        var inv = new Inventory();
        if (length >= 0 && length < _byLength.Count) foreach (var (k, n) in Items(_byLength[length])) inv.Add(k, n);
        foreach (var cls in heroClasses)
            foreach (var entry in _byClass.Where(e => (string)e["hero_class"] == cls))
                foreach (var (k, n) in Items(entry["item_lists"])) inv.Add(k, n);
        return inv;
    }

    /// <summary>What the provisioner has on the shelf for a quest of this length.</summary>
    public Dictionary<string, int> Stock(int length)
    {
        var list = length >= 0 && length < _stock.Count ? _stock[length] : _stock.LastOrDefault();
        return Items(list).GroupBy(i => i.Key).ToDictionary(g => g.Key, g => g.Sum(i => i.Amount));
    }

    public int Price(string key) => _items.Get(key)?.BuyPrice ?? 0;

    /// <summary>DD1 warns before leaving with less food than this.</summary>
    public int MinimumFood(int length) =>
        length >= 0 && length < _confirm.Count ? (int?)_confirm[length]["minimum_food"] ?? 0 : 12;
}

/// <summary>Turning a quest, four heroes and a pack into an expedition.</summary>
public static class Embark
{
    /// <summary>Prepare and save a departure before the host opens its dungeon scene.</summary>
    public static string PrepareDeparture(SaveFile save, Hamlet hamlet, QuestOffer quest,
        IReadOnlyList<HeroRecord> party, Inventory bought, Provisioner provisioner, ItemCatalog items,
        Func<bool> persist, bool opening = false)
    {
        if (save.Expedition != null) return "The saved expedition must be resumed before setting out again.";
        var why = WhyCantEmbark(save.Estate, quest, party, hamlet.AnyResolveCanEmbark);
        if (why != null) return why;
        if (!PackFits(hamlet.Dd1, quest, party, bought, opening ? null : provisioner, items))
            return "Make room for the quest items and starting supplies before embarking.";
        int cost = opening ? 0 : bought?.Items.Sum(kv => hamlet.ProvisionPrice(provisioner, items, kv.Key) * kv.Value) ?? 0;
        if (save.Estate.Get(Currency.Gold) < cost) return "Not enough gold for these provisions.";
        // Create consumes one-raid hero buffs; EndWeek also changes activities, offers and estate RNG.
        // Retain the complete pre-departure town until Crawl.Begin confirms entry into the dungeon.
        var before = SaveFile.FromJson(new SaveFile { Estate = save.Estate }.ToJson()).Estate;
        try
        {
            var exp = Create(hamlet.Dd1, quest, party, bought, opening ? null : provisioner);
            exp.DepartureEstate = before;
            save.Estate.Add(Currency.Gold, -cost);
            exp.ProvisionCost = cost;
            if (!opening)
                foreach (var buff in hamlet.EmbarkPartyBuffs(quest))
                    foreach (var hero in exp.Party)
                    {
                        if (!exp.PendingBuffs.TryGetValue(hero, out var list)) exp.PendingBuffs[hero] = list = new List<string>();
                        if (!list.Contains(buff)) list.Add(buff);
                    }
            save.Expedition = exp;
            save.Estate.Quests.Remove(quest);      // before the new board, on which nobody may wait for what this party goes to fetch
            if (opening) save.Estate.OpeningRaidPending = false;
            else hamlet.EndWeek(exp.Party);
            CampaignJournal.Embark(save.Estate, quest, party);
            if (!persist())
            {
                ExpeditionRecovery.CancelDeparture(save);
                return "The expedition could not be saved. Nothing was spent; check disk space or folder permissions and try again.";
            }
        }
        catch
        {
            save.Estate = before;
            save.Expedition = null;
            throw;
        }
        return null;
    }

    /// <summary>The actual pack, including the quest's required items and free class/length supplies.
    /// The paid cart is never mutated, so previews and failed departures are safe.</summary>
    public static Inventory StartingPack(Dd1Campaign dd1, QuestOffer quest, IReadOnlyList<HeroRecord> party,
                                         Inventory bought, Provisioner provisioner = null)
    {
        var pack = new Inventory { Layout = new List<string>(bought?.Layout ?? new List<string>()) };
        if (bought != null) foreach (var kv in bought.Items) pack.Add(kv.Key, kv.Value);
        if (provisioner != null)
            foreach (var kv in provisioner.FreeItems(quest.Length, party.Select(h => h.ClassId)).Items) pack.Add(kv.Key, kv.Value);
        if (dd1.Goals?.For(quest) is { } goal)
            foreach (var (id, n) in goal.StartingItems) pack.Add(ItemCatalog.QuestKey(id), n);
        return pack;
    }

    public static bool PackFits(Dd1Campaign dd1, QuestOffer quest, IReadOnlyList<HeroRecord> party,
                                Inventory bought, Provisioner provisioner = null, ItemCatalog items = null) =>
        StartingPack(dd1, quest, party, bought, provisioner).SlotsUsed(items ?? ItemCatalog.Load(dd1.Install)) <= Inventory.Slots;

    /// <param name="purse">The gold that is left, for things that cost <paramref name="price"/> each.</param>
    public static int PurchaseAmount(Dd1Campaign dd1, QuestOffer quest, IReadOnlyList<HeroRecord> party, Inventory cart,
                                     Provisioner provisioner, ItemCatalog items, string key, int wanted, int purse = int.MaxValue, int price = 0)
    {
        if (price > 0) wanted = System.Math.Min(wanted, System.Math.Max(0, purse) / price);
        return wanted <= 0 ? 0 : StartingPack(dd1, quest, party, cart, provisioner).TakePartial(new LootDrop {
            Type = key == Supply.Food ? "provision" : "supply", Id = key, Amount = wanted }, items);
    }

    /// <summary>
    /// DD1's warning before a harder quest (difficulty ≥ trinkets_equipped_warning_dungeon_min_difficulty, 3) when
    /// fewer than trinkets_equipped_warning_min_percent (50%) of the party's trinket slots (two each) are filled.
    /// </summary>
    public static bool TrinketWarning(Dd1Campaign dd1, QuestOffer quest, IReadOnlyList<HeroRecord> party)
    {
        if (quest == null || party == null || party.Count == 0) return false;
        int minDifficulty = (int?)dd1?.Rules?["trinkets_equipped_warning_dungeon_min_difficulty"] ?? 3;
        float minShare = (float?)dd1?.Rules?["trinkets_equipped_warning_min_percent"] ?? 0.5f;
        if (quest.Difficulty < minDifficulty) return false;
        int worn = party.Sum(h => System.Math.Min(2, h.WornTrinkets.Count()));
        return worn < minShare * 2 * party.Count;
    }

    /// <summary>What the player should know of heroes the quest is above, or null: DD1 lets them go, and makes them pay for it in stress.</summary>
    public static string Shaken(Dd1Campaign dd1, QuestOffer quest, IReadOnlyList<HeroRecord> party)
    {
        if (quest == null || party == null) return null;
        var names = party.Where(h => dd1.LevelOf(h) < quest.Difficulty).Select(h => h.Name).ToList();
        if (names.Count == 0) return null;
        string who = names.Count == 1 ? names[0] : names.Count == party.Count && names.Count > 2 ? "all of them"
            : string.Join(", ", names.Take(names.Count - 1)) + " and " + names.Last();
        return $"Above the level of {who}: they set out with stress and take more of it.";
    }

    public static string WhyCantEmbark(Estate estate, QuestOffer quest, IReadOnlyList<HeroRecord> party, bool anyResolve = false)
    {
        if (quest == null) return "Choose a quest.";
        if (party == null || party.Count == 0) return "Choose your party.";
        if (party.Count > 4) return "At most four heroes.";
        if (party.Any(h => h == null || string.IsNullOrEmpty(h.Id))) return "Choose valid heroes for your party.";
        if (party.Select(h => h.Id).Distinct().Count() != party.Count) return "Each hero can join the party only once.";
        foreach (var h in party)
        {
            if (estate?.Hero(h.Id) == null) return $"{h.Name} is not in this estate's roster.";
            if (!h.IsAvailable) return $"{h.Name} is not available.";
            if (anyResolve) continue;
            if (h.ResolveLevel > Homecoming.MaxResolveFor(quest.Difficulty)) return $"{h.Name} refuses: too experienced for this quest.";
        }
        return null;
    }

    public static ExpeditionState Create(Dd1Campaign dd1, QuestOffer quest, IReadOnlyList<HeroRecord> party, Inventory bought,
                                         Provisioner provisioner = null)
    {
        var pack = StartingPack(dd1, quest, party, bought, provisioner);
        if (pack.SlotsUsed(ItemCatalog.Load(dd1.Install)) > Inventory.Slots)
            throw new InvalidOperationException("Make room for the quest items and starting supplies before embarking.");
        var goal = dd1.Goals?.For(quest);
        DungeonMap map;
        if (dd1.Install != null && PlotMap.Exists(dd1.Install, quest.MapName))
        {
            // DD1's hand-made map (the Darkest Dungeon's parts): its layout, set fights and the goal's curios.
            map = PlotMap.Load(dd1.Install, quest.MapName, quest.Dungeon, quest.Type, quest.MapSeed, dd1.Props(quest.Dungeon),
                               goalArea: goal?.Type == "tutorial_room" ? goal.RoomId : null);
            PlotMap.PlaceGoal(map, goal);
            if (Confessions.Of(quest) is { TurnsMap: true }) PlotMap.TurnAround(map);
        }
        else map = MapGenerator.Generate(dd1.MapGen.Find(quest.Dungeon, quest.Size, quest.Type), quest.MapSeed, dd1.Props(quest.Dungeon), goal);
        Altar.Place(map, quest);

        var state = new ExpeditionState
        {
            Quest = quest,
            Goal = goal,
            Map = map,
            Seed = quest.MapSeed,
            Party = party.Select(h => h.Id).ToList(),
            Pack = pack,
        };

        foreach (var h in party)
        {
            state.HeroClasses[h.Id] = h.ClassId;
            state.CampSkills[h.Id] = new List<string>(h.CampingSkills);
            if (h.PendingBuffs.Count > 0)
            {
                state.PendingBuffs[h.Id] = new List<string>(h.PendingBuffs);
                // DD1 quest_complete buffs survive retreats; ordinary town buffs last one expedition.
                h.PendingBuffs.RemoveAll(b => dd1.Buffs?.Get(b)?.DurationType != "quest_complete");
            }
        }
        return state;
    }
}
