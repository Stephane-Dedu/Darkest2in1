using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>Builds the scenes of DD2's own rooms and roads of what <see cref="KitReader"/> has read, and the flat painting that stands in where a region has no scene.</summary>
internal static class KitBuilder
{
    /// <param name="owned">Everything Unity has to give back with the scene.</param>
    /// <param name="water">Where the paints of moving water go (a place's own, not a gate's: those have no parent).</param>
    /// <param name="surfaces">The pictures its other parts have on the graphics card already.</param>
    /// <param name="lamps">What lights the vault the road runs through.</param>
    internal static GameObject Build(SceneBytes content, string region, PaintShaders paints, List<UnityEngine.Object> owned, Transform parent, List<Material> water,
        Dictionary<byte[], Texture2D> surfaces = null, List<Vector3> lamps = null)
    {
        surfaces ??= new Dictionary<byte[], Texture2D>();
        int hdCount = 0;
        Texture2D Surface(string path)
        {
            var bytes = content.Textures[path];
            if (surfaces.TryGetValue(bytes, out var existing)) return existing;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = Path.GetFileName(path) };
            owned.Add(texture);
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            bool enhanced = false;
            if (content.Hd.TryGetValue(bytes, out var hd))
            {
                try { enhanced = texture.LoadImage(hd, true); }
                catch (Exception e) { Plugin.Log.LogWarning($"[expedition3d] HD {texture.name}: {e.Message}"); }
            }
            if (enhanced)
            {
                texture.mipMapBias = -.55f;
                hdCount++;
            }
            else if (!texture.LoadImage(bytes, true)) throw new InvalidDataException($"Could not decode {texture.name}");
            surfaces.Add(bytes, texture);
            return texture;
        }
        // DD2's packaged particle shader draws opaque quads for masked foliage.
        // Its sprite shader samples the atlas alpha on both sides of these crossed cards.
        var cardShader = Shader.Find("Sprites/Default");
        var referenced = new HashSet<int>(content.Model.Primitives.Select(p => p.Material));
        var materials = content.Model.Materials.Select((info, index) =>
        {
            if (!referenced.Contains(index)) return null;
            bool flows = ExpeditionWater.IsAnimated(region, info);
            bool card = (info.Mask || info.Blend) && cardShader != null && cardShader.isSupported;
            var material = new Material(card ? cardShader : !flows && paints.Coloured != null ? paints.Coloured : paints.Plain) { name = info.Name };
            owned.Add(material);
            if (!card) material.SetFloat("_ZWrite", 1);
            var color = info.BaseColorFactor;
            if (color.Length != 4) throw new InvalidDataException("Invalid 3D material color");
            material.SetColor(card ? "_Color" : "_BaseColor", new Color(color[0], color[1], color[2], color[3]));
            if (content.Native && !flows && info.BaseColor != null)
            {
                // Light the native materials in the unlit expedition renderer.
                // Keep source pixels, UVs and the alpha channel intact.
                float exposure = region == "dd2_city" ? 1.65f : region == "dd2_forest" ? 1.34f : 1.1f;
                material.SetColor(card ? "_Color" : "_BaseColor",
                    new Color(color[0] * exposure, color[1] * exposure, color[2] * exposure, color[3]));
            }
            // The first two haze bands cross the bridge ramp. Keep the
            // cobbles and grass at matching contrast until the far bank.
            if (content.Native && region == "dd2_farm" && card && info.Name == "Mist" && color[3] < .3f)
                material.SetColor("_Color", new Color(color[0], color[1], color[2], color[3] * .38f));
            if (info.BaseColor != null)
            {
                var texture = Surface(info.BaseColor);
                if (info.Name == "Strata") texture.wrapMode = TextureWrapMode.Mirror;
                if (info.Name == "Firmament") texture.wrapMode = TextureWrapMode.Clamp;
                material.SetTexture(card ? "_MainTex" : "_BaseMap", texture);
                if (flows && parent != null)
                {
                    texture.wrapMode = TextureWrapMode.Repeat;
                    water.Add(material);
                }
            }
            if (!card && info.DoubleSided) material.SetFloat("_Cull", (float)CullMode.Off);
            if (!card && (info.Mask || info.Blend))
            {
                material.SetFloat("_Cutoff", Mathf.Clamp01(info.Cutoff));
                material.SetFloat("_AlphaClip", 1);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return material;
        }).ToArray();
        if (hdCount != 0) Plugin.Log.LogInfo($"[expedition3d] {region} HD surfaces loaded {hdCount}/{content.Hd.Count}, detail sheets selected {content.DetailCount}");
        var geometry = new GameObject("DD3 private expedition scene");
        owned.Add(geometry);
        geometry.transform.SetParent(parent, false);
        var nodes = content.Model.Nodes.Select(node => new GameObject(node.Name) { layer = ExpeditionViewStage.Layer }.transform).ToArray();
        for (int index = 0; index < nodes.Length; index++)
            nodes[index].SetParent(geometry.transform, false);
        for (int index = 0; index < nodes.Length; index++)
        {
            var src = content.Model.Nodes[index]; var node = nodes[index];
            if (src.Parent >= 0) node.SetParent(nodes[src.Parent], false);
            node.localPosition = new Vector3(src.Translation[0], src.Translation[1], src.Translation[2]);
            node.localRotation = new Quaternion(src.Rotation[0], src.Rotation[1], src.Rotation[2], src.Rotation[3]);
            node.localScale = new Vector3(src.Scale[0], src.Scale[1], src.Scale[2]);
        }
        foreach (var part in content.Model.Primitives)
        {
            if (part.VertexCount == 0 || part.Node < 0 || part.Node >= nodes.Length ||
                part.Material < 0 || part.Material >= materials.Length || part.Triangles.Length == 0)
                throw new InvalidDataException("3D scene primitive needs geometry, node and material");
            var paint = materials[part.Material];
            bool veil = content.Model.Materials[part.Material].Blend && paint.name is "Mist" or "Halo" or "Shadow";
            if (veil && paint.shader != cardShader) continue;
            var mesh = new Mesh { name = part.Mesh, indexFormat = part.VertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            owned.Add(mesh);
            var points = new Vector3[part.VertexCount];
            var uv = part.Uv == null ? null : new Vector2[part.VertexCount];
            for (int index = 0; index < points.Length; index++)
            {
                points[index] = new Vector3(part.Positions[index * 3], part.Positions[index * 3 + 1], part.Positions[index * 3 + 2]);
                if (uv != null) uv[index] = new Vector2(part.Uv[index * 2], part.Uv[index * 2 + 1]);
            }
            mesh.vertices = points;
            if (uv != null) mesh.uv = uv;
            mesh.triangles = part.Triangles;
            if (veil)
                PaintedBuilder.PaintVeil(mesh, uv);
            else if (lamps?.Count > 0 && (paint.shader == paints.Coloured || paint.shader == cardShader))
                LightVault(mesh, points, lamps);
            else if (paints.Coloured != null && paint.shader == paints.Coloured && paint.name != "Firmament" && paint.name != "Glass")
            {
                PaintRelief(mesh, points, nodes[part.Node], region, floor: paint.name == "Strata");
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            var render = new GameObject(part.Mesh) { layer = ExpeditionViewStage.Layer };
            render.transform.SetParent(nodes[part.Node], false);
            render.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = render.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[part.Material];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        return geometry;
    }

    /// <summary>A light from the region's sky, laid into the mesh's colours.</summary>
    private static void PaintRelief(Mesh mesh, Vector3[] points, Transform node, string region, bool floor)
    {
        mesh.RecalculateNormals();
        var normals = mesh.normals;
        var shades = new Color32[normals.Length];
        var key = new Vector3(-.57f, .74f, -.36f).normalized;
        var sky = region switch
        {
            "dd2_city" => new Color(1f, .52f, .35f),
            "dd2_farm" => new Color(1f, .81f, .46f),
            "dd2_forest" => new Color(.56f, .91f, .98f),
            _ => new Color(.59f, 1f, .88f)
        };
        var lightSpace = Matrix4x4.Rotate(node.rotation);
        for (int i = 0; i < shades.Length; i++)
        {
            var n = lightSpace.MultiplyVector(normals[i]);
            var p = points[i];
            float lit = Vector3.Dot(n, key);
            float tone = lit > .56f ? 1f : lit > .06f ? .87f : .69f;
            float rim = Mathf.Clamp01(n.y * .6f + n.x * .58f + .2f);
            if (floor)
            {
                float patch = .5f + .5f * Mathf.Sin(p.x * 1.57f + Mathf.Sin(.7f * p.z) + 1.7f * Mathf.Sin(.54f * p.x));
                float path = Mathf.Clamp01(1 - Mathf.Abs(p.z - .6f) * .19f);
                tone *= .54f + .26f * path + .20f * patch;
                rim *= 1 - path;
            }
            Color shade = Color.Lerp(Color.white, sky, rim * .57f) * tone;
            shade.a = 1;
            shades[i] = shade;
        }
        mesh.colors32 = shades;
    }

    // Use the physical centres of the bright lamp cores in the flat export.
    // These local positions are shared by all batches in a road prefab.
    internal static List<Vector3> VaultLamps(SceneBytes road)
    {
        var bulbs = new List<Vector3>();
        foreach (var part in road.Model.Primitives)
        {
            var material = road.Model.Materials[part.Material];
            if (material.Name != "Halo" || material.BaseColorFactor[3] < .99f || part.Uv == null) continue;
            for (int i = 0; i < part.VertexCount; i++)
            {
                if (part.Uv[2 * i] < .999f) continue;
                var p = new Vector3(part.Positions[3*i], part.Positions[3*i+1], part.Positions[3*i+2]);
                if (!bulbs.Exists(other => (other - p).sqrMagnitude < .01f)) bulbs.Add(p);
            }
        }
        return bulbs;
    }

    // The packed URP shaders are unlit. Integrate the eight stationary lamps
    // at mesh upload, with smooth range falloff and cool light through the portals.
    // Keep HDR irradiance on vertices and leave atlas pixels and UVs untouched.
    private static void LightVault(Mesh mesh, Vector3[] points, List<Vector3> lamps)
    {
        mesh.RecalculateNormals();
        var normals = mesh.normals;
        var light = new Color[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            var n = normals[i];
            float vault = Mathf.Clamp01((16 - Mathf.Abs(p.z)) / 6) * Mathf.Clamp01((5 - p.y) / 3);
            float direct = 0;
            if (vault > 0)
                foreach (var source in lamps)
                {
                    Vector3 delta = source - p;
                    float d2 = delta.sqrMagnitude;
                    if (d2 >= 100) continue;
                    float facing = Mathf.Abs(Vector3.Dot(n, delta)) / Mathf.Sqrt(d2 + .04f);
                    float fade = 1 - d2 * .01f;
                    direct += fade * fade * (.36f + .64f * facing) * 24 / (d2 + 5);
                }
            var fill = new Color(.86f, .84f, .88f);
            var ambient = new Color(1.05f, 1.21f, 1.5f);
            var warm = new Color(1, .56f, .24f);
            var shade = Color.Lerp(fill, ambient + warm * direct, vault);
            shade.a = 1;
            light[i] = shade;
        }
        mesh.colors = light;
    }

    /// <summary>A flat painting of the place on a floor and a back wall.</summary>
    internal static GameObject Panorama(Texture2D plate, ExpeditionPanorama panorama, Shader plain, List<UnityEngine.Object> owned, Transform parent)
    {
        var material = new Material(plain) { name = plate.name };
        owned.Add(material);
        material.SetTexture("_BaseMap", plate);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Cull", (float)CullMode.Off);
        // Sample rows on both surfaces to retain the neutral painting's perspective UVs.
        var rows = new List<float>();
        for (int y = -96; y < 810; y += 12) rows.Add(y);
        rows.Add(ExpeditionPanorama.WallFoot);
        rows.Sort();
        var points = new Vector3[rows.Count * 2];
        var uv = new Vector2[points.Length];
        var indices = new int[(rows.Count - 1) * 6];
        for (int r = 0; r < rows.Count; r++)
        {
            int i = r * 2;
            for (int edge = 0; edge < 2; edge++)
            {
                var v = panorama.Vertex(edge == 0 ? panorama.Left : panorama.Right, rows[r]);
                points[i + edge] = new Vector3(v.X, v.Y, v.Z);
                uv[i + edge] = new Vector2(v.U, v.V);
            }
            if (r + 1 == rows.Count) break;
            int j = r * 6;
            indices[j] = i; indices[j+1] = i+1; indices[j+2] = i+2;
            indices[j+3] = i+2; indices[j+4] = i+1; indices[j+5] = i+3;
        }
        var mesh = new Mesh { name = "Expedition floor and back wall" };
        owned.Add(mesh);
        mesh.vertices = points; mesh.uv = uv; mesh.triangles = indices;
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        var geometry = new GameObject(mesh.name) { layer = ExpeditionViewStage.Layer };
        geometry.transform.SetParent(parent, false);
        geometry.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = geometry.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return geometry;
    }
}
