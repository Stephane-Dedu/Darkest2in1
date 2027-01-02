using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>How one hero came home (read from the DD2 actor at the end of the expedition).</summary>
public sealed class HeroOutcome
{
    public string HeroId;
    public bool Died;
    public string CauseOfDeath;
    public float Stress;
    public ResolveState Resolve;
    public List<string> Quirks;     // null = unchanged
    public List<string> Trinkets;   // null = unchanged
    /// <summary>Their resistance to disease, 0 to 1, with everything they wear and carry.</summary>
    public float DiseaseResistance;
}

/// <summary>DD1's return to the Hamlet: rewards, loot, resolve and zone XP, the dead to the graveyard.</summary>
public static class Homecoming
{
    /// <summary>DD1 heroes above a difficulty's resolve band refuse that quest.</summary>
    public static int MaxResolveFor(int difficulty) => difficulty switch { 1 => 2, 3 => 4, _ => 6 };

    /// <param name="anyResolve">A town event lifted the resolve limits this week.</param>
    public static bool WillEmbark(HeroRecord hero, QuestOffer quest, bool anyResolve = false) =>
        hero.IsAvailable && (anyResolve || hero.ResolveLevel <= MaxResolveFor(quest.Difficulty));

    /// <summary>A hero whom a quest is two levels above or more says so when they are told to come along. They come all the same, and it costs them
    /// (<see cref="ResolveStress.SettingOut"/>).</summary>
    public const float Protests = 2f;

    /// <summary>What became of a hero who stayed behind so that the others got away.</summary>
    public const string CoveredTheRetreat = "sacrificed to cover the retreat";

    /// <summary>Resolve XP for a finished quest: 2 / 4 / 6 by length (DD1's values; not in its data files).</summary>
    public static int ResolveXp(QuestOffer quest) => quest.ResolveXp > 0 ? quest.ResolveXp : 2 * Math.Max(1, quest.Length);

    public static List<string> Apply(Estate estate, Dd1Campaign dd1, ExpeditionState expedition, IEnumerable<HeroOutcome> outcomes) =>
        Report(estate, dd1, expedition, outcomes).Log;

    /// <summary>
    /// Bring the party home and say how it went. Gold and heirlooms count success or not; gems are sold for DD1's
    /// value (<paramref name="items"/>); trinkets found go to the estate (rarity-only ones are rolled with
    /// <paramref name="trinketOfRarity"/>).
    /// </summary>
    /// <summary>
    /// DD1: abandoning a quest with retreat_party_kill_count (the Darkest Dungeon) costs that many random living heroes,
    /// who stay behind to hold off the fiends. Returns the outcomes with those heroes dead.
    /// </summary>
    public static List<HeroOutcome> RetreatSacrifices(QuestOffer quest, bool retreated, IEnumerable<HeroOutcome> outcomes, Rng rng)
    {
        var list = outcomes.ToList();
        if (!retreated || quest == null || quest.RetreatKillCount <= 0) return list;
        var living = list.Where(o => !o.Died).OrderBy(o => o.HeroId, StringComparer.Ordinal).ToList();
        for (int i = 0; i < quest.RetreatKillCount && living.Count > 0; i++)
        {
            var o = rng.Pick(living);
            living.Remove(o);
            o.Died = true;
            o.CauseOfDeath = CoveredTheRetreat;
        }
        return list;
    }

    /// <summary>
    /// Dungeon XP for finishing <paramref name="quest"/>. DD1 indexes progression.json's quest_completion_xp_table by
    /// the quest's length (the exe reads the quest's length field there; the Unity port agrees), and a plot quest
    /// whose completion_dungeon_xp is false (every boss and Darkest Dungeon quest) adds none.
    /// </summary>
    public static int ZoneXp(Dd1Campaign dd1, QuestOffer quest)
    {
        if (dd1 == null || quest == null || quest.MapName == Dungeon.PlotMap.Opening) return 0;      // the road leads past the region, not into it
        if (quest.IsPlot && dd1.Goals?.Plot.FirstOrDefault(p => p.Id == quest.PlotId) is { CompletionDungeonXp: false }) return 0;
        var table = dd1.ZoneXpPerQuest;
        return quest.Length >= 0 && quest.Length < table.Count ? table[quest.Length] : 0;
    }

