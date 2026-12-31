using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Ui;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private static readonly ConcurrentDictionary<int, ConcurrentBag<byte[]>> Pages = new();
    private MaterialPropertyBlock _partTint;
    private static readonly Dictionary<string, bool> PaintsKnown = new();
    private static bool _paintsWanted;
    private MaterialPropertyBlock _paintTint;

    private readonly struct SceneMesh
    {
        public readonly Mesh Mesh;
        /// <summary>Its paint, and the one it wears in a place that stands the other way round (<see cref="Turn"/>).</summary>
        public readonly Material Paint, Turned;
        public readonly Matrix4x4 Local;
        public readonly PaintedScenery.Part Part;
        public readonly int Index, Drawings;
        public readonly IPaintedMotion Motion;

        public SceneMesh(Mesh mesh, Material paint, Material turned, Matrix4x4 local, PaintedScenery.Part part, int index,
            int drawings, IPaintedMotion motion)
        {
            Mesh = mesh;
            Paint = paint;
            Turned = turned;
            Local = local;
            Part = part;
            Index = index;
            Drawings = drawings;
            Motion = motion;
        }
    }

    internal static string PaintedRoot
    {
        get
        {
            string chosen = Plugin.PaintedSceneryPath?.Value;
            if (chosen == null || chosen.Length <= 0)
                return Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "data", PaintedFolder);
            return chosen;
        }
    }

    /// <summary>The region whose places this quest shows. The parts of the Darkest Dungeon have painted places only: without
    /// that pack DD1's own paintings stand there.</summary>
    internal static string Scenery(QuestOffer quest)
    {
        string region = RegionalScenery.Of(quest);
        return RegionalScenery.For(region) is { PaintedOnly: true } && !Paints(region) ? quest.Dungeon : region;
    }

    internal static bool Paints(string region)
    {
        bool wanted = Plugin.PaintedScenery?.Value == true && Plugin.Expedition3D?.Value == true
            && !CrawlSceneryCheck.UsesPaintings;
        if (_paintsWanted != wanted) PaintsKnown.Clear();
        _paintsWanted = wanted;
        if (region == null || !wanted) return false;
        if (!PaintsKnown.TryGetValue(region, out bool has)) PaintsKnown[region] = has = HasPainted(region);
        return has;
    }

    private static bool HasPainted(string region)
    {
        if (Plugin.PaintedScenery?.Value != true || region == null
            || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
            return false;
        try { return PackFiles.Exists(Path.Combine(PaintedRoot, region, "view.json")); }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " painted pack: " + ex.Message
                + "; using the earlier scenery");
            return false;
        }
    }

    /// <summary>How many pixels the scenery's picture has for each of the window's.</summary>
    internal static float PictureDetail => Mathf.Clamp(Plugin.SceneryDetail?.Value ?? 2f, 1f, 3f);

    private float Detail => _painted ? PictureDetail : 0f;

    private static ExpeditionViewPack ReadCatalog(string folder, string region, bool painted)
    {
        if (painted)
        {
            try
            {
                var pack = ExpeditionViewPack.LoadPainted(PaintedRoot, region);
                if (pack != null)
                {
                    ReadLight(pack, region);
                    ReadCamp(pack, region);
                    ReadPasts(pack);
                    return pack;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("[expedition3d] " + region + " painted pack: " + ex.Message
                    + "; using the earlier scenery");
            }
        }
        return ExpeditionViewPack.Load(folder, region);
    }

    private static void ReadLight(ExpeditionViewPack pack, string region)
    {
        try
        {
            Plugin.Log.LogInfo($"[expedition3d] {region}: {pack.ReadLight(PaintedRoot, region)} scenes light the party");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " light: " + ex.Message + "; the party keeps its own light");
        }
    }

    private static void ReadCamp(ExpeditionViewPack pack, string region)
    {
        try
        {
            pack.Camp = PaintedCamps.Load(PaintedRoot, region);
            if (pack.Camp != null) Plugin.Log.LogInfo("[expedition3d] " + region + ": a painted camp");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " camp: " + ex.Message + "; the party camps in its room");
        }
    }

    private static void ReadPasts(ExpeditionViewPack pack)
    {
        try
        {
            pack.Pasts = PaintedPasts.Load(PaintedRoot);
            if (pack.Pasts.Count > 0) Plugin.Log.LogInfo($"[expedition3d] {pack.Pasts.Count} rooms beyond the altars");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] the past: " + ex.Message + "; the old bosses come out into the dark round their altars");
        }
    }

    private static GateData ReadPaintedGates(string region)
    {
        try
        {
            var gate = PaintedGates.Load(PaintedRoot, region);
            if (gate != null)
            {
                return WithSolids(new GateData { Gate = ReadPainted(gate.Gate), Post = gate.Post != null ? ReadPainted(gate.Post)
                    : null, Board = gate.Board != null ? ReadPainted(gate.Board) : null, Passing = gate.Passing != null
                    ? ReadPainted(gate.Passing) : null });
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " gate: " + ex.Message + "; using the way posts");
        }
        try
        {
            string folder = Path.Combine(PaintedRoot, region);
            string road = Path.Combine(folder, "travel.gltf");
            return new GateData { Trail = ReadPainted(Path.Combine(folder, "entry.gltf")), Road = PackFiles.Exists(road)
                ? ReadPainted(road) : null };
        }
        catch (Exception ex2)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " painted exits: " + ex2.Message
                + "; using the earlier ones");
            return null;
        }
    }

    private static SceneBytes ReadPainted(string file)
    {
        var model = GltfModel.Load(file);
        LayFloor(model, file);
        CheckStatic(model);
        var pictures = new Dictionary<string, SharedPaints.Page>(StringComparer.Ordinal);
        try { return ReadPainted(model, pictures); }
        catch
        {
            foreach (var page in pictures.Values) page.Release();
            throw;
        }
    }

    private static SceneBytes ReadPainted(GltfModel model, Dictionary<string, SharedPaints.Page> pictures)
    {
        long unpacked = 0L, own = 0L;
        foreach (var material in model.Materials)
        {
            string file = material.BaseColor;
            if (file == null || pictures.ContainsKey(file)) continue;
            if (PackFiles.Length(file) is < 0 or > 32L << 20 || pictures.Count >= 20)
                throw new InvalidDataException("Painted picture missing or over budget: " + Path.GetFileName(file));
            var page = pictures[file] = SharedPaints.Hold(file);
            bool first = page.Read(() =>
            {
                using var stream = new BufferedStream(PackFiles.OpenRead(file), 1 << 20);
                return PaintedPicture.Read(stream, Lend);
            });
            if (first) own += page.Bytes;
            if ((unpacked += page.Bytes) > 400L << 20)
                throw new InvalidDataException("Painted scene exceeds its texture budget");
        }
        var shapes = new List<(Vector3[], Vector2[])>(model.Primitives.Count);
        foreach (var part in model.Primitives)
        {
            if (part.VertexCount == 0 || part.Triangles.Length == 0 || part.Uv == null || part.Node < 0 || part.Material < 0
                || part.Material >= model.Materials.Count)
                throw new InvalidDataException("A painted part needs geometry, paint and a node");
            var points = new Vector3[part.VertexCount];
            var uv = new Vector2[part.VertexCount];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector3(part.Positions[i * 3], part.Positions[i * 3 + 1], part.Positions[i * 3 + 2]);
                uv[i] = new Vector2(part.Uv[i * 2], part.Uv[i * 2 + 1]);
            }
            shapes.Add((points, uv));
        }
        return new SceneBytes { Model = model, Pictures = pictures, OwnBytes = own, Shapes = shapes, Textures = new Dictionary<string,
            byte[]>() };
    }

    private static readonly Lazy<SceneFloors> Floors = new(() =>
    {
        try { return SceneFloors.Load(PaintedRoot); }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] floors: " + ex.Message + "; the places keep their old ones");
            return null;
        }
    });

    /// <summary>Gives the place its floor drawn anew, when the pack "floors" has one for it. Runs on the reader thread.</summary>
    private static void LayFloor(GltfModel place, string file)
    {
        string name = SceneFloors.Name(file);
        if (Floors.Value?.TryGet(name, out var floor) != true) return;
        try
        {
            if (!SceneFloors.Lay(place, GltfModel.Load(Path.Combine(PaintedRoot, SceneFloors.Folder, name + ".gltf")), floor))
                Plugin.Log.LogWarning("[expedition3d] " + name + ": the new floor is for another edition of the place");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + name + " floor: " + ex.Message + "; the place keeps its old one");
        }
    }

    internal static byte[] Lend(int length) =>
        Pages.TryGetValue(length, out var bag) && bag.TryTake(out var page) ? page : new byte[length];

    internal static void TakeBack(byte[] page)
    {
        if (page.Length >= 1048576) Pages.GetOrAdd(page.Length, _ => new ConcurrentBag<byte[]>()).Add(page);
    }

    /// <summary>One page more on the graphics card; those that are there already come with it. True when the place has them all.</summary>
    private static bool UploadPicture(SceneBytes content, List<UnityEngine.Object> owned)
    {
        if (content?.Pictures == null) return true;
        content.Uploaded ??= new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        bool brought = false;
        while (content.Pictures.Count > 0 && !brought)
        {
            var (path, page) = content.Pictures.Select(p => (p.Key, p.Value)).First();
            var texture = page.Show(out brought);
            content.Pictures.Remove(path);
            owned.Add(texture);            // the place's hold goes on with what it owns
            content.Uploaded.Add(path, texture);
        }
        return content.Pictures.Count == 0;
    }

    private static GameObject NewPainted(List<UnityEngine.Object> owned, Transform parent)
    {
        var geometry = new GameObject("DD3 painted expedition scene");
        owned.Add(geometry);
        geometry.transform.SetParent(parent, worldPositionStays: false);
        return geometry;
    }

    private GameObject BuildPainted(SceneBytes content, List<UnityEngine.Object> owned, Transform parent)
    {
        while (!UploadPicture(content, owned))
        {
        }
        var geometry = NewPainted(owned, parent);
        int order = 0;
        for (int i = 0; i < content.Model.Primitives.Count; i++)
            BuildPart(content, i, owned, geometry.transform, ref order);
        return geometry;
    }

    private void BuildPart(SceneBytes content, int index, List<UnityEngine.Object> owned, Transform parent, ref int order)
    {
        var veil = Shader.Find("Sprites/Default");
        if (veil == null || !veil.isSupported)
            throw new InvalidOperationException("DD2's sprite shader is unavailable");
        var part = content.Model.Primitives[index];
        var info = content.Model.Materials[part.Material];
        var paint = new Material(info.Blend ? veil : _paintShader) { name = info.Name };
        owned.Add(paint);
        var c = info.BaseColorFactor;
        if (c.Length != 4) throw new InvalidDataException("Invalid 3D material color");
        paint.SetColor(info.Blend ? "_Color" : "_BaseColor", new Color(c[0], c[1], c[2], c[3]));
        if (info.BaseColor != null)
            paint.SetTexture(info.Blend ? "_MainTex" : "_BaseMap", content.Uploaded[info.BaseColor]);
        var mesh = new Mesh { name = part.Mesh, indexFormat = part.VertexCount > 65535 ? IndexFormat.UInt32
            : IndexFormat.UInt16 };
        owned.Add(mesh);
        var tuple = content.Shapes[index];
        var points = tuple.Points;
        var uv = tuple.Uv;
        mesh.vertices = points;
        mesh.uv = uv;
        mesh.triangles = part.Triangles;
        if (info.Blend)
        {
            if (info.BaseColor == null) PaintVeil(mesh, uv);
            else
            {
                mesh.colors32 = Enumerable.Repeat(new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue),
                    uv.Length).ToArray();
            }
        }
        mesh.RecalculateBounds();
        if (info.Blend)
            paint.renderQueue = (mesh.bounds.max.z < -0.5f ? AtTheLens : SeeThrough) + Math.Min(order++, 299);
        var live = PaintedScenery.Read(info.Name);
        var place = new GameObject(part.Mesh) { layer = Layer };
        place.transform.SetParent(parent, worldPositionStays: false);
        place.AddComponent<MeshFilter>().sharedMesh = mesh;
        if (live.Kind == PaintedScenery.Kind.Fire) place.AddComponent<PaintedFire>().Light(mesh, uv, live);
        else if (live.Kind == PaintedScenery.Kind.Sparks)
            place.AddComponent<PaintedSparks>().Light(mesh, points, live.Clump);
        else mesh.UploadMeshData(markNoLongerReadable: true);
        var meshRenderer = place.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = paint;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        if (live.Kind == PaintedScenery.Kind.Flame && live.Drawing > 0) place.SetActive(false);
    }

    private static void CacheMeshes(GameObject root, List<SceneMesh> into, List<UnityEngine.Object> owned)
    {
        var toRoot = root.transform.worldToLocalMatrix;
        var list = root.GetComponentsInChildren<MeshFilter>(true)
            .Select(f => (Filter: f, Paint: f.GetComponent<MeshRenderer>().sharedMaterial))
            .Select(p => (Filter: p.Filter, Paint: p.Paint, Part: PaintedScenery.Read(p.Paint.name))).ToList();
        var drawings = list.Where(p => p.Part.Kind == PaintedScenery.Kind.Flame).GroupBy(p => p.Part.Clump)
            .ToDictionary(g => g.Key, g => g.Max(p => p.Part.Drawing) + 1);
        foreach (var(filter, paint, part) in list)
        {
            into.Add(new SceneMesh(filter.sharedMesh, paint, Turn(paint, owned), toRoot * filter.transform.localToWorldMatrix,
                part, into.Count, part.Kind == PaintedScenery.Kind.Flame ? drawings[part.Clump] : 0,
                filter.GetComponent<IPaintedMotion>()));
        }
    }

    /// <summary>
    /// A solid paint for a place that stands the other way round. In a mirror image every triangle runs the other way:
    /// Unity allows for that with its own scene objects, but not with what is drawn by hand, which it then takes for back
    /// sides and leaves out (the ground and the houses vanished, only the two-sided cut-outs stayed). So this paint shows
    /// the other side.
    /// </summary>
    private static Material Turn(Material paint, List<UnityEngine.Object> owned)
    {
        if (!paint.HasProperty("_Cull") || paint.GetFloat("_Cull") != (float)CullMode.Back) return paint;
        var turned = new Material(paint) { name = paint.name };
        turned.SetFloat("_Cull", (float)CullMode.Front);
        owned.Add(turned);
        return turned;
    }

    private void DrawPart(in SceneMesh part, Matrix4x4 space, Camera cam)
    {
        float now = Time.unscaledTime;
        var paint = space.determinant < 0f ? part.Turned : part.Paint;
        var pose = space * part.Local;
        bool plain = _void <= 0f && _past <= 0f;
        var (strength, light) = _void <= 0f ? (1f, Color.white) : Swallowed(part);
        if (_past > 0f)
        {
            var (left, shade) = Faded(part);
            strength *= left;
            light *= shade;
        }
        if (Closing)
        {
            light *= CloseLight;
            if (part.Paint.renderQueue >= AtTheLens) strength *= 1f - Mathf.Clamp01(_close.Dark * 1.6f);   // DD1 takes the foreground away
            plain = false;
        }
        if (Burning && part.Paint.renderQueue >= AtTheLens)
        {
            strength *= NearestBehindFire;
            plain = false;
        }
        switch (part.Part.Kind)
        {
            case PaintedScenery.Kind.Fire:
            case PaintedScenery.Kind.Sparks:
                part.Motion.Show(now);
                break;
            case PaintedScenery.Kind.Hearth:
                light *= PaintedScenery.Hearth(now, part.Part.Clump);
                plain = false;
                break;
            case PaintedScenery.Kind.Flame:
                if (PaintedScenery.Drawing(now, part.Part.Clump, part.Drawings) != part.Part.Drawing) return;
                break;
            case PaintedScenery.Kind.Glow:
                var colour = part.Paint.GetColor("_Color");
                strength *= PaintedScenery.Glow(now, part.Index, colour.b > colour.r);
                plain = false;
                break;
            case PaintedScenery.Kind.Mist:
                var (x, thickness) = PaintedScenery.Drift(now, part.Index);
                pose *= Matrix4x4.Translate(new Vector3(x, 0f, 0f));
                strength *= thickness;
                plain = false;
                break;
            case PaintedScenery.Kind.Shaft:
                strength *= PaintedScenery.Shaft(now, part.Index);
                plain = false;
                break;
        }
        if (strength <= 0f) return;
        Graphics.DrawMesh(part.Mesh, pose, paint, Layer, cam, 0, plain ? null : Tint(paint, light, strength),
            ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
    }

    /// <summary>A part's own colour in another light, thinner by <paramref name="strength"/>.</summary>
    private MaterialPropertyBlock Tint(Material paint, Color light, float strength)
    {
        bool solid = paint.HasProperty("_BaseColor");
        var colour = paint.GetColor(solid ? "_BaseColor" : "_Color");
        colour = new Color(colour.r * light.r, colour.g * light.g, colour.b * light.b, colour.a * strength);
        if (!solid) return Strength(colour, 1f);
        _paintTint ??= new MaterialPropertyBlock();
        _paintTint.SetColor("_BaseColor", colour);
        return _paintTint;
    }

    private MaterialPropertyBlock Strength(Color colour, float strength)
    {
        colour.a *= strength;
        _partTint ??= new MaterialPropertyBlock();
        _partTint.SetColor("_Color", colour);
        return _partTint;
    }
}

internal interface IPaintedMotion
{
    void Show(float seconds);
}
