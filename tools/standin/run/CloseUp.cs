using System; using System.Collections.Generic; using System.Linq; using Assets.Code.Actor; using Assets.Code.Actor.Events; using Assets.Code.Combat; using UnityEngine;
namespace Run
{
    /// <summary>
    /// DD2's close-up of a skill, by the measures of its own fight scene: whoever strikes and whoever is struck stand seven units nearer from one
    /// picture to the next, a narrow lens goes by them for a second, then they go home within .3 s while the camera fades back into the row's.
    /// A camera of their own (layer 24) draws them over everything else, as in DD2; whoever dies is taken off the field after that second.
    /// closeups=on|off: blow=, foedo= and foedies= are filmed like that from now on. zoom=basic|crit|death|dodge|aoe|buff,who,whom[+whom]: one by hand.
    /// </summary>
    public static class CloseUp
    {
        /// <summary>Where the lens stands at first and a second later (from Base), its tilt, turn and roll then, how wide it sees, how long it stays and how much of that it fades; how far it steps back for a middling one, a large one, and a large one that strikes.</summary>
        sealed class Way { public Vector3 From, To, Turn, Turned; public float View, Stays, Fades, Base = -6; public Vector3 Middling, Large, Strikes; }
        static readonly Dictionary<string, Way> Ways = new()
        {
            ["basic"] = new() { From = new(0, .6f, -7.7f), To = new(0, .65f, -7.17f), Turn = new(-3.3f, 0, 4.83f), Turned = new(-3.3f, 0, 4.83f), View = 18, Stays = 1.383f, Fades = .367f, Middling = new(0, 0, -.4f), Large = new(0, -.2f, -1.15f), Strikes = new(0, -.2f, -2) },
            ["crit"] = new() { From = new(-.696f, .78f, -4.883f), To = new(-.346f, .78f, -4.673f), Turn = new(-3.92f, 10, -1.85f), Turned = new(-3.92f, 10, -1.85f), View = 30, Stays = 1.267f, Fades = .2f, Middling = new(-.2f, -.05f, 0), Large = new(-.24f, -.1f, -.33f), Strikes = new(-.4f, 0, -.6f) },
            ["death"] = new() { From = new(0, .77f, -6.93f), To = new(0, .45f, -7.5f), Turn = new(-.46f, 0, -2), Turned = new(-2.79f, 0, -2), View = 18, Stays = 1.333f, Fades = .283f, Large = new(0, 0, -.75f), Strikes = new(0, 0, -1.5f) },
            ["dodge"] = new() { From = new(.074f, .762f, -7.529f), To = new(.591f, .927f, -6.646f), Turn = new(-1.64f, -.81f, -2), Turned = new(-1.64f, -6.53f, -2), View = 18, Stays = 1.367f, Fades = .333f, Large = new(0, 0, -1) },
            ["aoe"] = new() { From = new(.76f, .55f, -8.39f), To = new(.93f, .55f, -8.39f), Turn = new(-2.12f, -1.44f, .27f), Turned = new(-2.12f, -1.44f, .27f), View = 18, Stays = 1.267f, Fades = .233f, Middling = new(-.4f, 0, -.5f), Large = new(-.1f, 0, -.4f), Strikes = new(-.5f, 0, -.75f) },
            ["buff"] = new() { From = new(-.75f, .78f, -11.548f), To = new(-.86f, .78f, -11.548f), Turn = new(-3.02f, 0, 0), Turned = new(-3.02f, 0, 0), View = 18, Stays = 1.383f, Fades = .3f, Base = -1.32f, Middling = new(-.2f, -.1f, -.5f), Large = new(-.2f, -.1f, -1.25f), Strikes = new(-.2f, 0, -1.25f) },
        };
        /// <summary>The bodies DD2 itself calls large for its camera.</summary>
        static readonly string[] LargeOnes =
        {
            "beastmen_meat_hook", "coastal_boss_leviathan_hand", "courtier_archduke", "coven_matres_sequelae", "cultist_cardinal", "cultist_evangelist", "cultist_exemplar", "cultist_exemplar_corpse",
            "cultist_deacon", "fanatic_pit_fighter", "fanatic_flayer", "fanatic_flayer_ignited", "fanatic_librarian", "lost_battalion_bishop", "lost_battalion_knight", "lost_battalion_knight_b",
            "lost_battalion_boss_dreaming_general", "plague_eater_harvest_table", "cave_swine_brute", "cave_swine_brute_b", "shared_pillager_artillery",
        };
        // How much of the way from the row to the close-up is left, from the first second on, every thirtieth of a second.
        static readonly float[] Home = { 1, .938f, .798f, .645f, .489f, .339f, .205f, .098f, .026f, 0 };
        public static bool On; static Way way; static float began = -1, side; static Vector3 back; static ActorBhv dying; static Camera lens, film; static readonly List<(ActorBhv Who, Vector3 Row, Vector3 Near)> taken = new();
        static float Age => Time.unscaledTime - began;
        /// <summary>DD2's own camera for them, off until somebody is there; it goes where the fight's camera is when the picture is drawn.</summary>
        public static void Set(GameObject scene, Camera eye)
        {
            film = eye; var it = new GameObject("FG Camera"); it.transform.SetParent(scene.transform, false); lens = it.AddComponent<Camera>(); lens.enabled = false; lens.clearFlags = CameraClearFlags.Depth; lens.cullingMask = 1 << 24; lens.depth = eye.depth + 1; lens.allowHDR = true;
            it.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderType = UnityEngine.Rendering.Universal.CameraRenderType.Overlay;
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= Copy; UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += Copy;
        }
        static void Copy(UnityEngine.Rendering.ScriptableRenderContext _, List<Camera> all) { if (lens == null || film == null || !lens.enabled) return; lens.transform.SetPositionAndRotation(film.transform.position, film.transform.rotation); lens.fieldOfView = film.fieldOfView; lens.nearClipPlane = film.nearClipPlane; lens.farClipPlane = film.farClipPlane; }
        static void Show(ActorBhv a, int layer) { foreach (var part in a.GetComponentsInChildren<Renderer>(true)) part.gameObject.layer = layer; }
        /// <summary>He dies in this close-up.</summary>
        public static void Dies(ActorBhv a) => dying = a;
        public static void Take(string kind, ActorBhv by, params ActorBhv[] on)
        {
            Leave(); dying = null; way = Ways[kind]; began = Time.unscaledTime; side = Battle.Foe(by) ? -1 : 1;
            bool Big(ActorBhv a) => LargeOnes.Contains(Battle.BodyOf(a)); back = Big(by) ? way.Strikes : on.Any(Big) ? way.Large : way.Middling;
            foreach (bool foes in new[] { false, true })
            {
                float edge = 0, gap = foes ? -.3f : -.2f;
                foreach (var a in on.Append(by).Distinct().Where(a => Battle.Foe(a) == foes).OrderBy(a => Mathf.Abs(a.transform.position.x)))
                {
                    int size = Battle.SizeOf(a); float wide = (size + gap * (size - 1)) * (size > 1 ? .75f : 1); taken.Add((a, a.transform.position, new Vector3((foes ? 1 : -1) * (edge + wide / 2), 0, -7))); edge += wide + gap;
                    var it = a.GetComponent<CombatActorBhv>(); it.m_ZoomInType = CombatActorBhv.ZoomInType.Skill; Show(a, 24); if (lens != null) lens.enabled = true; EventActorZoomIn.Trigger(it, true, CombatActorBhv.ZoomInType.Skill);
                }
            }
            Stand();
        }
        static void Stand()
        {
            float at = (Age - 1) * 30, near = at <= 0 ? 1 : at >= Home.Length - 1 ? 0 : Mathf.Lerp(Home[(int)at], Home[(int)at + 1], at - (int)at);
            foreach (var (who, row, place) in taken) if (who != null) who.transform.position = Vector3.Lerp(row, place, near);
        }
        static void Leave()
        {
            if (began < 0) return; began = -1; way = null;
            foreach (var (who, row, _) in taken) if (who != null) Back(who, row);
            taken.Clear(); if (lens != null) lens.enabled = false;
        }
        static void Back(ActorBhv who, Vector3 row) { who.transform.position = row; Show(who, 10); var it = who.GetComponent<CombatActorBhv>(); it.m_ZoomInType = CombatActorBhv.ZoomInType.None; EventActorZoomIn.Trigger(it, false, CombatActorBhv.ZoomInType.Skill); }
        /// <summary>Every frame before the camera: the fighters' places.</summary>
        public static void Tick()
        {
            if (began < 0) return; if (Age >= way.Stays) { Leave(); return; } Stand();
            if (dying == null || Age < 1.0167f) return;
            int i = taken.FindIndex(x => x.Who == dying); if (i >= 0) { Back(dying, taken[i].Row); taken.RemoveAt(i); }      // his own timeline is over: he is gone from the field, or a corpse
            Battle.Gone(dying); dying = null;
        }
        /// <summary>DD2's camera now: the row's, the close-up's, or between them.</summary>
        public static void Film(ref Vector3 eye, ref Quaternion gaze, ref float view)
        {
            if (began < 0) return; float t = Mathf.Clamp01(Age / 1.0167f), much = 1 - Mathf.SmoothStep(0, 1, (Age - way.Stays + way.Fades) / way.Fades); var at = Vector3.Lerp(way.From, way.To, t) + back; var turn = Vector3.Lerp(way.Turn, way.Turned, t);
            eye = Vector3.Lerp(eye, new Vector3(at.x * side, at.y, at.z + way.Base), much); gaze = Quaternion.Slerp(gaze, Quaternion.Euler(turn.x, turn.y * side, turn.z * side), much); view = Mathf.Lerp(view, way.View, much);
        }
        public static void Forget() { taken.Clear(); began = -1; way = null; dying = null; lens = null; }
    }
}
