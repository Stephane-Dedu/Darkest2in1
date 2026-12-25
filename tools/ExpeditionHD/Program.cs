// Build a private, content-addressed overlay from the installed Expedition3D kit.
// dotnet run -c Release -- <Expedition3D directory> <new private expedition-hd directory> [--detail [hash-prefix ...]]
using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

bool detail = args.Length >= 3 && args[2] == "--detail";
if (args.Length != 2 && !detail) throw new ArgumentException("Expected private kit and new output directories, optionally --detail [hash-prefix ...]");
string kit = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]);
if (Directory.Exists(output) || output.StartsWith(kit, StringComparison.OrdinalIgnoreCase))
    throw new IOException("Use a new private destination outside the source kit");
var files = new Dictionary<string, string>();
foreach (string region in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" })
foreach (var mesh in Directory.EnumerateFiles(Path.Combine(kit, region), "*.gltf", SearchOption.AllDirectories))
{
    using var gltf = JsonDocument.Parse(File.ReadAllBytes(mesh));
    if (!gltf.RootElement.TryGetProperty("images", out var images)) continue;
    foreach (var image in images.EnumerateArray())
    {
        string name = image.GetProperty("uri").GetString();
        if (name != Path.GetFileName(name) || !name.StartsWith("paint-")) throw new InvalidDataException(name);
        string file = Path.Combine(Path.GetDirectoryName(mesh), name);
        using var stream = File.OpenRead(file);
        string digest = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        if (name != $"paint-{digest[..24]}.png") throw new InvalidDataException(name);
        files.TryAdd(digest, file);
    }
}
if (args.Length > 3)
{
    var selected = new Dictionary<string, string>();
    foreach (string prefix in args.Skip(3))
    {
        var matches = files.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (prefix.Length < 8 || matches.Length != 1)
            throw new ArgumentException($"Expected one matching source for a hash prefix of at least eight digits: {prefix}");
        selected[matches[0]] = files[matches[0]];
    }
    files = selected;
}
Directory.CreateDirectory(output);
var report = new List<object>();
foreach (var (digest, source) in files.OrderByDescending(pair => pair.Key.StartsWith("5c7289bce823beefb069b5c0")))
{
    using var input = File.OpenRead(source);
    var png = new PngBitmapDecoder(input, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
    var frame = new FormatConvertedBitmap(png.Frames[0], PixelFormats.Bgra32, null, 0);
    int w = frame.PixelWidth, h = frame.PixelHeight;
    if (w > 4096 || h > 4096) throw new InvalidDataException(source);
    byte[] data = new byte[4*w*h];
    frame.CopyPixels(data, 4*w, 0);
    // The Sprawl's arch and poster wall occupy only a corner of one 1K atlas.
    int scale = digest.StartsWith("5c7289bce823beefb069b5c0") && w == 1024 && h == 1024 ? 4 : 2;
    var pixels = Reconstruct(data, w, h, scale);
    if (detail) ExpeditionDetail.Apply(data, pixels, w, h, scale, digest, Path.GetRelativePath(kit, source));
    string target = Path.Combine(output, digest + ".png");
    var encoder = new PngBitmapEncoder { Interlace = PngInterlaceOption.Off };
    encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(w*scale, h*scale, 96, 96,
        PixelFormats.Bgra32, null, pixels, w*scale*4)));
    using (var file = File.Open(target, FileMode.CreateNew)) encoder.Save(file);
    long size = new FileInfo(target).Length;
    report.Add(new { source = Path.GetRelativePath(kit, source), digest, w, h, scale, size });
    Console.WriteLine($"{report.Count}/{files.Count} {digest[..12]} {w*scale}x{h*scale} {size}");
}
File.WriteAllText(Path.Combine(output, "pack.json"), JsonSerializer.Serialize(report));

// Reconstruct in the original paint space. The same edge-dependent weights
// drive all channels. Clamp cubic detail to the local paint range to avoid
// inventing pale outlines on the ink or bleeding colour from clear texels.
static byte[] Reconstruct(byte[] src, int w, int h, int scale)
{
    var dst = new byte[4*w*h*scale*scale];
    var row = new Vector4[w*h];
    Parallel.For(0, h, y => {
        for (int i = y*w; i < (y+1)*w; i++)
        {
            float a = src[4*i+3], k = a / 255;
            row[i] = new Vector4(k*src[4*i], k*src[4*i+1], k*src[4*i+2], a);
        }
    });
    static Vector4 Cubic(Vector4 a, Vector4 b, Vector4 c, Vector4 d, float t)
    {
        var v = Vector4.Lerp(b,c,t);
        return v + .72f*t*(1-t)*Vector4.Lerp(2*b-a-c,2*c-b-d,t);
    }
    static byte Byte(float f) => (byte)Math.Clamp((int)(f+.5f),0,255);
    Parallel.For(0, h*scale, y => {
        float fy = (y+.5f)/scale-.5f;
        int j = (int)MathF.Floor(fy);
        float ty = fy-j;
        var line = new Vector4[w+3];
        int r0 = Math.Max(0,j-1)*w, r1 = Math.Max(0,j)*w;
        int r2 = Math.Min(h-1,j+1)*w, r3 = Math.Min(h-1,j+2)*w;
        for (int x=0; x<w; x++)
            line[x+1] = Cubic(row[r0+x],row[r1+x],row[r2+x],row[r3+x],ty);
        line[0] = line[1];
        line[w+2] = line[w+1] = line[w];
        for (int x=0; x<w*scale; x++)
        {
            float fx = (x+.5f)/scale-.5f;
            int i = (int)MathF.Floor(fx), l = Math.Max(i,0), r = Math.Min(i+1,w-1);
            float tx = fx-i;
            var a = row[r1+l]; var b = row[r1+r]; var c = row[r2+l]; var d = row[r2+r];
            var lo = Vector4.Min(Vector4.Min(a,b),Vector4.Min(c,d));
            var hi = Vector4.Max(Vector4.Max(a,b),Vector4.Max(c,d));
            var pixel = Cubic(line[Math.Max(0,i)],line[i+1],line[i+2],line[Math.Min(w+2,i+3)],tx);
            var mid = (lo+hi)*.5f;
            float range = (hi-lo).Length();
            // Bias interpolation along the more continuous diagonal on oblique strokes.
            float ad = (a-d).Length(), bc = (b-c).Length();
            float edge = Math.Clamp((range-6)/48,0,1);
            float weight = (bc-ad)/(ad+bc+8) * (4*tx*(1-tx)) * (4*ty*(1-ty));
            pixel += .42f*edge*weight*((a+d)-(b+c));
            pixel = Vector4.Clamp(pixel + (.16f+.46f*edge)*(pixel-mid),lo,hi);
            int k = (y*w*scale+x)*4;
            float inv = 255/Math.Max(pixel.W,1);
            dst[k] = Byte(pixel.X*inv);
            dst[k+1] = Byte(pixel.Y*inv);
            dst[k+2] = Byte(pixel.Z*inv);
            dst[k+3] = Byte(pixel.W);
        }
    });
    return dst;
}
