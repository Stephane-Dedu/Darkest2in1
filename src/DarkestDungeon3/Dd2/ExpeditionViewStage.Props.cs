using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// What stands in a place: curios, what blocks the way, traps. They are objects made of DD2's own models, and every camera
/// that looks at the place sees them, also behind a fight. The hall the party enters is furnished with all it holds before
/// the door opens. Worker threads read the objects and paint the light of their spot onto them; the main thread only hands
/// the finished picture to the graphics card, one a frame.
/// </summary>
internal sealed partial class ExpeditionViewStage
{
    private const string PropFolder = "props";
    private const int MostProps = 48, PropWorkers = 2;
    // DD2's paint is made for its own shaders. This much light makes it one with the painted places.
    private const float PropSky = .9f, PropLamps = 1f, PropColour = .8f;
    private const float ShadowAboveGround = .03f;
    // The line round a thing the party can use: how wide, and how far behind the thing it is drawn. An altar is deep and has a
    // hole in it, and the line of its arms must not show before the dark in there.
    private const float RimWidth = .026f, RimBehind = 1.014f, RimBehindAltar = 1.040f, RimBreath = 2.6f, RimFarOff = .46f;

    private sealed class PropShape
    {
        public SceneProp Data;
        public Mesh Body, Ground;
        public Texture2D Shade;
        public LivingProp Living;    // null for what only stands there
        public (float X, float Y, float Z, float Tall)? Blaze;
    }

    private sealed class LitProp
    {
        public SceneProp Data;
        public byte[] Picture;
    }

    private sealed class PropPaint
    {
        public Task<LitProp> Lighting;
        public PropShape Shape;
        public Texture2D Picture;
        public bool Failed;
    }

    private static readonly ConcurrentBag<byte[]> PropPages = new();
    private static Task<ScenePropIndex> _propIndexRead;
    private readonly Dictionary<(string Name, bool Used), PropShape> _propShapes = new();
    private readonly Dictionary<SceneStand, PropPaint> _props = new();
    private readonly Stopwatch _propSlice = new();
    private List<SceneStand> _standing = new(), _wantedProps = new();
    private ExpeditionState _standsFor;
    private int _standsMark;
    private Material _propSolid, _propCut, _propShade, _propRim, _propNight;
    private MaterialPropertyBlock _propTint, _propVeil, _propLine;

    /// <summary>The list of objects, or null while it is being read and when the pack is missing.</summary>
    private static ScenePropIndex PropIndex
    {
        get
        {
            _propIndexRead ??= Load(() =>
            {
                var index = ScenePropIndex.Load(Path.Combine(PaintedPacks.Root, PropFolder));
                Plugin.Log.LogInfo("[props] " + (index == null ? "no objects here; curios keep their paintings" : index.Count + " objects"));
                return index;
            }, PropFolder);
            return _propIndexRead.IsCompleted ? _propIndexRead.Result : null;
        }
    }

    private static string SpriteOf(string curio) => Session.Current?.Content?.Curios?.SpriteOf(curio);

    /// <summary>Whether the painted places show this curio as an object of their own: then nobody needs its painting.</summary>
    internal static bool HasProp(string curio) =>
        Instance is { _painted: true } && PropIndex?.Curio(curio, SpriteOf(curio)) != null;

    /// <summary>Whether all that stands in the first place is there to be drawn.</summary>
    internal bool PropsReady(ExpeditionState exp) => !_painted || _propIndexRead is { IsCompleted: true } && (PropIndex == null
        || ReferenceEquals(_standsFor, exp)
        && _standing.All(stand => _props.TryGetValue(stand, out var prop) && (prop.Failed || prop.Picture != null)));

    /// <summary>Whether the place itself shows what stands on this square of the hall (-1: in this room), or is about to.</summary>
    internal bool Shows(int spot) => _images.On(spot) || TryStand(spot, out var stand) && !(_props.TryGetValue(stand, out var prop) && prop.Failed);

    /// <summary>The name of the object the place shows on this square, or null.</summary>
    internal string NameAt(int spot) => Shows(spot) && TryStand(spot, out var stand) ? stand.Name : null;

    private bool TryStand(int spot, out SceneStand found)
    {
        foreach (var stand in _standing)
            if (stand.Spot == spot)
            {
                found = stand;
                return true;
            }
        found = default;
        return false;
    }

    // A sconce or a trap's plate is hard to hit: with anything this thin or flat the room around it counts too.
    private const float Slight = 130f, Flat = 70f;

