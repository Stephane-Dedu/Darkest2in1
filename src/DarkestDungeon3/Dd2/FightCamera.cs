using System.Collections.Generic;
using Assets.Code.Combat;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2 films a fight with a camera that never stands still: a step nearer at each side's turn, close up for a skill. The
/// party's scene hangs behind the fighters like a curtain painted for their own row, so it grows, shifts and leans
/// exactly as they do. While that scene covers the fight, at its start and at its end, the camera rests where the
/// fighters stand as the crawl showed them, and one picture gives way to the other without a jump.
/// </summary>
internal static class FightCamera
{
    private const float EaseSeconds = 0.5f;
    private const float Beyond = 6f;     // how far behind the fighters' row the curtain hangs, for whoever stands back

    private static Camera _camera;
    private static Vector3 _eye, _row;
    private static Quaternion _gaze;
    private static float _angle, _own;
    private static Vector2 _size;
    private static Vector3 _dd2s, _ours;            // where DD2 had its camera in the last frame, and where it went from there
    private static float _back, _up;                // how far it goes back in this frame, and up
    private static readonly List<Vector3> Edges = new();

    /// <summary>The camera is back where the fight began.</summary>
    internal static bool Rests => _camera == null || _own <= 0f;

    /// <summary>The fight is set up and its camera at rest; <paramref name="fighters"/> is a point of the party's row.</summary>
    internal static void Begin(Camera camera, Vector3 fighters, bool holds)
    {
        var view = camera.transform;
        _eye = view.position;
        _gaze = view.rotation;
        _angle = camera.fieldOfView;
        float away = Mathf.Max(1f, Vector3.Dot(fighters - _eye, view.forward));
        _row = _eye + view.forward * away;
        // The page is letterboxed in the window, the fight fills it.
        float page = Mathf.Min(Screen.width / FightBackdropLayout.CanvasWidth, Screen.height / FightBackdropLayout.CanvasHeight);
        float unit = 2f * away * Mathf.Tan(_angle * 0.5f * Mathf.Deg2Rad) * page / Screen.height;
        _size = new Vector2(FightBackdropLayout.CanvasWidth, FightBackdropLayout.CanvasHeight) * unit;
        _camera = holds ? camera : null;
        _own = 0f;
    }

    internal static void End()
    {
        _camera = null;
        _size = Vector2.zero;
        _dd2s = _ours = Vector3.zero;
        FightCloseUp.End();
    }

    /// <summary>Once DD2 has moved its camera, and before anything follows it.</summary>
    internal static void Settle()
    {
        if (Dd2Combat.InFight) FightCloseUp.Tick();
        Rest();
        if (Dd2Combat.InFight && !Dd2Combat.OwnArena) StepBack(_camera != null ? _camera : Camera.main);     // DD2's own places are filmed as DD2 does it
    }

    // DD2's close-up has room for a man. For whoever is larger the camera goes back until all of them is seen, and to the side where a blow pushes them out of the picture.
    private static void StepBack(Camera camera)
    {
        if (camera == null) return;
        var view = camera.transform;
        if (view.position == _ours) view.position = _dd2s;          // DD2 has left it alone since
        _dd2s = view.position;
        _back = _up = 0f;
        Edges.Clear();
        float slope = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
        foreach (var (feet, high, behind) in DrawnFoes.InCloseUp())
        {
            Fit(view, slope, feet, feet + Vector3.up * high, ours: true);
            Edges.Add(feet + new Vector3(behind, high * .5f, 0f));
        }
        foreach (var (feet, reaches) in FightCloseUp.Bodies())
            for (int i = 0; i < reaches.Length; i++)
                if (i < Girth.Tops) Fit(view, slope, feet, feet + reaches[i], ours: false);
                else Edges.Add(feet + reaches[i]);
        if (_back > 0f) view.position += view.up * _up - view.forward * _back;
        if (Edges.Count > 0 && FightCloseUp.Leftmost is { } leftmost)
        {
            float wide = slope * camera.aspect, farthest = float.NegativeInfinity, right = 0f, ahead = 0f;
            foreach (var edge in Edges)
            {
                float aside = Vector3.Dot(edge - view.position, view.right), away = Vector3.Dot(edge - view.position, view.forward);
                if (away > 0f && aside / away > farthest) (farthest, right, ahead) = (aside / away, aside, away);
            }
            leftmost -= view.position;
            view.position += view.right * CloseUpFrame.Aside(wide, Vector3.Dot(leftmost, view.right), Vector3.Dot(leftmost, view.forward), right, ahead);
        }
        _ours = view.position;
    }

