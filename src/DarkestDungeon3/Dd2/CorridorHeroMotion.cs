using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// A corridor-only animation layer over the owner's native hero mesh. It never changes a shared mesh,
/// controller or combat actor. Foot targets and anatomical axes come from the loaded skeleton.
/// </summary>
internal sealed partial class CorridorHeroMotion
{
    private const float BlendSeconds = 0.1f;
    private readonly Transform _slot;
    private readonly Transform[] _driven;
    private readonly Animator _animator;
    private readonly HeroGait _gait;
    private bool _walking;
    private float _weight;
    private readonly List<SavedBone> _saved = new();
    internal float ContactErrorPixels => _gait.ContactError;

    private readonly struct SavedBone
    {
        internal readonly Transform Bone;
        internal readonly Vector3 Position;
        internal readonly Quaternion Rotation;
        internal SavedBone(Transform bone)
        { Bone = bone; Position = bone.localPosition; Rotation = bone.localRotation; }
        internal void Restore()
        { if (Bone != null) { Bone.localPosition = Position; Bone.localRotation = Rotation; } }
    }

    internal static CorridorHeroMotion TryCreate(ActorBhv actor, Transform slot)
    {
        var animator = actor.GetCurrentAnimator();
        if (animator == null || !animator.isInitialized) return null;
        var transforms = animator.GetComponentsInChildren<Transform>();
        var pelvis = Find("ROOTSHJnt");
        var left = new HeroGait.Leg { Hip = Find("l_Leg_HipSHJnt"), Knee = Find("l_Leg_KneeSHJnt"),
            Ankle = Find("l_Leg_AnkleSHJnt") };
        var right = new HeroGait.Leg { Hip = Find("r_Leg_HipSHJnt"), Knee = Find("r_Leg_KneeSHJnt"),
            Ankle = Find("r_Leg_AnkleSHJnt") };
        if (pelvis == null || left.Hip == null || left.Knee == null || left.Ankle == null || right.Hip == null
            || right.Knee == null || right.Ankle == null)
            return null;
        var body = animator.GetComponentsInChildren<SkinnedMeshRenderer>()
            .Where(r => r.sharedMesh != null && r.bones.Contains(left.Hip) && r.bones.Contains(right.Hip))
            .OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
        if (body == null) return null;
        var bind = new Dictionary<Transform, Matrix4x4>();
        var bones = body.bones;
        var poses = body.sharedMesh.bindposes;
        for (int i = 0; i < bones.Length && i < poses.Length; i++)
            if (bones[i] != null) bind[bones[i]] = slot.worldToLocalMatrix * body.localToWorldMatrix * poses[i].inverse;
        if (!bind.ContainsKey(left.Ankle) || !bind.ContainsKey(right.Ankle) || !bind.ContainsKey(left.Hip)
            || !bind.ContainsKey(right.Hip))
            return null;
        var bindSide = Horizontal(Position(right.Hip) - Position(left.Hip)).normalized;
        var bindForward = Vector3.Cross(bindSide, Vector3.up).normalized;
        var ball = Find("l_Leg_BallSHJnt");
        if (ball != null && bind.ContainsKey(ball) && Vector3.Dot(Position(ball) - Position(left.Ankle), bindForward) < 0f)
            bindForward = -bindForward;
        var currentSide = Horizontal(slot.InverseTransformVector(right.Hip.position - left.Hip.position)).normalized;
        var currentForward = Vector3.Cross(currentSide, Vector3.up).normalized;
        if (Vector3.Dot(Vector3.Cross(bindSide, Vector3.up), bindForward) < 0f) currentForward = -currentForward;
        if (currentForward.sqrMagnitude < 0.9f || bindSide.sqrMagnitude < 0.9f) return null;
        var bindToPose = Quaternion.FromToRotation(bindForward, currentForward);
        float ground = Mathf.Min(slot.InverseTransformPoint(left.Ankle.position).y,
            slot.InverseTransformPoint(right.Ankle.position).y);
        var center = (Position(left.Hip) + Position(right.Hip)) * 0.5f;
        var array = new HeroGait.Leg[] { left, right };
        foreach (var leg in array)
        {
            leg.Side = Vector3.Dot(Position(leg.Hip) - center, bindSide);
            leg.AnkleY = ground;
            leg.FlatRotation = bindToPose * bind[leg.Ankle].rotation;
            var toe = Find(leg == left ? "l_Leg_BallSHJnt" : "r_Leg_BallSHJnt");
            if (toe != null && bind.ContainsKey(toe))
            {
                var offset = bindToPose * (Position(toe) - Position(leg.Ankle));
                leg.ToeLocal = Quaternion.Inverse(leg.FlatRotation) * offset;
                leg.FlatToeY = offset.y;
            }
        }
        animator.applyRootMotion = false;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var sword = Find("Sword_AuxSHJnt") ?? Find("sword_SHJnt");
        var hand = Find("r_Arm_WristSHJnt");
        if (sword == null || hand == null || sword.IsChildOf(hand)) sword = null;
        var torso = new Transform[] { pelvis, Find("Spine_01SHJnt"), Find("Spine_TopSHJnt"), Find("Head_TopSHJnt") };
        var gait = new HeroGait(slot, pelvis, torso, left, right, currentForward, currentSide,
            slot.InverseTransformPoint((left.Hip.position + right.Hip.position) * 0.5f), sword, hand);
        var result = new CorridorHeroMotion(slot, animator, gait,
            torso.Concat(new Transform[] { left.Hip, left.Knee, left.Ankle, right.Hip, right.Knee, right.Ankle, sword }),
            currentForward, bindForward);
        Plugin.Log.LogInfo($"[stage-walk] {actor.GetActorGuid()}: native rig ready, leg {gait.LegLength:0.00}, camera-facing corridor gait");
        return result;
        Transform Find(string suffix) => transforms.FirstOrDefault(t => t.name.EndsWith(suffix, StringComparison.Ordinal));
        static Vector3 Horizontal(Vector3 v) => new Vector3(v.x, 0f, v.z);
        Vector3 Position(Transform t) => bind[t].MultiplyPoint3x4(Vector3.zero);
    }