    /// <summary>Where the object on this square is on the screen, and whether the pointer is on it.</summary>
    internal bool PropAt(int spot, Vector2 mouse, out Rect area)
    {
        area = default;
        if (_camera == null || !TryStand(spot, out var stand) || Painted(stand) is not { } prop) return false;
        var clip = _camera.projectionMatrix * _camera.worldToCameraMatrix * Matrix4x4.Translate(Origin) * Pose(stand);
        area = SceneCurios.AreaOf(prop.Shape.Body.bounds, clip);
        bool slight = area.width < Slight || area.height < Flat;
        if (slight) area = new Rect(0f, 0f, Mathf.Max(area.width, Slight), Mathf.Max(area.height, Flat)) { center = area.center };
        if (!area.Contains(mouse) || !slight && !On(prop, clip, mouse)) return false;
        _curios.Hover(spot);
        return true;
    }

    private static bool On(PropPaint prop, in Matrix4x4 clip, Vector2 mouse)
    {
        var back = clip.inverse;
        var ndc = new Vector3(mouse.x / 960f - 1f, 1f - mouse.y / 360f, -1f);
        var from = back.MultiplyPoint(ndc);
        ndc.z = .5f;
        var way = (back.MultiplyPoint(ndc) - from).normalized;
        return prop.Shape.Data.Hit(from.x, from.y, from.z, way.x, way.y, way.z);
    }

    private static Matrix4x4 Pose(in SceneStand stand) => Matrix4x4.Translate(new Vector3(stand.X, 0f, stand.Z));

    /// <summary>The object as it should look there; until its light is ready, as it looks from the other side.</summary>
    private PropPaint Painted(in SceneStand stand)
    {
        if (_props.TryGetValue(stand, out var prop) && (prop.Picture != null || prop.Failed)) return prop.Picture != null ? prop : null;
        foreach (var pair in _props)
            if (pair.Value.Picture != null && pair.Key.Spot == stand.Spot && pair.Key.Used == stand.Used && pair.Key.Place == stand.Place
                && pair.Key.Alone == stand.Alone && pair.Key.Name == stand.Name)
                return pair.Value;
        return null;
    }

    private void TickProps(ExpeditionState exp, bool hurry)
    {
        if (!_painted || _catalog == null || exp?.Map == null || PropIndex is not { } index) return;
        int mark = SceneStands.Mark(exp);
        if (!ReferenceEquals(exp, _standsFor) || mark != _standsMark)
        {
            (_standsFor, _standsMark) = (exp, mark);
            var cast = _catalog.Cast(exp);
            _standing = SceneStands.Here(exp, cast, index, SpriteOf);
            _wantedProps = SceneStands.Ahead(exp, cast, index, SpriteOf);
            foreach (var stand in _standing) if (IsAltar(stand) && !stand.Used) _wantedProps.Insert(1, stand.InTheDark());
            _gatesChanged = true;   // the place's own picture shows them too
            if (_props.Count > MostProps) DropProps(new HashSet<SceneStand>(_wantedProps));
        }
        int busy = 0;
        bool handed = false;
        _propSlice.Restart();
        foreach (var stand in _wantedProps)
        {
            if (!_props.TryGetValue(stand, out var prop))
            {
                if (busy >= PropWorkers) break;
                _props.Add(stand, new PropPaint { Lighting = LightProp(stand) });
                busy++;
            }
            else if (prop.Lighting == null) continue;
            else if (!prop.Lighting.IsCompleted) busy++;
            else if (!handed || hurry && _propSlice.Elapsed.TotalMilliseconds < HurryMs)
            {
                handed = true;
                using (FrameTally.Time("a thing of the place")) Hand(stand, prop);
            }
        }
    }

    private static Task<LitProp> LightProp(SceneStand stand)
    {
        string file = stand.Name + (stand.Used ? ".used.prop" : ".new.prop");
        var light = stand.Alone ? NightOnAltar : stand.Light.Scaled(LightStrength).Calm(PropColour, 1f);
        return Load(() =>
        {
            var prop = SceneProp.Read(PackFiles.ReadAllBytes(Path.Combine(PaintedPacks.Root, PropFolder, file)), PropPage);
            var picture = PropPage(prop.PictureBytes);
            prop.Light(light, PropSky, PropLamps, picture);
            PropPages.Add(prop.GiveBackPaint());
            return new LitProp { Data = prop, Picture = picture };
        }, file);
    }

