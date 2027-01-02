using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor.Events;
using Assets.Code.Audio;
using Assets.Code.Combat;
using Assets.Code.Combat.Events;
using Assets.Code.Events;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD1 monsters as DD1 drew them: those DD2 has nothing like, the Shrieker and its nest, and whoever an altar of the past
/// calls back. A body of DD2's stands in the fight for them, unseen and unheard; DD1's own drawing, read from the player's
/// DD1, stands where it stands, in the light of the place, with DD1's poses, bursts and voice.
/// </summary>
internal static class DrawnFoes
{
    private const float StrikeSeconds = 1.25f, HurtSeconds = .85f, FallSeconds = 1.8f;
    private const float TipSeconds = 1.75f;                          // a pot that is knocked over lies there for as long
    private const float CrySeconds = .95f, FlightSeconds = 1.1f;     // the Shrieker's farewell
    private const float NativeEffects = .8f;                         // what the body brings along itself is there by then
    private const float HeroHeight = 1.9f, Lunge = .55f;             // how far a blow carries whoever strikes
    private const float ByTheAltar = .82f;                           // DD1's paint is lighter than what the altar's light leaves of ours
    private const float Tallest = 3.3f;                              // so much of a figure the fight's picture has room for

    private sealed class One
    {
        public Dd1Foe Foe;
        public Dd1MonsterArt Art;
        public CombatActorBhv Actor;
        public readonly SpineFigure Sheet = new();
        public BossFigure Boss, Old;            // Old: what it was before (Was), while that sinks away
        public string Was;
        public readonly Dictionary<Renderer, bool> Hidden = new();
        public HeroLight Light = HeroLight.None;
        public Vector3 Feet;
        public SpineFigure.Film Film;
        public string Pose = "combat", Clip = "combat", Skill, Class;
        public float Since, Came, NextLook, Seen, Reach, Size, Turns, From;     // From: how large it was before it became this
        public bool Loop = true, There, Called, Falls, Flies;
        // A mesh only: when DD2's camera let go of it, what it winds up for since when and until when, and whether a blow went by.
        public float? Let;
        public string Winds, WindsPose;
        public float WindsSince, WindsUntil;
        public bool Missed;
        public bool Lies, Rests;             // DD2 has made a corpse of it; DD1's picture of that is shown
        // In DD2's close-up: its two places, how much of the way home is left, whether it lays hands on somebody there, and how far it stands aside for them.
        public FightCloseUp.Way Way;
        public float Near, Aside, Tall, Wide;   // Tall, Wide: the most he has been of it since the cut, or the camera would bob with every pose
        public bool Touches;

        public float Age => Time.unscaledTime - Since;
    }

    private sealed class Burst
    {
        public BossFigure Caster;
        public SpineFigure.Film Film;
        public string Clip;
        public readonly SpineFigure Sheet = new();
        public CombatActorBhv On;
        public One By;                       // whose it is: it goes where they go
        public Vector3 At;
        public float Since, Length, Height, Size, Back;     // Back: as far behind the place as whoever it comes from
    }

    // What lies on a hero who is held: it comes, stays for as long as they are, and goes.
    private sealed class Hold
    {
        public SpineFigure.Film Film;
        public string Family;
        public (string Name, float Length) Comes, Stays, Goes;
        public readonly SpineFigure Sheet = new();
        public CombatActorBhv On;
        public Vector3 At;
        public float Since;
        public float? Left;
    }

    private static readonly Dictionary<uint, One> Standing = new();
    private static readonly List<Burst> Bursts = new();
    private static readonly Dictionary<uint, Hold> Holding = new();     // what holds a hero, by the hero
    private static bool _listens, _failed, _stumbled, _asTheyWere;
    private static bool? _witchInstalled;

    /// <summary>Whom the altar calls to the next fight comes as DD1 drew them, and so does whoever they call.</summary>
    internal static void AsTheyWere() => _asTheyWere = true;

    /// <summary>Whether whom this altar calls comes as DD1 drew them (<see cref="Core.Expedition.Altar.AsItWas"/>).</summary>
    internal static bool AsItWas(LairBoss boss) => boss != null && Core.Expedition.Altar.AsItWas(boss, Session.Current?.FoeBodies, BossFigure.Stands(boss.Monster));

    /// <summary>Whether DD1's own drawing or a figure of its own stands in the fight for this foe, and not the body DD2 lends it.</summary>
    /// <remarks>A boss whose figure is finished stands in every fight: DD2's painting is how they look everywhere (the owner, 31 December 2026).</remarks>
    internal static bool Stands(Dd1Foe foe) => foe != null && Stands(foe.Family, foe.Body, _asTheyWere);

    /// <summary>The same for one of DD1's monsters that is not there yet.</summary>
    internal static bool Stands(string monster, bool asItWas) =>
        Dd1FoeClasses.Body(monster) is { } body && Stands(Core.Expedition.Dd1Bestiary.Split(monster).Family, body, asItWas);

    private static bool Stands(string family, Dd1FoeBody body, bool asItWas) => !_failed && (body.Drawn || asItWas || BossFigure.Stands(family) ||
        family == WitchModel.Family && (_witchInstalled ??= WitchModel.Installed(Plugin.HeroModelPath?.Value)));

    internal static bool Has(uint guid) => Standing.ContainsKey(guid);