    public static HomecomingReport Report(Estate estate, Dd1Campaign dd1, ExpeditionState expedition, IEnumerable<HeroOutcome> outcomes,
                                          ItemCatalog items = null, Func<string, string> trinketOfRarity = null,
                                          Func<string, IEnumerable<Dd1Buff>> equipmentBuffs = null,
                                          Town.IHeroCatalog catalog = null)
    {
        var report = new HomecomingReport { Quest = expedition.Quest };
        var log = report.Log;
        var quest = expedition.Quest;
        estate.LastReturnPlotId = quest?.PlotId;   // DD1's town background after a Darkest Dungeon part
        estate.NarratedThisVisit.Clear();
        var outcomeList = RetreatSacrifices(quest, expedition.Retreated, outcomes, estate.NextRng());
        bool wiped = outcomeList.Count > 0 && outcomeList.All(o => o.Died);
        bool success = expedition.QuestComplete && !expedition.Retreated && !wiped;
        report.Result = success ? "complete" : wiped ? "defeat" : "retreat";
        bool marks = catalog != null && dd1 != null && dd1.AfterQuest.Counts(expedition, success, outcomeList);
        report.JournalPages = JournalPages.Collect(estate, expedition.Pack, survived: outcomeList.Any(o => !o.Died));
        foreach (int page in report.JournalPages) report.Note($"Brought home journal page {page}.");

        // Survivors carry loot home even after a retreat. A wiped party recovers no pack goods.
        foreach (var kv in expedition.Pack.Items.Where(_ => !wiped).ToList())
        {
            if (kv.Value <= 0) continue;
            if (kv.Key == Currency.Gold || Currency.Heirlooms.Contains(kv.Key))
            {
                estate.Add(kv.Key, kv.Value);
                report.Loot[kv.Key] = (report.Loot.TryGetValue(kv.Key, out var had) ? had : 0) + kv.Value;
                log.Add($"Brought home {kv.Value} {kv.Key}");
            }
            else if (items?.Get(kv.Key) is { Type: "gem" } gem)
            {
                int value = gem.SellPrice * kv.Value;
                estate.Add(Currency.Gold, value);
                report.GemGold += value;
                report.Gems[kv.Key] = kv.Value;
                log.Add($"Sold {kv.Value} {kv.Key} for {value} gold");
            }
            else if (kv.Key.StartsWith("trinket:"))
            {
                string id = kv.Key.Substring(8);
                for (int i = 0; i < kv.Value; i++)
                {
                    string trinket = LootDrop.IsTrinketRarity(id) ? trinketOfRarity?.Invoke(id) : id;
                    if (trinket == null) continue;
                    estate.Trinkets.Add(trinket);
                    report.Trinkets.Add(trinket);
                    log.Add($"Found a trinket: {trinket}");
                }
            }
        }

        if (success && quest.ClearsRosterStress)
        {
            // DD1: a Darkest Dungeon win clears the stress of every hero on the roster (is_roster_stress_cleared_on_completion).
            foreach (var h in estate.Roster) { h.Stress = 0; h.Resolve?.Clear(); }
            report.Note("The victory lifts every heart in the Hamlet: all stress is gone.", ActivityEntryKind.Mountain, null, "darkest_dungeon_success_stress_bonus");
        }

        if (success)
        {
            foreach (var r in quest.Rewards)
            {
                var given = r;
                if (r.Type == "trinket")
                {
                    string trinket = LootDrop.IsTrinketRarity(r.Id) ? trinketOfRarity?.Invoke(r.Id) : r.Id;
                    if (trinket != null)
                    {
                        estate.Trinkets.Add(trinket);
                        report.Trinkets.Add(trinket);
                        given = new Reward(r.Type, r.Amount, trinket);
                    }
                }
                else estate.Add(r.Type, r.Amount);
                report.Rewards.Add(given);
                log.Add($"Quest reward: {given}");
            }
            // A new estate already counts the Old Road (Estate.QuestsCompleted starts at 1, as in DD1): it does not open anything twice.
            if (quest.MapName != Dungeon.PlotMap.Opening) estate.QuestsCompleted++;
            int zoneXp = ZoneXp(dd1, quest);
            if (zoneXp > 0)
            {
                estate.ZoneXp.TryGetValue(quest.Dungeon, out int had);
                estate.ZoneXp[quest.Dungeon] = had + zoneXp;
                int level = dd1.ZoneLevel(had + zoneXp);
                if (level > dd1.ZoneLevel(had))
                    report.Note($"{quest.Dungeon} is at level {level}.", ActivityEntryKind.Region, null, $"{Dungeon.ZoneBase.Of(quest.Dungeon)}_level_{level}_unlocked", "region:" + quest.Dungeon);
            }
            if (quest.IsPlot && quest.PlotId != null) estate.CompletedPlotQuests.Add(quest.PlotId);
        }
        else if (!wiped && quest.Stolen.Count > 0)
        {
            // DD1: whoever comes back from the Shrieker's perch has the lost trinkets with him, even if the bird still lives.
            estate.Trinkets.AddRange(quest.Stolen);
            report.Trinkets.AddRange(quest.Stolen);
            report.Rewards.AddRange(quest.Stolen.Select(t => new Reward("trinket", 1, t)));
            log.Add($"Brought {quest.Stolen.Count} lost trinkets back from the Shrieker's perch.");
        }

        // What the dead leave on the road is the bird's: what nobody took off them, what was left lying, a lost party's pack.
        var prey = new List<string>(expedition.LeftTrinkets);
        foreach (var o in outcomeList.Where(o => o.Died && !expedition.Stripped.Contains(o.HeroId)))
            prey.AddRange((o.Trinkets ?? estate.Hero(o.HeroId)?.Trinkets ?? new List<string>()).Where(t => !string.IsNullOrEmpty(t)));
        if (wiped)
        {
            prey.AddRange(quest.Stolen);
            foreach (var kv in expedition.Pack.Items.Where(kv => kv.Key.StartsWith("trinket:", StringComparison.Ordinal)))
                for (int i = 0; i < kv.Value; i++)
                    if ((LootDrop.IsTrinketRarity(kv.Key.Substring(8)) ? trinketOfRarity?.Invoke(kv.Key.Substring(8)) : kv.Key.Substring(8)) is { } lost) prey.Add(lost);
        }
        prey.RemoveAll(t => t == Talismans.Id);         // they come back by themselves
        estate.Nest.AddRange(prey);
        report.Stolen = prey.Count;
        if (prey.Count > 0)
            report.Note($"The Shrieker carried off {prey.Count} trinket{(prey.Count == 1 ? "" : "s")}. {estate.Nest.Count} lie in its nest.", ActivityEntryKind.Shrieker);
        var plot = quest.IsPlot ? dd1?.Goals?.Plot.FirstOrDefault(p => p.Id == quest.PlotId) : null;

        foreach (var o in outcomeList)
        {
            var hero = estate.Hero(o.HeroId);
            if (hero == null) continue;
            CaretakerGoals.Record(estate, hero);
            var result = new HeroResult { Id = hero.Id, Name = hero.Name, ClassId = hero.ClassId, ResolveBefore = hero.ResolveLevel };
            report.Heroes.Add(result);
            if (o.Died)
            {
                if (o.Quirks != null) hero.Quirks = o.Quirks.ToList();
                result.Died = true;
                result.Cause = o.CauseOfDeath;
                hero.IsDead = true;
                hero.Trinkets.Clear();          // the Shrieker's or the survivors' now
                hero.CauseOfDeath = o.CauseOfDeath;
                hero.WeekDied = estate.Week;
                estate.Roster.Remove(hero);
                estate.Graveyard.Add(hero);
                log.Add($"{hero.Name} did not return ({o.CauseOfDeath}).");
                continue;
            }
            var quirksBefore = hero.Quirks.ToList();
            hero.Stress = success && quest.ClearsRosterStress ? 0 : Math.Max(0,Math.Min(ResolveStress.Break,o.Stress));
            if (expedition.Retreated && dd1 != null && dd1.AbandonStressDd1 > 0)
            {
                // Town return caps at 100, preserving the affliction without a town heart attack.
                hero.Stress = Math.Min(ResolveStress.Break, hero.Stress + ResolveStress.Units(dd1.AbandonStressDd1));
                log.Add($"{hero.Name} suffers the stress of defeat.");
            }
            hero.Resolve = ResolveStress.Home(o.Resolve ?? hero.Resolve,hero.Stress);
            if (o.Quirks != null) hero.Quirks = o.Quirks;
            if (o.Trinkets != null) hero.Trinkets = Town.TrinketEquipment.RestoreSlots(hero.Trinkets, o.Trinkets);
            if (marks)
            {
                var rng = estate.NextRng();
                result.SetQuirks = dd1.AfterQuest.Grow(hero, catalog, dd1.QuirkLimits.MaxLockedNegative, rng);
                foreach (string quirk in dd1.AfterQuest.Gains(hero, o, success, hero.ResolveLevel, catalog, rng))
                    dd1.QuirkLimits.Apply(hero.Quirks, hero.LockedQuirks, quirk, catalog.IsPositive, catalog.IsDisease, rng, out _);
            }
            if (catalog != null && plot != null && Mark(success ? plot.MarksWon : plot.MarksLost, estate) is { } corvid)
                foreach (string quirk in corvid.Select(q => catalog.MapDd1Quirk(q, hero.ClassId)).Where(q => q != null))
                    dd1.QuirkLimits.Apply(hero.Quirks, hero.LockedQuirks, quirk, catalog.IsPositive, catalog.IsDisease, estate.NextRng(), out _);
            result.Stress = hero.Stress;
            result.NewQuirks = hero.Quirks.Except(quirksBefore).ToList();
            result.LostQuirks = quirksBefore.Except(hero.Quirks).ToList();
            if (success)
            {
                // Town events can send a party off with a resolve bonus (DD1 resolve_xp_bonus_percent).
                float bonus = expedition.PendingBuffs.TryGetValue(hero.Id, out var buffs)
                    ? buffs.Select(b => dd1.Buffs?.Get(b)).Where(b => b?.Stat == "resolve_xp_bonus_percent").Sum(b => b.Amount) : 0f;
                bonus += equipmentBuffs?.Invoke(hero.Id)?.Where(b => b?.Stat == "resolve_xp_bonus_percent" && b.Rule == "always").Sum(b => b.Amount) ?? 0f;
                result.XpGained = (int)Math.Round(ResolveXp(quest) * (1f + bonus));
                // Recruits who came with experience had less of it than their level stands for until 2 January 2027.
                hero.ResolveXp = Math.Max(hero.ResolveXp, dd1.HeroResolveThresholds[Math.Max(0, Math.Min(dd1.HeroResolveThresholds.Count - 1, hero.ResolveLevel))]) + result.XpGained;
                if (buffs != null)
                    hero.PendingBuffs.RemoveAll(b => buffs.Contains(b) && dd1.Buffs?.Get(b)?.DurationType == "quest_complete");
                int before = hero.ResolveLevel;
                hero.ResolveLevel = Math.Max(before, Math.Min(6, dd1.HeroResolveLevel(hero.ResolveXp)));
                if (hero.ResolveLevel > before)
                {
                    report.Note($"{hero.Name} reached resolve level {hero.ResolveLevel}.", ActivityEntryKind.LevelUp, hero, "is_now_a",
                        "hero:", "text:str_resolve_" + hero.ResolveLevel, "class:" + hero.ClassId, hero.ResolveLevel.ToString());
                }
            }
            result.ResolveAfter = hero.ResolveLevel;
            CaretakerGoals.Record(estate, hero);
            result.ResolveXp = hero.ResolveXp;
        }

        // DD1: when a seasoned party fails a Darkest Dungeon quest, the roster learns from it
        // (roster_buffs_to_apply_on_failure: +100% resolve XP on the next completed quest).
        var party = outcomeList.Select(o => estate.Hero(o.HeroId) ?? estate.Graveyard.FirstOrDefault(g => g.Id == o.HeroId)).Where(h => h != null).ToList();
        if (!success && quest.RosterBuffsOnFailure.Count > 0 && party.Count > 0 && party.Min(h => h.ResolveLevel) >= quest.RosterBuffMinResolve)
        {
            foreach (var h in estate.Roster)
                foreach (var b in quest.RosterBuffsOnFailure.Where(b => !h.PendingBuffs.Contains(b)))
                    h.PendingBuffs.Add(b);
            report.Note("The survivors' tales steel the Hamlet's heroes for their next quest.", ActivityEntryKind.Mountain, null, "darkest_dungeon_failure_bonus");
        }

        int talismans = Talismans.Return(estate);
        if (talismans > 0) report.Note(talismans == 1 ? "A Talisman of the Flame lies in the trunk again, still warm." : $"{talismans} Talismans of the Flame lie in the trunk again, still warm.");

        Shrieker.TakeBack(estate, estate.Quests.Where(q => q.Id == quest.Id && q != quest));
        estate.Quests.RemoveAll(q => q.Id == quest.Id);
        if (catalog != null && dd1 != null) Shrieker.Show(estate, dd1, catalog.TrinketRarity, CampaignRegions.Open(estate, dd1));
        log.Add(success ? $"Quest complete: {quest}." : expedition.Retreated ? $"The party retreated from {quest}." : $"Quest failed: {quest}.");
        CampaignJournal.Return(estate, report);
        return report;
    }

