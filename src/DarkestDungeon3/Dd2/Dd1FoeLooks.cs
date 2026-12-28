using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Combat;
using Assets.Code.Rendering.MaterialPropertyBlocks;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// How DD1's monsters look on the bodies DD2 lends them: some smaller or larger, some in colours of their own. DD2's own
/// enemies share those bodies, so only the figure in the fight is changed, never what it is made from.
/// </summary>
internal static class Dd1FoeLooks
{
    private const float OutOfTheDark = 1.8f;

    private static readonly Dictionary<ActorBhv, Look> Worn = new();
    private static bool _dark;
    private static float _seen = -1f;

    /// <summary>An altar of the past has called the ones of this fight: they stand there black at first, and then the light
    /// of the altar finds them.</summary>
    internal static void FromTheDark() => (_dark, _seen) = (true, -1f);

    /// <summary>How much of the light is back on whom an altar has called: 0 black, 1 all of it.</summary>
    internal static float Lit
    {
        get
        {
            if (!_dark) return 1f;
            if (_seen < 0f)
            {
                if (Dd2Combat.InFight && Dd2Combat.CoverAlpha > .35f) return 0f;
                _seen = Time.unscaledTime;
                Dd1Audio.Play("/general/char/summon_enemy");
            }
            return Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - _seen) / OutOfTheDark);
        }
    }

    /// <summary>Every frame of a fight: DD2 brings figures in, takes them away and gives them another body as they fall.</summary>
    internal static void Tick(List<CombatActorBhv> fighters)
    {
        foreach (var fighter in fighters)
        {
            var figure = fighter.CachedActorBhv;
            if (figure == null || figure.CharacterRoot == null) continue;
            var foe = figure.GetActorGuid() == 0 ? null : Dd1FoeClasses.Of(figure.ActorInstance?.ActorDataId);
            if (Worn.TryGetValue(figure, out var look) && look.Foe != foe)
            {
                look.Remove(figure);
                Worn.Remove(figure);
                look = null;
            }
            if (foe == null) continue;
            if (look == null) Worn[figure] = look = new Look(figure, foe);
            look.Keep(figure);
        }
    }

    internal static void End()
    {
        foreach (var look in Worn) look.Value.Remove(look.Key);
        Worn.Clear();
        _dark = false;
    }

    /// <summary>Body and colours of one figure.</summary>
    internal sealed class Look
    {
        private const uint OverTheArena = 12;   // the place's grading has 10, the light round a figure pointed at 8

        private readonly MaterialPropertyOverride _tint = new("_ColorTintColor", Color.white, MaterialPropertyBlendType.Override);
        private readonly MaterialPropertyOverride _strength = new("_ColorTintIntensity", 1f), _whole = new("_ColorTintOpacity", 1f), _saturation;
        private readonly List<MaterialPropertyBhv> _blocks = new();
        private readonly Vector3 _size;
        private bool _called;

        internal Look(ActorBhv figure, Dd1Foe foe)
        {
            Foe = foe;
            _size = figure.CharacterRoot.localScale;
            _saturation = new MaterialPropertyOverride("_Saturation", Body.Saturation);
            _called = !Body.Voice || DrawnFoes.Stands(foe);     // a drawing calls by itself
            if (!_called) Dd1Cries.Expect(foe);
        }

        internal Dd1Foe Foe { get; }
        private Dd1FoeBody Body => Foe.Body;

        private static Object Source => Driver.Instance;
        private IEnumerable<MaterialPropertyOverride> All => new[] { _tint, _strength, _whole, _saturation };

        internal void Keep(ActorBhv figure)
        {
            var size = _size * Body.Scale;
            if (figure.CharacterRoot.localScale != size) figure.CharacterRoot.localScale = size;
            float lit = Lit;
            if (!_called && (_dark ? lit > .1f : Dd2Combat.CoverAlpha <= .35f))
            {
                _called = true;
                Dd1Cries.Comes(Foe);
            }
            if (Body.Tint == null && Body.Saturation == 1f && lit >= 1f && _blocks.Count == 0) return;
            if (!_blocks.SequenceEqual(figure.MaterialPropertyBlocks)) Wear(figure);
            if (_blocks.Find(b => b != null) is not { } block) return;
            var place = Theirs(block, _tint)?.Color ?? Color.white;
            var tint = Body.Tint == null ? place : new Color(place.r * Body.Tint[0], place.g * Body.Tint[1], place.b * Body.Tint[2], place.a);
            tint = new Color(tint.r * lit, tint.g * lit, tint.b * lit, tint.a);
            if (_tint.Color != tint) _tint.Color = tint;
            float strength = Theirs(block, _strength)?.Float ?? 1f;
            if (_strength.Float != strength) _strength.Float = strength;
        }

        private void Wear(ActorBhv figure)
        {
            Undress();
            foreach (var block in figure.MaterialPropertyBlocks)
            {
                _blocks.Add(block);
                if (block != null) foreach (var value in All) block.AddOverride(value, OverTheArena, 1f, Source);
            }
        }

        internal void Remove(ActorBhv figure)
        {
            if (figure != null && figure.CharacterRoot != null) figure.CharacterRoot.localScale = _size;
            Undress();
        }

        private void Undress()
        {
            foreach (var block in _blocks.Where(b => b != null))
                foreach (var value in All) block.RemoveOverride(value, Source);
            _blocks.Clear();
        }

        // What DD2 gives this figure without us.
        private static MaterialPropertyOverride Theirs(MaterialPropertyBhv block, MaterialPropertyOverride ours)
        {
            if (block.TryGetPropertyDataByName(ours.PropertyName, out var values))
                for (int i = values.NumOverrides - 1; i > 0; i--)
                    if (values.GetWeightForIndex(i) > 0f && values.GetSourceObjectForIndex(i) != Source) return values[i];
            return null;
        }
    }
}
