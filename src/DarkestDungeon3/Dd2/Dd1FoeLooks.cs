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
    private static readonly Dictionary<ActorBhv, Look> Worn = new();

    /// <summary>Every frame of a fight: DD2 brings figures in, takes them away and gives them another body as they fall.</summary>
    internal static void Tick(List<CombatActorBhv> fighters)
    {
        foreach (var fighter in fighters)
        {
            var figure = fighter.CachedActorBhv;
            if (figure == null || figure.CharacterRoot == null) continue;
            var body = figure.GetActorGuid() == 0 ? null : Dd1FoeClasses.Of(figure.ActorInstance?.ActorDataId)?.Body;
            if (Worn.TryGetValue(figure, out var look) && look.Body != body)
            {
                look.Remove(figure);
                Worn.Remove(figure);
                look = null;
            }
            if (body == null) continue;
            if (look == null) Worn[figure] = look = new Look(figure, body);
            look.Keep(figure);
        }
    }

    internal static void End()
    {
        foreach (var look in Worn) look.Value.Remove(look.Key);
        Worn.Clear();
    }

    /// <summary>Body and colours of one figure.</summary>
    internal sealed class Look
    {
        private const uint OverTheArena = 12;   // the place's grading has 10, the light round a figure pointed at 8

        private readonly MaterialPropertyOverride _tint = new("_ColorTintColor", Color.white, MaterialPropertyBlendType.Override);
        private readonly MaterialPropertyOverride _strength = new("_ColorTintIntensity", 1f), _whole = new("_ColorTintOpacity", 1f), _saturation;
        private readonly List<MaterialPropertyBhv> _blocks = new();
        private readonly Vector3 _size;

        internal Look(ActorBhv figure, Dd1FoeBody body)
        {
            Body = body;
            _size = figure.CharacterRoot.localScale;
            _saturation = new MaterialPropertyOverride("_Saturation", body.Saturation);
        }

        internal Dd1FoeBody Body { get; }

        private static Object Source => Driver.Instance;
        private IEnumerable<MaterialPropertyOverride> All => new[] { _tint, _strength, _whole, _saturation };

        internal void Keep(ActorBhv figure)
        {
            var size = _size * Body.Scale;
            if (figure.CharacterRoot.localScale != size) figure.CharacterRoot.localScale = size;
            if (Body.Tint == null && Body.Saturation == 1f) return;
            if (!_blocks.SequenceEqual(figure.MaterialPropertyBlocks)) Wear(figure);
            if (_blocks.Find(b => b != null) is not { } block) return;
            var place = Theirs(block, _tint)?.Color ?? Color.white;
            var tint = Body.Tint == null ? place : new Color(place.r * Body.Tint[0], place.g * Body.Tint[1], place.b * Body.Tint[2], place.a);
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
