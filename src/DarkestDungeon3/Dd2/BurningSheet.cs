using System.Collections.Generic;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The last picture of a place, which burns away as a picture does before the next place. It hangs on a sheet close behind the party, and the other
/// place is drawn as far behind that sheet as it takes, so the party itself stands there all the time, alive, before both places.
/// </summary>
internal sealed class BurningSheet
{
    private const float BurnSeconds = 1.85f, SheetBehind = 1.3f;
    /// <summary>So many times as far from the eye, and so many times as large, the place behind the sheet looks as it does without it.</summary>
    private const float PushedAway = 1.9f;
    private const int SheetAfter = 2952;

    /// <summary>What the fire leaves along the rim, across it in points of the picture: black paper, and what still glows of it.</summary>
    private static readonly (float Off, Color Colour)[] Char =
    {
        (1f, Of(5, 3, 3, 1f)), (13f, Of(7, 4, 3, .96f)), (26f, Of(12, 6, 4, .62f)), (52f, Of(18, 8, 5, 0f)),
    };
    private static readonly (float Off, Color Hot, Color Cool)[] Ember =
    {
        (-7f, Of(190, 50, 8, 0f), Of(90, 16, 4, 0f)), (-2f, Of(240, 104, 22, .85f), Of(110, 20, 5, .55f)), (.8f, Of(255, 214, 120, 1f), Of(168, 38, 8, .95f)),
        (3.4f, Of(255, 136, 36, 1f), Of(128, 24, 6, .9f)), (7f, Of(196, 48, 10, .9f), Of(70, 12, 4, .6f)), (13f, Of(90, 16, 5, 0f), Of(30, 6, 3, 0f)),
    };
    private static readonly Color SparkHot = Of(255, 158, 58, 1f), SparkCool = Of(170, 32, 6, 1f);

    /// <summary>A mesh's own colours are taken as they are, not as a picture's: they are counted in light.</summary>
    private static Color Of(byte r, byte g, byte b, float a)
    {
        var light = new Color(r / 255f, g / 255f, b / 255f).linear;
        light.a = a;
        return light;
    }

    private struct Spark
    {
        public float X, Y, Way, Climb, Born, Life, Size, Sway;
    }

    /// <summary>The lines of sight of a camera, in the place's own measures.</summary>
    private readonly struct Sight
    {
        private readonly Vector3 _eye, _middle, _across, _up;

        public Sight(Camera cam, Vector3 origin)
        {
            // Counted from the eye itself: the places stand so far out that their own numbers are too coarse for this.
            Matrix4x4 open = cam.projectionMatrix.inverse, turned = cam.cameraToWorldMatrix;
            Vector3 Way(float x, float y) => turned.MultiplyVector(open.MultiplyPoint(new Vector3(x, y, .9f)));
            _eye = cam.transform.position - origin;
            _middle = Way(0f, 0f);
            _across = Way(1f, 0f) - _middle;
            _up = Way(0f, 1f) - _middle;
        }

        /// <summary>The point of the sheet seen at a point of the picture.</summary>
        public Vector3 OnSheet(float x, float y, float nearer)
        {
            var way = _middle + _across * (x / 960f - 1f) + _up * (y / 360f - 1f);
            return _eye + way * ((SheetBehind - nearer - _eye.z) / way.z);
        }
    }

    private float _burnt = -1f;
    private BurningPicture _burning;
    private RenderTexture _last;
    private Material _lastPaint, _rimPaint;
    private Mesh _sheet, _rim;
    private int _cutAt = -1;
    private readonly List<Spark> _sparks = new();
    private int _sparksFlown;
    private readonly List<Vector3> _sheetPoints = new();
    private readonly List<Vector2> _sheetUv = new();
    private readonly List<Color> _rimColours = new();
    private readonly List<int> _rimTriangles = new();

    /// <summary>It is alight.</summary>
    internal bool Burning => _burnt >= 0f;

    /// <summary>How much of its time it has burnt, 0 to 1; below 0 it does not burn.</summary>
    internal float Burnt => _burnt;

    /// <summary>The cut-outs close to the eye are laid over everything: they come when the fire has gone by.</summary>
    internal float NearestBehind => Mathf.Clamp01(_burnt * 2.6f - 1.5f);

