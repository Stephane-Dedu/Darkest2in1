using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>Everything the player can do in the Hamlet, and the end-of-week cycle. DD1 rules, DD2 heroes.</summary>
public sealed class Hamlet
{
    public Estate Estate { get; }
    public Dd1Campaign Dd1 { get; }
    public Buildings Buildings { get; }
    public IHeroCatalog Catalog { get; }
    public CampingSkills Camping { get; }

    public Hamlet(Estate estate, Dd1Campaign dd1, Buildings buildings, IHeroCatalog catalog, CampingSkills camping = null)
    {
        Estate = estate;
        Dd1 = dd1;
        Buildings = buildings;
        Catalog = catalog;
        Camping = camping;
    }

    /// <summary>A brand-new estate: DD1 starts you with two heroes, some gold, and the Ruins open.</summary>
    public static Estate NewEstate(int seed, Dd1Campaign dd1, Buildings buildings, IHeroCatalog catalog, CampingSkills camping = null)
    {
        var estate = new Estate { Seed = seed, RegionLayoutVersion = CampaignRegions.LayoutVersion, LairPlan = LairLine.Version, HelpCards = true };
        CampaignJournal.Initialize(estate);
        // DD1's new game (scripts/starting_save): the opening's wallet (heirlooms, no gold) and heroes.
        var start = dd1.Install != null ? StartingSave.Load(dd1.Install) : null;
        if (start != null && start.Wallet.Count > 0)
            foreach (var (type, amount) in start.Wallet.Where(w => w.Amount > 0)) estate.Add(type, amount);
        else estate.Add(Currency.Gold, 500);
        // The Ruins tutorial (plot_tutorial_crypts) is DD1's first quest on the board, played like any plot quest.
        var hamlet = new Hamlet(estate, dd1, buildings, catalog, camping);
        var rng = estate.NextRng();
        if (start != null && start.Heroes.Count > 0)
            foreach (var h in start.Heroes) estate.Roster.Add(hamlet.StartingHero(h, rng));
        else
            foreach (var cls in new[] { "man_at_arms", "highwayman" })
                estate.Roster.Add(hamlet.MakeHero(catalog.RecruitableClasses.Contains(cls) ? cls : rng.Pick(catalog.RecruitableClasses), rng));
        estate.OpeningRaidPending = start?.Opening != null && estate.Roster.Count > 0;
        hamlet.RefreshWeek(first: true);
        return estate;
    }

    /// <summary>
    /// DD1's opening raid for this new estate (scripts/starting_save): the quest, its party in DD1's order (Reynauld in
    /// front, then Dismas) and its pack (2 provisions). Null once it has been played. The road runs through DD2's region
    /// in the Weald's place, unless the player has closed that one.
    /// </summary>
    public (QuestOffer Quest, List<HeroRecord> Party, Expedition.Inventory Pack)? OpeningRaid()
    {
        if (!Estate.OpeningRaidPending || Dd1.Install == null) return null;
        var start = StartingSave.Load(Dd1.Install);
        var quest = start.OpeningQuest(Estate.NextSeed());
        if (quest == null) return null;
        if (CampaignRegions.MainFor(quest.Dungeon) is { } region && CampaignRegions.Enabled(Estate, region)) quest.Dungeon = region;
        var party = start.Opening.PartyOrder.Select(i => i < start.Heroes.Count ? Estate.Roster.FirstOrDefault(h => h.Name == start.Heroes[i].Name) : null)
                         .Where(h => h != null).ToList();
        if (party.Count == 0) party = Estate.Roster.Take(4).ToList();
        var pack = new Expedition.Inventory();
        if (start.Opening.Provisions > 0) pack.Add(Expedition.Supply.Food, start.Opening.Provisions);
        return (quest, party, pack);
    }

    /// <summary>DD1 classes DD2 may have no hero for, and the DD2 hero that plays them (the Crusader, without DD2's DLC:
    /// a front-line protector).</summary>
    public static readonly IReadOnlyDictionary<string, string> Dd2StandIn = new Dictionary<string, string>
    {
        ["crusader"] = "man_at_arms",
    };

    /// <summary>One of DD1's opening heroes (Reynauld, Dismas) with their own name, quirks and stress.</summary>
    public HeroRecord StartingHero(StartingSave.Hero h, Rng rng)
    {
        string cls = h.Dd1Class;
        if (!Catalog.RecruitableClasses.Contains(cls))
            cls = Dd2StandIn.TryGetValue(cls ?? "", out var stand) && Catalog.RecruitableClasses.Contains(stand) ? stand : rng.Pick(Catalog.RecruitableClasses);
        var hero = new HeroRecord
        {
            Id = Estate.NewId(),
            ClassId = cls,
            Name = h.Name,
            ResolveXp = h.ResolveXp,
            Stress = ResolveStress.Units(h.Stress),
            WeekRecruited = Estate.Week,
        };
        foreach (var q in h.Quirks.Select(q => Catalog.MapDd1Quirk(q, cls)).Where(q => q != null).Distinct()) hero.Quirks.Add(q);
        if (Camping != null) hero.CampingSkills = Camping.Starting(cls, rng, given: h.CampingSkills);
        return hero;
    }

    // ---------------- Stagecoach ----------------

    /// <param name="experience">What an experienced recruit brings; null for a newcomer.</param>
    public HeroRecord MakeHero(string classId, Rng rng, ExperiencedRecruit experience = null)
    {
        int level = experience?.Level ?? 0;
        var hero = new HeroRecord
        {
            Id = Estate.NewId(),
            ClassId = classId,
            Name = Catalog.RandomName(classId, rng),
            ResolveLevel = level,
            ResolveXp = Dd1.HeroResolveThresholds[Math.Min(level, Dd1.HeroResolveThresholds.Count - 1)],
            WeekRecruited = Estate.Week,
            WeaponRank = RankAt(classId, Weapon, level),
            ArmorRank = RankAt(classId, Armour, level),
            SkillsToTell = experience?.CombatSkills,
        };
        // DD1 recruits arrive with one positive and one negative quirk.
        hero.Quirks.AddRange(Catalog.StartingQuirks(classId, rng, positives: 1 + (experience?.Positives ?? 0), negatives: 1 + (experience?.Negatives ?? 0)));
        if (Camping != null) hero.CampingSkills = Camping.Starting(classId, rng, experience?.CampingSkills ?? 0);
        return hero;
    }

    /// <summary>The rank of steel that a resolve level allows.</summary>
    private int RankAt(string classId, string slot, int level) =>
        level <= 0 ? 0 : Dd1.HeroUpgrades?.Equipment(classId, slot).TakeWhile(l => l.Resolve <= level).Count() ?? 0;

    /// <summary>
    /// Writes down what the experienced recruits have learned: a few skills more than a newcomer knows, and each of their skills trained as
    /// far as their resolve allows. Which skills a class has DD2 only tells once it has loaded the class, so this waits for that.
    /// </summary>
    /// <param name="skillsOf">The skills of a class, and whether every hero of the class starts with them; null while they are not known.</param>
    public void WriteDownTraining(Func<string, IReadOnlyList<KeyValuePair<string, bool>>> skillsOf)
    {
        foreach (var hero in Estate.Recruits) WriteDownTraining(hero, skillsOf);
        foreach (var hero in Estate.Roster) WriteDownTraining(hero, skillsOf);
    }

