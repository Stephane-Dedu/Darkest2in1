using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// Beyond the altar of the past (<see cref="Altar"/>, <see cref="PaintedPasts"/>). When every fire of the place is out, the dark place burns
/// away from the altar's eye as a picture does, and behind it is the room of DD1's where the old boss was at home; its own light comes
/// up while the party looks round. He is fought there. When he is dead that room burns away in its turn, and the altar's place is back.
/// Without the pack, or while the room is not ready, all happens in the dark round the altar as <see cref="TickPast"/> says.
///
/// What burns is the last picture of the place without the party. It hangs on a sheet close behind the party, and the other place is
/// drawn as far behind that sheet as it takes, so the party itself stands there all the time, alive, before both places.
/// </summary>
internal sealed partial class ExpeditionViewStage
{
    private const float BurnSeconds = 1.85f, LightsAfter = .06f, LightSeconds = 1.45f;
    /// <summary>How long the party stays where he fell, once nothing is left to read there.</summary>
    private const float Lingers = 1.1f;
    /// <summary>How long the party waits for the altar's place, should it not be at hand any more.</summary>
    private const float DoorPatience = 5f;
    /// <summary>How light the room beyond must be before he comes out.</summary>
    private const float LightEnough = .22f;
    private const float SheetBehind = 1.3f, EyeOfAltar = 2.05f;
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

    private bool _beyond, _keep, _kept;
    private float _burn = -1f, _doorWaits = -1f, _staysUntil;
    private Vector2 _burnsFrom = new(960f, 380f);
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

    /// <summary>The place on show has no exits, no curios and no floor marks of the map's: the camp, and the room beyond the altar.</summary>
    private bool Apart => _atCamp || _beyond;

    /// <summary>One place burns away before another.</summary>
    private bool Burning => _burn >= 0f;

    /// <summary>The cut-outs close to the eye are laid over everything: they come when the fire has gone by.</summary>
    private float NearestBehindFire => Mathf.Clamp01(_burn * 2.6f - 1.5f);

    /// <summary>The place on show, drawn behind the sheet with all that is in it as long as another burns before it.</summary>
    private Matrix4x4 BehindSheet(Matrix4x4 space, Camera cam)
    {
        if (!Burning) return space;
        var eye = cam.transform.position;
        return Matrix4x4.Translate(eye) * Matrix4x4.Scale(Vector3.one * PushedAway) * Matrix4x4.Translate(-eye) * space;
    }

    private float FarNow => Burning ? Far * PushedAway : Far;

    /// <summary>The old boss waits for the room beyond to open and its light to come up.</summary>
    internal bool BeyondOpens(Driver driver) => WantsPast(driver) && _painted && _geometry != null && Beyond(driver) is { } room && _shelf?.Failed(room) != true
        && !(_beyond && !Burning && _past <= LightEnough);

    /// <summary>The party is still there, or on its way back: nobody leaves before the altar's place stands again.</summary>
    internal bool BeyondHolds => _beyond || Burning;

    /// <summary>The room behind the altar that stands where the party is, or null. Once the old boss is dead and the party back, it is gone.</summary>
    private ExpeditionViewPack.Scene Beyond(Driver driver)
    {
        if (_catalog?.Pasts is not { Count: > 0 } rooms || driver?.Expedition is not { InRoom: true } exp || driver.Crawl?.CurrentRoom is not { CurioId: Altar.CurioId } here
            || here.Cleared && !BeyondHolds) return null;
        return Altar.Boss(exp.Quest) is { } boss && rooms.TryGetValue(boss.Key, out var room) ? room : null;
    }

    private void TickBeyond(Driver driver, bool wanted)
    {
        var exp = driver?.Expedition;
        var room = Beyond(driver);
        if (room == null || PaintedCamps.Holds(exp) && !wanted || IsCrossing(exp)) { CloseBeyond(); return; }
        if (Burning)
        {
            _burn += Mathf.Min(.1f, Time.unscaledDeltaTime) / BurnSeconds;
            if (_burn >= 1f) StopBurning();
            return;
        }
        if (driver.Phase != Phase.Crawling && _geometry != null)                // nothing changes behind a fight
        {
            _staysUntil = Time.unscaledTime + Lingers;
            return;
        }
        bool stays = _beyond && !WantsPast(driver) && Lingering(driver);
        bool want = WantsPast(driver) || stays;
        if (want == _beyond) { _keep = _kept = false; _doorWaits = -1f; return; }
        if (_geometry == null)
        {
            // Read back in the middle of it: the party is where it was.
            if (_catalog != null) Cross(want, burns: false);
            return;
        }
        if (want && _past < 1f || Closing) return;
        var next = want ? room : _catalog.Cast(exp)?.Here(exp).Place;
        if (_shelf?.Get(next) == null || TextureFor(exp) == null)
        {
            if (_doorWaits < 0f) _doorWaits = Time.unscaledTime;
            if (!want && Time.unscaledTime - _doorWaits > DoorPatience) Cross(false, burns: false);
            return;
        }
        if (_kept) Cross(want, burns: true);
        else _keep = true;
    }

    /// <summary>His body is there, and perhaps something to take or to read.</summary>
    private bool Lingering(Driver driver)
    {
        if (driver.Crawl.LastSpoils != null || Ui.UiRoot.ModalOpen || Dd2Combat.Returning || Dd2Combat.CoverAlpha > 0f || Shade > 0f) _staysUntil = Time.unscaledTime + Lingers;
        return Time.unscaledTime < _staysUntil;
    }

