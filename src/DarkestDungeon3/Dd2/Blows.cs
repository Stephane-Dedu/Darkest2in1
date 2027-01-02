using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Combat;
using Assets.Code.Combat.Events;
using Assets.Code.Events;
using Assets.Code.Skill;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// What is seen of a hero's blow. DD2 lands a blow with a cut of its camera: in the first frame the hero still winds up and the target is
/// already hurt. Here the target stands as it stood until the weapon, the ball or what is thrown is there; both hold still for a breath,
/// and the body goes the way the weapon went (Core's BlowRules, which knows every skill). A hit leaves its mark, a blocked one throws
/// sparks, a shot that misses goes into the wall.
/// </summary>
internal static class Blows
{
    private const float Step = 1f / 40f;         // DD2's first frame of a skill is a long one: it must not swallow the blow
    private const float Over = .9f, LongestStep = .45f;
    private const int MostLooks = 28;
    private const float Behind = 1.08f;          // so many times as far away as the fighters, and it is behind them all

    private sealed class Hit
    {
        public Stand On;
        public bool Lands, Crit, Kill, Blocked, Done;
        public float Share, At = float.MaxValue, Stands, Units, Degrees, Let = float.MaxValue;       // Let: when DD2 lets go of the hurt
        public Reeling Reeling;
        public MarkKind[] Marks;
        public Vector3 Aim;
        public WallSpot? Wall;       // what a shot that misses flies into
        public int Tried, Round = 4;                     // places looked at; how much of the best one's surroundings is wall
    }

    private sealed class Swing
    {
        public Stand By;
        public Blow Blow;
        public BlowKind Kind => Blow.Kind;
        public string Skill;
        public int Frame;
        public float Clock = -1f, Side = 1f;
        public bool Fired;
        public float Meets = .8f, Step;          // where on its way the blade is in the body, and how far he steps in for it
        public Vector3 Way;                      // across the picture, from the striker to the struck
        public readonly List<Hit> Hits = new();
        public readonly List<Vector3> Path = new();
        public float Spin = 1f;                  // which way round an edge turns whom it strikes

        /// <summary>When the last of them has come to rest and stands as DD2 has him.</summary>
        public float Ends => Hits.Where(hit => hit.Lands && hit.At < float.MaxValue && hit.On.Bends)
            .Select(hit => hit.Kill ? hit.At + hit.Stands + hit.Reeling.Ends : Mathf.Min(hit.Let, Reeling.Longest) + Reeling.Takes).DefaultIfEmpty(0f).Max();
    }

    // Somebody who moves without a hero's swing: a blow has missed them, and they step out of its line; or a monster strikes them, which DD2 leads.
    private sealed class Lone
    {
        public Stand On;
        public Vector3? From;                // where the monster stands that has struck them
        public float Clock = -1f, Begins, Wide, Stands, Let = float.MaxValue;
        public IBodyMove Move;               // none: it is pushed aside as one piece
        /// <summary>When they are home, and DD2 may have them as soon as it lets go.</summary>
        public float Home => From == null ? Begins + BlowRules.SidestepEnds : Begins;
        public float Ends => Move == null ? Home : Mathf.Max(Let, Home) + Reeling.Takes;
    }

    private static readonly Dictionary<CombatActorBhv, Stand> Stands = new();
    private static readonly List<Swing> Swings = new();
    private static readonly List<Lone> Loners = new();
    private static readonly List<(CombatActorBhv On, MarkKind Mark, float Since)> Stains = new();
    private static readonly Flecks Air = new();
    private static readonly List<Vector3> Points = new();
    private static Mesh _pose;
    private static readonly List<SkinnedMeshRenderer> Bodies = new();   // of this fight, those who take marks first
    private static float _looked;
    private static bool _listens, _failed, _expected;

    /// <summary>Every frame of a fight, before DD2 poses anybody.</summary>
    internal static void Tick()
    {
        foreach (var stand in Stands.Values) stand.Restore();
        if (_listens || _failed || !Plugin.BlowsOn.Value) return;
        EventManager.AddListener<EventCombatPresentationSkillTarget>(Hear);
        EventManager.AddListener<EventCombatActorDeath>(HearDeath);
        _listens = true;
    }

    internal static void End()
    {
        foreach (var stand in Stands.Values) stand.Restore();
        Stands.Clear();
        Swings.Clear();
        Loners.Clear();
        Stains.Clear();
        Air.Clear();
        Bodies.Clear();
        _looked = 0f;
        BodyMarks.End();
        ExpeditionViewStage.Instance?.Heal();
        _failed = _expected = false;
        if (!_listens) return;
        EventManager.RemoveListener<EventCombatPresentationSkillTarget>(Hear);
        EventManager.RemoveListener<EventCombatActorDeath>(HearDeath);
        _listens = false;
    }

    private static void Fail(Exception e)
    {
        End();
        _failed = true;      // DD2's own fight goes on as it always did
        Plugin.Log.LogError("[blows] off for this fight: " + e);
    }