    // DD2's arena stands its heroes a quarter turn from the way their models were made (TeamPositions/Team 0), which
    // opens their fighting stance to the player. DD1's party stands like that too wherever it stops. A walking hero's
    // hips point the way it goes, opened a little to the player.
    internal const float StandingYaw = 90f;
    private const float TurnSeconds = 0.25f;
    private static readonly Vector3 CorridorFacing = new Vector3(1, 0, -0.48f).normalized;
    private static readonly Vector3 BackFacing = new Vector3(-1f, 0f, -0.48f).normalized;

    /// <summary>The way a hero walks on the stage: to the right, or as far <paramref name="back"/> (0..1) round to the
    /// left.</summary>
    internal static Vector3 Way(float back) => Vector3.Slerp(CorridorFacing, BackFacing, Mathf.Clamp01(back));

    /// <summary>Degrees round from the stage camera's own direction: 90 looks to the right, 180 at the player.</summary>
    internal static float Yaw(Vector3 facing) => Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;

    /// <summary>A hero as DD2's fights stand it, before anything is known of its rig.</summary>
    internal static Quaternion Standing => Quaternion.Euler(0f, StandingYaw, 0f);

    private readonly Vector3 _modelForward;   // the way the hips point in the fighting stance, before the slot turns
    private readonly Vector3 _seatForward;    // and in the pose the model was made in
    private float _stride;   // 0 stands, 1 walks

    private CorridorHeroMotion(Transform slot, Animator animator, HeroGait gait, IEnumerable<Transform> driven,
        Vector3 modelForward, Vector3 seatForward)
    {
        _slot = slot;
        _animator = animator;
        _gait = gait;
        _modelForward = modelForward;
        _seatForward = seatForward;
        _driven = driven.Where(t => t != null).Distinct().ToArray();
    }

    /// <summary>Turn the hero for this frame: standing in DD2's own stance, or walking its way.</summary>
    internal void Face(bool walking, float back, float deltaTime)
    {
        _stride = Mathf.MoveTowards(_stride, walking ? 1f : 0f, Mathf.Max(0f, deltaTime) / TurnSeconds);
        TurnTo(CrawlYaw(back));
    }

    /// <summary>Under a fight's cover: 0 as the crawl showed the hero (its camera saw it <paramref name="aside"/>
    /// degrees further round), 1 at <paramref name="inFight"/>, as DD2's fight shows it.</summary>
    internal void Turn(float toBattle, float aside, float inFight, float deltaTime)
    {
        _stride = Mathf.MoveTowards(_stride, 0f, Mathf.Max(0f, deltaTime) / TurnSeconds);
        TurnTo(Mathf.Lerp(CrawlYaw(0f) + aside, inFight, toBattle));
    }

    internal void TurnTo(float yaw)
    {
        if (_slot != null) _slot.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private float CrawlYaw(float back)
    {
        float walking = StandingYaw
            + Mathf.DeltaAngle(StandingYaw, Yaw(CorridorFacing) - Yaw(_modelForward))
            + Mathf.Clamp01(back) * Vector3.Angle(CorridorFacing, BackFacing);
        return Mathf.Lerp(StandingYaw, walking, Mathf.SmoothStep(0f, 1f, _stride));
    }

    internal void SetCampFacing(bool rightOfFire, bool innPose)
    {
        if (!(_slot == null))
        {
            var(x, z) = SeatedPose.Facing(rightOfFire);
            _slot.localRotation = Quaternion.FromToRotation(innPose ? _seatForward : _modelForward, new Vector3(x, 0f, z));
        }
    }

    internal void Release()
    {
        Restore();
        if (_slot != null) _slot.localRotation = Standing;
    }

    // Run before Animator evaluation. This also restores unkeyed transforms, preventing accumulated offsets.
    internal void Restore()
    {
        foreach (var saved in _saved) saved.Restore();
        _saved.Clear();
    }

    internal float ProjectedLegPixels => _slot != null ? _gait.LegPixels : 0f;

    internal void Apply(float distancePixels, float deltaTime, bool visible)
    {
        if (_slot == null || _animator == null || !_animator.gameObject.activeInHierarchy || !visible)
        {
            _walking = false;
            _weight = 0f;
            return;
        }
        bool moving = Mathf.Abs(distancePixels) > .000001f;
        if (moving && !_walking) _gait.Begin(distancePixels, deltaTime);
        _walking = moving;
        _weight = Mathf.Lerp(moving ? 1 : 0, _weight, Mathf.Exp((-Mathf.Max(0f, deltaTime)) / BlendSeconds));
        if (_weight < 0.001f)
        {
            _weight = 0f;
            return;
        }
        foreach (var bone in _driven) _saved.Add(new SavedBone(bone));
        _gait.Pose(distancePixels, deltaTime, _weight);
    }
}
