using System; using System.Collections.Generic; using System.Reflection; using System.Runtime.CompilerServices; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.Controls; using Pointer = UnityEngine.InputSystem.Pointer;
namespace Sim
{
    /// <summary>The keys and the mouse, as the test presses them.</summary>
    public static class Keys
    {
        public static readonly HashSet<string> Down = new(); public static readonly Dictionary<string, int> Since = new(); static readonly Dictionary<string, object> controls = new(); static readonly ConditionalWeakTable<object, string> names = new(); public static readonly Keyboard Board = (Keyboard)RuntimeHelpers.GetUninitializedObject(typeof(Keyboard)); public static readonly Mouse Pointer = (Mouse)RuntimeHelpers.GetUninitializedObject(typeof(Mouse));
        public static T Control<T>(string n) { if (!controls.TryGetValue(n, out var c)) { controls[n] = c = RuntimeHelpers.GetUninitializedObject(typeof(T)); names.Add(c, n); } return (T)c; } public static string Name(object c) => names.TryGetValue(c, out var n) ? n : "";
        public static void Press(string n) { if (Down.Add(n)) Since[n] = Clock.Frame + 1; } public static void Release(string n) => Down.Remove(n); public static bool Held(object c) => Down.Contains(Name(c)); public static bool Fresh(object c) => Held(c) && Since[Name(c)] == Clock.Frame;
    }
}
namespace N
{
    using Sim;
    public static class UnityEngine_InputSystem_Keyboard
    {
        public static Keyboard get_current() => Keys.Board; static KeyControl K(string n) => Keys.Control<KeyControl>(n); static AnyKeyControl A(string n) => Keys.Control<AnyKeyControl>(n);
        public static KeyControl get_aKey(Keyboard k) => K("a"); public static KeyControl get_dKey(Keyboard k) => K("d"); public static KeyControl get_sKey(Keyboard k) => K("s"); public static KeyControl get_wKey(Keyboard k) => K("w"); public static KeyControl get_qKey(Keyboard k) => K("q"); public static KeyControl get_tKey(Keyboard k) => K("t"); public static ButtonControl get_altKey(Keyboard k) => K("alt"); public static ButtonControl get_ctrlKey(Keyboard k) => K("ctrl"); public static ButtonControl get_shiftKey(Keyboard k) => K("shift"); public static KeyControl get_escapeKey(Keyboard k) => K("escape"); public static KeyControl get_leftArrowKey(Keyboard k) => K("left"); public static KeyControl get_rightArrowKey(Keyboard k) => K("right"); public static KeyControl get_upArrowKey(Keyboard k) => K("up"); public static KeyControl get_downArrowKey(Keyboard k) => K("down");
        public static KeyControl get_f1Key(Keyboard k) => K("f1"); public static KeyControl get_f2Key(Keyboard k) => K("f2"); public static KeyControl get_f3Key(Keyboard k) => K("f3"); public static KeyControl get_f4Key(Keyboard k) => K("f4"); public static KeyControl get_f5Key(Keyboard k) => K("f5"); public static KeyControl get_f6Key(Keyboard k) => K("f6"); public static KeyControl get_f7Key(Keyboard k) => K("f7"); public static KeyControl get_f8Key(Keyboard k) => K("f8"); public static KeyControl get_f9Key(Keyboard k) => K("f9"); public static KeyControl get_f10Key(Keyboard k) => K("f10"); public static KeyControl get_f11Key(Keyboard k) => K("f11");
        public static KeyControl get_Item(Keyboard k, Key key) => K(key.ToString().ToLowerInvariant());
    }
    public static class UnityEngine_InputSystem_Mouse { public static Mouse get_current() => Keys.Pointer; public static ButtonControl get_leftButton(Mouse m) => Keys.Control<ButtonControl>("mouse0"); public static ButtonControl get_rightButton(Mouse m) => Keys.Control<ButtonControl>("mouse1"); }
    public static class UnityEngine_InputSystem_Pointer { public static Vector2Control get_position(Pointer p) => Keys.Control<Vector2Control>("pointer"); }
    public static class UnityEngine_InputSystem_Controls_ButtonControl { public static bool get_isPressed(ButtonControl b) => Keys.Held(b); public static bool get_wasPressedThisFrame(ButtonControl b) => Keys.Fresh(b); public static bool get_wasReleasedThisFrame(ButtonControl b) => false; }
    public static class UnityEngine_InputSystem_InputControl_1 { public static T ReadValue<T>(object c) => typeof(T) == typeof(Vector2) ? (T)(object)new Vector2(Gui.Mouse.x, Gpu.Height - Gui.Mouse.y) : default; }
    public static class FMODUnity_RuntimeManager { public static FMOD.System get_CoreSystem() { FMOD.System s = default; s.handle = (IntPtr)1; return s; } public static FMOD.Studio.System get_StudioSystem() => default; }
    public static class HarmonyLib_Harmony { public static HarmonyLib.PatchClassProcessor CreateClassProcessor(HarmonyLib.Harmony h, Type t) => (HarmonyLib.PatchClassProcessor)RuntimeHelpers.GetUninitializedObject(typeof(HarmonyLib.PatchClassProcessor)); }
    /// <summary>Harmony would first detour the runtime's own stack traces; .NET 8 dies of that, and nothing here needs it.</summary>
    public static class HarmonyLib_Internal_RuntimeFixes_StackTraceFixes { public static void Install() { } }
    public static class HarmonyLib_PatchClassProcessor { public static List<MethodInfo> Patch(HarmonyLib.PatchClassProcessor p) => null; }
    public static class UnityEngine_ResourcesAPIInternal { public static UnityEngine.Object[] FindObjectsOfTypeAll(System.Type t) => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(System.Linq.Enumerable.Select(Sim.Reg.Snapshot(), x => x.managed as UnityEngine.Object), o => o is not null && t.IsInstanceOfType(o))); }
}
