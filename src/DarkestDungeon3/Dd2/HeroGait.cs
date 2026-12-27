using System;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal sealed class HeroGait
{
    private readonly Transform _slot, _carrier;
    private readonly Transform[] _body;
    private readonly Leg _left, _right;
    private readonly Vector3 _forward, _side, _centre;
    private readonly Transform _sword, _swordHand;
    private readonly Quaternion[] _base = new Quaternion[4];
    private readonly bool _fixedBase;
    private HumanoidGait _gait;
    private float _phase, _pace, _sink;
    private static ExportedHeroes.Pack _pack;
    private static Task<HumanoidGait> _reading;
    private static bool _failed;
    private static readonly HumanoidGait Plain = new();

    internal sealed class Leg
    {
        internal Transform Hip, Knee, Ankle;
        internal float Side, AnkleY;
        internal Quaternion FlatRotation;
        internal Vector3 ToeLocal;
        internal float FlatToeY;
        internal readonly HumanoidFootContact Contact = new();
    }

    internal HeroGait(Transform slot, Transform carrier, Transform[] body, Leg left, Leg right, Vector3 forward,
        Vector3 side, Vector3 centre, Transform sword = null, Transform swordHand = null, Quaternion[] upright = null)
    {
        _slot = slot;
        _carrier = carrier;
        _body = body;
        _left = left;
        _right = right;
        _forward = forward;
        _side = side;
        _centre = centre;
        _sword = sword;
        _swordHand = swordHand;
        LegLength = slot.InverseTransformVector(left.Knee.position - left.Hip.position)
            .magnitude + slot.InverseTransformVector(left.Ankle.position - left.Knee.position).magnitude;
        _fixedBase = upright != null;
        if (_fixedBase) upright.CopyTo(_base, 0);
    }

    internal float LegLength { get; }
    internal float ContactError { get; private set; }

    /// <summary>A leg's length along the way the hero goes, in screen px; negative to the left. It leaves out how far the
    /// hero has turned into the walk, so that a step keeps its length.</summary>
    internal float LegPixels
    {
        get
        {
            float length = _slot.TransformVector(_forward * LegLength).magnitude * 100f;
            float along = CorridorHeroMotion.Way(HeroStage.TurnedBack).x * length, least = length * 0.6f;
            return Mathf.Abs(along) >= least ? along : along < 0f ? -least : least;
        }
    }

    private static HumanoidGait Best()
    {
        var pack = ExportedHeroes.Data();
        if (pack?.Walk == null) return Plain;
        if (pack != _pack)
        {
            _pack = pack;
            _failed = false;
            _reading = Task.Run(() => new HumanoidGait(new HumanoidWalk(pack.Model, pack.Walk.Clip, pack.Walk.Distances)));
        }
        if (_failed || !_reading.IsCompleted) return Plain;
        try { return _reading.GetAwaiter().GetResult(); }
        catch (Exception ex)
        {
            _failed = true;
            Plugin.Log.LogWarning("[stage-walk] exported walk: " + ex.Message + "; using a plain one");
            return Plain;
        }
    }

    internal float Arms => (_gait ?? Plain).Arms(_phase);

    internal void Begin(float distancePixels, float deltaTime)
    {
        _gait = Best();
        _pace = Speed(distancePixels, deltaTime);
        _sink = 0f;
        _left.Contact.Reset();
        _right.Contact.Reset();
        if (!_fixedBase)
        {
            for (int i = 0; i < _body.Length; i++)
            {
                _base[i] = _body[i] != null ? (Quaternion.Inverse(_slot.rotation) * _body[i].rotation)
                    : Quaternion.identity;
            }
        }
        float left = Observed(_left);
        float right = Observed(_right);
        float best = float.MaxValue;
        for (int j = 0; j < 60; j++)
        {
            var pose = _gait.Sample((float)j / 60f, _pace);
            float l = pose.Left.Position.Z - left;
            float r = pose.Right.Position.Z - right;
            float error = l * l + r * r;
            if (error < best)
            {
                best = error;
                _phase = (float)j / 60f;
            }
        }
    }

    private float Speed(float distancePixels, float deltaTime) =>
        deltaTime > 0f ? Mathf.Abs(distancePixels / LegPixels) / Mathf.Min(deltaTime, 0.1f) : 0f;

    internal void Pose(float distancePixels, float deltaTime, float weight)
    {
        ContactError = 0f;
        if (_gait == null) Begin(distancePixels, deltaTime);
        bool moving = Mathf.Abs(distancePixels) > 1E-06f;
        if (moving) _pace = HumanoidGait.Follow(_pace, Speed(distancePixels, deltaTime), deltaTime);
        float distance = distancePixels / LegPixels;
        float advance = distance / _gait.StrideLength(_pace);
        int landing = moving ? _gait.Landing(_phase, advance, _pace) : -1;
        _phase = HumanoidWalk.Wrap(_phase + advance);
        var pose = _gait.Sample(_phase, _pace);
        var basis = Quaternion.LookRotation(_forward, Vector3.up);
        var gripPosition = _sword != null ? _swordHand.InverseTransformPoint(_sword.position) : Vector3.zero;
        var gripRotation = _sword != null ? (Quaternion.Inverse(_swordHand.rotation) * _sword.rotation)
            : Quaternion.identity;
        Rotate(0, pose.Pelvis);
        Rotate(1, pose.Spine);
        Rotate(2, pose.Chest);
        Rotate(3, pose.Head);
        var centre = _slot.InverseTransformPoint((_left.Hip.position + _right.Hip.position) * 0.5f);
        var desired = new Vector3(_centre.x, _left.AnkleY, _centre.z)
            + (_side * pose.Hips.X + Vector3.up * pose.Hips.Y + _forward * pose.Hips.Z) * LegLength;
        _carrier.position += _slot.TransformVector((desired - centre) * weight);
        float apart = 1f - 0.3f * HumanoidGait.Running(_pace);
        var leftRotation = Quaternion.Slerp(_left.Ankle.rotation, FootRotation(_left, pose.Left, basis), weight);
        var rightRotation = Quaternion.Slerp(_right.Ankle.rotation, FootRotation(_right, pose.Right, basis), weight);
        var leftTarget = Target(_left, pose.Left, leftRotation, weight, distance, advance, apart);
        var rightTarget = Target(_right, pose.Right, rightRotation, weight, distance, advance, apart);
        float sink = Mathf.Max(Sink(_left, leftTarget, pose.Left), Sink(_right, rightTarget, pose.Right));
        _sink = Mathf.Lerp(sink, _sink, Mathf.Exp(-Mathf.Max(0f, deltaTime) / 0.06f));
        _carrier.position -= Vector3.up * (_sink * weight);
        PoseLeg(_left, pose.Left, leftTarget, leftRotation, _gait.LeftHipSide, moving, apart);
        PoseLeg(_right, pose.Right, rightTarget, rightRotation, _gait.RightHipSide, moving, apart);
        if (landing >= 0 && weight > 0.5f)
            HeroStage.FootDown(_slot, (landing == 0 ? _left : _right).Ankle.position, HumanoidGait.Running(_pace));
        if (_sword != null)
        {
            _sword.position = _swordHand.TransformPoint(gripPosition);
            _sword.rotation = _swordHand.rotation * gripRotation;
        }
        void Rotate(int index, HumanoidWalk.Quaternion rotation)
        {
            var bone = _body[index];
            if (bone != null)
            {
                bone.rotation = Quaternion.Slerp(bone.rotation, _slot.rotation * basis * Q(rotation)
                    * Quaternion.Inverse(basis) * _base[index], weight);
            }
        }
    }

    internal void Sit(Transform upperArm, Transform foreArm, Transform hand, float weight)
    {
        var up = Vector3.up;
        var ahead = _slot.TransformDirection(_forward);
        var right = _slot.TransformDirection(_side);
        var stand = new Vector3(_centre.x, _left.AnkleY, _centre.z);
        _carrier.position += (_slot.TransformPoint(stand + up * (0.56f * LegLength)) - Hips()) * weight;
        for (int i = 0; i < _body.Length; i++)
        {
            if (_body[i] != null)
                _body[i].RotateAround(i < 2 ? Hips() : _body[i].position, right, SeatedPose.Lean[i] * weight);
        }
        var array = new (Leg, SeatedPose.Leg, float)[] { (_left, SeatedPose.Left, -1f), (_right, SeatedPose.Right, 1f) };
        for (int j = 0; j < array.Length; j++)
        {
            var tuple = array[j];
            var leg = tuple.Item1;
            var seat = tuple.Item2;
            float own = tuple.Item3;
            var target = _slot.TransformPoint(stand + (_side * (own * seat.Out) + _forward * seat.Ahead) * LegLength);
            Bend(leg.Hip, leg.Knee, leg.Ankle, Vector3.Lerp(leg.Ankle.position, target, weight),
                right * (own * seat.KneeOut) + up * 0.35f + ahead);
            leg.Ankle.rotation = Quaternion.Slerp(leg.Ankle.rotation,
                _slot.rotation * Quaternion.AngleAxis(own * seat.ToesOut, up) * leg.FlatRotation, weight);
        }
        if (!(upperArm == null) && !(foreArm == null) && !(hand == null))
        {
            float size = _slot.TransformVector(up * LegLength).magnitude;
            var rest = Vector3.Lerp(_left.Hip.position, _left.Knee.position, 0.72f)
                + (-right * 0.035f + up * 0.115f - ahead * 0.035f) * size;
            Bend(upperArm, foreArm, hand, Vector3.Lerp(hand.position, rest, weight), -right + up * 0.1f - ahead * 0.55f);
        }
        Vector3 Hips() => (_left.Hip.position + _right.Hip.position) * 0.5f;
    }

    private static Quaternion Q(HumanoidWalk.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);

    private Vector3 Neutral(Leg leg, float apart) =>
        new Vector3(_centre.x, leg.AnkleY, _centre.z) + _side * (leg.Side * apart);

    private float Observed(Leg leg) =>
        Vector3.Dot(_slot.InverseTransformPoint(leg.Ankle.position) - Neutral(leg, 1f), _forward) / LegLength;

    private Quaternion FootRotation(Leg leg, HumanoidWalk.Foot foot, Quaternion basis) =>
        _slot.rotation * basis * Q(foot.Rotation) * Quaternion.Inverse(basis) * leg.FlatRotation;

    private Vector3 Target(Leg leg, HumanoidWalk.Foot foot, Quaternion rotation, float weight, float distance,
        float advance, float apart)
    {
        var toe = Quaternion.Inverse(_slot.rotation) * rotation * leg.ToeLocal;
        float toeOffset = (-_slot.TransformVector(toe).x) * 100f / LegPixels;
        float forward = leg.Contact.Forward(foot, toeOffset, Observed(leg), distance, advance);
        float lift = foot.Clearance * LegLength + (foot.ToePivot ? (leg.FlatToeY - toe.y) : 0f);
        var target = _slot.TransformPoint(Neutral(leg, apart) + _forward * (forward * LegLength) + Vector3.up * lift);
        if (!(Mathf.Abs(distance) > 1E-06f)) return Vector3.Lerp(leg.Ankle.position, target, weight);
        return target;
    }

    private static float Sink(Leg leg, Vector3 target, HumanoidWalk.Foot foot)
    {
        float reach = Vector3.Distance(leg.Hip.position, leg.Knee.position)
            + Vector3.Distance(leg.Knee.position, leg.Ankle.position);
        var d = leg.Hip.position - target;
        return (foot.Planted ? 1f : Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(foot.Clearance / 0.06f)))
            * reach * HumanoidGait.Sink(new Vector2(d.x, d.z).magnitude / Mathf.Max(0.001f, reach), d.y / Mathf.Max(0.001f, reach));
    }

    private void PoseLeg(Leg leg, HumanoidWalk.Foot foot, Vector3 target, Quaternion rotation, float sourceHipSide,
        bool moving, float apart)
    {
        var knee = Neutral(leg, apart) + (_forward * foot.Knee.Z + _side * (foot.Knee.X - sourceHipSide) + Vector3.up
            * foot.Knee.Y) * LegLength;
        Bend(leg.Hip, leg.Knee, leg.Ankle, target, (_slot.TransformPoint(knee) - leg.Hip.position).normalized);
        leg.Ankle.rotation = rotation;
        if (moving && foot.Planted)
            ContactError = Mathf.Max(ContactError, Mathf.Abs(leg.Ankle.position.x - target.x) * 100f);
    }

    /// <summary>Bends a limb of two bones so that its end comes to <paramref name="target"/>, or as near as it reaches, with
    /// the middle joint towards <paramref name="pole"/>.</summary>
    internal static void Bend(Transform hip, Transform knee, Transform ankle, Vector3 target, Vector3 pole)
    {
        float upper = Vector3.Distance(hip.position, knee.position);
        float lower = Vector3.Distance(knee.position, ankle.position);
        var delta = target - hip.position;
        if (!(upper < 0.001f) && !(lower < 0.001f) && !(delta.sqrMagnitude < 1E-06f))
        {
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.001f);
            var axis = delta.normalized;
            var bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            if (bend.sqrMagnitude < 0.5f) bend = Vector3.ProjectOnPlane(knee.position - hip.position, axis).normalized;
            float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
            var bent = hip.position + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, bent - hip.position) * hip.rotation;
            knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position,
                hip.position + axis * distance - knee.position) * knee.rotation;
        }
    }
}
