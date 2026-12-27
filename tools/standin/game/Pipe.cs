using System; using System.Linq; using System.Runtime.CompilerServices; using UnityEngine; using UnityEngine.Rendering.Universal;
namespace Sim
{
    /// <summary>The names of the game's own renderers, which the mod looks up.</summary>
    public static class Pipe
    {
        public static T Bare<T>(string name) where T : UnityEngine.Object { var o = (T)RuntimeHelpers.GetUninitializedObject(typeof(T)); GC.SuppressFinalize(o); Reg.Attach(o, new S { name = name }); return o; }
        public static void Make() { var a = Bare<UniversalRenderPipelineAsset>("DD2 pipeline"); a.m_RendererDataList = new[] { "Universal_LUT_ForwardRenderer", "Universal_Fog_FowardRenderer", "OutlineForwardRenderer", "Universal_RT_ForwardRenderer", "Universal_Stage_Coach_Sheet_ForwardRenderer", "Universal_RT_MainMenu_ForwardRenderer", "Menu_Only_Renderer", "Universal_RT_SlimeTestRenderer", "Universal_RT_DeferredTestRenderer", "Universal_Featureless_ForwardRenderer", "Universal_Kingdom_Map_ForwardRenderer" }.Select(n => (ScriptableRendererData)Bare<UniversalRendererData>(n)).ToArray(); Settings.Pipeline = a; Immediate.Screen = Native.Screen; Painter.After = Colours; }
        static UnityEngine.Material paint; static Texture2D table; static readonly int[] graded = { 0, 1, 2, 5, 10 };
        /// <summary>The colour pass at the end of DD2's own renderers.</summary>
        static void Colours(SCam c)
        {
            if (!Assets.Code.Rendering.LUT.LutPassEnabled) return; var d = c.go.comps.OfType<UniversalAdditionalCameraData>().FirstOrDefault(); if (d == null || !graded.Contains(d.m_RendererIndex)) return;
            if (table == null) { table = (Texture2D)Store.Load("darkest_assets_basegame.bundle", "Assets/Data/Rendering/LUTs/4K/LUT_MainMenu_4K.png", typeof(Texture2D), null); if (table == null) { Missing.Hit("DD2's colour table"); return; } paint = new Material(Shaders.Get("Hidden/Red Hook/Post Processing/LUT")); UnityEngine.Shader.SetGlobalTexture("_CurrentLUT", table); }
            var t = c.Target; var was = Gpu.GetActive(); var raw = RenderTexture.GetTemporary(t.w, t.h, 0, RenderTextureFormat.ARGB32); Gpu.gl.ClipControl(Silk.NET.OpenGL.ClipControlOrigin.LowerLeft, Silk.NET.OpenGL.ClipControlDepth.NegativeOneToOne); Immediate.Blit((UnityEngine.Texture)t.managed, raw, Vector2.one, Vector2.zero); paint.SetTexture("_BlitTexture", raw); Gpu.Bind(t); Gpu.Srgb(t.srgb); Native.Screen(Reg.Of<SMat>(paint)); RenderTexture.ReleaseTemporary(raw); Gpu.SetActive(was);
        }
    }
}
namespace N
{
    using Sim;
    /// <summary>No pad and no console: DD2's plain texts.</summary>
    public static class Assets_Code_Locale_Localization { public static System.Collections.Generic.IReadOnlyList<string> GetLocalizedStringsForGamepad(Assets.Code.Locale.Localization texts, string key) => null; public static System.Collections.Generic.IReadOnlyList<string> GetLocalizedStringsForPlatform(Assets.Code.Locale.Localization texts, string key) => null; }
    public static class Assets_Code_DLC_DLCManager { static Assets.Code.DLC.DLCManager one; public static System.Collections.Generic.List<string> Labels = new() { "BaseGame" }; public static Assets.Code.DLC.DLCManager get_Instance() => one ??= Pipe.Bare<Assets.Code.DLC.DLCManager>("DLC"); public static System.Collections.Generic.List<string> GetAllOwnedDLCLabels(Assets.Code.DLC.DLCManager m, bool all) => Labels; }
    public static class Assets_Code_Platform_PlatformMgr { static Assets.Code.Platform.PlatformMgr one; public static Assets.Code.Platform.PlatformMgr get_Instance() => one ??= Pipe.Bare<Assets.Code.Platform.EditorPlatformMgr>("platform");  }
    public static class UnityEngine_Rendering_Universal_UniversalAdditionalCameraData { public static void OnDestroy(UniversalAdditionalCameraData c) { } public static void Start(UniversalAdditionalCameraData c) { } public static void SetRenderer(UniversalAdditionalCameraData c, int i) => c.m_RendererIndex = i; }     public static class Assets_Code_Rendering_RenderingManager { public static bool IsHeroShaderPointLightPos(Assets.Code.Rendering.RenderingManager m, UnityEngine.Shader s, string p) => s != null && s.name == "Red Hook/Lit/Hero" && p is "_KeyPointPos" or "_BackPointPos"; }
    public static class UnityEngine_GeometryUtility
    {
        public static void Internal_ExtractPlanes_Injected(UnityEngine.Plane[] to, ref UnityEngine.Matrix4x4 m)
        {
            for (int i = 0; i < 6; i++) { int row = i / 2; float s = (i & 1) == 0 ? 1 : -1; var n = new UnityEngine.Vector3(m[3, 0] + s * m[row, 0], m[3, 1] + s * m[row, 1], m[3, 2] + s * m[row, 2]); float d = m[3, 3] + s * m[row, 3], l = n.magnitude; to[i] = new UnityEngine.Plane { normal = n / l, distance = d / l }; }
        }
        public static bool TestPlanesAABB_Injected(UnityEngine.Plane[] at, ref UnityEngine.Bounds b)
        {
            foreach (var p in at) { var n = p.normal; var e = b.extents; float r = System.Math.Abs(n.x) * e.x + System.Math.Abs(n.y) * e.y + System.Math.Abs(n.z) * e.z; if (UnityEngine.Vector3.Dot(n, b.center) + p.distance + r < 0) return false; } return true;
        }
    }
}
