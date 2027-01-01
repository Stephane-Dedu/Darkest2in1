using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Combat;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// How somebody in a fight stood before a blow, and what is shown on the way from there to DD2's pose. DD2 poses its figures as ever; what is
/// changed here is given back at the start of the next frame, before it does so again.
/// </summary>
internal sealed class Stand
{
    internal readonly CombatActorBhv Actor;
    /// <summary>The blow that has the say over this body: the latest.</summary>
    internal object Owner;
    /// <summary>The frame in which "before" was taken in.</summary>
    internal int Frame = -1;

    private SkinnedMeshRenderer _body;
    private Transform _top;
    private Transform[] _bones = Array.Empty<Transform>();
    private Vector3[] _places, _placesNow;
    private Quaternion[] _turns, _turnsNow;
    private bool _changed;
    private JointKind[] _kinds;
    private int[] _along;
    private Transform _root;
    private string _prefix = "";                          // before the name of every bone of this body
    private int _spines;
    private float _size = 1f;                             // against a man of DD2's
    private readonly List<Transform[]> _legs = new();     // from the hip down to the ankle
    private readonly List<Foot> _stood = new(), _hurt = new(), _now = new();     // the feet as they stood, in DD2's pose of the hurt, and in this frame
    private Vector3[] _placesHurt, _placesSeen;
    private Quaternion[] _turnsHurt, _turnsSeen;
    private int _seen = -9;                               // the frame in which they were last seen reeling
    private bool _held;                                   // DD2's pose of the hurt is known
    private readonly List<Foot> _goes = new();
    private const float Straight = .97f;                  // of its length, a leg reaches so far
    private float _sinks;                                 // how far the hips have come down for that

    private readonly struct Foot
    {
        internal readonly Vector3 At, Side, Up;
        internal readonly float Off;                      // from the hip
        internal Foot(Transform[] leg) : this(leg[leg.Length - 1].position, leg[leg.Length - 1].TransformVector(Vector3.right), leg[leg.Length - 1].TransformVector(Vector3.up), (leg[0].position - leg[leg.Length - 1].position).magnitude) { }
        private Foot(Vector3 at, Vector3 side, Vector3 up, float off) => (At, Side, Up, Off) = (at, side, up, off);
        internal Foot Seen(Transform by) => new(by.InverseTransformPoint(At), by.InverseTransformVector(Side), by.InverseTransformVector(Up), Off);
        internal Foot There(Transform by) => new(by.TransformPoint(At), by.TransformVector(Side), by.TransformVector(Up), Off);
        internal Foot Beside(Vector3 way) => new(At + way, Side, Up, Off);
        internal static Foot Between(Foot a, Foot b, float t) => new(Vector3.Lerp(a.At, b.At, t), Vector3.Lerp(a.Side, b.Side, t), Vector3.Lerp(a.Up, b.Up, t), Mathf.Max(a.Off, b.Off));
    }

    internal Stand(CombatActorBhv actor) => Actor = actor;

    internal bool There => Actor != null && _body != null && _top != null;

    /// <summary>Takes in how they are seen now.</summary>
    internal void Remember()
    {
        Frame = Time.frameCount;
        (LetGo, _held) = (-1f, false);
        Find();
        // Whoever still reels from the blow before is met in that: DD2 has its own pose back by now, or not yet.
        bool reels = _seen >= Time.frameCount - 1, given = reels && !_changed;
        if (!reels) _sinks = 0f;
        if (!reels && _body != null) _size = Mathf.Clamp(_body.bounds.size.y / Reeling.Man, .5f, 1.6f);
        if (given) { Meet(); Put(_placesSeen, _turnsSeen); }
        for (int i = 0; i < _bones.Length; i++)
            if (_bones[i] != null) (_places[i], _turns[i]) = (_bones[i].localPosition, _bones[i].localRotation);
        _stood.Clear();
        foreach (var leg in _legs) _stood.Add(new Foot(leg).Seen(Actor.transform));
        if (given) Restore();
    }

    private void Put(Vector3[] places, Quaternion[] turns)
    {
        for (int i = 0; i < _bones.Length; i++)
            if (_bones[i] != null) (_bones[i].localPosition, _bones[i].localRotation) = (places[i], turns[i]);
    }

    /// <summary>When DD2 let go of the hurt (Time.time); -1 as long as it holds them.</summary>
    internal float LetGo = -1f;