    private static Stand Of(CombatActorBhv actor)
    {
        if (!Stands.TryGetValue(actor, out var stand)) Stands[actor] = stand = new Stand(actor);
        return stand;
    }

    // ---- What DD2's fight tells ----

    private static void Hear(EventCombatPresentationSkillTarget e)
    {
        if (_failed || e.m_CombatResult is not { IsFriendly: false, IsSelfTargeting: false } result || e.m_Actor == null || e.m_Actor.GetActorGuid() == e.m_PerformerGuid) return;
        try
        {
            var by = Dd2Figures.InFight.FirstOrDefault(fighter => fighter != null && fighter.ActorInstance != null && fighter.GetActorGuid() == e.m_PerformerGuid);
            Strike(by, e.m_Actor, result.m_SkillId, result.IsHit, result.IsCrit, result.IsKill, result.IsBlocked, result.HealthDamagePercent, Adds(result, "burn"), Adds(result, "blight"));
        }
        catch (Exception x) { Fail(x); }
    }

    private static bool Adds(SkillCalculation.ActorResult result, string harm) => result.IsHit && result.m_AppliedEffectsOutputContainer != null
        && result.m_AppliedEffectsOutputContainer.Outputs.Any(output => output.EffectInstancesToApply.Any(effect =>
            effect.DotAddAmount > 0 && effect.EffectDefinition.m_DotAddId?.IndexOf(harm, StringComparison.Ordinal) >= 0));

    private static void HearDeath(EventCombatActorDeath e) => BodyMarks.Dies(e.m_combatActor);

    /// <summary>One result of a skill: DD2 has just hurt the target.</summary>
    /// <param name="share">The part of its whole life the blow took.</param>
    internal static void Strike(CombatActorBhv by, CombatActorBhv on, string skill, bool hit, bool crit, bool kill, bool blocked, float share, bool burns, bool blights)
    {
        var blow = by == null ? default : BlowRules.Of(skill);
        var kind = blow.Kind;
        if (!hit)
        {
            var gone = Of(on);
            if (gone.Frame != Time.frameCount) gone.Remember();
            var miss = new Lone { On = gone, Begins = BlowRules.Flies(kind) ? BlowRules.Levels * .6f : 0f, Wide = BlowRules.Sidestep(Tall(on)) };
            if (gone.Bends) miss.Move = new Sidestepping(miss.Wide / gone.Size, gone.Walks);
            Loners.Add(miss);
            gone.Owner = miss;
        }
        if (kind == BlowKind.None)
        {
            // Whoever sets a body on fire or poisons it, it shows.
            if (hit && burns) Stains.Add((on, MarkKind.Burn, Time.time));
            if (hit && blights) Stains.Add((on, MarkKind.Blight, Time.time));
            if (hit && !kill && by != null && IsMonster(by) && !IsMonster(on)) Suffer(by, on, skill, share, crit, blocked);
            return;
        }
        var swing = Swings.LastOrDefault(s => s.By.Actor == by && s.Frame == Time.frameCount && s.Skill == skill);
        if (swing == null)
        {
            Swings.Add(swing = new Swing { By = Of(by), Blow = blow, Skill = skill, Frame = Time.frameCount });
            swing.By.Remember();
            swing.By.Owner = swing;
        }
        var struck = Of(on);
        if (struck.Frame != Time.frameCount) struck.Remember();
        var (units, degrees) = BlowRules.Throw(kind, share, crit, blocked);
        var one = new Hit { On = struck, Lands = hit, Crit = crit, Kill = kill, Blocked = blocked, Share = share, Stands = BlowRules.Stands(kind, crit, kill), Units = units,
            Degrees = degrees, Reeling = new Reeling(kind, share, crit, blocked, struck.Walks, kill), Marks = BlowRules.Marks(blow, burns, blights, hurts: share > 0f).ToArray() };
        swing.Hits.Add(one);
        if (hit) struck.Owner = one;
    }

    private static bool IsMonster(CombatActorBhv fighter) => fighter.ActorInstance != null && fighter.ActorInstance.TeamIndex != BattleTeams.HERO_TEAM_INDEX;

    // A monster has struck one of the party. Its blow is DD2's; whoever takes it reels as the monsters do.
    private static void Suffer(CombatActorBhv by, CombatActorBhv on, string skill, float share, bool crit, bool blocked)
    {
        var struck = Of(on);
        if (struck.Frame != Time.frameCount || !struck.Bends) return;       // DD2 has no hurt for this one (Braces)
        var kind = BlowRules.OfMonster(Dd1FoeClasses.Of(by.ActorInstance.ActorDataId)?.Skills.FirstOrDefault(one => one.Ways.Any(way => way.Id == skill))?.Dd1.Id ?? skill);
        // DD2 shows the monster's weapon in its first frame already: half the time of a hero's swing is enough.
        var hurt = new Lone { On = struck, From = by.transform.position, Begins = BlowRules.Reaches(kind) * .5f, Stands = BlowRules.Stands(kind, crit, false) * .7f, Move = new Reeling(kind, share, crit, blocked, struck.Walks) };
        Loners.Add(hurt);
        struck.Owner = hurt;
    }