    private void WriteDownTraining(HeroRecord hero, Func<string, IReadOnlyList<KeyValuePair<string, bool>>> skillsOf)
    {
        if (hero.SkillsToTell is not { } more || skillsOf(hero.ClassId) is not { } skills) return;
        hero.SkillsToTell = null;
        var others = skills.Where(s => !s.Value && !hero.LearnedSkills.Contains(s.Key)).Select(s => s.Key).ToList();
        Estate.NextRng().Shuffle(others);
        hero.LearnedSkills.AddRange(others.Take(more));
        foreach (string id in skills.Where(s => s.Value).Select(s => s.Key).Concat(hero.LearnedSkills))
        {
            int level = 1;
            while (SkillLevels.Next(Dd1.HeroUpgrades, hero.ClassId, id, level) is { } next && next.Resolve <= hero.ResolveLevel) level++;
            Train(hero, id, level);
        }
    }

    private static void Train(HeroRecord hero, string skillId, int level)
    {
        if (level > 1) hero.SkillRanks[skillId] = level;
        if (level >= SkillLevels.Mastered && !hero.MasteredSkills.Contains(skillId)) hero.MasteredSkills.Add(skillId);
    }

    public bool CanRecruit => Estate.Roster.Count < Buildings.RosterSize(Estate);

    public bool Recruit(string recruitId)
    {
        var hero = Estate.Recruits.FirstOrDefault(h => h.Id == recruitId);
        if (hero == null || !CanRecruit) return false;
        Estate.Recruits.Remove(hero);
        if (hero.FromGraveyard)
        {
            // Back from the grave; the others offered with them stay dead ("Only ONE ... can be returned").
            foreach (var other in Estate.Recruits.Where(r => r.FromGraveyard).ToList())
            {
                other.FromGraveyard = false;
                Estate.Recruits.Remove(other);
            }
            Estate.Graveyard.Remove(hero);
            hero.FromGraveyard = false;
            hero.IsDead = false;
            hero.CauseOfDeath = null;
        }
        hero.WeekRecruited = Estate.Week;
        Estate.Roster.Add(hero);
        return true;
    }

    /// <summary>Why this hero can't be let go, or null. A hero staying in a building or gone missing can't be dismissed
    /// (the Unity port: status Available only; a stay is cancelled, and refunded, first), nor the last one
    /// (DD1's str_hero_cant_dismiss_confirm: "You need at least 1 hero to venture on").</summary>
    public string WhyCantDismiss(HeroRecord hero)
    {
        if (hero == null || !Estate.Roster.Contains(hero)) return "Unknown";
        if (hero.MissingWeeks > 0) return "Missing.";
        if (hero.Activity != null) return "Busy: take them out of the building first.";
        if (!Estate.Roster.Any(h => h != hero && !h.IsDead)) return "LastHero";
        return null;
    }

    /// <summary>DD1 asks again (str_hero_dismiss_warning_confirm) when fewer than four heroes would be left to embark.</summary>
    public bool DismissLeavesTooFew(HeroRecord hero) =>
        Estate.Roster.Count(h => h != hero && !h.IsDead && h.MissingWeeks == 0) < 4;

    public bool Dismiss(string heroId)
    {
        var hero = Estate.Hero(heroId);
        if (WhyCantDismiss(hero) != null) return false;
        CaretakerGoals.Record(Estate, hero);
        Estate.Roster.Remove(hero);
        foreach (var t in hero.WornTrinkets) Estate.Trinkets.Add(t);
        return true;
    }

    // ---------------- Abbey and Tavern ----------------

    public IEnumerable<ActivityDef> OpenActivities =>
        Buildings.Activities.Where(a => Buildings.IsOpen(a.Building, Estate));

    public int UsedSlots(string activityKey) => Estate.Roster.Count(h => h.Activity == activityKey);

    public const string QuirkForbids = "Refuses: a quirk forbids it.";

    /// <summary>What a hero with this quirk will not do in town.</summary>
    public IEnumerable<ActivityDef> Refused(string quirkId) => quirkId == null ? Enumerable.Empty<ActivityDef>()
        : Buildings.Activities.Where(a => a.ForbiddenQuirks.Any(q => Catalog.MapDd1Quirk(q) == quirkId));

    /// <summary>The same as it is easiest told: what they will not do, or the one thing that is left when they refuse all else. Null: they
    /// do not mind.</summary>
    public (bool Only, IReadOnlyList<ActivityDef> Services)? Picky(string quirkId)
    {
        var refused = Refused(quirkId).ToList();
        if (refused.Count == 0) return null;
        var left = Buildings.Activities.Where(a => a.ForbiddenQuirks.Any() && !refused.Contains(a)).ToList();
        return left.Count == 1 && refused.Count > 1 ? (true, left) : (false, refused);
    }

    public string WhyCantDo(HeroRecord hero, ActivityDef activity)
    {
        if (hero == null || activity == null) return "Unknown";
        if (!Buildings.IsOpen(activity.Building, Estate)) return "The building is not open yet.";
        if (!hero.IsAvailable) return hero.MissingWeeks > 0 ? "Missing." : "Busy.";
        if (UsedSlots(activity.Key) >= activity.Slots(Estate)) return "No free slot.";
        var banned = activity.ForbiddenQuirks.Select(q => Catalog.MapDd1Quirk(q)).Where(q => q != null);
        if (hero.Quirks.Any(banned.Contains)) return QuirkForbids;
        if (Locked(activity)) return "Closed this week.";
        var cost = ActivityCost(activity);
        if (cost != null && Estate.Get(cost.Type) < cost.Amount) return "Not enough " + cost.Type + ".";
        return null;
    }

    public bool StartActivity(string heroId, string activityKey)
    {
        var hero = Estate.Hero(heroId);
        var activity = Buildings.Activity(activityKey);
        if (WhyCantDo(hero, activity) != null) return false;
        var cost = ActivityCost(activity);
        if (cost != null) Estate.Add(cost.Type, -cost.Amount);
        hero.Activity = activityKey;
        hero.ActivityPayment = cost ?? new Reward(Currency.Gold, 0);
        return true;
    }

    public void CancelActivity(string heroId)
    {
        var hero = Estate.Hero(heroId);
        if (hero == null || hero.Activity == null || hero.ActivityLocked) return;
        // DD1 refunds a cancelled stay (what was paid this week) or treatment.
        var payment = hero.ActivityPayment;
        // Older saves have no receipt. Keep their existing cancellation behaviour; new bookings retain even a
        // zero payment, so discounts, town events and a reload cannot change what is returned.
        if (payment == null)
        {
            if (Buildings.Activity(hero.Activity) is { } a) payment = ActivityCost(a);
            else if (hero.Activity.StartsWith("sanitarium.")) payment = TreatmentCost(hero, hero.ActivityTarget);
        }
        if (payment != null) Estate.Add(payment.Type, payment.Amount);
        hero.Activity = null;
        hero.ActivityTarget = null;
        hero.ActivityPayment = null;
    }

    // ---------------- Sanitarium ----------------

