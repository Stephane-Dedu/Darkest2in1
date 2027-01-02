using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection;
using Assets.Code.Library; using Assets.Code.Utils; using Console = System.Console;
namespace Run
{
    /// <summary>DD2's own rules: the definitions of its data files, read by the game's own classes. With them a skill or an effect the mod makes can be checked and described without the game.</summary>
    static class Rules
    {
        const BindingFlags All = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        // The word in the data files, the class, its library. Later kinds look the earlier ones up.
        static readonly List<(string Word, Type Kind, Type Library)> Kinds = new()
        {
            ("Cost", typeof(Assets.Code.Cost.CostDefinition), typeof(Assets.Code.Cost.LibraryCost)),
            ("RunDataStats", typeof(Assets.Code.Run.RunDataStats), typeof(Assets.Code.Run.LibraryRunDataStats)),
            ("InnDataStats", typeof(Assets.Code.Inn.InnDataStats), typeof(Assets.Code.Inn.LibraryInnDataStats)),
            ("Unlock", typeof(Assets.Code.Unlock.UnlockDefinition), typeof(Assets.Code.Unlock.LibraryUnlock)),
            ("Condition", typeof(Assets.Code.Condition.ConditionDefinition), typeof(Assets.Code.Condition.LibraryCondition)),
            ("SkillBlock", typeof(Assets.Code.Skill.SkillBlockDefinition), typeof(Assets.Code.Skill.LibrarySkillBlock)),
            ("ItemBlock", typeof(Assets.Code.Item.ItemBlockDefinition), typeof(Assets.Code.Item.LibraryItemBlock)),
            ("ActorDataStats", typeof(Assets.Code.Actor.ActorDataStats), typeof(Assets.Code.Actor.LibraryActorDataStats)),
            ("Resist", typeof(Assets.Code.Resist.ResistDefinition), typeof(Assets.Code.Resist.LibraryResist)),
            ("TokenIgnore", typeof(Assets.Code.Token.TokenIgnoreDefinition), typeof(Assets.Code.Token.LibraryTokenIgnore)),
            ("Buff", typeof(Assets.Code.Buff.BuffDefinition), typeof(Assets.Code.Buff.LibraryBuff)),
            ("Quirk", typeof(Assets.Code.Quirk.QuirkDefinition), typeof(Assets.Code.Quirk.LibraryQuirk)),
            ("Effect", typeof(Assets.Code.Effect.EffectDefinition), typeof(Assets.Code.Effect.LibraryEffect)),
            ("ActorEffectTrigger", typeof(Assets.Code.Actor.ActorEffectTriggerDefinition), typeof(Assets.Code.Actor.LibraryActorEffectTrigger)),
            ("ActorDataEffects", typeof(Assets.Code.Actor.ActorDataEffects), typeof(Assets.Code.Actor.LibraryActorDataEffects)),
            ("DataExternalBuffs", typeof(Assets.Code.Buff.DataExternalBuffs), typeof(Assets.Code.Buff.LibraryDataExternalBuffs)),
            ("Dot", typeof(Assets.Code.Dot.DotDefinition), typeof(Assets.Code.Dot.LibraryDot)),
            ("Token", typeof(Assets.Code.Token.TokenDefinition), typeof(Assets.Code.Token.LibraryToken)),
            ("ActorDataMode", typeof(Assets.Code.Actor.ActorDataMode), typeof(Assets.Code.Actor.LibraryActorDataMode)),
            ("DataAffinityTickTriggers", typeof(Assets.Code.Affinity.DataAffinityTickTriggers), typeof(Assets.Code.Affinity.LibraryDataAffinityTickTriggers)),
            ("ActorDataSkill", typeof(Assets.Code.Skill.ActorDataSkill), typeof(Assets.Code.Skill.LibraryActorDataSkill)),
        };
        static bool _read; static Dictionary<string, List<(string, string)>> _texts;

