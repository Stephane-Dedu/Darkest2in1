using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private MaterialPropertyBlock _partTint;
    private MaterialPropertyBlock _paintTint;

    private float Detail => _painted ? PaintedPacks.Detail : 0f;

    private void DrawPart(in SceneMesh part, Matrix4x4 space, Camera cam)
    {
        float now = Time.unscaledTime;
        var paint = space.determinant < 0f ? part.Turned : part.Paint;
        var pose = space * part.Local;
        bool plain = Void <= 0f && _past <= 0f;
        var (strength, light) = Void <= 0f ? (1f, Color.white) : _stars.Swallowed(part.Part.Kind, atTheLens: part.Paint.renderQueue >= AtTheLens);
        if (_past > 0f)
        {
            var (left, shade) = Faded(part);
            strength *= left;
            light *= shade;
        }
        if (_shot.On)
        {
            light *= _shot.Light;
            if (part.Paint.renderQueue >= AtTheLens) strength *= 1f - Mathf.Clamp01(_shot.View.Dark * 1.6f);   // DD1 takes the foreground away
            plain = false;
        }
        if (Burning && part.Paint.renderQueue >= AtTheLens)
        {
            strength *= _sheet.NearestBehind;
            plain = false;
        }
        switch (part.Part.Kind)
        {
            case PaintedScenery.Kind.Fire:
            case PaintedScenery.Kind.Sparks:
                part.Motion.Show(now);
                break;
            case PaintedScenery.Kind.Hearth:
                light *= PaintedScenery.Hearth(now, part.Part.Clump);
                plain = false;
                break;
            case PaintedScenery.Kind.Flame:
                if (PaintedScenery.Drawing(now, part.Part.Clump, part.Drawings) != part.Part.Drawing) return;
                break;
            case PaintedScenery.Kind.Glow:
                var colour = part.Paint.GetColor("_Color");
                strength *= PaintedScenery.Glow(now, part.Index, colour.b > colour.r);
                plain = false;
                break;
            case PaintedScenery.Kind.Mist:
                var (x, thickness) = PaintedScenery.Drift(now, part.Index);
                pose *= Matrix4x4.Translate(new Vector3(x, 0f, 0f));
                strength *= thickness;
                plain = false;
                break;
            case PaintedScenery.Kind.Shaft:
                strength *= PaintedScenery.Shaft(now, part.Index);
                plain = false;
                break;
        }
        if (strength <= 0f) return;
        Graphics.DrawMesh(part.Mesh, pose, paint, Layer, cam, 0, plain ? null : Tint(paint, light, strength),
            ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
    }

    /// <summary>A part's own colour in another light, thinner by <paramref name="strength"/>.</summary>
    private MaterialPropertyBlock Tint(Material paint, Color light, float strength)
    {
        bool solid = paint.HasProperty("_BaseColor");
        var colour = paint.GetColor(solid ? "_BaseColor" : "_Color");
        colour = new Color(colour.r * light.r, colour.g * light.g, colour.b * light.b, colour.a * strength);
        if (!solid) return Strength(colour, 1f);
        _paintTint ??= new MaterialPropertyBlock();
        _paintTint.SetColor("_BaseColor", colour);
        return _paintTint;
    }

    private MaterialPropertyBlock Strength(Color colour, float strength)
    {
        colour.a *= strength;
        _partTint ??= new MaterialPropertyBlock();
        _partTint.SetColor("_Color", colour);
        return _partTint;
    }
}
