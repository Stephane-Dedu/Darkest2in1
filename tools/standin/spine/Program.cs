using System; using System.IO; using System.Linq; using DarkestDungeon3.Core.Dd1;
var s = SpineSkeleton.Load(args[0]); var atlas = SpineAtlas.Parse(File.ReadAllText(Path.ChangeExtension(args[0], ".atlas")));
var page = Raw(args[1]);
foreach (var ts in args[3].Split(','))
{
    float t = float.Parse(ts, System.Globalization.CultureInfo.InvariantCulture);
    var pieces = s.Pose(atlas, "loading", t);
    var (x0, y0, x1, y1) = SpineSkeleton.Bounds(pieces);
    Console.WriteLine($"t={t}: {pieces.Count} pieces, x {x0:0}..{x1:0} y {y0:0}..{y1:0}");
    if (ts == args[3].Split(',')[0]) foreach (var p in pieces) { var (a, b, c, d) = SpineSkeleton.Bounds(new[] { p }); Console.WriteLine($"   {p.Slot} additive={p.Additive} colour={p.Color:x8} x {a:0}..{c:0} y {b:0}..{d:0}"); }
    var r = SpineRaster.Render(pieces, _ => page, 1f);
    var o = new byte[8 + r.Image.Pixels.Length]; BitConverter.GetBytes(r.Image.Width).CopyTo(o, 0); BitConverter.GetBytes(r.Image.Height).CopyTo(o, 4); r.Image.Pixels.CopyTo(o, 8);
    File.WriteAllBytes($"{args[2]}-{ts}.raw", o); Console.WriteLine($"   pivot {r.PivotX:0} {r.PivotY:0}");
}
RgbaImage Raw(string p) { var b = File.ReadAllBytes(p); var i = new RgbaImage(BitConverter.ToInt32(b, 0), BitConverter.ToInt32(b, 4)); Array.Copy(b, 8, i.Pixels, 0, i.Pixels.Length); return i; }
