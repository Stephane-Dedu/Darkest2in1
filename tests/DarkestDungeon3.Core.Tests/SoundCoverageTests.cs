using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>Every sound the mod asks DD1 for is one DD1 has, and one that is heard.</summary>
public class SoundCoverageTests
{
    private static readonly string Plugin = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "DarkestDungeon3"));
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly List<string> Banks = FmodEvents.Banks(Install);
    private static readonly Dictionary<string, FmodEvent> Events = FmodEvents.Load(FmodEvents.StringsBank(Install), Banks, Fsb5Index.Load(Banks));
    private static readonly string[] Regions = { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast", "dd2_cave", "crypts", "warrens", "weald", "cove" };

    private static bool Heard(string name, params (string, float)[] values) =>
        Events.TryGetValue(name, out var sound) && sound.Sounding(values).Any(l => !l.Round && l.Loudness > .001f);

    private static void AllHeard(IEnumerable<string> names) => NoneOf(names.Distinct().Where(n => !Heard(n)));

    private static void NoneOf(IEnumerable<string> silent) => Assert.True(!silent.Any(), string.Join(", ", silent));

    [Fact]
    public void EveryNameWrittenInTheModIsOneOfDd1s()
    {
        var asked = Directory.GetFiles(Plugin, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"(/(?:general|ui|town|props|camp)/[a-z0-9_/]+)\"").Select(m => m.Groups[1].Value)).Distinct().ToList();
        Assert.True(asked.Count > 60, asked.Count.ToString());
        bool Unfinished(string name) => name.EndsWith("/") || name.EndsWith("_");
        AllHeard(asked.Where(n => !Unfinished(n)));
        NoneOf(asked.Where(Unfinished).Where(start => !Events.Keys.Any(e => e.StartsWith(start))));
    }

    [Fact]
    public void EveryCurioIsHeardWhateverIsLaidOnIt()
    {
        var silent = new List<string>();
        var library = CurioLibrary.Load(Install);
        foreach (var curio in library.Curios.Values)
            for (int item = 0; item <= curio.Items.Count; item++)
                for (int came = 0; came < 3; came++)
                    if (!Heard("/props/curios/" + library.SoundOf(curio.Id), ("item_index", item), ("result_category", came)))
                        silent.Add($"{curio.Id} item {item} result {came}");
        NoneOf(silent);
    }

    [Fact]
    public void EveryObstacleAndTrapIsHeard()
    {
        var dd1 = Dd1Campaign.Load(Install);
        IEnumerable<string> Of(string table) => Regions.SelectMany(z => dd1.Props(z).Table(table)).Select(p => p.Id).Distinct();
        AllHeard(Of(ZoneProps.Obstacles).SelectMany(id => new[] { "/props/obstacles/" + id, "/props/obstacles/" + id + "_by_hand" }));
        AllHeard(Of(ZoneProps.Traps).SelectMany(id => new[] { "/props/traps/" + id, "/props/traps/" + id + "_disarm" }));
    }

    [Fact]
    public void WhomDd2HasNoBodyForIsHeardAsDd1RecordedIt()
    {
        // Their body is DD2's and says nothing (DrawnFoes).
        var foes = Dd1FoeBodies.Load(Path.Combine(Plugin, "..", "..", "data", "foes.json")).All
            .Where(foe => foe.Value.Drawn || foe.Key is "swine_prince" or "necromancer" or "prophet" or "siren" or "hag" or "cultist_witch").ToList();
        Assert.NotEmpty(foes);
        // DD1 recorded no death for the Ancestor: he becomes another each time, and that is heard. The nothing about him makes no sound at all.
        bool Silent(string family, string sound) => family.StartsWith("ancestor_") && (sound == "vo_death" || family == "ancestor_nebula");
        AllHeard(foes.SelectMany(foe => foe.Value.Skills.Keys.Concat(new[] { "vo_hurt", "vo_death" }).Where(sound => !Silent(foe.Key, sound)).Select(sound => $"/char/enemy/{foe.Key}_{sound}")));
        AllHeard(new[] { "small_kill_self", "big_kill_self", "pod_pod_die" }.Select(change => "/char/enemy/ancestor_" + change));
        // The Shrieker's escape, the Ancestor's summons and heal, and the pod's death have no miss recording.
        AllHeard(foes.SelectMany(foe => foe.Value.Skills.Keys
            .Where(skill => skill is not ("escape" or "pod_die" or "summon_perfect" or "summon_mixed" or "summon_flawed" or "ancestor_aoe_heal"))
            .Select(skill => $"/char/enemy/{foe.Key}_{skill}_miss")));
    }

    [Fact]
    public void EveryCampSkillIsHeard() => AllHeard(CampingSkills.Load(Install).Skills.Keys.Select(id => "/camp/skill/" + id));

    [Fact]
    public void WhatThePackHoldsIsHeardWhenItIsUsed() => AllHeard(
        new[] { Supply.Torch, Supply.Bandage, Supply.Antivenom, Supply.Herbs, Supply.HolyWater, Supply.Laudanum }.Select(id => "/general/items/" + id));

    [Fact]
    public void TheHamletIsHeard()
    {
        AllHeard(Dd1Campaign.Load(Install).TownEvents.Events.Select(e => "/town/town_event_display_" + e.Tone));
        AllHeard(new[] { "bar", "gambling", "brothel" }.Select(r => "/town/tavern_" + r));
        AllHeard(new[] { "meditation", "prayer", "flagellation" }.Select(r => "/town/abbey_" + r));
        AllHeard(new[] { "treatment", "disease_treatment" }.Select(k => "/town/sanitarium_" + k));
    }
}
