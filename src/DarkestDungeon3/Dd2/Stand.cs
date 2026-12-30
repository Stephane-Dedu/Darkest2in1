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

    internal Stand(CombatActorBhv actor) => Actor = actor;

    internal bool There => Actor != null && _body != null && _top != null;

    /// <summary>Takes in how they are seen now.</summary>
    internal void Remember()
    {
        Frame = Time.frameCount;
        Find();
        for (int i = 0; i < _bones.Length; i++)
            if (_bones[i] != null) (_places[i], _turns[i]) = (_bones[i].localPosition, _bones[i].localRotation);
    }

    // DD2 changes a figure's art when it dies, wakes or turns into something else.
    private void Find()
    {
        var body = SeenBody.BodiesOf(Actor).OrderByDescending(part => part.sharedMesh.vertexCount).FirstOrDefault();
        if (body == _body && _top != null) return;
        (_body, _top, _changed) = (body, null, false);
        _bones = Array.Empty<Transform>();
        if (body == null || body.bones.FirstOrDefault(bone => bone != null) is not { } top) return;
        while (top.parent != null && top.parent != Actor.transform && top.parent.GetComponent<Animator>() == null) top = top.parent;
        _top = top;
        _bones = top.GetComponentsInChildren<Transform>(true).Where(bone => bone.GetComponent<ParticleSystem>() == null).ToArray();
        (_places, _placesNow) = (new Vector3[_bones.Length], new Vector3[_bones.Length]);
        (_turns, _turnsNow) = (new Quaternion[_bones.Length], new Quaternion[_bones.Length]);
    }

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
        for (int i = 0; i < _bones.Length; i++)
            if (_bones[i] != null) (_bones[i].localPosition, _bones[i].localRotation) = (_placesNow[i], _turnsNow[i]);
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
