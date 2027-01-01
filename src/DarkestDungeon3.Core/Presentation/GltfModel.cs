using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// A static or skinned glTF 2.0 model (.gltf with external .bin and PNG images), read into plain arrays in Unity's
/// coordinates: glTF is right-handed and Unity left-handed, so X is mirrored (positions, normals, rotations,
/// bind matrices), triangles are rewound, and V is flipped (glTF's texture origin is the top left).
/// Used for exported fight characters and Hamlet buildings; the files stay private.
/// </summary>
public sealed class GltfModel
{
    public const long MaxBytes = 256L * 1024 * 1024;

    public sealed class Node
    {
        public string Name;
        public int Parent = -1;
        public float[] Translation = { 0, 0, 0 }, Rotation = { 0, 0, 0, 1 }, Scale = { 1, 1, 1 };
    }

    public sealed class Primitive
    {
        public string Mesh;
        public int Material = -1, Node = -1;
        public float[] Positions, Normals, Uv, Weights;
        // Optional private Hamlet bake: ambient visibility per triangle, not painted colour.
        public float[] ContactShade;
        public int[] Joints, Triangles;
        public int VertexCount => Positions.Length / 3;

        /// <summary>
        /// Without its cut-out triangles: those whose texture is transparent (alpha below the cutoff) at every point
        /// sampled (corners, edge middles, centre), for shaders that can't clip. <paramref name="alpha"/> reads the
        /// base texture's alpha at a UV.
        /// </summary>
        public Primitive CutOut(Func<float, float, float> alpha, float cutoff)
        {
            if (Uv == null) return this;
            var kept = new List<int>(Triangles.Length);
            var shade = ContactShade == null ? null : new List<float>();
            for (int i = 0; i + 2 < Triangles.Length; i += 3)
            {
                int a = Triangles[i], b = Triangles[i + 1], c = Triangles[i + 2];
                float au = Uv[a * 2], av = Uv[a * 2 + 1], bu = Uv[b * 2], bv = Uv[b * 2 + 1], cu = Uv[c * 2], cv = Uv[c * 2 + 1];
                bool seen = alpha(au, av) >= cutoff || alpha(bu, bv) >= cutoff || alpha(cu, cv) >= cutoff
                    || alpha((au + bu) / 2, (av + bv) / 2) >= cutoff || alpha((bu + cu) / 2, (bv + cv) / 2) >= cutoff
                    || alpha((au + cu) / 2, (av + cv) / 2) >= cutoff || alpha((au + bu + cu) / 3, (av + bv + cv) / 3) >= cutoff;
                if (seen) { kept.Add(a); kept.Add(b); kept.Add(c); shade?.Add(ContactShade[i / 3]); }
            }
            return With(Positions, Normals, Uv, Joints, Weights, kept.ToArray(), shade?.ToArray());
        }

        /// <summary>Seen from both sides, for shaders that cull back faces: each vertex again with its normal turned
        /// around, each triangle again the other way round on those.</summary>
        public Primitive WithBackFaces()
        {
            int n = VertexCount;
            float[] Twice(float[] a) => a == null ? null : a.Concat(a).ToArray();
            int[] TwiceInts(int[] a) => a == null ? null : a.Concat(a).ToArray();
            var normals = Normals == null ? null : Normals.Concat(Normals.Select(x => -x)).ToArray();
            var triangles = new int[Triangles.Length * 2];
            Array.Copy(Triangles, triangles, Triangles.Length);
            for (int i = 0; i + 2 < Triangles.Length; i += 3)
            {
                triangles[Triangles.Length + i] = Triangles[i] + n;
                triangles[Triangles.Length + i + 1] = Triangles[i + 2] + n;
                triangles[Triangles.Length + i + 2] = Triangles[i + 1] + n;
            }
            return With(Twice(Positions), normals, Twice(Uv), TwiceInts(Joints), Twice(Weights), triangles, Twice(ContactShade));
        }

