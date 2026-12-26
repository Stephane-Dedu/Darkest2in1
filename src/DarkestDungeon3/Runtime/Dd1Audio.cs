using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Assets.Code.Options;
using Assets.Code.UI.Options;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using FMOD;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// DD1's own music, ambience and sounds from the user's DD1 install. DD2's FMOD Studio can't load DD1's (older) banks,
/// so the sample banks (FSB5) inside them are played with FMOD's core API, straight from the bank files: music and
/// ambience stream, sounds are kept as compressed samples. DD2's regions have their ambience from DD2's banks, played the
/// same way. While our screens are up, DD2's music and sound VCAs are turned down; during a fight DD2's sounds come back
/// under DD1's battle music.
/// </summary>
internal static partial class Dd1Audio
{
    private static bool _tried, _ok;
    private static Fsb5Index _index;
    private static readonly Dictionary<Fsb5Index.Chunk, Sound> Samples = new();
    private static readonly System.Random Rng = new();
    private static readonly HashSet<string> Missing = new();

    private static readonly string[] Banks =
    {
        "music", "ambience", "general", "ui_dungeon", "ui_shared", "ui_town", "raid_screen", "town",
        "props_shared", "props_crypts", "props_weald", "props_warrens", "props_cove", "props_darkestdungeon",
    };
    /// <summary>DD2's own, with the sounds of its regions. DD2 only ever plays the one it drives through, and never on our pages.</summary>
    private static readonly string[] RegionBanks = { "biome_city", "biome_farm", "biome_forest", "biome_coast" };
    private static Fsb5Index _regions;
    private static Task _finding;

    private static bool Find(string sample, out Fsb5Index.Chunk chunk, out int place)
    {
        if (_index.TryGet(sample, out chunk, out place)) return true;
        return _regions != null && _regions.TryGet(sample, out chunk, out place);
    }

    public static bool Ready => Ensure();

    public static void Prepare(Dd1Install dd1)
    {
        if (!Plugin.Dd1AudioOn.Value || _finding != null) return;
        string dir = dd1.PathOf("audio", "secondary_banks"), dd2 = Path.Combine(Application.streamingAssetsPath, "Audio");
        _finding = Task.Run(delegate 
        {
            try
            {
                _index = Fsb5Index.Load(Banks.Select(b => Path.Combine(dir, b + ".bank")));
                FindVoices(dd1);
                _regions = Fsb5Index.Load(RegionBanks.Select(b => Path.Combine(dd2, b + ".bank")));
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("[audio] DD1's banks could not be read ahead: " + ex.Message);
            }
        });
    }

