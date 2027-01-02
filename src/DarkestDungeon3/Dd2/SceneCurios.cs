using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>The curios that stand in the scene as paintings: those for which the region has no object of its own. Each is laid over a shallow relief, so that it stands
/// on the ground as the place has it, in the place's own light; and only where it is painted the pointer finds it.</summary>
internal sealed class SceneCurios
{
    private sealed class CurioMesh
    {
        public readonly Mesh Mesh;
        public readonly Vector3[] Points;
        public readonly Vector2[] Uv;
        public readonly int[] Faces;

        public CurioMesh(ExpeditionViewPack.Scene scene, NativeCurioPainting art)
        {
            var shape = new ExpeditionCurioSurface(scene, art);
            const int cols = ExpeditionCurioSurface.Columns, rows = ExpeditionCurioSurface.Rows;
            Points = new Vector3[(cols + 1) * (rows + 1)];
            Uv = new Vector2[Points.Length];
            Faces = new int[cols * rows * 6];
            for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= cols; c++)
            {
                int i = r * (cols + 1) + c;
                float u = (float)c / cols, v = (float)r / rows;
                var p = shape.Vertex(u, v);
                Points[i] = new Vector3(p.X, p.Y, p.Z);
                Uv[i] = new Vector2(u, 1 - v);
                if (c == cols || r == rows) continue;
                int j = (r * cols + c) * 6, below = i + cols + 1;
                Faces[j] = i; Faces[j + 1] = i + 1; Faces[j + 2] = below;
                Faces[j + 3] = below; Faces[j + 4] = i + 1; Faces[j + 5] = below + 1;
            }
            Mesh = new Mesh { name = "Curio relief: " + art.Id };
            Mesh.vertices = Points;
            Mesh.uv = Uv;
            Mesh.triangles = Faces;
            Mesh.RecalculateBounds();
            Mesh.UploadMeshData(true);
        }