    /// <summary>Every frame of a fight: whoever has come steps out of DD2's body.</summary>
    internal static void Tick(List<CombatActorBhv> fighters)
    {
        if (_failed) return;
        try
        {
            foreach (var fighter in fighters)
            {
                uint guid = fighter == null || fighter.ActorInstance == null ? 0u : fighter.GetActorGuid();
                string its = guid == 0u ? null : fighter.ActorInstance.ActorDataId;
                if (its == null || Standing.TryGetValue(guid, out var known) && known.Actor == fighter && known.Class == its
                    || Dd1FoeClasses.Of(its) is not { } foe || !Stands(foe)) continue;
                if (known != null && known.Foe == foe)
                {
                    bool rises = known.Lies && its != foe.CorpseId;
                    (known.Actor, known.Class, known.Lies) = (fighter, its, its == foe.CorpseId);
                    if (known.Lies) Fall(known);                     // also when nobody has told of its death
                    if (!rises) continue;
                    known.Falls = known.Rests = false;
                    Show(known, "combat", loop: true);
                    continue;
                }
                if (known != null && known.Foe.Empty == foe.Monster)
                {
                    Fall(known, dies: false);                        // it lets go first, and is the other one after that
                    if (known.Age < (known.Boss is { HasBones: true, Falls: { } tips } ? tips : TipSeconds)) { known.Actor = fighter; continue; }
                }
                string was = known != null && known.Foe.Shapes.Any(shape => shape.Monster == foe.Monster) ? known.Foe.Family : null;
                BossFigure old = was != null && known.Boss is { HasBones: true, Departs: true } ? known.Boss : null;
                if (old != null) known.Boss = null;                  // it is seen for a moment longer
                bool filled = known != null && known.Foe.Full == foe.Monster;
                if (known != null) Leave(guid, known);               // a corpse that was raised is somebody new
                char tier = Core.Expedition.Dd1Bestiary.Split(foe.Monster).Tier;
                if (Dd1MonsterArt.Read(Session.Current?.Dd1, foe.Family, tier) is not { } art || Pose(foe.Family, "combat") is not { } film) continue;
                Standing[guid] = new One { Foe = foe, Art = art, Actor = fighter, Class = its, Film = film, Came = Time.unscaledTime, Since = Time.unscaledTime,
                    Size = SpineFigure.Unit * BossMotion.Share(foe.Family) * (foe.Body.Drawn ? foe.Body.Scale : Mathf.Min(1f, Tallest / Mathf.Max(1f, film.High * SpineFigure.Unit))) };
                Standing[guid].Boss = Wardrobe.Take(foe.Family);
                Plugin.Log.LogInfo($"[drawn] {foe.Monster} prepared with DD1's poses");
                Listen();
                Arrives(foe, art);
                if (was != null) Mutate(Standing[guid], known, was, old);
                else if (filled && Standing[guid].Boss is { Arrives: true } full && full.Warm()) Arrive(Standing[guid], known);
                else if (known != null && known.Foe.Next == foe.Monster) Become(Standing[guid], known);
            }
            foreach (var one in Standing.Values)
                if (one.Actor != null && fighters.Contains(one.Actor)) Undress(one);
                else if (one.Rests) Crumble(one);
            Wardrobe.Tick();
            foreach (var one in Standing.Values)
                if (one.Boss != null && one.Seen > .004f && one.Old == null && Shows(one, one.Pose) && (!one.Falls || one.Rests || one.Age <= Falls(one)))
                {
                    var (action, pose, since) = Does(one);
                    one.Boss.BeginPose(action, pose, since);
                }
        }
        catch (Exception e) { Fail(e); }
    }

    // The Flesh becomes something else before a round. DD1 has a picture of its own for each of the twelve ways.
    // Figures sink into the heap as what they were, and rise out of it as what they are.
    private static void Mutate(One one, One before, string was, BossFigure old)
    {
        if (old != null && one.Boss is { Arrives: true })
        {
            (one.Called, one.There, one.Seen, one.Feet, one.Light, one.Came) = (true, true, 1f, before.Feet, before.Light, before.Came);
            (one.Old, one.Was, one.Pose, one.Loop, one.Since, one.Turns) = (old, was, "mutate", false, Time.unscaledTime, old.LeavesFor + WaitsForm);
        }
        else
        {
            if (old != null) Wardrobe.Give(was, old);
            if (!Turn(one, before, Mutation(), was + "_to_" + one.Foe.Family)) return;
        }
        Dd1Audio.Play(Dd1Cries.Event("_shared/formless_shared", "mutate"));
        Dd1Audio.Play(Dd1Cries.Event(was, "mutate_from"));
    }

    /// <summary>So long a figure may take to be read, and a heap waits for its next form, before DD1's drawing stands there.</summary>
    private const float WaitsForm = 4f;

    // The figure takes the place of what stood there, with a clip for it.
    private static void Arrive(One one, One before)
    {
        (one.There, one.Seen, one.Feet, one.Light) = (true, 1f, before.Feet, before.Light);
        (one.Pose, one.Clip, one.Loop, one.Since, one.Turns) = ("arrives", "combat", false, Time.unscaledTime, one.Boss.ComesFor);
    }

    // Somebody's life was out, and it is not over: he grows into his next form, as DD1 drew it for the one he was.
    private static void Become(One one, One before)
    {
        if (!Turn(one, before, Pose(before.Foe.Family, Grows), Grows)) return;
        one.From = before.Size;
        Dd1Audio.Play(Dd1Cries.Event(before.Foe.Family, before.Foe.Skills.FirstOrDefault(skill => skill.Dd1.Id.EndsWith("_die", StringComparison.Ordinal))?.Dd1.Id ?? "kill_self"));
    }

    private const string Grows = "attack_transform";