    private static bool Ensure()
    {
        if (_tried) return _ok;
        if (Plugin.Dd1AudioOn.Value && Session.Current != null)
        {
            var finding = _finding;
            if (finding == null || finding.IsCompleted)
            {
                try
                {
                    if (!RuntimeManager.CoreSystem.hasHandle()) return false;
                }
                catch (Exception) { return false; }
                _tried = true;
                try
                {
                    string dir = Session.Current.Dd1.PathOf("audio", "secondary_banks");
                    if (_index == null) _index = Fsb5Index.Load(Banks.Select(b => Path.Combine(dir, b + ".bank")));
                    _ok = _index.Count > 0;
                    if (_ok) Warm("ui_shared", "ui_town", "town", "general");
                    Plugin.Log.LogInfo($"[audio] DD1 sounds: {_index.Count} samples in {_index.Chunks.Count} sample banks");
                    try
                    {
                        File.WriteAllLines(Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".",
                            "dd1_audio_samples.txt"), _index.Names.OrderBy(n => n));
                    }
                    catch (Exception) { }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("[audio] DD1 audio unavailable: " + e.Message);
                    _ok = false;
                }
                return _ok;
            }
        }
        return false;
    }

    private static CREATESOUNDEXINFO Info(Fsb5Index.Chunk chunk, int subsound)
    {
        var info = new CREATESOUNDEXINFO
        {
            cbsize = Marshal.SizeOf(typeof(CREATESOUNDEXINFO)),
            fileoffset = (uint)chunk.Offset,
            length = (uint)chunk.Length,
        };
        if (subsound >= 0) info.initialsubsound = subsound;
        return info;
    }

    public static void Play(string what, string zone = null, float? level = null, float pan = 0f)
    {
        if (!Ensure() || what == null) return;
        var names = Candidates(what, zone ?? CurrentZone);
        if (names.Count == 0)
        {
            if (Missing.Add(what)) Plugin.Log.LogInfo("[audio] no DD1 sample for " + what);
            return;
        }
        string name = names[Rng.Next(names.Count)];
        if (!_index.TryGet(name, out var chunk, out var i)) return;
        try
        {
            var core = RuntimeManager.CoreSystem;
            if (!TryBank(chunk, out var parent) || parent.getSubSound(i, out var sound) != RESULT.OK) return;
            core.getMasterChannelGroup(out var master);
            float own = level ?? 1f;
            if (core.playSound(sound, master, paused: false, out var ch) == RESULT.OK)
            {
                ch.setVolume(Plugin.Dd1SoundVolume.Value * SfxGain() * own);
                if (pan != 0f) ch.setPan(Mathf.Clamp(pan, -1f, 1f));
            }
        }
        catch (Exception ex)
        {
            if (Missing.Add("!" + what)) Plugin.Log.LogWarning("[audio] " + what + ": " + ex.Message);
        }
    }

    private static bool TryBank(Fsb5Index.Chunk chunk, out Sound parent)
    {
        if (!Samples.TryGetValue(chunk, out parent))
            using (FrameTally.Time("sound banks opened")) parent = Open(chunk, MODE.DEFAULT);
        if (!parent.hasHandle()) return false;
        OPENSTATE state;
        uint percentbuffered;
        bool starving;
        bool diskbusy;
        var result = parent.getOpenState(out state, out percentbuffered, out starving, out diskbusy);
        if (state != OPENSTATE.ERROR)
        {
            if (result == RESULT.OK) return state == OPENSTATE.READY;
            return false;
        }
        parent.release();
        parent = Open(chunk, MODE.DEFAULT);
        return parent.hasHandle();
    }

    private static Sound Open(Fsb5Index.Chunk chunk, MODE how)
    {
        var info = Info(chunk, -1);
        Sound parent;
        var r = RuntimeManager.CoreSystem.createSound(chunk.File,
            MODE.LOOP_OFF | MODE._2D | MODE.CREATECOMPRESSEDSAMPLE | how, ref info, out parent);
        if (r != RESULT.OK)
        {
            Plugin.Log.LogWarning($"[audio] {Path.GetFileName(chunk.File)}: {r}");
            parent = default;
        }
        return Samples[chunk] = parent;
    }

    private static void Warm(params string[] banks)
    {
        foreach (var item in _index.Chunks.Where(c => !Samples.ContainsKey(c)
            && banks.Contains(Path.GetFileNameWithoutExtension(c.File))))
            Open(item, MODE.NONBLOCKING);
    }

    /// <summary>The DD1 zone the party is in, or whose sounds its region borrows.</summary>
    public static string CurrentZone;
    private static string _warmZone, _ground;

    /// <summary>One of the heroes sets a foot down.</summary>
    public static void Footstep(float level = .45f, float pan = 0f) => Play("gen_party_foot_" + (_ground ?? "stone"), null, level, pan);

    private static readonly Dictionary<(string, string), List<string>> Picked = new();

    /// <summary>The DD1 samples for one of DD1's event names (or a sample name / prefix).</summary>
    private static List<string> Candidates(string what, string zone)
    {
        if (!Picked.TryGetValue((what, zone), out var names)) names = (Picked[(what, zone)] = SamplesOf(what, zone));
        return names;
    }

    private static List<string> SamplesOf(string what, string zone)
    {
        string prefix = what switch { "/general/map/room_transition" => zone != null && _index.Has("gen_map_door_open_" + zone)
            ? ("gen_map_door_open_" + zone) : "gen_map_door_open", "/general/map/camp_start" => "gen_map_campstart",
            "/general/map/camp_end" => "gen_map_campend", "/general/map/torch_out" => "gen_map_torchout",
            "/general/combat/ambush" => "gen_combat_ambush", "/general/combat/retreat" => "gen_combat_retreat",
            "/general/combat/victory" => "Combat_Level2_Victory", "/general/combat/start" => "gen_map_com_mix",
            "/ui/shared/button_click" => _index.Has("ui_town_button_click") ? "ui_town_button_click"
            : "ui_shared_button_click", _ => what.Trim('/').Replace('/', '_') };
        if (Find(prefix, out _, out _)) return new List<string> { prefix };
        return _index.Names.Concat(_regions?.Names ?? Enumerable.Empty<string>()).Where(n => n.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase)
            && n.Length > prefix.Length + 1 && char.IsDigit(n[prefix.Length + 1])).ToList();
    }

    /// <summary>Music and ambience fade out (a cinematic is playing).</summary>
    public static bool Hush;

    /// <summary>A sound file streamed once (a cinematic's narration).</summary>
    public sealed class Stream
    {
        internal Sound Sound;
        internal Channel Channel;

        public bool IsPlaying => Channel.isPlaying(out bool on) == RESULT.OK && on;

        public void Stop()
        {
            try { Channel.stop(); Sound.release(); } catch (Exception) { }
        }
    }

    public static Stream PlayStream(string file)
    {
        if (file == null || !File.Exists(file)) return null;
        try
        {
            var core = RuntimeManager.CoreSystem;
            if (!core.hasHandle() || core.createSound(file, MODE.CREATESTREAM | MODE._2D | MODE.LOOP_OFF, out Sound sound) != RESULT.OK) return null;
            core.getMasterChannelGroup(out ChannelGroup master);
            if (core.playSound(sound, master, false, out Channel ch) != RESULT.OK) { sound.release(); return null; }
            ch.setVolume(Plugin.Dd1SoundVolume.Value * MasterGain());
            return new Stream { Sound = sound, Channel = ch };
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[audio] {file}: {e.Message}"); return null; }
    }

    /// <summary>DD1 has a sample of this name.</summary>
    public static bool Has(string sample) => Ensure() && _index.Has(sample);

    /// <summary>The building whose window is open in the Hamlet, or null.</summary>
    public static string House;
    private static Score _battle;   // chosen as the fight begins, so that it does not change with the torch

    /// <summary>
    /// What should be playing for where the player is: DD1's town music and ambience in the Hamlet; on an expedition its
    /// exploring music (camp music at camp, battle music in a fight) over the sound of the place, which is DD1's for its
    /// zones and DD2's for its regions; the results page's own sound after a quest (<paramref name="won"/>). Nothing, and
    /// DD2's own audio back, outside our screens.
    /// </summary>
    /// <param name="scene">The hall or room by the name of its scenery.</param>
    /// <param name="fires">How the fires in sight are heard (<see cref="FireSound"/>).</param>
    public static void Update(Phase phase, string region, string scene, bool camping, float light = 100f, bool hallFight = false, bool boss = false,
                              bool won = false, (float, float) fires = default)
    {
        if (NarrationSample != null && phase != Phase.Hamlet) StopNarration();
        string zone = CurrentZone = ZoneBase.Of(region);
        _ground = Soundscape.Ground(region, scene);
        if (phase is Phase.Embarking or Phase.Crawling && zone != null && zone != _warmZone && Ready)
        {
            _warmZone = zone;
            Warm("ui_dungeon", "raid_screen", "props_shared", "props_" + zone);
        }
        if (!Plugin.Dd1AudioOn.Value || !Ensure())
        {
            if (_ok) { Silence(); HushVoice(); Fade(); }
            RestoreDd2();
            return;
        }
        // Under DD2's own volume settings (its Master/Music/SFX sliders), and mixed below the narrator: while he speaks,
        // the music steps back further.
        float mv = Plugin.Dd1MusicVolume.Value * 0.45f * MusicGain(), av = Plugin.Dd1SoundVolume.Value * 0.35f * SfxGain();
        if (Ancestor.Speaking) { mv *= .7f; av *= .8f; }
        if (Hush) { mv = 0f; av = 0f; }   // a cinematic is playing
        if (phase != Phase.Fighting) _battle = null;
        float darkness = Soundscape.Darkness(light);
        switch (phase)
        {
            case Phase.Hamlet:
                var house = Soundscape.House(House);
                PlayMusic(Score.Hamlet, house == null ? mv : mv * .75f);
                Surround(Soundscape.Hamlet, 0f, av, house);
                QuietDd2(sfx: true);
                break;
            case Phase.Homecoming:
                PlayMusic(null, 0f);
                Surround(won ? Soundscape.Victory : Soundscape.Defeat, 0f, av);
                QuietDd2(sfx: true);
                break;
            case Phase.Embarking:
            case Phase.Crawling:
                PlayMusic(camping ? Score.Camp : Score.Exploration(light), mv);
                Surround(Place(region, camping, scene), darkness, av, fires: fires);
                QuietDd2(sfx: true);
                break;
            case Phase.Fighting:
                _battle ??= Score.Battle(zone, hallFight, boss || light <= 50f);
                PlayMusic(_battle, mv);
                Surround(Place(region, false, scene), darkness, av * 0.6f, fires: fires);
                QuietDd2(sfx: false);   // DD2 runs the fight: its sounds stay
                break;
            default:
                Silence();
                RestoreDd2();
                break;
        }
        Fade();
    }

    private static readonly Dictionary<Soundscape, bool> Whole = new();

    /// <summary>The sound of a place, or DD1's for it if DD2's recordings are not to be had.</summary>
    private static Soundscape Place(string region, bool camping, string scene)
    {
        var place = Soundscape.Dungeon(region, camping, scene);
        if (!Whole.TryGetValue(place, out bool whole))
        {
            Whole[place] = whole = place.Beds.All(bed => Find(bed.Sample, out _, out _));
            if (!whole) Plugin.Log.LogWarning($"[audio] {region}: DD2's own sounds were not found, DD1's are used");
        }
        return whole ? place : Soundscape.Dungeon(ZoneBase.Of(region), camping);
    }

    /// <summary>One of DD2's own volumes. We turn it down while our sound plays; what the player has set is not touched.</summary>
    private sealed class Dd2Volume
    {
        private readonly string _path;
        private readonly OptionsValue _option;
        private VCA _vca;
        private bool _quiet;

        public Dd2Volume(string path, OptionsValue option)
        {
            _path = path;
            _option = option;
        }

        /// <summary>The player's own setting, whatever we have turned the volume down to.</summary>
        public float Setting => SingletonMonoBehaviour<OptionsDeviceBhv>.HasInstance()
            ? Mathf.Clamp01(SingletonMonoBehaviour<OptionsDeviceBhv>.Instance.GetFloatPref(_option)) : 1f;

        /// <summary>Every frame while it should be quiet, since DD2 sets it again whenever the player moves its slider.</summary>
        public void Quiet() => Set(0f, true);

        public void Restore() { if (_quiet) Set(Setting, false); }

        private void Set(float volume, bool quiet)
        {
            if (!_vca.isValid() && (RuntimeManager.StudioSystem.lookupID(_path, out GUID id) != RESULT.OK
                || RuntimeManager.StudioSystem.getVCAByID(id, out _vca) != RESULT.OK)) return;
            _vca.setVolume(volume);
            _quiet = quiet;
        }
    }

    private static readonly Dd2Volume Dd2Master = new("vca:/Master", OptionsValue.MASTER_VOLUME), Dd2Music = new("vca:/Music", OptionsValue.MUSIC_VOLUME),
        Dd2Sfx = new("vca:/SFX", OptionsValue.SFX_VOLUME), Dd2Voice = new("vca:/VO", OptionsValue.VO_VOLUME);

    private static float MasterGain() => Dd2Master.Setting;
    private static float MusicGain() => Dd2Music.Setting * MasterGain();
    private static float SfxGain() => 0.8f * Dd2Sfx.Setting * MasterGain();

    private static void QuietDd2(bool sfx)
    {
        Dd2Music.Quiet();
        if (sfx) Dd2Sfx.Quiet();
        else Dd2Sfx.Restore();
    }

    private static void RestoreDd2()
    {
        Dd2Music.Restore();
        Dd2Sfx.Restore();
    }
}