    /// <summary>The place on show, drawn behind the sheet with all that is in it as long as the other burns before it.</summary>
    internal Matrix4x4 Behind(Matrix4x4 space, Camera cam)
    {
        if (!Burning) return space;
        var eye = cam.transform.position;
        return Matrix4x4.Translate(eye) * Matrix4x4.Scale(Vector3.one * PushedAway) * Matrix4x4.Translate(-eye) * space;
    }

    /// <summary>How far a camera must see that sees so far without the sheet.</summary>
    internal float Far(float far) => Burning ? far * PushedAway : far;

    /// <summary>The picture that is to burn, before its colours are laid on: they come with the new one.</summary>
    internal void Keep(RenderTexture picture)
    {
        if (_last == null || !_last.IsCreated() || _last.width != picture.width || _last.height != picture.height || _last.graphicsFormat != picture.graphicsFormat)
        {
            ReleaseLast();
            var plain = picture.descriptor;
            plain.depthBufferBits = 0;
            _last = new RenderTexture(plain) { name = "DD3 the place that burns", hideFlags = HideFlags.HideAndDontSave };
            _last.Create();
        }
        Graphics.CopyTexture(picture, _last);
    }

    /// <summary>It catches fire at this point of the picture (1920 x 720, y upwards).</summary>
    internal void Light(Vector2 from, int seed)
    {
        _burnt = 0f;
        _burning = new BurningPicture(from.x, from.y, seed);
    }

    /// <summary>It burns on for a frame. True: nothing is left of it, and it can be put out.</summary>
    internal bool BurnOn()
    {
        _burnt += Mathf.Min(.1f, Time.unscaledDeltaTime) / BurnSeconds;
        return _burnt >= 1f;
    }

    /// <summary>What is left of the picture, for a camera that sees the place through <paramref name="space"/>.</summary>
    /// <param name="eye">The place's own camera: every other sees it from the same spot, so one cut does for all.</param>
    internal void Draw(Matrix4x4 space, Camera cam, Camera eye, Shader shader)
    {
        if (!Burning || _burning == null || _last == null) return;
        if (_cutAt != Time.frameCount) CutPicture(eye, shader);
        Draw(_sheet, _lastPaint);
        Draw(_rim, _rimPaint);

        void Draw(Mesh mesh, Material paint) => Graphics.DrawMesh(mesh, space, paint, ExpeditionViewStage.Layer, cam, 0, null, ShadowCastingMode.Off, receiveShadows: false, null,
            LightProbeUsage.Off, null);
    }