    // ---- The blow ----

    /// <summary>After DD2 has moved everybody, before anything is drawn.</summary>
    internal static void Pose()
    {
        if (_failed) return;
        try
        {
            if (!_expected && _listens) { _expected = true; BodyMarks.Expect(); }
            if (Swings.Count == 0 && Loners.Count == 0 && Stains.Count == 0 && !Air.Any) { Study(); return; }
            var camera = Camera.main;
            if (camera == null) return;
            float step = Mathf.Min(Time.deltaTime, Step);
            Air.Tick(step);
            for (int i = Loners.Count - 1; i >= 0; i--)
            {
                var one = Loners[i];
                one.Clock = one.Clock < 0f ? 0f : one.Clock + step;
                if (one.Let == float.MaxValue && (one.On.LetGo >= 0f || one.Clock > Reeling.Longest)) one.Let = one.Clock;
                if (!one.On.There || one.Clock > one.Ends) Loners.RemoveAt(i);
                else if (one.On.Owner == one) Move(one, camera);
            }
            for (int i = 0; i < Swings.Count; i++)
            {
                var swing = Swings[i];
                bool begins = swing.Clock < 0f;
                swing.Clock = begins ? 0f : swing.Clock + step;
                if (!swing.By.There || swing.Clock > Mathf.Max(Over, swing.Ends)) { Swings.RemoveAt(i--); continue; }
                Act(swing, camera, begins, step);
            }
            for (int i = Stains.Count - 1; i >= 0; i--)
            {
                var (on, mark, since) = Stains[i];
                if (on != null && Time.time - since < .12f) continue;
                Stains.RemoveAt(i);
                if (on != null) Stain(on, mark, camera);
            }
        }
        catch (Exception e) { Fail(e); }
    }

    // While nobody strikes: how the skin of everybody here goes with the bones, a little in every other frame, so that no mark has to wait for it.
    private static void Study()
    {
        if (!_listens || (Time.frameCount & 1) != 0) return;
        if (Time.time - _looked > 1.5f)
        {
            _looked = Time.time;
            Bodies.Clear();
            foreach (var fighter in Dd2Figures.Fighting.Where(fighter => fighter.ActorInstance != null).OrderBy(fighter => fighter.ActorInstance.TeamIndex == BattleTeams.HERO_TEAM_INDEX ? 1 : 0))
                Bodies.AddRange(SeenBody.BodiesOf(fighter));
        }
        BodySkin.Prepare(Bodies);
    }

    private static void Act(Swing swing, Camera camera, bool begins, float step)
    {
        bool leads = swing.By.Owner == swing;
        if (leads) swing.By.Meet();
        foreach (var hit in swing.Hits)
            if (hit.Lands && hit.On.Owner == hit && hit.On.There) hit.On.Meet();
        if (begins) Aim(swing, camera);
        if (BlowRules.Flies(swing.Kind) && !swing.Fired)
        {
            foreach (var hit in swing.Hits)
                if (!hit.Lands && BlowRules.Scars(swing.Blow.Flies)) Seek(hit, swing.Way, camera, Mathf.CeilToInt(MostLooks * step / BlowRules.Levels));
            if (swing.Clock >= BlowRules.Levels) Shoot(swing, camera);
        }

        var first = swing.Hits.Where(hit => hit.Lands).OrderBy(hit => hit.At).FirstOrDefault();
        var ahead = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
        if (leads)
        {
            float at = first?.At ?? BlowRules.Swing, stands = first?.Stands ?? 0f;
            swing.By.Show(BlowRules.Strikes(swing.Kind, swing.Clock, at, stands, first != null, swing.Meets));
            if (swing.Step > 0f) swing.By.Push(swing.Way * (swing.Step * BlowRules.Steps(swing.Clock, at, stands)), 0f, ahead);
            if (swing.Kind == BlowKind.Shot)
            {
                float kick = BlowRules.Thrown(swing.Clock - BlowRules.Levels);
                swing.By.Push(swing.Way * (-.055f * kick), 2.4f * swing.Side * kick, ahead);
            }
        }
        foreach (var hit in swing.Hits)
        {
            float since = swing.Clock - hit.At;
            if (hit.Lands && hit.On.Owner == hit && hit.On.There)
            {
                if (hit.Let == float.MaxValue && (hit.On.LetGo >= 0f || swing.Clock > Reeling.Longest)) hit.Let = swing.Clock;
                if (hit.On.Bends) hit.On.Reel(hit.Reeling, since, hit.Stands, hit.Kill || hit.Let == float.MaxValue ? -1f : swing.Clock - hit.Let, swing.Way, swing.Spin);
                else
                {
                    hit.On.Show(BlowRules.Gives(since, hit.Stands));
                    float thrown = BlowRules.Thrown(since - hit.Stands);
                    hit.On.Push(swing.Way * (hit.Units * thrown + .013f * BlowRules.Shudders(since, hit.Stands)), -hit.Degrees * swing.Side * thrown, ahead);
                }
            }
            if (hit.Done || since < 0f) continue;
            hit.Done = true;
            Land(swing, hit, camera);
        }
    }