    private static bool Turn(One one, One before, SpineFigure.Film film, string clip)
    {
        (one.Called, one.There, one.Seen, one.Feet, one.Light, one.Came) = (true, true, 1f, before.Feet, before.Light, before.Came);
        if (film is not { Skeleton: { } bones } || bones.Animations.FirstOrDefault(a => a.Name == clip) is not { } way) return false;
        (one.Film, one.Pose, one.Clip, one.Loop, one.Since, one.Turns) = (film, "mutate", way.Name, false, Time.unscaledTime, way.Duration);
        return true;
    }

    private static SpineFigure.Film Mutation() => Dd1MonsterArt.Burst(Session.Current?.Dd1, "formless", "formless_mutate") is { } file ? SpineFigure.Of(file.Folder, file.Stem) : null;

    /// <summary>Some of them are becoming others. Nobody acts before that has been seen.</summary>
    internal static bool Changing => Standing.Count > 0 && Standing.Values.Any(one => one.Pose is "mutate" or "arrives" && one.Age < one.Turns);

    private static void Leave(uint guid, One one)
    {
        foreach (var part in one.Hidden) if (part.Key != null) part.Key.forceRenderingOff = part.Value;
        one.Old?.Release();
        if (one.Boss != null) Wardrobe.Give(one.Foe.Family, one.Boss);
        one.Sheet.Release();
        Standing.Remove(guid);
    }

    internal static void End()
    {
        foreach (var one in Standing.ToList()) Leave(one.Key, one.Value);
        Wardrobe.FightOver();
        foreach (var sheet in Bursts.Select(b => b.Sheet).Concat(Holding.Values.Select(h => h.Sheet))) sheet.Release();
        Bursts.Clear();
        Holding.Clear();
        _failed = _asTheyWere = false;
        _witchInstalled = null;
        if (!_listens) return;
        EventManager.RemoveListener<EventCombatSkillPresentation>(HearSkill);
        EventManager.RemoveListener<EventCombatPresentationSkillTarget>(HearBlow);
        EventManager.RemoveListener<EventCombatActorDeath>(HearDeath);
        EventManager.RemoveListener<EventSkillSelectionChanged>(HearChoice);
        _listens = _stumbled = false;
    }

    private static void Listen()
    {
        if (_listens) return;
        EventManager.AddListener<EventCombatSkillPresentation>(HearSkill);
        EventManager.AddListener<EventCombatPresentationSkillTarget>(HearBlow);
        EventManager.AddListener<EventCombatActorDeath>(HearDeath);
        EventManager.AddListener<EventSkillSelectionChanged>(HearChoice);
        _listens = true;
    }

    private static void HearSkill(EventCombatSkillPresentation e) => Hear(() => OnSkill(e));
    private static void HearBlow(EventCombatPresentationSkillTarget e) => Hear(() => OnStruck(e));
    private static void HearDeath(EventCombatActorDeath e) => Hear(() => OnDeath(e));
    private static void HearChoice(EventSkillSelectionChanged e) => Hear(() => OnChoice(e));

    /// <summary>DD2's camera goes back from whoever struck or was struck.</summary>
    [HarmonyPatch(typeof(CombatActorBhv), nameof(CombatActorBhv.FinishHitReaction))]
    private static class CameraLeaves { private static void Postfix(CombatActorBhv __instance) => LetsGo(__instance); }

    [HarmonyPatch(typeof(CombatActorBhv), nameof(CombatActorBhv.EndSkill))]
    private static class SkillEnds { private static void Postfix(CombatActorBhv __instance) => LetsGo(__instance); }

    private static void LetsGo(CombatActorBhv actor)
    {
        if (Standing.Count == 0 || _failed) return;
        Hear(() =>
        {
            if (Of(actor) is not { Boss.Lives: true, Loop: false, Falls: false, Let: null, Age: > .1f } one) return;
            one.Let = Time.unscaledTime;
            one.Boss.LetGo(Time.unscaledTime);
        });
    }

    // A mesh winds up as DD2's own enemies do: from the moment it has chosen what to do.
    private static void OnChoice(EventSkillSelectionChanged e)
    {
        if (!Standing.TryGetValue(e.m_ActorGuid, out var one) || one.Boss is not { Lives: true } || one.Falls) return;
        float now = Time.unscaledTime;
        if (!e.m_IsSelected) { one.WindsUntil = Mathf.Min(one.WindsUntil, now + .6f); return; }      // the blow comes right after this
        var skill = one.Foe.Skills.FirstOrDefault(s => s.Ways.Any(w => w.Id == e.m_SkillId));
        if (skill == null || one.Art.Of(skill.Dd1.Id) is not { } deed || !Shows(one, deed.Pose)) return;
        string winds = "ready_" + BossMotion.ActionFor(deed.Pose, false);
        if (one.Winds != winds || one.WindsPose != deed.Pose || now > one.WindsUntil) one.WindsSince = now;
        (one.Winds, one.WindsPose, one.WindsUntil) = (winds, deed.Pose, now + 6f);
    }

    // A pose that is not shown is nothing to DD2's fight.
    private static void Hear(Action what)
    {
        try { what(); }
        catch (Exception e)
        {
            if (!_stumbled) Plugin.Log.LogWarning("[drawn] a pose was not shown: " + e);
            _stumbled = true;
        }
    }

    /// <summary>One of these may stand in a fight of the quest: its 3D figure, if it has one, is made while the party is on its way.</summary>
    /// <param name="asItWas">An altar of the past would call it, as DD1 drew it.</param>
    internal static void Expect(string monster, Dd1FoeBody body, bool asItWas)
    {
        string family = Core.Expedition.Dd1Bestiary.Split(monster).Family;
        if (Stands(family, body, asItWas)) Wardrobe.Expect(family);
    }

