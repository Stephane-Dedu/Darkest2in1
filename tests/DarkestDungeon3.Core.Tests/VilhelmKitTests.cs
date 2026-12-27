using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Tests;

public class VilhelmKitTests
{
    private static readonly Dictionary<(string Kind, string Id), string> Native = Read();
    private static VilhelmKit.Skill Skill(string key) => VilhelmKit.Skills.Single(s => s.Key == key);
    private static string Text(string kind, VilhelmKit.Skill skill, bool mastered)
    {
        string donor = Native.TryGetValue((kind, skill.Donor + (mastered ? "_u" : "")), out var text) ? text : "";
        return kind switch { "ActorDataSkill" => VilhelmKit.SkillText(donor, skill, mastered),
            "ActorDataStats" => VilhelmKit.StatsText(donor, skill, mastered), _ => VilhelmKit.EffectsText(donor, skill, mastered) };
    }

    [Fact]
    public void EverySkillIsHisOwnAndKeepsOnlyWhatItsDonorLends()
    {
        Assert.Equal(8, VilhelmKit.Skills.Select(s => s.Id).Distinct().Count());
        Assert.Equal(5, VilhelmKit.Loadout.Distinct().Count());
        Assert.Contains(Skill("hand").Id, VilhelmKit.Loadout);
        foreach (var skill in VilhelmKit.Skills) foreach (bool mastered in new[] { false, true })
        {
            Assert.Equal(skill, VilhelmKit.Find(skill.Id + (mastered ? "_u" : "")));
            Assert.Equal(skill.Donor, Dd1SkillToDd2.BaseOf(skill.Id));
            var lines = Text("ActorDataSkill", skill, mastered).Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(lines.Length, lines.Select(l => l.Split(',')[0]).Distinct().Count());
            Assert.Contains("m_SkillHistoryIdOverride," + skill.Id, lines);
            Assert.Contains("m_SkillCooldownIdOverride," + skill.Id, lines);
            Assert.DoesNotContain(lines, l => l.StartsWith("m_ProfileUnlockId"));
        }
        Assert.Null(VilhelmKit.Find("cru_radiance"));
        Assert.Contains("target_meets_heal_threshold", Text("ActorDataSkill", Skill("heal"), false));
        Assert.Contains("launch_ranks,3,4", Text("ActorDataSkill", Skill("advance"), false));
    }

    [Fact]
    public void WhateverHisRulesNameIsInDd2OrWasAddedBefore()
    {
        var known = new HashSet<(string, string)>(Native.Keys);
        foreach (var (kind, id, text) in VilhelmKit.Rules) { Check(kind + " " + id, text); known.Add((kind, id)); }
        foreach (var skill in VilhelmKit.Skills) foreach (bool mastered in new[] { false, true }) foreach (string kind in new[] { "ActorDataSkill", "ActorDataEffects" })
            Check(skill.Key + (mastered ? " mastered" : ""), Text(kind, skill, mastered));

        void Check(string where, string text)
        {
            foreach (var words in text.Split('\n').Select(l => l.Split(',')))
            {
                string? kind = words[0] switch { "m_AllConditionIds" or "all_conditions" or "m_ConditionId" => "Condition", "performer_buffs" => "Buff",
                    "token_ignores" => "TokenIgnore", "m_TokenAddId" => "Token", _ => words[0].EndsWith("_effects") ? "Effect" : null };
                if (kind != null) foreach (string id in words.Skip(1).Where(w => w.Trim().Length > 0)) Assert.True(known.Contains((kind, id.Trim())), $"{where}: no {kind} {id}");
            }
        }
    }

