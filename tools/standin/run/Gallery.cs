using System; using System.Collections.Generic; using System.IO; using System.Linq; using DarkestDungeon3.Dd2; using Sim; using UnityEngine;
namespace Run
{
    /// <summary>DD2's own creatures side by side before the heroes' camera, facing left as the enemies of a fight do:
    /// gallery=name,seconds,id[@turn][,id…] (the art prefab of each id, wherever a faction's bundle holds it).</summary>
    public static class Gallery
    {
        static Dictionary<string, (string Bundle, string Path)> all;
        static (string Bundle, string Path)? Find(string id)
        {
            if (all == null)
            {
                all = new(StringComparer.OrdinalIgnoreCase);
                foreach (var file in Directory.GetFiles(Store.Root + "/", "*faction_*.bundle", SearchOption.AllDirectories))
                {
                    string bundle = Path.GetRelativePath(Store.Root + "/", file);
                    foreach (var n in Store.Names(bundle)) if (n.EndsWith("_art_prefab.prefab", StringComparison.OrdinalIgnoreCase)) all[Path.GetFileName(n).Replace("_art_prefab.prefab", "")] = (bundle, n);
                }
            }
            return all.TryGetValue(id, out var x) ? x : null;
        }
        public static void Take(string[] a)
        {
            var ids = a.Skip(2).ToArray(); const float Each = 2.45f; int w = 1920, h = 640; float half = Each * ids.Length / 2 * h / w; var ground = new Vector3(4000, 0, 0); var made = new List<GameObject>();
            for (int i = 0; i < ids.Length; i++)
            {
                var part = ids[i].Split('@'); if (Find(part[0]) is not { } at) { Console.WriteLine("no such creature: " + part[0]); continue; }
                if (Store.Load(at.Bundle, at.Path, typeof(GameObject)) is not GameObject prefab) { Console.WriteLine("no prefab: " + at.Path); continue; }
                var stand = new GameObject("creature " + part[0]); stand.transform.position = ground + new Vector3(((ids.Length - 1) / 2f - i) * Each, 0, 0); stand.transform.rotation = Quaternion.Euler(0, part.Length > 1 ? float.Parse(part[1]) : 90, 0);
                var art = UnityEngine.Object.Instantiate(prefab, stand.transform, false); foreach (var t in art.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 10; art.SetActive(true); made.Add(stand);
            }
            var eye = new GameObject("gallery camera"); var cam = HeroStage.Instance.CreateExpeditionCamera(eye); var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32); cam.targetTexture = target; cam.orthographic = true; cam.orthographicSize = half; cam.aspect = (float)w / h;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.16f, .17f, .2f, 1); eye.transform.position = ground + new Vector3(0, half - .25f, -12); cam.enabled = true; cam.depth = 90;
            Stage.Step((int)(float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) * 30)); Stage.Film(2); var s = Reg.Need<STex>(target); var b = Gpu.Read(s); var rgb = new byte[w * h * 3];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) rgb[(y * w + x) * 3 + c] = b[((h - 1 - y) * w + w - 1 - x) * 4 + c];   // DD2 mirrors the enemies' side
            using (var f = File.Create(Path.Combine(Stage.Out, a[0] + ".png"))) new StbImageWriteSharp.ImageWriter().WritePng(rgb, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlue, f);
            foreach (var m in made)
            {
                var r = m.GetComponentsInChildren<Renderer>().Where(x => x.enabled && x is SkinnedMeshRenderer or MeshRenderer).ToArray(); float top = r.Length == 0 ? 0 : r.Max(x => x.bounds.max.y);
                Console.WriteLine($"  {m.name}: {r.Length} parts, {top:0.00} high");
            }
            foreach (var m in made) UnityEngine.Object.Destroy(m); UnityEngine.Object.Destroy(eye);
        }
    }
}
