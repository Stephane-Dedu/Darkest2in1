using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DarkestDungeon3.Core.Campaign.Town;

namespace DarkestDungeon3.Core.Dd2Data;

/// <summary>Menu-safe descriptions from the same CSV stats and localization templates DD2 uses.
/// Native ItemDescription remains preferred once its libraries exist. No game library is initialized here.</summary>
public sealed class TrinketDescriptions
{
    private readonly Dictionary<(string, string), List<string[]>> _blocks;
    private readonly Dictionary<string, string> _english;
    private readonly bool _heroContent;
    private TrinketDescriptions _ofHeroes;

    private TrinketDescriptions(Dictionary<(string, string), List<string[]>> blocks, Dictionary<string, string> english, bool heroContent)
    {
        _blocks = blocks;
        _english = english;
        _heroContent = heroContent;
    }

    /// <summary>What DD2's two outcomes of a full stress bar are called here, where DD1's stand in their place.</summary>
    private static readonly Dictionary<string, string> CampaignWords = new()
    {
        ["actor_stat_type_formatted_overstress_chance_modifier_resolute"] = "{0} Virtue Chance",
        ["actor_stat_type_formatted_overstress_chance_modifier_meltdown"] = "{0} Affliction Chance",
    };
    private static readonly HashSet<string> ValueStats = new()
    {
        "speed", "speed_tie_breaker", "speed_number_of_turns", "health_damage", "health_damage_range",
        "health_damage_dealt_mult_percent", "health_max", "stress_max", "dot_extra_duration_dealt",
        "dot_extra_duration_received", "dot_effect_value_dealt_change", "dot_effect_value_received_change",
        "affinity_relationship_tag_extra_duration", "token_limit", "kingdom_actor_travel_distance",
    };

    public static TrinketDescriptions Load(string streamingAssets, bool includeHeroes = false)
    {
        var data = new TrinketDescriptions(new(), new(), includeHeroes);
        string excel = Path.Combine(streamingAssets, "Excel");
        foreach (string file in new[] { "trinkets", "buff", "condition", "effect", "dots", "trinkets_actor_effect_trigger", "quirk" })
            foreach (var (id, type, _, lines) in Dd2Tables.BlockLines(Path.Combine(excel, file + "_data_export.Group.csv")))
                data._blocks[(type, id)] = lines;
        // Native shared Resolute/Meltdown conditions live with Infernal Flame construction data.
        foreach (var (id, type, _, lines) in Dd2Tables.BlockLines(Path.Combine(excel, "infernal_flame_construction_export.Group.csv")))
            if (type == "Condition" && !data._blocks.ContainsKey((type, id))) data._blocks[(type, id)] = lines;
        // Early Experiment references a shared inversion effect defined with boss blessings. Primary
        // effect tables remain authoritative; no boss buffs or actor libraries are imported here.
        foreach (var (id, type, _, lines) in Dd2Tables.BlockLines(Path.Combine(excel, "boss_blessing_data_export.Group.csv")))
            if (type == "Effect" && !data._blocks.ContainsKey((type, id))) data._blocks[(type, id)] = lines;
        if (includeHeroes)
            foreach (string file in HeroPathCatalog.Files(excel).Append(Path.Combine(excel, "token_data_export.Group.csv")))
                foreach (var (id, type, _, lines) in Dd2Tables.BlockLines(file))
                    data._blocks[(type, id)] = OpenStuns.Rewrite(type, id, lines);
        string sources = Path.Combine(streamingAssets, "Localization", "Sources");
        // Sources are DD2's English fallback. Runtime localization takes precedence in Text.
        foreach (string file in Directory.Exists(sources) ? Directory.GetFiles(sources, "*.txt") : Array.Empty<string>())
            foreach (string line in File.ReadLines(file))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                data._english[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Replace("\\n", "\n");
            }
        return data;
    }

    /// <summary>A rule of the mod's own in the words of DD2's files, told from here on like one of DD2's.</summary>
    public void Add(string type, string id, string text) => _blocks[(type, id)] = text.Replace("\r", "").Split('\n')
        .Select(line => line.Split(',').Where(cell => cell.Length > 0).ToArray()).Where(line => line.Length > 0).ToList();

    public void Add(IEnumerable<KeyValuePair<string, string>> words)
    {
        foreach (var word in words) _english[word.Key] = word.Value;
    }

    /// <summary>What DD2's files say of an entry, "" when they have none.</summary>
    public string Source(string type, string id) => _blocks.TryGetValue((type, id), out var lines) ? string.Concat(lines.Select(line => string.Join(",", line) + ",\n")) : "";

    public string Text(string key, Func<string, string> localize = null)
    {
        string text = RawText(key, localize);
        return text == null ? null : ExpandSprites(text, name => RawText(name, localize));
    }

    private string RawText(string key, Func<string, string> localize)
    {
        if (CampaignWords.TryGetValue(key, out string here)) return here;
        string live = localize?.Invoke(key);
        if (!string.IsNullOrWhiteSpace(live) && live != key) return live;
        return _english.TryGetValue(key, out var text) ? text : null;
    }