        /// <summary>Several pieces on the same bones as one, and which of its triangles are of which material: a figure's bones and bounds
        /// are reckoned anew in every picture for each piece it has.</summary>
        /// <returns>The shares in the order in which their materials first come, as ranges in the whole's <see cref="Triangles"/>.</returns>
        public static (Primitive Whole, (int Material, int From, int Count)[] Shares) Join(IReadOnlyList<Primitive> pieces)
        {
            int all = pieces.Sum(p => p.VertexCount), at = 0;
            var whole = new Primitive
            {
                Positions = new float[all * 3], Normals = pieces.All(p => p.Normals != null) ? new float[all * 3] : null,
                Uv = new float[all * 2], Joints = new int[all * 4], Weights = new float[all * 4], Triangles = new int[pieces.Sum(p => p.Triangles.Length)],
            };
            var first = new int[pieces.Count];
            for (int i = 0; i < pieces.Count; at += pieces[i++].VertexCount)
            {
                var p = pieces[i];
                first[i] = at;
                p.Positions.CopyTo(whole.Positions, at * 3);
                if (whole.Normals != null) p.Normals.CopyTo(whole.Normals, at * 3);
                p.Uv?.CopyTo(whole.Uv, at * 2);
                if (p.Joints == null || p.Weights == null) for (int v = at; v < at + p.VertexCount; v++) whole.Weights[v * 4] = 1f;
                else { p.Joints.CopyTo(whole.Joints, at * 4); p.Weights.CopyTo(whole.Weights, at * 4); }
            }
            var shares = new List<(int, int, int)>();
            int to = 0;
            foreach (var share in Enumerable.Range(0, pieces.Count).GroupBy(i => pieces[i].Material))
            {
                int from = to;
                foreach (int i in share) foreach (int corner in pieces[i].Triangles) whole.Triangles[to++] = first[i] + corner;
                shares.Add((share.Key, from, to - from));
            }
            return (whole, shares.ToArray());
        }

        private Primitive With(float[] positions, float[] normals, float[] uv, int[] joints, float[] weights, int[] triangles, float[] contactShade) => new()
        {
            Mesh = Mesh, Material = Material, Node = Node,
            Positions = positions, Normals = normals, Uv = uv, Joints = joints, Weights = weights, Triangles = triangles, ContactShade = contactShade,
        };
    }

    /// <summary>One animated property of a node: keyframe times and values (3 per key, 4 for rotations).</summary>
    public sealed class Channel
    {
        public int Node;
        public char Path;                   // 't' translation, 'r' rotation (x, y, z, w), 's' scale
        public bool Step;
        public float[] Times, Values;
        public int Width => Path == 'r' ? 4 : 3;
    }

    /// <summary>A glTF animation: its channels and length in seconds.</summary>
    public sealed class Clip
    {
        public string Name;
        public float Duration;
        public List<Channel> Channels { get; } = new();
    }

    public sealed class MaterialInfo
    {
        public string Name, BaseColor, Emissive, Normal;
        public bool Mask, DoubleSided;
        public float Cutoff = 0.5f;
        public float[] BaseColorFactor = { 1, 1, 1, 1 }, EmissiveFactor = { 0, 0, 0 };
        public bool Blend;
    }

    public string Directory { get; private set; }
    public List<Node> Nodes { get; } = new();
    public List<Primitive> Primitives { get; } = new();
    public List<MaterialInfo> Materials { get; } = new();
    public List<Clip> Animations { get; } = new();
    /// <summary>The skin's joints (node indices) and their inverse bind matrices (16 floats, column-major).</summary>
    public int[] Joints { get; set; } = new int[0];
    public float[][] InverseBind { get; set; } = new float[0][];

    public int TriangleCount => Primitives.Sum(p => p.Triangles.Length / 3);

    public static GltfModel Load(string path)
    {
        long num = PackFiles.Length(path);
        if (num < 0 || num > MaxBytes)
            throw new FileNotFoundException("Missing or oversized glTF", path);
        var gltf = JObject.Parse(PackFiles.ReadAllText(path));
        string dir = Path.GetDirectoryName(Path.GetFullPath(path));
        var model = new GltfModel { Directory = dir };

        var buffers = new List<byte[]>();
        foreach (var b in (JArray)gltf["buffers"] ?? new JArray())
        {
            string uri = (string)b["uri"];
            if (uri == null || uri.StartsWith("data:", StringComparison.Ordinal)) throw new FormatException("Only external .bin buffers are read");
            buffers.Add(PackFiles.ReadAllBytes(Inside(dir, uri)));
        }
        var views = ((JArray)gltf["bufferViews"] ?? new JArray()).Cast<JObject>().ToList();
        var accessors = ((JArray)gltf["accessors"] ?? new JArray()).Cast<JObject>().ToList();

        float[] Floats(int accessor) => ReadFloats(accessors[accessor], views, buffers);
        int[] Ints(int accessor) => ReadInts(accessors[accessor], views, buffers);

        var nodes = ((JArray)gltf["nodes"] ?? new JArray()).Cast<JObject>().ToList();
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            var node = new Node { Name = (string)n["name"] ?? "node" + i };
            if (n["translation"] is JArray t) node.Translation = new[] { -(float)t[0], (float)t[1], (float)t[2] };
            if (n["rotation"] is JArray r) node.Rotation = new[] { (float)r[0], -(float)r[1], -(float)r[2], (float)r[3] };
            if (n["scale"] is JArray s) node.Scale = new[] { (float)s[0], (float)s[1], (float)s[2] };
            if (n["matrix"] != null) throw new FormatException("Node matrices are not read; export TRS");
            model.Nodes.Add(node);
        }
        for (int i = 0; i < nodes.Count; i++)
            foreach (var child in (JArray)nodes[i]["children"] ?? new JArray())
                model.Nodes[(int)child].Parent = i;