    /// <summary>The same once DD2 knows its deeds: everything that is drawn of it is read in the background.</summary>
    internal static void Expect(Dd1Foe foe, bool asItWas)
    {
        if (!Stands(foe.Family, foe.Body, asItWas) || Session.Current?.Dd1 is not { } dd1) return;
        if (Dd1MonsterArt.Read(dd1, foe.Family, Core.Expedition.Dd1Bestiary.Split(foe.Monster).Tier) is { } art) Ask(dd1, foe, art);
        if (foe.Full != null) Wardrobe.Expect(Core.Expedition.Dd1Bestiary.Split(foe.Full).Family);
    }

    // All its poses and bursts. Of a pose in which the 3D figure is seen, only how long it lasts is wanted, not the drawing.
    private static void Ask(Dd1Install dd1, Dd1Foe foe, Dd1MonsterArt art)
    {
        static bool Drawn(string family, string pose) => !BossFigure.Stands(family) || !BossMotion.UsesMesh(pose);
        var deeds = foe.Skills.Select(skill => art.Of(skill.Dd1.Id)).Where(deed => deed != null).ToList();
        foreach (string pose in deeds.Select(deed => deed.Pose).Append("combat").Append("defend").Append(foe.CorpseId == null ? null : "dead").Distinct())
            if (pose != null) SpineFigure.Ask(Dd1MonsterArt.Pose(dd1, foe.Family, pose), Drawn(foe.Family, pose));
        foreach (string burst in deeds.SelectMany(deed => new[] { deed.Burst, deed.Strike }).Append(art.Death).Distinct())
            if (Dd1MonsterArt.Burst(dd1, foe.Family, burst) is { } file) SpineFigure.Ask(file);
        if (foe.Shapes.Count > 0 && Dd1MonsterArt.Burst(dd1, "formless", "formless_mutate") is { } mutation) SpineFigure.Ask(mutation);
        // Whoever may come into the fight later is there at once then.
        foreach (string later in foe.Calls.Select(monster => Core.Expedition.Dd1Bestiary.Split(monster).Family).Distinct())
            SpineFigure.Ask(Dd1MonsterArt.Pose(dd1, later, "combat"), Drawn(later, "combat"));
        if (foe.Next != null) SpineFigure.Ask(Dd1MonsterArt.Pose(dd1, foe.Family, Grows));
        if (foe.Full == null) return;
        string full = Core.Expedition.Dd1Bestiary.Split(foe.Full).Family;
        foreach (string pose in new[] { "combat", "defend", "release" }) SpineFigure.Ask(Dd1MonsterArt.Pose(dd1, full, pose), Drawn(full, pose));
        if (Dd1MonsterArt.Burst(dd1, full, Taken) is { } holds) SpineFigure.Ask(holds);
    }

    // It stands in this fight: what was not read before is read now, and its voice as well. The first peck comes as quickly as the last.
    private static void Arrives(Dd1Foe foe, Dd1MonsterArt art)
    {
        Ask(Session.Current.Dd1, foe, art);
        Voice(foe.Family, foe.Skills.Select(skill => skill.Dd1.Id).Concat(new[] { "vo_hurt", "vo_death", "vo_aggro" }));
        if (foe.Next != null) Voice(foe.Family, new[] { "kill_self", "damage" });
        if (foe.Full == null) return;
        string full = Core.Expedition.Dd1Bestiary.Split(foe.Full).Family;
        if (BossFigure.Stands(full)) Wardrobe.Lay(full);
        Voice(full, new[] { "vo_hurt", "vo_death", "vo_aggro", "vo_release", "capture_fade_in", "capture_fade_out", Inside });

        static void Voice(string family, IEnumerable<string> sounds) => Dd1Audio.Expect(sounds.Select(sound => Dd1Cries.Event(family, sound)));
    }

    private static void Fail(Exception e)
    {
        End();
        _failed = true;     // DD2's body is seen again: better a ghoul than nobody
        Plugin.Log.LogError("[drawn] DD2's bodies stand in the fight: " + e);
    }

    // The body goes on moving, and once DD2 shows it, the drawing is there. What the others' deeds put on it (blood, marks,
    // glows) is still seen; what comes out of it by its own is DD2's for another creature.
    private static void Undress(One one)
    {
        if (Time.unscaledTime < one.NextLook) return;
        one.NextLook = Time.unscaledTime + .1f;
        bool own = Time.unscaledTime - one.Came < NativeEffects || one.Skill != null && one.Pose != "defend" && one.Age < StrikeSeconds;
        bool there = false;
        foreach (var part in one.Actor.GetComponentsInChildren<Renderer>(true))
        {
            bool body = part is SkinnedMeshRenderer or MeshRenderer;
            there |= body && part.enabled && part.gameObject.activeInHierarchy;
            if (one.Hidden.ContainsKey(part) || !(body || own)) continue;
            one.Hidden[part] = part.forceRenderingOff;
            part.forceRenderingOff = true;
        }
        one.There = there;
        if (!there || one.Called || Dd1FoeLooks.Lit <= .1f) return;      // whoever comes out of the dark calls when he is seen
        one.Called = true;
        Dd1Cries.Comes(one.Foe);
    }

    private const string Inside = "captor_full_action";

    /// <summary>A turn has gone by for whoever sits in there.</summary>
    internal static void Simmers(Dd1Foe pot) => Dd1Audio.Play(Dd1Cries.Event(pot.Family, Inside));

