using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>One of DD1's skeleton animations as a sheet standing in the world, posed as often as DD1 drew it.</summary>
internal sealed class SpineFigure
{
    /// <summary>DD1 draws a monster so many units high for a man of DD2's height.</summary>
    internal const float Unit = 1.9f / 300f;
    private const float PosesASecond = 30f;
    private const float Headroom = 1.6f;       // how much brighter than its paint a figure may stand in a lamp's light

    /// <summary>An animation file with its picture. A pose is worked out once: the Shrieker at rest goes through the same
    /// thirty over and over.</summary>
    internal sealed class Film
    {
        public readonly SpineSkeleton Skeleton;
        private readonly SpineAtlas _atlas;
        private readonly string _picture;
        private readonly (int Width, int Height) _page;
        private Material _paint;
        private readonly Dictionary<(string Clip, int Pose, bool WitchCast), Posed> _posed = new();
        private float _high;

        private Film(string path)
        {
            _picture = path + ".png";
            _page = PngImage.Size(_picture);
            Skeleton = SpineSkeleton.Load(path + ".skel");
            _atlas = SpineAtlas.Parse(File.ReadAllText(path + ".atlas"));
        }

        /// <summary>On any thread: no more than the files say. Null where one of them is missing.</summary>
        public static Film Read(string path) =>
            File.Exists(path + ".skel") && File.Exists(path + ".atlas") && File.Exists(path + ".png") ? new Film(path) : null;

        /// <summary>What it is drawn with. Its picture goes to the card when it is first drawn: where a 3D figure stands for it, never.</summary>
        public Material Paint
        {
            get
            {
                if (_paint == null && Art.Png(_picture) is { } picture && Shader.Find("Sprites/Default") is { } shader)
                    _paint = new Material(shader) { name = "DD3 " + Path.GetFileNameWithoutExtension(_picture), mainTexture = picture,
                        renderQueue = FightDark.MonstersQueue, hideFlags = HideFlags.HideAndDontSave };
                return _paint;
            }
        }

        /// <summary>How high it reaches in its first pose, in DD1's units.</summary>
        public float High => _high > 0f ? _high
            : _high = Skeleton.Animations.FirstOrDefault() is { } first ? Mathf.Max(1f, At(first.Name, 0f, loop: true).High) : 1f;

        public Posed At(string clip, float seconds, bool loop, bool witchCast = false)
        {
            float length = Length(this, clip);
            int last = Mathf.Max(0, Mathf.RoundToInt(length * PosesASecond) - (loop ? 1 : 0)), pose = Mathf.FloorToInt(seconds * PosesASecond);
            pose = loop ? pose % (last + 1) : Mathf.Min(pose, last);
            if (!_posed.TryGetValue((clip, pose, witchCast), out var posed))
            {
                var pieces = Skeleton.Pose(_atlas, clip, pose / PosesASecond, loop);
                if (witchCast) WitchModel.RemoveBody(pieces);
                _posed[(clip, pose, witchCast)] = posed = new Posed(pieces, _page);
            }
            return posed;
        }
    }

    /// <summary>One pose as Unity wants it, facing left as DD1's monsters do.</summary>
    internal sealed class Posed
    {
        public readonly Vector3[] Corners;
        public readonly Vector2[] Places;
        public readonly Color[] Paint;
        public readonly float[] Across;      // 0 at its left edge, 1 at its right
        public readonly int[] Faces;
        public readonly float Middle, Wide, High;

        /// <param name="picture">How large its picture is, where the atlas does not say.</param>
        public Posed(List<SpineSkeleton.Piece> pieces, (int Width, int Height) picture)
        {
            static Color Of(uint c) => new((c >> 24) / 255f, (c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
            pieces.RemoveAll(piece => (piece.Color & 255) <= 1);
            int corners = pieces.Sum(piece => piece.Positions.Length / 2), at = 0, face = 0;
            (Corners, Places, Paint, Across, Faces) = (new Vector3[corners], new Vector2[corners], new Color[corners], new float[corners], new int[pieces.Sum(piece => piece.Triangles.Length)]);
            float left = float.MaxValue, right = float.MinValue;
            foreach (var piece in pieces)
            {
                float pw = piece.Page.Width > 0 ? piece.Page.Width : picture.Width, ph = piece.Page.Height > 0 ? piece.Page.Height : picture.Height;
                var paint = Of(piece.Color);
                foreach (int corner in piece.Triangles) Faces[face++] = at + corner;
                for (int i = 0; i < piece.Positions.Length; i += 2, at++)
                {
                    float x = -piece.Positions[i];
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x);
                    High = Mathf.Max(High, piece.Positions[i + 1]);
                    Corners[at] = new Vector3(x, piece.Positions[i + 1], 0f);
                    Places[at] = new Vector2(piece.PagePixels[i] / pw, 1f - piece.PagePixels[i + 1] / ph);
                    Paint[at] = paint;
                }
            }
            Wide = corners == 0 ? 0f : Mathf.Max(1f, right - left);
            Middle = corners == 0 ? 0f : (left + right) / 2f;
            for (int i = 0; i < corners; i++) Across[i] = (Corners[i].x - left) / Wide;
        }
    }

    private static readonly Dictionary<string, Film> Films = new();
    private static readonly Dictionary<string, Task<Film>> Asked = new();

    private readonly MaterialPropertyBlock _shine = new();
    private Color[] _colours = Array.Empty<Color>();
    private Mesh _sheet;
    private Posed _posed;
    private HeroLight _light = HeroLight.None;

