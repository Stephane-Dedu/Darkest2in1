using System.Collections.Generic; // woven
using Assets.Code.Actor; // woven
using Assets.Code.Rendering.MaterialPropertyBlocks; // woven
using DarkestDungeon3.Core.Dungeon; // woven
using HarmonyLib; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Dd2;

internal sealed class ActorLamps
{
    private const string Switch = "FAKE_POINT_LIGHTS";
    private const uint Under = 1u;
    private const float FigureHeight = 4f, Chest = 2.2f, Distance = 7f, Reach = 13f, AtTheChest = 0.8f;
    private static readonly Dictionary<MaterialPropertyBhv, ActorLamps> Lit = new();
    private readonly Lamp _right = new("_KeyPoint");
    private readonly Lamp _left = new("_BackPoint");
    private readonly MaterialPropertyOverride[] _all;
    private readonly List<MaterialPropertyBhv> _blocks = new();
    private readonly Object _source;
    private HeroLight _shown = HeroLight.None;
    private float _height;
    private bool _yielded, _placed;

    private sealed class Lamp
    {
        public readonly MaterialPropertyOverride Colour, Power, From, Far, Falloff;

        public Lamp(string name)
        {
            Colour = new MaterialPropertyOverride(name + "Color", Color.white, MaterialPropertyBlendType.TopTwo);
            Power = new MaterialPropertyOverride(name + "Intensity", 0f);
            From = new MaterialPropertyOverride(name + "Pos", Vector3.zero);
            Far = new MaterialPropertyOverride(name + "Distance", 1f);
            Falloff = new MaterialPropertyOverride(name + "Falloff", 1f);
        }

        public void Set(in HeroLight.Lamp light, float size, bool flipped)
        {
            float power = light.Strength;
            Power.Float = power / 0.8f;
            if (!(power <= 0f))
            {
                Colour.Color = new Color(light.R / power, light.G / power, light.B / power, 1f).gamma;
                var way = new Vector3(light.X, light.Y, light.Z).normalized * 7f;
                From.Vector = new Vector3(flipped ? (0f - way.x) : way.x, Chest + way.y, way.z) * size;
                Far.Float = 169f * size * size;
            }
        }
    }

    internal ActorLamps(Object source)
    {
        _source = source;
        _all = new MaterialPropertyOverride[] { new MaterialPropertyOverride(Switch,
            MaterialPropertyBhv.MaterialPropertyType.KEYWORD), _right.Colour, _right.Power, _right.From, _right.Far,
            _right.Falloff, _left.Colour, _left.Power, _left.From, _left.Far, _left.Falloff };
    }

    internal HeroLight Now { get; private set; } = HeroLight.None;

    internal void Follow(ActorBhv actor, in HeroLight light, float height, Color glass)
    {
        if (!(actor == null))
        {
            Now = _placed ? HeroLight.Mix(Now, in light, Mathf.Min(0.1f, Time.unscaledDeltaTime) * 6f) : light;
            _placed = true;
            if (Yielded()) Now = Now.Unlit();
            Show(actor, Now.Through(glass.r, glass.g, glass.b), height);
        }
    }

    private bool Yielded()
    {
        if (!_yielded) return false;
        foreach (var block in _blocks) if (block != null && Taken(block)) return true;
        _yielded = false;
        foreach (var block2 in _blocks) if (block2 != null) Weigh(block2, 1f);
        return false;
    }

    private void Show(ActorBhv actor, in HeroLight light, float height)
    {
        if (_blocks.Count == 0 && light.Right.Strength <= 0f && light.Left.Strength <= 0f) return;
        bool same = _blocks.Count == actor.MaterialPropertyBlocks.Count;
        int i = 0;
        while (same && i < _blocks.Count)
        {
            same = _blocks[i] == actor.MaterialPropertyBlocks[i];
            i++;
        }
        if (!same)
        {
            Remove();
            foreach (var block in actor.MaterialPropertyBlocks)
            {
                _blocks.Add(block);
                if (!(block == null))
                {
                    Lit[block] = this;
                    bool taken = Taken(block);
                    _yielded |= taken;
                    var all = _all;
                    foreach (var value in all) block.AddOverride(value, 1u, taken ? 0f : 1f, _source);
                }
            }
        }
        if (!same || height != _height || !_shown.Near(in light))
        {
            _shown = light;
            _height = height;
            bool flipped = actor.transform.lossyScale.x < 0f;
            _right.Set(in light.Right, height / 4f, flipped);
            _left.Set(in light.Left, height / 4f, flipped);
        }
    }

    internal void Remove()
    {
        foreach (var block in _blocks)
        {
            if ((object)block == null) continue;
            Lit.Remove(block);
            if (!(block == null))
            {
                var all = _all;
                foreach (var value in all) block.RemoveOverride(value, _source);
            }
        }
        _blocks.Clear();
        _yielded = false;
    }

    private bool Taken(MaterialPropertyBhv block)
    {
        if (!block.TryGetPropertyDataByName(Switch, out var data)) return false;
        for (int i = 1; i < data.NumOverrides; i++)
            if (data.GetWeightForIndex(i) > 0f && data.GetSourceObjectForIndex(i) != _source) return true;
        return false;
    }

    private void Weigh(MaterialPropertyBhv block, float weight)
    {
        var all = _all;
        foreach (var value in all) block.SetOverrideWeight(value, _source, weight);
    }

    internal static void Yield(MaterialPropertyBhv block, MaterialPropertyOverride value, Object source, float weight)
    {
        if (!(weight <= 0f) && Lit.Count != 0 && !(value.PropertyName != Switch) && Lit.TryGetValue(block, out var lamps)
            && !(source == lamps._source))
        {
            lamps._yielded = true;
            lamps.Weigh(block, 0f);
        }
    }
}

[HarmonyPatch(typeof(MaterialPropertyBhv), "AddOverride")]
internal static class SkillLightAdded
{
    private static void Postfix(MaterialPropertyBhv __instance, MaterialPropertyOverride propertyOverride, float weight,
        Object sourceObject) =>
        ActorLamps.Yield(__instance, propertyOverride, sourceObject, weight);
}

[HarmonyPatch(typeof(MaterialPropertyBhv), "SetOverrideWeight")]
internal static class SkillLightWeighed
{
    private static void Postfix(MaterialPropertyBhv __instance, MaterialPropertyOverride propertyOverride,
        Object sourceObject, float weight) =>
        ActorLamps.Yield(__instance, propertyOverride, sourceObject, weight);
}