    /// <summary>A foe holds a hero where they stand: DD1 draws what holds them over them.</summary>
    internal static void Holds(uint foe, uint hero)
    {
        if (_failed || Session.Current?.Dd1 is not { } dd1 || !Standing.TryGetValue(foe, out var one) || Dd2Figures.Fighting.FirstOrDefault(f => f != null && f.GetActorGuid() == hero) is not { } on) return;
        string family = one.Foe.Full == null ? one.Foe.Family : Core.Expedition.Dd1Bestiary.Split(one.Foe.Full).Family;
        if (Dd1MonsterArt.Burst(dd1, family, Taken) is not { } file || SpineFigure.Of(file.Folder, file.Stem) is not { Skeleton: { } skeleton } film) return;
        (string, float) Clip(string part) => skeleton.Animations.FirstOrDefault(a => a.Name == Taken + part) is { } clip ? (clip.Name, clip.Duration) : (null, 0f);
        if (Holding.TryGetValue(hero, out var old)) old.Sheet.Release();
        Holding[hero] = new Hold { Film = film, Family = family, Comes = Clip("_fade_in"), Stays = Clip("_loop"), Goes = Clip("_fade_out"), On = on, At = on.transform.position, Since = Time.unscaledTime };
        Dd1Audio.Play(Dd1Cries.Event(family, "capture_fade_in"));
    }

    private const string Taken = "capture_target";

    internal static void LetsGo(uint hero)
    {
        if (!Holding.TryGetValue(hero, out var hold) || hold.Left != null) return;
        hold.Left = Time.unscaledTime;
        Dd1Audio.Play(Dd1Cries.Event(hold.Family, "capture_fade_out"));
    }

    // Before whoever it comes upon: at the same place and as large on the picture, but nearer than any body.
    private static void Before(Camera camera, ref Vector3 at, ref float size)
    {
        const float before = 2.6f;
        Vector3 eye = camera.transform.position, from = at - eye;
        float deep = Mathf.Max(.1f, Vector3.Dot(from, camera.transform.forward)), nearer = Mathf.Max(camera.nearClipPlane * 1.6f, deep - before) / deep;
        (at, size) = (eye + from * nearer, size * nearer);
    }

    // The same the other way round: behind whoever stands there, so that they are seen before it.
    private static void Behind(Camera camera, ref Vector3 at, ref float size)
    {
        const float behind = 1.8f;
        Vector3 eye = camera.transform.position, from = at - eye;
        float deep = Mathf.Max(.1f, Vector3.Dot(from, camera.transform.forward)), farther = (deep + behind) / deep;
        (at, size) = (eye + from * farther, size * farther);
    }

    // Where it stands. In the close-up that is where DD2 puts it, also while it falls. DD2 takes the body of the dead off the field in the middle of that:
    // the figure goes home with the others then, and lies down in its own place.
    private static void Stand(One one)
    {
        bool near = FightCloseUp.Holds(one.Actor);
        if (one.Actor != null && (!one.Falls || one.Rests || near))
        {
            one.Feet = one.Actor.transform.position;
            one.Way = FightCloseUp.Of(one.Actor);
            float was = one.Near;
            one.Near = near && one.Way is { Goes: true } ? FightCloseUp.Share : 0f;
            if (one.Near > 0f) one.Aside = was > 0f ? Mathf.MoveTowards(one.Aside, Away(one), Time.unscaledDeltaTime * 3f) : Away(one);
        }
        else if (one.Near > 0f)
        {
            one.Near = Mathf.Min(one.Near, FightCloseUp.Share);
            one.Feet = Vector3.Lerp(one.Way.Row, one.Way.Near, one.Near);
        }
    }

    // DD2's close-up has room for one rank on either side. Whoever holds his arms out before him would have them in the face of whoever strikes him, and a claw
    // that is meant for a breast would go over the shoulder: he stands as much farther away as he reaches too far.
    private static float Away(One one) => one.Boss is not { Lives: true, HasBones: true } boss ? 0f
        : Mathf.Clamp(boss.Room(one.Pose).Reach - FightCloseUp.Room(one.Actor) - (one.Touches ? .15f : -.25f), 0f, one.Touches ? 1.1f : .8f);

    private static (float Reach, float Behind, float High) Room(One one) => one.Boss.Room(one.Falls ? "death" : one.Pose);

    private static float High(One one) => Lives(one) ? Room(one).High : one.Film == null ? 0f : Mathf.Min(Tallest, one.Film.High * one.Size);

    /// <summary>Who of them DD2's camera has gone in on: where they stand, how high they have been since, and how far they went to the side away from the heroes.</summary>
    internal static IEnumerable<(Vector3 Feet, float High, float Behind)> InCloseUp()
    {
        foreach (var one in Standing.Values)
        {
            bool near = FightCloseUp.Holds(one.Actor);
            if (!near && !(one.Near > 0f))
            {
                one.Tall = one.Wide = 0f;
                continue;
            }
            (one.Tall, one.Wide) = (Mathf.Max(one.Tall, High(one)), Mathf.Max(one.Wide, Lives(one) ? Room(one).Behind : .9f));
            float share = near ? FightCloseUp.Share : Mathf.Min(one.Near, FightCloseUp.Share);
            yield return (near ? one.Actor.transform.position : Vector3.Lerp(one.Way.Row, one.Way.Near, share), one.Tall, one.Wide + one.Aside * share);
        }
    }

    /// <summary>Where a blow meets one of them, and how far its body reaches from there to either side.</summary>
    internal static (Vector3 At, float Half)? Chest(CombatActorBhv actor, Vector3 right)
    {
        if (Of(actor) is not { } one) return null;
        Stand(one);
        float high = High(one);
        return (actor.transform.position + Vector3.up * Mathf.Clamp(high * .45f, .4f, 1.4f) + right * (one.Foe.Body.Back + (one.Boss?.Back ?? 0f) + one.Aside * one.Near), Mathf.Clamp(high * .17f, .25f, .5f));
    }