    private static void Move(Lone one, Camera camera)
    {
        float since = one.Clock - one.Begins, aside = BlowRules.Sidesteps(since);
        var ahead = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
        var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
        var stands = one.On.Actor.transform.position;
        one.On.Meet();
        if (one.Move != null)
        {
            // Nobody is given back to DD2 while he is still on his way home.
            float let = one.Let == float.MaxValue ? -1f : one.Clock - Mathf.Max(one.Let, one.Home);
            if (one.From is { } from)
            {
                float side = Vector3.Dot(stands - from, right) < 0f ? -1f : 1f;
                one.On.Reel(one.Move, since, one.Stands, let, right * side, side);
            }
            else one.On.Reel(one.Move, since, 0f, let, -ahead, Faces(stands, camera, right));
            return;
        }
        // Towards the player, turned to them, while the blow goes by behind.
        one.On.Show(since < BlowRules.SidestepEnds / 2f ? aside : 1f);
        one.On.Push(Vector3.zero, Faces(stands, camera, right) * Sidestepping.Faces * aside, Vector3.up);
        one.On.Push(ahead * (-one.Wide * aside), -7f * aside, right);
    }

    // The heroes stand on the left and look to the right.
    private static float Faces(Vector3 stands, Camera camera, Vector3 right) => Vector3.Dot(stands - camera.transform.position, right) < 0f ? 1f : -1f;

    private static float Tall(CombatActorBhv actor) => SeenBody.BodiesOf(actor).Select(body => body.bounds.size.y).DefaultIfEmpty(1.9f).Max();

    // Everybody still stands as before: where the weapon starts from, where it goes, and when it is there.
    private static void Aim(Swing swing, Camera camera)
    {
        var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
        var from = swing.By.Actor.transform.position;
        var towards = swing.Hits.Aggregate(Vector3.zero, (sum, hit) => sum + hit.On.Actor.transform.position - from);
        swing.Side = Vector3.Dot(towards, right) < 0f ? -1f : 1f;
        swing.Way = right * swing.Side;
        if (BlowRules.Flies(swing.Kind)) return;
        if (swing.Kind != BlowKind.Force) Follow(swing);
        foreach (var hit in swing.Hits)
        {
            hit.At = BlowRules.Swing;
            hit.Aim = Chest(hit.On.Actor);
        }
        if (swing.Path.Count < 3 || swing.Hits.FirstOrDefault(hit => hit.Lands) is not { } met) return;
        // The blade is in the body where its point comes nearest to it; what is missing is a step.
        int near = Nearest(swing, met.Aim);
        // It takes the shoulder it meets along with it, into the picture or out of it.
        float into = Vector3.Dot(swing.Path[Mathf.Min(near + 1, swing.Path.Count - 1)] - swing.Path[near - 1], Vector3.Cross(Vector3.up, -swing.Way));
        swing.Spin = into < 0f ? -1f : 1f;
        swing.Meets = Mathf.Clamp(near / (swing.Path.Count - 1f), .3f, .92f);
        float front = Vector3.Dot(met.Aim, swing.Way) - Half(met.On.Actor) * .55f;
        swing.Step = Mathf.Clamp(front - Vector3.Dot(swing.Path[near], swing.Way), 0f, LongestStep);
    }

    private static int Nearest(Swing swing, Vector3 to) => swing.Kind == BlowKind.Stab ? swing.Path.Count - 2
        : Enumerable.Range(1, swing.Path.Count - 2).OrderBy(i => (swing.Path[i] - to).sqrMagnitude).First();

    // A figure of our own stands there, and DD2's body in it is not seen.
    private static (Vector3 At, float Half)? Drawn(CombatActorBhv actor) =>
        Camera.main is { } camera ? DrawnFoes.Chest(actor, Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized) : null;

    private static float Half(CombatActorBhv actor) => Drawn(actor)?.Half / .55f ?? SeenBody.BodiesOf(actor).Select(body => body.bounds.extents.x).DefaultIfEmpty(.35f).Max();