    private static void Fit(Transform view, float slope, Vector3 feet, Vector3 top, bool ours)
    {
        (feet, top) = (feet - view.position, top - view.position);
        float high = Vector3.Dot(top, view.up), ahead = Vector3.Dot(top, view.forward);
        var (back, up) = CloseUpFrame.Room(slope, Vector3.Dot(feet, view.up), Vector3.Dot(feet, view.forward), high, ahead, ours ? CloseUpFrame.Above : CloseUpFrame.AboveOwn(slope, high, ahead));
        if (back > _back) (_back, _up) = (back, up);
    }

    private static void Rest()
    {
        if (_camera == null) return;
        bool runs = Dd2Combat.InFight && Dd2Combat.CoverAlpha <= 0f && SingletonMonoBehaviour<CombatBhv>.Instance is { IsBattleRunning: true };
        _own = Mathf.MoveTowards(_own, runs ? 1f : 0f, FightTransition.FrameAdvance(Time.unscaledDeltaTime) / EaseSeconds);
        if (_own >= 1f) return;
        float t = Curves.Smooth(_own);
        var view = _camera.transform;
        view.SetPositionAndRotation(Vector3.Lerp(_eye, view.position, t), Quaternion.Slerp(_gaze, view.rotation, t));
        _camera.fieldOfView = Mathf.Lerp(_angle, _camera.fieldOfView, t);
    }

    /// <summary>Which point of the page (0 to 1 from the left and from the bottom) is seen behind a point of the fight.</summary>
    internal static Vector2? PageBehind(Camera camera, Vector3 point)
    {
        Vector3 eye = camera.transform.position, ahead = _gaze * Vector3.forward, way = point - eye;
        float goes = Vector3.Dot(way, ahead);
        if (_size.x <= 0f || goes < .01f) return null;
        var on = Quaternion.Inverse(_gaze) * (eye + way * (Vector3.Dot(_row - eye, ahead) / goes) - _row);
        return new Vector2(on.x / _size.x + .5f, on.y / _size.y + .5f);
    }

    /// <summary>The point of the fight that is seen before a point of the page, so many times as far away as the fighters, but before the curtain.</summary>
    internal static Vector3 BeforePage(Camera camera, Vector2 page, float away)
    {
        var eye = camera.transform.position;
        float row = Mathf.Max(0.5f, Vector3.Dot(_row - eye, camera.transform.forward));
        away = Mathf.Min(away, (row + Beyond * 0.9f) / row);
        return eye + (_row + _gaze * new Vector3((page.x - .5f) * _size.x, (page.y - .5f) * _size.y, 0f) - eye) * away;
    }

    /// <summary>Hang the scene behind the fighters for this camera: their row's picture, pushed back along the lines of
    /// sight, so that it looks the same and stands behind everyone.</summary>
    internal static void Hang(Camera camera, Transform curtain)
    {
        var eye = camera.transform.position;
        float away = Vector3.Dot(_row - eye, camera.transform.forward);
        if (away < 0.5f) return;
        float push = Mathf.Min(away + Beyond, camera.farClipPlane * 0.9f) / away;
        curtain.SetPositionAndRotation(eye + (_row - eye) * push, _gaze);
        curtain.localScale = new Vector3(_size.x * push, _size.y * push, 1f);
    }
}

/// <summary>Runs between DD2's camera (Cinemachine, order 100) and all that follows it: the marks over the fighters' heads
/// (200) and the cameras that copy it.</summary>
[DefaultExecutionOrder(120)]
internal sealed class FightCameraHold : MonoBehaviour
{
    private void LateUpdate() => FightCamera.Settle();
}

/// <summary>After DD2 has moved its actors and shaken its camera: the scene behind them, and DD1's own monsters.</summary>
[DefaultExecutionOrder(9000)]
internal sealed class FightScene : MonoBehaviour
{
    private void LateUpdate()
    {
        RoadAmbient.Tick();
        if (Driver.Instance is not { Phase: Phase.Fighting }) return;
        Blows.Pose();
        Dd1Backdrop.Tick();
        if (!Dd1Backdrop.Ready && Camera.main is { } camera)
        {
            DrawnFoes.Draw(camera, LayerMask.NameToLayer("Characters"));
            Blows.Draw(camera, LayerMask.NameToLayer("Characters"));
        }
        Dd1MonsterView.Render();
    }
}