        if (gltf["skins"] is JArray skins && skins.Count > 0)
        {
            var skin = (JObject)skins[0];
            model.Joints = ((JArray)skin["joints"]).Select(j => (int)j).ToArray();
            var ibm = skin["inverseBindMatrices"] != null ? Floats((int)skin["inverseBindMatrices"]) : null;
            model.InverseBind = new float[model.Joints.Length][];
            for (int j = 0; j < model.Joints.Length; j++)
            {
                var m = ibm != null ? ibm.Skip(j * 16).Take(16).ToArray() : Identity();
                model.InverseBind[j] = Mirror(m);
            }
        }

        var times = new Dictionary<int, float[]>();   // clips share one time accessor across their channels
        foreach (var a in ((JArray)gltf["animations"] ?? new JArray()).Cast<JObject>())
        {
            var samplers = ((JArray)a["samplers"] ?? new JArray()).Cast<JObject>().ToList();
            var clip = new Clip { Name = (string)a["name"] ?? "animation" + model.Animations.Count };
            foreach (var ch in ((JArray)a["channels"] ?? new JArray()).Cast<JObject>())
            {
                var target = (JObject)ch["target"];
                char kind = (string)target?["path"] switch { "translation" => 't', "rotation" => 'r', "scale" => 's', _ => '\0' };
                if (target?["node"] == null || kind == '\0') continue;
                var sampler = samplers[(int)ch["sampler"]];
                string interpolation = (string)sampler["interpolation"] ?? "LINEAR";
                if (interpolation != "LINEAR" && interpolation != "STEP") throw new FormatException("Only LINEAR and STEP animation samplers are read");
                int input = (int)sampler["input"];
                if (!times.TryGetValue(input, out var keys)) times[input] = keys = Floats(input);
                var values = Floats((int)sampler["output"]);
                if (kind == 't') MirrorX(values, 3);
                else if (kind == 'r')
                    for (int i = 0; i < values.Length; i += 4) { values[i + 1] = -values[i + 1]; values[i + 2] = -values[i + 2]; }
                clip.Channels.Add(new Channel { Node = (int)target["node"], Path = kind, Step = interpolation == "STEP", Times = keys, Values = values });
                if (keys.Length > 0) clip.Duration = Math.Max(clip.Duration, keys[keys.Length - 1]);
            }
            model.Animations.Add(clip);
        }

        var images = ((JArray)gltf["images"] ?? new JArray()).Select(i => (string)i["uri"]).ToList();
        var textures = ((JArray)gltf["textures"] ?? new JArray()).Select(t => t["source"] != null ? (int)t["source"] : -1).ToList();
        string Image(JToken texture)
        {
            if (texture?["index"] == null) return null;
            int t = (int)texture["index"];
            int source = t >= 0 && t < textures.Count ? textures[t] : -1;
            return source >= 0 && source < images.Count && images[source] != null ? Inside(dir, images[source]) : null;
        }
        foreach (var m2 in (((JArray)gltf["materials"]) ?? new JArray()).Cast<JObject>())
        {
            model.Materials.Add(new MaterialInfo { Name = (string)m2["name"], BaseColor = Image(m2["pbrMetallicRoughness"]?["baseColorTexture"]), Emissive = Image(m2["emissiveTexture"]), Normal = Image(m2["normalTexture"]), Mask = (string)m2["alphaMode"] == "MASK", Cutoff = m2["alphaCutoff"] != null ? ((float)m2["alphaCutoff"]) : 0.5f, DoubleSided = m2["doubleSided"] != null && (bool)m2["doubleSided"], BaseColorFactor = m2["pbrMetallicRoughness"]?["baseColorFactor"] is JArray colour ? colour.Select(v => (float)v).ToArray() : new[] { 1f, 1f, 1f, 1f }, EmissiveFactor = m2["emissiveFactor"] is JArray emission ? emission.Select(v => 
            {
                float num2 = (float)v;
                var jToken = m2["extensions"]?["KHR_materials_emissive_strength"]?["emissiveStrength"];
                return num2 * (jToken != null ? ((float)jToken) : 1f);
            }).ToArray() : new float[3], Blend = (string)m2["alphaMode"] == "BLEND" });
        }