    // The pistol points at them now: it fires. Or the arm is stretched out: the hand lets go.
    private static void Shoot(Swing swing, Camera camera)
    {
        swing.Fired = true;
        if (swing.By.Owner == swing) swing.By.Show(1f);
        var muzzle = swing.Kind == BlowKind.Shot ? Muzzle(swing) : Limb(swing, hands: true) is { } hand ? hand.position : swing.By.Actor.transform.position + Vector3.up * 1.25f + swing.Way * .45f;
        if (swing.Kind == BlowKind.Shot) Fire(muzzle, swing.Way);
        int balls = swing.Blow.Count;
        float apart = swing.Blow.Apart;
        foreach (var hit in swing.Hits)
        {
            var chest = Chest(hit.On.Actor);
            if (hit.Lands) hit.Aim = hit.Blocked && Shield(hit, swing.Way) is { } shield ? shield : chest + camera.transform.up * Roll(-.08f, .10f);
            else if (hit.Wall == null) hit.Aim = chest + swing.Way * 7f + camera.transform.up * Roll(.4f, 1.6f) + camera.transform.forward * 9f;
            float flies = BlowRules.Flies(Vector3.Distance(muzzle, hit.Aim), swing.Kind);
            hit.At = swing.Clock + flies;
            int number = Mathf.Max(1, Mathf.CeilToInt((float)balls / swing.Hits.Count));
            // A ball that misses goes by behind them: on the same line of the picture, only farther away.
            var from = hit.Lands ? muzzle : Vector3.LerpUnclamped(camera.transform.position, muzzle, Behind);
            for (int i = 0; i < number; i++)
                Send(swing.Blow.Flies, from, hit.Aim + camera.transform.up * (apart * Spread(i, number)) + swing.Way * (apart * .4f * Roll(-1f, 1f)), flies, swing.Side, behind: !hit.Lands);
        }
    }

    // Round a place on the page, as far as a scar reaches.
    private static readonly Vector2[] Round = { new(.016f, 0f), new(.011f, .020f), new(0f, .028f), new(-.011f, .020f), new(-.016f, 0f), new(-.011f, -.020f), new(0f, -.028f), new(.011f, -.020f) };

    // Where in the wall behind them a ball ends that misses. While the pistol comes up some places are looked at in every frame, for a look costs time;
    // the best is one with wall all round it. A pole or an edge is no wall.
    private static void Seek(Hit hit, Vector3 way, Camera camera, int looks)
    {
        if (ExpeditionViewStage.Instance is not { } place || !Dd1Backdrop.ShowsPartyScene) return;
        var chest = Chest(hit.On.Actor);
        for (; looks > 0 && hit.Tried < MostLooks && hit.Round < Round.Length; looks--)
        {
            int i = hit.Tried++;
            var beside = chest + way * Roll(.8f, 1.25f + .1f * i) + camera.transform.up * Roll(-.1f, .55f + .04f * i);
            if (FightCamera.PageBehind(camera, beside) is not { } page || place.WallAt(page) is not { } wall) continue;
            int round = 0;
            for (int k = 0; k < Round.Length && round + Round.Length - k > hit.Round; k++)
                if (place.WallAt(page + Round[k]) is { } next && Mathf.Abs(next.Away - wall.Away) < .05f) round++;
            if (round <= hit.Round) continue;
            (hit.Round, hit.Wall) = (round, wall);
            hit.Aim = FightCamera.BeforePage(camera, page, Mathf.Clamp(wall.Away, Behind, 1.7f));
        }
    }

    private static float Spread(int i, int number) => number <= 1 ? 0f : i / (number - 1f) - .5f + Roll(-.08f, .08f);

    private static Vector3 Chest(CombatActorBhv actor)
    {
        if (Drawn(actor) is { } drawn) return drawn.At;
        var bodies = SeenBody.BodiesOf(actor).ToList();
        if (bodies.Count == 0) return actor.transform.position + Vector3.up * 1.15f;
        var box = bodies[0].bounds;
        foreach (var body in bodies) box.Encapsulate(body.bounds);
        float floor = actor.transform.position.y;
        return new Vector3(box.center.x, floor + Mathf.Max(.3f, box.max.y - floor) * .64f, box.center.z);
    }

    // The shield that takes the blow, if they carry one: the side of it that looks towards the striker.
    private static Vector3? Shield(Hit hit, Vector3 way)
    {
        if (hit.On.Carries("shield") is not { } shield || !Tell(shield)) return null;
        var middle = Points.Aggregate(Vector3.zero, (sum, point) => sum + point) / Points.Count;
        float front = Points.Min(point => Vector3.Dot(point, way));
        return middle + way * ((front - Vector3.Dot(middle, way)) * .55f);
    }

    // The end of the pistol that points at them.
    private static Vector3 Muzzle(Swing swing)
    {
        if (swing.By.Carries("wpn_pistol") is not { } pistol || !Tell(pistol)) return swing.By.Actor.transform.position + Vector3.up * 1.2f + swing.Way * .55f;
        float farthest = Points.Max(point => Vector3.Dot(point, swing.Way));
        var end = Points.Where(point => Vector3.Dot(point, swing.Way) > farthest - .03f).ToList();
        return end.Aggregate(Vector3.zero, (sum, point) => sum + point) / end.Count;
    }

    // The way that what strikes takes from the wind-up to DD2's pose of the blow: the point of a weapon, or a fist, a foot, a claw.
    private static void Follow(Swing swing)
    {
        swing.By.Show(1f);
        var (weapon, tip) = swing.Blow.Bare ? default : Weapon(swing);
        var limb = weapon == null ? Limb(swing) : null;
        for (int i = 0; i <= 10 && (weapon != null || limb != null); i++)
        {
            swing.By.Show(i / 10f);
            if (weapon == null) swing.Path.Add(limb.position);
            else if (Tell(weapon)) swing.Path.Add(Points[tip]);
        }
        swing.By.Show(0f);
    }

