using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Audio;
using Assets.Code.Combat;
using Assets.Code.Combat.Events;
using Assets.Code.Events;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD1 monsters DD2 has nothing like: the Shrieker and its nest. A body of DD2's stands in the fight for them, unseen and
/// unheard; DD1's own drawing stands where it stands, in the light of the place, with DD1's poses, bursts and voice.
/// </summary>
internal static class DrawnFoes
{
    private const float StrikeSeconds = 1.25f, HurtSeconds = .85f, FallSeconds = 1.8f;
    private const float CrySeconds = .95f, FlightSeconds = 1.1f;     // the Shrieker's farewell
    private const float NativeEffects = .8f;                         // what the body brings along itself is there by then
    private const float HeroHeight = 1.9f;

    private sealed class One
    {
        public Dd1Foe Foe;
        public Dd1MonsterArt Art;
        public CombatActorBhv Actor;
        public readonly SpineFigure Sheet = new();
        public readonly Dictionary<Renderer, bool> Hidden = new();
        public HeroLight Light = HeroLight.None;
        public Vector3 Feet;
        public SpineFigure.Film Film;
        public string Pose = "combat", Clip = "combat", Skill;
        public float Since, Came, NextLook, Seen;
        public bool Loop = true, There, Falls, Flies;

        public float Age => Time.unscaledTime - Since;
    }

    private sealed class Burst
    {
        public SpineFigure.Film Film;
        public string Clip;
        public readonly SpineFigure Sheet = new();
        public CombatActorBhv On;
        public Vector3 At;
        public float Since, Length, Height;
    }

    private static readonly Dictionary<uint, One> Standing = new();
    private static readonly List<Burst> Bursts = new();
    private static readonly Queue<(string Folder, string Stem)> Ahead = new();
    private static bool _listens, _failed, _stumbled;

    internal static bool Has(uint guid) => Standing.ContainsKey(guid);

    private static string Voice(string family, string what) => $"/char/enemy/{family}_{what}";

    /// <summary>Every frame of a fight: whoever has come steps out of DD2's body.</summary>
    internal static void Tick(List<CombatActorBhv> fighters)
    {
        if (_failed) return;
        try
        {
            foreach (var fighter in fighters)
            {
                uint guid = fighter == null || fighter.ActorInstance == null ? 0u : fighter.GetActorGuid();
                if (guid == 0u || Standing.TryGetValue(guid, out var known) && known.Actor == fighter
                    || Dd1FoeClasses.Of(fighter.ActorInstance.ActorDataId) is not { Body.Drawn: true } foe) continue;
                if (known != null) { known.Actor = fighter; continue; }
                char tier = Core.Expedition.Dd1Bestiary.Split(foe.Monster).Tier;
                if (Dd1MonsterArt.Read(Session.Current?.Dd1, foe.Family, tier) is not { } art || Pose(foe.Family, "combat") is not { } film) continue;
                Standing[guid] = new One { Foe = foe, Art = art, Actor = fighter, Film = film, Came = Time.unscaledTime, Since = Time.unscaledTime };
                Plugin.Log.LogInfo($"[drawn] {foe.Monster} stands as DD1 drew it");
                Listen();
                Expect(foe, art);
            }
            foreach (var one in Standing.Values)
                if (one.Actor != null) Undress(one);
            if (Ahead.Count > 0 && Ahead.Dequeue() is var next) SpineFigure.Of(next.Folder, next.Stem);
        }
        catch (Exception e) { Fail(e); }
    }

    internal static void End()
    {
        foreach (var one in Standing.Values)
        {
            foreach (var part in one.Hidden) if (part.Key != null) part.Key.forceRenderingOff = part.Value;
            one.Sheet.Release();
        }
        foreach (var burst in Bursts) burst.Sheet.Release();
        Standing.Clear();
        Bursts.Clear();
        Ahead.Clear();
        _failed = false;
        if (!_listens) return;
        EventManager.RemoveListener<EventCombatSkillPresentation>(HearSkill);
        EventManager.RemoveListener<EventCombatPresentationSkillTarget>(HearBlow);
        EventManager.RemoveListener<EventCombatActorDeath>(HearDeath);
        _listens = _stumbled = false;
    }

