using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using DarkestDungeon3.Core.Dd1;
using System.Numerics;

if (args.Length is 3 or 4 && args[0] == "--reference")
{
    // Optional 4th argument: a DD1 animation (attack_pierce, defend...); its page is <output>/<anim>.rgba.
    string root = args[1], output = args[2], anim = args.Length == 4 ? args[3] : "combat";
    using var input = new BinaryReader(File.OpenRead(Path.Combine(output, anim + ".rgba")));
    int width = input.ReadInt32(), height = input.ReadInt32();
    var page = new RgbaImage(width, height, input.ReadBytes(width * height * 4));
    string stem = Path.Combine(root, "anim", "shieldbreaker.sprite." + anim);
    var skel = SpineSkeleton.Load(stem + ".skel");
    var atlas = SpineAtlas.Parse(File.ReadAllText(stem + ".atlas"));
    var pieces = skel.Pose(atlas, anim, 0);
    var image = SpineRaster.Render(pieces, _ => page, pixelsPerUnit: 2).Image;
    using var saved = new BinaryWriter(File.Create(Path.Combine(output, anim == "combat" ? "reference.rgba" : anim + ".reference.rgba")));
    saved.Write(image.Width); saved.Write(image.Height); saved.Write(image.Pixels);
    Console.WriteLine($"Rendered owned DD1 combat reference: {image.Width}x{image.Height}");
    return;
}

if (args.Length != 2) throw new ArgumentException("ModelAudit <private model folder> <private donor.json>");
var model = ShieldbreakerModelData.Read(Path.Combine(args[0], "shieldbreaker.json"));
var donor = JObject.Parse(File.ReadAllText(args[1]));
if (!model.Bones.SequenceEqual(donor["bones"]!.ToObject<string[]>())) throw new Exception("Bone order changed");
var binds = donor["bindposes"]!.ToObject<float[][]>()!;
if (!model.Bindposes.SelectMany(r => r).SequenceEqual(binds.SelectMany(r => r))) throw new Exception("Bind matrices changed");
Vector3 Point(float[] a) => new(a[0], a[1], a[2]);
int inverted = 0, measured = 0;
for (int j = 0; j < model.Triangles.Length; j += 3)
{
    int a = model.Triangles[j], b = model.Triangles[j + 1], c = model.Triangles[j + 2];
    var face = Vector3.Cross(Point(model.Vertices[b]) - Point(model.Vertices[a]), Point(model.Vertices[c]) - Point(model.Vertices[a]));
    var normal = Point(model.Normals[a]) + Point(model.Normals[b]) + Point(model.Normals[c]);
    if (face.LengthSquared() < 1e-8f || normal.LengthSquared() < 1e-8f) continue;
    measured++;
    if (Vector3.Dot(Vector3.Normalize(face), Vector3.Normalize(normal)) < -.1f) inverted++;
}
if (inverted > measured * .05) throw new Exception($"Triangle winding opposes the native outward normals: {inverted}/{measured}");
foreach (string texture in new[] { "shieldbreaker_base.png", "shieldbreaker_ink.png" })
    if (!ShieldbreakerModelData.ValidTexturePng(File.ReadAllBytes(Path.Combine(args[0], texture)))) throw new Exception("Invalid texture: " + texture);
foreach (var part in model.Parts)
{
    string target = part.Name.StartsWith("spear_") ? model.SpearWristBone : part.Name.StartsWith("shield_") ? model.ShieldElbowBone : null;
    if (target == null) continue;
    int bone = Array.IndexOf(model.Bones, target);
    for (int i = part.Start; i < part.Start + part.Count; i++)
        if (model.Indices[i][0] != bone || model.Weights[i][0] != 1) throw new Exception(part.Name + " has a sliding weapon binding");
}
var idle = model.Clips["idle"].Sample(0);
foreach (string clip in new[] { "attack", "defend" }) {
    var end = model.Clips[clip].Sample(model.Clips[clip].Duration);
    if (!end.Right.Equals(idle.Right) || !end.Left.Equals(idle.Left) || !end.Spear.Equals(idle.Spear)) throw new Exception(clip + " does not recover to idle");
}
var frames = Enumerable.Range(0, 24).Select(i => {
    var l = CorridorWalkCycle.Sample(i / 24.0); var r = CorridorWalkCycle.Sample(i / 24.0 + .5);
    return new { phase = i / 24.0, left = new { l.Forward, l.Lift, l.Pitch }, right = new { r.Forward, r.Lift, r.Pitch },
        support = CorridorWalkCycle.SupportShift(i / 24.0) };
});
File.WriteAllText(Path.Combine(args[0], "walk_samples.json"), JsonConvert.SerializeObject(frames));
Console.WriteLine(JsonConvert.SerializeObject(new { Verified = true, Vertices = model.Vertices.Length, Triangles = model.Triangles.Length / 3,
    Bones = model.Bones.Length, BodyHeight = model.BodyHeight, Parts = model.Parts.Length, Clips = model.Clips.Keys,
    TextureBounds = "4096x2048", NativeBindMatrices = "exact", InvertedTriangles = inverted,
    NativeVertexChannels = model.Tangents != null && model.Colors != null,
    Weapons = model.SpearWristBone + " / " + model.ShieldElbowBone + ", weight 1", SavesAccessed = false }));