    // Of the weapons in their hands the one that reaches farthest towards them in the pose of the blow, and its point: what is far from every joint, and of two ends the one that goes ahead.
    private static (SkinnedMeshRenderer Weapon, int Tip) Weapon(Swing swing)
    {
        (SkinnedMeshRenderer Weapon, int Tip) best = default;
        float reach = float.MinValue;
        foreach (var part in swing.By.Weapons())
        {
            var joints = part.bones.Where(bone => bone != null).Select(bone => bone.position).ToArray();
            if (joints.Length == 0 || !Tell(part)) continue;
            var far = new float[Points.Count];
            float farthest = 0f;
            for (int i = 0; i < far.Length; i++)
            {
                var point = Points[i];
                far[i] = float.MaxValue;
                foreach (var joint in joints) far[i] = Mathf.Min(far[i], (joint - point).sqrMagnitude);
                farthest = Mathf.Max(farthest, far[i]);
            }
            for (int i = 0; i < far.Length; i++)
            {
                if (far[i] < farthest * .75f) continue;
                float ahead = Vector3.Dot(Points[i], swing.Way);
                if (ahead <= reach) continue;
                reach = ahead;
                best = (part, i);
            }
        }
        return best;
    }

    // Of their hands and feet the one that reaches farthest towards them.
    private static Transform Limb(Swing swing, bool hands = false) => swing.By.Limbs(hands).OrderByDescending(bone => Vector3.Dot(bone.position, swing.Way)).FirstOrDefault();

    // Where the points of something carried are in the world now, in Points.
    private static bool Tell(SkinnedMeshRenderer part)
    {
        if (_pose == null) _pose = new Mesh { name = "DD3 weapon", hideFlags = HideFlags.HideAndDontSave };
        part.BakeMesh(_pose, useScale: true);
        _pose.GetVertices(Points);
        var stands = part.transform.localToWorldMatrix;
        for (int i = 0; i < Points.Count; i++) Points[i] = stands.MultiplyPoint3x4(Points[i]);
        return Points.Count > 0;
    }

    private static void Land(Swing swing, Hit hit, Camera camera)
    {
        if (hit.On.Actor == null) return;
        if (!hit.Lands)
        {
            if (hit.Wall is not { } wall) return;
            ExpeditionViewStage.Instance?.Scar(wall, BodyMarks.Paint("chip_" + UnityEngine.Random.Range(0, 2), WallScars.At));
            IntoTheWall(hit.Aim, swing.Way);
            return;
        }
        if (hit.Blocked && Shield(hit, swing.Way) is { } shield)
        {
            Splash(swing, hit, shield + camera.transform.up * Roll(-.04f, .06f));
            return;
        }
        var seen = new SeenBody(hit.On.Actor, camera);
        if (seen.Parts.Count == 0) { Splash(swing, hit, hit.Aim); return; }
        bool aimed = BlowRules.Flies(swing.Kind) || swing.Kind == BlowKind.Force;
        var (at, along) = aimed ? (seen.On(hit.Aim, out _), Vector2.right) : Where(swing, hit, seen);
        if (!seen.Touch(ref at, out float deep)) { Splash(swing, hit, hit.Aim); return; }
        Splash(swing, hit, seen.World(at, deep));
        if (hit.Blocked) return;
        float apart = swing.Blow.Apart;
        int number = BlowRules.Flies(swing.Kind) ? Mathf.Max(1, Mathf.CeilToInt((float)swing.Blow.Count / swing.Hits.Count(h => h.Lands))) : 1;
        for (int i = 0; i < number; i++)
        {
            var place = at + new Vector2(apart * .5f * Roll(-1f, 1f), apart * Spread(i, number));
            if (i > 0 && !seen.Touch(ref place, out deep)) continue;
            foreach (var mark in hit.Marks)
                if (i == 0 || mark is MarkKind.Hole or MarkKind.Stab) BodyMarks.Leave(hit.On.Actor, seen, mark, place, deep, along, hit.Share, hit.Crit);
        }
    }

    // Where a blade meets a body, and which way it goes there.
    private static (Vector2 At, Vector2 Along) Where(Swing swing, Hit hit, SeenBody seen)
    {
        float low = seen.Low.y + seen.Height * .42f, high = seen.Low.y + seen.Height * .78f;
        var heart = new Vector2(seen.Middle.x, seen.Low.y + seen.Height * .62f);
        var along = new Vector2(swing.Side, -.32f).normalized;
        float y = heart.y;
        if (swing.Path.Count > 2)
        {
            var path = swing.Path.Select(point => seen.On(point, out _)).ToList();
            int near = Nearest(swing, hit.Aim);
            var goes = swing.Kind == BlowKind.Stab ? path[path.Count - 1] - path[0] : path[Math.Min(path.Count - 1, near + 2)] - path[Math.Max(0, near - 2)];
            if (goes.magnitude > .15f) along = goes.normalized;
            y = path[swing.Kind == BlowKind.Stab ? path.Count - 1 : near].y;
        }
        // Two blows never fall on quite the same line.
        along = Quaternion.Euler(0f, 0f, Roll(-9f, 9f)) * along;
        // A long cut ends below the face.
        float reach = Mathf.Abs(along.y) * BlowRules.Size(swing.Kind == BlowKind.Stab ? MarkKind.Stab : MarkKind.Cut, hit.Share, hit.Crit).Long / 2f;
        high = Mathf.Max(low, Mathf.Min(high, seen.Low.y + seen.Height * .84f - reach));
        return (new Vector2(heart.x - swing.Side * .06f * seen.Height + Roll(-.05f, .05f), Mathf.Clamp(y + Roll(-.05f, .05f), low, high)), along);
    }