    [Fact]
    public void HisBlowsOnBurningFoesFeedTheHandWhichSpendsAllItHas()
    {
        foreach (string key in new[] { "slash", "sweep", "advance", "serpent" }) foreach (bool mastered in new[] { false, true })
            Assert.Contains("performer_per_target_effects,dd3_sigil_of_burning\n", Text("ActorDataEffects", Skill(key), mastered));
        Assert.Contains("all_conditions,target_has_burn_dot\n", Rule("dd3_sigil_of_burning"));
        foreach (string key in new[] { "blackflame", "ward" }) Assert.Contains(",dd3_sigil\n", Text("ActorDataEffects", Skill(key), false));
        foreach (string key in new[] { "sweep", "advance", "serpent" }) Assert.Contains("_burn", Text("ActorDataEffects", Skill(key), false));

        Assert.Contains("m_AllConditionIds,dd3_enough_sigils\n", Text("ActorDataSkill", Skill("hand"), false));
        Assert.Contains("m_ConditionNumber,2\nm_ConditionNumberType,GREATER_THAN_OR_EQUAL\n", Rule("dd3_enough_sigils"));
        Assert.Contains("performer_after_target_effects,dd3_sigils_spent\n", Text("ActorDataEffects", Skill("hand"), false));
        Assert.Contains("m_TokenRemoveAmount," + VilhelmKit.SigilLimit + "\n", Rule("dd3_sigils_spent"));
        Assert.Contains("m_Limit," + VilhelmKit.SigilLimit + "\n", Rule(VilhelmKit.Sigil));
        static string Rule(string id) => VilhelmKit.Rules.Last(r => r.Id == id && r.Kind is "Condition" or "Effect" or "Token" && r.Id == id).Text;
    }

    [Theory]
    [InlineData("slash", false, 5, 2)] [InlineData("sweep", false, 3, 1)] [InlineData("sweep", true, 4, 2)]
    [InlineData("hand", false, 8, 4)] [InlineData("hand", true, 10, 5)] [InlineData("serpent", false, 2, 1)]
    public void ASkillHasItsOwnNumbersOrTheDonors(string key, bool mastered, int least, int range) =>
        Assert.Contains($"add_stats,{least},{range},", Text("ActorDataStats", Skill(key), mastered));

    [Fact]
    public void OnlyAVilhelmWhoseSkillsWereNeverChangedTakesUpTheHand()
    {
        var old = new[] { "slash", "sweep", "heal", "blackflame", "advance" }.Select(k => Skill(k).Id).ToList();
        var hired = new HeroRecord { ClassId = ExperimentalHeroes.Vilhelm, EquippedSkills = old.ToList() };
        Assert.True(VilhelmKit.TakeUpTheHand(hired));
        Assert.Equal(VilhelmKit.Loadout, hired.EquippedSkills);
        Assert.False(VilhelmKit.TakeUpTheHand(hired));
        var chosen = new HeroRecord { ClassId = ExperimentalHeroes.Vilhelm, EquippedSkills = old.Take(4).ToList() };
        Assert.False(VilhelmKit.TakeUpTheHand(chosen));
        Assert.Equal(4, chosen.EquippedSkills.Count);
        Assert.False(VilhelmKit.TakeUpTheHand(new HeroRecord { ClassId = "crusader", EquippedSkills = old.ToList() }));
    }

    [Fact]
    public void EverythingNewHasWords()
    {
        foreach (var skill in VilhelmKit.Skills) Assert.Equal(skill.Name, VilhelmKit.Words["skill_name_" + skill.Id + "_u"]);
        foreach (string key in new[] { "token_", "token_name_" }) Assert.Contains(key + VilhelmKit.Sigil, VilhelmKit.Words.Keys);
        Assert.Contains("effect_condition_dd3_enough_sigils_override", VilhelmKit.Words.Keys);
        foreach (string text in VilhelmKit.Words.Values) Assert.Equal(text.Split("<color").Length, text.Split("</color").Length);
    }

    private static Dictionary<(string, string), string> Read()
    {
        var all = new Dictionary<(string, string), string>();
        foreach (string file in Directory.GetFiles(Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel"), "*.csv", SearchOption.AllDirectories))
        {
            (string, string) at = default; var lines = new List<string>();
            foreach (string line in File.ReadLines(file).Select(l => l.TrimEnd(',', ' ')))
                if (line.StartsWith("element_start,")) { var p = line.Split(','); at = (p[2], p[1]); lines.Clear(); }
                else if (line == "element_end") all[at] = string.Join("\n", lines) + "\n";
                else lines.Add(line);
        }
        return all;
    }
}
