using System; // woven
using System.Collections; // woven
using System.Collections.Generic; // woven
using System.IO; // woven
using System.Text; // woven
using BepInEx.Configuration; // woven
using DarkestDungeon3.Dd2; // woven
using DarkestDungeon3.Runtime; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Ui;

internal sealed class SceneryReport : MonoBehaviour
{
    private const int MostPictures = 60;
    private const float Watched = 12f, Hitch = 0.12f;
    private readonly HashSet<string> _pictures = new();
    private readonly HashSet<string> _timed = new();
    private string _place;
    private float _since, _spent, _worst;
    private int _frames, _collections;
    private static readonly float[] FightStarts = { 0f, 0.02f, 0.06f, 0.15f, 0.4f, 0.8f, 1.3f, 1.8f, 2.3f, 3f, 4f, 6f };
    private static readonly float[] FightEnds = { 0f, 0.02f, 0.06f, 0.15f, 0.3f, 0.6f, 1f, 1.5f, 2f, 2.6f, 3.3f, 5f };
    private static readonly float[] Gates = { 0.05f, 0.3f, 0.55f, 0.75f, 0.9f, 1f, 1.12f, 1.24f, 1.4f, 1.6f, 1.85f, 2.2f };
    private const int MostStrips = 4, StripWidth = 640, StripHeight = 360;
    private int _starts, _ends, _gates;
    private bool _atGate;
    private Phase _phase;
    private bool _returning, _switched;