        public bool Hits(Matrix4x4 clip, NativeCurioPainting art, Vector2 mouse)
        {
            var ndc = new Vector3(mouse.x / 960 - 1, 1 - mouse.y / 360, -1);
            var inverse = clip.inverse;
            var start = inverse.MultiplyPoint(ndc);
            ndc.z = .5f;
            var direction = (inverse.MultiplyPoint(ndc) - start).normalized;
            if (!Mesh.bounds.IntersectRay(new Ray(start, direction))) return false;
            for (int i = 0; i < Faces.Length; i += 3)
            {
                int a = Faces[i], b = Faces[i + 1], c = Faces[i + 2];
                var ab = Points[b] - Points[a];
                var ac = Points[c] - Points[a];
                var normal = Vector3.Cross(direction, ac);
                float determinant = Vector3.Dot(ab, normal);
                if (Mathf.Abs(determinant) < .000001f) continue;
                var toRay = start - Points[a];
                float u = Vector3.Dot(toRay, normal) / determinant;
                if (u < 0 || u > 1) continue;
                var q = Vector3.Cross(toRay, ab);
                float v = Vector3.Dot(direction, q) / determinant;
                if (v < 0 || u + v > 1 || Vector3.Dot(ac, q) / determinant < 0) continue;
                var uv = Uv[a] + u * (Uv[b] - Uv[a]) + v * (Uv[c] - Uv[a]);
                return art.Hit(uv.x, 1 - uv.y);
            }
            return false;
        }
    }

    private readonly struct DrawnCurio
    {
        public readonly string Id;
        public readonly bool Used;
        public readonly NativeCurioPainting Art;
        public readonly CurioMesh Shape;
        public readonly Matrix4x4 Clip;
        public DrawnCurio(string id, bool used, NativeCurioPainting art, CurioMesh shape, Matrix4x4 clip)
        { Id = id; Used = used; Art = art; Shape = shape; Clip = clip; }
    }

    private readonly Dictionary<(NativeCurioPainting Art, float Width, float Anchor), CurioMesh> _meshes = new();
    private Dictionary<int, DrawnCurio> _shown = new(), _next = new();
    private Material _material;
    private MaterialPropertyBlock _tint;
    private int _hoveredTile, _hoveredFrame = -100;

    /// <summary>The pointer is on the thing of this square, painted or a real object.</summary>
    internal void Hover(int tile) => (_hoveredTile, _hoveredFrame) = (tile, Time.frameCount);

    internal bool IsHovered(int tile) => tile == _hoveredTile && Time.frameCount - _hoveredFrame <= 1;

    /// <summary>The picture with the curios asked for last is finished: the pointer may be tried on them.</summary>
    internal void Finished() => (_shown, _next) = (_next, _shown);

    /// <param name="apart">The place on show has none of the map's things.</param>
    internal void Draw(ExpeditionViewStage stage, ExpeditionState exp, ExpeditionViewPack.Scene scene, Matrix4x4 regionToParty, bool apart, Shader shader)
    {
        _next.Clear();
        if (apart) return;
        var camera = stage.PartyCamera;
        var crawl = Driver.Instance.Crawl;
        var corridor = exp.InRoom ? null : crawl.CurrentCorridor;
        void Submit(string id, bool used, int tile)
        {
            if (stage.Shows(tile)) return;
            if (id != null && !(id == "faded_memory") && NativeCurioArt.TryGet(id, used, out var texture, out var art))
            {
                (NativeCurioPainting, float, float) key = (art, scene.Width, scene.AnchorX);
                if (!_meshes.TryGetValue(key, out var shape))
                    _meshes.Add(key, shape = new CurioMesh(scene, art));
                if (_material == null)
                {
                    _material = new Material(shader) { name = "Expedition curio paint" };
                    _material.SetFloat("_Surface", 1f);
                    _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _material.SetFloat("_Cull", 0f);
                    _material.SetFloat("_SrcBlend", 5f);
                    _material.SetFloat("_DstBlend", 10f);
                    _material.SetFloat("_SrcBlendAlpha", 1f);
                    _material.SetFloat("_DstBlendAlpha", 10f);
                    _material.SetFloat("_ZWrite", 0f);
                    _material.renderQueue = 3000;
                    _tint = new MaterialPropertyBlock();
                }
                bool reverse = corridor != null && exp.HeadingRoomId != corridor.RoomB;
                float tileX = scene.ViewX(tile, corridor?.Tiles.Count ?? 0, reverse, 0f);
                var world = regionToParty * Matrix4x4.Translate(Vector3.right * tileX);
                _tint.SetTexture("_BaseMap", texture);
                float px = scene.AnchorX + (tileX + shape.Mesh.bounds.center.x - stage.ViewX) * 1920f / scene.Width;
                var light = stage.LightAt(px);
                var paint = new Color(Mathf.Clamp(light.R, 0.85f, 1.4f), Mathf.Clamp(light.G, 0.85f, 1.4f),
                    Mathf.Clamp(light.B, 0.85f, 1.4f), 1f).gamma;
                paint.a = 1f - stage.Void;   // the dark swallows it too
                _tint.SetColor("_BaseColor", !used && IsHovered(tile)
                    ? (paint * new Color(1.15f, 1.11f, 1.03f, 1f)) : paint);
                Graphics.DrawMesh(shape.Mesh, world, _material, ExpeditionViewStage.Layer, camera, 0, _tint,
                    ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
                _next[tile] = new DrawnCurio(id, used, art, shape,
                    camera.projectionMatrix * camera.worldToCameraMatrix * world);
            }
        }
        if (exp.InRoom)
        {
            var room = crawl.CurrentRoom;
            if (room != null) Submit(room.CurioId, room.CurioTaken, -1);
        }
        else if (corridor != null)
        {
            for (int i = Mathf.Max(0, exp.TileIndex - 3); i <= Mathf.Min(corridor.Tiles.Count - 1, exp.TileIndex + 3); i++)
            {
                var tile = corridor.Tiles[i];
                if (tile.Content == HallContent.Curio && tile.InPlainSight())
                    Submit(tile.ContentId, tile.Resolved, i);
            }
        }
    }

    /// <summary>Whether the last picture shows this curio, and whether the pointer is on it.</summary>
    internal bool At(int tile, string id, bool used, bool interactive, Vector2 mouse, out bool hit, out Rect area)
    {
        hit = false;
        area = default;
        if (!_shown.TryGetValue(tile, out var prop) || prop.Id != id || prop.Used != used) return false;
        if (!interactive || used) return true;
        area = AreaOf(prop.Shape.Mesh.bounds, prop.Clip);
        hit = area.Contains(mouse) && prop.Shape.Hits(prop.Clip, prop.Art, mouse);
        if (hit) Hover(tile);
        return true;
    }

    /// <summary>The square of the page a thing fills, for a camera that sees it through <paramref name="clip"/>.</summary>
    internal static Rect AreaOf(Bounds bounds, Matrix4x4 clip)
    {
        Vector2 low = new(float.PositiveInfinity, float.PositiveInfinity), high = -low;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
            var point = clip.MultiplyPoint(corner);
            var pixel = new Vector2((1 + point.x) * 960, (1 - point.y) * 360);
            low = Vector2.Min(low, pixel); high = Vector2.Max(high, pixel);
        }
        return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
    }

    internal void Clear()
    {
        foreach (var shape in _meshes.Values) Object.Destroy(shape.Mesh);
        _meshes.Clear();
        _shown.Clear();
        _next.Clear();
        _hoveredFrame = -100;
        if (_material != null) Object.Destroy(_material);
        _material = null;
        _tint = null;
    }
}