    /// <summary>A used page that is large enough, or a new one with room to spare for the next object.</summary>
    private static byte[] PropPage(int bytes)
    {
        for (int tries = 0; tries < 3 && PropPages.TryTake(out var page); tries++)
            if (page.Length >= bytes) return page;
        return new byte[Math.Max(bytes, 2 << 20)];
    }

    private void Hand(SceneStand stand, PropPaint into)
    {
        var lit = into.Lighting.Result;
        into.Lighting = null;
        if (lit == null) { into.Failed = true; return; }
        var picture = new Texture2D(lit.Data.Width, lit.Data.Height, TextureFormat.RGBA32, mipChain: true, linear: false)
        {
            name = stand.Name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
        };
        picture.LoadRawTextureData(lit.Picture);
        picture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        PropPages.Add(lit.Picture);
        if (!_propShapes.TryGetValue((stand.Name, stand.Used), out var shape))
            _propShapes.Add((stand.Name, stand.Used), shape = Shape(lit.Data, stand.Name));
        (into.Picture, into.Shape) = (picture, shape);
        if (stand.Place == _choice) _gatesChanged = true;
    }

    private static PropShape Shape(SceneProp prop, string name)
    {
        int count = prop.Points.Length / 3;
        var points = new Vector3[count];
        var uv = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            points[i] = new Vector3(prop.Points[i * 3], prop.Points[i * 3 + 1], prop.Points[i * 3 + 2]);
            uv[i] = new Vector2(prop.Uv[i * 2], prop.Uv[i * 2 + 1]);
        }
        var body = new Mesh { name = name, subMeshCount = 2, vertices = points, uv = uv };
        bool lives = prop.Limbs.Count > 0;
        if (prop.Cut.Length > 0 || lives) body.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), count).ToArray();
        body.SetTriangles(prop.Solid, 0);
        body.SetTriangles(prop.Cut, 1);
        body.RecalculateBounds();
        if (lives) body.MarkDynamic();
        body.UploadMeshData(markNoLongerReadable: !lives);

        var (left, near, right, far) = (prop.Ground[0], prop.Ground[1], prop.Ground[2], prop.Ground[3]);
        var ground = new Mesh
        {
            name = name + ": shadow",
            vertices = new[] { new Vector3(left, ShadowAboveGround, near), new Vector3(right, ShadowAboveGround, near),
                new Vector3(left, ShadowAboveGround, far), new Vector3(right, ShadowAboveGround, far) },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };
        ground.RecalculateBounds();
        ground.UploadMeshData(markNoLongerReadable: true);
        var shade = new Texture2D(prop.ShadeWidth, prop.ShadeHeight, TextureFormat.RGBA32, mipChain: false, linear: false)
        {
            name = name + ": shadow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        shade.SetPixels32(Array.ConvertAll(prop.Shade, alpha => new Color32(0, 0, 0, alpha)));
        shade.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return new PropShape { Data = prop, Body = body, Ground = ground, Shade = shade, Living = lives ? new LivingProp(prop, body, points) : null, Blaze = prop.Blaze };
    }

    /// <summary>The objects of the place on show, for a camera that sees it through <paramref name="space"/>.</summary>
    private void DrawProps(Matrix4x4 space, Camera cam)
    {
        if (Apart || _choice == null) return;
        _images.Draw(_choice, _viewAt, space, cam, _halo, _paints.Plain);
        if (_standing.Count == 0) return;
        if (_propSolid == null)
        {
            var veil = Shader.Find("Sprites/Default");
            _propSolid = new Material(_paints.Plain) { name = "Object" };
            _propCut = new Material(veil) { name = "Object: cut-out parts", renderQueue = SeeThrough + ExitsAfter - 1 };
            _propShade = new Material(veil) { name = "Object: shadow", renderQueue = SeeThrough };
            _propRim = new Material(_paints.Plain) { name = "Object: rim" };
            _propNight = new Material(veil) { name = "Object: as the dark leaves it", renderQueue = SeeThrough };
            _propTint = new MaterialPropertyBlock();
            _propVeil = new MaterialPropertyBlock();
            _propLine = new MaterialPropertyBlock();
        }
        var dark = Color.Lerp(Color.white, new Color(.4f, .33f, .62f), Void) * Color.Lerp(Color.white, PastShade, _past) * _shot.Light;
        dark.a = 1f;
        foreach (var stand in _standing)
        {
            if (stand.Place != _choice || Mathf.Abs(stand.X - _viewAt) > _choice.Width * .5f + 4f || Painted(stand) is not { } prop)
                continue;
            bool pointedAt = !stand.Used && _curios.IsHovered(stand.Spot);
            bool altar = IsAltar(stand);
            // An altar that waits has a picture for the dark, with nothing but its own light on it.
            var night = altar && !stand.Used && _past > 0f ? Painted(stand.InTheDark()) : null;
            var tint = night != null ? Color.white * _shot.Light : dark;
            if (prop.Shape.Living != null) Stir(stand, prop.Shape, space, cam);
            tint.a = 1f;
            if (pointedAt) tint *= new Color(1.15f, 1.11f, 1.03f, 1f);
            var pose = space * Pose(stand);
            if (_shot.IsAtHand(stand))
            {
                tint = new Color(_shot.View.Lit, _shot.View.Lit, _shot.View.Lit, 1f);
                pose *= Matrix4x4.Scale(new Vector3(1f - .5f * _shot.View.Swell, 1f + _shot.View.Swell, 1f - .5f * _shot.View.Swell));
            }
            _propVeil.SetTexture("_MainTex", prop.Shape.Shade);
            _propVeil.SetColor("_Color", Color.white);
            Draw(prop.Shape.Ground, _propShade, 0, _propVeil);
            if (prop.Shape.Data.Solid.Length > 0)
            {
                _propTint.SetTexture("_BaseMap", night != null && _past >= 1f ? night.Picture : prop.Picture);
                _propTint.SetColor("_BaseColor", tint);
                Draw(prop.Shape.Body, _propSolid, 0, _propTint);
            }
            if (night != null && _past < 1f)
            {
                // The dark comes over it: the other picture on the same body, a hair nearer.
                _propVeil.SetTexture("_MainTex", night.Picture);
                _propVeil.SetColor("_Color", new Color(_shot.Light, _shot.Light, _shot.Light, Mathf.SmoothStep(0f, 1f, _past)));
                var (eye, still) = (cam.transform.position, pose);
                pose = Matrix4x4.Translate(eye) * Matrix4x4.Scale(Vector3.one * .9992f) * Matrix4x4.Translate(-eye) * pose;
                Draw(prop.Shape.Body, _propNight, 0, _propVeil);
                pose = still;
            }
            if (prop.Shape.Data.Cut.Length > 0)
            {
                _propVeil.SetTexture("_MainTex", prop.Picture);
                _propVeil.SetColor("_Color", tint);
                Draw(prop.Shape.Body, _propCut, 1, _propVeil);
            }
            if (altar) DrawHalo(stand, space, cam);
            if (prop.Shape.Blaze is { } blaze) DrawBlaze(stand, blaze, space, cam);
            if (cam == PartyCamera && !_shot.On)
            {
                if (InReach(stand)) DrawRim(stand, prop.Shape, space, cam, pointedAt ? 1f : .62f + .22f * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / RimBreath));
                else if (InSight(stand)) DrawRim(stand, prop.Shape, space, cam, RimFarOff);
            }

            void Draw(Mesh mesh, Material paint, int part, MaterialPropertyBlock block) => Graphics.DrawMesh(mesh, pose, paint, Layer,
                cam, part, block, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
        }
    }

    /// <summary>Whether the party stands before it and may use it: a curio nobody has touched, a trap that lies in wait.</summary>
    private bool InReach(in SceneStand stand)
    {
        var driver = Driver.Instance;
        var exp = driver?.Expedition;
        if (stand.Used || exp == null || driver.Phase != Phase.Crawling || driver.Crawl?.CanNavigate != true || IsCrossing(exp)
            || exp.Camp != null || Ui.UiRoot.ModalOpen || stand.Spot != (exp.InRoom ? -1 : exp.TileIndex)) return false;
        if (exp.InRoom) return !exp.Map.Room(exp.RoomId).CurioTaken;
        return exp.Map.Corridor(exp.CorridorId).Tiles[stand.Spot] is { Resolved: false, Content: HallContent.Curio or HallContent.Trap };
    }

    /// <summary>A curio further down the hall that nobody has touched: DD2's places are full of shelves, books and chests, and only these
    /// can be opened.</summary>
    private static bool InSight(in SceneStand stand)
    {
        var driver = Driver.Instance;
        return !stand.Used && stand.Spot >= 0 && driver?.Expedition is { InRoom: false, Camp: null } exp && driver.Phase == Phase.Crawling
            && stand.Spot < exp.Map.Corridor(exp.CorridorId).Tiles.Count
            && exp.Map.Corridor(exp.CorridorId).Tiles[stand.Spot] is { Resolved: false, Content: HallContent.Curio };
    }

    /// <summary>A line of light round an object, as DD1 has round a curio within reach: the object again in one colour, moved
    /// a little to all sides and pushed back along the line of sight, so that only its edge looks out from behind it.</summary>
    private void DrawRim(in SceneStand stand, PropShape shape, Matrix4x4 space, Camera cam, float breath)
    {
        if (shape.Data.Solid.Length == 0) return;
        bool trap = PropIndex.TryGet(stand.Name, out var kind) && kind.Kind == ScenePropIndex.Kind.Trap;
        _propLine.SetColor("_BaseColor", (trap ? new Color(1f, .36f, .2f) : new Color(1f, .84f, .5f)) * breath);
        var eye = cam.transform.position;
        var behind = Matrix4x4.Translate(eye) * Matrix4x4.Scale(Vector3.one * (IsAltar(stand) ? RimBehindAltar : RimBehind)) * Matrix4x4.Translate(-eye) * space;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            var pose = behind * Matrix4x4.Translate(new Vector3(stand.X + RimWidth * Mathf.Cos(angle), RimWidth * Mathf.Sin(angle), stand.Z));
            Graphics.DrawMesh(shape.Body, pose, _propRim, Layer, cam, 0, _propLine, ShadowCastingMode.Off, receiveShadows: false, null,
                LightProbeUsage.Off, null);
        }
    }

    private void DropProps(ICollection<SceneStand> keep)
    {
        foreach (var stand in _props.Keys.Where(stand => keep == null || !keep.Contains(stand)).ToList())
        {
            if (_props[stand].Picture != null) Destroy(_props[stand].Picture);
            _props.Remove(stand);
        }
    }

    private void ClearProps()
    {
        DropProps(null);
        foreach (var shape in _propShapes.Values)
        {
            Destroy(shape.Body);
            Destroy(shape.Ground);
            Destroy(shape.Shade);
        }
        _propShapes.Clear();
        _standing = new List<SceneStand>();
        _wantedProps = new List<SceneStand>();
        _standsFor = null;
        foreach (var paint in new[] { _propSolid, _propCut, _propShade, _propRim, _propNight }) if (paint != null) Destroy(paint);
        _propSolid = _propCut = _propShade = _propRim = _propNight = null;
        while (PropPages.TryTake(out _)) { }
    }

    /// <summary>Where the thing on this square (-1: in this room) stands on the road's strip, and how far it reaches from there
    /// to the left (below 0), to the right and up. Null when the place does not show it.</summary>
    internal (float X, float Left, float Right, float High)? ThingAt(int spot)
    {
        if (_choice == null || !Shows(spot) || !TryStand(spot, out var stand) || stand.Place != _choice
            || PropIndex?.TryGet(stand.Name, out var size) != true) return null;
        return (_choice.AnchorX + (stand.X - ViewX) * 1920f / _choice.Width, size.Left, size.Right, size.High);
    }

    private const float PointerCounts = 2.2f;                           // a living thing loses interest in a pointer that lies still
    private Vector2 _pointer;
    private float _pointerMoved = -100f;

    /// <summary>Where the pointer is over the page.</summary>
    internal void Notice(Vector2 pointer)
    {
        if ((pointer - _pointer).sqrMagnitude < 9f) return;
        (_pointer, _pointerMoved) = (pointer, Time.unscaledTime);
    }

    private void Stir(SceneStand stand, PropShape shape, Matrix4x4 space, Camera cam)
    {
        var clip = cam.projectionMatrix * cam.worldToCameraMatrix * space * Pose(stand);
        shape.Living.Live(_pastWanted, _wokenAt, eye =>
        {
            if (Time.unscaledTime - _pointerMoved > PointerCounts || _pointer.y > 720f) return null;
            var at = clip.MultiplyPoint(shape.Living.Eyes[eye]);
            return new Vector2(Mathf.Clamp((_pointer.x - (at.x + 1f) * 960f) / 15f, -34f, 34f), Mathf.Clamp(((1f - at.y) * 360f - _pointer.y) / 15f, -20f, 20f));
        });
    }
}