    /// <summary>The middle of a figure's upper edge, or null where DD1's drawing does not stand.</summary>
    internal static Vector3? Top(uint guid) => Standing.TryGetValue(guid, out var one) && one.Film != null ? one.Feet + Vector3.up * (one.Film.High * one.Size) : null;

    // ---- What DD2's fight tells ----

    private static One Of(CombatActorBhv actor) => actor != null && actor.ActorInstance != null && Standing.TryGetValue(actor.GetActorGuid(), out var one) ? one : null;

    private static void OnSkill(EventCombatSkillPresentation e)
    {
        if (e.m_SkillPresentationData is not { } data || !Standing.TryGetValue(data.PerformerGuid, out var one) || one.Falls) return;
        var skill = one.Foe.Skills.FirstOrDefault(s => s.Ways.Any(w => w.Id == data.SkillId));
        if (skill == null || one.Skill == skill.Dd1.Id && one.Let == null && one.Age < (Lives(one) ? BossLife.Longest : StrikeSeconds)) return;       // DD2 tells some of them twice
        var deed = one.Art.Of(skill.Dd1.Id);
        one.Skill = skill.Dd1.Id;
        one.Touches = !skill.Dd1.Ranged && !skill.Dd1.Friendly;
        one.Reach = one.Touches ? Lunge : 0f;
        Show(one, deed?.Pose ?? "combat", loop: false);
        one.Flies = skill.Dd1.Id == "escape";
        bool missed = data.SkillResults is { Count: > 0 } results && results.All(result => result is { IsHit: false });
        Dd1Audio.Play(Dd1Cries.Event(one.Foe.Family, missed ? one.Skill + "_miss" : one.Skill));
        Blow(one.Foe.Family, deed?.Burst, one.Actor, one.Feet, one.Size, caster: one.Boss, back: one.Boss?.Back ?? 0f, by: one);
    }

    private static void OnStruck(EventCombatPresentationSkillTarget e)
    {
        bool hit = e.m_CombatResult is not { IsHit: false };
        if (hit && Standing.TryGetValue(e.m_PerformerGuid, out var one) && one.Skill != null && e.m_Actor != null && one.Art.Of(one.Skill) is { } deed)
            Blow(one.Foe.Family, deed.Strike, e.m_Actor, e.m_Actor.transform.position, SpineFigure.Unit, deed.Height * HeroHeight);
        if (e.m_CombatResult is { IsFriendly: true } || e.m_Actor == null || e.m_Actor.GetActorGuid() == e.m_PerformerGuid) return;       // a friend's help hurts nobody
        var result = e.m_CombatResult;
        Strike(e.m_Actor, result?.m_SkillId, hit, result is { IsCrit: true }, result is { IsKill: true }, result is { IsBlocked: true }, result?.HealthDamagePercent ?? 0f);
    }

    /// <summary>A skill of the party's has come down on one that stands here, or has missed it.</summary>
    /// <param name="share">The part of its whole life the blow took.</param>
    internal static void Strike(CombatActorBhv on, string skill, bool hit, bool crit, bool kill, bool blocked, float share)
    {
        if (Of(on) is not { Flies: false } struck) return;
        // DD2 tells of a death before it tells of the blow: that one still throws them.
        bool dies = struck.Falls && !struck.Rests && struck.Age < .1f;
        if (struck.Falls && !dies) return;
        if (!dies)
        {
            Show(struck, "defend", loop: false);
            (struck.Missed, struck.Touches) = (!hit, false);
        }
        if (!hit) return;
        var kind = BlowRules.Of(skill).Kind;
        struck.Boss?.Struck(Time.unscaledTime + BlowRules.Reaches(kind), kind == BlowKind.None ? BlowKind.Force : kind, share, crit, blocked, kill);
        if (!dies) Dd1Audio.Play(Dd1Cries.Event(struck.Foe.Family, "vo_hurt"));
    }

    private static void OnDeath(EventCombatActorDeath e)
    {
        if (Of(e.m_combatActor) is not { } one || one.Foe.Next != null) return;       // that one is not dead yet
        if (one.Rests) Crumble(one);
        else Fall(one);
    }

    private static void Fall(One one, bool dies = true)
    {
        if (one.Falls) return;
        one.Falls = true;
        if (one.Flies) return;                                    // it is not dead, it has had enough
        one.Touches = false;
        if (one.Foe.Empty != null)
        {
            bool both = Pose(one.Foe.Family, "release") is { Skeleton: { } bones } && bones.Animations.Any(clip => clip.Name == "death");
            Show(one, "release", loop: false, clip: both && dies ? "death" : null);
            Dd1Audio.Play(Dd1Cries.Event(one.Foe.Family, both && !dies ? "vo_release" : "vo_death"));
            return;
        }
        Show(one, "defend", loop: false, clip: "death");
        Dd1Audio.Play(Dd1Cries.Event(one.Foe.Family, "vo_death"));
        Blow(one.Foe.Family, one.Art.Death, null, one.Feet, one.Size, back: one.Boss?.Back ?? 0f, by: one);
    }

    // A corpse is struck once more, or lies there no longer.
    private static void Crumble(One one)
    {
        (one.Rests, one.Lies) = (false, false);
        Show(one, "dead", loop: false, clip: "death");
    }