    // DD2 changes a figure's art when it dies, wakes or turns into something else.
    private void Find()
    {
        var body = SeenBody.BodiesOf(Actor).OrderByDescending(part => part.sharedMesh.vertexCount).FirstOrDefault();
        if (body == _body && _top != null) return;
        (_body, _top, _changed, _seen) = (body, null, false, -9);
        _bones = Array.Empty<Transform>();
        if (body == null || body.bones.FirstOrDefault(bone => bone != null) is not { } top) return;
        while (top.parent != null && top.parent != Actor.transform && top.parent.GetComponent<Animator>() == null) top = top.parent;
        _top = top;
        _bones = top.GetComponentsInChildren<Transform>(true).Where(bone => bone.GetComponent<ParticleSystem>() == null).ToArray();
        (_places, _placesNow, _placesHurt, _placesSeen) = (new Vector3[_bones.Length], new Vector3[_bones.Length], new Vector3[_bones.Length], new Vector3[_bones.Length]);
        (_turns, _turnsNow, _turnsHurt, _turnsSeen) = (new Quaternion[_bones.Length], new Quaternion[_bones.Length], new Quaternion[_bones.Length], new Quaternion[_bones.Length]);
        (_kinds, _along) = (new JointKind[_bones.Length], new int[_bones.Length]);
        _prefix = Reeling.PrefixOf(_bones.Select(bone => bone.name));
        for (int i = 0; i < _bones.Length; i++) (_kinds[i], _along[i]) = Reeling.JointOf(_bones[i].name, _prefix);
        int root = Array.IndexOf(_kinds, JointKind.Root);
        _root = root < 0 ? null : _bones[root];
        _spines = _kinds.Count(kind => kind == JointKind.Spine);
        _legs.Clear();
        for (int i = 0; i < _bones.Length; i++)
            if (_kinds[i] == JointKind.Leg && !IsLeg(_bones[i].parent) && Leg(_bones[i]) is { Length: > 2 } leg) _legs.Add(leg);
    }

    private bool IsLeg(Transform bone) => Reeling.JointOf(bone.name, _prefix).Kind == JointKind.Leg;

    private Transform[] Leg(Transform hip)
    {
        var leg = new List<Transform> { hip };
        while (!Named(leg[leg.Count - 1], "Ankle") && !Named(leg[leg.Count - 1], "Wrist"))
        {
            var next = leg[leg.Count - 1].Cast<Transform>().FirstOrDefault(child => IsLeg(child) && !Named(child, "Toe") && !Named(child, "Ball"));
            if (next == null) break;
            leg.Add(next);
        }
        return leg.ToArray();
    }

    private static bool Named(Transform bone, string part) => bone.name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>Takes in where DD2 has them in this frame.</summary>
    internal void Meet()
    {
        for (int i = 0; i < _bones.Length; i++)
            if (_bones[i] != null) (_placesNow[i], _turnsNow[i]) = (_bones[i].localPosition, _bones[i].localRotation);
        _changed = true;
    }

    /// <summary>Shows them on the way: 0 is as they stood before, 1 as DD2 has them.</summary>
    internal void Show(float way)
    {
        for (int i = 0; i < _bones.Length; i++)
        {
            if (_bones[i] == null) continue;
            _bones[i].localPosition = Vector3.LerpUnclamped(_places[i], _placesNow[i], way);
            _bones[i].localRotation = Quaternion.SlerpUnclamped(_turns[i], _turnsNow[i], way);
        }
    }

    /// <summary>It has a back that bends, or stands on many legs. What has neither (a cannon, a cauldron, an altar) is pushed as one piece.</summary>
    internal bool Bends => _root != null && (_spines > 0 || _legs.Count > 2);
    /// <summary>It stands on two feet.</summary>
    internal bool Walks => _legs.Count == 2;

    /// <summary>How large it is against a man of DD2's.</summary>
    internal float Size => _size;