    public Reward TreatmentCost(HeroRecord hero, string quirkId)
    {
        if (Catalog.IsDisease(quirkId)) return Buildings.DiseaseTreatmentCost(Estate);
        if (Catalog.IsPositive(quirkId)) return Buildings.QuirkTreatmentCost(Estate, "positive");
        return Buildings.QuirkTreatmentCost(Estate, hero.LockedQuirks.Contains(quirkId) ? "permanent_negative" : "negative");
    }

    /// <summary>Why the Sanitarium can't lock this positive quirk in (DD1: at most quirks_max_locked_positive 3
    /// locked), or null.</summary>
    public string WhyCantLock(HeroRecord hero, string quirkId)
    {
        if (hero == null || !Catalog.IsPositive(quirkId) || Catalog.IsDisease(quirkId)) return null;
        if (hero.LockedQuirks.Contains(quirkId)) return "Already locked in";
        int locked = hero.LockedQuirks.Count(q => Catalog.IsPositive(q) && !Catalog.IsDisease(q));
        return locked >= Dd1.QuirkLimits.MaxLockedPositive ? $"{hero.Name} already has {Dd1.QuirkLimits.MaxLockedPositive} locked quirks" : null;
    }

    public bool StartTreatment(string heroId, string quirkId)
    {
        var hero = Estate.Hero(heroId);
        if (hero == null || !hero.IsAvailable || !hero.Quirks.Contains(quirkId)) return false;
        if (WhyCantLock(hero, quirkId) != null) return false;
        if (!Buildings.IsOpen(Buildings.Sanitarium, Estate)) return false;
        string activity = Catalog.IsDisease(quirkId) ? "sanitarium.disease_treatment" : "sanitarium.treatment";
        if (Estate.Roster.Count(h => h.Activity == activity) >= Buildings.SanitariumSlots(Estate, activity.Split('.')[1])) return false;
        var cost = TreatmentCost(hero, quirkId);
        if (cost == null || Estate.Get(cost.Type) < cost.Amount) return false;
        Estate.Add(cost.Type, -cost.Amount);
        hero.Activity = activity;
        hero.ActivityTarget = quirkId;
        hero.ActivityPayment = cost;
        return true;
    }

    // ---------------- Upgrades ----------------

    public bool BuyUpgrade(string treeId, string code)
    {
        string building = treeId.Split('.')[0];
        if (!Buildings.IsOpen(building, Estate) || !Buildings.Trees.TryBuy(Estate, treeId, code)) return false;
        CampaignJournal.BuildingUpgrade(Estate, building, treeId, code, Buildings.Trees.Percent(Estate, building));
        return true;
    }

    // ---- Guild: DD1's five levels of a combat skill (SkillLevels), the first of which teaches it ----

    private float GuildDiscount => Tiers.TotalDiscount(Buildings.Data(Buildings.Guild)["combat_skill_cost_discount_upgrades"], Estate);
    private int Discounted(int gold) => (int)System.Math.Round(gold * System.Math.Max(0f, 1f - GuildDiscount));

    public int PathTrainingCost => Discounted(HeroPaths.TrainingGold);

    public string WhyCantTrainPath(HeroRecord hero, Core.Dd2Data.HeroPathCatalog catalog, string pathId, bool expeditionActive) =>
        HeroPaths.Refusal(Estate, hero, catalog, pathId, expeditionActive, Buildings.IsOpen(Buildings.Academy, Estate), PathTrainingCost);

    public bool TrainPath(string heroId, Core.Dd2Data.HeroPathCatalog catalog, string pathId, bool expeditionActive) =>
        HeroPaths.Train(Estate, Estate.Hero(heroId), catalog, pathId, expeditionActive, Buildings.IsOpen(Buildings.Academy, Estate), PathTrainingCost);

    /// <summary>What the next level of a hero's skill asks for; null when the Guild has nothing left to teach.</summary>
    /// <param name="known">The hero has the skill (one of DD2's starting skills, or learned here).</param>
    public HeroUpgradeLevel NextSkillLevel(HeroRecord hero, string skillId, bool known) =>
        SkillLevels.Next(Dd1.HeroUpgrades, hero.ClassId, skillId, SkillLevels.Of(hero, skillId, known));

    public int SkillCost(HeroRecord hero, string skillId, bool known) => Discounted(NextSkillLevel(hero, skillId, known)?.Gold ?? 0);

    public string WhyCantTrainSkill(HeroRecord hero, string skillId, bool known)
    {
        if (!Buildings.IsOpen(Buildings.Guild, Estate)) return "The Guild is not open";
        if (hero.MissingWeeks > 0) return "Missing";
        var next = NextSkillLevel(hero, skillId, known);
        if (next == null) return "Nothing left to teach";
        // DD1's own name for the Guild's upgrades that open the levels.
        if (!next.Prerequisites.All(Estate.Upgrades.Contains)) return "Needs Instructor Mastery " + next.Code;
        if (hero.ResolveLevel < next.Resolve) return $"Needs resolve {next.Resolve}";
        if (Estate.Get(Currency.Gold) < SkillCost(hero, skillId, known)) return "Not enough gold";
        return null;
    }

    public bool TrainSkill(string heroId, string skillId, bool known)
    {
        var hero = Estate.Hero(heroId);
        if (hero == null || WhyCantTrainSkill(hero, skillId, known) != null) return false;
        int level = SkillLevels.Of(hero, skillId, known) + 1;
        Estate.Add(Currency.Gold, -SkillCost(hero, skillId, known));
        if (level == 1) hero.LearnedSkills.Add(skillId);
        Train(hero, skillId, level);
        CampaignJournal.Town(Estate, level == 1 ? $"The Guild teaches {hero.Name} a new technique."
            : level == SkillLevels.Mastered ? $"The Guild masters {hero.Name}'s technique." : $"The Guild trains {hero.Name}'s technique (level {level}).", hero);
        return true;
    }

    // ---- Survivalist: teach the camping skills a hero doesn't know yet (DD1 starts heroes with three) ----

    public int CampSkillCost(CampSkill skill)
    {
        float discount = Tiers.TotalDiscount(Buildings.Data(Buildings.Survivalist)["camping_skill_cost_discount_upgrades"], Estate);
        return (int)System.Math.Round(skill.TeachCost * System.Math.Max(0f, 1f - discount));
    }

    public string WhyCantLearnCampSkill(HeroRecord hero, string skillId)
    {
        var skill = Camping?.Get(skillId);
        if (skill == null) return "Unknown skill";
        if (!Buildings.IsOpen(Buildings.Survivalist, Estate)) return "The Survivalist is not here yet";
        if (hero.MissingWeeks > 0) return "Missing";
        if (hero.CampingSkills.Contains(skillId)) return "Known";
        if (!Camping.ForClass(hero.ClassId).Contains(skillId)) return "Not for this class";
        if (Estate.Get(Currency.Gold) < CampSkillCost(skill)) return "Not enough gold";
        return null;
    }

    public bool LearnCampSkill(string heroId, string skillId)
    {
        var hero = Estate.Hero(heroId);
        if (hero == null || WhyCantLearnCampSkill(hero, skillId) != null) return false;
        Estate.Add(Currency.Gold, -CampSkillCost(Camping.Get(skillId)));
        CampingKit.Learn(hero, skillId);
        CampaignJournal.Town(Estate, $"The Survivalist teaches {hero.Name} a new camping skill.", hero);
        return true;
    }