    private static bool Show(One one, string pose, bool loop, string clip = null)
    {
        if (Pose(one.Foe.Family, pose) is not { } film) return false;
        (one.Film, one.Pose, one.Clip, one.Loop, one.Since) = (film, pose, clip ?? pose, loop, Time.unscaledTime);
        (one.Let, one.Missed) = (null, false);
        if (!loop) one.Winds = null;
        return true;
    }

    private static void Blow(string family, string burst, CombatActorBhv on, Vector3 at, float size, float height = 0f, BossFigure caster = null, float back = 0f, One by = null)
    {
        if (Session.Current?.Dd1 is not { } dd1 || Dd1MonsterArt.Burst(dd1, family, burst) is not { } file
            || SpineFigure.Of(file.Folder, file.Stem) is not { Skeleton: { } skeleton } film || skeleton.Animations.FirstOrDefault() is not { } clip) return;
        Bursts.Add(new Burst { Film = film, Clip = clip.Name, Length = clip.Duration, On = on, By = by, At = at, Since = Time.unscaledTime, Height = height, Size = size, Back = back,
            Caster = WitchModel.CasterEffect(family, burst) ? caster : null });
    }

    // ---- The picture ----

    private static SpineFigure.Film Pose(string family, string pose)
    {
        if (Session.Current?.Dd1 is not { } dd1) return null;
        var (folder, stem) = Dd1MonsterArt.Pose(dd1, family, pose);
        return SpineFigure.Of(folder, stem);
    }

    /// <summary>Draws them all for one of the fight's cameras.</summary>
    internal static void Draw(Camera camera, int layer)
    {
        if (_failed || Standing.Count == 0) return;
        try
        {
            foreach (var one in Standing.Values) Draw(one, camera, layer);
            uint? free = null;
            // What belongs to somebody in the close-up is drawn by their own camera, or it would lie behind them.
            (Camera, int) Lens(bool near) => near && FightCloseUp.Lens is { } lens ? (lens, FightCloseUp.Layer) : (camera, layer);
            foreach (var one in Holding)
            {
                var hold = one.Value;
                float age = Time.unscaledTime - hold.Since, gone = Time.unscaledTime - hold.Left ?? 0f, size = SpineFigure.Unit;
                if (hold.Left != null && gone > hold.Goes.Length) { free = one.Key; continue; }
                if (hold.On != null) hold.At = hold.On.transform.position;
                var at = hold.At;
                Before(camera, ref at, ref size);
                var (clip, seconds) = hold.Left != null ? (hold.Goes.Name, gone) : age < hold.Comes.Length ? (hold.Comes.Name, age) : (hold.Stays.Name, age - hold.Comes.Length);
                var (by, on) = Lens(FightCloseUp.Of(hold.On) is { Goes: true });
                if (clip != null) hold.Sheet.Draw(hold.Film, clip, seconds, loop: clip == hold.Stays.Name, at, size, HeroLight.None, 1f, camera, on, nearer: 2, by: by);
            }
            if (free is { } let) { Holding[let].Sheet.Release(); Holding.Remove(let); }
            for (int i = Bursts.Count - 1; i >= 0; i--)
            {
                var burst = Bursts[i];
                float age = Time.unscaledTime - burst.Since;
                if (age > burst.Length) { burst.Sheet.Release(); Bursts.RemoveAt(i); continue; }
                if (burst.By != null) burst.At = burst.By.Feet;
                else if (burst.On != null) burst.At = burst.On.transform.position;
                float beside = burst.Back + (burst.By == null ? 0f : burst.By.Aside * burst.By.Near);
                var (at, size) = (burst.At + Vector3.up * burst.Height + Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized * beside, burst.Size);
                // DD1's skull covered whoever died, for they were gone behind it. A figure in 3D is seen falling, so there the skull stands behind it.
                bool behind = burst.By is { Falls: true, Boss: { Lives: true } };
                if (behind) Behind(camera, ref at, ref size);
                else Before(camera, ref at, ref size);
                var (by, on) = Lens(burst.By != null ? burst.By.Near > 0f : FightCloseUp.Of(burst.On) is { Goes: true });
                burst.Sheet.Draw(burst.Film, burst.Clip, age, loop: false, at, size, HeroLight.None, 1f, camera, on, nearer: behind ? 0 : 2,
                    witchCast: burst.Caster is { Lives: true }, by: by);
            }
        }
        catch (Exception e) { Fail(e); }
    }

