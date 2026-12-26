using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;
using FMOD;
using FMODUnity;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>Music, ambience and distant noises, all streamed from the banks of both games and faded into one another.</summary>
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
            Fsb5Index.Chunk chunk;
            int place;
            if (among != null ? !among.TryGet(sample, out chunk, out place) : !Find(sample, out chunk, out place)) return null;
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
        public void Pan(float pan) { if (Started) _channel.setPan(pan); }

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
        private readonly float _clear;
        private float _pan;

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

        /// <summary>It moves to this side.</summary>
        public void Toward(float pan, float seconds)
        {
            _pan = Mathf.MoveTowards(_pan, pan, 1.5f * seconds);
            _strand?.Pan(_pan);
        }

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

    private static readonly Dictionary<Soundscape.Bed, Sounding> Round = new();
    private static readonly List<Soundscape.Bed> Over = new();

    /// <summary>The recordings that go round. One that the next place has too plays on.</summary>
    private static void PlayBeds(Soundscape place, float darkness, float loudness, Soundscape house, float inside)
    {
        foreach (var bed in Round.Values) bed.Target = 0f;
        Want(place, loudness);
        Want(house, inside);
        Over.Clear();
        foreach (var bed in Round) if (bed.Value.Target <= 0f) Over.Add(bed.Key);
        foreach (var bed in Over)
        {
            Round[bed].Leave(1.5f);
            Leaving.Add(Round[bed]);
            Round.Remove(bed);
        }

        void Want(Soundscape where, float level)
        {
            if (where == null) return;
            foreach (var bed in where.Beds)
            {
                float own = level * bed.Heard(darkness);
                if (own <= .001f) continue;
                if (!Round.TryGetValue(bed, out var sounding)) Round[bed] = sounding = new Sounding(bed.Sample, true, bed.Pan);
                sounding.Target = Mathf.Max(sounding.Target, own);
            }
        }
    }

    private const string Crackle = "amb_city_tile_fire_loop_08";
    private const float CrackleLevel = .7f;
    private static Sounding _fire;

    /// <summary>The fires in sight: louder as the party comes near, from the side they burn on.</summary>
    private static void PlayFires((float Loudness, float Pan) heard, float loudness)
    {
        float own = heard.Loudness * loudness * CrackleLevel;
        if (_fire == null)
        {
            if (own <= .001f || !Find(Crackle, out _, out _)) return;
            _fire = new Sounding(Crackle, true, heard.Pan);
        }
        _fire.Target = own;
        _fire.Seconds = .8f;
        if (heard.Loudness > 0f) _fire.Toward(heard.Pan, Time.unscaledDeltaTime);
        if (own > .001f || _fire.Loudness > 0f) return;
        _fire.Close();
        _fire = null;
    }

    private static readonly Dictionary<string, List<string>> Families = new();

    /// <summary>The recordings of a family of noises: the one that has its name, or all that add no more than a number to it.</summary>
    private static IReadOnlyList<string> Recordings(string family)
    {
        if (Families.TryGetValue(family, out var known)) return known;
        var all = Find(family, out _, out _) ? new List<string> { family }
            : _index.Names.Concat(_regions?.Names ?? Enumerable.Empty<string>()).Where(n => n.Length > family.Length + 1
                && n.StartsWith(family + "_", StringComparison.OrdinalIgnoreCase) && char.IsDigit(n[family.Length + 1])).ToList();
        return Families[family] = all;
    }

    private const float NoiseLevel = 1.5f;

    /// <summary>The noises of a place, one every few seconds; those of the place before die away.</summary>
    private static void PlayNoises(Soundscape place, float darkness, float loudness)
    {
        if (place != _noisePlace)
        {
            foreach (var voice in Noises) voice.Leave(1.5f);
            _noisePlace = place;
        }
        if (loudness <= 0f) return;
        if (Distance.Next(place, darkness, Time.unscaledDeltaTime, Recordings) is not { } heard) return;
        float own = loudness * heard.Level * NoiseLevel;
        Noises.Add(new Sounding(heard.Sample, false, heard.Pan, heard.Clear) { Loudness = own, Target = own });
    }

    /// <summary>All that is heard around the party: the place, its dark, and the building whose window is open.</summary>
    private static void Surround(Soundscape place, float darkness, float loudness, Soundscape house = null, (float, float) fires = default)
    {
        PlayBeds(place, darkness, house == null ? loudness : loudness * .3f, house, loudness);
        PlayNoises(house ?? place, darkness, loudness);
        PlayFires(fires, loudness);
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
        foreach (var bed in Round.Values) bed.Tick(seconds);
        _fire?.Tick(seconds);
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