    // ---- Blacksmith: weapon and armour ranks (DD1 per-class trees, gated by the Blacksmith's own upgrades) ----

    public const string Weapon = "weapon", Armour = "armour";

    public int Rank(HeroRecord hero, string slot) => slot == Weapon ? hero.WeaponRank : hero.ArmorRank;

    /// <summary>The next weapon or armour level for this hero, or null at the top.</summary>
    public HeroUpgradeLevel NextEquipment(HeroRecord hero, string slot)
    {
        var levels = Dd1.HeroUpgrades?.Equipment(hero.ClassId, slot);
        int rank = Rank(hero, slot);
        return levels != null && rank < levels.Count ? levels[rank] : null;
    }

    /// <summary>A town event can make the Blacksmith's next weapon or armour upgrades free.</summary>
    public bool FreeEquipment(string slot) => Estate.TownEventFreeUpgrades > 0 && EventData("upgrade_tag_free").Any(d => d.Str == slot);

    /// <summary>Gold for the next level, after the Blacksmith's discount upgrades and what the hero can haggle.</summary>
    public int EquipmentCost(HeroRecord hero, HeroUpgradeLevel level)
    {
        string slot = level.TreeId.EndsWith(".weapon") ? Weapon : Armour;
        if (FreeEquipment(slot)) return 0;
        float discount = Tiers.TotalDiscount(Buildings.Data(Buildings.Blacksmith)["equipment_cost_discount_upgrades"], Estate) + FromQuirks(hero, "upgrade_discount", slot);
        return (int)System.Math.Round(level.Gold * System.Math.Max(0f, 1f - discount));
    }

    /// <summary>What a hero's quirks add to something in the Hamlet, by DD1's rules.</summary>
    private float FromQuirks(HeroRecord hero, string stat, string sub = "", string activity = null)
    {
        var now = new Dd1TrinketEffect.Moment { Torch = 100f, Life = 1f, Stress = Told(hero.Stress), Activity = activity };
        return Dd1.Quirks.Buffs(hero.Quirks).Where(b => b.Stat == stat && b.Sub == sub && Dd1TrinketEffect.Holds(b, now)).Sum(b => b.Amount);
    }

    public string WhyCantUpgradeEquipment(HeroRecord hero, string slot)
    {
        if (!Buildings.IsOpen(Buildings.Blacksmith, Estate)) return "The Blacksmith is not open";
        if (hero.MissingWeeks > 0) return "Missing";
        var next = NextEquipment(hero, slot);
        if (next == null) return "Fully upgraded";
        // The previous level of the hero's own tree is implied by the rank; the building's level is not.
        var missing = next.Prerequisites.Where(p => !p.StartsWith(next.TreeId + ":")).FirstOrDefault(p => !Estate.Upgrades.Contains(p));
        if (missing != null) return "Needs a Blacksmith upgrade";
        if (hero.ResolveLevel < next.Resolve) return $"Needs resolve {next.Resolve}";
        if (Estate.Get(Currency.Gold) < EquipmentCost(hero, next)) return "Not enough gold";
        return null;
    }

    public bool UpgradeEquipment(string heroId, string slot)
    {
        var hero = Estate.Hero(heroId);
        if (hero == null || WhyCantUpgradeEquipment(hero, slot) != null) return false;
        Estate.Add(Currency.Gold, -EquipmentCost(hero, NextEquipment(hero, slot)));
        if (FreeEquipment(slot)) Estate.TownEventFreeUpgrades--;
        if (slot == Weapon) hero.WeaponRank++; else hero.ArmorRank++;
        CampaignJournal.Town(Estate, $"The Blacksmith improves {hero.Name}'s {slot} (rank {Rank(hero, slot) + 1}).", hero);
        return true;
    }

    // ---------------- End of week ----------------