    private static void Listen()
    {
        if (_listens) return;
        EventManager.AddListener<EventCombatSkillPresentation>(HearSkill);
        EventManager.AddListener<EventCombatPresentationSkillTarget>(HearBlow);
        EventManager.AddListener<EventCombatActorDeath>(HearDeath);
        _listens = true;
    }

    private static void HearSkill(EventCombatSkillPresentation e) => Hear(() => OnSkill(e));
    private static void HearBlow(EventCombatPresentationSkillTarget e) => Hear(() => OnStruck(e));
    private static void HearDeath(EventCombatActorDeath e) => Hear(() => OnDeath(e));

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

    // One pose or burst a frame, and its voice in the background: the first peck comes as quickly as the last.
    private static void Expect(Dd1Foe foe, Dd1MonsterArt art)
    {
        var deeds = foe.Skills.Select(skill => art.Of(skill.Dd1.Id)).Where(deed => deed != null).ToList();
        foreach (string pose in deeds.Select(deed => deed.Pose).Append("defend").Distinct())
            if (pose != null) Ahead.Enqueue(Dd1MonsterArt.Pose(Session.Current.Dd1, foe.Family, pose));
        foreach (string burst in deeds.SelectMany(deed => new[] { deed.Burst, deed.Strike }).Append(art.Death).Distinct())
            if (Dd1MonsterArt.Burst(Session.Current.Dd1, foe.Family, burst) is { } file) Ahead.Enqueue(file);
        Dd1Audio.Expect(foe.Skills.Select(skill => skill.Dd1.Id).Concat(new[] { "vo_hurt", "vo_death", "vo_aggro" }).Select(sound => Voice(foe.Family, sound)));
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
        if (there && !one.There && one.Seen == 0f) Dd1Audio.Play(Voice(one.Foe.Family, "vo_aggro"));
        one.There = there;
    }

    // ---- What DD2's fight tells ----

    private static One Of(CombatActorBhv actor) => actor != null && actor.ActorInstance != null && Standing.TryGetValue(actor.GetActorGuid(), out var one) ? one : null;

    private static void OnSkill(EventCombatSkillPresentation e)
    {
        if (e.m_SkillPresentationData is not { } data || !Standing.TryGetValue(data.PerformerGuid, out var one) || one.Falls) return;
        var skill = one.Foe.Skills.FirstOrDefault(s => s.Ways.Any(w => w.Id == data.SkillId));
        if (skill == null || one.Skill == skill.Dd1.Id && one.Age < StrikeSeconds) return;       // DD2 tells some of them twice
        var deed = one.Art.Of(skill.Dd1.Id);
        one.Skill = skill.Dd1.Id;
        Show(one, deed?.Pose ?? "combat", loop: false);
        one.Flies = skill.Dd1.Id == "escape";
        bool missed = data.SkillResults is { Count: > 0 } results && results.All(result => result is { IsHit: false });
        Dd1Audio.Play(Voice(one.Foe.Family, missed ? one.Skill + "_miss" : one.Skill));
        Blow(one.Foe.Family, deed?.Burst, one.Actor, one.Feet);
    }

    private static void OnStruck(EventCombatPresentationSkillTarget e)
    {
        bool hit = e.m_CombatResult is not { IsHit: false };
        if (hit && Standing.TryGetValue(e.m_PerformerGuid, out var one) && one.Skill != null && e.m_Actor != null && one.Art.Of(one.Skill) is { } deed)
            Blow(one.Foe.Family, deed.Strike, e.m_Actor, e.m_Actor.transform.position, deed.Height * HeroHeight);
        if (Of(e.m_Actor) is not { Falls: false, Flies: false } struck || struck.Actor.GetActorGuid() == e.m_PerformerGuid) return;
        Show(struck, "defend", loop: false);
        if (hit) Dd1Audio.Play(Voice(struck.Foe.Family, "vo_hurt"));
    }

