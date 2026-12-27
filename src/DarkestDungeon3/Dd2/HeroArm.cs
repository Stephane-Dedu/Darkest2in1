using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>The left arm of a hero from an export, laid where none of his own motions takes it. His elbow is a hinge, the
/// roll of his wrist runs through two bones of the forearm, and his hand has a palm. Bones that are only turned the
/// shortest way to their goal break all three: the elbow bends sideways and the foe sees the back of the hand.</summary>
internal sealed class HeroArm
{
    // The export's axes in a left arm: every bone lies along -x, the elbow and the fingers bend about y, the palm looks to -z.
    private static readonly Vector3 Along = Vector3.left, Hinge = Vector3.up, Palm = Vector3.back;
    private static readonly (float Spread, float Bend)[] Of = { (0, 1), (1.2f, .9f), (.35f, .95f), (-.55f, 1), (-1.5f, 1.12f) };

    private readonly Transform _upper, _elbow, _fore, _roll, _halfRoll, _hand;
    private readonly Transform[] _fingers;       // the thumb and four fingers, three joints each
    private readonly Quaternion[] _straight;
    private readonly Transform[] _bones;
    private readonly Quaternion[] _before, _clip;
    private readonly float _level;               // the wrist's roll in an arm at rest

    private HeroArm(Transform[] arm, Transform[] fingers)
    {
        (_upper, _elbow, _fore, _roll, _halfRoll, _hand) = (arm[0], arm[1], arm[2], arm[3], arm[4], arm[5]);
        _fingers = fingers;
        _straight = fingers.Select(f => f.localRotation).ToArray();
        _bones = arm.Concat(fingers).ToArray();
        (_before, _clip) = (new Quaternion[_bones.Length], new Quaternion[_bones.Length]);
        _level = Roll(_hand.localRotation);
    }

    /// <summary>The arm of a skeleton that stands as it was modelled; nothing when a bone of it is missing.</summary>
    internal static HeroArm Left(Func<string, Transform> bone)
    {
        var arm = new[] { "L_UpperArm", "L_Elbow", "L_Forearm", "L_ForeArmTwist", "L_ForeArmTwist1", "L_Hand" }.Select(bone).ToArray();
        var fingers = Enumerable.Range(0, 5).SelectMany(f => new[] { "", "1", "2" }.Select(joint => bone($"L_Finger{f}{joint}"))).ToArray();
        return arm.Concat(fingers).Any(t => t == null) ? null : new HeroArm(arm, fingers);
    }

    internal Transform Hand => _hand;
    internal Vector3 Shoulder => _upper.position;
    internal float Length => Vector3.Distance(_upper.position, _fore.position) + Vector3.Distance(_fore.position, _hand.position);
    /// <summary>The hollow of the hand, in the hand's own space.</summary>
    internal Vector3 Hollow => _fingers[6].localPosition * .85f + Palm * .05f;
    /// <summary>The way the palm looks and the way the fingers point.</summary>
    internal (Vector3 Palm, Vector3 Fingers) Ways => (_hand.rotation * Palm, _hand.rotation * Along);

    /// <summary>From here on until <see cref="End"/> the arm is laid by hand.</summary>
    internal void Begin() => Remember(_clip);

    /// <summary>What was laid since <see cref="Begin"/> counts by <paramref name="weight"/> against what the arm did before.</summary>
    internal void End(float weight) => Blend(_clip, weight);

    /// <summary>Lays the arm, from where it is now if <paramref name="weight"/> is less than 1: the wrist and the ways of the
    /// elbow, the fingers and the palm in the world, the hand as far closed as <paramref name="curl"/>.</summary>
    internal void Lay(Vector3 wrist, Vector3 elbow, Vector3 fingers, Vector3 palm, float curl, float weight)
    {
        if (weight <= 0f) return;
        Remember(_before);
        float upper = Vector3.Distance(_upper.position, _fore.position), lower = Vector3.Distance(_fore.position, _hand.position);
        var shoulder = _upper.position;
        var way = wrist - shoulder;
        if (upper < .001f || lower < .001f || way.sqrMagnitude < 1E-06f) return;
        float reach = Mathf.Clamp(way.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
        way = way.normalized;
        float along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
        var side = Vector3.ProjectOnPlane(elbow, way).normalized;
        var first = way * along + side * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        var second = way * reach - first;
        var hinge = Vector3.Cross(first, second);
        if (hinge.sqrMagnitude < 1E-10f) return;
        _upper.rotation = Quaternion.LookRotation(first, hinge) * Quaternion.Inverse(Quaternion.LookRotation(Along, Hinge));
        float bent = Vector3.Angle(first, second);
        _fore.localRotation = Quaternion.AngleAxis(bent, Hinge);
        _elbow.localRotation = Quaternion.AngleAxis(bent * .5f, Hinge);
        _hand.rotation = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(Along, Palm));
        float roll = Mathf.DeltaAngle(_level, Roll(_hand.localRotation));
        _roll.localRotation = Quaternion.AngleAxis(roll, Vector3.right);
        _halfRoll.localRotation = Quaternion.AngleAxis(roll * .5f, Vector3.right);
        Close(curl);
        Blend(_before, weight);
    }

    private void Remember(Quaternion[] kept)
    {
        for (int i = 0; i < _bones.Length; i++) kept[i] = _bones[i].localRotation;
    }

    private void Blend(Quaternion[] from, float weight)
    {
        if (weight >= 1f) return;
        for (int i = 0; i < _bones.Length; i++) _bones[i].localRotation = Quaternion.Slerp(from[i], _bones[i].localRotation, weight);
    }

    private void Close(float curl)
    {
        var (knuckle, middle, tip) = HandReach.Bent(curl);
        float spread = 13f * (1f - Mathf.Clamp01(curl));
        for (int finger = 0; finger < 5; finger++)
        {
            var (apart, bend) = Of[finger];
            for (int joint = 0; joint < 3; joint++)
            {
                int i = finger * 3 + joint;
                // The thumb closes over the others from the side, and never as far as they do.
                float angle = finger == 0 ? joint == 0 ? 0f : 12f + 26f * curl : bend * (joint == 0 ? knuckle : joint == 1 ? middle : tip);
                var turned = Quaternion.AngleAxis(-angle, Hinge);
                if (joint == 0) turned = Quaternion.AngleAxis(finger == 0 ? 14f * curl - 8f : spread * apart, Vector3.forward) * turned;
                _fingers[i].localRotation = _straight[i] * turned;
            }
        }
    }

    /// <summary>Degrees a bone is rolled about its own length, whatever way it points.</summary>
    private static float Roll(Quaternion local)
    {
        var rolled = Quaternion.Inverse(Quaternion.FromToRotation(Vector3.right, local * Vector3.right)) * local;
        return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(rolled.x, rolled.w) * Mathf.Rad2Deg);
    }
}