        var meshNodes = new Dictionary<int, int>();
        for (int i = 0; i < nodes.Count; i++)
            if (nodes[i]["mesh"] != null) meshNodes[(int)nodes[i]["mesh"]] = i;
        var meshes = ((JArray)gltf["meshes"] ?? new JArray()).Cast<JObject>().ToList();
        for (int mi = 0; mi < meshes.Count; mi++)
            foreach (var p in ((JArray)meshes[mi]["primitives"]).Cast<JObject>())
            {
                if (p["mode"] != null && (int)p["mode"] != 4) continue;   // triangles only
                var a = (JObject)p["attributes"];
                if (a["POSITION"] == null || p["indices"] == null) continue;
                var prim = new Primitive
                {
                    Mesh = (string)meshes[mi]["name"] ?? "mesh" + mi,
                    Material = p["material"] != null ? (int)p["material"] : -1,
                    Node = meshNodes.TryGetValue(mi, out int node) ? node : -1,
                    Positions = MirrorX(Floats((int)a["POSITION"]), 3),
                    Normals = a["NORMAL"] != null ? MirrorX(Floats((int)a["NORMAL"]), 3) : null,
                    Uv = a["TEXCOORD_0"] != null ? FlipV(Floats((int)a["TEXCOORD_0"])) : null,
                    Joints = a["JOINTS_0"] != null ? Ints((int)a["JOINTS_0"]) : null,
                    Weights = a["WEIGHTS_0"] != null ? Floats((int)a["WEIGHTS_0"]) : null,
                    Triangles = Rewind(Ints((int)p["indices"])),
                };
                if (p["extras"]?["hamlet_contact_shade"] is JToken contact)
                {
                    int index = (int)contact;
                    if ((string)accessors[index]["type"] != "SCALAR") throw new FormatException("Hamlet contact shade must be scalar");
                    prim.ContactShade = Floats(index);
                    if (prim.ContactShade.Length != prim.Triangles.Length / 3
                        || prim.ContactShade.Any(v => float.IsNaN(v) || float.IsInfinity(v) || v < 0 || v > 1))
                        throw new FormatException("Invalid Hamlet contact shade");
                }
                model.Primitives.Add(prim);
            }
        return model;
    }

    /// <summary>A file the model refers to, kept inside its own folder.</summary>
    private static string Inside(string dir, string uri)
    {
        string full = Path.GetFullPath(Path.Combine(dir, Uri.UnescapeDataString(uri)));
        if (!full.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new FormatException("glTF file outside its folder: " + uri);
        return full;
    }

    private static readonly int[] ComponentSizes = { 1, 1, 2, 2, 0, 4, 4 };   // 5120..5126

    private static int Components(string type) => type switch
    {
        "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16,
        _ => throw new FormatException("Unsupported accessor type " + type),
    };

    private static (byte[] Data, int Offset, int Stride, int Count, int Width, int ComponentType) Layout(JObject accessor, List<JObject> views, List<byte[]> buffers)
    {
        if (accessor["sparse"] != null) throw new FormatException("Sparse accessors are not read");
        var view = views[(int)accessor["bufferView"]];
        int type = (int)accessor["componentType"];
        int size = type >= 5120 && type <= 5126 ? ComponentSizes[type - 5120] : 0;
        if (size == 0) throw new FormatException("Unsupported component type " + type);
        int width = Components((string)accessor["type"]);
        int offset = (view["byteOffset"] != null ? (int)view["byteOffset"] : 0) + (accessor["byteOffset"] != null ? (int)accessor["byteOffset"] : 0);
        int stride = view["byteStride"] != null ? (int)view["byteStride"] : size * width;
        int count = (int)accessor["count"];
        var data = buffers[(int)view["buffer"]];
        if (count < 0 || offset < 0 || (count > 0 && offset + (long)(count - 1) * stride + size * width > data.Length))
            throw new FormatException("Accessor outside its buffer");
        return (data, offset, stride, count, width, type);
    }

    private static float[] ReadFloats(JObject accessor, List<JObject> views, List<byte[]> buffers)
    {
        var (data, offset, stride, count, width, type) = Layout(accessor, views, buffers);
        bool normalized = accessor["normalized"] != null && (bool)accessor["normalized"];
        var result = new float[count * width];
        for (int i = 0; i < count; i++)
            for (int c = 0; c < width; c++)
            {
                int at = offset + i * stride;
                result[i * width + c] = type switch
                {
                    5126 => BitConverter.ToSingle(data, at + c * 4),
                    5123 => BitConverter.ToUInt16(data, at + c * 2) / (normalized ? 65535f : 1f),
                    5121 => data[at + c] / (normalized ? 255f : 1f),
                    _ => throw new FormatException("Unsupported float component type " + type),
                };
            }
        return result;
    }

    private static int[] ReadInts(JObject accessor, List<JObject> views, List<byte[]> buffers)
    {
        var (data, offset, stride, count, width, type) = Layout(accessor, views, buffers);
        var result = new int[count * width];
        for (int i = 0; i < count; i++)
            for (int c = 0; c < width; c++)
            {
                int at = offset + i * stride;
                result[i * width + c] = type switch
                {
                    5125 => (int)BitConverter.ToUInt32(data, at + c * 4),
                    5123 => BitConverter.ToUInt16(data, at + c * 2),
                    5121 => data[at + c],
                    _ => throw new FormatException("Unsupported index component type " + type),
                };
            }
        return result;
    }

    private static float[] MirrorX(float[] values, int width)
    {
        for (int i = 0; i < values.Length; i += width) values[i] = -values[i];
        return values;
    }

    private static float[] FlipV(float[] uv)
    {
        for (int i = 1; i < uv.Length; i += 2) uv[i] = 1f - uv[i];
        return uv;
    }

    private static int[] Rewind(int[] triangles)
    {
        for (int i = 0; i + 2 < triangles.Length; i += 3) (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
        return triangles;
    }

    private static float[] Identity() => new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };

    /// <summary>F·M·F with F = diag(-1, 1, 1, 1): a column-major matrix in mirrored-X space.</summary>
    public static float[] Mirror(float[] columnMajor)
    {
        var m = (float[])columnMajor.Clone();
        for (int c = 0; c < 4; c++)
            for (int r = 0; r < 4; r++)
                if ((r == 0) != (c == 0)) m[c * 4 + r] = -m[c * 4 + r];
        return m;
    }

    /// <summary>
    /// A channel's value at a time (clamped to its keys) into <paramref name="result"/>: linear between keys, rotations
    /// along the shorter way and renormalised.
    /// </summary>
    public static void Sample(Channel c, float time, float[] result)
    {
        int w = c.Width, n = c.Times.Length;
        if (n == 0) return;
        int k = Array.BinarySearch(c.Times, time);
        if (k < 0) k = ~k - 1;                                 // the last key at or before the time
        if (k < 0 || n == 1) { Array.Copy(c.Values, 0, result, 0, w); return; }
        if (k >= n - 1) { Array.Copy(c.Values, (n - 1) * w, result, 0, w); return; }
        float span = c.Times[k + 1] - c.Times[k];
        float f = c.Step || span <= 0 ? 0 : (time - c.Times[k]) / span;
        int a = k * w, b = (k + 1) * w;
        float sign = 1;
        if (c.Path == 'r')
        {
            float dot = 0;
            for (int i = 0; i < 4; i++) dot += c.Values[a + i] * c.Values[b + i];
            if (dot < 0) sign = -1;
        }
        for (int i = 0; i < w; i++) result[i] = c.Values[a + i] + (sign * c.Values[b + i] - c.Values[a + i]) * f;
        if (c.Path == 'r')
        {
            float len = (float)Math.Sqrt(result[0] * result[0] + result[1] * result[1] + result[2] * result[2] + result[3] * result[3]);
            if (len > 1e-8f) for (int i = 0; i < 4; i++) result[i] /= len;
        }
    }

    /// <summary>The visible height of the given primitives (model space, rest pose), and their lowest point.</summary>
    public (float Height, float Bottom) Extent(Func<Primitive, bool> include = null)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in Primitives.Where(p => include == null || include(p)))
            for (int i = 1; i < p.Positions.Length; i += 3) { lo = Math.Min(lo, p.Positions[i]); hi = Math.Max(hi, p.Positions[i]); }
        return hi >= lo ? (hi - lo, lo) : (0, 0);
    }
}
