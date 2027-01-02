using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.Code.Combat;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// What blows leave on a body until the fight ends: cuts, holes, burns, blight. A mark is painted on the very triangles of the skin it hit and
/// goes with the same bones, so it bends as the skin does and lies exactly on it. DD2 draws each figure a step nearer than it stands
/// ("_DepthOffset", so that nobody is drawn through anybody); the marks take the same step.
/// </summary>
internal static class BodyMarks
{
    private const float Above = .012f;          // over the skin, towards the eye
    private const float Dying = .5f, Fades = .6f;
    private const float Glows = 5f;             // how long a burn has fire in it

    private sealed class Mark
    {
        public CombatActorBhv On;
        public SkinnedMeshRenderer Body;
        public BodySkin Skin;
        public Transform[] Bones;
        public Vector3[] Rest, Now;
        public int[] Points;                                    // which of the body's these are
        public (int Bone, float Much)[][] Pulls;                // null: the body hides its bones
        public Mesh Sheet;
        public Material Paint;
        public MarkKind Kind;
        public bool Ember;
        public float Since;
        public int Number;
    }

    private static readonly int DepthOffset = Shader.PropertyToID("_DepthOffset"), Colour = Shader.PropertyToID("_Color");
    private static readonly List<Mark> Marks = new();
    private static readonly Dictionary<string, Material> Paints = new();
    private static readonly Dictionary<CombatActorBhv, float> Dead = new();
    private static MaterialPropertyBlock _own, _theirs;
    private static int _number;

