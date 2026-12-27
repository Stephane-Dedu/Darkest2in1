using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Core.Expedition;
using Xunit;
using Xunit.Abstractions;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's monsters as foes in DD2's rules, over every family and tier of the four regions and both games' real data.</summary>
public class FoeTests
{
    private readonly ITestOutputHelper _out;
    public FoeTests(ITestOutputHelper output) => _out = output;

    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data");
    private static readonly Dd1FoeBodies Bodies = Dd1FoeBodies.Load(Path.Combine(Data, "foes.json"));
    private static readonly EffectLibrary Effects = EffectLibrary.Load(Install);
    private static readonly Dd1Buffs Buffs = Dd1Buffs.Load(Install);
    private static readonly Dictionary<(string Kind, string Id), string> Dd2 = Dd2Texts();
    private static readonly Dd1Foes Foes = new(Install, Bodies, Effects.Get, Buffs.Get, (kind, id) => Dd2.GetValueOrDefault((kind, id)), Dd1Lore.Load(Install));
    private static readonly string[] Regions = { "crypts", "warrens", "weald", "cove" };

    private static Dictionary<(string, string), string> Dd2Texts()
    {
        var all = new Dictionary<(string, string), string>();
        foreach (string file in Directory.GetFiles(Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel"), "*_data_export.Group.csv", SearchOption.AllDirectories))
            foreach (var (id, type, _, lines) in Dd2Tables.BlockLines(file))
                all.TryAdd((type, id), string.Join("\n", lines.Select(l => string.Join(",", l))));
        return all;
    }

    // The groups of a region's halls and rooms, as DD1's files write them.
    private static IEnumerable<(string Region, int Level, List<string> Group)> Groups() =>
        from region in Regions
        from level in new[] { 1, 3, 5 }
        from row in DarkestFile.Load(Install.PathOf("dungeons", region, $"{region}.{level}.mash.darkest"))
        where row.Type is "hall" or "room" && row.Values("types").Count > 0
        select (region, level, row.Values("types").ToList());

    private static List<Dd1Foe> Everyone() => Groups().SelectMany(g => g.Group).Distinct().Select(Foes.Of).Where(f => f != null)
        .SelectMany(f => f.Calls.Select(Foes.Of).Where(c => c != null).Prepend(f)).GroupBy(f => f.Id).Select(g => g.First()).ToList();

    [Fact]
    public void EveryGroupOfTheFourRegionsHasItsBodies()
    {
        var missing = Groups().Where(g => Foes.Group(g.Group) == null).Select(g => $"{g.Region} {g.Level}: " + string.Join(" ", g.Group.Where(m => Foes.ClassOf(m) == null))).Distinct().ToList();
        Assert.True(missing.Count == 0, string.Join("\n", missing));
        var foes = Everyone();
        _out.WriteLine($"{Groups().Count()} groups, {foes.Count} foes, {foes.SelectMany(f => f.Skills).Count()} skills, {foes.SelectMany(f => f.Rules).Distinct().Count()} rules");
        Assert.InRange(foes.Count, 100, 140);
    }

    [Fact]
    public void EveryBodyAndGestureIsOneOfDd2s()
    {
        var wrong = new List<string>();
        foreach (var (family, body) in Bodies.All)
        {
            if (!Dd2.ContainsKey(("ActorDataClass", body.Of))) wrong.Add(family + ": " + body.Of);
            foreach (var (skill, donor) in body.Skills) if (!Dd2.ContainsKey(("ActorDataSkill", donor))) wrong.Add($"{family} {skill}: {donor}");
        }
        foreach (var foe in Everyone())
        {
            var dd1 = Dd1EnemyKit.Read(Install, foe.Family, foe.Monster[^1]).Skills.Select(s => s.Id).ToHashSet();
            if (!dd1.SetEquals(foe.Skills.Select(s => s.Dd1.Id))) wrong.Add(foe.Monster + " lacks " + string.Join(" ", dd1.Except(foe.Skills.Select(s => s.Dd1.Id))));
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void Dd2KnowsAWordForEveryDeedOfDd1s()
    {
        var unsaid = Everyone().SelectMany(f => f.Unsaid.Select(u => f.Monster + ": " + u)).ToList();
        Assert.True(unsaid.Count == 0, string.Join("\n", unsaid));
    }

    // What a rule names has to be DD2's own or stand before it.
    [Fact]
    public void ARuleNamesOnlyWhatIsAlreadyThere()
    {
        var lists = new Dictionary<string, string>
        {
            ["target_effects"] = "Effect", ["performer_effects"] = "Effect", ["performer_after_target_effects"] = "Effect", ["effects"] = "Effect",
            ["spawn_effects"] = "Effect", ["turn_skip_effects"] = "Effect", ["buffs"] = "Buff", ["performer_buffs"] = "Buff", ["m_DotAddId"] = "Dot",
            ["m_TokenAddId"] = "Token", ["m_ConditionId"] = "Condition", ["all_conditions"] = "Condition", ["m_AllConditionIds"] = "Condition", ["quirks"] = "Quirk",
            ["m_SummonClassActorId"] = "ActorDataClass", ["m_ChangeClassActorId"] = "ActorDataClass", ["token_ignores"] = "TokenIgnore",
        };
        var wrong = new HashSet<string>();
        foreach (var foe in Everyone())
        {
            var known = new HashSet<(string, string)>(foe.Calls.Select(Foes.Of).Where(c => c != null).Select(c => ("ActorDataClass", c.Id)));
            foreach (var (kind, id, text) in foe.Rules)
            {
                foreach (string[] line in text.Split('\n').Where(l => l.Length > 0).Select(l => l.Split(',')))
                {
                    if (line.Any(string.IsNullOrWhiteSpace)) wrong.Add($"{kind} {id}: {string.Join(",", line)}");
                    if (lists.TryGetValue(line[0], out string of))
                        foreach (string name in line.Skip(1).Where(n => !known.Contains((of, n)) && !Dd2.ContainsKey((of, n)))) wrong.Add($"{kind} {id}: {line[0]} {name}");
                }
                Assert.False(Dd2.ContainsKey((kind, id)), "one of DD2's own: " + id);
                known.Add((kind, id));
            }
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void TheSameRuleSaysTheSameForEveryMonster()
    {
        foreach (var rule in Everyone().SelectMany(f => f.Rules).GroupBy(r => (r.Kind, r.Id))) Assert.Single(rule.Select(r => r.Text).Distinct());
    }

    [Fact]
    public void ABoneRabbleIsItselfInDd2sNumbers()
    {
        var rabble = Foes.Of("skeleton_common_A");
        foreach (var rule in rabble.Rules) _out.WriteLine($"{rule.Kind} {rule.Id}\n  " + rule.Text.TrimEnd().Replace("\n", "\n  "));
        Assert.Equal("dd3_foe_skeleton_common_A", rabble.Id);
        Assert.Equal("skeleton_common_A", Dd1Foe.MonsterOf(rabble.CorpseId));
        Assert.Contains("add_stats,10,1,1\n", rabble.Rules.Single(r => r.Kind == "ActorDataStats" && r.Id == rabble.Id).Text);
        Assert.Contains("resistance,bleed,2\n", rabble.Rules.Single(r => r.Kind == "ActorDataStats" && r.Id == rabble.Id).Text);
        Assert.Equal("Bone Rabble", rabble.Words[rabble.Id]);
        Assert.Contains("dd1_unholy", rabble.Rules.Single(r => r.Kind == "ActorDataClass" && r.Id == rabble.Id).Text);
    }

    // What a round of each of DD1's groups would do to a party nobody shields, against what the party has.
    [Fact]
    public void TheRegionsGrowHarderAndNoneIsHopeless()
    {
        foreach (string region in Regions)
        {
            var levels = Groups().Where(g => g.Region == region).GroupBy(g => g.Level).OrderBy(g => g.Key).Select(level =>
            {
                double life = level.Average(g => g.Group.Sum(m => Number(m, 0))), blows = level.Average(g => g.Group.Sum(Blow));
                _out.WriteLine($"{region} {level.Key}: {life:0} life, {blows:0.0} damage in a round");
                return (life, blows);
            }).ToList();
            Assert.True(levels[0].life < levels[1].life && levels[1].life < levels[2].life, region);
            Assert.InRange(levels[0].life, 35, 75);
            Assert.InRange(levels[0].blows, 8, 30);
        }

        double Number(string monster, int at) => Foes.Of(monster) is { } foe
            ? double.Parse(foe.Rules.Single(r => r.Kind == "ActorDataStats" && r.Id == foe.Id).Text.Split('\n')[1].Split(',')[1 + at], System.Globalization.CultureInfo.InvariantCulture) : 10;
        double Blow(string monster) => Foes.Of(monster) is not { } foe ? 0 : Number(monster, 2) * foe.Skills.Average(s => s.Dd1.Friendly ? 0 : Average(foe, s) * (s.Dd1.AllTargets ? Math.Min(4, s.Dd1.TargetRanks.Count) : 1));
        double Average(Dd1Foe foe, Dd1FoeSkill skill) => foe.Rules.Where(r => r.Kind == "ActorDataStats" && r.Id == skill.Ways[0].Id).Select(r =>
        {
            var numbers = r.Text.Split('\n')[1].Split(',').Skip(1).Select(n => double.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            return numbers[0] + numbers[1] / 2;
        }).FirstOrDefault();
    }

    // ---- their minds ----

    private static readonly Dictionary<string, Dd1Brain> Brains = Dd1Brain.Load(Install);

    private static List<Dd1Fighter> Party() => new[] { "crusader", "highwayman", "plague_doctor", "vestal" }.Select((c, i) => new Dd1Fighter { Id = (uint)(100 + i), Hero = true, Class = c }).ToList();

    private static List<Dd1Fighter> Line(IEnumerable<string> monsters) => monsters.Select((m, i) => new Dd1Fighter
        { Id = (uint)i, Class = Dd1Bestiary.Split(m).Family, Size = Foes.Of(m)?.Size ?? 1 }).ToList();

    // Whom each skill of the monster reaches, by DD1's ranks.
    private static List<(SkillShape, IReadOnlyList<Dd1Fighter>)> Reach(Dd1Foe foe, Dd1Fighter self, List<Dd1Fighter> party, List<Dd1Fighter> line)
    {
        int rank = 1 + line.TakeWhile(f => f != self).Sum(f => f.Size);
        IReadOnlyList<Dd1Fighter> Targets(SkillShape s)
        {
            if (!s.LaunchRanks.Any(r => r >= rank && r < rank + self.Size)) return Array.Empty<Dd1Fighter>();
            if (s.TargetRanks.Count == 0) return new[] { self };
            return s.Friendly ? line.Where(f => !f.Corpse && (s.SelfTargetValid || f != self)).ToList() : party.Where((_, i) => s.TargetRanks.Contains(i + 1)).ToList();
        }
        return foe.Skills.Select(s => (s.Dd1, Targets(s.Dd1))).ToList();
    }

    private static bool Harder(Dd1Foe foe, SkillShape skill) => skill.Effects.Any(e => Effects.Get(e)?.Has("keyStatus") == true);

    // Skill → how often it is chosen in a thousand first turns.
    private static Dictionary<string, int> Habits(string monster, List<Dd1Fighter> party, List<Dd1Fighter> line, int turn = 1)
    {
        var foe = Foes.Of(monster);
        var self = line.First(f => f.Class == foe.Family);
        var rng = new Rng(7);
        var counts = new Dictionary<string, int>();
        for (int i = 0; i < 1000; i++)
        {
            var mind = new Dd1Mind(Brains[foe.Brain]);
            for (int t = 0; t < turn; t++) mind.Begin();
            var choice = mind.Choose(party.Concat(line).ToList(), Reach(foe, self, party, line), s => Harder(foe, s), rng);
            string id = choice?.Skill.Id ?? "none";
            counts[id] = counts.GetValueOrDefault(id) + 1;
        }
        return counts;
    }

    [Fact]
    public void EveryMonsterHasItsBrain() =>
        Assert.Empty(Everyone().Where(f => f.Skills.Count > 0 && !Brains.ContainsKey(f.Brain ?? "")).Select(f => f.Monster + ": " + f.Brain));

    [Fact]
    public void WhateverStandsWhereTheyKnowWhatToDo()
    {
        var rng = new Rng(3);
        int asked = 0;
        foreach (var (_, _, group) in Groups())
        {
            var line = Line(group);
            var party = Party();
            foreach (var hero in party) { hero.Marked = rng.Chance(.3); hero.Stunned = rng.Chance(.2); hero.Stress = rng.Next(200); hero.Life = (float)rng.NextDouble(); }
            foreach (var one in line) { one.Life = (float)rng.NextDouble(); if (rng.Chance(.2)) one.Class = "corpse"; }
            for (int i = 0; i < line.Count; i++)
            {
                if (line[i].Corpse || Foes.Of(group[i]) is not { Skills.Count: > 0 } foe) continue;
                var reach = Reach(foe, line[i], party, line);
                var mind = Foes.Mind(foe);
                mind.Begin();
                var choice = mind.Choose(party.Concat(line).ToList(), reach, s => Harder(foe, s), rng);
                asked++;
                if (reach.All(r => r.Item2.Count == 0)) { Assert.Null(choice); continue; }
                Assert.Contains(choice!.Value.Target, reach.Single(r => r.Item1 == choice.Value.Skill).Item2);
            }
        }
        Assert.True(asked > 1500, asked.ToString());
    }

    [Fact]
    public void TheArtilleryMarksFirstAndThenFiresAtTheMarked()
    {
        var line = Line(new[] { "fungal_bloat_A", "fungal_bloat_A", "fungal_artillery_A" });
        var first = Habits("fungal_artillery_A", Party(), line);
        Assert.True(first["artillery_tag"] > 700, string.Join(" ", first));
        var party = Party();
        foreach (var hero in party) hero.Marked = true;
        Assert.False(Habits("fungal_artillery_A", party, line, 2).ContainsKey("artillery_tag"));

        party = Party();
        party[2].Marked = true;
        var rng = new Rng(5);
        var shot = Foes.Of("fungal_artillery_A").Skills.Single(s => s.Dd1.Id == "artillery_blight").Dd1;
        int marked = Enumerable.Range(0, 1000).Count(_ => Brains["fungal_artillery_A"].Target(shot, party, rng).Marked);
        Assert.InRange(marked, 450, 850);
    }

    [Fact]
    public void TheOracleHealsAFriendWhoIsBadlyHurt()
    {
        var line = Line(new[] { "fishman_harpoon_A", "fishman_harpoon_A", "fishman_shaman_A" });
        Assert.False(Habits("fishman_shaman_A", Party(), line).ContainsKey("shaman_heal"));
        line[1].Life = .2f;
        Assert.InRange(Habits("fishman_shaman_A", Party(), line)["shaman_heal"], 150, 400);
        var heal = Foes.Of("fishman_shaman_A").Skills.Single(s => s.Dd1.Id == "shaman_heal").Dd1;
        Assert.Same(line[1], Brains["fishy_shaman_A"].Target(heal, line.Take(2).ToList(), new Rng(1)));
    }

    [Fact]
    public void TheBearerRaisesTheDeadOnlyWhereOneLies()
    {
        var bearer = Foes.Of("skeleton_bearer_A");
        var line = Line(new[] { "skeleton_common_A", "skeleton_militia_A", "skeleton_bearer_A" });
        var mind = Foes.Mind(bearer);
        mind.Begin();
        Assert.Null(mind.AtTheRoundsEnd(line[2], line));
        line[0].Class = "corpse";
        Assert.Equal("unholy_rally", mind.AtTheRoundsEnd(line[2], line));
        line[2].Stunned = true;
        Assert.Null(mind.AtTheRoundsEnd(line[2], line));
        line[2].Stunned = false;
        mind.Used("unholy_rally", atTheRoundsEnd: true);
        Assert.Null(mind.AtTheRoundsEnd(line[2], line));
        mind.Begin();
        Assert.Equal("unholy_rally", mind.AtTheRoundsEnd(line[2], line));

        var rally = bearer.Skills.Single(s => s.Dd1.Id == "unholy_rally");
        Assert.Equal(2, rally.Ways.Count);
        Assert.Equal(1f, rally.Ways.Sum(w => w.Share), 3);
        Assert.Equal(new[] { "skeleton_common_A", "skeleton_militia_A" }, bearer.Calls.OrderBy(c => c));
        Assert.NotNull(bearer.Rouses);
    }
}