    private static void OnDeath(EventCombatActorDeath e)
    {
        if (Of(e.m_combatActor) is not { Falls: false } one) return;
        one.Falls = true;
        if (one.Flies) return;                                    // it is not dead, it has had enough
        Show(one, "defend", loop: false, clip: "death");
        Dd1Audio.Play(Voice(one.Foe.Family, "vo_death"));
        Blow(one.Foe.Family, one.Art.Death, null, one.Feet);
    }

    private static void Show(One one, string pose, bool loop, string clip = null)
    {
        if (Pose(one.Foe.Family, pose) is not { } film) return;
        (one.Film, one.Pose, one.Clip, one.Loop, one.Since) = (film, pose, clip ?? pose, loop, Time.unscaledTime);
    }

    private static void Blow(string family, string burst, CombatActorBhv on, Vector3 at, float height = 0f)
    {
        if (Session.Current?.Dd1 is not { } dd1 || Dd1MonsterArt.Burst(dd1, family, burst) is not { } file
            || SpineFigure.Of(file.Folder, file.Stem) is not { Skeleton: { } skeleton } film || skeleton.Animations.FirstOrDefault() is not { } clip) return;
        Bursts.Add(new Burst { Film = film, Clip = clip.Name, Length = clip.Duration, On = on, At = at, Since = Time.unscaledTime, Height = height });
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
            for (int i = Bursts.Count - 1; i >= 0; i--)
            {
                var burst = Bursts[i];
                float age = Time.unscaledTime - burst.Since;
                if (age > burst.Length) { burst.Sheet.Release(); Bursts.RemoveAt(i); continue; }
                if (burst.On != null) burst.At = burst.On.transform.position;
                burst.Sheet.Draw(burst.Film, burst.Clip, age, loop: false, burst.At + Vector3.up * burst.Height, SpineFigure.Unit, HeroLight.None, 1f, camera, layer, nearer: 2);
            }
        }
        catch (Exception e) { Fail(e); }
    }

    private static void Draw(One one, Camera camera, int layer)
    {
        if (one.Actor != null && !one.Falls) one.Feet = one.Actor.transform.position;
        float age = one.Age;
        if (one.Flies && !one.Falls && age > CrySeconds + FlightSeconds + 3f) one.Flies = false;      // DD2 has kept it: it is back
        if (!one.Falls && !one.Flies && !one.Loop && age > (one.Pose == "defend" ? HurtSeconds : StrikeSeconds)) Show(one, "combat", loop: true);
        if (one.Falls && !one.Flies && age > FallSeconds || one.Flies && age > CrySeconds + FlightSeconds) return;
        one.Seen = Mathf.MoveTowards(one.Seen, one.There || one.Falls ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        if (ExpeditionViewStage.Instance is { } place)
            one.Light = HeroLight.Mix(one.Light, place.LightOnFigure(FightLight.ScreenX(one.Feet)), Mathf.Min(1f, Time.unscaledDeltaTime * 6f));
        var way = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
        one.Sheet.Draw(one.Film, one.Clip, one.Age, one.Loop, one.Feet + way * one.Foe.Body.Back + Stirs(one, way), SpineFigure.Unit * one.Foe.Body.Scale,
            one.Light, one.Seen, camera, layer, nearer: one.Foe.Family == "nest" ? 0 : 1);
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
        if (one.Falls || one.Loop) return Vector3.zero;
        if (one.Pose == "defend") return right * (.12f * Mathf.Exp(-age * 6f)) + Shiver(age, .25f, .03f);
        float reach = one.Pose == "attack_peck" ? .55f : .08f;
        float lunge = age < .1f ? age / .1f : Mathf.Clamp01(1f - (age - .1f) / (StrikeSeconds - .1f));
        return right * (-reach * lunge * lunge) + (one.Pose == "attack_peck" ? Vector3.zero : Shiver(age, .6f, .018f));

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
