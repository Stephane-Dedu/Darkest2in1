using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// The Ancestor's recordings, streamed from DD1's two voice banks, one at a time. <see cref="Ancestor"/> chooses what he
/// says and when; the Memorial plays any of them again.
/// </summary>
internal static partial class Dd1Audio
{
    private static readonly string[] VoiceBanks = { "voiceover", "voiceover_shared_courtyard" };
    private static readonly Dictionary<string, FmodEvent> Speeches = new();
    private static Fsb5Index _voices;

    private static Sounding _voice;
    private static IReadOnlyList<float> _turns = Array.Empty<float>();

    /// <summary>Reads what his recordings are called and where their texts turn. Too slow for a frame.</summary>
    private static void FindVoices(Dd1Install dd1)
    {
        string names = dd1.PathOf("audio", "master_banks", "master_bank.strings.bank");
        var banks = VoiceBanks.Select(b => dd1.PathOf("audio", "secondary_banks", b + ".bank")).Where(File.Exists).ToList();
        var voices = Fsb5Index.Load(banks);
        foreach (string bank in banks)
            foreach (var speech in FmodEvents.Load(names, bank, voices))
                Speeches[speech.Key] = speech.Value;
        _voices = voices;   // last: whoever sees it finds the speeches complete
    }

    /// <summary>A voice at the player's settings. Never quite silent: its subtitles are still read at volume zero.</summary>
    private static float VoiceGain => Mathf.Max(.0001f, .9f * Plugin.Dd1SoundVolume.Value * Dd2Voice.Setting * MasterGain());

    public static bool VoiceSpeaking => _voice != null;

    /// <summary>Which part of his text he is at, or -1 before the recording has begun.</summary>
    public static int SpeechPart
    {
        get
        {
            if (_voice?.Started != true) return -1;
            float at = _voice.Position;
            return _turns.Count(turn => turn <= at);
        }
    }

    /// <summary>He has a recording of this line of DD1's ("/vo/bad/trap_01").</summary>
    public static bool CanSay(string audioEvent) => Ensure() && _voices != null && audioEvent != null
        && Speeches.TryGetValue(audioEvent, out var speech) && speech.Samples.Any(_voices.Has);

    /// <summary>Says a line of DD1's, in any of its takes.</summary>
    public static bool Say(string audioEvent)
    {
        if (!CanSay(audioEvent)) return false;
        var speech = Speeches[audioEvent];
        var takes = speech.Samples.Where(_voices.Has).ToList();
        Speak(takes[Rng.Next(takes.Count)], speech.Marks);
        return true;
    }

    private static void Speak(string sample, IReadOnlyList<float> turns)
    {
        HushVoice();
        _turns = turns;
        _voice = new Sounding(sample, false, among: _voices) { Loudness = VoiceGain, Target = VoiceGain };
    }

    /// <summary>He breaks off.</summary>
    public static void HushVoice(float seconds = .3f)
    {
        NarrationSample = null;
        if (_voice == null) return;
        _voice.Leave(seconds);
        Leaving.Add(_voice);
        _voice = null;
    }

    private static void TickVoice(float seconds)
    {
        if (_voice == null) return;
        _voice.Target = VoiceGain;
        if (_voice.Tick(seconds)) return;
        _voice.Close();
        _voice = null;
        NarrationSample = null;
    }

    // ---- the Memorial ----

    /// <summary>The recording the Memorial is playing again, or null.</summary>
    public static string NarrationSample { get; private set; }

    public static bool HasNarration(string sample) => Ensure() && _voices?.Has(sample) == true;

    /// <summary>Plays a recording, or stops it if it is the one that plays.</summary>
    public static void PlayNarration(string sample)
    {
        bool stop = NarrationSample == sample;
        HushVoice();
        if (stop || !HasNarration(sample)) return;
        Speak(sample, Array.Empty<float>());
        NarrationSample = sample;
    }

    public static void StopNarration()
    {
        if (NarrationSample != null) HushVoice();
    }
}