    /// <summary>The film of this name, or null when DD1 has none.</summary>
    internal static Film Of(string folder, string stem)
    {
        string path = Path.Combine(folder, stem);
        if (Films.TryGetValue(path, out var film)) return film;
        try
        {
            if (Asked.TryGetValue(path, out var asked))
            {
                Asked.Remove(path);
                using var _ = FrameTally.Time("a drawing's bones waited for");
                film = asked.GetAwaiter().GetResult();
            }
            else
            {
                using var _ = FrameTally.Time("a drawing's bones read on the spot");
                film = Film.Read(path);
                Plugin.Log.LogInfo($"[drawn] {stem} was read on the spot");
            }
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[drawn] {stem}: {e.Message}"); }
        return Films[path] = film;
    }

    /// <summary>Somebody will want this film soon: it is read in the background.</summary>
    /// <param name="drawn">It will be seen, so its picture is wanted too. Otherwise only how long its clips are.</param>
    internal static void Ask((string Folder, string Stem) file, bool drawn = true)
    {
        string path = Path.Combine(file.Folder, file.Stem);
        if (!Films.ContainsKey(path) && !Asked.ContainsKey(path)) Asked.Add(path, Task.Run(() => Film.Read(path)));
        if (drawn) Art.Ask(path + ".png");
    }

    /// <summary>How long one of its animations runs: 0 for a pose that is only held.</summary>
    internal static float Length(Film film, string clip) => film?.Skeleton.Animation(clip)?.Duration ?? 0f;

    /// <summary>Draw it with its feet on a point of the world, upright and turned to the camera.</summary>
    /// <param name="size">World units for one of DD1's.</param>
    /// <param name="seen">1 is all of it, 0 nothing.</param>
    /// <param name="nearer">Which is over which where two meet: the higher number.</param>
    /// <param name="paint">Its picture drawn otherwise, and not in a fight of DD2's, whose exposure is made up for.</param>
    /// <param name="by">The camera that draws it, where that is another one than the one it is turned to.</param>
    /// <param name="stays">DD1 hides some figures while its camera is on whom they strike (the Prophet's stones). Here they stay in sight, as they are when the clip ends.</param>
    internal void Draw(Film film, string clip, float seconds, bool loop, Vector3 feet, float size, HeroLight light, float seen, Camera camera, int layer, int nearer = 0, bool stays = false, Material paint = null, bool witchCast = false, Camera by = null)
    {
        if (film?.Paint == null || seen <= .004f) return;
        var posed = film.At(clip, seconds, loop, witchCast);
        if (posed.Faces.Length == 0 && stays) posed = film.At(clip, Length(film, clip), loop: false, witchCast: witchCast);
        if (posed.Faces.Length == 0) return;
        if (_sheet == null || posed != _posed || !light.Near(_light)) Pose(posed, light);
        // Unity draws what is see-through from the far to the near, by the middle of its box: the box is moved, the sheet is not.
        var box = new Bounds(new Vector3(posed.Middle, 300f, -400f * nearer), new Vector3(posed.Wide + 200f, 1400f, 1800f));
        if (_sheet.bounds != box) _sheet.bounds = box;
        // DD2 brightens the whole picture by its resting exposure, and the scene behind it goes in as much darker: so does this.
        float bright = paint != null ? Headroom : Headroom * Mathf.Pow(2f, -FightEffects.RestExposure);
        _shine.SetColor("_Color", new Color(bright, bright, bright, seen));
        var ahead = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
        if (ahead.sqrMagnitude < 1e-4f) ahead = camera.transform.forward;
        Graphics.DrawMesh(_sheet, Matrix4x4.TRS(feet, Quaternion.LookRotation(ahead), Vector3.one * size), paint ?? film.Paint, layer, by != null ? by : camera, 0, _shine,
            ShadowCastingMode.Off, receiveShadows: false);
    }

    internal void Release()
    {
        if (_sheet != null) UnityEngine.Object.Destroy(_sheet);
        _sheet = null;
        _posed = null;
    }

    private void Pose(Posed posed, HeroLight light)
    {
        if (_sheet == null)
        {
            _sheet = new Mesh { name = "DD3 drawn figure", hideFlags = HideFlags.HideAndDontSave };
            _sheet.MarkDynamic();
        }
        if (_colours.Length != posed.Corners.Length) _colours = new Color[posed.Corners.Length];
        for (int i = 0; i < _colours.Length; i++) _colours[i] = posed.Paint[i] * Lit(light, posed.Across[i]);
        if (posed != _posed)
        {
            _sheet.Clear();
            _sheet.vertices = posed.Corners;
            _sheet.uv = posed.Places;
            _sheet.colors = _colours;
            _sheet.triangles = posed.Faces;
        }
        else _sheet.colors = _colours;
        (_posed, _light) = (posed, light);
    }

    // The place's light on a flat sheet: a lamp on the right brightens its right side.
    private static Color Lit(in HeroLight light, float across)
    {
        const float place = .9f, lamps = .3f;
        float right = Mathf.SmoothStep(0f, 1f, across), left = 1f - right;
        float Of(float all, float fromRight, float fromLeft) =>
            Mathf.Clamp(place * all + lamps * (fromRight * (.25f + right) + fromLeft * (.25f + left)), 0f, Headroom) / Headroom;
        return new Color(Of(light.R, light.Right.R, light.Left.R), Of(light.G, light.Right.G, light.Left.G), Of(light.B, light.Right.B, light.Left.B), 1f);
    }
}
