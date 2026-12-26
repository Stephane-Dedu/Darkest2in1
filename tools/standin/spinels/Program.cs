using DarkestDungeon3.Core.Dd1;
var s = SpineSkeleton.Load(args[0] + ".skel"); var atlas = SpineAtlas.Parse(File.ReadAllText(args[0] + ".atlas")); float d = s.Animation(args[1]).Duration;
foreach (var k in args[2].Split(',')) Console.WriteLine(k + "  " + string.Join(" | ", s.Pose(atlas, args[1], d * float.Parse(k), loop: false).Where(p => (p.Color & 255) > 0).Select(p => { var (a, b, c, h) = SpineSkeleton.Bounds(new[] { p }); return $"{p.Slot} {p.Color & 255} {a:0}..{c:0}"; })));
