using BepInEx.Configuration; // woven
using DarkestDungeon3.Ui; // woven
using System.Collections.Concurrent; // woven
using System.Diagnostics; // woven
using System.IO; // woven
using System.Linq; // woven
using System.Reflection; // woven
using System.Security.Cryptography; // woven
using System.Threading.Tasks; // woven
using System; // woven
using UnityEngine.AddressableAssets; // woven
using UnityEngine.ResourceManagement.AsyncOperations; // woven
using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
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

    private readonly Dictionary<(NativeCurioPainting Art, float Width, float Anchor), CurioMesh> _curioMeshes = new();
    private Dictionary<int, DrawnCurio> _drawnCurios = new(), _nextCurios = new();
    private Material _curioMaterial;
    private MaterialPropertyBlock _curioPaint;
    private int _hoveredTile, _hoveredFrame = -100;

    private void DrawSceneCurios(ExpeditionState exp, ExpeditionViewPack.Scene scene, Matrix4x4 regionToParty)
    {
        _nextCurios.Clear();
        if (_atCamp) return;
        var crawl = Driver.Instance.Crawl;
        var corridor = exp.InRoom ? null : crawl.CurrentCorridor;
        void Submit(string id, bool used, int tile)
        {
            if (id != null && !(id == "faded_memory") && NativeCurioArt.TryGet(id, used, out var texture, out var art))
            {
                (NativeCurioPainting, float, float) key = (art, scene.Width, scene.AnchorX);
                if (!_curioMeshes.TryGetValue(key, out var shape))
                    _curioMeshes.Add(key, shape = new CurioMesh(scene, art));
                if (_curioMaterial == null)
                {
                    _curioMaterial = new Material(_paintShader) { name = "Expedition curio paint" };
                    _curioMaterial.SetFloat("_Surface", 1f);
                    _curioMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _curioMaterial.SetFloat("_Cull", 0f);
                    _curioMaterial.SetFloat("_SrcBlend", 5f);
                    _curioMaterial.SetFloat("_DstBlend", 10f);
                    _curioMaterial.SetFloat("_SrcBlendAlpha", 1f);
                    _curioMaterial.SetFloat("_DstBlendAlpha", 10f);
                    _curioMaterial.SetFloat("_ZWrite", 0f);
                    _curioMaterial.renderQueue = 3000;
                    _curioPaint = new MaterialPropertyBlock();
                }
                bool reverse = corridor != null && exp.HeadingRoomId != corridor.RoomB;
                float tileX = scene.ViewX(tile, corridor?.Tiles.Count ?? 0, reverse, 0f);
                var world = regionToParty * Matrix4x4.Translate(Vector3.right * tileX);
                _curioPaint.SetTexture("_BaseMap", texture);
                float px = scene.AnchorX + (tileX + shape.Mesh.bounds.center.x - _viewX) * 1920f / scene.Width;
                var light = LightAt(px);
                var paint = new Color(Mathf.Clamp(light.R, 0.85f, 1.4f), Mathf.Clamp(light.G, 0.85f, 1.4f),
                    Mathf.Clamp(light.B, 0.85f, 1.4f), 1f).gamma;
                _curioPaint.SetColor("_BaseColor", !used && tile == _hoveredTile && Time.frameCount - _hoveredFrame <= 1
                    ? (paint * new Color(1.15f, 1.11f, 1.03f, 1f)) : paint);
                Graphics.DrawMesh(shape.Mesh, world, _curioMaterial, Layer, PartyCamera, 0, _curioPaint,
                    ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
                _nextCurios[tile] = new DrawnCurio(id, used, art, shape,
                    PartyCamera.projectionMatrix * PartyCamera.worldToCameraMatrix * world);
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
                if (tile.Content == HallContent.Curio && (i == exp.TileIndex || tile.Visited || tile.Scouted))
                    Submit(tile.ContentId, tile.Resolved, i);
            }
        }
    }

    internal bool CurioAt(int tile, string id, bool used, bool interactive, Vector2 mouse, out bool hit, out Rect area)
    {
        hit = false;
        area = default;
        if (!_drawnCurios.TryGetValue(tile, out var prop) || prop.Id != id || prop.Used != used) return false;
        if (!interactive || used) return true;
        area = ProjectedArea(prop);
        hit = area.Contains(mouse) && prop.Shape.Hits(prop.Clip, prop.Art, mouse);
        if (hit) { _hoveredTile = tile; _hoveredFrame = Time.frameCount; }
        return true;
    }

    private static Rect ProjectedArea(DrawnCurio prop)
    {
        var bounds = prop.Shape.Mesh.bounds;
        Vector2 low = new(float.PositiveInfinity, float.PositiveInfinity), high = -low;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
            var point = prop.Clip.MultiplyPoint(corner);
            var pixel = new Vector2((1 + point.x) * 960, (1 - point.y) * 360);
            low = Vector2.Min(low, pixel); high = Vector2.Max(high, pixel);
        }
        return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
    }

    /// <summary>QA: the last frame whose input hit this tile's relief, or -1.</summary>
    internal int LastHitFrame(int tile) => _hoveredTile == tile ? _hoveredFrame : -1;

    /// <summary>QA: a painted point near the middle of the drawn relief and a transparent point inside its projected
    /// bounds, both in GUI space, using the same ray and alpha mask as player input.</summary>
    internal bool ProbeCurio(int tile, string id, bool used, out Vector2 opaque, out Vector2 padding)
    {
        opaque = padding = default;
        if (!_drawnCurios.TryGetValue(tile, out var prop) || prop.Id != id || prop.Used != used) return false;
        var area = ProjectedArea(prop);
        var hits = new List<Vector2>();
        bool gap = false;
        for (int y = 1; y < 40; y++)
        for (int x = 1; x < 40; x++)
        {
            var point = new Vector2(Mathf.Lerp(area.xMin, area.xMax, x / 40f), Mathf.Lerp(area.yMin, area.yMax, y / 40f));
            if (prop.Shape.Hits(prop.Clip, prop.Art, point)) hits.Add(point);
            else if (!gap) { padding = point; gap = true; }
        }
        if (hits.Count == 0 || !gap) return false;
        var mean = Vector2.zero;
        foreach (var point in hits) mean += point;
        mean /= hits.Count;
        opaque = hits[0];
        foreach (var point in hits)
            if ((point - mean).sqrMagnitude < (opaque - mean).sqrMagnitude) opaque = point;
        return true;
    }

    private void ClearCurios()
    {
        foreach (var shape in _curioMeshes.Values) Destroy(shape.Mesh);
        _curioMeshes.Clear(); _drawnCurios.Clear(); _nextCurios.Clear();
        _hoveredFrame = -100;
        if (_curioMaterial != null) Destroy(_curioMaterial);
        _curioMaterial = null; _curioPaint = null;
    }
}