    /// <summary>Shows them reeling from a blow (Core's <see cref="Reeling"/>) or stepping out of its line (<see cref="Sidestepping"/>):
    /// from how they stood to DD2's pose, joint after joint, and what goes through the body meanwhile; and once DD2 has done with them,
    /// out of that into its own movement.</summary>
    /// <param name="since">Since the touch.</param>
    /// <param name="stands">How long the weapon stays in the body.</param>
    /// <param name="let">Since DD2 let go of them; negative while it holds them.</param>
    /// <param name="way">Where it takes them: across the picture, away from the striker, or towards the player.</param>
    /// <param name="spin">Which way round an edge turns them: 1 or -1.</param>
    internal void Reel(IBodyMove reeling, float since, float stands, float let, Vector3 way, float spin)
    {
        float t = since - stands;
        Transform by = Actor.transform;
        Vector3 up = Vector3.up, across = Vector3.Cross(up, way);       // a lean about this goes away from the striker
        Soles(_now);
        if (let < 0f || !_held)
        {
            _held = true;
            _placesNow.CopyTo(_placesHurt, 0);
            _turnsNow.CopyTo(_turnsHurt, 0);
            _hurt.Clear();
            foreach (var foot in _now) _hurt.Add(foot.Seen(by));
        }
        for (int i = 0; i < _bones.Length; i++)
        {
            if (_bones[i] == null) continue;
            float come = reeling.Comes(_kinds[i], _along[i], since, stands);
            _bones[i].localPosition = Vector3.LerpUnclamped(_places[i], _placesHurt[i], Mathf.Min(1f, come));
            _bones[i].localRotation = Quaternion.SlerpUnclamped(_turns[i], _turnsHurt[i], come);
        }
        var (away, down) = reeling.Hips(t);
        _root.position += (way * (away + .013f * BlowRules.Shudders(since, stands)) - up * down) * _size;
        for (int i = 0; i < _bones.Length; i++)
        {
            if (_kinds[i] == JointKind.Still || _kinds[i] == JointKind.Leg || _bones[i] == null) continue;
            float share = _kinds[i] == JointKind.Spine ? 1f / Mathf.Max(1, _spines) : 1f, lean = reeling.Leans(_kinds[i], _along[i], share, t), turn = reeling.Turns(_kinds[i], share, t);
            if (_kinds[i] == JointKind.Root && _spines == 0) (lean, turn) = (lean + reeling.Leans(JointKind.Spine, 0, .6f, t), turn + reeling.Turns(JointKind.Spine, .6f, t));     // a spider has no back
            Turn(_bones[i], lean, across);
            Turn(_bones[i], spin * turn, up);
        }
        _goes.Clear();
        float middle = _hurt.Count == 0 ? 0f : _hurt.Average(foot => Vector3.Dot(foot.There(by).At, way));
        for (int i = 0; i < _legs.Count && i < _stood.Count; i++)
        {
            Foot from = _stood[i].There(by), to = _hurt[i].There(by);
            var (goes, steps, lifts) = reeling.Foot(Vector3.Dot(to.At, way) > middle, t, Vector3.ProjectOnPlane(to.At - from.At, up).magnitude / _size);
            _goes.Add(Foot.Between(from, to, goes).Beside((way * steps + up * lifts) * _size));
        }
        Sink();
        Plant();
        if (let >= 0f) Rise(Reeling.Rises(let));
        for (int i = 0; i < _bones.Length; i++)
            if (_bones[i] != null) (_placesSeen[i], _turnsSeen[i]) = (_bones[i].localPosition, _bones[i].localRotation);
        _seen = Time.frameCount;
    }

    // Out of the hurt, however far they have gathered themselves, into what DD2 plays now.
    private void Rise(float way)
    {
        var ours = new List<Foot>();
        Soles(ours);
        for (int i = 0; i < _bones.Length; i++)
        {
            if (_bones[i] == null) continue;
            _bones[i].localPosition = Vector3.Lerp(_bones[i].localPosition, _placesNow[i], way);
            _bones[i].localRotation = Quaternion.Slerp(_bones[i].localRotation, _turnsNow[i], way);
        }
        if (!Walks) return;      // beasts get up in leaps: their feet go as DD2 has them
        _goes.Clear();
        for (int i = 0; i < _legs.Count; i++) _goes.Add(Foot.Between(ours[i], _now[i], way));
        Plant();
    }

    private void Soles(List<Foot> feet)
    {
        feet.Clear();
        foreach (var leg in _legs) feet.Add(new Foot(leg));
    }

    // A leg that would have to reach farther than it can, or than DD2 has it do, brings the hips down a little.
    private void Sink()
    {
        float asks = 0f;
        for (int i = 0; i < _goes.Count; i++)
        {
            Vector3 off = _legs[i][0].position - _goes[i].At;
            float reach = Reaches(i);
            asks = Mathf.Max(asks, off.y - Mathf.Sqrt(Mathf.Max(0f, reach * reach - off.x * off.x - off.z * off.z)));
        }
        _sinks = Mathf.MoveTowards(_sinks, Mathf.Min(asks, .1f * _size), Time.deltaTime * 1.1f);
        _root.position += Vector3.down * _sinks;
    }

    // Puts the feet where they go. One that is still too far away is dragged along: no knee locks.
    private void Plant()
    {
        for (int i = 0; i < _goes.Count; i++)
        {
            Vector3 off = _legs[i][0].position - _goes[i].At, flat = new(off.x, 0f, off.z);
            float reach = Reaches(i), most = Mathf.Sqrt(Mathf.Max(0f, reach * reach - off.y * off.y)), far = flat.magnitude;
            Reach(_legs[i], far > most ? _goes[i].At + flat * (1f - most / far) : _goes[i].At);
            Hold(_legs[i][_legs[i].Length - 1], _goes[i].Side, _goes[i].Up);
        }
    }

