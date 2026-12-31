using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The stars the Shambler brings (DD1 fights him before its "starfield"; the pictures are DD2's own, from the arena
/// where its Occultist met him). The dark spreads from the spot he comes through and swallows the place behind the
/// party, which is left on a strip of its own ground, and then the stars come out. When he is gone the place comes back.
/// All of it hangs on one curtain close behind the party, so no lamp or tree of the place is left standing before the
/// stars, and is measured in points of the 1920 x 720 picture, y upwards from its top edge.
/// </summary>
internal sealed partial class ExpeditionViewStage
{
    private const string StarPictures =
        "Assets/Art/Textures/Environments/StressRealm/Occultist/hero_story_occultist_shambler_env_";
    private static readonly string[] StarNames = { "spiral", "stars_02", "stars_01", "stars_03" };

    private const float SwallowSeconds = 1.3f, DawnSeconds = 1.1f, ReturnSeconds = 1.9f;
    /// <summary>How far behind the party the curtain hangs and the ground is lost in the dark (scene units).</summary>
    private const float Curtain = 1.3f, GroundLost = 5.2f;
    /// <summary>Where the curtain ends above the ground, and how far the haze over that line reaches.</summary>
    private const float GroundLine = -606f, HazeAbove = 90f, HazeBelow = 36f;
    /// <summary>The eye's height and distance, and the point it looks level at.</summary>
    private const float EyeHeight = 4.5f, EyeDistance = 23f, Level = -230f;
    private static readonly Vector2 ComesThroughAt = new(1255f, -505f), SpiralAt = new(1330f, -225f);
    private const int StarsAfter = 2940;

    /// <summary>What he leaves of the place's own light: a cold violet, and a rim of it from the spiral behind.</summary>
    private static readonly HeroLight Starlight = new(.86f, .77f, 1.08f,
        new HeroLight.Lamp(1.25f, .55f, 1.85f, .62f, .3f, .55f), new HeroLight.Lamp(.34f, .38f, .95f, -.75f, .35f, .3f));

    private readonly AsyncOperationHandle<Texture2D>[] _starReads = new AsyncOperationHandle<Texture2D>[StarNames.Length];
    private readonly Material[] _starPaint = new Material[StarNames.Length];
    private bool _starsRead, _starsFailed;
    private Material _voidPaint, _groundPaint, _hazePaint;
    private Mesh _voidMesh, _groundMesh, _hazeMesh;
    private readonly Mesh[] _starMesh = new Mesh[StarNames.Length];
    private readonly List<Vector3> _points = new();
    private readonly List<Vector2> _pictureAt = new();
    private MaterialPropertyBlock _starTint;
    private float _void, _sky, _starClock;
    private int _starFrame;

    /// <summary>How far the dark has spread over the place, 0 to 1.</summary>
    internal float Void => _void;

    /// <summary>He is on his way: the dark is still spreading, or the stars are still coming out. A fight waits for it.</summary>
    internal bool StarsComing(Driver driver) => WantsStars(driver) && _painted && _geometry != null && !_starsFailed && _sky < 1f;

    /// <summary>The stars have a light of their own, and so has an altar of the past: the dying torch darkens them no further.</summary>
    internal float TorchOver(float light) => Mathf.Lerp(Mathf.Lerp(light, 75f, _sky), 80f, _beyond ? 1f : _past);

    private static bool WantsStars(Driver driver) =>
        driver?.Crawl?.Visitor is { } visitor && driver.Phase is Phase.Crawling or Phase.Fighting
        && (driver.Phase == Phase.Fighting || driver.Crawl.FightWaiting) && Session.Current?.Zones?.BringsStars(visitor) == true;

    /// <summary>Whether he may come before long: the torch is nearly out, or his altar stands in this hall.</summary>
    private static bool StarsNear(Driver driver)
    {
        var exp = driver.Expedition;
        if (exp.Light <= 10f) return true;
        if (exp.InRoom || driver.Crawl?.CurrentCorridor is not { } hall) return false;
        foreach (var tile in hall.Tiles)
            if (tile.Content == HallContent.Curio && !tile.Resolved && tile.ContentId == "shamblers_altar") return true;
        return false;
    }

    private void TickStars(Driver driver, ExpeditionState exp)
    {
        bool wanted = WantsStars(driver) && _painted && _geometry != null;
        if (wanted || _void > 0f || _painted && exp?.Map != null && StarsNear(driver)) ReadStars();
        if (_starsFailed) { _void = _sky = 0f; return; }
        float step = Mathf.Min(.1f, Time.unscaledDeltaTime);
        if (wanted)
        {
            _void = Mathf.MoveTowards(_void, 1f, step / SwallowSeconds);
            // The dark holds until the pictures are read.
            if (_void >= .8f && StarsStand()) _sky = Mathf.MoveTowards(_sky, 1f, step / DawnSeconds);
        }
        else if (_void > 0f)
        {
            _sky = Mathf.MoveTowards(_sky, 0f, step / (ReturnSeconds * .45f));
            if (_sky <= .35f) _void = Mathf.MoveTowards(_void, 0f, step / (ReturnSeconds * .7f));
        }
    }

    private void ReadStars()
    {
        if (_starsRead || _starsFailed) return;
        _starsRead = true;
        try
        {
            for (int i = 0; i < StarNames.Length; i++)
                _starReads[i] = NativeAssets.Load<Texture2D>(StarPictures + StarNames[i] + ".png");
        }
        catch (Exception ex) { FailStars(ex.Message); }
    }

    private bool StarsStand()
    {
        if (_starPaint[0] != null) return true;
        if (!_starsRead) return false;
        foreach (var read in _starReads) if (!read.IsValid() || !read.IsDone) return false;
        try
        {
            var shader = Shader.Find("Sprites/Default");
            for (int i = 0; i < StarNames.Length; i++)
            {
                var picture = _starReads[i].Result;
                if (picture == null) throw new InvalidOperationException(StarNames[i] + " is missing");
                // The spiral is painted on black: it is light, added to the dark.
                var paint = i == 0 ? Shine(picture) : new Material(shader) { mainTexture = picture };
                paint.name = "DD3 " + StarNames[i];
                paint.renderQueue = StarsAfter + 1 + i;
                _starPaint[i] = paint;
            }
            return true;
        }
        catch (Exception ex) { FailStars(ex.Message); return false; }
    }

    private Material Shine(Texture picture)
    {
        var paint = new Material(_paintShader);
        paint.SetTexture("_BaseMap", picture);
        paint.SetFloat("_SrcBlend", (float)BlendMode.One);
        paint.SetFloat("_DstBlend", (float)BlendMode.One);
        paint.SetFloat("_ZWrite", 0f);
        paint.SetFloat("_Cull", (float)CullMode.Off);
        return paint;
    }

    private void FailStars(string why)
    {
        _starsFailed = true;
        ReleaseStars();
        Plugin.Log.LogWarning("[expedition3d] no stars for the Shambler: " + why + "; he comes in the dark");
    }

    private void ReleaseStars()
    {
        foreach (var read in _starReads) if (read.IsValid()) UnityEngine.AddressableAssets.Addressables.Release(read);
        Array.Clear(_starReads, 0, _starReads.Length);
        for (int i = 0; i < _starPaint.Length; i++) if (_starPaint[i] != null) { Destroy(_starPaint[i]); _starPaint[i] = null; }
        for (int i = 0; i < _starMesh.Length; i++) if (_starMesh[i] != null) { Destroy(_starMesh[i]); _starMesh[i] = null; }
        foreach (var owned in new UnityEngine.Object[] { _voidPaint, _groundPaint, _hazePaint, _voidMesh, _groundMesh, _hazeMesh })
            if (owned != null) Destroy(owned);
        _voidPaint = _groundPaint = _hazePaint = null;
        _voidMesh = _groundMesh = _hazeMesh = null;
        _starsRead = false;
        _void = _sky = 0f;
    }

    /// <summary>How a part of the place looks while the dark takes it: fires and lamps go out, the ground turns to a
    /// dim violet, and what stood between the party and the eye is gone.</summary>
    private (float Strength, Color Paint) Swallowed(in SceneMesh part)
    {
        float left = part.Part.Kind switch
        {
            PaintedScenery.Kind.Fire or PaintedScenery.Kind.Sparks or PaintedScenery.Kind.Flame => 1f - Mathf.Clamp01(_void * 2.4f),
            PaintedScenery.Kind.Glow or PaintedScenery.Kind.Shaft => 1f - Mathf.Clamp01(_void * 1.6f),
            PaintedScenery.Kind.Mist => 1f - _void,
            _ => part.Paint.renderQueue >= AtTheLens ? 1f - Mathf.Clamp01(_void * 1.3f) : 1f,
        };
        return (left, Color.Lerp(Color.white, new Color(.4f, .33f, .62f), _void));
    }

    /// <summary>The dark and the stars behind the party, for a camera that sees the place through <paramref name="space"/>
    /// with the party at <paramref name="view"/>.</summary>
    private void DrawStars(ExpeditionViewPack.Scene scene, Matrix4x4 space, float view, Camera cam)
    {
        if (_void <= 0f) return;
        MakeVoid();
        if (_starFrame != Time.frameCount)
        {
            // Their own clock stands while nothing is drawn (DD2 loading the fight), so they never jump.
            _starFrame = Time.frameCount;
            _starClock += Mathf.Min(.1f, Time.unscaledDeltaTime);
            SpreadVoid();
            if (_sky > 0f) MoveStars();
        }
        float point = scene.Width / 1920f * (EyeDistance + Curtain) / EyeDistance;
        var curtain = space * Matrix4x4.TRS(new Vector3(view - scene.AnchorX * point, EyeHeight - Level * point, Curtain),
            Quaternion.identity, new Vector3(point, point, 1f));
        void Draw(Mesh mesh, Material paint, Matrix4x4 at, Color colour)
        {
            _starTint ??= new MaterialPropertyBlock();
            _starTint.SetColor(paint == _starPaint[0] ? "_BaseColor" : "_Color", colour);
            Graphics.DrawMesh(mesh, at, paint, Layer, cam, 0, _starTint,
                ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
        }
        Draw(_groundMesh, _groundPaint, space * Matrix4x4.Translate(Vector3.right * view), new Color(1f, 1f, 1f, _void));
        Draw(_voidMesh, _voidPaint, curtain, new Color(1f, 1f, 1f, Mathf.Clamp01(_void * 3f)));
        Draw(_hazeMesh, _hazePaint, curtain, new Color(1f, 1f, 1f, Mathf.Clamp01(_void * 2f - 1f)));
        if (_sky <= 0f || _starPaint[0] == null) return;
        float dawn = Mathf.SmoothStep(0f, 1f, _sky);
        Draw(_starMesh[0], _starPaint[0], curtain, new Color(dawn, dawn, dawn, 1f));
        Draw(_starMesh[1], _starPaint[1], curtain, new Color(1f, 1f, 1f, dawn * .6f));
        Draw(_starMesh[2], _starPaint[2], curtain, new Color(1f, 1f, 1f, dawn * .75f));
        Draw(_starMesh[3], _starPaint[3], curtain, new Color(1f, 1f, 1f, dawn * (.5f + .35f * Mathf.Sin(_starClock * .72f))));
    }

    /// <summary>DD2's own pace: the spiral turns once in 48 seconds, the stars drift for minutes, a few of them twinkle.
    /// </summary>
    private void MoveStars()
    {
        float t = _starClock;
        // DD2 painted the spiral a little off the middle of its picture, and it must not wobble as it turns.
        Hang(0, SpiralAt, 1500f, t * 7.5f, new Vector2(.481f, .539f));
        Hang(1, new Vector2(900f + 170f * Mathf.Sin(t * .021f), -330f), 2360f, t * .35f, new Vector2(.5f, .5f));
        Hang(2, new Vector2(960f - 200f * Mathf.Sin(t * .026f + 1f), -300f), 2280f, 180f - t * .5f, new Vector2(.5f, .5f));
        Hang(3, new Vector2(860f, -310f), 2360f, 8f, new Vector2(.5f, .5f));
    }

    /// <summary>One square picture, turned about <paramref name="pivot"/> and cut off where the ground begins.</summary>
    private void Hang(int which, Vector2 at, float size, float turn, Vector2 pivot)
    {
        _points.Clear();
        _pictureAt.Clear();
        float cos = Mathf.Cos(turn * Mathf.Deg2Rad), sin = Mathf.Sin(turn * Mathf.Deg2Rad);
        (Vector2 Uv, Vector3 Point) Corner(int i)
        {
            var uv = new Vector2(i is 1 or 2 ? 1f : 0f, i is 2 or 3 ? 1f : 0f);
            var from = (uv - pivot) * size;
            return (uv, new Vector3(at.x + from.x * cos - from.y * sin, at.y + from.x * sin + from.y * cos, 0f));
        }
        for (int i = 0; i < 4; i++)
        {
            var (uv, point) = Corner(i);
            var (nextUv, next) = Corner((i + 1) % 4);
            bool above = point.y >= GroundLine;
            if (above) { _points.Add(point); _pictureAt.Add(uv); }
            if (above == next.y >= GroundLine) continue;
            float cut = (GroundLine - point.y) / (next.y - point.y);
            _points.Add(Vector3.Lerp(point, next, cut));
            _pictureAt.Add(Vector2.Lerp(uv, nextUv, cut));
        }
        var mesh = _starMesh[which];
        if (mesh == null)
        {
            _starMesh[which] = mesh = new Mesh { name = "DD3 " + StarNames[which] };
            mesh.MarkDynamic();
        }
        mesh.Clear();
        if (_points.Count < 3) return;
        mesh.SetVertices(_points);
        mesh.SetUVs(0, _pictureAt);
        mesh.colors32 = Whites[_points.Count - 3];
        mesh.triangles = Fans[_points.Count - 3];
        mesh.bounds = Everywhere;
    }

    // A square cut once by a line has three, four or five corners.
    private static readonly Color32[][] Whites = { White(3), White(4), White(5) };
    private static readonly int[][] Fans = { new[] { 0, 2, 1 }, new[] { 0, 2, 1, 0, 3, 2 }, new[] { 0, 2, 1, 0, 3, 2, 0, 4, 3 } };
    private static readonly Bounds Everywhere = new(Vector3.zero, Vector3.one * 20000f);

    private static Color32[] White(int count)
    {
        var colours = new Color32[count];
        for (int i = 0; i < count; i++) colours[i] = new Color32(255, 255, 255, 255);
        return colours;
    }

    private const int VoidSpokes = 96;
    // How far out each ring of the dark lies, and how dark it still is there: full past the picture's corners.
    private static readonly (float Share, float Alpha)[] VoidRings = { (.3f, 1f), (.55f, 1f), (.7f, .84f), (.82f, .5f), (.92f, .16f), (1f, 0f) };

    private void MakeVoid()
    {
        if (_voidMesh != null) return;
        var shader = Shader.Find("Sprites/Default");
        _groundPaint = new Material(shader) { name = "DD3 the ground is lost", renderQueue = StarsAfter - 1 };
        _voidPaint = new Material(shader) { name = "DD3 the dark spreads", renderQueue = StarsAfter };
        _hazePaint = new Material(shader) { name = "DD3 haze over the ground", renderQueue = StarsAfter + 1 + StarNames.Length };

        _voidMesh = new Mesh { name = "DD3 the dark" };
        _voidMesh.MarkDynamic();
        var colours = new Color32[1 + VoidSpokes * VoidRings.Length];
        var faces = new List<int>();
        colours[0] = Night(1f);
        for (int ring = 0; ring < VoidRings.Length; ring++)
            for (int spoke = 0; spoke < VoidSpokes; spoke++)
            {
                colours[1 + ring * VoidSpokes + spoke] = Night(VoidRings[ring].Alpha);
                int next = (spoke + 1) % VoidSpokes;
                if (ring == 0) faces.AddRange(new[] { 0, 1 + spoke, 1 + next });
                else
                {
                    int a = 1 + (ring - 1) * VoidSpokes, b = 1 + ring * VoidSpokes;
                    faces.AddRange(new[] { a + spoke, b + spoke, b + next, a + spoke, b + next, a + next });
                }
            }
        SpreadVoid();
        _voidMesh.colors32 = colours;
        _voidMesh.SetTriangles(faces, 0);
        _voidMesh.bounds = Everywhere;

        // The ground sinks into the dark the farther it lies, and a haze hides where the curtain ends.
        _groundMesh = Strip("DD3 the ground's end", 8, far => (new Vector3(28f, .02f, Mathf.Lerp(-.4f, GroundLost, far)), Mathf.SmoothStep(0f, .9f, far)));
        _hazeMesh = Strip("DD3 the haze", 12, up =>
        {
            float y = Mathf.Lerp(-HazeBelow, HazeAbove, up);
            return (new Vector3(4000f, GroundLine + y, -.01f), Mathf.SmoothStep(0f, .92f, y < 0f ? 1f + y / HazeBelow : 1f - y / HazeAbove));
        });
    }

    /// <summary>A band from edge to edge whose darkness changes across it.</summary>
    private static Mesh Strip(string name, int steps, Func<float, (Vector3 Right, float Alpha)> at)
    {
        var points = new Vector3[(steps + 1) * 2];
        var shades = new Color32[points.Length];
        var faces = new List<int>();
        for (int i = 0; i <= steps; i++)
        {
            var (right, alpha) = at(i / (float)steps);
            points[i * 2] = new Vector3(-right.x, right.y, right.z);
            points[i * 2 + 1] = right;
            shades[i * 2] = shades[i * 2 + 1] = Night(alpha);
            if (i < steps) faces.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
        }
        var mesh = new Mesh { name = name, vertices = points, colors32 = shades };
        mesh.SetTriangles(faces, 0);
        mesh.bounds = Everywhere;
        return mesh;
    }

    // In linear light; DD2's own colour grading lifts it a little and turns it bluer.
    private static Color32 Night(float alpha) => new(1, 0, 2, (byte)(alpha * 255f + .5f));

    /// <summary>The dark runs out like ink, in tongues, until it has passed the edges of the picture.</summary>
    private void SpreadVoid()
    {
        if (_voidMesh == null) return;
        float reach = Mathf.Lerp(28f, 3300f, _void * _void * (1.6f - .6f * _void));
        _points.Clear();
        _points.Add(ComesThroughAt);
        foreach (var (share, _) in VoidRings)
            for (int spoke = 0; spoke < VoidSpokes; spoke++)
            {
                float angle = spoke * Mathf.PI * 2f / VoidSpokes;
                float tongue = 1f + share * (.2f * Mathf.Sin(angle * 3f + 1.3f + _starClock * .9f)
                    + .13f * Mathf.Sin(angle * 7f - _starClock * 1.4f) + .08f * Mathf.Sin(angle * 13f + 2f + _starClock * 1.9f));
                float r = reach * share * tongue;
                _points.Add(new Vector3(ComesThroughAt.x + Mathf.Cos(angle) * r,
                    Mathf.Max(GroundLine, ComesThroughAt.y + Mathf.Sin(angle) * r), 0f));
            }
        _voidMesh.SetVertices(_points);
    }
}