        /// <summary>The rest of DD2's libraries, for whole fights: battles, bosses, crises, what the light does. The data calls most of them by their class.</summary>
        static void AddTheRest()
        {
            var parts = new[] { "LibraryItemSubType", "LibrarySkillReplacement", "LibraryRunGoal", "LibraryQuestStep", "LibraryNodeReplacement", "LibraryStoryChoiceReplacement", "LibraryAffinityTickTrigger", "LibraryBiomeModifier", "LibraryInnUpgrade", "LibraryActOutDefinition", "LibrarySummonSequenceElement", "LibraryBossModifier" };   // what others are made of
            foreach (var library in Types().Where(t => !t.IsAbstract && Kinds.All(k => k.Library != t)).OrderBy(t => Array.IndexOf(parts, t.Name) is var at && at < 0 ? parts.Length : at))
            {
                var generic = library; while (generic != null && !(generic.IsGenericType && generic.GetGenericTypeDefinition() == typeof(Library<,>))) generic = generic.BaseType;
                if (generic == null || generic.ContainsGenericParameters || generic.GetGenericArguments()[0] != typeof(string)) continue;
                var kind = generic.GetGenericArguments()[1]; if (Kinds.Any(k => k.Kind == kind)) continue; string plain = kind.Name.Replace("Definition", "");
                string word = new[] { kind.Name, plain, plain + "Table", plain.Replace("Tables", "Table"), plain.Replace("SubType", "Subtype") }.FirstOrDefault(_texts.ContainsKey); if (word == null) { Console.WriteLine($"  no texts for {library.Name} of {kind.Name}"); continue; }
                Kinds.Add((word, kind, library));
            }
        }

        static object Make(Type kind, string id, string text) =>
            kind.GetConstructor(All, null, new[] { typeof(string), typeof(string), typeof(int) }, null) is { } withPlace ? withPlace.Invoke(new object[] { id, text, 0 }) : Activator.CreateInstance(kind, All, null, new object[] { id, text }, null);