    private void Cross(bool there, bool burns)
    {
        _burnsFrom = EyeOnPicture();
        (_beyond, _keep, _kept, _doorWaits) = (there, false, false, -1f);
        if (!burns) { _past = 0f; return; }
        _past = 1f;
        _burn = 0f;
        _burning = new BurningPicture(_burnsFrom.x, _burnsFrom.y, Driver.Instance.Expedition.Seed + (there ? 1 : 2));
        Plugin.Log.LogInfo("[expedition3d] " + (there ? "the altar opens" : "the past closes"));
        if (there) Dd1Audio.Play("/general/items/torch");
    }

    /// <summary>Where the altar's eye is on the picture, or would be (points of 1920 x 720, y upwards).</summary>
    private Vector2 EyeOnPicture()
    {
        foreach (var stand in _standing)
        {
            if (!IsAltar(stand) || _camera == null) continue;
            var at = (_camera.projectionMatrix * _camera.worldToCameraMatrix).MultiplyPoint(Origin + new Vector3(stand.X, EyeOfAltar, stand.Z));
            return new Vector2(Mathf.Clamp((at.x + 1f) * 960f, 200f, 1720f), Mathf.Clamp((at.y + 1f) * 360f, 120f, 600f));
        }
        return _burnsFrom;
    }

    /// <summary>How far the light of the place on show is from what it should be. Beyond, it comes up behind the fire.</summary>
    private float PastStep(bool wanted)
    {
        float step = Mathf.Min(.1f, Time.unscaledDeltaTime);
        if (Burning && _burn < LightsAfter) return _past;
        return wanted && !_beyond ? Mathf.MoveTowards(_past, 1f, step / OutSeconds) : Mathf.MoveTowards(_past, 0f, step / (_beyond ? LightSeconds : BackSeconds));
    }

    /// <summary>The picture of the place that is about to burn, before its colours are laid on: they come with the new one.</summary>
    private void KeepPicture(RenderTexture picture)
    {
        if (!_keep || _kept || picture == null) return;
        if (_last == null || !_last.IsCreated() || _last.width != picture.width || _last.height != picture.height || _last.graphicsFormat != picture.graphicsFormat)
        {
            ReleaseLast();
            var plain = picture.descriptor;
            plain.depthBufferBits = 0;
            _last = new RenderTexture(plain) { name = "DD3 the place that burns", hideFlags = HideFlags.HideAndDontSave };
            _last.Create();
        }
        Graphics.CopyTexture(picture, _last);
        _kept = true;
    }

    /// <summary>What is left of the other place's picture, for a camera that sees this one through <paramref name="space"/>.</summary>
    private void DrawBurning(Matrix4x4 space, Camera cam)
    {
        if (!Burning || _burning == null || _last == null) return;
        if (_cutAt != Time.frameCount) CutPicture();
        Draw(_sheet, _lastPaint);
        Draw(_rim, _rimPaint);

        void Draw(Mesh mesh, Material paint) => Graphics.DrawMesh(mesh, space, paint, Layer, cam, 0, null, ShadowCastingMode.Off, receiveShadows: false, null,
            LightProbeUsage.Off, null);
    }

    /// <summary>The picture as the fire has left it this moment. Every camera sees the place from the same spot, so one cut does for all.</summary>
    private void CutPicture()
    {
        _cutAt = Time.frameCount;
        if (_lastPaint == null)
        {
            _lastPaint = new Material(_paintShader) { name = "DD3 the place that burns", renderQueue = SheetAfter };
            _lastPaint.SetFloat("_ZWrite", 0f);
            _lastPaint.SetFloat("_Cull", (float)CullMode.Off);
            _rimPaint = new Material(Shader.Find("Sprites/Default")) { name = "DD3 its burning rim", renderQueue = SheetAfter + 1 };
            _sheet = Fresh(_lastPaint.name);
            _rim = Fresh(_rimPaint.name);
        }
        _lastPaint.SetTexture("_BaseMap", _last);
        // Slowly at first, as a hole is burnt into paper, and then faster and faster.
        _burning.Cut(Mathf.Pow(_burn, 1.55f) * 1.02f);
        var sight = new Sight(_camera, Origin);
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
        _sheet.bounds = Everywhere;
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
        _rim.bounds = Everywhere;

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
        while (_sparksFlown < Most * Mathf.Clamp01(_burn * 1.25f) && rim.Count > 0)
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

    private void StopBurning()
    {
        _burn = -1f;
        _burning = null;
        _sparks.Clear();
        _sparksFlown = 0;
        _gatesChanged = true;               // one picture more, without the last flakes
        ReleaseLast();
    }

    private void CloseBeyond()
    {
        if (Burning) StopBurning();
        (_beyond, _keep, _kept, _doorWaits) = (false, false, false, -1f);
    }

    private void ReleaseLast()
    {
        if (_last == null) return;
        _last.Release();
        Destroy(_last);
        _last = null;
    }

    private void ReleaseBeyond()
    {
        CloseBeyond();
        ReleaseLast();
        foreach (var owned in new Object[] { _lastPaint, _rimPaint, _sheet, _rim }) if (owned != null) Destroy(owned);
        _lastPaint = _rimPaint = null;
        _sheet = _rim = null;
    }
}