    private static IEnumerator Strip(string name, float[] times, int number)
    {
        var shot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, mipChain: false);
        var sheet = new RenderTexture(1920, StripHeight * ((times.Length + 2) / 3), 0, RenderTextureFormat.ARGB32);
        float start = Time.unscaledTime;
        var light = new StringBuilder();
        for (int i = 0; i < times.Length; i++)
        {
            while (Time.unscaledTime - start < times[i]) yield return null;
            yield return new WaitForEndOfFrame();
            var before = RenderTexture.active;
            try
            {
                RenderTexture.active = null;
                shot.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0, recalculateMipMaps: false);
                shot.Apply(updateMipmaps: false);
                RenderTexture.active = sheet;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, sheet.width, sheet.height, 0f);
                Graphics.DrawTexture(new Rect(i % 3 * StripWidth, i / 3 * StripHeight, 640f, 360f), shot);
                GL.PopMatrix();
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[scenery report] " + name + ": " + ex.Message); }
            RenderTexture.active = before;
            light.Append($"\n    {Time.unscaledTime - start:0.00} s: {HeroStage.LightState}; cover {Dd2Combat.CoverAlpha:0.00}, party {(Dd2Combat.InFight ? "in the fight" : "on the road")}");
        }
        UnityEngine.Object.Destroy(shot);
        Plugin.Log.LogInfo($"[scenery report] {name} {number}{light}");
        var small = new Texture2D(sheet.width, sheet.height, TextureFormat.RGB24, mipChain: false);
        try
        {
            var active = RenderTexture.active;
            RenderTexture.active = sheet;
            small.ReadPixels(new Rect(0f, 0f, sheet.width, sheet.height), 0, 0, recalculateMipMaps: false);
            RenderTexture.active = active;
            string text = Path.Combine(Session.SaveDir, "scenery-check");
            Directory.CreateDirectory(text);
            File.WriteAllBytes(Path.Combine(text, $"{name}-{number}.jpg"), small.EncodeToJPG(80));
        }
        catch (Exception ex2) { Plugin.Log.LogWarning("[scenery report] " + name + ": " + ex2.Message); }
        finally
        {
            UnityEngine.Object.Destroy(small);
            sheet.Release();
            UnityEngine.Object.Destroy(sheet);
        }
    }

    private static IEnumerator Picture(string place)
    {
        yield return new WaitForEndOfFrame();
        var shot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, mipChain: false);
        try
        {
            RenderTexture.active = null;
            shot.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0, recalculateMipMaps: false);
            string text = Path.Combine(Session.SaveDir, "scenery-check");
            Directory.CreateDirectory(text);
            File.WriteAllBytes(Path.Combine(text, place + ".jpg"), shot.EncodeToJPG(82));
        }
        catch (Exception ex) { Plugin.Log.LogWarning("[scenery report] " + place + ": " + ex.Message); }
        finally { UnityEngine.Object.Destroy(shot); }
    }

    private void Start()
    {
        var sceneryReport = Plugin.SceneryReport;
        if (sceneryReport != null && sceneryReport.Value)
        {
            Plugin.Log.LogInfo($"[scenery report] {SystemInfo.graphicsDeviceName} with {SystemInfo.graphicsMemorySize} MB, {SystemInfo.processorType} ({SystemInfo.processorCount} threads), "
                + $"{SystemInfo.systemMemorySize} MB of memory, window {Screen.width}x{Screen.height}");
        }
    }

    private void OnApplicationFocus(bool focused) => _switched = true;

    private void LateUpdate()
    {
        var sceneryReport = Plugin.SceneryReport;
        if (sceneryReport == null || !sceneryReport.Value) return;
        FrameParts.Begin();
        int collections = GC.CollectionCount(0);
        if (Time.unscaledDeltaTime >= Hitch)
        {
            Plugin.Log.LogInfo($"[hitch] the frame before this took {Time.unscaledDeltaTime * 1000f:0} ms while {Driver.Instance?.Phase}, "
                + (collections > _collections ? $"{collections - _collections} memory collections" : "no memory collection")
                + (_switched ? ", the player switched windows" : "") + FrameParts.Last);
        }
        _collections = collections;
        _switched = false;
        var phase = Driver.Instance?.Phase ?? Phase.Off;
        bool returning = Dd2Combat.Returning;
        if (phase == Phase.Fighting && _phase == Phase.Crawling && _starts < 4)
            StartCoroutine(Strip("fight-start", FightStarts, ++_starts));
        if (returning && !_returning && _ends < 4) StartCoroutine(Strip("fight-end", FightEnds, ++_ends));
        bool atGate = ExpeditionViewStage.Instance?.AtGate ?? false;
        bool flag = atGate && !_atGate;
        if (flag)
        {
            bool flag2 = (uint)(++_gates - 5) <= 1u;
            flag = flag2;
        }
        if (flag) StartCoroutine(Strip("gate", Gates, _gates - 4));
        _atGate = atGate;
        _phase = phase;
        _returning = returning;
        string place = ExpeditionViewStage.Instance?.ShownPlace(Driver.Instance) ?? EstateStage.Instance?.ShownPlace
            ?? HamletStage.Instance?.ShownPlace;
        float now = Time.unscaledTime;
        if (place != _place)
        {
            Tell();
            _place = place;
            _since = now;
            _spent = (_worst = 0f);
            _frames = 0;
        }
        else if (place != null)
        {
            float shown = now - _since;
            if (shown > 0.5f && shown < 12f)
            {
                _spent += Time.unscaledDeltaTime;
                _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
                _frames++;
            }
            else if (shown >= 12f) Tell();
            if (!(shown < (place.EndsWith("-road", StringComparison.Ordinal) ? 0.45f : 2.5f)) && _pictures.Count < 60
                && _pictures.Add(place))
                StartCoroutine(Picture(place));
        }
    }

    private void Tell()
    {
        if (_place != null && _frames >= 30 && _timed.Add(_place))
        {
            Plugin.Log.LogInfo($"[scenery report] {_place}: {_spent / (float)_frames * 1000f:0.0} ms a frame over {_frames} frames, worst {_worst * 1000f:0} ms, "
                + $"managed memory {GC.GetTotalMemory(forceFullCollection: false) >> 20} MB");
        }
    }
}