    private static void Draw(One one, Camera camera, int layer)
    {
        Stand(one);
        float age = one.Age, lit = Dd1FoeLooks.Lit * (_asTheyWere || one.Boss is { HasBones: true } ? ByTheAltar : 1f) * FightCloseUp.Light(one.Near > 0f);     // measured beside DD2's heroes in all four regions: a finished figure wants the same everywhere
        var (by, on) = one.Near > 0f && FightCloseUp.Lens is { } lens ? (lens, FightCloseUp.Layer) : (camera, layer);
        if (one.Flies && !one.Falls && age > CrySeconds + FlightSeconds + 3f) one.Flies = false;      // DD2 has kept it: it is back
        if (!one.Falls && !one.Flies && !one.Loop && age > Over(one)) Show(one, "combat", loop: true);
        if (one.Flies && age > CrySeconds + FlightSeconds) return;
        if (one.Falls && !one.Rests && !one.Flies && age > Falls(one))
        {
            if (!one.Lies || !(one.Rests = Show(one, "dead", loop: true))) return;
        }
        one.Seen = Mathf.MoveTowards(one.Seen, one.There || one.Falls ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        if (ExpeditionViewStage.Instance is { } place)
            one.Light = HeroLight.Mix(one.Light, place.LightOnFigure(FightLight.ScreenX(one.Feet)), Mathf.Min(1f, Time.unscaledDeltaTime * 6f));
        var way = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
        float size = one.Pose == "mutate" && one.From > 0f ? Mathf.Lerp(one.From, one.Size, Mathf.SmoothStep(0f, 1f, one.Age / Mathf.Max(.1f, one.Turns))) : one.Size;
        var feet = one.Feet + way * (one.Foe.Body.Back + (one.Boss?.Back ?? 0f) + one.Aside * one.Near) + Stirs(one, way);
        if (one.Old != null)
        {
            if (one.Pose == "mutate" && (age < one.Old.LeavesFor || !one.Boss.Warm())
                && one.Old.Draw("leaves", one.Pose, one.Since, feet, one.Light, lit, one.Seen, by, on)) return;
            Wardrobe.Give(one.Was, one.Old);
            one.Old = null;
            if (one.Pose == "mutate") (one.Pose, one.Clip, one.Since, one.Turns) = ("arrives", "combat", Time.unscaledTime, one.Boss.ComesFor);
        }
        if (one.Boss != null && Shows(one, one.Pose))
        {
            var (action, pose, since) = Does(one);
            float seen = one.Falls ? one.Seen * Mathf.Clamp01((Falls(one) - one.Age) / (one.Boss.HasBones ? .5f : .2f)) : one.Seen;
            if (one.Boss.Draw(action, pose, since, feet, one.Light, lit, seen, by, on)) return;
            if (one.Boss.Coming && Time.unscaledTime - one.Came < WaitsForm) { one.Seen = 0f; return; }   // he steps out of the dark when he has been read
        }
        one.Sheet.Draw(one.Film, one.Clip, one.Age, one.Loop, feet, size, lit < 1f ? one.Light.Dimmed(lit) : one.Light, one.Seen, camera, on,
            nearer: one.Foe.Family == "nest" || one.Rests ? 0 : 1, stays: !one.Falls && !one.Flies, by: by);
    }

    // What a figure does now: the pose DD1 has for it, or what it winds up for.
    private static (string Action, string Pose, float Since) Does(One one)
    {
        string action = BossMotion.ActionFor(one.Pose, one.Falls);
        if (action == "hurt" && one.Missed) return ("dodge", one.Pose, one.Since);
        if (action != "idle" || one.Winds == null) return (action, one.Pose, one.Since);
        if (Time.unscaledTime < one.WindsUntil) return (one.Winds, one.WindsPose, one.WindsSince);
        one.Winds = null;
        return (action, one.Pose, one.Since);
    }

    private static float Falls(One one) => one.Boss is { Lives: true, Falls: { } seconds } ? seconds : FallSeconds;

    private static bool Lives(One one) => one.Boss is { Lives: true } && Shows(one, one.Pose);

    private static bool Shows(One one, string pose) => BossMotion.UsesMesh(pose) || one.Boss != null && one.Boss.Has(pose);

    // How long a pose is shown. A mesh stays in it until DD2's camera leaves, as DD2's own figures do, and has time to come back.
    private static float Over(One one)
    {
        if (one.Pose is "mutate" or "arrives") return one.Turns;
        if (!Lives(one)) return one.Pose == "defend" ? HurtSeconds : StrikeSeconds;
        if (one.Missed) return BossLife.Returns;
        return Mathf.Min(BossLife.Longest, one.Let is { } let ? Mathf.Max(let - one.Since, .55f) + BossLife.Returns : BossLife.Longest);
    }

    // DD1 holds a pose while its camera is close. Here the camera sees the whole fight, so the pose has some life of its own.
    private static Vector3 Stirs(One one, Vector3 right)
    {
        float age = one.Age;
        if (one.Flies)
        {
            float flight = Mathf.Clamp01((age - CrySeconds) / FlightSeconds);
            return Shiver(age, CrySeconds, .025f) + Vector3.up * (7f * flight * flight) + right * (2.6f * flight);
        }
        if (one.Falls || one.Loop || one.Pose is "mutate" or "arrives") return Vector3.zero;
        // A mesh bends and shudders by itself: only the step into the blow is left.
        if (Lives(one)) return one.Pose == "defend" || one.Boss.HasBones ? Vector3.zero : right * (-one.Reach * BossLife.Steps(age, one.Let is { } let ? Time.unscaledTime - Mathf.Max(let, one.Since + .55f) : null));
        if (one.Pose == "defend") return right * (.12f * Mathf.Exp(-age * 6f)) + Shiver(age, .25f, .03f);
        float reach = Mathf.Max(one.Reach, .08f);
        float lunge = age < .1f ? age / .1f : Mathf.Clamp01(1f - (age - .1f) / (StrikeSeconds - .1f));
        return right * (-reach * lunge * lunge) + (one.Reach > 0f ? Vector3.zero : Shiver(age, .6f, .018f));

        static Vector3 Shiver(float age, float seconds, float much) => age >= seconds ? Vector3.zero
            : Vector3.right * (Mathf.Sin(age * 83f) * much * (1f - age / seconds)) + Vector3.up * (Mathf.Sin(age * 59f) * much * .5f * (1f - age / seconds));
    }

    /// <summary>DD2 finds every sound of a figure by the path this gives. Nobody hears the body behind the drawing.</summary>
    [HarmonyPatch(typeof(AudioPathUtils), nameof(AudioPathUtils.MakeActorPrefix))]
    private static class Unheard
    {
        private static void Postfix(uint actorGuid, ref string __result)
        {
            if (Has(actorGuid)) __result = "event:/dd3/nobody/";
        }
    }
}