    /// <summary>
    /// The party embarked (or the player chose to skip): resolve every town activity, then roll the next week's
    /// recruits, wagon stock and quest board. DD1 advances the week once per expedition.
    /// </summary>
    /// <param name="away">Heroes leaving on the expedition: they are not idle in town, so they get no rest.</param>
    public List<string> EndWeek(IEnumerable<string> away = null)
    {
        var gone = new HashSet<string>(away ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        CampaignJournal.Initialize(Estate);
        var notes = new WeekNotes();
        var rng = Estate.NextRng();

        foreach (var hero in Estate.Roster.ToList())
        {
            if (hero.MissingWeeks > 0)
            {
                string from = hero.MissingFrom ?? "";
                if (--hero.MissingWeeks == 0)
                {
                    hero.MissingFrom = null;
                    notes.Add(hero, $"{hero.Name} has returned to the Hamlet.", from == "" ? null : Story(from, "go_missing_found"), Building(from), "hero:");
                }
                else notes.Add(hero, $"{hero.Name} is still missing.", from == "" ? null : "still_missing", Building(from), "hero:");
                continue;
            }
            if (hero.Activity == null && gone.Contains(hero.Id)) continue;
            if (hero.Activity == null)
            {
                // DD1: idle heroes shed a little stress each visit; a town event can multiply it.
                float dd1Relief = Dd1.IdleStressHeal * (1f + EventData("idle_buff").Sum(d => Dd1.Buffs?.Get(d.Str)?.Amount ?? 0f));
                float idleRelief = ToDd2Points(dd1Relief, rng);
                if (idleRelief > 0 && hero.Stress > 0)
                {
                    float was = hero.Stress;
                    hero.Stress = Math.Max(0, hero.Stress - idleRelief);
                    if (hero.Stress == 0) hero.Resolve?.Clear();
                    notes.Add(hero, CaretakerWords.Rested(hero.Name, Told(was), Told(hero.Stress)));
                }
                continue;
            }

            // This week's payment has bought its service. A side effect may keep the hero in the building,
            // but cancelling that later stay must not refund a week of treatment already received.
            hero.ActivityPayment = new Reward(Currency.Gold, 0);
            if (hero.Activity.StartsWith("sanitarium."))
                FinishTreatment(hero, rng, notes);
            else if (Buildings.Activity(hero.Activity) is { } activity)
                FinishActivity(hero, activity, rng, notes);

            if (!hero.ActivityLocked)
            {
                hero.Activity = null;
                hero.ActivityTarget = null;
                hero.ActivityPayment = null;
            }
            else hero.ActivityLocked = false; // locked for one more week only
        }

        var burnt = PayForTheIgnored(rng, notes);
        Estate.Week++;
        RefreshWeek();
        CampaignJournal.TownResults(Estate, notes.Lines, notes.Actors, burnt);
        if (CurrentEvent is { } ev)
            CampaignJournal.Town(Estate, $"Town Event: {ev.Id.Replace('_', ' ')}.", null, ActivityEntryKind.TownEvent, "town_event_started", "text:town_event_title_" + ev.Id);
        return notes.Lines;
    }

    /// <summary>A week's entries as they are written: the plain line, whom it is about, and DD1's sentence for it with its words.</summary>
    private sealed class WeekNotes
    {
        public readonly List<string> Lines = new();
        public readonly List<ActivityTownActor> Actors = new();

        public void Add(HeroRecord hero, string line, string story = null, params string[] words) =>
            Add(hero, line, ActivityEntryKind.HeroActivity, story, words);

        public void Add(HeroRecord hero, string line, ActivityEntryKind kind, string story, params string[] words)
        {
            Actors.Add(CampaignJournal.Actor(hero, Lines.Count, kind, story, story == null ? Array.Empty<string>() : words));
            Lines.Add(line);
        }
    }

    /// <summary>DD1's sentences for an activity go by its bare name: "bar_stress_relief_story".</summary>
    private static string Story(string activity, string what) => activity.Substring(activity.LastIndexOf('.') + 1) + "_" + what + "_story";

    /// <summary>They begin with the building: "Tavern: …".</summary>
    private static string Building(string activity) => "text:town_name_" + activity.Split('.')[0];

    /// <summary>
    /// DD1's brigands at the door: the week is over, their quest is still on the board, and some of what the Hamlet had built is ash. A party that
    /// went and failed has at least kept them busy, and nothing burns. Which levels go DD1 leaves to chance; here none that others stand on.
    /// </summary>
    private List<ActivityBuildingUpgrade> PayForTheIgnored(Rng rng, WeekNotes notes)
    {
        var burnt = new List<ActivityBuildingUpgrade>();
        foreach (var quest in Estate.Quests.Where(q => q.PlotId != null))
        {
            var plot = Dd1.Goals?.Plot.FirstOrDefault(p => p.Id == quest.PlotId);
            if (plot == null || plot.LostWhenIgnored.Count == 0) continue;
            notes.Add(null, "Town Event: Quest failed. Nobody went, and the Hamlet paid for it.", ActivityEntryKind.TownEvent, "town_event_upgrade_destroyed",
                "text:town_event_title_" + Dd1.TownEvents?.Bringing(plot.Id)?.Id);
            foreach (var (tag, amount) in plot.LostWhenIgnored)
            foreach (var level in Buildings.Trees.Burn(Estate, tag, amount, rng))
            {
                string building = level.TreeId.Split('.')[0];
                burnt.Add(new ActivityBuildingUpgrade
                {
                    MessageIndex = notes.Lines.Count, Building = building, Tree = level.TreeId, Code = level.Code, Lost = true,
                    Percent = Buildings.Trees.Percent(Estate, building)
                });
                notes.Lines.Add($"{building.Replace('_', ' ')}: an upgrade was destroyed.");
            }
        }
        return burnt;
    }

    private void FinishActivity(HeroRecord hero, ActivityDef activity, Rng rng, WeekNotes notes)
    {
        var (low, high) = activity.StressHeal(Estate);
        int dd1Heal = (int)Math.Round(rng.Range(low, high) * Restfulness(activity, hero));
        float points = ToDd2Points(dd1Heal, rng);
        float before = hero.Stress;
        hero.Stress = Math.Max(0, hero.Stress - points);
        string cured = hero.Stress == 0 && hero.Resolve is { Virtuous: false } ? hero.Resolve.TraitId : null;
        if (hero.Stress == 0) hero.Resolve?.Clear();
        string line = $"{hero.Name} spent the week in the {Place(activity)}: stress {Told(before)} → {Told(hero.Stress)}.", relief = (Told(before) - Told(hero.Stress)).ToString();
        if (cured == null) notes.Add(hero, line, Story(activity.Key, "stress_relief"), Building(activity.Key), "hero:", relief);
        else notes.Add(hero, line, Story(activity.Key, "stress_relief_affliction_cured"), Building(activity.Key), "hero:", relief, "text:str_affliction_name_" + cured);

        if (!rng.Chance(activity.SideEffectChance)) return;
        var effect = PickWeighted(activity.SideEffects, rng, o => Likely(activity, o, hero));
        if (effect != null) ApplySideEffect(hero, activity, effect, rng, notes);
    }

    /// <summary>How much one of an activity's side effects weighs for this hero against the others: a bad gambler loses more often than
    /// anybody else, a skilled one wins.</summary>
    public float Likely(ActivityDef activity, JObject sideEffect, HeroRecord hero) =>
        Weight(sideEffect) + FromQuirks(hero, "activity_side_effect_chance", (string)sideEffect["type"], activity.Id);

    /// <summary>Stress as every page shows it: DD1's points, 0 to 200.</summary>
    private static int Told(float stress) => (int)Math.Round(ResolveStress.Dd1(stress));

    /// <summary>What DD1's pages call the place an activity is done in.</summary>
    private static string Place(ActivityDef activity) => activity.Id.Substring(activity.Id.LastIndexOf('.') + 1) switch
    {
        "bar" => "Bar", "gambling" => "Gambling Hall", "brothel" => "Brothel",
        "meditation" => "Cloister", "prayer" => "Transept", "flagellation" => "Penance Hall",
        _ => activity.Building,
    };

    private void ApplySideEffect(HeroRecord hero, ActivityDef activity, JObject effect, Rng rng, WeekNotes notes)
    {
        var options = effect["data"] as JArray ?? new JArray();
        var pick = PickWeighted(options, rng);
        void Note(string line, string what, params string[] words) =>
            notes.Add(hero, line, Story(activity.Key, what), new[] { Building(activity.Key), "hero:" }.Concat(words).ToArray());
        switch ((string)effect["type"])
        {
            case "activity_lock":
                hero.ActivityLocked = true;
                Note($"{hero.Name} refuses to leave the {Place(activity)}.", "activity_lock");
                break;
            case "go_missing":
                hero.MissingWeeks = (int?)pick?["duration"] ?? 1;
                hero.MissingFrom = activity.Key;
                Note($"{hero.Name} has gone missing for {hero.MissingWeeks} week(s).", "go_missing");
                break;
            case "add_quirk":
                string dd1Quirk = (string)pick?["quirk_library_name"];
                var quirk = Catalog.MapDd1Quirk(dd1Quirk, hero.ClassId);
                string replaced = Dd1.QuirkLimits.Apply(hero.Quirks, hero.LockedQuirks, quirk, Catalog.IsPositive, Catalog.IsDisease, rng, out bool gained);
                if (!gained) break;
                if (replaced == null) Note($"{hero.Name} gained a quirk: {quirk}.", "add_quirk_" + dd1Quirk, "quirk:" + quirk);
                else Note($"{hero.Name} gained a quirk: {quirk} (replacing {replaced}).", "add_quirk_" + dd1Quirk, "quirk:" + quirk, "replaced:" + replaced);
                break;
            case "apply_buff":
                var buffs = (pick?["buff_library_ids"] as JArray ?? new JArray()).Select(b => (string)b).ToList();
                hero.PendingBuffs.AddRange(buffs);
                string felt = "add_buff_" + buffs.FirstOrDefault();
                Note($"{hero.Name} leaves the {Place(activity)} worse for wear.", felt, "text:str_" + Story(activity.Key, felt) + "_desc");
                break;
            case "add_currency":
                string won = (string)pick?["type"] ?? Currency.Gold;
                int gain = (int?)pick?["amount"] ?? 0;
                Estate.Add(won, gain);
                Note($"{hero.Name} won {gain} {won}.", "currency_gained", gain.ToString());
                break;
            case "remove_currency":
                int amount = Math.Min(Estate.Get((string)pick?["type"] ?? Currency.Gold), (int?)pick?["amount"] ?? 0);
                Estate.Add((string)pick?["type"] ?? Currency.Gold, -amount);
                Note($"{hero.Name} lost {amount} gold.", "currency_lost", amount.ToString());
                break;
            case "add_trinket":
                var found = Catalog.RandomTrinket((string)pick?["rarity"], rng);
                if (found == null) break;
                Estate.Trinkets.Add(found);
                Note($"{hero.Name} came back with a trinket: {found}.", "add_trinket", "trinket:" + found);
                break;
            case "remove_trinket":
                if (hero.WornTrinkets.Any())
                {
                    var lost = rng.Pick(hero.WornTrinkets.ToList());
                    hero.SetTrinket(hero.Trinkets.IndexOf(lost), null);
                    Note($"{hero.Name} lost a trinket: {lost}.", "remove_trinket", "trinket:" + lost);
                }
                break;
        }
    }

    private void FinishTreatment(HeroRecord hero, Rng rng, WeekNotes notes)
    {
        string target = hero.ActivityTarget;
        if (target == null) return;
        void Note(string line, string story, string cured) => notes.Add(hero, line, story, Building(hero.Activity), "hero:", "quirk:" + cured);
        if (hero.Activity == "sanitarium.disease_treatment")
        {
            var ills = hero.Quirks.Where(Catalog.IsDisease).ToList();
            bool all = rng.Chance(Buildings.DiseaseCureAllChance(Estate));
            if (all) hero.Quirks.RemoveAll(Catalog.IsDisease);
            else hero.Quirks.Remove(target);
            string line = $"{hero.Name}'s illness was treated.";
            if (all && ills.Count > 1) Note(line, "disease_treatment_removed_diseases_crit_story", string.Join("|", ills));
            else Note(line, "disease_treatment_remove_negative_quirk", target);
        }
        else if (Catalog.IsPositive(target))
        {
            if (!hero.LockedQuirks.Contains(target)) hero.LockedQuirks.Add(target);
            Note($"{hero.Name}'s {target} is now locked in.", "lock_quirk_story", target);
        }
        else
        {
            hero.Quirks.Remove(target);
            hero.LockedQuirks.Remove(target);
            Note($"{hero.Name} was cured of {target}.", "treatment_remove_negative_quirk", target);
        }
    }

    /// <summary>New recruits, a new wagon stock and a new quest board.</summary>
    public void RefreshWeek(bool first = false)
    {
        var rng = Estate.NextRng();

        foreach (var r in Estate.Recruits) r.FromGraveyard = false;   // unclaimed fallen heroes rest again
        Estate.Recruits.Clear();
        var experienced = Buildings.ExperiencedRecruits(Estate).OrderByDescending(t => t.Level).ToList();
        // DD1: the very first coach brings its fixed classes (first_hero_classes: the Plague Doctor and the Vestal).
        var fixedClasses = first ? Buildings.FirstHeroClasses().Where(Catalog.RecruitableClasses.Contains).ToList() : new List<string>();
        for (int i = 0; i < Math.Max(Buildings.RecruitsPerWeek(Estate), fixedClasses.Count); i++)
        {
            if (i < fixedClasses.Count) { Estate.Recruits.Add(MakeHero(fixedClasses[i], rng)); continue; }
            var experience = experienced.FirstOrDefault(t => rng.Chance(t.Chance));
            Estate.Recruits.Add(MakeHero(rng.Pick(Catalog.RecruitableClasses), rng, experience));
        }

        RestockWagon(rng);

        Estate.Quests = QuestBoard.Generate(Estate, Dd1, ToggledZones(), AnyTrinket);
        ShowShrieker();
        RollTownEvent(rng);
    }

    /// <summary>
    /// The week's coach was filled as the party left. If a seasoned hero fell on the way, and the estate has the upgrade for it, one
    /// of its seats is taken by an experienced recruit (guaranteed_previous_raid_dead_hero_levels).
    /// </summary>
    public void SendForTheExperienced(IEnumerable<int> levelsOfTheFallen)
    {
        var fallen = new HashSet<int>(levelsOfTheFallen);
        foreach (var step in Buildings.ExperiencedRecruits(Estate).Where(s => s.AfterTheFallOf.Any(fallen.Contains)).OrderByDescending(s => s.Level))
        {
            if (Estate.Recruits.Any(r => r.ResolveLevel == step.Level && !r.FromGraveyard)) continue;
            int seat = Estate.Recruits.FindIndex(r => r.ResolveLevel == 0 && !r.FromGraveyard);
            if (seat < 0) return;
            Estate.Recruits[seat] = MakeHero(Estate.Recruits[seat].ClassId, Estate.NextRng(), step);
        }
    }

    // ---- Heirloom exchange ----

    public bool Exchange(string from, string to)
    {
        var rate = Dd1.HeirloomRates.FirstOrDefault(r => r.From == from && r.To == to);
        if (rate.From == null || Estate.Get(from) < rate.FromAmount) return false;
        Estate.Add(from, -rate.FromAmount);
        Estate.Add(to, rate.ToAmount);
        return true;
    }

    /// <summary>A trinket of a DD1 rarity, for whoever comes by it.</summary>
    public string AnyTrinket(string rarity, Rng rng) => Catalog.RandomTrinket(rarity, rng);

    public void RestockWagon(Rng rng)
    {
        Estate.WagonStock.Clear();
        var rarities = Buildings.WagonRarities();
        if (rarities.Count == 0) rarities = new List<(string, float)> { ("common", 1f) };
        for (int i = 0; i < Buildings.WagonStock(Estate); i++)
        {
            var t = Catalog.RandomTrinket(WagonRarity(rarities, rng), rng);
            if (t != null) Estate.WagonStock.Add(t);
        }
    }

    /// <summary>A rarity drawn with DD1's wagon weights.</summary>
    public static string WagonRarity(List<(string Rarity, float Chance)> table, Rng rng)
    {
        float pick = (float)rng.NextDouble() * table.Sum(t => t.Chance);
        foreach (var (rarity, chance) in table)
        {
            pick -= chance;
            if (pick <= 0) return rarity;
        }
        return table[table.Count - 1].Rarity;
    }

    /// <summary>Older builds rolled heroes without quirks and let any class wear hero-only trinkets: fix once.</summary>
    public List<string> RepairEstate()
    {
        var log = new List<string>();
        if (CampaignJournal.Initialize(Estate)) log.Add("activity log initialized from surviving town messages");
        if (CaretakerGoals.Sync(Estate)) log.Add("caretaker resolve goals recovered from roster and graveyard");
        if (CampaignRegions.Migrate(Estate, Dd1)) log.Add("campaign regions updated; existing progress retained");
        if (LairLine.Migrate(Estate, Dd1)) log.Add("the regions' bosses follow the altars; " + (Estate.MountainOpen ? "the Darkest Dungeon stays open" : "the Darkest Dungeon waits for trophies"));
        if (QuestBoard.NameTrinkets(Estate.Quests, AnyTrinket) is > 0 and var named) log.Add($"{named} story quests say which trinket they pay");
        NameTheNameless(log);
        if (Camping != null)
            foreach (var hero in Estate.Roster.Concat(Estate.Recruits).Where(Camping.GiveOwn)) log.Add(hero.Name + " has the Runaway's own camping skills");
        Rng rng = null;
        Rng RepairRng() => rng ??= Estate.NextRng();
        if (!Estate.QuirksRepaired)
        {
            foreach (var hero in Estate.Roster.Concat(Estate.Recruits).Where(h => h.Quirks.Count == 0))
            {
                hero.Quirks.AddRange(Catalog.StartingQuirks(hero.ClassId, RepairRng(), positives: 1 + hero.ResolveLevel / 2, negatives: 1 + hero.ResolveLevel / 3));
                if (hero.Quirks.Count > 0) log.Add($"{hero.Name}: quirks {string.Join(", ", hero.Quirks)}");
            }
            Estate.QuirksRepaired = true;
            log.Add("hero quirk migration completed");
        }
        var knights = Estate.Roster.Concat(Estate.Recruits).Where(h => h.ClassId == ExperimentalHeroes.Vilhelm).ToList();
        if (!Estate.DarkHandOffered && knights.Count > 0)
        {
            Estate.DarkHandOffered = true;
            foreach (var hero in knights.Where(VilhelmKit.TakeUpTheHand)) log.Add(hero.Name + " takes up the Dark Hand");
        }
        foreach (var hero in Estate.Roster)
            foreach (var t in hero.WornTrinkets.Where(t => !Catalog.TrinketFits(t, hero.ClassId)).ToList())
            {
                hero.SetTrinket(hero.Trinkets.IndexOf(t), null);
                Estate.Trinkets.Add(t);
                log.Add($"{hero.Name} can't wear {t}: back in the stash");
            }
        return log;
    }

    /// <summary>What the Madman, the Bone Courtier and the crow's quest left was for a while kept as its rarity ("madman"), a trinket
    /// that does not exist. It becomes one of theirs.</summary>
    private void NameTheNameless(List<string> log)
    {
        int found = Estate.RandomCounter;   // the same estate gives the same ones, and no other draw changes
        string Real(string id)
        {
            if (!Expedition.LootDrop.IsTrinketRarity(id) || AnyTrinket(id, new Rng(Estate.Seed ^ ++found)) is not { } real) return id;
            log.Add($"a trinket without a name ({id}) is {real}");
            return real;
        }
        void In(List<string> trinkets) { for (int i = 0; i < trinkets.Count; i++) trinkets[i] = Real(trinkets[i]); }
        In(Estate.Trinkets);
        In(Estate.Nest);
        foreach (var hero in Estate.Roster) In(hero.Trinkets);
        foreach (var quest in Estate.Quests) In(quest.Stolen);
    }

    // ---- DD1 town events ----

    public TownEvent CurrentEvent => Dd1.TownEvents?.Get(Estate.TownEventId);

    public IEnumerable<(string Str, float Num)> EventData(string type) =>
        CurrentEvent?.Data.Where(d => d.Type == type).Select(d => (d.Str, d.Num)) ?? Enumerable.Empty<(string, float)>();

    private void RollTownEvent(Rng rng)
    {
        var ev = Dd1.TownEvents?.Roll(Estate, rng, CanJoin);
        Estate.TownEventId = ev?.Id;
        StartTownEvent(rng);
    }

    /// <summary>Whether heroes of this class can come to the estate, or already have.</summary>
    public bool CanJoin(string classId) => Catalog.RecruitableClasses.Contains(classId) || Estate.Roster.Any(h => h.ClassId == classId);

    /// <summary>The current town event's effects that land as the visit starts.</summary>
    public void StartTownEvent(Rng rng)
    {
        Estate.TownEventFreeUpgrades = (int)EventData("upgrade_tag_free").Sum(d => d.Num);
        if (CurrentEvent == null) return;
        foreach (var (cls, count) in EventData("bonus_recruit"))
            if (Catalog.RecruitableClasses.Contains(cls))
                for (int i = 0; i < Math.Max(1, (int)count); i++) Estate.Recruits.Add(MakeHero(cls, rng));
        // DD1's plot-quest events (the crow's trinket): their quest joins the board for the week.
        foreach (var (plotId, _) in EventData("plot_quest"))
        {
            var plot = Dd1.Goals?.Plot.FirstOrDefault(p => p.Id == plotId);
            if (plot == null || (!plot.Repeatable && Estate.CompletedPlotQuests.Contains(plot.Id)) || Estate.Quests.Any(q => q.PlotId == plot.Id)) continue;
            var offer = QuestBoard.PlotOffer(Estate, Dd1, plot);
            QuestBoard.NameTrinkets(new[] { offer }, AnyTrinket);
            Estate.Quests.Add(offer);
        }
        // DD1's "A Thief in the Night": the Shrieker helps himself in the estate's store, and shows himself for it.
        foreach (var (_, count) in EventData("trinket_retention_add_from_storage"))
        {
            for (int i = 0; i < (int)count && Estate.Trinkets.Count > 0; i++)
            {
                string taken = rng.Pick(Estate.Trinkets);
                Estate.Trinkets.Remove(taken);
                Estate.Nest.Add(taken);
            }
            ShowShrieker();
        }
        // DD1 "From Beyond": a few fallen heroes wait at the stagecoach; only one can be brought back.
        foreach (var (_, count) in EventData("dead_recruit"))
        {
            var fallen = Estate.Graveyard.Where(h => !h.FromGraveyard).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
            for (int i = 0; i < Math.Max(1, (int)count) && fallen.Count > 0; i++)
            {
                var hero = rng.Pick(fallen);
                fallen.Remove(hero);
                hero.FromGraveyard = true;
                Estate.Recruits.Add(hero);
            }
        }
        foreach (var (cls, levels) in EventData("idle_resolve_level"))
            foreach (var hero in Estate.Roster.Where(h => h.ClassId == cls && h.MissingWeeks == 0))
            {
                int before = hero.ResolveLevel;
                hero.ResolveLevel = Math.Min(CaretakerGoals.ResolveTarget, before + Math.Max(1, (int)levels));
                if (hero.ResolveLevel > before)
                {
                    // Core saves cumulative XP; grant only the amount needed to reach the awarded level.
                    hero.ResolveXp = Math.Max(hero.ResolveXp, Dd1.HeroResolveThresholds[hero.ResolveLevel]);
                    CampaignJournal.Town(Estate, $"{hero.Name} reached resolve level {hero.ResolveLevel}.", hero, ActivityEntryKind.LevelUp);
                }
                CaretakerGoals.Record(Estate, hero);
            }
    }

    /// <summary>An activity's price this week (free or discounted by a town event).</summary>
    public Reward ActivityCost(ActivityDef activity)
    {
        var cost = activity.Cost(Estate);
        if (cost == null) return null;
        if (EventData("free_activity").Any(d => d.Str == activity.Id)) return new Reward(cost.Type, 0);
        float k = 1f + EventData("activity_cost_change").Where(d => d.Str == activity.Id).Sum(d => d.Num);
        return new Reward(cost.Type, (int)Math.Round(cost.Amount * Math.Max(0f, k)));
    }

    /// <summary>Whether the week's event keeps an activity closed.</summary>
    public bool Locked(ActivityDef activity) => EventData("activity_lock").Any(d => d.Str == activity.Id);

    /// <summary>The stress an activity relieves this week, in DD1's points.</summary>
    public (int Low, int High) StressRelief(ActivityDef activity)
    {
        var (low, high) = activity.StressHeal(Estate);
        float k = Restfulness(activity);
        return ((int)Math.Round(low * k), (int)Math.Round(high * k));
    }

    // Town events can make an activity more (or less) restful for the week, and some quirks always do.
    private float Restfulness(ActivityDef activity, HeroRecord hero = null) =>
        Math.Max(0f, 1f + EventData("in_activity_buff").Where(d => d.Str.Contains("_in_activity_" + activity.Id + "_")).Sum(d => Dd1.Buffs?.Get(d.Str)?.Amount ?? 0f)
            + (hero == null ? 0f : FromQuirks(hero, "stress_heal_received_percent", activity: activity.Id)));

    /// <summary>Town events can lift the resolve limits on quests for the week.</summary>
    public bool AnyResolveCanEmbark => EventData("remove_quest_hero_level_restriction").Any();

    /// <summary>Buffs a town event gives the party leaving this week (zone-specific ones only for that zone).</summary>
    public List<string> EmbarkPartyBuffs(QuestOffer quest)
    {
        string[] zones = { "crypts", "weald", "warrens", "cove", "darkestdungeon" };
        return EventData("embark_party_buff").Select(d => d.Str)
            .Where(b => !zones.Any(z => b.Contains("_" + z + "_")) || (quest != null && b.Contains("_" + Dungeon.ZoneBase.Of(quest.Dungeon) + "_")))
            .ToList();
    }

    private float ProvisionFactor(string type, string key, ItemCatalog items)
    {
        string itemType = items?.Get(key)?.Type;
        return 1f + EventData(type).Where(d => d.Str == itemType).Sum(d => d.Num);
    }

    /// <summary>The provisioner's price this week.</summary>
    public int ProvisionPrice(Provisioner provisioner, ItemCatalog items, string key) =>
        (int)Math.Round(provisioner.Price(key) * Math.Max(0f, ProvisionFactor("provision_item_type_cost_change", key, items)));

    /// <summary>The provisioner's shelf this week.</summary>
    public Dictionary<string, int> ProvisionStock(Provisioner provisioner, ItemCatalog items, int length) =>
        provisioner.Stock(length).ToDictionary(kv => kv.Key, kv => Math.Max(0, (int)Math.Round(kv.Value * ProvisionFactor("provision_item_type_amount_change", kv.Key, items))));

    public int WagonPrice(string trinketId) =>
        (int)Math.Round(Catalog.TrinketPrice(trinketId) * (1f - Buildings.WagonDiscount(Estate))
                        * Math.Max(0f, 1f - EventData("upgrade_tag_discount").Where(d => d.Str == "trinket").Sum(d => d.Num)));

    /// <summary>
    /// DD1's trinket sell value: its price less the Nomad Wagon's sell discount (stores[].data
    /// trinket_sell_value_discount_upgrades: 0.85 always, so 15% back, plus any upgrade-gated tiers).
    /// </summary>
    public int TrinketSellValue(string trinketId)
    {
        float discount = 0f;
        foreach (var store in Buildings.Data(Buildings.NomadWagon)["stores"] as JArray ?? new JArray())
            foreach (JObject tier in store["data"]?["trinket_sell_value_discount_upgrades"] as JArray ?? new JArray())
            {
                string tree = (string)tier["upgrade_tree_id"], code = (string)tier["upgrade_requirement_code"];
                if (tree == null || Estate.Upgrades.Contains(tree + ":" + code)) discount += (float?)tier["discount_percent"] ?? 0f;
            }
        return (int)Math.Round(Catalog.TrinketPrice(trinketId) * Math.Max(0f, 1f - discount));
    }

    /// <summary>Sell an unworn trinket from the estate's stash (DD1: shift-click in the trinket inventory).</summary>
    public bool SellTrinket(string trinketId)
    {
        if (!Talismans.MaySell(trinketId) || !Estate.Trinkets.Remove(trinketId)) return false;
        Estate.Add(Currency.Gold, TrinketSellValue(trinketId));
        return true;
    }

    /// <summary>DD1's "unequip all": every hero in the Hamlet (not away) puts their trinkets back in the stash.</summary>
    public int UnequipAllTrinkets()
    {
        int n = 0;
        foreach (var hero in Estate.Roster.Where(h => h.IsAvailable))
        {
            n += hero.WornTrinkets.Count();
            Estate.Trinkets.AddRange(hero.WornTrinkets);
            hero.Trinkets.Clear();
        }
        return n;
    }

    public bool BuyTrinket(string trinketId)
    {
        if (!Estate.WagonStock.Contains(trinketId)) return false;
        int price = WagonPrice(trinketId);
        if (Estate.Get(Currency.Gold) < price) return false;
        Estate.Add(Currency.Gold, -price);
        Estate.WagonStock.Remove(trinketId);
        Estate.Trinkets.Add(trinketId);
        return true;
    }

    /// <summary>Zones added by toggles ("zone.<id>" = true), e.g. DD2 regions crawled DD1-style.</summary>
    /// <summary>
    /// Switch an extra zone (a DD2 region) on or off for this estate. Its quests join this week's board at once, or
    /// leave it; the rest of the board stays as it was.
    /// </summary>
    public void SetZoneToggle(string zone, bool on)
    {
        if (!CampaignRegions.Options.Contains(zone) || CampaignRegions.Enabled(Estate, zone) == on) return;
        Estate.Toggles["zone." + zone] = on;
        Shrieker.TakeBack(Estate, Estate.Quests.Where(q => q.Dungeon == zone));
        Estate.Quests.RemoveAll(q => q.Dungeon == zone);
        if (on) Estate.Quests.AddRange(QuestBoard.OffersFor(Estate, Dd1, zone, trinket: AnyTrinket)
            .Where(q => q.PlotId == null || !Estate.Quests.Any(old => old.PlotId == q.PlotId)));
        ShowShrieker();
    }

    private void ShowShrieker() => Shrieker.Show(Estate, Dd1, Catalog.TrinketRarity, CampaignRegions.Open(Estate, Dd1));

    public IEnumerable<string> ToggledZones() =>
        CampaignRegions.Options.Where(z => CampaignRegions.Enabled(Estate, z));

    // ---------------- helpers ----------------

    /// <summary>Keep the legacy save scale without rounding away DD1 stress.</summary>
    public static float ToDd2Points(float dd1Stress, Rng rng) => ResolveStress.Units(dd1Stress);

    private static float Weight(JObject option) => (float?)option["chance"] ?? 0f;

    private static JObject PickWeighted(JArray options, Rng rng, Func<JObject, float> weight = null)
    {
        weight ??= Weight;
        float total = options.Cast<JObject>().Sum(weight);
        if (total <= 0) return null;
        double roll = rng.NextDouble() * total;
        foreach (JObject o in options)
        {
            roll -= weight(o);
            if (roll < 0) return o;
        }
        return (JObject)options.Last;
    }
}
