using System.Collections.Generic;
using Assets.Code.Actor;
using Assets.Code.Rendering;
using Assets.Code.Rendering.MaterialPropertyBlocks;
using DarkestDungeon3.Core.Dungeon;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace DarkestDungeon3.Dd2;

/// <summary>Use DD2's warm combat material settings for the corridor and fights in place.</summary>
internal sealed class HeroCombatPalette
{
    // Owner's reference is a Foetor fight. Its native material preset replaces the prefab's blue shadow colour
    // and supplies that battle's hero colour controls, without loading an arena scene.
    private const string Asset = "Assets/Data/Affinity/MaterialPropertySettings/combat_arenas/MaterialPropertySettings_Combat_Arena_Farm.asset";
    private readonly Object _source;
    private AsyncOperationHandle<MaterialPropertySettings> _load;
    private static IResourceLocation _presetLocation;
    private bool _started, _reported;
    private readonly Dictionary<ActorBhv, int> _applied = new();
    // The arena preset assumes DD2's final scene grading: its 1.6 grey tint intensity and 1.5 brightness wash out the
    // models here. Keep the warm shadow palette, lower the lift.
    private readonly MaterialPropertyOverride[] _ungraded;

    // The road's cameras finish their picture with the menu's colour table, which turns neutral cloth blue, brightens
    // blue by a third and pales warm colours; its tint balances that. A fight in place is not graded, so its tint and
    // saturation are what the two come to together: a hero keeps his colours from one picture to the other (fitted to
    // the table over cloth, leather, steel and skin in every place's light, at most 3 of 100 apart).
    private static readonly Color RoadTint = new(0.96f, 0.9f, 0.74f, 1f);
    private static readonly Color FightTint = new(1f, 0.985f, 0.985f, 1f);
    private const float RoadSaturation = 1.1f, FightSaturation = 0.95f;
    private readonly Color _tint;
    private float _gain = 1.25f;
    internal const float LampLevel = 1.4f;
    private readonly Dictionary<ActorBhv, Own> _own = new();

    internal HeroCombatPalette(Object source, bool corridor = false)
    {
        _source = source;
        _tint = corridor ? RoadTint : FightTint;
        _ungraded = new[] { new MaterialPropertyOverride("_ColorTintIntensity", 1f),
            new MaterialPropertyOverride("_Saturation", corridor ? RoadSaturation : FightSaturation) };
    }

    private sealed class Own
    {
        public readonly MaterialPropertyOverride Brightness = new("_Brightness", 1.25f);

        public readonly MaterialPropertyOverride Tint = new("_ColorTintColor", Color.white,
            MaterialPropertyBlendType.Override);

        public readonly ActorLamps Lamps;
        public HeroLight Light = HeroLight.None;
        public Own(UnityEngine.Object source) => Lamps = new ActorLamps(source);
    }

    internal void Brighten(float modelGain)
    {
        float gain = 1.25f * modelGain;
        if (_gain == gain) return;
        // Mutate the registered override: AddOverride with the same source only updates its weight.
        // The combined camera draws the actors directly into the scenery depth buffer. The
        // legacy hero-only brightening blit cannot be applied to that whole image.
        _gain = gain;
        foreach (var own in _own.Values) Refresh(own);
    }

    internal void Light(ActorBhv actor, in HeroLight light, float height)
    {
        if (!(actor == null) && _own.TryGetValue(actor, out var own))
        {
            // A lamp's colour is the place's own, whatever balances the picture as a whole.
            var tint = RoadTint.linear;
            float level = LampLevel / (1f + _gain);
            own.Lamps.Follow(actor, in light, height, new Color(level / tint.r, level / tint.g, level / tint.b));
            var now = own.Lamps.Now.Unlit();
            if (!own.Light.Near(in now))
            {
                own.Light = now;
                Refresh(own);
            }
        }
    }

    private void Refresh(Own own)
    {
        float most = Mathf.Max(own.Light.R, Mathf.Max(own.Light.G, own.Light.B));
        own.Brightness.Float = (1f + _gain) * most - 1f;
        var tint = _tint.linear;
        own.Tint.Color = new Color(tint.r * own.Light.R / most, tint.g * own.Light.G / most, tint.b * own.Light.B / most,
            1f).gamma;
    }

    private static IResourceLocation FindPreset()
    {
        if (_presetLocation != null) return _presetLocation;
        // The shipping catalog exposes GUID keys; the asset path is an InternalId, not a loadable key.
        foreach (var locator in Addressables.ResourceLocators)
            foreach (var key in locator.Keys)
                if (locator.Locate(key, typeof(MaterialPropertySettings), out var locations))
                    foreach (var location in locations)
                        if (string.Equals(location.InternalId, Asset, System.StringComparison.OrdinalIgnoreCase))
                            return _presetLocation = location;
        return null;
    }

    internal void Apply(ActorBhv actor)
    {
        if (!_started)
        {
            _started = true;
            var location = FindPreset();
            if (location != null) _load = Addressables.LoadAssetAsync<MaterialPropertySettings>(location);
            else Plugin.Log.LogWarning("[hero-palette] Foetor combat material preset was not found in the installed catalog");
        }
        if (!_load.IsValid() || !_load.IsDone || actor == null || actor.IsLoading || !actor.IsInitialized) return;
        if (_load.Status != AsyncOperationStatus.Succeeded || _load.Result == null)
        {
            if (!_reported) Plugin.Log.LogWarning("[hero-palette] combat palette unavailable: " + _load.OperationException?.Message);
            _reported = true;
            return;
        }
        int count = actor.MaterialPropertyBlocks.Count;
        int signature = count;
        foreach (var block in actor.MaterialPropertyBlocks)
            signature = unchecked(signature * 31 + (block != null ? block.GetInstanceID() : 0));
        if (count == 0 || _applied.TryGetValue(actor, out int previous) && previous == signature) return;
        _load.Result.AddTarget(actor, 10, _source, 1f);
        if (!_own.TryGetValue(actor, out var own)) _own.Add(actor, own = new Own(_source));
        Refresh(own);
        foreach (var block2 in actor.MaterialPropertyBlocks)
        {
            var ungraded = _ungraded;
            foreach (var value in ungraded) block2.AddOverride(value, 11u, 1f, _source);
            block2.AddOverride(own.Brightness, 11u, 1f, _source);
            block2.AddOverride(own.Tint, 11u, 1f, _source);
        }
        _applied[actor] = signature;
        Plugin.Log.LogInfo($"[hero-palette] {actor.GetActorGuid()}: Foetor combat materials applied ({count} blocks)");
    }

    internal void Clear()
    {
        if (_started && _load.IsValid() && _load.IsDone && _load.Status == AsyncOperationStatus.Succeeded
            && _load.Result != null)
        {
            foreach (var actor in _applied.Keys)
            {
                if (!(actor != null)) continue;
                _load.Result.RemoveTarget(actor, _source);
                Own found;
                Own own = _own.TryGetValue(actor, out found) ? found : null;
                foreach (var block in actor.MaterialPropertyBlocks)
                {
                    var ungraded = _ungraded;
                    foreach (var value in ungraded) block.RemoveOverride(value, _source);
                    if (own != null)
                    {
                        block.RemoveOverride(own.Brightness, _source);
                        block.RemoveOverride(own.Tint, _source);
                    }
                }
            }
        }
        foreach (var value2 in _own.Values) value2.Lamps.Remove();
        _own.Clear();
        _applied.Clear();
    }

    internal void Dispose()
    {
        Clear();
        if (_started && _load.IsValid()) Addressables.Release(_load);
    }
}
