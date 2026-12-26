using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;
using FMOD;
using FMODUnity;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>Music, ambience and distant noises, all streamed from DD1's banks and faded into one another.</summary>
internal static partial class Dd1Audio
{
    /// <summary>One recording streamed from a bank. The bank is opened in the background, so that starting one never
    /// holds up a frame.</summary>
    private sealed class Strand
    {
        public readonly string Sample;
        public readonly bool Round;
        private readonly int _place;
        private Sound _bank, _sound;
        private Channel _channel;

        public bool Started { get; private set; }
        public bool Failed { get; private set; }
        /// <summary>The mixer's clock at the end of the recording.</summary>
        public ulong End { get; private set; }

        private Strand(string sample, int place, bool round, Sound bank)
        {
            Sample = sample;
            Round = round;
            _place = place;
            _bank = bank;
        }

        public static Strand Open(string sample, bool round, Fsb5Index among = null)
        {
            if (sample == null || !(among ?? _index).TryGet(sample, out var chunk, out int place)) return null;
            var info = Info(chunk, place);
            var how = MODE._2D | MODE.CREATESTREAM | MODE.NONBLOCKING | (round ? MODE.LOOP_NORMAL : MODE.LOOP_OFF);
            var result = RuntimeManager.CoreSystem.createSound(chunk.File, how, ref info, out var bank);
            if (result == RESULT.OK) return new Strand(sample, place, round, bank);
            Plugin.Log.LogWarning($"[audio] {sample}: {result}");
            return null;
        }

        /// <summary>The bank is open and stands at the recording.</summary>
        public bool Ready
        {
            get
            {
                if (Failed) return false;
                if (!_sound.hasHandle())
                {
                    if (!Opened(_bank)) return false;
                    if (_bank.getSubSound(_place, out _sound) != RESULT.OK) { Failed = true; return false; }
                    if (Round) { _sound.setMode(MODE.LOOP_NORMAL); _sound.setLoopCount(-1); }
                }
                return Opened(_sound);
            }
        }

        private bool Opened(Sound sound)
        {
            sound.getOpenState(out var state, out _, out _, out _);
            if (state == OPENSTATE.ERROR) Failed = true;
            return state is OPENSTATE.READY or OPENSTATE.PLAYING;
        }

        /// <summary>Plays from a point in the recording, at a moment of the mixer's clock or as soon as it can.</summary>
        public void Start(float volume, ulong at = 0, uint from = 0, float pan = 0f, float clear = 1f)
        {
            var core = RuntimeManager.CoreSystem;
            core.getMasterChannelGroup(out var master);
            if (core.playSound(_sound, master, paused: true, out _channel) != RESULT.OK) { Failed = true; return; }
            core.getSoftwareFormat(out int rate, out _, out _);
            _channel.getDSPClock(out _, out ulong now);
            // A little ahead of the clock, so that where this one ends is known to the sample.
            if (at < now) at = now + (ulong)(rate / 20);
            if (from > 0) _channel.setPosition(from, TIMEUNIT.MS);
            _sound.getLength(out uint length, TIMEUNIT.PCM);
            _sound.getDefaults(out float own, out _);
            if (own > 0) End = at + (ulong)Math.Max(0, (length / (double)own - from / 1000.0) * rate);
            _channel.setDelay(at, 0, false);
            _channel.setVolume(volume);
            if (pan != 0f) _channel.setPan(pan);
            if (clear < 1f) _channel.setLowPassGain(clear);
            _channel.setPaused(false);
            Started = true;
        }

        public bool Playing => Started && _channel.isPlaying(out bool on) == RESULT.OK && on;
        public uint Position => Started && _channel.getPosition(out uint at, TIMEUNIT.MS) == RESULT.OK ? at : 0;
        public void Volume(float volume) { if (Started) _channel.setVolume(volume); }

        public void Close()
        {
            if (Started) _channel.stop();
            if (_bank.hasHandle()) _bank.release();   // FMOD waits for a bank that is still being opened
        }
    }

    /// <summary>Something heard: its loudness moves toward where it should be, and it ends when it has faded out.</summary>
    private abstract class Voice
    {
        public float Loudness, Target, Seconds = 1.5f;

        /// <summary>False once there is nothing more to hear.</summary>
        public bool Tick(float seconds)
        {
            Loudness = Mathf.MoveTowards(Loudness, Target, seconds / Mathf.Max(.05f, Seconds));
            return Play() && (Target > 0f || Loudness > 0f);
        }

        public void Leave(float seconds) { Target = 0f; Seconds = seconds; }
        protected abstract bool Play();
        public abstract void Close();
    }

    /// <summary>A single recording: a steady ambience going round, or one noise.</summary>
    private sealed class Sounding : Voice
    {
        public readonly string Sample;
        private readonly Strand _strand;
        private readonly float _pan, _clear;

        public Sounding(string sample, bool round, float pan = 0f, float clear = 1f, Fsb5Index among = null)
        {
            Sample = sample;
            _strand = Strand.Open(sample, round, among);
            _pan = pan;
            _clear = clear;
        }

        public bool Started => _strand?.Started == true;
        /// <summary>How far into the recording it is, in seconds.</summary>
        public float Position => (_strand?.Position ?? 0) / 1000f;

        protected override bool Play()
        {
            if (_strand == null || _strand.Failed) return false;
            if (!_strand.Started) { if (_strand.Ready) _strand.Start(Loudness, 0, 0, _pan, _clear); return true; }
            _strand.Volume(Loudness);
            return _strand.Playing;
        }

        public override void Close() => _strand?.Close();
    }