    private static void Stain(CombatActorBhv on, MarkKind mark, Camera camera)
    {
        var seen = new SeenBody(on, camera);
        if (seen.Parts.Count == 0) return;
        // Not over a wound that is there already: of some places the one farthest from every other mark.
        var marked = BodyMarks.Places(on).Select(place => seen.On(place, out _)).ToList();
        var at = Enumerable.Range(0, 7).Select(_ => new Vector2(seen.Middle.x + Roll(-.16f, .16f), seen.Low.y + seen.Height * Roll(.40f, .74f)))
            .OrderByDescending(place => marked.Select(mark => (mark - place).sqrMagnitude).DefaultIfEmpty(9f).Min()).First();
        if (seen.Touch(ref at, out float deep)) BodyMarks.Leave(on, seen, mark, at, deep, Vector2.right, .2f, crit: false);
    }

    // ---- What flies about ----

    private static float Roll(float low, float high) => UnityEngine.Random.Range(low, high);

    private static void Fire(Vector3 muzzle, Vector3 way)
    {
        Air.Add("flash_" + UnityEngine.Random.Range(0, 2), new Flecks.Fleck { At = muzzle + way * .10f, Size = .46f, Grows = 1.5f, Turn = Roll(0f, 360f), Lives = .055f, Paint = Color.white, Stays = true });
        for (int i = 0; i < 4; i++)
            Air.Add("smoke_" + i % 3, new Flecks.Fleck { At = muzzle + way * (.06f + .07f * i), Moves = way * Roll(.5f, 1.5f) + Vector3.up * Roll(.1f, .45f), Size = Roll(.14f, .22f), Grows = .75f,
                Turn = Roll(0f, 360f), Turns = Roll(-40f, 40f), Slows = 3.2f, Lives = Roll(.45f, .8f), Paint = new Color(1f, 1f, 1f, .8f), Lit = true }, FightDark.MonstersQueue);
        for (int i = 0; i < 5; i++)
            Air.Add("spark", new Flecks.Fleck { At = muzzle, Moves = way * Roll(2.5f, 5f) + Vector3.up * Roll(-1f, 1.3f), Size = Roll(.016f, .026f), Long = 4f, Falls = 7f, Slows = 2f, Lives = Roll(.08f, .2f), Paint = Color.white });
    }

    // What flies from the pistol or the hand, larger than life, with a streak behind it.
    private static void Send(string what, Vector3 from, Vector3 to, float seconds, float side, bool behind)
    {
        var moves = (to - from) / seconds;
        if (what != "ball")
        {
            var (size, length, turns, glows) = BlowRules.Looks(what);
            Air.Add("streak", new Flecks.Fleck { At = from - moves.normalized * .28f, Moves = moves, Size = .06f, Long = 7f, Lives = seconds, Waits = .006f, Paint = new Color(1f, 1f, 1f, .5f), Stays = true, Behind = behind });
            Air.Add(what, new Flecks.Fleck { At = from, Moves = moves, Size = size, Long = length, Turn = length > 0f ? 0f : Roll(0f, 360f), Turns = -turns * side, Lives = seconds + .001f,
                Paint = new Color(1f, 1f, 1f, 5f), Lit = !glows, Behind = behind }, 3005);
            return;
        }
        Air.Add("streak", new Flecks.Fleck { At = from - moves.normalized * .30f, Moves = moves, Size = .085f, Long = 8f, Lives = seconds, Waits = .006f, Paint = new Color(1f, 1f, 1f, .85f), Stays = true, Behind = behind });
        Air.Add("ball", new Flecks.Fleck { At = from, Moves = moves, Size = .13f, Lives = seconds + .001f, Paint = new Color(1f, 1f, 1f, 5f), Behind = behind }, 3005);
    }