    private float Reaches(int leg)
    {
        float whole = 0f;
        for (int i = 1; i < _legs[leg].Length; i++) whole += (_legs[leg][i].position - _legs[leg][i - 1].position).magnitude;
        return Mathf.Max(_goes[leg].Off, Straight * whole);
    }

    // Turns a joint and all that hangs on it about an axis of the world. DD2 mirrors the enemies' side: seen from in there, they turn the other way.
    private static void Turn(Transform joint, float degrees, Vector3 axis)
    {
        if (Mathf.Abs(degrees) < .01f || joint.parent == null) return;
        var home = joint.parent.worldToLocalMatrix;
        joint.localRotation = Quaternion.AngleAxis(home.determinant < 0f ? -degrees : degrees, home.MultiplyVector(axis).normalized) * joint.localRotation;
    }

    // Bends a leg until its foot stands there. A knee keeps the way it bends; legs of more joints give way joint by joint.
    private static void Reach(Transform[] leg, Vector3 to)
    {
        var foot = leg[leg.Length - 1];
        if (leg.Length > 3)
        {
            for (int round = 0; round < 4 && (foot.position - to).sqrMagnitude > 1e-6f; round++)
                for (int i = leg.Length - 2; i >= 0; i--) Swing(leg[i], foot.position, to);
            return;
        }
        Vector3 hip = leg[0].position, knee = leg[1].position, thigh = hip - knee, shin = foot.position - knee, bend = Vector3.Cross(thigh, shin);
        float a = thigh.magnitude, b = shin.magnitude;
        if (a > .001f && b > .001f && bend.sqrMagnitude > 1e-8f)
        {
            float far = Mathf.Clamp((to - hip).magnitude, Mathf.Abs(a - b) + .001f, (a + b) * .999f);
            float wants = Mathf.Acos(Mathf.Clamp((a * a + b * b - far * far) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            Turn(leg[1], wants - Vector3.Angle(thigh, shin), bend.normalized);
        }
        Swing(leg[0], foot.position, to);
    }

    private static void Swing(Transform joint, Vector3 from, Vector3 to)
    {
        Vector3 was = from - joint.position, shall = to - joint.position, axis = Vector3.Cross(was, shall);
        if (axis.sqrMagnitude > 1e-12f) Turn(joint, Vector3.Angle(was, shall), axis.normalized);
    }

    // A foot lies on the ground as it did, whatever the leg does.
    private static void Hold(Transform foot, Vector3 side, Vector3 over)
    {
        Swing(foot, foot.position + foot.TransformVector(Vector3.right), foot.position + side);
        var now = foot.TransformVector(Vector3.up);
        Vector3 a = Vector3.ProjectOnPlane(now, side), b = Vector3.ProjectOnPlane(over, side), axis = Vector3.Cross(a, b);
        if (axis.sqrMagnitude > 1e-12f) Turn(foot, Vector3.Angle(a, b), axis.normalized);
    }

    /// <summary>Moves the whole body and leans it about its feet.</summary>
    internal void Push(Vector3 move, float degrees, Vector3 axis)
    {
        if (_top == null || _top.parent == null) return;
        // DD2 mirrors the enemies' side: the turn is worked out in the frame the first bone is placed in.
        var home = _top.parent.worldToLocalMatrix;
        var turn = Quaternion.AngleAxis(home.determinant < 0f ? -degrees : degrees, home.MultiplyVector(axis).normalized);
        var feet = home.MultiplyPoint3x4(Actor.transform.position);
        _top.localPosition = feet + turn * (_top.localPosition - feet) + home.MultiplyVector(move);
        _top.localRotation = turn * _top.localRotation;
    }

    /// <summary>Gives DD2 its pose back.</summary>
    internal void Restore()
    {
        if (!_changed) return;
        _changed = false;
        Put(_placesNow, _turnsNow);
    }

    /// <summary>What they hold that strikes.</summary>
    internal IEnumerable<SkinnedMeshRenderer> Weapons() => Actor == null ? Enumerable.Empty<SkinnedMeshRenderer>() : Actor.GetComponentsInChildren<SkinnedMeshRenderer>()
        .Where(part => part.enabled && !part.forceRenderingOff && part.sharedMesh != null && BlowRules.IsWeapon(part.sharedMesh.name));

    /// <summary>The bones of their hands and feet, or of the hands alone.</summary>
    internal IEnumerable<Transform> Limbs(bool hands) => _bones.Where(bone => bone != null && BlowRules.IsLimb(bone.name, hands));

    /// <summary>One of the things they carry, by a part of its name.</summary>
    internal SkinnedMeshRenderer Carries(string what) => Actor == null ? null : Actor.GetComponentsInChildren<SkinnedMeshRenderer>()
        .FirstOrDefault(part => part.enabled && part.sharedMesh != null && part.sharedMesh.name.IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0);
}
