using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using FMOD;
using FMODUnity;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// DD1's sounds, by the names of its events ("/general/party/eat"). What an event plays, when, how loud and on what
/// condition is DD1's own (<see cref="FmodEvents"/>).
/// </summary>
internal static partial class Dd1Audio
{
    private static Dictionary<string, FmodEvent> _events = new();
    private static readonly HashSet<string> Missing = new();
    private const float GroundLevel = .7f, WornLevel = .5f;

    /// <summary>How many events were asked for so far: whoever has a plain sound to add can tell that a better one was played.</summary>
    public static int Played { get; private set; }

    /// <summary>Plays an event. Some of its sounds may ask for a value ("result_category"); one that is not given is 0.</summary>
    public static void Play(string name, params (string Parameter, float Value)[] values) => Play(name, 1f, 0f, values);

    public static void PlayAfter(float seconds, string name) => Play(name, 1f, 0f, seconds);

    public static void Play(string name, float level, float pan, params (string Parameter, float Value)[] values) => Play(name, level, pan, 0f, values);

    private static void Play(string name, float level, float pan, float after, params (string Parameter, float Value)[] values)
    {
        Played++;
        if (!Ensure() || level <= 0f) return;
        if (!_events.TryGetValue(name, out var sound))
        {
            if (Missing.Add(name)) Plugin.Log.LogInfo("[audio] DD1 has no sound called " + name);
            return;
        }
        foreach (var layer in sound.Sounding(values))
            if (!layer.Round)   // what goes round belongs to a place, and is one of its beds
                PlaySample(layer.Samples[Rng.Next(layer.Samples.Count)], level * layer.Loudness, pan, after + layer.At, layer.Speed);
    }

    /// <summary>The banks these events play from are opened in the background, so that the first of them is not late.</summary>
    public static void Expect(IEnumerable<string> names)
    {
        if (!Ensure()) return;
        Warm(names.SelectMany(n => _events.TryGetValue(n, out var sound) ? sound.Samples : Enumerable.Empty<string>())
            .Select(sample => _index.TryGet(sample, out var chunk, out _) ? chunk : null).Where(chunk => chunk != null).Distinct());
    }

    /// <summary>The way out of a room or a hall opens, or falls shut behind the party. Every zone has its own.</summary>
    public static void Door(bool opens)
    {
        string way = opens ? "/general/map/door_open_" : "/general/map/door_close_";
        Play(way + (CurrentZone != null && _events.ContainsKey(way + CurrentZone) ? CurrentZone : "crypts"));
    }

    private const string Scratch = "/ui/shared/text_loop";
    private static float _scratchedAt;

    /// <summary>A line is being written: DD1's quill scratches on as long as letters come.</summary>
    public static void Letter()
    {
        const float Apart = .0824f;   // the event is one sound over and over, this far apart
        if (Time.unscaledTime - _scratchedAt < Apart || !Ensure() || !_events.TryGetValue(Scratch, out var sound) || sound.Layers.Count == 0) return;
        _scratchedAt = Time.unscaledTime;
        var layer = sound.Layers[0];
        PlaySample(layer.Samples[Rng.Next(layer.Samples.Count)], layer.Loudness, 0f, 0f, layer.Speed);
    }

    private static float _torch;

    /// <summary>The last of the torch is heard going.</summary>
    private static void HearTorch(bool inside, float light)
    {
        if (inside && _torch > 0f && light <= 0f) Play("/general/map/torch_out");
        _torch = inside ? light : 0f;
    }

    private static void PlaySample(string sample, float loudness, float pan, float after, float speed)
    {
        if (loudness < .001f || !_index.TryGet(sample, out var chunk, out int place)) return;   // some layers are turned all the way down
        try
        {
            var core = RuntimeManager.CoreSystem;
            if (!TryBank(chunk, out var bank) || bank.getSubSound(place, out var sound) != RESULT.OK) return;
            core.getMasterChannelGroup(out var master);
            if (core.playSound(sound, master, paused: true, out var channel) != RESULT.OK) return;
            channel.setVolume(Plugin.Dd1SoundVolume.Value * SfxGain() * loudness);
            if (pan != 0f) channel.setPan(Mathf.Clamp(pan, -1f, 1f));
            if (speed != 1f) channel.setPitch(speed);
            if (after > 0f)
            {
                core.getSoftwareFormat(out int rate, out _, out _);
                channel.getDSPClock(out _, out ulong now);
                channel.setDelay(now + (ulong)(after * rate), 0, false);
            }
            channel.setPaused(false);
        }
        catch (Exception ex)
        {
            if (Missing.Add(sample)) Plugin.Log.LogWarning("[audio] " + sample + ": " + ex.Message);
        }
    }

    /// <summary>One of the heroes sets a foot down: the ground sounds, and what they wear. DD1 has an event for every kind
    /// of both. It keeps the ground far below the rest; here the party runs through big open places, and is heard.</summary>
    public static void Footstep(string hero, float level = 1f, float pan = 0f)
    {
        Play("/general/party/foot_assets_surfaces/" + (_ground ?? "stone"), GroundLevel * level, pan);
        if (hero != null) Play("/general/party/foot_assets_heroes/" + (hero == ExperimentalHeroes.Vilhelm ? ExperimentalHeroes.VilhelmDonor : hero), WornLevel * level, pan);
    }
}
