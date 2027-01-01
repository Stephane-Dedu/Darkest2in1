using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Ui;

/// <summary>
/// For playtests: one small picture of every place, and strips of the fights' starts and ends and of the gates. The game
/// must not stumble over them, least of all in the moments they show: the graphics card copies the window and hands the
/// picture over when it has time, and another thread writes the file.
/// </summary>
internal sealed class SceneryReport : MonoBehaviour
{
    private const int MostPictures = 60;
    private const float Watched = 12f;
    private readonly HashSet<string> _pictures = new();
    private readonly HashSet<string> _timed = new();
    private string _place;
    private float _since, _spent, _worst;
    private int _frames;
    private static readonly float[] FightStarts = { 0f, 0.02f, 0.06f, 0.15f, 0.4f, 0.8f, 1.3f, 1.8f, 2.3f, 3f, 4f, 6f };
    private static readonly float[] FightEnds = { 0f, 0.02f, 0.06f, 0.15f, 0.3f, 0.6f, 1f, 1.5f, 2f, 2.6f, 3.3f, 5f };
    private static readonly float[] Gates = { 0.05f, 0.3f, 0.55f, 0.75f, 0.9f, 1f, 1.12f, 1.24f, 1.4f, 1.6f, 1.85f, 2.2f };
    private const int MostStrips = 4, StripWidth = 640, StripHeight = 360;
    private int _starts, _ends, _gates;
    private bool _atGate;
    private Phase _phase;
    private bool _returning;

    private static IEnumerator Strip(string name, float[] times, int number)
    {
        var sheet = new RenderTexture(1920, StripHeight * ((times.Length + 2) / 3), 0, RenderTextureFormat.ARGB32);
        float start = Time.unscaledTime;
        var light = new StringBuilder();
        for (int i = 0; i < times.Length; i++)
        {
            while (Time.unscaledTime - start < times[i]) yield return null;
            yield return new WaitForEndOfFrame();
            Grab(sheet, new Rect(i % 3 * StripWidth, i / 3 * StripHeight, StripWidth, StripHeight), first: i == 0);
            light.Append($"\n    {Time.unscaledTime - start:0.00} s: {HeroStage.LightState}; cover {Dd2Combat.CoverAlpha:0.00}, party {(Dd2Combat.InFight ? "in the fight" : "on the road")}");
        }
        Plugin.Log.LogInfo($"[scenery report] {name} {number}{light}");
        Keep(sheet, $"{name}-{number}", 80);
    }

    private static IEnumerator Picture(string place)
    {
        yield return new WaitForEndOfFrame();
        var picture = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
        Grab(picture, new Rect(0f, 0f, picture.width, picture.height), first: true);
        Keep(picture, place, 82);
    }

    /// <summary>The window as it is now, drawn into a part of <paramref name="sheet"/>.</summary>
    private static void Grab(RenderTexture sheet, Rect part, bool first)
    {
        var window = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
        var before = RenderTexture.active;
        try
        {
            ScreenCapture.CaptureScreenshotIntoRenderTexture(window);
            RenderTexture.active = sheet;
            if (first) GL.Clear(true, true, Color.black);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, sheet.width, sheet.height, 0f);
            // Where textures begin at the top, the window's copy stands on its head.
            var whole = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
            Graphics.DrawTexture(part, window, whole, 0, 0, 0, 0);
            GL.PopMatrix();
        }
        catch (Exception ex) { Plugin.Log.LogWarning("[scenery report] " + ex.Message); }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(window);
        }
    }

    private static void Keep(RenderTexture picture, string name, int quality)
    {
        uint width = (uint)picture.width, height = (uint)picture.height;
        string folder = Path.Combine(Session.SaveDir, "scenery-check");
        AsyncGPUReadback.Request(picture, 0, TextureFormat.RGBA32, done =>
        {
            byte[] pixels = done.hasError ? null : done.GetData<byte>().ToArray();
            picture.Release();
            Destroy(picture);
            if (pixels == null)
            {
                Plugin.Log.LogWarning($"[scenery report] {name}: the graphics card gave no picture");
                return;
            }
            Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, name + ".jpg"),
                        ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_UNorm, width, height, 0, quality));
                }
                catch (Exception ex) { Plugin.Log.LogWarning($"[scenery report] {name}: {ex.Message}"); }
            });
        });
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

    private void LateUpdate()
    {
        var sceneryReport = Plugin.SceneryReport;
        if (sceneryReport == null || !sceneryReport.Value) return;
        var phase = Driver.Instance?.Phase ?? Phase.Off;
        bool returning = Dd2Combat.Returning;
        if (phase == Phase.Fighting && _phase == Phase.Crawling && _starts < MostStrips)
            StartCoroutine(Strip("fight-start", FightStarts, ++_starts));
        if (returning && !_returning && _ends < MostStrips) StartCoroutine(Strip("fight-end", FightEnds, ++_ends));
        bool atGate = ExpeditionViewStage.Instance?.AtGate ?? false;
        if (atGate && !_atGate && ++_gates is 5 or 6) StartCoroutine(Strip("gate", Gates, _gates - 4));
        _atGate = atGate;
        _phase = phase;
        _returning = returning;
        string place = ExpeditionViewStage.Instance?.ShownPlace(Driver.Instance) ?? EstateStage.Instance?.ShownPlace
            ?? HamletStage.Instance?.ShownPlace;
        float now = Time.unscaledTime;
        if (place != _place)
        {
            Tell();
            HiddenWorld.Tell();
            _place = place;
            _since = now;
            _spent = (_worst = 0f);
            _frames = 0;
        }
        else if (place != null)
        {
            float shown = now - _since;
            if (shown > 0.5f && shown < Watched)
            {
                _spent += Time.unscaledDeltaTime;
                _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
                _frames++;
            }
            else if (shown >= Watched) Tell();
            if (!(shown < (place.EndsWith("-road", StringComparison.Ordinal) ? 0.45f : 2.5f)) && _pictures.Count < MostPictures
                && _pictures.Add(place))
                StartCoroutine(Picture(place));
        }
    }

    private void Tell()
    {
        if (_place != null && _frames >= 30 && _timed.Add(_place))
        {
            Plugin.Log.LogInfo($"[scenery report] {_place}: {_spent / (float)_frames * 1000f:0.0} ms a frame over {_frames} frames, worst {_worst * 1000f:0} ms, "
                + $"managed memory {GC.GetTotalMemory(forceFullCollection: false) >> 20} MB; {HiddenWorld.Tell()}");
        }
    }
}
