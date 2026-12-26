using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Security.Cryptography; using System.Text; using System.Text.RegularExpressions; using Newtonsoft.Json.Linq; using Silk.NET.OpenGL; using UnityEngine; using UnityEngine.Rendering; using Texture = UnityEngine.Texture;
namespace Sim
{
    /// <summary>Runs the game's own shader programs, turned into GLSL by art/native.py, with the constants the engine would give them.</summary>
    public static unsafe class Native
    {
        class Slot { public int id; public string name; public int at, rows, cols, count; public bool matrix, colour, hdr; }
        class Buffer { public int loc, size; public float[] data; public Slot[] slots; }
        class Image { public int id, loc, unit; public string missing; }
        class Pass { public uint prog; public Buffer[] bufs; public Image[] images; public (float v, int id) src, dst, srcA, dstA, op, mask, ztest, zwrite, cull, offF, offU; }
        class Variant { public List<Pass> passes = new(); public Dictionary<int, object> props = new(); }
        static readonly Dictionary<string, Variant> made = new(); static readonly Dictionary<string, HashSet<int>> hdrs = new(); static readonly HashSet<string> failed = new(); public static readonly HashSet<string> Words = new() { "_ADDITIONAL_LIGHTS" }; public static readonly Dictionary<string, Vector4> Fixed = new() { ["_MainLightPosition"] = new(0, 0, 1, 0), ["_MainLightColor"] = Vector4.zero, ["_AdditionalLightsCount"] = Vector4.zero, ["unity_LightData"] = new(0, 0, 1, 0), ["_MainLightShadowParams"] = Vector4.zero, ["_SubtractiveShadowColor"] = Vector4.zero, ["unity_ProbesOcclusion"] = Vector4.one, ["unity_FogParams"] = new(0, 0, 0, 1), ["_GlossyEnvironmentColor"] = Vector4.zero, ["_GlobalNearOutlineWidth"] = Vector4.zero, ["_GlobalFarOutlineWidth"] = Vector4.zero, ["_GlobalMipBias"] = new(0, 1, 0, 0) };
        /// <summary>The scene's ambient light, as the engine's probe holds it.</summary>
        static SphericalHarmonicsL2 Probe => Settings.Probe;
        public static void Ambient(Color linear) { var p = default(SphericalHarmonicsL2); p[0, 0] = linear.r; p[1, 0] = linear.g; p[2, 0] = linear.b; Settings.Probe = p; }
        static string Key(string name, IEnumerable<string> kw) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(name + "|" + string.Join(" ", kw)))).ToLowerInvariant().Substring(0, 16);
        static Variant Get(string name, HashSet<string> words)
        {
            var kw = words.Concat(Words).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray(); var full = name + "|" + string.Join(" ", kw); if (made.TryGetValue(full, out var v)) return v; made[full] = null; var file = "/home/user/sim/art/glsl/" + Key(name, kw) + ".json";
            if (!File.Exists(file)) { var i = new ProcessStartInfo("/home/user/sim/venv/bin/python") { RedirectStandardOutput = true, RedirectStandardError = true }; foreach (var a in new[] { "-I", "/home/user/sim/art/native.py", name }.Concat(kw)) i.ArgumentList.Add(a); using var p = Process.Start(i); var said = p.StandardOutput.ReadToEnd(); var err = p.StandardError.ReadToEnd(); p.WaitForExit(); if (!File.Exists(file)) { Log.Error("shader " + name + ": " + said.Trim() + " " + err.Trim().Split('\n').Last()); return null; } }
            var j = JObject.Parse(File.ReadAllText(file)); v = new Variant(); var colours = new HashSet<int>(); var hdr = new HashSet<int>(); var missing = new Dictionary<int, string>();
            foreach (var x in j["props"]) { int id = Ids.Of((string)x["name"]); int t = (int)x["type"]; var q = x["value"].Select(z => (float)z).ToArray(); if (t == 0) { colours.Add(id); if (((int)x["flags"] & 16) != 0) hdr.Add(id); v.props[id] = new Color(q[0], q[1], q[2], q[3]); } else if (t == 1) v.props[id] = new Vector4(q[0], q[1], q[2], q[3]); else if (t == 4) missing[id] = (string)x["tex"]; else v.props[id] = q[0]; }
            foreach (var p in j["passes"]) { try { v.passes.Add(Build(name, p, colours, hdr, missing)); } catch (Exception e) { Log.Error("shader " + name + " pass " + p["name"] + ": " + e.Message); } } return made[full] = v;
        }
        static Pass Build(string name, JToken p, HashSet<int> colours, HashSet<int> hdr, Dictionary<int, string> missing)
        {
            var g = Gpu.gl; uint Compile(ShaderType t, string s) { uint o = g.CreateShader(t); g.ShaderSource(o, s); g.CompileShader(o); if (g.GetShader(o, ShaderParameterName.CompileStatus) == 0) throw new Exception(t + ": " + g.GetShaderInfoLog(o)); return o; }
            var vs = (string)p["vertex"]["src"]; var map = new Dictionary<int, int>(); foreach (var i in p["vertex"]["inputs"]) { int n = (int)i[1]; map[(int)i[2]] = (string)i[0] switch { "POSITION" => 0, "NORMAL" => 1, "TEXCOORD" => n == 0 ? 2 : 4 + n, "COLOR" => 3, "TANGENT" => 4, _ => 15 }; }
            if (p["vertex"]["inputs"].All(i => (string)i[0] == "SV_VERTEXID")) vs = vs.TrimEnd().TrimEnd('}') + "    gl_Position.y = -gl_Position.y;\n}\n"; vs = Regex.Replace(vs, @"layout\(location = (\d+)\) in (\w+) ", m => $"layout(location = {(map.TryGetValue(int.Parse(m.Groups[1].Value), out int l) ? l : 15)}) in {m.Groups[2].Value} "); var r = new Pass { prog = g.CreateProgram() }; g.AttachShader(r.prog, Compile(ShaderType.VertexShader, vs)); g.AttachShader(r.prog, Compile(ShaderType.FragmentShader, (string)p["fragment"]["src"])); g.LinkProgram(r.prog); if (g.GetProgram(r.prog, ProgramPropertyARB.LinkStatus) == 0) throw new Exception("link: " + g.GetProgramInfoLog(r.prog)); g.UseProgram(r.prog);
            var bufs = new List<Buffer>(); var images = new List<Image>(); int unit = 0; foreach (var (st, c) in new[] { (p["vertex"], "V"), (p["fragment"], "F") })
            {
                foreach (var s in ((JObject)st["sizes"]).Properties()) { int slot = int.Parse(s.Name), size = (int)s.Value; var b = new Buffer { loc = g.GetUniformLocation(r.prog, c + slot), size = size, data = new float[size * 4] }; if (b.loc < 0) continue; b.slots = st["buffers"].Where(x => (int)x["slot"] == slot).SelectMany(x => x["params"]).Select(q => { var n = (string)q["name"]; int id = Ids.Of(n); return new Slot { id = id, name = n, at = (int)q["offset"] / 4, rows = (int)q["rows"], cols = (int)q["cols"], count = Math.Max(1, (int)q["array"]), matrix = (int)q["matrix"] != 0, colour = colours.Contains(id), hdr = hdr.Contains(id) }; }).Where(q => q.at < size * 4).ToArray(); bufs.Add(b); }
                var seen = new HashSet<int>(); foreach (var t in st["textures"]) { int slot = (int)t[1]; if (!seen.Add(slot)) continue; var src = (string)st["src"]; foreach (Match m in Regex.Matches(src, $@"uniform (\w+) (SPIRV_Cross_Combinedt{slot}s\d+);")) { int loc = g.GetUniformLocation(r.prog, m.Groups[2].Value); if (loc < 0) continue; int id = Ids.Of((string)t[0]); g.Uniform1(loc, unit); images.Add(new Image { id = id, loc = loc, unit = unit++, missing = missing.TryGetValue(id, out var d) ? d : m.Groups[1].Value == "sampler2D" ? "black" : "other" }); } }
            }
            r.bufs = bufs.ToArray(); r.images = images.ToArray(); (float, int) V(string k) { var x = p["state"][k]; var n = (string)x[1]; return ((float)x[0], n == "<noninit>" || n == "" ? 0 : Ids.Of(n)); } r.src = V("src"); r.dst = V("dst"); r.srcA = V("srcA"); r.dstA = V("dstA"); r.op = V("op"); r.mask = V("mask"); r.ztest = V("ztest"); r.zwrite = V("zwrite"); r.cull = V("cull"); r.offF = V("offsetFactor"); r.offU = V("offsetUnits"); return r;
        }
        static object Find(Variant v, SMat m, SBlock b, int id) => b != null && b.props.TryGetValue(id, out var o) ? o : m.props.TryGetValue(id, out o) ? o : v.props.TryGetValue(id, out o) ? o : N.UnityEngine_Shader.Global(id);
        static float Num(Variant v, SMat m, SBlock b, (float v, int id) s) => s.id == 0 ? s.v : Find(v, m, b, s.id) switch { float f => f, int i => i, _ => s.v };
        static Matrix4x4 model, back, view, proj, full; static SCam eye; static int stamp;
        /// <summary>Draws one surface with the game's own program. False: this shader isn't one of the game's.</summary>
        public static bool Paint(SMat m, SBlock b, Matrix4x4 pose, Matrix4x4 vp, SCam cam, SMesh mesh, int sub)
        {
            if (m.sh.kind is not ("native" or "hero")) return false; if (failed.Contains(m.sh.name)) return true; var v = Get(m.sh.name, m.words); if (v == null || v.passes.Count == 0) { failed.Add(m.sh.name); Missing.Hit("native shader " + m.sh.name); return true; } var g = Gpu.gl; model = pose; back = pose.inverse; full = vp; eye = cam; if (cam != null) { view = cam.View; proj = vp * view.inverse; }
            foreach (var p in v.passes)
            {
                g.UseProgram(p.prog); Gpu.Forget(); foreach (var q in p.bufs) { Fill(q, v, m, b); fixed (float* d = q.data) g.Uniform4(q.loc, (uint)q.size, d); }
                foreach (var i in p.images) { var t = Find(v, m, b, i.id) as Texture; Gpu.Tex(i.unit, t, false, i.missing switch { "black" => Gpu.Black, "gray" or "grey" => Gpu.Grey, "bump" => Gpu.Bump, _ => 0 }); }
                var s = (BlendMode)(int)Num(v, m, b, p.src); var e = (BlendMode)(int)Num(v, m, b, p.dst); Gpu.Blend(s, e, (BlendMode)(int)Num(v, m, b, p.srcA), (BlendMode)(int)Num(v, m, b, p.dstA)); int mask = (int)Num(v, m, b, p.mask); g.ColorMask((mask & 8) != 0, (mask & 4) != 0, (mask & 2) != 0, (mask & 1) != 0); g.DepthMask(Num(v, m, b, p.zwrite) > .5f); int zt = (int)Num(v, m, b, p.ztest); g.DepthFunc(zt switch { 1 => DepthFunction.Never, 2 => DepthFunction.Greater, 3 => DepthFunction.Equal, 4 => DepthFunction.Gequal, 5 => DepthFunction.Less, 6 => DepthFunction.Notequal, 7 => DepthFunction.Lequal, _ => DepthFunction.Always }); Shaders.CullBy((int)Num(v, m, b, p.cull), pose); float of = Num(v, m, b, p.offF), ou = Num(v, m, b, p.offU); if (of != 0 || ou != 0) { g.Enable(EnableCap.PolygonOffsetFill); g.PolygonOffset(-of, -ou); } mesh.Draw(sub); if (of != 0 || ou != 0) g.Disable(EnableCap.PolygonOffsetFill);
            }
            g.ColorMask(true, true, true, true); g.DepthFunc(DepthFunction.Gequal); g.ActiveTexture(TextureUnit.Texture0); return true;
        }
        static uint bare;
        /// <summary>Covers the bound picture with a program that makes its own corners.</summary>
        public static void Screen(SMat m)
        {
            var v = Get(m.sh.name, m.words); if (v == null || v.passes.Count == 0) { Missing.Hit("native shader " + m.sh.name); return; } var g = Gpu.gl; model = back = view = proj = full = Matrix4x4.identity; eye = null; var p = v.passes[0]; g.UseProgram(p.prog); Gpu.Forget();
            foreach (var q in p.bufs) { Fill(q, v, m, null); fixed (float* d = q.data) g.Uniform4(q.loc, (uint)q.size, d); } foreach (var i in p.images) Gpu.Tex(i.unit, Find(v, m, null, i.id) as Texture);
            Gpu.Blend(BlendMode.One, BlendMode.Zero, BlendMode.One, BlendMode.Zero); g.ColorMask(true, true, true, true); g.DepthMask(false); g.Disable(EnableCap.DepthTest); g.Disable(EnableCap.CullFace); if (bare == 0) bare = g.GenVertexArray(); g.BindVertexArray(bare); g.DrawArrays(Silk.NET.OpenGL.PrimitiveType.Triangles, 0, 3); g.ActiveTexture(TextureUnit.Texture0); Gpu.Check("screen " + m.sh.name);
        }
        static void Fill(Buffer q, Variant v, SMat m, SBlock b)
        {
            foreach (var s in q.slots)
            {
                if (s.matrix) { var x = Matrix(s.name, s.id, v, m, b); for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) { int at = s.at + c * 4 + r; if (at < q.data.Length) q.data[at] = x[r, c]; } continue; }
                Vector4 w; switch (Find(v, m, b, s.id)) { case float f: w = new Vector4(f, f, f, f); break; case int i: w = new Vector4(i, i, i, i); break; case Color c: w = s.hdr || !s.colour && !(b != null && b.props.ContainsKey(s.id)) ? c : Shaders.Linear(c); break; case Vector4 x: w = x; break; default: w = s.name.EndsWith("_TexelSize") && Find(v, m, b, Ids.Of(s.name.Substring(0, s.name.Length - 10))) is Texture t ? new Vector4(1f / t.width, 1f / t.height, t.width, t.height) : Known(s.name, m); break; } for (int c = 0; c < s.cols && s.at + c < q.data.Length; c++) q.data[s.at + c] = w[c];
            }
        }
        static Matrix4x4 Matrix(string n, int id, Variant v, SMat m, SBlock b) => n switch { "unity_ObjectToWorld" => model, "unity_WorldToObject" => back, "unity_MatrixVP" => full, "unity_MatrixV" => view, "unity_MatrixInvV" => view.inverse, "glstate_matrix_projection" or "unity_CameraProjection" => proj, "unity_MatrixInvVP" => full.inverse, "unity_CameraInvProjection" or "unity_MatrixInvP" => proj.inverse, "unity_CameraToWorld" => view.inverse, "unity_WorldToCamera" => view, _ => Find(v, m, b, id) is Matrix4x4 x ? x : Matrix4x4.identity };
        static Vector4 Known(string n, SMat m)
        {
            float t = (float)Clock.Scaled; if (n.EndsWith("_ST") ) { return Shaders.St(m, Ids.Of(n.Substring(0, n.Length - 3))); } if (n.EndsWith("_TexelSize")) { return Vector4.one; } switch (n)
            {
                case "_WorldSpaceCameraPos": { Vector3 p = view.inverse.GetColumn(3); return new Vector4(p.x, p.y, p.z, 1); } case "unity_OrthoParams": return eye == null ? Vector4.zero : new Vector4(eye.size * eye.Aspect, eye.size, 0, eye.ortho ? 1 : 0); case "_ProjectionParams": return eye == null ? Vector4.one : new Vector4(1, eye.near, eye.far, 1 / eye.far); case "_ScreenParams": case "_ScaledScreenParams": { var r = eye?.Pixels ?? new Rect(0, 0, 1920, 1080); return new Vector4(r.width, r.height, 1 + 1 / r.width, 1 + 1 / r.height); } case "_ZBufferParams": { if (eye == null) return Vector4.one; float x = eye.far / eye.near - 1; return new Vector4(x, 1, x / eye.far, 1 / eye.far); }
                case "_Time": return new Vector4(t / 20, t, t * 2, t * 3); case "_SinTime": return new Vector4(Mathf.Sin(t / 8), Mathf.Sin(t / 4), Mathf.Sin(t / 2), Mathf.Sin(t)); case "_CosTime": return new Vector4(Mathf.Cos(t / 8), Mathf.Cos(t / 4), Mathf.Cos(t / 2), Mathf.Cos(t)); case "_TimeParameters": return new Vector4(t, Mathf.Sin(t), Mathf.Cos(t), 0); case "unity_WorldTransformParams": return new Vector4(0, 0, 0, model.determinant < 0 ? -1 : 1);
                case "unity_SHAr": case "unity_SHAg": case "unity_SHAb": { int c = "rgb".IndexOf(n[^1]); return new Vector4(Probe[c, 3], Probe[c, 1], Probe[c, 2], Probe[c, 0] - Probe[c, 6]); } case "unity_SHBr": case "unity_SHBg": case "unity_SHBb": { int c = "rgb".IndexOf(n[^1]); return new Vector4(Probe[c, 4], Probe[c, 5], Probe[c, 6] * 3, Probe[c, 7]); } case "unity_SHC": return new Vector4(Probe[0, 8], Probe[1, 8], Probe[2, 8], 1);
            }
            if (Fixed.TryGetValue(n, out var f)) return f; if (failed.Add("const " + n)) Log.Note("a constant without a value: " + n + " of " + m.sh.name); return Vector4.zero;
        }
    }
}