    /// <summary>The picture as the fire has left it this moment.</summary>
    private void CutPicture(Camera eye, Shader shader)
    {
        _cutAt = Time.frameCount;
        if (_lastPaint == null)
        {
            _lastPaint = new Material(shader) { name = "DD3 the place that burns", renderQueue = SheetAfter };
            _lastPaint.SetFloat("_ZWrite", 0f);
            _lastPaint.SetFloat("_Cull", (float)CullMode.Off);
            _rimPaint = new Material(Shader.Find("Sprites/Default")) { name = "DD3 its burning rim", renderQueue = SheetAfter + 1 };
            _sheet = Fresh(_lastPaint.name);
            _rim = Fresh(_rimPaint.name);
        }
        _lastPaint.SetTexture("_BaseMap", _last);
        // Slowly at first, as a hole is burnt into paper, and then faster and faster.
        _burning.Cut(Mathf.Pow(_burnt, 1.55f) * 1.02f);
        var sight = new Sight(eye, ExpeditionViewStage.Origin);
        LaySheet(sight);
        LayRim(sight);

        static Mesh Fresh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            return mesh;
        }
    }

    private void LaySheet(in Sight sight)
    {
        _sheetPoints.Clear();
        _sheetUv.Clear();
        foreach (var (x, y) in _burning.Points)
        {
            _sheetPoints.Add(sight.OnSheet(x, y, 0f));
            _sheetUv.Add(new Vector2(x / BurningPicture.Width, y / BurningPicture.Height));
        }
        _sheet.Clear();
        _sheet.SetVertices(_sheetPoints);
        _sheet.SetUVs(0, _sheetUv);
        _sheet.SetTriangles(_burning.Triangles, 0);
        _sheet.bounds = Starfield.Everywhere;
    }

    private void LayRim(in Sight sight)
    {
        _sheetPoints.Clear();
        _rimColours.Clear();
        _rimTriangles.Clear();
        float now = Time.unscaledTime;
        var rim = _burning.Rim;
        for (int i = 0; i + 1 < rim.Count; i += 2)                              // the black first, then what still glows
        {
            for (int end = 0; end < 2; end++)
            {
                var at = rim[i + end];
                foreach (var (off, colour) in Char) Add(sight, at.X + at.TowardsX * off, at.Y + at.TowardsY * off, .02f, colour);
            }
            Strip(Char.Length);
        }
        for (int i = 0; i + 1 < rim.Count; i += 2)
        {
            for (int end = 0; end < 2; end++)
            {
                var at = rim[i + end];
                float heat = Mathf.Clamp01(at.Heat + .16f * Mathf.Sin(now * 9f + at.X * .031f + at.Y * .047f)), wide = .6f + .95f * heat;
                foreach (var (off, hot, cool) in Ember)
                    Add(sight, at.X + at.TowardsX * off * wide, at.Y + at.TowardsY * off * wide, .03f, Color.Lerp(cool, hot, Mathf.SmoothStep(0f, 1f, heat)));
            }
            Strip(Ember.Length);
        }
        LaySparks(sight, now);
        _rim.Clear();
        _rim.SetVertices(_sheetPoints);
        _rim.SetColors(_rimColours);
        _rim.SetTriangles(_rimTriangles, 0);
        _rim.bounds = Starfield.Everywhere;

        void Strip(int wide)
        {
            int first = _sheetPoints.Count - 2 * wide;
            for (int n = 0; n + 1 < wide; n++) Square(first + n, first + wide + n, first + n + 1, first + wide + n + 1);
        }
    }

    private void Add(in Sight sight, float x, float y, float nearer, Color colour)
    {
        _sheetPoints.Add(sight.OnSheet(x, y, nearer));
        _rimColours.Add(colour);
    }

    private void Square(int a, int b, int c, int d)
    {
        _rimTriangles.Add(a);
        _rimTriangles.Add(b);
        _rimTriangles.Add(c);
        _rimTriangles.Add(c);
        _rimTriangles.Add(b);
        _rimTriangles.Add(d);
    }

    /// <summary>Sparks fly up from where it burns, and go out.</summary>
    private void LaySparks(in Sight sight, float now)
    {
        const int Most = 90;
        var rim = _burning.Rim;
        while (_sparksFlown < Most * Mathf.Clamp01(_burnt * 1.25f) && rim.Count > 0)
        {
            var from = rim[Random.Range(0, rim.Count)];
            _sparksFlown++;
            _sparks.Add(new Spark
            {
                X = from.X, Y = from.Y, Born = now, Life = Random.Range(.35f, .95f), Size = Random.Range(1.1f, 2.7f), Climb = Random.Range(60f, 210f),
                Way = from.TowardsX * -70f + Random.Range(-60f, 60f), Sway = Random.Range(0f, 6.28f),
            });
        }
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var spark = _sparks[i];
            float age = now - spark.Born, left = 1f - age / spark.Life;
            if (left <= 0f) { _sparks.RemoveAt(i); continue; }
            float x = spark.X + spark.Way * age + 9f * Mathf.Sin(age * 7f + spark.Sway), y = spark.Y + spark.Climb * age * (1f + .7f * age), size = spark.Size * (.5f + .5f * left);
            var colour = Color.Lerp(SparkCool, SparkHot, left * left);
            colour.a = Mathf.Clamp01(left * 2.4f);
            int first = _sheetPoints.Count;
            Add(sight, x - size, y, .05f, colour);
            Add(sight, x + size * .3f, y - size * 1.2f, .05f, colour);
            Add(sight, x - size * .3f, y + size * 1.2f, .05f, colour);
            Add(sight, x + size, y, .05f, colour);
            Square(first, first + 1, first + 2, first + 3);
        }
    }

    internal void PutOut()
    {
        _burnt = -1f;
        _burning = null;
        _sparks.Clear();
        _sparksFlown = 0;
        ReleaseLast();
    }

    private void ReleaseLast()
    {
        if (_last == null) return;
        _last.Release();
        Object.Destroy(_last);
        _last = null;
    }

    internal void Release()
    {
        ReleaseLast();
        foreach (var owned in new Object[] { _lastPaint, _rimPaint, _sheet, _rim }) if (owned != null) Object.Destroy(owned);
        _lastPaint = _rimPaint = null;
        _sheet = _rim = null;
    }
}