    /// <summary>A piece of music, part after part without a seam.</summary>
    private sealed class Tune : Voice
    {
        public readonly Score Score;
        private readonly List<Strand> _strands = new();   // the part that plays, then the one that follows it
        private uint _from;

        public Tune(Score score, uint from = 0)
        {
            Score = score;
            _from = from;
            string first = from == 0 && score.Opening != null ? score.Opening : score.Parts[0];
            Add(first);
        }

        private void Add(string part)
        {
            var strand = Strand.Open(part, part != Score.Opening && Score.Parts.Length == 1);
            if (strand != null) _strands.Add(strand);
        }

        /// <summary>How far into its part the music is, in milliseconds.</summary>
        public uint Position => _strands.Count > 0 ? _strands[0].Position : 0;

        protected override bool Play()
        {
            if (_strands.Count > 1 && _strands[1].Started && !_strands[0].Playing) { _strands[0].Close(); _strands.RemoveAt(0); }
            if (_strands.Count == 0 || _strands[_strands.Count - 1].Failed) return false;
            var last = _strands[_strands.Count - 1];
            if (!last.Started)
            {
                if (last.Ready) last.Start(Loudness, _strands.Count > 1 ? _strands[0].End : 0, _from);
                if (last.Started) _from = 0;
            }
            else if (!last.Round && _strands.Count < 2) Add(Score.After(last.Sample));
            foreach (var strand in _strands) strand.Volume(Loudness);
            return true;
        }

        public override void Close()
        {
            foreach (var strand in _strands) strand.Close();
            _strands.Clear();
        }
    }

    private static Tune _music;
    private static Sounding _steady, _dark, _house;
    private static readonly List<Voice> Leaving = new(), Noises = new();
    private static readonly DistantNoises Distance = new(new Core.Rng(Environment.TickCount));
    private static Soundscape _noisePlace;
    private static Score _silent;    // could not be played: not tried again until something else was
    private static uint _explored;   // where the exploring music broke off

    private static void PlayMusic(Score score, float loudness)
    {
        if (_music?.Score == score) { if (_music != null) _music.Target = loudness; return; }
        uint from = 0;
        if (_music != null)
        {
            bool sameSet = score != null && _music.Score.Set == score.Set;
            if (_music.Score.Set == "exploration") _explored = _music.Position;
            if (sameSet) from = _music.Position;
            // A piece with an ending of its own goes out on it.
            if (_music.Score.Ending != null && _music.Loudness > 0f && score != null)
            {
                Leaving.Add(new Sounding(_music.Score.Ending, false) { Loudness = _music.Loudness, Target = _music.Loudness });
                _music.Leave(.4f);
            }
            else _music.Leave(sameSet ? 3f : score?.Opening != null ? .6f : 1.5f);
            Leaving.Add(_music);
            _music = null;
        }
        if (score == null || score == _silent) return;
        _silent = null;
        if (from == 0 && score.Set == "exploration") from = _explored;
        bool opens = from == 0 && score.Opening != null;
        _music = new Tune(score, from) { Loudness = opens ? loudness : 0f, Target = loudness, Seconds = 3f };
    }

    private static void PlaySteady(ref Sounding current, string sample, float loudness)
    {
        if (loudness <= .001f) sample = null;
        if (current?.Sample != sample)
        {
            if (current != null) { current.Leave(1.5f); Leaving.Add(current); }
            current = sample == null || !_index.Has(sample) ? null : new Sounding(sample, true);
        }
        if (current != null) current.Target = loudness;
    }

    /// <summary>The noises of a place, one every few seconds; those of the place before die away.</summary>
    private static void PlayNoises(Soundscape place, float darkness, float loudness)
    {
        if (place != _noisePlace)
        {
            foreach (var voice in Noises) voice.Leave(1.5f);
            _noisePlace = place;
        }
        if (loudness <= 0f) return;
        if (Distance.Next(place, darkness, Time.unscaledDeltaTime, family => Candidates(family, null)) is not { } heard) return;
        float own = loudness * heard.Level;
        Noises.Add(new Sounding(heard.Sample, false, heard.Pan, heard.Clear) { Loudness = own, Target = own });
    }

    /// <summary>All that is heard around the party: the place, its dark, and the building whose window is open.</summary>
    private static void Surround(Soundscape place, float darkness, float loudness, Soundscape house = null)
    {
        float own = place == null ? 0f : loudness * place.Level, inside = house == null ? 0f : loudness * house.Level;
        PlaySteady(ref _steady, place?.Steady, own * (1f - .45f * darkness) * (house == null ? 1f : .3f));
        PlaySteady(ref _dark, place?.Dark, own * .8f * darkness);
        PlaySteady(ref _house, house?.Steady, inside);
        PlayNoises(house ?? place, darkness, house == null ? own : inside);
    }

    private static void Silence()
    {
        PlayMusic(null, 0f);
        Surround(null, 0f, 0f);
    }

    private static void Fade()
    {
        float seconds = Mathf.Min(Time.unscaledDeltaTime, .1f);
        if (_music != null && !_music.Tick(seconds) && _music.Target > 0f)
        {
            _music.Close();
            _silent = _music.Score;
            _music = null;
        }
        _steady?.Tick(seconds);
        _dark?.Tick(seconds);
        _house?.Tick(seconds);
        TickVoice(seconds);
        foreach (var voices in Passing)
            for (int i = voices.Count - 1; i >= 0; i--)
            {
                if (voices[i].Tick(seconds)) continue;
                voices[i].Close();
                voices.RemoveAt(i);
            }
    }

    private static readonly List<Voice>[] Passing = { Leaving, Noises };
}
