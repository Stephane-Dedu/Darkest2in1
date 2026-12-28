using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// How the game runs on the player's machine, told by what was on screen: the Hamlet, walking in a region, a fight.
/// The last sessions stay in scenery-check/speed.txt beside the estates; the log gets the same lines.
/// </summary>
internal sealed class SpeedReport : MonoBehaviour
{
    private const float Hitch = .12f, SavedEvery = 20f;
    private const int Sessions = 10, Hitches = 12;

    private readonly Dictionary<string, FrameTimes> _times = new();
    private readonly List<(double Milliseconds, string Told)> _longest = new();
    private readonly Dictionary<(string Zone, string Doing), string> _names = new();
    private readonly FrameTiming[] _gpu = new FrameTiming[1];
    private readonly DateTime _began = DateTime.Now;
    private string _activity, _earlier;
    private float _since, _savedAt;
    private int _collections;
    private bool _switched = true, _timesGpu;

    private static string File => Path.Combine(Session.SaveDir, "scenery-check", "speed.txt");

    private void Start()
    {
        FrameParts.Begin();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, _) => FrameTally.Add("scene " + scene.name + " came in", System.Diagnostics.Stopwatch.Frequency / 1000);
        _timesGpu = FrameTimingManager.IsFeatureEnabled();
        try { if (System.IO.File.Exists(File)) _earlier = System.IO.File.ReadAllText(File); }
        catch (Exception e) { Plugin.Log.LogWarning("[speed] the earlier sessions can't be read: " + e.Message); }
    }

    // A window in the background is slowed down by Unity and Windows: neither side of the switch counts.
    private void OnApplicationFocus(bool focused) => _switched = true;

    private void LateUpdate()
    {
        if (_timesGpu) FrameTimingManager.CaptureFrameTimings();
        int collections = GC.CollectionCount(0), cleanups = collections - _collections;
        _collections = collections;
        double took = Time.unscaledDeltaTime * 1000.0;
        if (_activity != null && !_switched)
        {
            if (!_times.TryGetValue(_activity, out var times)) _times[_activity] = times = new FrameTimes();
            times.Add(took, FrameParts.Waited(times), cleanups);
            FrameTally.Into(times);
            if (_timesGpu && FrameTimingManager.GetLatestTimings(1, _gpu) > 0 && _gpu[0].gpuFrameTime > 0)
                times.Spent("graphics card", _gpu[0].gpuFrameTime);
            if (took >= Hitch * 1000) Remember(took, cleanups);
        }
        string now = Application.isFocused ? Activity() : null;
        if (now != _activity || _switched)
        {
            _since = Time.unscaledTime;
            // Between two activities something loads or fades anyway: a good moment for the file.
            if (_times.Count > 0 && Time.unscaledTime - _savedAt > SavedEvery) Save();
        }
        _activity = now;
        _switched = false;
    }

    private void OnApplicationQuit()
    {
        if (_times.Count == 0) return;
        Save();
        foreach (string line in Lines()) Plugin.Log.LogInfo("[speed] " + line);
    }

    private void Remember(double took, int cleanups)
    {
        double drawing = _timesGpu ? _gpu[0].cpuRenderThreadFrameTime : 0;
        string told = string.Format(CultureInfo.InvariantCulture, "{0:0} ms: {1}, {2:0.0} s in{3}{4}{5}", took, _activity,
            Time.unscaledTime - _since, cleanups > 0 ? ", with a memory clean-up" : "", FrameParts.Last,
            drawing >= 20 ? $", Unity's drawing thread {drawing:0} ms" : "");
        Plugin.Log.LogInfo("[hitch] " + told);
        _longest.Add((took, told));
        if (_longest.Count <= Hitches) return;
        _longest.Sort((a, b) => b.Milliseconds.CompareTo(a.Milliseconds));
        _longest.RemoveAt(Hitches);
    }

    private IEnumerable<string> Lines()
    {
        foreach (var activity in _times.OrderByDescending(t => t.Value.Frames).Where(t => t.Value.Frames >= 20)) yield return activity.Value.Tell(activity.Key);
        if (_longest.Count == 0) yield break;
        yield return "The longest frames:";
        foreach (var frame in _longest.OrderByDescending(f => f.Milliseconds)) yield return "    " + frame.Told;
    }

    private void Save()
    {
        _savedAt = Time.unscaledTime;
        try
        {
            var built = System.IO.File.GetLastWriteTime(typeof(SpeedReport).Assembly.Location);
            string title = string.Format(CultureInfo.InvariantCulture,
                "{0:d MMMM HH:mm}, mod of {1:d MMMM HH:mm}, {2} ({3} MB), {4} ({5} threads), {6} MB, window {7}x{8}, vertical sync {9}, at most {10} a second, {11} MB in use by scripts",
                _began, built, SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize, SystemInfo.processorType, SystemInfo.processorCount,
                SystemInfo.systemMemorySize, Screen.width, Screen.height, QualitySettings.vSyncCount, Application.targetFrameRate, GC.GetTotalMemory(false) >> 20);
            Directory.CreateDirectory(Path.GetDirectoryName(File));
            System.IO.File.WriteAllText(File, SpeedLog.With(_earlier, title, Lines(), Sessions));
        }
        catch (Exception e) { Plugin.Log.LogWarning("[speed] not saved: " + e.Message); }
    }

    /// <summary>What the player is doing, in a word; nothing for DD2's own screens.</summary>
    private string Activity()
    {
        var d = Driver.Instance;
        if (d == null || d.Phase == Phase.Off) return null;
        if (CinematicPlayer.Active) return "film";
        if (d.Phase == Phase.Hamlet) return UiRoot.TownPage;
        if (d.Phase == Phase.Homecoming) return "results";
        string zone = d.Expedition?.Quest?.Dungeon;
        if (zone == null || d.Phase == Phase.Recovery) return d.Phase == Phase.Recovery ? "saved expedition's page" : "loading page";
        var view = ExpeditionViewStage.Instance;
        return Named(zone, d.Phase switch
        {
            Phase.Embarking => "loading page",
            Phase.Fighting => Dd2Combat.Returning ? "end of a fight" : Dd2Combat.RoadCovered ? "start of a fight" : "fight",
            _ when d.Arriving => "loading page",
            _ when view != null && view.AtGate => "gate",
            _ when d.Expedition.Camp != null => "camp",
            _ when d.IsMovingNow => "walking",
            _ => "standing",
        });
    }

    private string Named(string zone, string doing)
    {
        if (!_names.TryGetValue((zone, doing), out string name)) _names[(zone, doing)] = name = zone + ", " + doing;
        return name;
    }
}
