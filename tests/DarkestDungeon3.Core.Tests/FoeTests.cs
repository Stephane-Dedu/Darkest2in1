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
    private static readonly Dictionary<string, Dd1Brain> Brains = Dd1Brain.Load(Install);
    private static readonly Dd1Foes Foes = new(Install, Bodies, Effects.Get, Buffs.Get, (kind, id) => Dd2.GetValueOrDefault((kind, id)), Dd1Lore.Load(Install), Brains);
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

    // The Darkest Dungeon's: named rows, which DD1's hand-made maps put in their places, and its bosses.
    private static IEnumerable<List<string>> Mountain() => Named("darkestdungeon");

    // And the brigands' who come down on the Hamlet.
    private static IEnumerable<List<string>> Town() => Named("town");

    // Whom an altar of the past calls back: the bosses of DD1's own four.
    private static IEnumerable<List<string>> Called() =>
        from region in Regions
        from level in new[] { 1, 3, 5 }
        from row in DarkestFile.Load(Install.PathOf("dungeons", region, $"{region}.{level}.mash.darkest"))
        where row.Type == "boss" && row.Values("types").Count > 0
        select row.Values("types").ToList();

    private static IEnumerable<List<string>> Named(string dungeon) =>
        from row in DarkestFile.Load(Install.PathOf("dungeons", dungeon, dungeon + ".6.mash.darkest"))
        where row.Type is "named" or "boss" && row.Values("types").Count > 0
        select row.Values("types").ToList();

    // The Shrieker sits on its nest only where DD1's hand-made map puts it.
    private static readonly string[] Perch = { "nest_A", "crow_A", "nest_B", "crow_B", "nest_C", "crow_C" };

    private static List<Dd1Foe> Everyone()
    {
        return AndWhomTheyCall(Groups().SelectMany(g => g.Group).Concat(Perch).Concat(Mountain().Concat(Town()).Concat(Called()).SelectMany(g => g)).Distinct().Select(Foes.Of).Where(f => f != null));
    }

    private static List<Dd1Foe> AndWhomTheyCall(IEnumerable<Dd1Foe> foes)
    {
        var all = foes.GroupBy(f => f.Id).Select(g => g.First()).ToList();
        for (int i = 0; i < all.Count; i++)                  // and whoever those call
            all.AddRange(all[i].Calls.Select(Foes.Of).Where(c => c != null && all.All(f => f.Id != c.Id)).GroupBy(c => c.Id).Select(g => g.First()).ToList());
        return all;
    }

    [Fact]
    public void EveryGroupOfTheFourRegionsHasItsBodies()
    {
        var missing = Groups().Where(g => Foes.Group(g.Group) == null).Select(g => $"{g.Region} {g.Level}: " + string.Join(" ", g.Group.Where(m => Foes.ClassOf(m) == null))).Distinct().ToList();
        Assert.True(missing.Count == 0, string.Join("\n", missing));
        var foes = Everyone();
        _out.WriteLine($"{Groups().Count()} groups, {foes.Count} foes, {foes.SelectMany(f => f.Skills).Count()} skills, {foes.SelectMany(f => f.Rules).Distinct().Count()} rules");
        Assert.InRange(foes.Count, 190, 220);
    }

    [Fact]
    public void EveryGroupOfTheDarkestDungeonHasItsBodies()
    {
        var groups = Mountain().ToList();
        Assert.InRange(groups.Count, 30, 40);
        Assert.All(groups, group => Assert.True(Foes.Group(group) != null, string.Join(" ", group.Where(m => Foes.ClassOf(m) == null))));
        // Nobody in it is wider than DD2's four ranks allow.
        Assert.All(groups, group => Assert.InRange(group.Sum(m => Foes.Of(m).Size), 1, 4));
    }

    [Fact]
    public void EveryGroupThatComesDownOnTheHamletHasItsBodies()
    {
        var groups = Town().ToList();
        Assert.Equal(15, groups.Count);                       // eight for the invasion, six for weaker parties, and their leader with his keg
        Assert.All(groups, group => Assert.True(Foes.Group(group) != null, string.Join(" ", group.Where(m => Foes.ClassOf(m) == null))));
        Assert.All(groups, group => Assert.InRange(group.Sum(m => Foes.Of(m).Size), 1, 4));
        Assert.Contains(groups, group => group.SequenceEqual(new[] { "brigand_sapper_D", "brigand_barrel_D" }));
    }

    [Fact]
    public void EveryBodyAndGestureIsOneOfDd2s()
    {
        var wrong = new List<string>();
        foreach (var (family, body) in Bodies.All)
        {
            if (!Dd2.ContainsKey(("ActorDataClass", body.Of))) wrong.Add(family + ": " + body.Of);
            if (!string.IsNullOrEmpty(body.Corpse) && !Dd2.ContainsKey(("ActorDataClass", body.Corpse))) wrong.Add(family + ": " + body.Corpse);
            if (body.Tint != null && body.Tint.Count != 3) wrong.Add(family + ": tint");
            foreach (var (skill, donor) in body.Skills) if (!Dd2.ContainsKey(("ActorDataSkill", donor))) wrong.Add($"{family} {skill}: {donor}");
        }
        foreach (var foe in Everyone())
        {
            var dd1 = Dd1EnemyKit.Read(Install, foe.Family, foe.Monster[^1]).Skills.Select(s => s.Id).ToHashSet();
            dd1.Remove("kill_self");                         // DD1 has it die by a skill of its own; DD2 lets it die, and into its next form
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
            ["turn_start_effects"] = "Effect", ["m_DeathChainIds"] = "ActorDataClass", ["m_SummonClassActorId"] = "ActorDataClass", ["m_ChangeClassActorId"] = "ActorDataClass", ["token_ignores"] = "TokenIgnore",
        };
        var wrong = new HashSet<string>();
        foreach (var foe in Everyone())
        {
            var known = new HashSet<(string, string)>(Perch.Select(m => ("ActorDataClass", Dd1Foe.IdOf(m))));      // the nest names its bird
            if (foe.LivesBy != null) known.Add(("ActorDataClass", Dd1Foe.IdOf(foe.LivesBy)));                      // DD2 is told his name first
            known.UnionWith(AndWhomTheyCall(new[] { foe }).Select(c => ("ActorDataClass", c.Id)));                 // and every class of them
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
        Assert.Contains("add_stats,8,1,1\n", rabble.Rules.Single(r => r.Kind == "ActorDataStats" && r.Id == rabble.Id).Text);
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

    private static List<Dd1Fighter> Party() => new[] { "crusader", "highwayman", "plague_doctor", "vestal" }
        .Select((c, i) => new Dd1Fighter { Id = (uint)(100 + i), Hero = true, Class = c, Rank = i + 1 }).ToList();

    private static List<Dd1Fighter> Line(IEnumerable<string> monsters)
    {
        var line = new List<Dd1Fighter>();
        foreach (string monster in monsters)
            line.Add(new Dd1Fighter { Id = (uint)line.Count + 1, Class = Dd1Bestiary.Split(monster).Family, Rank = 1 + line.Sum(f => f.Size), Size = Foes.Of(monster)?.Size ?? 1 });
        return line;
    }

    // Whom each skill of the monster reaches, by DD1's ranks.
    private static List<(SkillShape, IReadOnlyList<Dd1Fighter>)> Reach(Dd1Foe foe, Dd1Fighter self, List<Dd1Fighter> party, List<Dd1Fighter> line) =>
        foe.Skills.Select(s => (s.Dd1, Targets(s.Dd1, self, party, line))).ToList();

    private static IReadOnlyList<Dd1Fighter> Targets(SkillShape s, Dd1Fighter self, List<Dd1Fighter> party, List<Dd1Fighter> line) =>
        !s.LaunchRanks.Any(r => r >= self.Rank && r < self.Rank + self.Size) ? Array.Empty<Dd1Fighter>()
        : s.TargetRanks.Count == 0 ? new[] { self }
        : s.Friendly ? line.Where(f => !f.Corpse && (s.SelfTargetValid || f != self)).ToList() : party.Where(h => s.TargetRanks.Contains(h.Rank)).ToList();

    // The same as DD2 says it: by the skill's id there, the skill that raises the dead reaching the corpses.
    private static Func<string, IReadOnlyCollection<uint>> Dd2Reach(Dd1Foe foe, Dd1Fighter self, List<Dd1Fighter> party, List<Dd1Fighter> line) => id =>
    {
        var skill = foe.Skills.Single(s => s.Ways.Any(w => w.Id == id));
        return (skill.Ways.Count > 1 ? line.Where(f => f.Corpse) : Targets(skill.Dd1, self, party, line)).Select(f => f.Id).ToList();
    };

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
    public void EveryMonsterIsCalledWhatDd1TakesItFor()
    {
        Assert.Empty(Everyone().Where(f => string.IsNullOrEmpty(f.Nature)).Select(f => f.Monster));
        Assert.Equal("Unholy", Foes.Of("skeleton_common_A").Nature);
        Assert.Equal("Human / Beast", Foes.Of("swinetaur_A").Nature);
        Assert.Same(Foes.Of("swinetaur_A"), Foes.OfClass("dd3_foe_swinetaur_A_corpse"));
        Assert.Null(Foes.OfClass("cave_swine_brute"));
    }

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
                var mind = new Dd1Mind(Brains[foe.Brain]);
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
    public void TheShriekerFliesOffAfterFourRoundsAndTakesItsNestAlong()
    {
        var crow = Foes.Of("crow_A");
        var nest = Foes.Of("nest_A");
        Assert.True(crow.Body.Drawn && nest.Body.Drawn);
        Assert.Null(crow.CorpseId);
        Assert.Empty(nest.Skills);
        Assert.Contains("add_stats,60,0,0\n", Rule(nest, "ActorDataStats"));                        // it never acts
        Assert.Contains("m_DeathChainIds," + crow.Id + "\n", Rule(nest, "ActorDataClass"));
        Assert.Contains("add_stats,75,7,3\n", Rule(crow, "ActorDataStats"));
        Assert.Contains("turn_start_effects,add_1_dodge\n", Rule(crow, "ActorDataEffects"));
        Assert.Contains("m_IsStallInvalidating,True\n", Rule(crow, "ActorDataClass"));

        var line = Line(new[] { "nest_A", "crow_A" });
        var party = Party();
        var all = party.Concat(line).ToList();
        var rng = new Rng(9);
        for (int fight = 0; fight < 60; fight++)
        {
            var acting = Foes.Enter(crow);
            string last = null;
            for (int turn = 1; turn <= 12; turn++)
            {
                if (turn % 3 == 1) acting.RoundStarts();
                acting.TurnStarts();
                string deed = acting.Decide(all, Dd2Reach(crow, line[1], party, line), rng).Skill.Dd1.Id;
                acting.Acts();
                acting.TurnEnds();
                Assert.Equal(turn == 12, deed == "escape");
                if (deed is "caw" or "flutter") Assert.Equal(1, turn % 3);                          // only as a round opens
                if (deed == "peck") Assert.NotEqual("peck", last);                                  // its beak needs a rest
                last = deed;
            }
        }
        Assert.Contains("instant_kill", Rule(crow, "ActorDataEffects", "escape"));

        string Rule(Dd1Foe foe, string kind, string skill = null) =>
            foe.Rules.Single(r => r.Kind == kind && r.Id == (skill == null ? foe.Id : foe.Skills.Single(s => s.Dd1.Id == skill).Ways[0].Id)).Text;
    }

    [Fact]
    public void WhatIsDrawnHasItsDrawings()
    {
        foreach (string monster in Perch)
        {
            var foe = Foes.Of(monster);
            var art = Dd1MonsterArt.Read(Install, foe.Family, monster[^1]);
            Assert.NotNull(art.Death);
            foreach (string pose in foe.Skills.Select(s => art.Of(s.Dd1.Id).Pose).Concat(new[] { "combat", "defend" }))
            {
                var (folder, stem) = Dd1MonsterArt.Pose(Install, foe.Family, pose);
                Assert.True(File.Exists(Path.Combine(folder, stem + ".skel")), stem);
                Assert.Contains(Path.Combine(folder, stem + ".png"), Dd1MonsterArt.Pictures(Install, _ => false, monster));
            }
            foreach (var deed in foe.Skills.Select(s => art.Of(s.Dd1.Id)))
                Assert.NotNull(Dd1MonsterArt.Burst(Install, foe.Family, deed.Burst));
        }
        Assert.Null(Dd1MonsterArt.Burst(Install, "crow", "nothing_of_that_name"));
        // Blood at the chest, fear over the head, a web at the feet.
        Assert.Equal(("blood_splatter", .6f), Struck("crow", "peck"));
        Assert.Equal(("drum_fear_target", .92f), Struck("swine_drummer", "drum_fear"));
        Assert.Equal(("web_target", 0f), Struck("spider_webber", "spider_web"));
        Assert.Contains(Dd1MonsterArt.Pictures(Install, _ => false, "crow_A"), p => p.EndsWith("stress_cloud.sprite.png"));
        // Where a 3D figure stands for it, only what bursts out of it is still drawn.
        var bursts = Dd1MonsterArt.Pictures(Install, family => family == "crow", "crow_A").ToList();
        Assert.Contains(bursts, p => p.EndsWith("stress_cloud.sprite.png"));
        Assert.DoesNotContain(bursts, p => Path.GetFileName(Path.GetDirectoryName(p)) == "anim");

        (string Strike, float Height) Struck(string family, string skill) =>
            Dd1MonsterArt.Read(Install, family, 'A').Of(skill) is { } deed ? (deed.Strike, deed.Height) : default;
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
        var mind = new Dd1Mind(Brains[bearer.Brain]);
        string last() => mind.Extra(Dd1Moment.RoundOver, line[2], line, null, Array.Empty<int>())?.Skill;
        mind.Begin();
        Assert.Null(last());
        line[0].Class = "corpse";
        Assert.Equal("unholy_rally", last());
        line[2].Stunned = true;
        Assert.Null(last());
        line[2].Stunned = false;
        mind.Used("unholy_rally", extra: true);
        Assert.Null(last());
        mind.Begin();
        Assert.Equal("unholy_rally", last());

        var rally = bearer.Skills.Single(s => s.Dd1.Id == "unholy_rally");
        Assert.Equal(2, rally.Ways.Count);
        Assert.Equal(1f, rally.Ways.Sum(w => w.Share), 3);
        Assert.Equal(new[] { "skeleton_common_A", "skeleton_militia_A" }, bearer.Calls.OrderBy(c => c));
        Assert.NotNull(bearer.Rouses);
    }

    /// <summary>What DD1 gives a turn for besides a monster's own: its friend's wound, a friend's skill, the start or the end of a round.</summary>
    [Fact]
    public void SomeActWhenDd1SaysSo()
    {
        Dd1ExtraTurn turn(string brain, Dd1Moment moment, List<Dd1Fighter> line, string skill = null, params int[] had) =>
            new Dd1Mind(Brains[brain]).Extra(moment, line[0], line, skill, had);

        var pen = Line(new[] { "swine_prince_A", "swine_piglet_A" });
        pen[0].JustHurt = true;                                                 // his own wounds do not count
        Assert.Null(turn("swine_prince", Dd1Moment.TurnOver, pen));
        pen[1].JustHurt = true;
        Assert.Equal("obliterate_enraged", turn("swine_prince", Dd1Moment.TurnOver, pen).Skill);
        Assert.True(turn("swine_prince", Dd1Moment.RoundOver, pen).Again);      // whenever the piglet is hurt, also twice in a round
        Assert.Null(turn("swine_prince", Dd1Moment.RoundStarts, pen));

        var gun = Line(new[] { "brigand_cannon_B", "brigand_fuseman_B" });
        Assert.Equal("", turn("cannon_B", Dd1Moment.TurnOver, gun, "light_fuse").Skill);
        Assert.Null(turn("cannon_B", Dd1Moment.TurnOver, gun, "quick_shot"));
    }

    /// <summary>DD1's Siren: her song comes first in every round while nobody is hers, and she calls the sea while she is alone.</summary>
    [Fact]
    public void TheSirenSingsUntilSomebodyIsHers()
    {
        var siren = Foes.Of("siren_A");
        var alone = Line(new[] { "siren_A" });
        Assert.True(Habits("siren_A", Party(), alone)["siren_song"] > 980);
        var later = Habits("siren_A", Party(), alone, 2);                       // song 2, sea 2 and 1, two blasts of her conch
        Assert.InRange(later["siren_song"], 220, 350);
        Assert.InRange(later["conch_summon"], 360, 500);

        var party = Party();
        party[1].Enthralled = true;
        var hers = Habits("siren_A", party, alone);
        Assert.False(hers.ContainsKey("siren_song"));
        Assert.InRange(hers["conch_summon"], 260, 410);                         // one of three
        Assert.False(Habits("siren_A", party, Line(new[] { "siren_A", "octotank_A" })).ContainsKey("conch_summon"));
        var last = Party().Take(1).ToList();
        Assert.False(Habits("siren_A", last, alone).ContainsKey("siren_song")); // somebody has to be left to be struck

        Assert.Equal(10, siren.StressOfTheEnthralled);
        Assert.Equal(0, Foes.Of("necromancer_A").StressOfTheEnthralled);
        Assert.Contains(siren.Rules, r => r.Id == Dd1FoeRules.Enthralled && r.Kind == "Token" && r.Text.Contains("m_DurationType,performer_turn_end") && r.Text.Contains("m_DurationAmount,2"));
        Assert.Contains(siren.Rules, r => r.Id == "dd3_enthral_70pct" && r.Text.Contains("m_TokenAddId," + Dd1FoeRules.Enthralled));
        Assert.Contains(siren.Rules, r => r.Id == Dd1FoeRules.Awaken && r.Text.Contains("m_TokenRemoveId," + Dd1FoeRules.Enthralled));
        Assert.Empty(siren.Unsaid);
        Assert.Equal(new[] { "fishman_harpoon_A", "jellyfish_A", "octotank_A" }, siren.Calls.OrderBy(c => c));
    }

    [Fact]
    public void WhomTheSongHasTakenIsNotStruckWhileThereIsAnybodyElse()
    {
        var siren = Foes.Of("siren_A");
        var line = Line(new[] { "siren_A" });
        var party = Party();
        party[2].Enthralled = true;
        var reach = Dd2Reach(siren, line[0], party, line);
        var rng = new Rng(4);
        for (int i = 0; i < 200; i++)
        {
            var acting = Foes.Enter(siren);
            acting.RoundStarts();
            acting.TurnStarts();
            var deed = acting.Decide(party.Concat(line).ToList(), reach, rng);
            Assert.DoesNotContain(party[2].Id, deed.Targets);
            if (deed.Skill.Dd1.Id == "conch_horror") Assert.Equal(3, deed.Targets.Count);
        }
        foreach (var hero in party) hero.Enthralled = true;
        var nobody = Foes.Enter(siren);
        nobody.RoundStarts();
        nobody.TurnStarts();
        Assert.NotEmpty(nobody.Decide(party.Concat(line).ToList(), reach, rng).Targets);
    }

    /// <summary>DD1's Hag: whoever stands in her reach goes into the pot at the start of a round, while there is nobody in it.</summary>
    [Fact]
    public void TheHagFillsHerPotFirst()
    {
        var hag = Foes.Of("hag_A");
        var empty = Foes.Of("cauldron_empty_A");
        var full = Foes.Of("cauldron_full_A");
        string Rule(Dd1Foe foe, string kind) => foe.Rules.Single(r => r.Kind == kind && r.Id == foe.Id).Text;
        var line = Line(new[] { "cauldron_empty_A", "hag_A" });
        line[0].CanHold = true;
        Assert.True(Habits("hag_A", Party(), line)["hag_grab"] > 950);
        var second = Habits("hag_A", Party(), line, 2);                                              // only as the first thing in a round
        Assert.Equal(1000, second["hag_tenderize"]);

        var alone = Party();
        foreach (var hero in alone.Skip(1)) hero.Fallen = true;
        Assert.False(Habits("hag_A", alone, line).ContainsKey("hag_grab"));                         // the last one stays
        var dying = Party();
        foreach (var hero in dying.Skip(1)) hero.AtDeathsDoor = true;
        var grab = hag.Skills.Single(s => s.Dd1.Id == "hag_grab").Dd1;
        for (int i = 0; i < 50; i++) Assert.Same(dying[0], Brains["hag_A"].Target(grab, dying, new Rng(i)));
        foreach (var hero in dying) hero.AtDeathsDoor = true;
        Assert.False(Habits("hag_A", dying, line).ContainsKey("hag_grab"));

        var cooking = Line(new[] { "cauldron_full_A", "hag_A" });
        var then = Habits("hag_A", Party(), cooking);
        Assert.False(then.ContainsKey("hag_grab"));
        Assert.InRange(then["hag_season"], 400, 600);
        Assert.InRange(then["hag_tenderize"], 400, 600);
        Assert.Empty(hag.Unsaid);
        Assert.True(grab.Captures);

        Assert.Equal("cauldron_full_A", empty.Full);
        Assert.Contains("m_IsTargetable,False\n", Rule(empty, "ActorDataClass"));
        Assert.Contains("m_DeathChainIds," + hag.Id + "\n", Rule(empty, "ActorDataClass"));
        Assert.Contains(empty.Rules, r => r.Id == empty.Fills && r.Text.Contains("m_ChangeClassActorId," + full.Id));
        Assert.Contains("cauldron_full_A", empty.Calls);
        Assert.Equal("cauldron_empty_A", full.Empty);
        Assert.Contains("cauldron_empty_A", full.Calls);
        Assert.Equal(.0875f, full.Simmers, 4);
        Assert.True(full.LetsGoAtDeathsDoor);
        Assert.DoesNotContain("m_IsTargetable", Rule(full, "ActorDataClass"));
        Assert.Contains("on_release_per_turn_captured_effects,dd3_simmer_875\n", Rule(full, "ActorDataEffects"));
        Assert.Contains(full.Rules, r => r.Id == "dd3_simmer_875" && r.Text.Contains("m_HealthDamagePercent,0.0875\n"));
        Assert.Null(full.CorpseId);
        Assert.True(empty.Skills.Count == 0 && full.Skills.Count == 0);
    }

    /// <summary>DD1's Brigand cannon has no turn of its own: it calls men at a round's start and fires when one of them has lit the fuse.</summary>
    [Fact]
    public void TheCannonFiresWhenTheFuseIsLit()
    {
        var cannon = Foes.Of("brigand_cannon_B");
        var match = Foes.Of("brigand_fuseman_B");
        string Rule(Dd1Foe foe, string kind) => foe.Rules.Single(r => r.Kind == kind && r.Id == foe.Id).Text;
        Assert.Empty(cannon.Unsaid);
        Assert.Empty(match.Unsaid);
        Assert.Matches("add_stats,\\d+,\\d+,0\\n", Rule(cannon, "ActorDataStats"));
        Assert.Matches("add_stats,\\d+,-9,1\\n", Rule(match, "ActorDataStats"));                     // after everybody else
        Assert.Contains("dd3_armour_25", Rule(cannon, "ActorDataEffects"));
        Assert.Contains(cannon.Rules, r => r.Kind == "ActorDataStats" && r.Id == "dd3_armour_25" && r.Text.Contains("health_damage_received_percent\nadd_stats,-0.25"));
        Assert.Contains(cannon.Rules, r => r.Id == "dd3_relief_10" && r.Text.Contains("m_StressHeal,1\n"));       // whoever laughs last
        Assert.Contains("brigand_fuseman_B", cannon.Calls);
        Assert.Contains("m_DeathChainIds," + cannon.Id + "\n", Rule(match, "ActorDataClass"));

        var line = Line(new[] { "brigand_cutthroat_B", "brigand_cannon_B" });
        Assert.Equal("cannon_summon", new Dd1Mind(Brains["cannon_B"]).Extra(Dd1Moment.RoundStarts, line[1], line, null, Array.Empty<int>()).Skill);
        var full = Line(new[] { "brigand_cutthroat_B", "brigand_cannon_B", "brigand_fuseman_B", "brigand_fusilier_B" });
        Assert.Null(new Dd1Mind(Brains["cannon_B"]).Extra(Dd1Moment.RoundStarts, full[1], full, null, Array.Empty<int>()));
        Assert.Equal(1000, Habits("brigand_fuseman_B", Party(), full)["light_fuse"]);
        Assert.Equal(1000, Habits("brigand_fuseman_B", Party(), Line(new[] { "brigand_cutthroat_B", "brigand_fuseman_B" }))["hot_shot"]);
        var fires = Habits("brigand_cannon_B", Party(), full);
        Assert.InRange(fires["cannon_boom"], 640, 760);
        Assert.Equal(1000, fires["cannon_boom"] + fires["cannon_misfire"]);
    }

    /// <summary>DD1's Drowned Captain calls a man who anchors whoever stands in front. The two of them shield each other, and the captain heals
    /// for as long as somebody is held.</summary>
    [Fact]
    public void TheCaptainCallsAManWithAnAnchor()
    {
        var captain = Foes.Of("drowned_captain_B");
        var man = Foes.Of("drowned_anchor_B");
        var held = Foes.Of("drowned_anchored_B");
        string Of(Dd1Foe foe, string kind, string id) => foe.Rules.Single(r => r.Kind == kind && r.Id == id).Text;
        Assert.Empty(captain.Unsaid);
        Assert.Empty(man.Unsaid);
        Assert.Empty(held.Unsaid);
        Assert.Contains("drowned_anchor_B", captain.Calls);

        var grapple = man.Skills.Single(s => s.Dd1.Id == "anchor_grapple");
        Assert.Equal((true, false), (grapple.Dd1.Anchors, grapple.Dd1.Captures));                       // he stays in the line
        Assert.Contains("m_TargetSkillTags,move\n", Of(man, "SkillBlock", Dd1FoeRules.Anchored));
        Assert.Contains("m_IsRemovedOnSourceDeath,True\n", Of(man, "Token", Dd1FoeRules.Anchored));
        Assert.Contains("m_TokenRemoveId," + Dd1FoeRules.Anchored + "\n", Of(man, "Effect", Dd1FoeRules.LetGo));
        Assert.Equal(("drowned_anchored_B", "drowned_anchor_B"), (man.Full, held.Empty));
        Assert.Contains("m_ChangeClassActorId," + held.Id + "\n", Of(man, "Effect", man.Fills));
        Assert.Contains("m_ChangeClassActorId," + man.Id + "\n", Of(held, "Effect", held.Empties));
        Assert.Equal(6, held.Weighs);
        Assert.Empty(held.Skills);

        Assert.Equal(("drowned_anchored", "drowned_captain"), (captain.Companion, man.Companion));
        Assert.Equal(.03f, captain.CompanionHeals, 3);
        Assert.Equal(0f, man.CompanionHeals);
        Assert.Contains("health_damage_received_percent\nadd_stats,-0.5\n", Of(captain, "ActorDataStats", captain.CompanionHelp.Buff));
        Assert.Contains("m_BuffRemoveTag," + captain.CompanionHelp.Buff + "\n", Of(captain, "Effect", captain.CompanionHelp.Takes));

        string First(params string[] crew) { var line = Line(crew); return new Dd1Mind(Brains["drowned_captain"]).Extra(Dd1Moment.RoundStarts, line.Last(), line, null, Array.Empty<int>())?.Skill; }
        Assert.Equal("all_hands", First("drowned_captain_B"));
        Assert.Null(First("drowned_anchored_B", "drowned_captain_B"));
    }

    /// <summary>The end of DD1: the Ancestor falls into the next of his forms, and no blow reaches the first. Whoever strikes the third is
    /// healed and poisoned by it, and the last asks the player for one of the four.</summary>
    [Fact]
    public void TheAncestorFallsThroughFourForms()
    {
        string Of(Dd1Foe foe, string kind) => foe.Rules.Single(r => r.Kind == kind && r.Id == foe.Id).Text;
        float Life(Dd1Foe foe) => float.Parse(Of(foe, "ActorDataStats").Split("add_stats,")[1].Split(',')[0], System.Globalization.CultureInfo.InvariantCulture);
        var small = Foes.Of("ancestor_small_D");
        var (big, pod, heart) = (Foes.Of(small.Next), Foes.Of(Foes.Of(small.Next).Next), Foes.Of(Foes.Of(Foes.Of(small.Next).Next).Next));
        Assert.Equal(new[] { "ancestor_big_D", "ancestor_pod_D", "ancestor_heart_D", null }, new[] { small.Next, big.Next, pod.Next, heart.Next });
        Assert.Equal(new[] { 1, 1, 4, 4 }, new[] { small.Size, big.Size, pod.Size, heart.Size });
        Assert.All(new[] { small, big, pod, heart }, form => Assert.Empty(form.Unsaid));
        Assert.All(new[] { small, big, pod, heart }, form => Assert.Contains("m_IsStallInvalidating,True\n", Of(form, "ActorDataClass")));

        // He has five lives, which only the false images' deaths take from him; the true ones and the false die with him.
        Assert.Equal(5f, Life(small));
        Assert.EndsWith(",-1", Of(small, "ActorDataStats").Split('\n')[1]);           // DD2 lets nobody act on himself who cannot be struck
        Assert.DoesNotContain("m_IsTargetable", Of(small, "ActorDataClass"));
        var (flawed, perfect, nothing) = (Foes.Of("ancestor_flawed_D"), Foes.Of("ancestor_perfect_D"), Foes.Of("ancestor_nebula_D"));
        Assert.Equal(("ancestor_small", 1), flawed.Costs);
        Assert.Equal(0, perfect.Costs.Life);
        Assert.All(new[] { flawed, perfect }, image => Assert.Contains("m_DeathChainIds," + small.Id + "\n", Of(image, "ActorDataClass")));
        // Three places of nothing come with his second form, which nobody can strike and which do nothing.
        Assert.Contains("m_DeathFrontActorClassIds," + string.Join(",", Enumerable.Repeat(nothing.Id, 3)) + "\n", Of(small, "ActorDataClass"));
        Assert.Contains("m_IsTargetable,False\n", Of(nothing, "ActorDataClass"));
        Assert.Contains("m_DeathChainIds," + big.Id + "\n", Of(nothing, "ActorDataClass"));
        Assert.EndsWith(",0", Of(nothing, "ActorDataStats").Split('\n')[1]);
        Assert.Empty(nothing.Skills);
        Assert.Contains("performer_effects,move_shuffle\n", big.Rules.Single(r => r.Kind == "ActorDataEffects" && r.Id == big.Skills.Single(s => s.Dd1.Id == "ancestor_fuse_two").Ways[0].Id).Text);

        // He calls three at once, and DD2 hears of each of them by a name of its own.
        var calls = small.Skills.Single(s => s.Dd1.Id == "summon_mixed");
        Assert.Equal(8, calls.Ways.Count);
        Assert.Equal(1f, calls.Ways.Sum(w => w.Share), 3);
        Assert.All(calls.Ways, way =>
        {
            var line = small.Rules.Single(r => r.Kind == "ActorDataEffects" && r.Id == way.Id).Text.Split('\n').Single(l => l.StartsWith("performer_effects,")).Split(',').Skip(1).ToList();
            Assert.Equal(3, line.Distinct().Count());
            Assert.All(line, effect => Assert.Contains("m_SummonIfRoom,True\n", small.Rules.Single(r => r.Kind == "Effect" && r.Id == effect).Text));
        });

        Assert.Equal(.75f, pod.NextLife);
        var answer = Of(pod, "ActorDataEffects").Split('\n').Single(l => l.StartsWith("on_hit_as_target_to_performer_effects,"));
        Assert.Contains("dd3_heal_", answer);
        Assert.Contains("dd3_blight_", answer);
        Assert.Contains("performer_after_target_effects,instant_kill\n", pod.Rules.Single(r => r.Kind == "ActorDataEffects" && r.Id == pod.Skills.Single(s => s.Dd1.Id == "pod_die").Ways[0].Id).Text);

        var pill = heart.Skills.Single(s => s.Dd1.Id == "kill_pill");
        Assert.True(pill.Dd1.PlayerChooses);
        Assert.Equal(new[] { 1, 2, 3, 4 }, pill.Dd1.TargetRanks);
        Assert.Contains("target_effects,instant_kill\n", heart.Rules.Single(r => r.Kind == "ActorDataEffects" && r.Id == pill.Ways[0].Id).Text);
    }

    /// <summary>What he does: true images first, then whatever there is room for; and the heart asks twice, each time for one of all who are left.</summary>
    [Fact]
    public void TheHeartAsksTwice()
    {
        var alone = Line(new[] { "ancestor_small_D" });
        Assert.Equal(new[] { "summon_perfect" }, Habits("ancestor_small_D", Party(), alone, 1).Keys);
        Assert.Equal(new[] { "summon_flawed" }, Habits("ancestor_small_D", Party(), alone, 3).Keys);
        var two = Line(new[] { "ancestor_perfect_D", "ancestor_small_D" });
        Assert.Equal(new[] { "summon_flawed", "summon_mixed" }, Habits("ancestor_small_D", Party(), two, 3).Keys.OrderBy(k => k));

        var heart = Line(new[] { "ancestor_heart_D" });
        var party = Party();
        string Asks(float life, int heroes, ICollection<int> had = null)
        {
            heart[0].Life = life;
            return new Dd1Mind(Brains["ancestor_heart_D"]).Extra(Dd1Moment.TurnOver, heart[0], party.Take(heroes).Concat(heart).ToList(), null, had ?? Array.Empty<int>())?.Skill;
        }
        Assert.Null(Asks(.8f, 4));
        Assert.Equal("kill_pill", Asks(.6f, 4));
        Assert.Null(Asks(.6f, 3));
        Assert.Equal("kill_pill", Asks(.3f, 3));
        Assert.Null(Asks(.3f, 2));

        // Whom the player names it takes.
        var foe = Foes.Enter(Foes.Of("ancestor_heart_D"));
        heart[0].Life = .6f;
        var all = party.Concat(heart).ToList();
        Assert.True(foe.TakesATurn(Dd1Moment.TurnOver, heart[0], all));
        Assert.True(foe.AsksThePlayer);
        foe.Named = party[2].Id;
        foe.TurnStarts();
        for (int seed = 1; seed < 20; seed++)
            Assert.Equal(new[] { party[2].Id }, foe.Decide(all, _ => party.Select(h => h.Id).ToList(), new Rng(seed)).Targets);
    }

    /// <summary>The Mountain's white cell wants the party gone more with every turn, but never in its first.</summary>
    [Fact]
    public void TheWhiteCellGrowsTiredOfTheParty()
    {
        Assert.True(Foes.Of("cell_white_D").Skills.Single(s => s.Dd1.Id == "cell_teleport").Dd1.Teleports);
        var line = Line(new[] { "cyst_D", "cell_white_D" });
        int At(int turn) => Habits("cell_white_D", Party(), line, turn).TryGetValue("cell_teleport", out int times) ? times : 0;
        Assert.Equal(0, At(1));
        Assert.InRange(At(2), 130, 230);        // 11 of 61
        Assert.InRange(At(6), 370, 510);        // 39 of 89
    }

    /// <summary>DD1's Flesh is four parts with one life. Before every round each of them becomes another, and what it is then says how well it is
    /// armoured, whom it reaches and where it can stand.</summary>
    [Fact]
    public void TheFleshHasOneLifeAndManyShapes()
    {
        var parts = new[] { "melee", "guard", "weak", "ranged" }.Select(shape => Foes.Of($"formless_{shape}_B")).ToList();
        string Of(Dd1Foe foe, string kind) => foe.Rules.Single(r => r.Kind == kind && r.Id == foe.Id).Text;
        Assert.All(parts, part => Assert.Empty(part.Unsaid));
        Assert.All(parts, part => Assert.True(part.SharesLife));
        Assert.Single(parts.Select(part => part.Body.Of).Distinct());                 // DD2 builds no new body for another shape of the same
        Assert.Single(parts.Select(part => Of(part, "ActorDataStats").Split("add_stats,")[1].Split(',')[0]).Distinct());
        foreach (var part in parts)
        {
            var chain = Of(part, "ActorDataClass").Split('\n').Single(l => l.StartsWith("m_DeathChainIds,")).Split(',').Skip(1);
            Assert.Equal(parts.Select(p => p.Id).OrderBy(id => id), chain.OrderBy(id => id));                       // they die together
            Assert.Contains("m_ActorChangeClassHealType,MAX_HP_DELTA\n", Of(part, "ActorDataClass"));
            foreach (var (monster, effect, _, _) in part.Shapes)
                if (effect == null) Assert.Equal(part.Monster, monster);
                else Assert.Contains("m_ChangeClassActorId," + Dd1Foe.IdOf(monster) + "\n", part.Rules.Single(r => r.Kind == "Effect" && r.Id == effect).Text);
        }
        var (melee, guard, weak) = (parts[0], parts[1], parts[2]);
        Assert.Contains("health_damage_received_percent\nadd_stats,", Of(guard, "ActorDataStats"));
        Assert.EndsWith(",-0.8", Of(guard, "ActorDataStats").Split('\n')[1]);
        Assert.EndsWith(",0", Of(weak, "ActorDataStats").Split('\n')[1]);
        Assert.DoesNotContain("spawn_effects", Of(guard, "ActorDataEffects"));

        var rng = new Rng(7);
        List<string> Next(Dd1Foe part, int rank) => Enumerable.Range(0, 2000).Select(_ => part.Shifts(rank, rng)).Select(e => part.Shapes.First(s => s.Effect == e).Monster).ToList();
        var front = Next(melee, 1);
        Assert.InRange(front.Count(m => m == "formless_melee_B"), 900, 1100);           // half of the time it stays what it is
        Assert.Equal(new[] { "formless_guard_B", "formless_melee_B", "formless_weak_B" }, front.Distinct().OrderBy(m => m));
        Assert.DoesNotContain("formless_melee_B", Next(guard, 3));                      // its teeth reach from the first two ranks only
        Assert.DoesNotContain("formless_ranged_B", Next(guard, 2));
    }

    /// <summary>DD1's Prophet aims at one or two ranks before a round, and at its end stone comes down on whoever stands in them then.</summary>
    [Fact]
    public void TheProphetsStonesFallOnTheRanksHeAimedAt()
    {
        var prophet = Foes.Of("prophet_B");
        Assert.Empty(prophet.Unsaid);
        Assert.True(prophet.Skills.Single(s => s.Dd1.Id == "prophet_mark").Dd1.Aims);
        Assert.True(prophet.Skills.Single(s => s.Dd1.Id == "prophet_attack").Dd1.StrikesTheAimed);
        var line = Line(new[] { "pew_small_B", "pew_medium_B", "pew_large_B", "prophet_B" });
        var self = line[3];
        var party = Party();
        var all = party.Concat(line).ToList();
        var reach = Dd2Reach(prophet, self, party, line);
        var rng = new Rng(6);
        int two = 0;
        for (int i = 0; i < 400; i++)
        {
            foreach (var hero in party) { hero.Aimed = hero.Taunting = false; }
            var acting = Foes.Enter(prophet);
            acting.RoundStarts();
            Assert.True(acting.TakesATurn(Dd1Moment.RoundStarts, self, all));
            acting.TurnStarts();
            var aim = acting.Decide(all, reach, rng);
            Assert.Equal("prophet_mark", aim.Skill.Dd1.Id);
            acting.Acts();
            acting.TurnEnds();
            if (aim.Targets.Count == 2) two++;
            var ranks = party.Where(h => aim.Targets.Contains(h.Id)).Select(h => h.Rank).ToList();

            acting.TurnStarts();
            Assert.Contains(acting.Decide(all, reach, rng).Skill.Dd1.Id, new[] { "eye_on_you", "fulminate" });      // his own turn
            acting.Acts();
            acting.TurnEnds();

            (party[0].Rank, party[1].Rank) = (party[1].Rank, party[0].Rank);                                         // two of them change places
            foreach (var hero in party) hero.Aimed = ranks.Contains(hero.Rank);
            party[3].Taunting = true;                                                                                // and nobody can draw stones
            Assert.True(acting.TakesATurn(Dd1Moment.RoundOver, self, all));
            acting.TurnStarts();
            var fall = acting.Decide(all, reach, rng);
            Assert.Equal("prophet_attack", fall.Skill.Dd1.Id);
            Assert.Equal(party.Where(h => ranks.Contains(h.Rank)).Select(h => h.Id).OrderBy(id => id), fall.Targets.OrderBy(id => id));
        }
        Assert.InRange(two, 180, 260);

        foreach (var hero in party) hero.Aimed = false;                                                              // whoever stood there is gone
        var nobody = Foes.Enter(prophet);
        nobody.RoundStarts();
        Assert.True(nobody.TakesATurn(Dd1Moment.RoundOver, self, all));
        nobody.TurnStarts();
        Assert.Null(nobody.Decide(all, reach, rng));
    }

    /// <summary>The brigands' leader aims before a round and lets it blow up at its end, but only while his powder keg stands there. The keg itself does
    /// nothing but answer whoever strikes it, as often as somebody does.</summary>
    [Fact]
    public void TheBrigandsLeaderNeedsHisKeg()
    {
        var vvulf = Foes.Of("brigand_sapper_D");
        var keg = Foes.Of("brigand_barrel_D");
        Assert.Empty(vvulf.Unsaid);
        Assert.Empty(keg.Unsaid);
        Assert.Equal(new[] { "brigand_barrel_D", "brigand_raider_D" }, vvulf.Calls.OrderBy(c => c));
        Assert.Equal("brigand_sapper_D", keg.LivesBy);
        Assert.True(keg.KeepsTheAim);
        Assert.DoesNotContain(Everyone(), f => f.KeepsTheAim && f.Family != "brigand_barrel");

        // DD1: 6 to 8 points, at Champion level eight tenths of them, and a token for the next blow with every answer.
        Assert.Empty(keg.Skills);
        string id = Assert.Single(keg.Riposte.Ways).Id;
        Assert.Contains("add_stats,5,1,0.12", keg.Rules.Single(r => r.Kind == "ActorDataStats" && r.Id == id).Text);
        Assert.Contains("performer_effects,add_1_riposte\n", keg.Rules.Single(r => r.Kind == "ActorDataEffects" && r.Id == id).Text);
        string rule = keg.Rules.Single(r => r.Kind == "ActorDataSkill" && r.Id == id).Text;
        foreach (string said in new[] { "m_IsRiposteDamaging,True", "m_IsRiposteNonDamaging,True", "token_ignores,til_standard_riposte", "launch_ranks,1,2,3,4", "target_ranks,1,2,3,4" }) Assert.Contains(said + "\n", rule);
        Assert.DoesNotContain("m_CanBeRiposted", rule);
        Assert.Contains("spawn_effects,add_1_riposte\n", keg.Rules.Single(r => r.Kind == "ActorDataEffects" && r.Id == keg.Id).Text);
        Assert.Equal("Riposte", keg.Words["skill_name_" + id]);
        Assert.Contains("m_IsRiposteDamaging,True", Dd2[("ActorDataSkill", keg.Riposte.Donor)]);                        // only such a gesture is played beside the blow it answers
        Assert.DoesNotContain(Everyone(), f => f.Riposte != null && f != keg);

        var line = Line(new[] { "brigand_sapper_D", "brigand_barrel_D" });
        var party = Party();
        var all = party.Concat(line).ToList();
        var rng = new Rng(3);
        var reach = Dd2Reach(vvulf, line[0], party, line);
        var acting = Foes.Enter(vvulf);
        acting.RoundStarts();
        Assert.True(acting.TakesATurn(Dd1Moment.RoundStarts, line[0], all));
        acting.TurnStarts();
        var aim = acting.Decide(all, reach, rng);
        Assert.Equal("sapper_throw", aim.Skill.Dd1.Id);
        Assert.True(aim.Skill.Dd1.Aims);
        acting.Acts();
        acting.TurnEnds();
        party.Single(h => h.Id == aim.Targets.Single()).Aimed = true;
        Assert.True(acting.TakesATurn(Dd1Moment.RoundOver, line[0], all));
        acting.TurnStarts();
        var boom = acting.Decide(all, reach, rng);
        Assert.Equal("sapper_detonate", boom.Skill.Dd1.Id);
        Assert.Equal(aim.Targets, boom.Targets);
        acting.Acts();
        acting.TurnEnds();

        var alone = Line(new[] { "brigand_sapper_D" });
        var without = Foes.Enter(vvulf);
        without.RoundStarts();
        Assert.False(without.TakesATurn(Dd1Moment.RoundStarts, alone[0], party.Concat(alone).ToList()));
        Assert.False(without.TakesATurn(Dd1Moment.RoundOver, alone[0], party.Concat(alone).ToList()));
        Assert.Equal(new[] { "sapper_summon" }, Habits("brigand_sapper_D", Party(), alone).Keys);                       // first of all he sends for another
        // With raiders about him he stands before one of them, never before the keg.
        Assert.Contains("sapper_guard", Habits("brigand_sapper_D", Party(), Line(new[] { "brigand_raider_D", "brigand_raider_D", "brigand_sapper_D", "brigand_barrel_D" })).Keys);
    }

    /// <summary>`life` and `harm` in foes.json: a share of DD1's.</summary>
    [Fact]
    public void ABodyMayKeepLessLifeAndHarm()
    {
        var bodies = Dd1FoeBodies.Parse("{ 'foes': { 'a': { 'body': 'x' }, 'b': { 'body': 'x', 'life': 0.5, 'harm': 0.25 } } }");
        Assert.Equal((1f, 1f), (bodies.Of("a").Life, bodies.Of("a").Harm));
        Assert.Equal((.5f, .25f), (bodies.Of("b").Life, bodies.Of("b").Harm));
    }

    [Fact]
    public void TheBearersLastTurnComesOnceARoundAndIsForTheDead()
    {
        var bearer = Foes.Of("skeleton_bearer_A");
        var party = Party();
        var line = Line(new[] { "skeleton_common_A", "skeleton_militia_A", "skeleton_bearer_A" });
        var all = party.Concat(line).ToList();
        var reach = Dd2Reach(bearer, line[2], party, line);
        var rng = new Rng(11);
        var raised = new Dictionary<string, int>();
        for (int i = 0; i < 600; i++)
        {
            line[0].Class = "skeleton_common";
            var acting = Foes.Enter(bearer);
            Assert.False(acting.TakesATurn(Dd1Moment.RoundOver, line[2], all));
            line[0].Class = "corpse";
            for (int round = 0; round < 2; round++)
            {
                acting.RoundStarts();
                acting.TurnStarts();
                Assert.NotEqual("unholy_rally", acting.Decide(all, reach, rng).Skill.Dd1.Id);
                acting.Acts();
                acting.TurnEnds();
                Assert.True(acting.TakesATurn(Dd1Moment.RoundOver, line[2], all));
                acting.TurnStarts();
                var deed = acting.Decide(all, reach, rng);
                Assert.Equal("unholy_rally", deed.Skill.Dd1.Id);
                Assert.Equal(new[] { line[0].Id }, deed.Targets);
                raised[deed.Id] = raised.GetValueOrDefault(deed.Id) + 1;
                acting.Acts();
                acting.TurnEnds();
                Assert.False(acting.TakesATurn(Dd1Moment.RoundOver, line[2], all));
            }
        }
        var ways = bearer.Skills.Single(s => s.Dd1.Id == "unholy_rally").Ways;
        foreach (var (id, share) in ways) Assert.InRange(raised[id] / 1200f, share - .05f, share + .05f);

        // The corpse is gone before it gets to act: it lets that turn pass.
        var late = Foes.Enter(bearer);
        late.TurnStarts(); late.TurnEnds();
        Assert.True(late.TakesATurn(Dd1Moment.RoundOver, line[2], all));
        late.TurnStarts();
        line[0].Class = "skeleton_common";
        Assert.Null(late.Decide(all, reach, rng));
    }

    [Fact]
    public void AFoeKeepsToWhatItHasDecidedWhileItCan()
    {
        var foe = Foes.Of("cultist_witch_A");
        var party = Party();
        var line = Line(new[] { "cultist_brawler_A", "cultist_brawler_A", "cultist_witch_A" });
        var all = party.Concat(line).ToList();
        var rng = new Rng(2);
        var acting = Foes.Enter(foe);
        acting.TurnStarts();
        var gone = new HashSet<uint>();
        var reach = Dd2Reach(foe, line[2], party, line);
        IReadOnlyCollection<uint> Left(string id) => reach(id).Where(t => !gone.Contains(t)).ToList();
        var deed = acting.Decide(all, Left, rng);
        for (int i = 0; i < 50; i++) Assert.Same(deed, acting.Decide(all, Left, rng));
        gone.UnionWith(deed.Targets);
        var other = acting.Decide(all, Left, rng);
        Assert.Empty(other.Targets.Intersect(gone));
        acting.Acts();
        gone.UnionWith(other.Targets);
        Assert.Same(other, acting.Decide(all, Left, rng));
    }

    // DD2 leaves a dead hero's body lying in his rank for some rounds.
    [Fact]
    public void TheDeadAreLeftAloneWhileSomebodyLives()
    {
        var foe = Foes.Of("brigand_cutthroat_A");
        var party = Party();
        party[1].Fallen = party[2].Fallen = true;
        var line = Line(new[] { "brigand_cutthroat_A", "brigand_cutthroat_A", "brigand_fusilier_A" });
        var all = party.Concat(line).ToList();
        var rng = new Rng(5);
        int alone = 0, together = 0;
        for (int i = 0; i < 200; i++)
        {
            var acting = Foes.Enter(foe);
            acting.TurnStarts();
            var deed = acting.Decide(all, Dd2Reach(foe, line[0], party, line), rng);
            if (deed.Skill.Dd1.AllTargets) { together++; Assert.Equal(deed.Skill.Dd1.TargetRanks.Count, deed.Targets.Count); }
            else { alone++; Assert.All(deed.Targets, t => Assert.False(all.Single(f => f.Id == t).Fallen)); }
        }
        Assert.True(alone > 20 && together > 20, $"{alone} {together}");

        // Both he can reach are dead: he makes his way to the others.
        (party[0].Fallen, party[2].Fallen) = (true, false);
        var stab = foe.Skills.Single(s => s.Dd1.Id == "bandit_stabby");
        var cuts = Foes.Enter(foe);
        cuts.TurnStarts();
        var way = cuts.Decide(all, id => stab.Ways.Any(w => w.Id == id) ? new uint[] { 100, 101 } : Array.Empty<uint>(), rng);
        Assert.Same(stab, way.Skill);
        Assert.True(all.Single(f => f.Id == Assert.Single(way.Targets)).Fallen);
        Assert.Same(way, cuts.Decide(all, id => stab.Ways.Any(w => w.Id == id) ? new uint[] { 100, 101 } : Array.Empty<uint>(), rng));
    }

    // DD2 complains otherwise: what takes a token from the one who acts comes after the blow.
    [Fact]
    public void NobodyLosesATokenBeforeHisOwnBlow()
    {
        var rules = Everyone().SelectMany(f => f.Rules).Distinct().ToList();
        var own = rules.Where(r => r.Kind == "Effect").ToDictionary(r => r.Id, r => r.Text);
        var wrong = new List<string>();
        foreach (var (_, id, text) in rules.Where(r => r.Kind == "ActorDataEffects"))
            foreach (string effect in text.Split('\n').Where(l => l.StartsWith("performer_effects,")).SelectMany(l => l.Split(',').Skip(1)))
                if ((own.TryGetValue(effect, out string says) || Dd2.TryGetValue(("Effect", effect), out says)) && says.Contains("m_TokenRemove")) wrong.Add(id + ": " + effect);
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    // DD1 gives some blows a chance to reach one more: DD2 draws two for them, and the mind still has all to choose from.
    [Fact]
    public void SomeBlowsReachOneMore()
    {
        var foe = Foes.Of("swinetaur_A");
        var backhand = foe.Skills.Single(s => s.Dd1.Id == "backhand");
        Assert.InRange(backhand.Dd1.ExtraTargetsChance, .05f, .95f);
        var party = Party();
        var line = Line(new[] { "swinetaur_A" });
        var all = party.Concat(line).ToList();
        var rng = new Rng(4);
        var struck = new List<IReadOnlyList<uint>>();
        for (int i = 0; i < 4000; i++)
        {
            var acting = Foes.Enter(foe);
            acting.TurnStarts();
            var deed = acting.Decide(all, id => id == backhand.Ways[0].Id ? new uint[] { 100, 101 } : Array.Empty<uint>(), rng);
            struck.Add(deed.Targets);
            // DD2 draws anew each time it asks. What was decided stays.
            Assert.Same(deed, acting.Decide(all, id => id == backhand.Ways[0].Id ? new uint[] { 102, 101 } : Array.Empty<uint>(), rng));
        }
        Assert.InRange(struck.Count(t => t.Count == 2) / 4000f, backhand.Dd1.ExtraTargetsChance - .04f, backhand.Dd1.ExtraTargetsChance + .04f);
        Assert.All(struck, t => Assert.Equal(t.Count, t.Distinct().Count()));
        Assert.Equal(backhand.Dd1.TargetRanks.Select(r => (uint)(99 + r)).OrderBy(r => r), struck.SelectMany(t => t).Distinct().OrderBy(t => t));
    }
}