        public static void Read(bool everything = false)
        {
            if (_read) return; _read = true;
            var watch = System.Diagnostics.Stopwatch.StartNew(); var texts = _texts = Texts(); if (everything) AddTheRest(); var twice = new List<(object First, object Second)>(); var places = new Dictionary<string, System.Collections.IDictionary>(); var libraries = new Dictionary<string, object>(); var made = new Dictionary<string, System.Collections.IList>(); var wrong = new Dictionary<string, int>(); var ids = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
            // The game's lists of words (statistics, ranks, sorts) count themselves only once they were touched.
            foreach (var type in Types()) for (var b = type.BaseType; b != null; b = b.BaseType) if (b.IsGenericType && b.GetGenericTypeDefinition() == typeof(CustomEnum<>) && !type.ContainsGenericParameters) { try { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle); } catch (Exception e) { Wrong("words of " + type.Name, e); } break; }
            foreach (var (word, kind, library) in Kinds)
            {
                var lib = new UnityEngine.GameObject("rules " + word).AddComponent(library); var generic = library; while (!(generic.IsGenericType && generic.GetGenericTypeDefinition() == typeof(Library<,>))) generic = generic.BaseType;
                var all = (System.Collections.IList)Activator.CreateInstance(generic.GetField("m_LibraryElements", All).FieldType); var byId = (System.Collections.IDictionary)Activator.CreateInstance(generic.GetField("m_LibraryDictionary", All).FieldType);
                generic.GetField("m_LibraryElements", All).SetValue(lib, all); generic.GetField("m_LibraryDictionary", All).SetValue(lib, byId); generic.GetField("m_IsInitializedStarted", All).SetValue(lib, true); generic.GetField("m_IsInitializedFinished", All).SetValue(lib, true);
                typeof(SingletonMonoBehaviour<>).MakeGenericType(generic).GetField("s_instance", All).SetValue(null, lib); made[word] = all; places[word] = byId; libraries[word] = lib; if (lib is Assets.Code.Unlock.LibraryUnlock unlocks) unlocks.m_Unlockables = new();
            }
            foreach (var (word, kind, _) in Kinds)
            {
                var all = made[word]; var byId = places[word];
                foreach (var (id, text) in texts.TryGetValue(word, out var of) ? of : new()) try { var one = Make(kind, id, text); ids[one] = id; if (byId.Contains(id)) { twice.Add((byId[id], one)); continue; } byId.Add(id, one); all.Add(one); } catch (Exception e) { Wrong(word, e); }
            }
            foreach (var (word, kind, _) in Kinds) foreach (var one in made[word]) try { SetUp(one, ids[one]); } catch (Exception e) { Wrong(word + " set-up", e); }
            // Some entries are written in two files: the second adds to the first.
            foreach (var (first, second) in twice) if (first is IAddable) try { SetUp(second, ids[second]); ((IAddable)first).Add((IAddable)second); } catch (Exception e) { Wrong(first.GetType().Name + " second part", e); }
            // A library lists all the tags of its entries; conditions are checked against that.
            foreach (var (word, kind, library) in Kinds)
            {
                FieldInfo list = null; for (var t = library; t != null && list == null; t = t.BaseType) list = t.GetField("m_AllTags", All | BindingFlags.DeclaredOnly); if (list == null) continue;
                FieldInfo own = null; for (var t = kind; t != null && own == null; t = t.BaseType) own = t.GetField("m_Tags", All | BindingFlags.DeclaredOnly); var potential = kind.GetMethod("GetPotentialTags", All, null, Type.EmptyTypes, null);
                var tags = made[word].Cast<object>().SelectMany(one => { try { return (potential?.Invoke(one, null) ?? own?.GetValue(one)) as IEnumerable<string> ?? Array.Empty<string>(); } catch (Exception e) { Wrong(word + " tags", e); return Array.Empty<string>(); } }).Distinct().ToList();
                list.SetValue(libraries[word], tags);
            }
            // Its other lists stay empty: what they are for (hints, relationships, regions) does not come up in a fight by itself.
            foreach (var (word, _, library) in Kinds) for (var t = library; t != null && t.Assembly == library.Assembly; t = t.BaseType) foreach (var f in t.GetFields(All | BindingFlags.DeclaredOnly)) if (!f.IsStatic && f.FieldType.IsGenericType && !f.FieldType.ContainsGenericParameters && f.GetValue(libraries[word]) == null) try { var plain = f.FieldType.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) ? typeof(List<>).MakeGenericType(f.FieldType.GetGenericArguments()) : f.FieldType; if (!plain.IsInterface) f.SetValue(libraries[word], Activator.CreateInstance(plain)); } catch (Exception e) { Wrong(word + " list " + f.Name, e); }
            foreach (var (word, kind, _) in Kinds) { var post = kind.GetMethod("PostInit", All, null, Type.EmptyTypes, null); if (post != null) foreach (var one in made[word]) try { post.Invoke(one, null); } catch (Exception e) { Wrong(word + " end of set-up", e); } }
            Console.WriteLine($"DD2's rules: {string.Join(", ", made.Select(m => $"{m.Value.Count} {m.Key}"))} in {watch.Elapsed.TotalSeconds:0.0} s"); foreach (var w in wrong.Take(40)) Console.WriteLine($"  {w.Value} x {w.Key}");
            void Wrong(string where, Exception e) { e = e.InnerException ?? e; string at = where + ": " + e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()?.Trim(); wrong[at] = wrong.TryGetValue(at, out int n) ? n + 1 : 1; }
        }

        /// <summary>The single rules of a run: how a turn order is drawn, what a retreat costs, how much a bag holds.</summary>
        public static void MakeRules()
        {
            var rules = new UnityEngine.GameObject("rules").AddComponent<Assets.Code.Rules.RulesManager>(); SingletonMonoBehaviour<Assets.Code.Rules.RulesManager>.s_instance = rules; rules.m_Rules ??= new();
            foreach (var (id, text) in _texts["Rules"]) { var type = CustomEnum<Assets.Code.Rules.RulesType>.Cast(id); if (type == null) { Console.WriteLine("  no sort of rules " + id); continue; } var made = type.m_CreateRulesLambda(text); rules.m_Rules[type.m_RulesClassType] = made; try { made.Init(); } catch (Exception e) { Console.WriteLine($"  the rules {id} are not whole: {e.GetType().Name} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); } }
        }

        static IEnumerable<Type> Types() { try { return typeof(Assets.Code.Skill.ActorDataSkill).Assembly.GetTypes(); } catch (ReflectionTypeLoadException some) { return some.Types.Where(t => t != null); } }

        static void SetUp(object one, string id)
        {
            var kind = one.GetType(); var named = kind.GetMethod("Init", All, null, new[] { typeof(string) }, null);
            if (named != null) { named.Invoke(one, new object[] { id }); return; }
            kind.GetMethod("Init", All, null, Type.EmptyTypes, null)?.Invoke(one, null);
        }

        static Dictionary<string, List<(string, string)>> Texts()
        {
            var all = new Dictionary<string, List<(string, string)>>();
            // What a run of the ordinary kind brings (the Cult's great ones, the Bounty Hunter) comes last and takes the place of what is there.
            foreach (var file in Directory.GetFiles(UnityEngine.Application.streamingAssetsPath + "/Excel", "*.csv", SearchOption.AllDirectories).OrderBy(f => f.Contains("/expedition/")).ThenBy(f => f, StringComparer.Ordinal))
            {
                if (file.Contains("/kingdom/")) continue; bool instead = file.Contains("/expedition/"); string id = null, word = null; var lines = new System.Text.StringBuilder();
                foreach (var line in File.ReadLines(file))
                {
                    if (line.StartsWith("element_start,", StringComparison.Ordinal)) { var p = line.Split(','); (id, word) = (p[1].Trim(), p[2].Trim()); if (word == "ActorDataExternalBuffs") word = "DataExternalBuffs"; lines.Clear(); } // what trinkets, quirks, the torch and the heroes themselves bring is written under an older name
                    else if (line.StartsWith("element_end", StringComparison.Ordinal)) { if (id != null) { if (!all.TryGetValue(word, out var of)) all[word] = of = new(); if (instead) of.RemoveAll(t => t.Item1 == id); of.Add((id, lines.ToString())); } id = null; }
                    else if (id != null) lines.Append(line.TrimEnd(',', ' ', '\r')).Append('\n');
                }
            }
            return all;
        }

        /// <summary>What the game would write about a skill.</summary>
        public static void Describe(string id)
        {
            Read(); if (id == "vilhelm") { Vilhelm(); return; }
            var skill = SingletonMonoBehaviour<Library<string, Assets.Code.Skill.ActorDataSkill>>.Instance.GetLibraryElement(id); if (skill == null) { Console.WriteLine("no skill " + id); return; }
            Console.WriteLine($"== {id}: {Try(() => Assets.Code.Skill.SkillDescription.GetNameText(skill))} | {Try(() => Assets.Code.Skill.SkillDescription.GetDamageCritString(skill))} | {Try(() => Assets.Code.Skill.SkillDescription.GetCooldownText(skill))} | from {string.Join("", skill.m_LaunchRanks ?? (IEnumerable<int>)new int[0])} at {string.Join("", skill.m_TargetRanks ?? (IEnumerable<int>)new int[0])}");
            Console.WriteLine("  top: " + Try(() => Assets.Code.Skill.SkillDescription.GetTopBarString(skill)).Replace("\n", " / "));
            Console.WriteLine("  does: " + Try(() => string.Join(" || ", Assets.Code.Skill.SkillDescription.GetResultStringsByTargetType(skill, true, 0))).Replace("\n", " / "));
        }
        /// <summary>The mod reads the texts of DD2's entries again when it makes its own from them.</summary>
        public static void GiveTexts()
        {
            Read(); foreach (var (word, kind, _) in Kinds) if (_texts.TryGetValue(word, out var of)) DarkestDungeon3.Dd2.Dd1SkillData.Texts[kind] = of.GroupBy(t => t.Item1).ToDictionary(g => g.Key, g => g.First().Item2);
        }
        // The visitor's skills as the mod itself adds them, with its words where a Harmony patch would put them.
        static void Vilhelm()
        {
            if (!(Assets.Code.Locale.Localization.Instance.m_loadedLocData is WithOwnWords)) Assets.Code.Locale.Localization.Instance.m_loadedLocData = new WithOwnWords { Rest = Assets.Code.Locale.Localization.Instance.m_loadedLocData, Own = DarkestDungeon3.Core.Campaign.Town.VilhelmKit.Words };
            foreach (var (type, word) in new[] { (typeof(Assets.Code.Skill.ActorDataSkill), "ActorDataSkill"), (typeof(Assets.Code.Actor.ActorDataStats), "ActorDataStats"), (typeof(Assets.Code.Actor.ActorDataEffects), "ActorDataEffects") })
                DarkestDungeon3.Dd2.Dd1SkillData.Texts[type] = _texts[word].GroupBy(t => t.Item1).ToDictionary(g => g.Key, g => g.First().Item2);
            DarkestDungeon3.Dd2.SoulsHeroClasses.AddRules(); foreach (var skill in DarkestDungeon3.Core.Campaign.Town.VilhelmKit.Skills) { Describe(skill.Id); Describe(skill.Id + "_u"); }
            string sigil = DarkestDungeon3.Core.Campaign.Town.VilhelmKit.Sigil; Console.WriteLine("token: " + Try(() => Assets.Code.Token.TokenDescription.GetDescription(SingletonMonoBehaviour<Library<string, Assets.Code.Token.TokenDefinition>>.Instance.GetLibraryElement(sigil))));
        }
        sealed class WithOwnWords : Assets.Code.Locale.ILocalizationData
        {
            public Assets.Code.Locale.ILocalizationData Rest; public IReadOnlyDictionary<string, string> Own;
            public IReadOnlyList<string> GetLocalizedStrings(string key) => Own.TryGetValue(key, out var own) ? new[] { own } : Rest.GetLocalizedStrings(key);
            public IReadOnlyList<string> GetLoadedPaths() => Rest.GetLoadedPaths(); public void AddLoadPath(string path, int priority) => Rest.AddLoadPath(path, priority); public void UnloadStringsAtPath(string path) => Rest.UnloadStringsAtPath(path);
        }
        static string Try(Func<string> of) { try { return of() ?? "-"; } catch (Exception e) { return "FAILED " + e.GetType().Name + " " + e.Message + " " + string.Join(" < ", (e.StackTrace ?? "").Split('\n').Take(3).Select(l => l.Trim())); } }
    }
}
