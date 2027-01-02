using System; using System.Globalization; using System.IO; using System.Linq; using DarkestDungeon3.Dd2; using Sim; using UnityEngine;
namespace Run
{
    /// <summary>One hero of the party photographed alone, on a ground one can see through:
    /// portrait=name,class,x,y,size[,turn[,pixels[,bone+bone…]]] (x, y from the head bone in units of the world; size = half the
    /// height; the bones named last are drawn together to a point, to leave out an arm or a sword).</summary>
    public static class Portrait
    {
        /// <summary>standing=name,class[,turn[,tilt[,pixels for a unit]]]: a hero of the party from head to foot and nobody else, on a ground one can see
        /// through, his feet an eighth of a unit above the lower edge (<c>tools/artkit/standing.py</c> makes the hero page's picture of it).</summary>
        public static void Standing(string[] a)
        {
            float N(int i, float or) => a.Length > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : or; const float Wide = 5, High = 5, Below = .125f;
            var all = UnityEngine.Object.FindObjectsOfType<Assets.Code.Actor.ActorBhv>().Where(HeroStage.Owns).ToList(); var hero = all.FirstOrDefault(x => Dd2Api.Actor(x.GetActorGuid())?.ActorDataId == a[1]);
            if (hero == null) { Console.WriteLine("no such hero on the stage: " + a[1]); return; }
            var others = all.Where(x => x != hero).SelectMany(x => x.GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToArray(); foreach (var r in others) r.enabled = false;
            var go = new GameObject("portrait camera"); var cam = HeroStage.Instance.CreateExpeditionCamera(go); float unit = N(4, 500); int w = (int)(Wide * unit), h = (int)(High * unit);
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32); cam.targetTexture = target; cam.orthographic = true; cam.orthographicSize = High / 2; cam.aspect = Wide / High; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            var look = Quaternion.Euler(N(3, 0), N(2, 0), 0); var feet = hero.transform.position; go.transform.rotation = look; go.transform.position = feet + look * new Vector3(0, High / 2 - Below, -9); cam.enabled = true; cam.depth = 90;
            Stage.Film(2); var b = Gpu.Read(Reg.Need<STex>(target)); var flipped = new byte[b.Length]; for (int y = 0; y < h; y++) Buffer.BlockCopy(b, y * w * 4, flipped, (h - 1 - y) * w * 4, w * 4);
            using (var f = File.Create(Path.Combine(Stage.Out, a[0] + ".png"))) new StbImageWriteSharp.ImageWriter().WritePng(flipped, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, f);
            foreach (var r in others) r.enabled = true; UnityEngine.Object.Destroy(go); Console.WriteLine($"standing {a[0]}: {w} x {h}, {(b.Where((_, i) => i % 4 == 3).Count(v => v > 8) * 100.0 / w / h):0} % covered");
        }
        public static void Take(string[] a)
        {
            float N(int i, float or) => a.Length > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : or;
            var actor = UnityEngine.Object.FindObjectsOfType<Assets.Code.Actor.ActorBhv>()
                .FirstOrDefault(x => HeroStage.Owns(x) && (a[1] == "vilhelm" ? SoulsHeroClasses.IsVilhelm(x) : Dd2Api.Actor(x.GetActorGuid())?.ActorDataId == a[1]));
            if (actor == null) { Console.WriteLine("no such hero on the stage: " + a[1]); return; }
            var bones = actor.GetComponentsInChildren<Transform>();
            var model = actor.GetComponentInChildren<ExportedHeroModel>(); if (model == null) model = UnityEngine.Object.FindObjectsOfType<ExportedHeroModel>().FirstOrDefault(m => m.Actor == actor);
            var head = model != null ? model._head[^1] : bones.First(t => t.name.EndsWith("Head_TopSHJnt", StringComparison.Ordinal));
            var go = new GameObject("portrait camera"); var cam = HeroStage.Instance.CreateExpeditionCamera(go);
            int side = (int)N(6, 1024); var target = new RenderTexture(side, side, 24, RenderTextureFormat.ARGB32); cam.targetTexture = target; cam.orthographic = true; cam.orthographicSize = N(4, .5f); cam.aspect = 1;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            var look = Quaternion.Euler(0, N(5, 0), 0); var at = head.position + look * new Vector3(N(2, 0), N(3, 0), 0);
            go.transform.rotation = look; go.transform.position = at - look * Vector3.forward * 6; cam.enabled = true; cam.depth = 90;
            var gone = go.AddComponent<Gone>(); if (a.Length > 7) gone.Bones = bones.Where(t => a[7].Split('+').Contains(t.name)).ToArray();
            Stage.Film(2); var s = Reg.Need<STex>(target); var b = Gpu.Read(s); var flipped = new byte[b.Length]; for (int y = 0; y < side; y++) Buffer.BlockCopy(b, y * side * 4, flipped, (side - 1 - y) * side * 4, side * 4);
            var path = Path.Combine(Stage.Out, a[0] + ".png"); using (var f = File.Create(path)) new StbImageWriteSharp.ImageWriter().WritePng(flipped, side, side, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, f);
            Console.WriteLine($"portrait {a[0]}: head at {head.position}, {(b.Where((_, i) => i % 4 == 3).Count(v => v > 8) * 100.0 / side / side):0} % covered"); UnityEngine.Object.Destroy(go);
        }
    }
    [DefaultExecutionOrder(32700)] public class Gone : MonoBehaviour
    {
        public Transform[] Bones = Array.Empty<Transform>();
        void LateUpdate() { foreach (var b in Bones) b.localScale = Vector3.one * .0001f; }
        void OnDestroy() { foreach (var b in Bones) if (b != null) b.localScale = Vector3.one; }
    }
}