    /// <summary>Stat and authored override effects. Unsupported triggered effects are not fabricated.
    /// complete distinguishes a full cold-menu description from a partial one for the parity audit.</summary>
    public string Effects(string id, out bool complete, Func<string, string> localize = null)
    {
        complete = true;
        if (!_blocks.ContainsKey(("Item", id))) { complete = false; return null; }
        var lines = new List<string>();
        string external = Field("Item", id, "m_dataExternalBuffsId") ?? id;
        AddBuffs(Values("ActorDataExternalBuffs", external, "buffs"), lines, ref complete, localize);
        AddTriggered(id, lines, ref complete, localize);
        if (Values("Item", id, "m_effectIds").Count > 0) complete = false;
        string note = Text("item_description_" + id, localize);
        if (!string.IsNullOrEmpty(note)) lines.Add(Plain(note));
        return lines.Count == 0 ? null : string.Join("\n", lines.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    private void AddBuffs(IEnumerable<string> buffs, List<string> lines, ref bool complete, Func<string, string> localize)
    {
        foreach (string buff in buffs)
        {
            string authored = Text("buff_desc_" + buff + "_override", localize);
            if (!string.IsNullOrEmpty(authored)) { lines.Add(Plain(authored)); continue; }
            string condition = Field("Buff", buff, "m_ConditionId") ?? buff;
            bool conditional = _blocks.ContainsKey(("Condition", condition));
            var buffLines = new List<string>();
            if (!AddStats(buff, buffLines, localize)) complete = false;
            AddTriggered(buff, buffLines, ref complete, localize);
            if (buffLines.Count > 0)
            {
                string text = string.Join("\n", buffLines);
                if (conditional) text = WithCondition(condition, text, localize);
                if (text == null) complete = false;
                else lines.Add(text);
            }
            else if (!_heroContent || Field("Buff", buff, "m_IsVisible") != "False") complete = false;
        }
    }

    /// <summary>What a quirk or a disease does, as DD2's own box says it, less what has no use in this campaign (nobody here is fond
    /// of anybody, and nobody heals in a coach). Null where that is nothing. What DD2 hides from the player is no gap.</summary>
    public string Quirk(string id, out bool complete, Func<string, string> localize = null)
    {
        if (!_heroContent) return (_ofHeroes ??= new TrinketDescriptions(_blocks, _english, true)).Quirk(id, out complete, localize);
        complete = _blocks.ContainsKey(("Quirk", id));
        if (!complete) return null;
        var lines = new List<string>();
        if (Field("Quirk", id, "m_ShowDescriptionExplicit") == "True")
            AddBuffs(Values("ActorDataExternalBuffs", id, "buffs").Where(buff => !Idle(buff)), lines, ref complete, localize);
        if (Field("Quirk", id, "m_ShowDescriptionFlavor") == "True") lines.Add(Plain(Text(id + "_description", localize)));
        string all = string.Join("\n", lines.Where(s => !string.IsNullOrWhiteSpace(s)));
        return all.Length == 0 ? null : all;
    }

    private bool Idle(string buff)
    {
        if (_blocks.ContainsKey(("ActorDataEffects", Field("Buff", buff, "m_ActorDataEffectId") ?? buff))) return false;
        if (!_blocks.TryGetValue(("ActorDataStats", buff), out var rows)) return false;
        var stats = rows.Where(row => row[0] == "key_map").SelectMany(row => row.Skip(1))
            .Concat(rows.Where(row => row[0] == "sub_stat" && row.Length > 1).Select(row => row[1])).ToList();
        return stats.Count > 0 && stats.All(QuirkCompatibility.InactiveActorStats.Contains);
    }

    /// <summary>The tokens a quirk hands out, by its buffs' effects.</summary>
    public IEnumerable<string> QuirkTokens(string id) => Values("ActorDataExternalBuffs", id, "buffs")
        .SelectMany(buff => _blocks.TryGetValue(("ActorDataEffects", Field("Buff", buff, "m_ActorDataEffectId") ?? buff), out var rows)
            ? rows.SelectMany(row => row.Skip(1)) : Enumerable.Empty<string>())
        .Select(effect => Field("Effect", effect, "m_TokenAddId")).Where(token => token != null).Distinct();

    public string PathEffects(string id, out bool complete, Func<string, string> localize = null)
    {
        complete = true;
        string authored = Text("hero_path_" + id + "_tooltip_override", localize);
        if (!string.IsNullOrWhiteSpace(authored)) return Plain(authored);
        var lines = new List<string>();
        string external = Field("ActorDataPath", id, "m_ExternalBuffsId") ?? id;
        foreach (string buff in Values("DataExternalBuffs", external, "buffs"))
        {
            string description = Text("buff_desc_" + buff + "_override", localize);
            if (description != null) { lines.Add(Plain(description)); continue; }
            if (!AddStats(buff, lines, localize)) complete = false;
            AddTriggered(buff, lines, ref complete, localize);
        }
        AddTriggered(Field("ActorDataPath", id, "m_ActorDataEffectsId") ?? id, lines, ref complete, localize);
        return string.Join("\n", lines.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    /// <summary>What a skill does, for the Guild's levels while DD2's own libraries are closed. Null for a skill of the mod's own.</summary>
    public SkillFacts Facts(string skillId)
    {
        if (!_blocks.ContainsKey(("ActorDataSkill", skillId))) return null;
        bool Has(string effect, string key) => Field("Effect", effect, key) != null;
        var effects = new List<SkillFacts.Effect>();
        if (_blocks.TryGetValue(("ActorDataEffects", Field("ActorDataSkill", skillId, "m_ActorDataEffectsId") ?? skillId), out var lists))
            foreach (var list in lists)
                foreach (string id in list.Skip(1).Where(id => _blocks.ContainsKey(("Effect", id))))
                {
                    string token = Field("Effect", id, "m_TokenAddId");
                    var tags = Values("Token", token, "m_Tags");
                    effects.Add(new SkillFacts.Effect
                    {
                        OnTarget = SkillFacts.FallsOnTarget(list[0]),
                        Token = token, Count = (int)Number("Effect", id, "m_TokenAddAmount"), Limit = (int)Number("Token", token, "m_Limit"), Dot = Field("Dot", Field("Effect", id, "m_DotAddId"), "m_Type"),
                        Good = tags.Contains("positive"),
                        Resist = SkillFacts.ResistOf(tags, Values("Effect", id, "buffs").SelectMany(buff => Values("Buff", buff, "m_Tags"))),
                        Moves = Has(id, "m_Move") || Has(id, "m_Shuffle"),
                        Heals = Has(id, "m_HealthHealPercent") || Has(id, "m_HealthHealAmount"), Calms = Has(id, "m_StressHeal"),
                    });
                }
        // Some strike by what the target suffers from and have no damage of their own; most of them take nothing from the hero's.
        bool damages = Field("ActorDataSkill", skillId, "m_IgnoreDamageMultipliers") != "True" && (Number("ActorDataSkill", skillId, "m_AdditionalDamageValueMultiplier") > 0
            || _blocks.TryGetValue(("ActorDataStats", Field("ActorDataSkill", skillId, "m_ActorDataStatsId") ?? skillId), out var stats)
            && stats.Any(line => line[0] == "key_map" && line.Contains("health_damage")));
        var facts = SkillFacts.Read(damages, Field("ActorDataSkill", skillId, "m_IsFriendly") == "True", effects);
        facts.Might = Might(Field("ActorDataSkill", skillId, "m_ActorDataStatsId") ?? skillId);
        return facts;
    }

    private float Might(string statsId)
    {
        if (!_blocks.TryGetValue(("ActorDataStats", statsId), out var rows)) return 0f;
        string[] keys = Array.Empty<string>();
        float least = 0f, range = 0f;
        foreach (var row in rows)
        {
            if (row[0] == "key_map") keys = row.Skip(1).ToArray();
            else if (row[0] == "add_stats")
                for (int i = 0; i < keys.Length && i + 1 < row.Count(); i++)
                    if (float.TryParse(row[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                    {
                        if (keys[i] == "health_damage") least = value;
                        else if (keys[i] == "health_damage_range") range = value;
                    }
        }
        return least + range / 2f;
    }

    /// <summary>Cold-menu skill preview. Uses native stats, targeting and the shared effect formatter.</summary>
    public string SkillEffects(string id, out bool complete, Func<string, string> localize = null)
    {
        complete = _blocks.ContainsKey(("ActorDataSkill", id));
        if (!complete) return null;
        var lines = new List<string>();
        string Ranks(string key) => string.Join(", ", Values("ActorDataSkill", id, key));
        string launch = Ranks("launch_ranks"), target = Ranks("target_ranks");
        lines.Add("From ranks " + (launch.Length > 0 ? launch : "any"));
        bool friendly = Field("ActorDataSkill", id, "m_IsFriendly") == "True";
        if (target.Length > 0) lines.Add((friendly ? "Ally ranks " : "Enemy ranks ") + target +
            (Field("ActorDataSkill", id, "m_IsMultiHit") == "True" ? " (all)" : ""));
        else if (Field("ActorDataSkill", id, "m_IsFriendlySelfTargetValid") == "True") lines.Add("Self");
        var stats = new Dictionary<string, float>();
        string statsId = Field("ActorDataSkill", id, "m_ActorDataStatsId") ?? id;
        if (_blocks.TryGetValue(("ActorDataStats", statsId), out var statRows))
        {
            string[] keys = Array.Empty<string>();
            foreach (var row in statRows)
                if (row[0] == "key_map") keys = row.Skip(1).ToArray();
                else if (row[0] == "add_stats")
                    for (int i = 0; i < keys.Length && i + 1 < row.Length; i++)
                        if (float.TryParse(row[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) stats[keys[i]] = value;
        }
        if (stats.TryGetValue("health_damage", out float damage) && damage > 0)
        {
            stats.TryGetValue("health_damage_range", out float range);
            lines.Add($"Damage {(int)damage}–{(int)(damage + range)}");
        }
        if (stats.TryGetValue("crit_chance", out float crit) && crit > 0) lines.Add("Crit " + (crit * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%");
        string cooldown = Field("ActorDataSkill", id, "m_Cooldown"), limit = Field("ActorDataSkill", id, "m_Limit");
        if (cooldown != null && cooldown != "0") lines.Add("Cooldown " + cooldown);
        if (limit != null && limit != "0") lines.Add("Uses " + limit);
        AddTriggered(Field("ActorDataSkill", id, "m_ActorDataEffectsId") ?? id, lines, ref complete, localize);
        foreach (string group in new[] { "performer_buffs", "target_buffs" })
            foreach (string buff in Values("ActorDataSkill", id, group))
            {
                var buffLines = new List<string>();
                string authored = Text("buff_desc_" + buff + "_override", localize);
                if (authored != null) buffLines.Add(Plain(authored));
                else
                {
                    if (!AddStats(buff, buffLines, localize)) complete = false;
                    AddTriggered(buff, buffLines, ref complete, localize);
                    string condition = Field("Buff", buff, "m_ConditionId") ?? buff;
                    if (_blocks.ContainsKey(("Condition", condition)))
                    {
                        string conditional = WithCondition(condition, string.Join("\n", buffLines), localize);
                        buffLines.Clear();
                        if (conditional != null) buffLines.Add(conditional); else complete = false;
                    }
                }
                lines.AddRange(buffLines.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => (group == "performer_buffs" ? "Self: " : "Target: ") + s));
            }
        if (!complete) lines.Add("Additional conditional effects apply in combat.");
        return string.Join("\n", lines.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    private void AddTriggered(string id, List<string> lines, ref bool complete, Func<string, string> localize, int depth = 0)
    {
        if (!_blocks.TryGetValue(("ActorDataEffects", id), out var groups)) return;
        foreach (var group in groups)
        {
            if (group[0] == "actor_effect_triggers")
            {
                foreach (string trigger in group.Skip(1)) AddActorTrigger(trigger, lines, ref complete, localize, depth);
                continue;
            }
            const string limitedSuffix = "_apply_limit_effects";
            bool limited = group[0].EndsWith(limitedSuffix, StringComparison.Ordinal);
            // This is metadata for its paired effect group, not a separate event.
            if (group[0].EndsWith("_apply_limit", StringComparison.Ordinal) && groups.Any(row => row[0] == group[0] + "_effects")) continue;
            if (!group[0].EndsWith("_effects", StringComparison.Ordinal)) { complete = false; continue; }
            string eventId = group[0].Substring(0, group[0].Length - (limited ? limitedSuffix.Length : "_effects".Length));
            bool friendly = FriendlyEffectEvents.Contains(eventId);
            string eventText = Text("effect_tooltip_skill_effect_" + eventId, localize);
            string title = Plain(eventText);
            // Native overstress deliberately leaves the heading blank; its explicit condition names the event.
            if (eventId == "on_overstress" && eventText != null && string.IsNullOrWhiteSpace(eventText)
                && group.Skip(1).Any() && group.Skip(1).All(effect =>
                {
                    var conditions = Values("Effect", effect, "all_conditions");
                    return conditions.Count == 1 && Values("Effect", effect, "any_conditions").Count == 0
                        && Field("Condition", conditions[0], "m_ConditionType") == "overstress";
                })) title = "";
            if (title == null) { complete = false; continue; }
            if (limited && Field("ActorDataEffects", id, eventId + "_apply_limit") != "1") { complete = false; continue; }
            AddEffectGroup(title, friendly, group.Skip(1), limited, lines, ref complete, localize, depth);
        }
    }

    private static readonly HashSet<string> ActorTriggerFields = new()
    {
        "m_ActorEffectType", "m_ActorEffectTriggerSourceType", "m_ActorEffectTriggerTargetType",
        "m_IncludeSourceActor", "m_ActorCount", "m_ApplyLimit", "effects",
        "m_NeighborBackCount", "m_NeighborFrontCount",
    };

    private void AddActorTrigger(string id, List<string> lines, ref bool complete, Func<string, string> localize, int depth)
    {
        if (!_blocks.TryGetValue(("ActorEffectTrigger", id), out var rows) || rows.Any(row => !ActorTriggerFields.Contains(row[0])))
        { complete = false; return; }
        string eventId = Field("ActorEffectTrigger", id, "m_ActorEffectType")?.ToLowerInvariant();
        string source = Field("ActorEffectTrigger", id, "m_ActorEffectTriggerSourceType");
        string target = Field("ActorEffectTrigger", id, "m_ActorEffectTriggerTargetType");
        string count = Field("ActorEffectTrigger", id, "m_ActorCount");
        var effects = Values("ActorEffectTrigger", id, "effects");
        bool selfResist = eventId == "on_resist" && source == "target" && target == "target"
            && count == "1" && Field("ActorEffectTrigger", id, "m_IncludeSourceActor") == "True";
        if (eventId == null || (source != "target" && source != "performer")
            || (target != "friendly_team" && target != "enemy_team" && target != "neighbor" && !selfResist)
            || !int.TryParse(count, out int actorCount) || actorCount < 1 || actorCount > 4 || effects.Count == 0
            || !bool.TryParse(Field("ActorEffectTrigger", id, "m_IncludeSourceActor") ?? "False", out _)
            || !int.TryParse(Field("ActorEffectTrigger", id, "m_ApplyLimit") ?? "0", out int limit) || limit > 1)
        { complete = false; return; }
        if (!int.TryParse(Field("ActorEffectTrigger", id, "m_NeighborBackCount") ?? "0", out int back)
            || !int.TryParse(Field("ActorEffectTrigger", id, "m_NeighborFrontCount") ?? "0", out int front)
            || back < 0 || front < 0 || back > 3 || front > 3
            || (target == "neighbor" ? back + front == 0 : back + front != 0))
        { complete = false; return; }
        string titleKey = "effect_tooltip_skill_effect_" + eventId + "_" + target + "_" + count;
        string title = Plain(Text(titleKey + "_" + effects[0], localize) ?? Text(titleKey, localize));
        if (title == null)
        {
            string eventTitle = Plain(Text("effect_tooltip_skill_effect_" + eventId, localize));
            string direction = target == "neighbor" ? (back > 0 && front > 0 ? "adjacent_" : back > 0 ? "back_" : "front_") : "";
            string targetTitle = Plain(Text("actor_trigger_target_type_" + target + "_" + direction + count, localize));
            if (eventTitle != null && (targetTitle != null || selfResist)) title = selfResist ? eventTitle : eventTitle + " " + targetTitle;
        }
        if (title == null) { complete = false; return; }
        AddEffectGroup(title, FriendlyEffectEvents.Contains(eventId), effects, limit > 0, lines, ref complete, localize, depth);
    }

    private void AddEffectGroup(string title, bool friendly, IEnumerable<string> effects, bool limited,
        List<string> lines, ref bool complete, Func<string, string> localize, int depth)
    {
        // Native skill descriptions deliberately omit invisible bookkeeping effects (consume Combo,
        // mode cleanup, counters). Their absence is not a missing player-facing condition.
        if (_heroContent)
        {
            effects = effects.Where(id => Field("Effect", id, "m_IsVisible") != "False").ToList();
            if (!effects.Any()) return;
        }
        if (limited)
        {
            string separator = Plain(Text("spaced_or_label", localize));
            var choices = effects.Select(effect => SimpleEffect(effect, localize, friendly, depth)).ToList();
            // Native limit one is a choice. Withhold the whole group if any possible outcome is unknown.
            if (separator == null || choices.Count == 0 || choices.Any(choice => choice == null)) complete = false;
            else lines.Add((title.Length == 0 ? "" : title + " ") + string.Join(" " + separator + " ", choices));
            return;
        }
        foreach (string effect in effects)
        {
            string description = SimpleEffect(effect, localize, friendly, depth);
            if (description == null) complete = false;
            else lines.Add((title.Length == 0 ? "" : title + " ") + description.TrimStart());
        }
    }

    // ActorDataEffectDescription's friendly context when describing equipment without an active skill/actor.
    private static readonly HashSet<string> FriendlyEffectEvents = new()
    {
        "target_team_member_random", "performer", "performer_after_target", "round_start", "combat_start",
        "turn_start", "turn_end", "round_end", "combat_end",
    };

    private static readonly HashSet<string> SimpleEffectFields = new()
    {
        "m_Chance", "m_ChancePerRoundSuffix", "m_ShowValue", "m_IsVisible", "m_ConditionId", "all_conditions", "any_conditions",
        "m_TokenAddId", "m_TokenAddAmount", "m_TokenAddAmountRange", "m_StressDamage", "m_StressHeal",
        "m_HealthDamageAmount", "m_HealthHealAmount", "m_HealthHealPercent",
        "m_DotAddId", "m_DotAddAmount", "m_DotAddAmountRange",
        "m_Priority", "m_IgnoreResist", "m_IsCombo", "m_TokenAddTag", "m_TokenRemoveId", "m_TokenRemoveTag",
        "m_TokenRemoveAmount", "m_TokenRemoveAmountRange", "m_TokenRemoveRandom",
        "buffs",
        "m_AddTurn", "m_AddTurnRange",
        "m_Move", "m_MoveRange", "m_Shuffle",
        "m_TokenConvertFromTokenIds", "m_TokenConvertToId", "m_TokenConvertAmount", "m_TokenConvertAmountRange",
        "m_CritChance", "m_CritMultiplier",
        "m_TokenStealTags", "m_TokenStealAmount", "m_TokenStealAmountRange",
        "m_DotStealTags", "m_DotStealAmount", "m_DotStealAmountRange",
        "m_TokenCopyTags", "m_TokenCopyAmount", "m_TokenCopyAmountRange",
        "m_QuirkRemoveTag", "m_QuirkRemoveAmount", "m_QuirkRemoveAmountRange",
        "m_QuirkAddTag", "m_QuirkAddAmount", "m_QuirkAddAmountRange",
        "torch",
        "m_LootIds",
        "m_HideHealPreview", "m_IsLockedTeamPosition",
    };

    private string SimpleEffect(string id, Func<string, string> localize, bool friendly, int depth)
    {
        if (!_blocks.TryGetValue(("Effect", id), out var rows) || Field("Effect", id, "m_IsVisible") == "False") return null;
        float chance = 1;
        string rawChance = Field("Effect", id, "m_Chance");
        if (rawChance != null && (!float.TryParse(rawChance, NumberStyles.Float, CultureInfo.InvariantCulture, out chance)
            || float.IsNaN(chance) || float.IsInfinity(chance) || chance <= 0 || chance > 1)) return null;
        // Native authored bodies already include their chances; actor conditions still wrap them afterward.
        string authored = Text("effect_skill_" + id + "_override", localize);
        if (authored != null)
        {
            string body = Format(authored);
            return string.IsNullOrWhiteSpace(body) ? null : WithEffectConditions(id, body, localize);
        }
        // An unhandled field may change a target, quantity, duration or chance. Withhold the whole effect.
        if (rows.Any(row => !SimpleEffectFields.Contains(row[0]))) return null;
        // DD2's formatter includes these effects; resistance bypass changes application rather than its text.
        string ignoreResist = Field("Effect", id, "m_IgnoreResist");
        if (ignoreResist != null && !bool.TryParse(ignoreResist, out _)) return null;
        // Native Combo marks an applied result for pop text/haptics; it adds no tooltip requirement.
        string combo = Field("Effect", id, "m_IsCombo");
        if (combo != null && !bool.TryParse(combo, out _)) return null;
        if (Field("Effect", id, "m_CritChance") != null || Field("Effect", id, "m_CritMultiplier") != null)
        {
            // Native applies these to health effects but describes their base amount normally.
            if (Field("Effect", id, "m_HealthHealAmount") == null && Field("Effect", id, "m_HealthHealPercent") == null
                && Field("Effect", id, "m_HealthDamageAmount") == null) return null;
            if (!float.TryParse(Field("Effect", id, "m_CritChance") ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out float crit)
                || float.IsNaN(crit) || float.IsInfinity(crit) || crit < 0 || crit > 1
                || !float.TryParse(Field("Effect", id, "m_CritMultiplier") ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out float multiplier)
                || float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 0 || (crit > 0 && multiplier == 0)) return null;
        }
        var parts = new List<string>();
        var lootIds = Values("Effect", id, "m_LootIds");
        if (lootIds.Count > 0)
        {
            // Native labels describe the named table, including its quantity. Do not infer rolls.
            // Native omits the chance suffix for loot; fractional cases need separate semantics.
            if (chance != 1) return null;
            foreach (string lootId in lootIds)
            {
                string reward = Plain(Format(Text("effect_tooltip_loot_id_" + lootId, localize)));
                if (string.IsNullOrWhiteSpace(reward)) return null;
                parts.Add(reward);
            }
        }
        if (rows.Any(row => row[0].StartsWith("m_QuirkAdd", StringComparison.Ordinal)))
        {
            // Preserve the Cap's native random disease risk without guessing other quirk selectors.
            if (Field("Effect", id, "m_QuirkAddTag") != "disease"
                || Field("Effect", id, "m_QuirkAddAmount") != "1"
                || (Field("Effect", id, "m_QuirkAddAmountRange") ?? "0") != "0") return null;
            string disease = Plain(Text("quirk+disease", localize));
            string quantity = disease == null ? null : Format(Text("token_amount_format_singular", localize), disease, 1);
            string addition = quantity == null || !quantity.Contains(disease) ? null
                : Format(Text("effect_tooltip_add_quirk", localize), quantity);
            if (addition == null || !addition.Contains(disease)) return null;
            parts.Add(addition);
        }
        if (rows.Any(row => row[0].StartsWith("m_QuirkRemove", StringComparison.Ordinal)))
        {
            // Native Pods removes one randomly selected unlocked disease. Other selection/count shapes
            // need their own descriptions; never imply that a generic removal also cures those cases.
            if (Field("Effect", id, "m_QuirkRemoveTag") != "disease"
                || Field("Effect", id, "m_QuirkRemoveAmount") != "1"
                || (Field("Effect", id, "m_QuirkRemoveAmountRange") ?? "0") != "0") return null;
            string disease = Plain(Text("quirk+disease", localize));
            string quantity = disease == null ? null : Format(Text("token_amount_format_singular", localize), disease, 1);
            string removal = quantity == null || !quantity.Contains(disease) ? null
                : Format(Text("effect_tooltip_remove_quirk", localize), quantity);
            if (removal == null || !removal.Contains(disease)) return null;
            parts.Add(removal);
        }
        var copyTags = Values("Effect", id, "m_TokenCopyTags");
        if (copyTags.Count > 0)
        {
            if (!int.TryParse(Field("Effect", id, "m_TokenCopyAmount"), out int copyAmount) || copyAmount <= 0
                || (Field("Effect", id, "m_TokenCopyAmountRange") ?? "0") != "0") return null;
            string copyKey = copyAmount >= 99 ? "effect_tooltip_token_copy_all_tag"
                : "effect_tooltip_token_copy_tag" + (copyAmount > 1 ? "+plural" : "");
            foreach (string tag in copyTags)
            {
                string label = Plain(Text("token_tag_" + tag, localize));
                if (label == null) return null;
                string copy = copyAmount > 1 && copyAmount < 99 ? Format(Text(copyKey, localize), copyAmount, label)
                    : Format(Text(copyKey, localize), label);
                if (copy == null) return null;
                parts.Add(copy);
            }
        }
        else if (rows.Any(row => row[0].StartsWith("m_TokenCopy", StringComparison.Ordinal))) return null;
        foreach (string family in new[] { "Token", "Dot" })
        {
            var tags = Values("Effect", id, "m_" + family + "StealTags");
            if (tags.Count == 0)
            {
                if (rows.Any(row => row[0].StartsWith("m_" + family + "Steal", StringComparison.Ordinal))) return null;
                continue;
            }
            if (!int.TryParse(Field("Effect", id, "m_" + family + "StealAmount"), out int amount) || amount <= 0
                || (Field("Effect", id, "m_" + family + "StealAmountRange") ?? "0") != "0") return null;
            bool token = family == "Token";
            string key = token ? amount >= 99 ? "effect_tooltip_token_steal_all_tag"
                : "effect_tooltip_token_steal_tag" + (amount > 1 ? "+plural" : "") : "effect_tooltip_dot_steal_tag";
            foreach (string tag in tags)
            {
                string label = Plain(Text((token ? "token_tag_" : "dot_") + tag, localize));
                if (label == null) return null;
                string transfer = token && amount > 1 && amount < 99 ? Format(Text(key, localize), amount, label)
                    : Format(Text(key, localize), label);
                if (transfer == null) return null;
                parts.Add(transfer);
            }
        }
        if (rows.Any(row => row[0].StartsWith("m_TokenConvert", StringComparison.Ordinal)))
        {
            var fromTokens = Values("Effect", id, "m_TokenConvertFromTokenIds");
            string toToken = Field("Effect", id, "m_TokenConvertToId");
            if (fromTokens.Count == 0 || toToken == null
                || !int.TryParse(Field("Effect", id, "m_TokenConvertAmount"), out int amount) || amount <= 0
                || (Field("Effect", id, "m_TokenConvertAmountRange") ?? "0") != "0") return null;
            string toText = TokenAmount(toToken, amount, 0, localize);
            if (toText == null) return null;
            foreach (string token in fromTokens)
            {
                string fromText = TokenAmount(token, amount, 0, localize);
                string conversion = fromText == null ? null : Format(Text("effect_tooltip_token_convert_amount", localize), fromText, toText);
                if (conversion == null) return null;
                parts.Add(conversion);
            }
        }
        string move = Field("Effect", id, "m_Move");
        if (move != null)
        {
            if (!int.TryParse(move, out int distance) || distance == 0 || distance == int.MinValue
                || (Field("Effect", id, "m_MoveRange") ?? "0") != "0") return null;
            string direction = distance < 0 ? "forward" : "backward";
            string movement = Format(Text("effect_tooltip_" + (friendly ? "move_" : "target_") + direction, localize), Math.Abs(distance));
            if (movement == null) return null;
            parts.Add(movement);
        }
        string shuffle = Field("Effect", id, "m_Shuffle");
        if (shuffle != null)
        {
            if (!bool.TryParse(shuffle, out bool shuffled)) return null;
            if (shuffled)
            {
                string shuffledText = Plain(Text("effect_tooltip_shuffle", localize));
                if (shuffledText == null) return null;
                parts.Add(shuffledText);
            }
        }
        if (Field("Effect", id, "m_AddTurn") != null)
        {
            if (Field("Effect", id, "m_AddTurn") != "1" || (Field("Effect", id, "m_AddTurnRange") ?? "0") != "0") return null;
            string extraAction = Format(Text("effect_tooltip_add_turn", localize), 1);
            if (extraAction == null) return null;
            parts.Add(extraAction);
        }
        foreach (string buff in Values("Effect", id, "buffs"))
        {
            string buffText = BuffEffect(buff, localize, depth);
            if (buffText == null) return null;
            parts.Add(buffText);
        }
        string dot = Field("Effect", id, "m_DotAddId");
        if (dot != null)
        {
            // Multiple/random applications need their own native quantity semantics.
            if (Number("Effect", id, "m_DotAddAmount") != 1 || Number("Effect", id, "m_DotAddAmountRange") != 0) return null;
            string dotText = DotEffect(dot, localize);
            if (dotText == null) return null;
            parts.Add(dotText);
        }
        foreach (string operation in new[] { "Add", "Remove" })
        {
            string token = Field("Effect", id, "m_Token" + operation + "Id");
            string tag = Field("Effect", id, "m_Token" + operation + "Tag");
            if (token == null && tag == null) continue;
            if (!int.TryParse(Field("Effect", id, "m_Token" + operation + "Amount"), out int amount) || amount <= 0) return null;
            string rawRange = Field("Effect", id, "m_Token" + operation + "AmountRange");
            int range = 0;
            if (rawRange != null && (!int.TryParse(rawRange, out range) || range < 0 || amount > int.MaxValue - range)) return null;
            string op = operation.ToLowerInvariant();
            if (token != null)
            {
                // Native hides named-token quantities unless ShowValue is explicitly true.
                string value = TokenAmount(token, Field("Effect", id, "m_ShowValue") == "True" ? amount : 1,
                    Field("Effect", id, "m_ShowValue") == "True" ? range : 0, localize);
                string tokenText = value == null ? null : Format(Text("effect_tooltip_token_" + op + "_amount", localize), value);
                if (tokenText == null) return null;
                parts.Add(tokenText);
            }
            if (tag != null)
            {
                // Category quantities use different native templates; ranges remain withheld until supported.
                if (range != 0) return null;
                string tagKey = (operation == "Add" ? "token_add_tag_" : "token_tag_") + tag;
                if (operation == "Remove" && amount > 1) tagKey += "+plural";
                string label = Plain(Text(tagKey, localize));
                if (label == null) return null;
                string categoryText = operation == "Remove" && amount >= 99
                    ? Format(Text("effect_tooltip_token_remove_all_tag", localize), label)
                    : Format(Text("effect_tooltip_token_" + op + "_tag" + (amount > 1 ? "+plural" : ""), localize), amount, label);
                if (categoryText == null) return null;
                parts.Add(categoryText);
            }
        }
        foreach (var stat in new[] { ("m_StressDamage", "stress_damage"), ("m_StressHeal", "stress_heal"),
            ("m_HealthDamageAmount", "health_damage_amount"), ("m_HealthHealAmount", "health_heal_amount"), ("m_HealthHealPercent", "health_heal_percent") })
        {
            float value = Number("Effect", id, stat.Item1);
            if (value == 0) continue;
            string statText = Plain(Format(Text("effect_tooltip_" + stat.Item2, localize),
                (value * (stat.Item1.EndsWith("Percent", StringComparison.Ordinal) ? 100 : 1)).ToString("0.##", CultureInfo.InvariantCulture)));
            if (statText == null) return null;
            parts.Add(statText);
        }
        string torch = Field("Effect", id, "torch");
        if (torch != null)
        {
            if (!float.TryParse(torch, NumberStyles.Float, CultureInfo.InvariantCulture, out float delta)
                || float.IsNaN(delta) || float.IsInfinity(delta) || delta == 0) return null;
            string amount = (delta > 0 ? "+" : "") + delta.ToString(CultureInfo.InvariantCulture);
            string change = Format(Text("effect_tooltip_torch_change", localize), amount);
            if (change == null || !change.Contains(amount)) return null;
            parts.Add(change);
        }
        if (parts.Count == 0) return null;
        if (chance < 1)
        {
            string suffix = Format(Text(Field("Effect", id, "m_ChancePerRoundSuffix") == "True" ? "effect_tooltip_chance_per_round" : "effect_tooltip_pct", localize),
                (chance * 100).ToString("0.##", CultureInfo.InvariantCulture));
            if (suffix == null) return null;
            parts.Add(Plain(suffix));
        }
        string description = string.Join(" ", parts);
        return WithEffectConditions(id, description, localize);
    }

    private string WithEffectConditions(string id, string description, Func<string, string> localize)
    {
        var conditions = Values("Effect", id, "all_conditions");
        var any = Values("Effect", id, "any_conditions");
        if (any.Count > 1) return null;
        conditions.AddRange(any);
        string implicitCondition = Field("Effect", id, "m_ConditionId") ?? id;
        if (_blocks.ContainsKey(("Condition", implicitCondition))) conditions.Add(implicitCondition);
        else if (Field("Effect", id, "m_ConditionId") != null) return null;
        foreach (string condition in conditions.Distinct())
        {
            description = WithCondition(condition, description, localize);
            if (description == null) return null;
        }
        return description;
    }

    private string TokenAmount(string token, int amount, int range, Func<string, string> localize)
    {
        string label = Plain(Text("token_name_" + token, localize) ?? Text("token_" + token, localize));
        if (label == null) return null;
        string suffix = range != 0 ? "range" : amount == 1 || amount >= 99 ? "singular" : "plural";
        return Format(Text("token_amount_format_" + suffix, localize), label, amount, amount + range);
    }

    private static readonly HashSet<string> BuffEffectFields = new()
    {
        "m_DurationType", "m_DurationAmount", "m_Tags", "m_ConditionId", "m_IsVisible",
    };

    private string BuffEffect(string id, Func<string, string> localize, int depth)
    {
        if (depth >= 4) return null;
        string authored = Text("buff_desc_" + id + "_override", localize);
        if (!string.IsNullOrEmpty(authored)) return Plain(authored);
        if (!_blocks.TryGetValue(("Buff", id), out var rows) || rows.Any(row => !BuffEffectFields.Contains(row[0]))
            || Field("Buff", id, "m_IsVisible") == "False"
            || _blocks.ContainsKey(("RunDataStats", id))) return null;
        var stats = new List<string>();
        bool complete = AddStats(id, stats, localize);
        AddTriggered(id, stats, ref complete, localize, depth + 1);
        if (!complete || stats.Count == 0) return null;
        string text = string.Join("\n", stats);
        string condition = Field("Buff", id, "m_ConditionId") ?? id;
        if (_blocks.ContainsKey(("Condition", condition))) text = WithCondition(condition, text, localize);
        else if (Field("Buff", id, "m_ConditionId") != null) return null;
        if (text == null || !int.TryParse(Field("Buff", id, "m_DurationAmount"), out int duration) || duration < 1) return null;
        string durationType = Field("Buff", id, "m_DurationType");
        string key;
        switch (durationType)
        {
            case "combat_end":
                if (duration == 1)
                {
                    string suffix = Format(Text("buff_combat_end_single_duration_label", localize));
                    return suffix == null ? null : Format(Text("effect_tooltip_buff", localize), text + suffix);
                }
                key = "duration_display_type_battle"; break;
            case "inn_start":
                string innSuffix = Format(Text(duration == 1 ? "inn_next_biome_append_label" : "inn_next_biome_append_plural_label", localize), duration);
                return innSuffix == null ? null : Format(Text("effect_tooltip_buff", localize), text + innSuffix);
            case "performer_turn_start": case "performer_turn_end": case "every_turn_start": case "every_turn_end": case "round_start":
                key = "duration_display_type_turn"; break;
            case "round_end": key = "duration_display_type_round"; break;
            default: return null;
        }
        if (duration < 99)
        {
            string durationText = Format(Text(key + (duration == 1 ? "" : "+plural"), localize), duration);
            if (durationText == null) return null;
            text = Format(Text("skill_effect_duration_label", localize), text, durationText);
        }
        return text == null ? null : Format(Text("effect_tooltip_buff", localize), text);
    }

    private bool AddStats(string id, List<string> lines, Func<string, string> localize)
    {
        if (!_blocks.TryGetValue(("ActorDataStats", id), out var stats)) return true;
        bool supported = true;
        string[] keys = Array.Empty<string>();
        foreach (var row in stats)
        {
            if (row[0] == "key_map") keys = row.Skip(1).ToArray();
            else if (row[0] == "add_stats" || row[0] == "multiply_stats")
                for (int i = 0; i < keys.Length && i + 1 < row.Length; i++)
                    supported &= AddStat(lines, keys[i], null, row[i + 1], row[0] == "multiply_stats", localize);
            else if ((row[0] == "sub_stat" || row[0] == "multiply_sub_stat") && row.Length >= 4)
                supported &= AddStat(lines, row[1], row[2], row[3], row[0] == "multiply_sub_stat", localize);
            else supported = false;
        }
        return supported;
    }

    private static readonly HashSet<string> DotFields = new()
    {
        "m_Type", "m_Tags", "m_DurationAmount", "m_DurationType", "effects", "m_IgnoreBlockDotApply",
        "m_IgnoreFriendlyDealtModifications", "m_IgnoreFriendlyReceivedModifications",
        "m_IgnoreEnemyDealtModifications", "m_IgnoreEnemyReceivedModifications",
    };
    private static readonly string[] DotMagnitudeFields = { "m_HealthDamageAmount", "m_HealthHealAmount", "m_StressDamage", "m_StressHeal" };
    private static readonly HashSet<string> DotChildFields = new(DotMagnitudeFields.Concat(new[]
    {
        // Native definition descriptions show base magnitude, before critical/modifier rolls.
        "m_Chance", "m_CritChance", "m_CritMultiplier", "m_ShowValue", "m_IsVisible",
    }));

    private string DotEffect(string id, Func<string, string> localize)
    {
        if (!_blocks.TryGetValue(("Dot", id), out var rows) || rows.Any(row => !DotFields.Contains(row[0]))) return null;
        var children = Values("Dot", id, "effects");
        if (children.Count == 0) return null;
        float magnitude = 0;
        foreach (string child in children)
        {
            if (!_blocks.TryGetValue(("Effect", child), out var effects) || effects.Any(row => !DotChildFields.Contains(row[0]))) return null;
            foreach (string field in DotMagnitudeFields)
            {
                string raw = Field("Effect", child, field);
                if (raw == null) continue;
                // All supported installed DOT magnitudes are nonnegative integers. Keep others withheld.
                if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    || float.IsNaN(value) || float.IsInfinity(value) || value < 0 || value != Math.Truncate(value)) return null;
                magnitude += value;
            }
        }
        if (magnitude <= 0 || magnitude > int.MaxValue) return null;
        string durationType = Field("Dot", id, "m_DurationType");
        string durationKey;
        switch (durationType)
        {
            case "performer_turn_start": case "performer_turn_end": case "every_turn_start": case "every_turn_end": case "round_start":
                durationKey = "duration_display_type_turn"; break;
            case "round_end": durationKey = "duration_display_type_round"; break;
            default: return null;
        }
        if (!int.TryParse(Field("Dot", id, "m_DurationAmount"), out int duration) || duration < 1 || duration >= 99) return null;
        string durationText = Format(Text(durationKey + (duration == 1 ? "" : "+plural"), localize), duration);
        string amountText = Format(Text("dot_" + Field("Dot", id, "m_Type") + "_amount", localize), (int)magnitude);
        if (durationText == null || amountText == null) return null;
        return Format(Text("effect_tooltip_dot_add_amount", localize), amountText + " (" + durationText + ")");
    }

    private float Number(string type, string id, string field) => float.TryParse(Field(type, id, field), NumberStyles.Float,
        CultureInfo.InvariantCulture, out float value) ? value : 0;

    private string WithCondition(string id, string effect, Func<string, string> localize)
    {
        // Invisible or unsupported conditions must never appear as unconditional bonuses. That it is for one round only, DD2
        // leaves out of its own box; here it is told.
        if (Field("Condition", id, "m_IsVisible") == "False" && Field("Condition", id, "m_ConditionType") != "round") return null;
        string authored = Text("effect_condition_" + id + "_override", localize);
        if (!string.IsNullOrEmpty(authored))
        {
            string overridden = Format(authored, effect);
            return overridden != null && overridden.Contains(effect) ? Plain(overridden) : null;
        }
        string type = Field("Condition", id, "m_ConditionType");
        string key = "effect_tooltip_condition_" + type;
        if (Field("Condition", id, "m_IsInverse") == "True") key += "_inverse";
        string value = Field("Condition", id, "m_ConditionString");
        string numberType = Field("Condition", id, "m_ConditionNumberType");
        string actor = Field("Condition", id, "m_ConditionActorType");
        object[] args;
        switch (type)
        {
            case "overstress":
                if (!_blocks.TryGetValue(("Condition", id), out var overstressRows)
                    || overstressRows.Any(row => !TagConditionFields.Contains(row[0]))
                    || (value != "resolute" && value != "meltdown") || actor != "NONE" || numberType != "BOOL"
                    || Field("Condition", id, "m_ConditionNumber") != "1"
                    || (Field("Condition", id, "m_IsInverse") ?? "False") != "False"
                    || (Field("Condition", id, "m_SourceConditionActorType") ?? "NONE") != "NONE"
                    || (Field("Condition", id, "m_ActorIsNotSource") ?? "False") != "False") return null;
                string overstressName = Plain(Text("overstress_condition_" + value, localize));
                if (overstressName == null) return null;
                args = new object[] { overstressName + " ", effect };
                break;
            case "quirk_tag_amount":
                // Native disease presence is a tagged-quirk count. Keep target explicit because the
                // generic native template omits actor/count details; other shapes remain withheld.
                if (!_blocks.TryGetValue(("Condition", id), out var quirkRows)
                    || quirkRows.Any(row => !TagConditionFields.Contains(row[0]))
                    || value != "disease" || (actor != "PERFORMER" && actor != "TARGET") || numberType != "GREATER_THAN_OR_EQUAL"
                    || !float.TryParse(Field("Condition", id, "m_ConditionNumber"), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out float quirkAmount) || quirkAmount != 1
                    || (Field("Condition", id, "m_IsInverse") ?? "False") != "False"
                    || (Field("Condition", id, "m_SourceConditionActorType") ?? "NONE") != "NONE"
                    || (Field("Condition", id, "m_ActorIsNotSource") ?? "False") != "False") return null;
                string quirkName = Text("quirk+" + value, localize);
                if (quirkName == null) return null;
                if (actor == "TARGET")
                {
                    string quirkActor = Text("effect_tooltip_actor_type_target", localize);
                    if (quirkActor == null) return null;
                    quirkName = quirkActor + " " + quirkName;
                }
                args = new object[] { quirkName, effect };
                break;
            case "tag":
                if (!_blocks.TryGetValue(("Condition", id), out var tagRows)
                    || tagRows.Any(row => !TagConditionFields.Contains(row[0]))
                    || !float.TryParse(Field("Condition", id, "m_ConditionNumber"), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out float tagAmount)) return null;
                bool plain = numberType == "GREATER_THAN_OR_EQUAL" && tagAmount == 1 && (Field("Condition", id, "m_IsInverse") ?? "False") == "False"
                    && (Field("Condition", id, "m_SourceConditionActorType") ?? "NONE") == "NONE" && (Field("Condition", id, "m_ActorIsNotSource") ?? "False") == "False";
                // The one who is struck or, of a blow that is taken, the one who strikes.
                if (plain && value != "ally" && (actor == "TARGET" || actor == "PERFORMER" && Field("Condition", id, "m_IsSkillConditionInputValid") == "True"))
                {
                    string foe = Plain(Text("tag_" + value, localize));
                    string against = foe == null ? null : Format(Text(key, localize), "vs " + foe, effect);
                    return against != null && against.Contains(effect) && against.Contains(foe) ? Plain(against) : null;
                }
                if (actor == "MONSTERS")
                {
                    // Rat Skull tests any living Creature in the enemy team, not the wearer or target.
                    if (numberType != "GREATER_THAN_OR_EQUAL" || tagAmount != 1
                        || (Field("Condition", id, "m_IsInverse") ?? "False") != "False"
                        || (Field("Condition", id, "m_SourceConditionActorType") ?? "NONE") != "NONE"
                        || (Field("Condition", id, "m_ActorIsNotSource") ?? "False") != "False") return null;
                    string enemy = Plain(Text("effect_tooltip_actor_type_monsters", localize));
                    string enemyTag = Plain(Text("tag_" + value, localize));
                    if (enemy == null || enemyTag == null) return null;
                    string presence = Format(Text("effect_tooltip_condition_enemy_tag_presence", localize) ?? "{0} present: {1}", enemy + " " + enemyTag, effect);
                    return presence != null && presence.Contains(effect) && presence.Contains(enemyTag) && presence.Contains(enemy) ? Plain(presence) : null;
                }
                if (actor == "PARTY")
                {
                    // Native inverse PARTY counts absent living allies; MULTIPLE one scales per missing ally.
                    if (value != "ally" || numberType != "MULTIPLE" || tagAmount != 1
                        || Field("Condition", id, "m_IsInverse") != "True"
                        || (Field("Condition", id, "m_SourceConditionActorType") ?? "NONE") != "NONE"
                        || (Field("Condition", id, "m_ActorIsNotSource") ?? "False") != "False") return null;
                    string allyName = Text("tag_" + value, localize);
                    if (allyName == null) return null;
                    args = new object[] { allyName, effect };
                    break;
                }
                // This visible native condition tests the targeted ally and excludes the performer GUID.
                // Ordinary native TAG wording omits that exclusion, so keep it explicit in the cold description.
                if (value != "ally" || actor != "TARGET" || Field("Condition", id, "m_IsInverse") == "True"
                    || Field("Condition", id, "m_SourceConditionActorType") != "PERFORMER"
                    || Field("Condition", id, "m_ActorIsNotSource") != "True"
                    || !((numberType == "GREATER_THAN_OR_EQUAL" && tagAmount == 1)
                        || (numberType == "EQUAL" && tagAmount == 1) || (numberType == "GREATER_THAN" && tagAmount == 0))) return null;
                string otherAlly = Format(Text("effect_tooltip_condition_other_ally", localize) ?? "Other Ally: {0}", effect);
                return otherAlly != null && otherAlly.Contains(effect) ? Plain(otherAlly) : null;
            case "resist":
            case "resist_tag":
                if (numberType != "BOOL") return null;
                string resistName = Text((type == "resist" ? "actor_stat_type_resistance_" : "resist_tag_") + value, localize);
                if (resistName == null) return null;
                args = new object[] { resistName, effect };
                break;
            case "first_initiative":
            case "last_initiative":
                args = new object[] { effect };
                break;
            case "skill":
                string skillOverride = Text(key + "_" + value, localize);
                if (skillOverride != null)
                {
                    string skillText = Format(skillOverride, effect);
                    return skillText != null && skillText.Contains(effect) ? Plain(skillText) : null;
                }
                string skillName = RawText("skill_name_" + value, localize);
                if (skillName == null) return null;
                // The mastery decoration in a skill name is not an additional trinket requirement.
                skillName = Plain(Regex.Replace(skillName, @"<sprite[^>]*\bicon_upgraded_skill\b[^>]*>", ""), key => RawText(key, localize));
                if (skillName == null) return null;
                args = new object[] { skillName, effect };
                break;
            case "token_amount":
            case "token_tag_amount":
            case "dot_tag_amount":
                if (type == "token_tag_amount" && (Field("Condition", id, "m_ActorIsNotSource") == "True"
                    || (Field("Condition", id, "m_SourceConditionActorType") ?? "NONE") != "NONE")) return null;
                bool tokenCondition = type != "dot_tag_amount";
                // A token of the mod's own can wear the sign of one of DD2's: its name tells them apart.
                string stateName = (tokenCondition ? Text("token_name_" + value, localize) : null) ?? Text((tokenCondition ? "token_" : "dot_") + value, localize);
                if (stateName == null || !float.TryParse(Field("Condition", id, "m_ConditionNumber"), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float stateAmount) || float.IsNaN(stateAmount) || float.IsInfinity(stateAmount)) return null;
                bool nonzero = (numberType == "GREATER_THAN" && stateAmount == 0) || (numberType == "GREATER_THAN_OR_EQUAL" && stateAmount == 1);
                bool one = tokenCondition && (numberType == "EQUAL" || numberType == "MULTIPLE") && stateAmount == 1;
                if (nonzero || one || (tokenCondition && numberType == "EQUAL" && stateAmount == 0))
                {
                    string actorName = Text("effect_tooltip_actor_type_" + actor?.ToLowerInvariant(), localize);
                    if (actorName == null) return null;
                    if (numberType == "MULTIPLE")
                    { key += "_multiple"; args = new object[] { stateName, effect }; }
                    else
                    {
                        key += stateAmount == 0 && numberType == "EQUAL" ? "_zero" : "_nonzero";
                        // Native DOT presence and token absence can provide actor-specific templates.
                        if ((!tokenCondition || key.EndsWith("_zero", StringComparison.Ordinal))
                            && Text(key + "_" + actor?.ToLowerInvariant(), localize) != null) key += "_" + actor.ToLowerInvariant();
                        args = new object[] { actorName, stateName, effect };
                    }
                }
                else if (!tokenCondition && numberType == "EQUAL" && stateAmount == 0)
                { key += "_zero"; args = new object[] { stateName, effect }; }
                else
                {
                    string stateComparison = Compare(id, false, localize);
                    if (stateComparison == null) return null;
                    args = new object[] { stateName, stateComparison, "", effect };
                }
                break;
            case "skill_tag":
            case "biome":
            case "biome_sub_type":
            case "status":
            case "trinket_equipped":
            case "combat_item_equipped":
            case "stage_coach_upgrade_equipped":
            case "item_equipped_tag":
            case "trinket_equipped_tag":
            case "combat_item_equipped_tag":
                string prefix = type == "skill_tag" ? "skill_tag_" : type.StartsWith("biome", StringComparison.Ordinal) ? "biome_name_"
                    : type == "status" ? "status_" : type.EndsWith("_tag", StringComparison.Ordinal) ? "item_tag_" : "item_name_";
                string label = Text(prefix + value, localize);
                if (label == null) return null;
                if (numberType == "MULTIPLE") key += "_multiple";
                args = new object[] { label, effect };
                break;
            case "health_percent":
            case "health_percent_wound_included":
            case "wound_percent":
            case "stress":
            case "stress_percent":
            case "round":
            case "turn":
                if (type.StartsWith("health", StringComparison.Ordinal) && (actor == "TARGET" || actor == "PARTY")) key += "_" + actor.ToLowerInvariant();
                if (numberType == "MULTIPLE" && (type == "stress" || type == "stress_percent" || type == "round" || type == "turn"))
                { key += "_multiple"; args = new object[] { effect }; }
                else if (type == "round" && numberType == "EQUAL") args = new object[] { Field("Condition", id, "m_ConditionNumber"), "", effect };
                else
                {
                    string comparison = Compare(id, type.Contains("percent"), localize);
                    if (comparison == null) return null;
                    args = new object[] { comparison, "", effect };
                }
                break;
            case "rank":
                if (!_blocks.TryGetValue(("Condition", id), out var rankRows)
                    || rankRows.Any(row => !TagConditionFields.Contains(row[0]))
                    || actor != "PERFORMER" || numberType != "PARAMETER"
                    || !int.TryParse(Field("Condition", id, "m_ConditionNumber"), out int rank) || rank < 1 || rank > 4
                    || (Field("Condition", id, "m_IsInverse") ?? "False") != "False"
                    || (Field("Condition", id, "m_SourceConditionActorType") ?? "NONE") != "NONE"
                    || (Field("Condition", id, "m_ActorIsNotSource") ?? "False") != "False") return null;
                // CSV ranks are one-based. Native initializes at rank-1 then describes rank+1.
                string rankText = Format(Text("comparison_equals_label", localize), rank);
                if (rankText == null) return null;
                args = new object[] { rankText, "", effect };
                break;
            case "run_value":
            case "run_value_percent":
                string runName = Text("run_value_" + value, localize);
                string runComparison = Compare(id, type == "run_value_percent", localize);
                if (runName == null || runComparison == null) return null;
                args = new object[] { runName, runComparison, "", effect };
                break;
            case "item_amount":
            case "item_tag_amount":
                // Native category thresholds count tagged inventory quantities, including Baubles.
                // MULTIPLE scaling needs its separate native template and is still withheld.
                string itemName = Text((type == "item_tag_amount" ? "item_tag_" : "item_name_") + value, localize);
                string itemComparison = Compare(id, false, localize);
                if (itemName == null || itemComparison == null) return null;
                args = new object[] { itemName, itemComparison, "", effect };
                break;
            case "actor_stat_value":
                if (string.IsNullOrEmpty(value)) return null;
                string statName = Text("actor_stat_type_" + value?.Replace('+', '_'), localize);
                string statComparison = Compare(id, false, localize);
                if (statName == null || statComparison == null) return null;
                // Native ConditionDescription uses raw units here, even for a resistance sub-stat.
                args = new object[] { statName, statComparison, "", effect };
                break;
            default: return null;
        }
        string result = Format(Text(key, localize), args);
        return result != null && result.Contains(effect) ? Plain(result) : null;
    }

    private static readonly HashSet<string> TagConditionFields = new()
    {
        "m_ConditionType", "m_ConditionString", "m_ConditionActorType", "m_ConditionNumberType", "m_ConditionNumber",
        "m_SourceConditionActorType", "m_ActorIsNotSource", "m_IsVisible", "m_IsInverse", "m_IsSkillConditionInputValid",
    };

    private string Compare(string id, bool percent, Func<string, string> localize)
    {
        string comparison = Field("Condition", id, "m_ConditionNumberType")?.ToLowerInvariant();
        if (comparison == "equal") comparison = "equals";
        if (comparison != "equals" && comparison != "greater_than" && comparison != "greater_than_or_equal"
            && comparison != "less_than" && comparison != "less_than_or_equal") return null;
        if (!float.TryParse(Field("Condition", id, "m_ConditionNumber"), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) return null;
        return Format(Text("comparison_" + comparison + "_label" + (percent ? "_percentage" : ""), localize),
            (value * (percent ? 100 : 1)).ToString("0.##", CultureInfo.InvariantCulture));
    }

    private static string Format(string template, params object[] args)
    {
        if (template == null) return null;
        // Rich tags contain non-.NET substitutions such as #{debuff} and {q}. Resolve them before composite
        // formatting, while retaining comparison templates' leading separator space.
        string plain = Plain(template);
        if (plain == null) return null;
        if (template.StartsWith(" ", StringComparison.Ordinal)) plain = " " + plain;
        try { return string.Format(CultureInfo.InvariantCulture, plain, args); }
        catch (FormatException) { return null; }
    }

    private bool AddStat(List<string> lines, string stat, string sub, string value, bool multiply, Func<string, string> localize)
    {
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || float.IsNaN(number) || float.IsInfinity(number)) return false;
        if (number == 0) return true;
        bool percent = multiply || !ValueStats.Contains(stat);
        if (percent) number *= 100;
        string amount = (number > 0 ? "+" : "") + number.ToString("0.##", CultureInfo.InvariantCulture) + (percent ? "%" : "");
        string template = Text("actor_stat_type_formatted_" + stat + (sub == null ? "" : "_" + sub), localize);
        if (template == null) template = "{0} " + (Text("actor_stat_type_" + stat, localize) ?? Pretty(stat)) + (sub == null ? "" : " (" + Pretty(sub) + ")");
        string text = Format(template, amount);
        if (text == null) return false;
        lines.Add(text);
        return true;
    }

    private List<string> Values(string type, string id, string key) => _blocks.TryGetValue((type, id), out var rows)
        ? rows.Where(r => r[0] == key).SelectMany(r => r.Skip(1)).ToList() : new List<string>();
    private string Field(string type, string id, string key) => Values(type, id, key).FirstOrDefault();

    private static readonly Dictionary<string, string> SpriteTokenAliases = new()
    {
        ["token_deflect"] = "block_plus", ["token_daze_gold"] = "daze", ["token_dodge+"] = "dodge_plus",
        ["token_blind-line"] = "blind", ["token_immoblize"] = "immobilize",
        ["token_uc_power"] = "unchecked_power",
    };

    private static string ExpandSprites(string rich, Func<string, string> localize)
    {
        if (rich.IndexOf("<sprite", StringComparison.Ordinal) < 0) return rich;
        return Regex.Replace(rich.Replace("{q}", "\""), "<sprite[^>]*name=[\"']?([A-Za-z0-9_+\\-]+)[\"']?[^>]*>", m =>
        {
            string sprite = m.Groups[1].Value;
            string token = SpriteTokenAliases.TryGetValue(sprite, out string alias) ? alias
                : sprite.StartsWith("token_", StringComparison.Ordinal) ? sprite.Substring(6) : null;
            string name = token == null ? null : localize?.Invoke("token_name_" + token);
            if (string.IsNullOrWhiteSpace(name) || name == "token_name_" + token) name = null;
            string label = name == null ? null : Plain(name);
            return " " + (label ?? Pretty(sprite)) + " ";
        });
    }

    /// <summary>A text DD2 made itself, with this campaign's names for what a full stress bar brings.</summary>
    public static string Here(string text) => text?.Replace("Resolute Chance", "Virtue Chance").Replace("Meltdown Chance", "Affliction Chance");

    public static string Plain(string rich, Func<string, string> localize = null)
    {
        if (string.IsNullOrWhiteSpace(rich)) return null;
        string s = rich.Replace("{q}", "\"").Replace("\\n", "\n");
        s = ExpandSprites(s, localize);
        s = Regex.Replace(s, "<[^>]*>", "");
        s = Regex.Replace(s, @"[ \t]+", " ");
        s = Regex.Replace(s, @"[ \t]+([,:;/])", "$1");
        s = Regex.Replace(s, @"/[ \t]+", "/");
        // DD2 sets the number right behind a token's picture, and "+30%" right before its word.
        s = Regex.Replace(s, @"(?<=[A-Za-z+])x(?=\d)", " x");
        s = Regex.Replace(s, @"(?<=\d%)(?=[A-Z])", " ");
        // Stock English token comparison templates join 'has' to labels already starting with 'is'.
        s = Regex.Replace(s, @"\bhas is\b", "is");
        s = Regex.Replace(s, @"\s*\n\s*", "\n").Trim();
        return s.Length == 0 ? null : s;
    }

    private static string Pretty(string id)
    {
        var aliases = new Dictionary<string, string>
        {
            ["icon_health_v2"] = "HP", ["icon_death_outline"] = "Deathblow", ["token_stress"] = "Stress",
            ["icon_healthup"] = "Heal", ["token_deflect"] = "Block+", ["token_daze_gold"] = "Daze",
            ["token_dodge+"] = "Dodge+", ["token_blind-line"] = "Blind", ["token_immoblize"] = "Immobilize", ["token_guard"] = "Guarded",
            ["token_uc_power"] = "Unchecked Power",
        };
        if (aliases.TryGetValue(id, out var alias)) return alias;
        string s = id.Replace("token_", "").Replace("icon_", "").Replace('_', ' ').Trim();
        return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