    private static void Splash(Swing swing, Hit hit, Vector3 at)
    {
        if (hit.Blocked)
        {
            Air.Add("flash_" + UnityEngine.Random.Range(0, 2), new Flecks.Fleck { At = at, Size = .40f, Turn = Roll(0f, 360f), Lives = .06f, Paint = Color.white, Stays = true });
            for (int i = 0; i < 22; i++)
            {
                float turn = Roll(-1.25f, 1.25f), fast = Roll(1.6f, 6f);
                Air.Add("spark", new Flecks.Fleck { At = at, Moves = (swing.Way * -Mathf.Cos(turn) + Vector3.up * (Mathf.Sin(turn) + .25f)) * fast, Size = Roll(.018f, .036f), Long = 4.5f, Falls = 11f, Slows = 1.6f,
                    Lives = Roll(.16f, .50f), Paint = Color.white });
            }
            return;
        }
        // No wound, no blood: fire, light, a flask and a curse have DD2's own show.
        if (!hit.Marks.Any(mark => mark is not (MarkKind.Burn or MarkKind.Blight))) return;
        int drops = Mathf.RoundToInt((6f + 16f * Mathf.Clamp01(hit.Share * 2f)) * (swing.Kind == BlowKind.Blunt ? .5f : 1f)) + (hit.Crit ? 6 : 0);
        for (int i = 0; i < drops; i++)
            Air.Add("drop", new Flecks.Fleck { At = at, Moves = swing.Way * Roll(.6f, 4.6f) + Vector3.up * Roll(-.6f, 2.7f), Size = Roll(.022f, .056f), Long = Roll(1.2f, 2.4f), Falls = 9.5f, Slows = 1.1f,
                Lives = Roll(.22f, .55f), Waits = hit.Stands * .35f, Paint = Color.white, Lit = true, Stays = true }, FightDark.MonstersQueue);
    }

    private static void IntoTheWall(Vector3 at, Vector3 way)
    {
        Air.Add("flash_" + UnityEngine.Random.Range(0, 2), new Flecks.Fleck { At = at, Size = .30f, Turn = Roll(0f, 360f), Lives = .045f, Paint = new Color(1f, .95f, .85f, .9f), Stays = true });
        for (int i = 0; i < 12; i++)
            Air.Add("splinter_" + i % 2, new Flecks.Fleck { At = at, Moves = way * Roll(-3.4f, .6f) + Vector3.up * Roll(-.3f, 3.2f), Size = Roll(.05f, .13f), Turn = Roll(0f, 360f), Turns = Roll(-600f, 600f), Falls = 9.5f,
                Lives = Roll(.35f, .75f), Paint = Color.white, Lit = true, Stays = true }, FightDark.MonstersQueue);
        for (int i = 0; i < 5; i++)
            Air.Add("smoke_" + i % 3, new Flecks.Fleck { At = at, Moves = way * Roll(-1.1f, .3f) + Vector3.up * Roll(-.1f, .7f), Size = Roll(.16f, .26f), Grows = .8f, Turn = Roll(0f, 360f), Turns = Roll(-30f, 30f), Slows = 3f,
                Lives = Roll(.45f, .85f), Paint = new Color(.82f, .78f, .72f, .85f), Lit = true }, FightDark.MonstersQueue);
    }

    /// <summary>Draws marks and flecks for one of the fight's cameras.</summary>
    internal static void Draw(Camera camera, int layer)
    {
        if (_failed) return;
        try
        {
            BodyMarks.Draw(camera, layer);
            if (!Air.Any) return;
            var light = ExpeditionViewStage.Instance is { } place && Swings.Count > 0 ? place.LightOnFigure(FightLight.ScreenX(Swings[Swings.Count - 1].By.Actor.transform.position)) : HeroLight.None;
            var (r, g, b) = light.Even(1f, 0f, .25f, 1.4f);
            bool near = FightCloseUp.Lens != null;           // whoever strikes and whoever is struck are drawn by that one, over everything else
            Air.Draw(camera, near ? FightCloseUp.Layer : layer, new Color(r, g, b), FightCloseUp.Lens);
        }
        catch (Exception e) { Fail(e); }
    }

    // DD2 snaps the struck to their hurt pose the moment it tells of it: how they stood is taken in just before.
    [HarmonyPatch]
    private static class BeforeTheHurt
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CombatActorBhv), nameof(CombatActorBhv.StartHitReaction));
            yield return AccessTools.Method(typeof(CombatActorBhv), nameof(CombatActorBhv.StartKill));
        }

        private static void Prefix(CombatActorBhv __instance) => Braces(__instance);
    }

    /// <summary>In this frame DD2 is about to put somebody into a pose of the hurt, of the dodge or of death.</summary>
    internal static void Braces(CombatActorBhv actor)
    {
        if (!_listens || _failed || actor == null) return;
        try
        {
            var stand = Of(actor);
            if (stand.Frame != Time.frameCount) stand.Remember();
        }
        catch (Exception e) { Fail(e); }
    }

    // Whoever is hurt gathers himself until DD2 lets him stand up.
    [HarmonyPatch(typeof(CombatActorBhv), nameof(CombatActorBhv.FinishHitReaction))]
    private static class AfterTheHurt
    {
        private static void Prefix(CombatActorBhv __instance)
        {
            if (_listens && __instance != null && Stands.TryGetValue(__instance, out var stand)) stand.LetGo = Time.time;
        }
    }
}
