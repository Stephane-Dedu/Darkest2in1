using DarkestDungeon3.Core.Presentation; // woven
using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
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
        var unturned = slot.localRotation;
        slot.localRotation *= Quaternion.FromToRotation(currentForward, CorridorFacing);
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
            unturned, currentForward, bindForward);
        Plugin.Log.LogInfo($"[stage-walk] {actor.GetActorGuid()}: native rig ready, leg {gait.LegLength:0.00}, camera-facing corridor gait");
        return result;
        Transform Find(string suffix) => transforms.FirstOrDefault(t => t.name.EndsWith(suffix, StringComparison.Ordinal));
        static Vector3 Horizontal(Vector3 v) => new Vector3(v.x, 0f, v.z);
        Vector3 Position(Transform t) => bind[t].MultiplyPoint3x4(Vector3.zero);
    }

    private void Face(Vector3 facing) => _slot.localRotation = _unturned * Quaternion.FromToRotation(_modelForward, facing);

    // Walking the corridor, heroes show their front as well as their right-facing profile; in a fight DD2 shows them
    // nearly in profile, facing the enemy.
    private static readonly Vector3 CorridorFacing = new Vector3(1, 0, -0.48f).normalized;
    private static readonly Vector3 BackFacing = new Vector3(-1f, 0f, -0.48f).normalized;
    private static readonly Vector3 BattleFacing = new Vector3(1, 0, -0.18f).normalized;
    private readonly Quaternion _unturned;
    private readonly Vector3 _modelForward;

    private readonly Vector3 _seatForward;
    private float _back;

    private CorridorHeroMotion(Transform slot, Animator animator, HeroGait gait, IEnumerable<Transform> driven,
        Quaternion unturned, Vector3 modelForward, Vector3 seatForward)
    {
        _slot = slot;
        _animator = animator;
        _gait = gait;
        _unturned = unturned;
        _modelForward = modelForward;
        _seatForward = seatForward;
        _driven = driven.Where(t => t != null).Distinct().ToArray();
    }

    /// <summary>DD1's battle start: 0 faces the corridor camera, 1 faces the enemy as DD2's fight shows the hero.</summary>
    internal void Turn(float toBattle)
    {
        if (_slot != null) Face(Vector3.Slerp(CorridorFacing, BattleFacing, Mathf.Clamp01(toBattle)));
    }

    internal void TurnBack(float back)
    {
        if (!(_slot == null) && back != _back)
        {
            _back = back;
            Face(Vector3.Slerp(CorridorFacing, BackFacing, Mathf.Clamp01(back)));
        }
    }

    internal void SetCampFacing(bool rightOfFire, bool innPose)
    {
        if (!(_slot == null))
        {
            var(x, z) = SeatedPose.Facing(rightOfFire);
            _slot.localRotation = _unturned
                * Quaternion.FromToRotation(innPose ? _seatForward : _modelForward, new Vector3(x, 0f, z));
            _back = 0f;
        }
    }

    internal void Release()
    {
        Restore();
        if (_slot != null) _slot.localRotation = _unturned;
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
        _weight = Mathf.Lerp(moving ? 1 : 0, _weight, Mathf.Exp((0f - Mathf.Max(0f, deltaTime)) / 0.1f));
        if (_weight < 0.001f)
        {
            _weight = 0f;
            return;
        }
        var driven = _driven;
        foreach (var bone in _driven) _saved.Add(new SavedBone(bone));
        _gait.Pose(distancePixels, deltaTime, _weight);
    }
}