    /// <summary>One of a plot quest's marks, by weight.</summary>
    private static List<string> Mark(List<(List<string> Quirks, float Weight)> marks, Estate estate)
    {
        if (marks.Count == 0) return null;
        float at = (float)estate.NextRng().NextDouble() * marks.Sum(m => m.Weight);
        foreach (var (quirks, weight) in marks)
            if (weight > 0f && (at -= weight) < 0f) return quirks;
        return null;
    }
}

/// <summary>How an expedition ended, for the results screen.</summary>
public sealed class HomecomingReport
{
    public QuestOffer Quest;
    public string Result;                         // complete, retreat, defeat
    public List<HeroResult> Heroes = new();
    public Dictionary<string, int> Loot = new();  // gold and heirlooms brought home
    public Dictionary<string, int> Gems = new();
    public int GemGold;
    public List<string> Trinkets = new();
    /// <summary>How many the Shrieker carried off.</summary>
    public int Stolen;
    public List<int> JournalPages = new();
    public List<Reward> Rewards = new();
    public List<string> Log = new();
    /// <summary>What the caretaker writes down of the Log besides the quest itself. The other lines are the results page's business.</summary>
    public List<ActivityTownActor> MessageActors = new();

    internal void Note(string line, ActivityEntryKind kind = ActivityEntryKind.Note, HeroRecord hero = null, string story = null, params string[] words)
    {
        MessageActors.Add(CampaignJournal.Actor(hero, Log.Count, kind, story, words));
        Log.Add(line);
    }
}

public sealed class HeroResult
{
    public string Id, Name, ClassId, Cause;
    public bool Died;
    public int ResolveBefore, ResolveAfter, ResolveXp, XpGained;
    public float Stress;
    /// <summary>What they came home with or without; and which bad quirks have set for good.</summary>
    public List<string> NewQuirks = new(), LostQuirks = new(), SetQuirks = new();
}