    internal static string Folder => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "data", "blows");

    /// <summary>A picture of the blows' own (data/blows), as a paint for see-through things.</summary>
    internal static Material Paint(string name, int queue)
    {
        string key = name + queue;
        if (Paints.TryGetValue(key, out var paint) && paint != null) return paint;
        if (Art.Png(Path.Combine(Folder, name + ".png")) is not { } picture || Shader.Find("Sprites/Default") is not { } shader) return null;
        return Paints[key] = new Material(shader) { name = "DD3 " + name, mainTexture = picture, renderQueue = queue, hideFlags = HideFlags.HideAndDontSave };
    }

    /// <summary>All of the blows' pictures, to be read ahead on the way to the first fight: read there, they held it up for 30 ms.</summary>
    internal static IEnumerable<string> Files => Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.png") : Array.Empty<string>();

    /// <summary>The pictures are on the graphics card before the first blow.</summary>
    internal static void Expect()
    {
        foreach (MarkKind kind in Enum.GetValues(typeof(MarkKind)))
            for (int i = 0; i < Pictures(kind); i++) Paint(Picture(kind, i), Queue(kind));
        for (int i = 0; i < 2; i++) Paint("ember_" + i, FightDark.Queue + 1);
    }

    private static int Pictures(MarkKind kind) => kind == MarkKind.Cut ? 3 : 2;
    private static string Picture(MarkKind kind, int number) => kind.ToString().ToLowerInvariant() + "_" + number;

    // Wounds lie over burnt and rotten skin, whichever came first.
    private static int Queue(MarkKind kind) => FightDark.MonstersQueue + (kind is MarkKind.Burn or MarkKind.Blight ? 0 : 1);

    /// <summary>Leaves a mark on a body.</summary>
    /// <param name="along">The way the weapon went across the picture.</param>
    internal static void Leave(CombatActorBhv on, SeenBody seen, MarkKind kind, Vector2 at, float deep, Vector2 along, float share, bool crit)
    {
        var (length, width) = BlowRules.Size(kind, share, crit);
        // Every mark is made for a man; a small creature takes smaller ones.
        float small = Mathf.Clamp(seen.Height / 1.9f, .6f, 1.25f);
        if (kind is not (MarkKind.Cut or MarkKind.Stab)) along = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-14f, 14f)) * Vector2.right;
        string picture = Picture(kind, UnityEngine.Random.Range(0, Pictures(kind)));
        Lay(on, seen, kind, picture, ember: false, at, deep, along, length * small, width * small);
        if (kind == MarkKind.Burn) Lay(on, seen, kind, picture.Replace("burn", "ember"), ember: true, at, deep, along, length * small, width * small);
        var own = Marks.Where(mark => mark.On == on).Select(mark => mark.Number).Distinct().OrderBy(number => number).ToList();
        foreach (int number in own.Take(Math.Max(0, own.Count - BlowRules.Most))) Remove(mark => mark.Number == number);
    }

    private static void Lay(CombatActorBhv on, SeenBody seen, MarkKind kind, string picture, bool ember, Vector2 at, float deep, Vector2 along, float length, float width)
    {
        if (Paint(picture, ember ? FightDark.Queue + 1 : Queue(kind)) is not { } paint) return;
        if (!ember) _number++;
        foreach (var part in seen.Parts)
        {
            var (points, places, faces) = seen.Under(part, at, deep, along, length, width);
            if (faces.Count == 0) continue;
            var pulls = part.Skin.PullsOn(points);
            for (int f = pulls == null ? -1 : faces.Count - 3; f >= 0; f -= 3)
                if (pulls[faces[f]] == null || pulls[faces[f + 1]] == null || pulls[faces[f + 2]] == null) faces.RemoveRange(f, 3);
            if (faces.Count == 0) continue;
            // The pictures' blood runs down: a mark that lies the other way round is turned over.
            if (along.x < 0f) for (int i = 0; i < places.Count; i++) places[i] = new Vector2(places[i].x, 1f - places[i].y);
            var sheet = new Mesh { name = "DD3 " + picture, hideFlags = HideFlags.HideAndDontSave };
            sheet.MarkDynamic();
            var rest = points.Select(point => part.Skin.Rest[point]).ToArray();
            sheet.vertices = rest;
            sheet.uv = places.ToArray();
            sheet.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), rest.Length).ToArray();
            sheet.triangles = faces.ToArray();
            Marks.Add(new Mark { On = on, Body = part.Body, Skin = part.Skin, Bones = part.Body.bones, Rest = rest, Now = new Vector3[rest.Length], Points = points.ToArray(), Pulls = pulls, Sheet = sheet,
                Paint = paint, Kind = kind, Ember = ember, Since = Time.time, Number = _number });
        }
    }

    /// <summary>Where a body has marks now.</summary>
    internal static List<Vector3> Places(CombatActorBhv on) => Marks.Where(mark => mark.On == on && !mark.Ember).Select(mark => mark.Sheet.bounds.center).ToList();

    /// <summary>Whoever dies takes the marks along as DD2 lets the body go.</summary>
    internal static void Dies(CombatActorBhv actor)
    {
        if (actor != null && !Dead.ContainsKey(actor)) Dead[actor] = Time.time;
    }

    internal static void End()
    {
        Remove(_ => true);
        Dead.Clear();
        Skins.Clear();
        BodySkin.Forget();
    }

    private static void Remove(Predicate<Mark> which)
    {
        for (int i = Marks.Count - 1; i >= 0; i--)
        {
            if (!which(Marks[i])) continue;
            UnityEngine.Object.Destroy(Marks[i].Sheet);
            Marks.RemoveAt(i);
        }
    }

    internal static void Draw(Camera camera, int layer)
    {
        if (Marks.Count == 0) return;
        _own ??= new MaterialPropertyBlock();
        _theirs ??= new MaterialPropertyBlock();
        Remove(mark => mark.Body == null || mark.On == null || Dead.TryGetValue(mark.On, out float died) && Time.time - died > Dying + Fades);
        var eye = camera.transform.position;
        float picture = Mathf.Pow(2f, -FightEffects.RestExposure);
        foreach (var mark in Marks)
        {
            if (!mark.Body.enabled || mark.Body.forceRenderingOff || !mark.Body.gameObject.activeInHierarchy || !Follow(mark, eye)) continue;
            float there = Dead.TryGetValue(mark.On, out float died) ? Mathf.Clamp01(1f - (Time.time - died - Dying) / Fades) : 1f;
            _own.SetColor(Colour, mark.Ember ? Glow(mark, picture, there) : Lit(mark, picture, there));
            // In DD2's close-up a camera of their own draws the fighters over everything else, and what lies on their skin belongs to them.
            bool near = FightCloseUp.Lens != null && mark.Body.gameObject.layer == FightCloseUp.Layer;
            Graphics.DrawMesh(mark.Sheet, Matrix4x4.identity, mark.Paint, near ? FightCloseUp.Layer : layer, near ? FightCloseUp.Lens : camera, 0, _own, ShadowCastingMode.Off, receiveShadows: false);
        }
    }

    // Every point where the skin has it now, one step towards the eye.
    private static bool Follow(Mark mark, Vector3 eye)
    {
        mark.Body.GetPropertyBlock(_theirs);
        float nearer = Above + (_theirs.HasFloat(DepthOffset) ? _theirs.GetFloat(DepthOffset)
            : mark.Body.sharedMaterial is { } paint && paint.HasProperty(DepthOffset) ? paint.GetFloat(DepthOffset) : 0f);
        var low = Vector3.positiveInfinity;
        var high = Vector3.negativeInfinity;
        int known = -1;
        var bone = Matrix4x4.identity;
        var skin = mark.Pulls == null ? SkinOf(mark.Body) : null;
        for (int i = 0; i < mark.Rest.Length; i++)
        {
            var point = Vector3.zero;
            if (skin != null) point = skin.Stands.MultiplyPoint3x4(skin.Points[mark.Points[i]]);
            else
            {
                if (mark.Pulls[i] == null) continue;
                foreach (var (number, much) in mark.Pulls[i])
                {
                    if (number != known)
                    {
                        if (number >= mark.Bones.Length || mark.Bones[number] == null) return false;
                        bone = Now(mark, number);
                        known = number;
                    }
                    point += bone.MultiplyPoint3x4(mark.Rest[i]) * much;
                }
            }
            point += (eye - point).normalized * nearer;
            mark.Now[i] = point;
            low = Vector3.Min(low, point);
            high = Vector3.Max(high, point);
        }
        mark.Sheet.vertices = mark.Now;
        mark.Sheet.bounds = new Bounds((low + high) / 2f, high - low);
        return true;
    }

    private sealed class Skin
    {
        public readonly List<Vector3> Points = new();
        public Matrix4x4 Stands;
        public int Frame = -1;
    }

    private static readonly Dictionary<SkinnedMeshRenderer, Skin> Skins = new();
    private static Mesh _pose;

    // All of a body's skin as it is now, asked once a frame.
    private static Skin SkinOf(SkinnedMeshRenderer body)
    {
        if (!Skins.TryGetValue(body, out var skin)) Skins[body] = skin = new Skin();
        if (skin.Frame == Time.frameCount) return skin;
        if (_pose == null) _pose = new Mesh { name = "DD3 skin", hideFlags = HideFlags.HideAndDontSave };
        body.BakeMesh(_pose, useScale: true);
        _pose.GetVertices(skin.Points);
        skin.Stands = body.transform.localToWorldMatrix;
        skin.Frame = Time.frameCount;
        return skin;
    }

    // Where a bone has gone since the body was drawn, asked once a frame.
    private static readonly Dictionary<(int Body, int Bone), Matrix4x4> Moved = new();
    private static int _frame = -1;

    private static Matrix4x4 Now(Mark mark, int number)
    {
        if (_frame != Time.frameCount) { _frame = Time.frameCount; Moved.Clear(); }
        var key = (mark.Body.GetInstanceID(), number);
        if (!Moved.TryGetValue(key, out var way)) Moved[key] = way = mark.Bones[number].localToWorldMatrix * mark.Skin.Binds[number];
        return way;
    }

    // In the place's light, as the skin round it.
    private static Color Lit(Mark mark, float picture, float there)
    {
        var light = ExpeditionViewStage.Instance is { } place ? place.LightOnFigure(FightLight.ScreenX(mark.On.transform.position)) : HeroLight.None;
        var (r, g, b) = light.Even(.82f, .2f, .2f, 1.35f);
        return new Color(r * picture, g * picture, b * picture, there);
    }

    private static Color Glow(Mark mark, float picture, float there)
    {
        float age = Time.time - mark.Since, fire = Mathf.Clamp01(1f - age / Glows);
        float flicker = .82f + .18f * Mathf.Sin(age * 17f + mark.Number * 1.7f) * Mathf.Sin(age * 7.3f);
        float bright = picture * (.35f + 1.15f * fire) * flicker;
        return new Color(bright, bright, bright, there * Mathf.Lerp(.28f, 1f, fire));
    }
}
