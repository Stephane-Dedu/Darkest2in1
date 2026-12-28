using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// One object of a place (a curio, what blocks the way, a trap) as the art kit baked it: its shape, its paint, and how
/// much of the sky, of a lamp on the left and of a lamp on the right reaches every point of it. The light itself is left
/// open, so that the same chest is lit by the fire it stands beside, wherever that is.
/// </summary>
public sealed class SceneProp
{
    public const int MaxBytes = 16 << 20, MaxPoints = 60000, MaxSide = 2048;
    private const int HeadBytes = 88, MaxBody = 48 << 20;

    /// <summary>x, y, z of every point: right, up, away; the object's foot in the middle of the ground.</summary>
    public float[] Points { get; private set; }
    /// <summary>Two for every point, 0 to 1.</summary>
    public float[] Uv { get; private set; }
    /// <summary>Triangles of solid paint, and of cut-out paint (seen from both sides, with holes).</summary>
    public int[] Solid { get; private set; }
    public int[] Cut { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public float[] Low { get; } = new float[3];
    public float[] High { get; } = new float[3];
    /// <summary>The patch of ground its shadow lies on: from x and z, to x and z.</summary>
    public float[] Ground { get; } = new float[4];
    public int ShadeWidth { get; private set; }
    public int ShadeHeight { get; private set; }
    /// <summary>How dark each point of that patch is, nearest row first.</summary>
    public byte[] Shade { get; private set; }

    /// <summary>What of it moves by itself: its limbs, and for every point which of them it belongs to (from 1; 0: none) and how
    /// far along it that is (0 to 255). Empty for everything that only stands there.</summary>
    public IReadOnlyList<PropLimb> Limbs { get; private set; } = Array.Empty<PropLimb>();

    /// <summary>A great fire that burns on it (a candle's flame is none): its middle and how tall it is, or null.</summary>
    public (float X, float Y, float Z, float Tall)? Blaze
    {
        get
        {
            const float Great = .5f;
            var tongues = Limbs.Where(l => l.Kind == PropLimb.Sort.Flame && l.Size >= Great).ToList();
            return tongues.Count == 0 ? null : (tongues.Average(l => l.X), tongues.Average(l => l.Y), tongues.Average(l => l.Z), tongues.Max(l => l.Size));
        }
    }
    internal byte[] LimbOf = Array.Empty<byte>(), Along = Array.Empty<byte>();

    // The file's planes lie one behind the other: red, green, blue; sky, left lamp, right lamp, own light; the holes.
    private byte[] _planes;
    private int _lampWidth, _lampHeight, _paintAt, _lampsAt, _holesAt;

    private SceneProp() { }

    /// <param name="lend">Lends a page of at least so many bytes for the paint; <see cref="GiveBackPaint"/> returns it.</param>
    public static SceneProp Read(byte[] file, Func<int, byte[]> lend = null)
    {
        if (file == null || file.Length < HeadBytes || file.Length > MaxBytes || file[0] != 'D' || file[1] != 'D' || file[2] != '3'
            || file[3] != 'P' || BitConverter.ToInt32(file, 4) is < 1 or > 2)
            throw new InvalidDataException("Not a baked object");
        bool moves = BitConverter.ToInt32(file, 4) == 2;
        int Head(int i, int most)
        {
            int n = BitConverter.ToInt32(file, 4 + 4 * i);
            return n >= 0 && n <= most ? n : throw new InvalidDataException("Baked object is out of bounds");
        }
        int points = Head(1, MaxPoints), solid = Head(2, 6 * MaxPoints), cut = Head(3, 6 * MaxPoints);
        var prop = new SceneProp
        {
            Width = Head(4, MaxSide), Height = Head(5, MaxSide), _lampWidth = Head(6, MaxSide), _lampHeight = Head(7, MaxSide),
            ShadeWidth = Head(8, 512), ShadeHeight = Head(9, 512),
        };
        int texels = prop.Width * prop.Height, lamps = prop._lampWidth * prop._lampHeight, shade = prop.ShadeWidth * prop.ShadeHeight;
        int body = Head(10, MaxBody);
        int still = points * 16 + (solid + cut) * 4 + texels * (cut > 0 ? 4 : 3) + lamps * 4 + shade, limbs = moves ? body - still - points * 2 : 0;
        if (points < 3 || texels == 0 || lamps == 0 || solid % 3 != 0 || cut % 3 != 0 || solid + cut == 0
            || (moves ? limbs <= 0 || limbs % PropLimb.Bytes != 0 || limbs > 255 * PropLimb.Bytes : body != still))
            throw new InvalidDataException("Baked object does not add up");
        float Number(int i)
        {
            float n = BitConverter.ToSingle(file, 48 + 4 * i);
            return !float.IsNaN(n) && Math.Abs(n) < 100f ? n : throw new InvalidDataException("Baked object is out of bounds");
        }
        for (int i = 0; i < 4; i++) prop.Ground[i] = Number(i);
        for (int i = 0; i < 3; i++) { prop.Low[i] = Number(4 + i); prop.High[i] = Number(7 + i); }

        var all = lend?.Invoke(body) ?? new byte[body];
        using (var packed = new DeflateStream(new MemoryStream(file, HeadBytes, file.Length - HeadBytes), CompressionMode.Decompress))
            for (int at = 0, read; at < body; at += read)
                if ((read = packed.Read(all, at, body - at)) <= 0) throw new InvalidDataException("Baked object ends early");
        int from = 0;
        T[] Take<T>(int count, int size)
        {
            var part = new T[count];
            Buffer.BlockCopy(all, from, part, 0, count * size);
            from += count * size;
            return part;
        }
        prop.Points = Take<float>(points * 3, 4);
        var uv = Take<ushort>(points * 2, 2);
        prop.Uv = Array.ConvertAll(uv, n => n / 65535f);
        prop.Solid = Take<int>(solid, 4);
        prop.Cut = Take<int>(cut, 4);
        foreach (var faces in new[] { prop.Solid, prop.Cut })
            foreach (int point in faces)
                if (point < 0 || point >= points) throw new InvalidDataException("Baked object has a triangle too many");
        prop._planes = all;
        prop._paintAt = from;
        AddUp(all, from, prop.Width, prop.Height, 3);
        prop._lampsAt = from += texels * 3;
        AddUp(all, from, prop._lampWidth, prop._lampHeight, 4);
        prop._holesAt = from += lamps * 4;
        if (cut > 0) from += texels;
        prop.Shade = Take<byte>(shade, 1);
        if (!moves) return prop;
        (prop.LimbOf, prop.Along) = (Take<byte>(points, 1), Take<byte>(points, 1));
        var numbers = Take<float>(limbs / 4, 4);
        prop.Limbs = Enumerable.Range(0, limbs / PropLimb.Bytes).Select(i => new PropLimb(numbers, i * PropLimb.Bytes / 4)).ToList();
        if (prop.LimbOf.Any(limb => limb > prop.Limbs.Count)) throw new InvalidDataException("Baked object has a limb too many");
        return prop;
    }

    /// <summary>Each row was written as the difference to the one before it.</summary>
    private static void AddUp(byte[] planes, int from, int width, int height, int count)
    {
        for (int p = 0; p < count; p++)
        {
            int start = from + p * width * height;
            for (int i = start + width; i < start + width * height; i++) planes[i] = unchecked((byte)(planes[i] + planes[i - width]));
        }
    }

    // Paint is written as half its brightness, so that a tint may take it beyond white. Light adds up in linear terms.
    private static readonly float[] Linear = Table(256, i =>
    {
        double s = i / 127.5;
        return s <= .04045 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4);
    });

    private const int Steps = 4096;
    private const float Brightest = 4f;

    // Up to .75 light is shown as it is; beyond that it closes in on white, as DD2's own picture does.
    private static readonly byte[] Shown = Array.ConvertAll(Table(Steps + 1, i =>
    {
        double x = i * (double)Brightest / Steps;
        if (x > .75) x = .75 + .25 * (1 - Math.Exp(-(x - .75) / .25));
        return 255 * (x <= .0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - .055);
    }), n => (byte)Math.Min(255, Math.Round(n)));

    private static float[] Table(int count, Func<int, double> at)
    {
        var table = new float[count];
        for (int i = 0; i < count; i++) table[i] = (float)at(i);
        return table;
    }

    /// <summary>Bytes of <see cref="Light"/>: four for each point, every smaller picture behind the last.</summary>
    public int PictureBytes
    {
        get
        {
            int bytes = 0;
            for (int w = Width, h = Height; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            {
                bytes += w * h * 4;
                if (w == 1 && h == 1) return bytes;
            }
        }
    }

    /// <summary>
    /// The object's paint in the light of a place: red, green, blue and alpha, the row nearest to v = 0 first, followed by
    /// all its smaller pictures.
    /// </summary>
    /// <param name="sky">How bright the place's plain light is on it.</param>
    /// <param name="lamps">How strong the place's lamps are on it.</param>
    /// <param name="picture">Where it goes: at least <see cref="PictureBytes"/>.</param>
    public void Light(in HeroLight light, float sky, float lamps, byte[] picture)
    {
        if (_planes == null) throw new InvalidOperationException("The object's paint was given back");
        if (picture.Length < PictureBytes) throw new ArgumentException("Too small for the picture", nameof(picture));
        var planes = _planes;
        int texels = Width * Height, layer = _lampWidth * _lampHeight, paint = _paintAt, lamp = _lampsAt, holes = Cut.Length > 0 ? _holesAt : -1;
        float skyR = light.R * sky, skyG = light.G * sky, skyB = light.B * sky;
        var (left, right) = (light.Left, light.Right);
        float leftR = left.R * lamps, leftG = left.G * lamps, leftB = left.B * lamps;
        float rightR = right.R * lamps, rightG = right.G * lamps, rightB = right.B * lamps;
        const float toOne = 1f / 255f;
        // The lamps are added up on their own small picture, and only the sum is spread over the paint.
        var falls = new float[layer * 3];
        for (int k = 0; k < layer; k++)
        {
            float open = planes[lamp + k] * toOne, fromLeft = planes[lamp + layer + k] * toOne;
            float fromRight = planes[lamp + 2 * layer + k] * toOne, own = planes[lamp + 3 * layer + k] * toOne;
            falls[k * 3] = skyR * open + leftR * fromLeft + rightR * fromRight + own;
            falls[k * 3 + 1] = skyG * open + leftG * fromLeft + rightG * fromRight + own;
            falls[k * 3 + 2] = skyB * open + leftB * fromLeft + rightB * fromRight + own;
        }
        var column = new int[Width];
        var across = new float[Width];
        for (int x = 0; x < Width; x++)
        {
            float lx = Math.Max(0f, Math.Min(_lampWidth - 1f, (x + .5f) * _lampWidth / Width - .5f));
            column[x] = Math.Min((int)lx, Math.Max(0, _lampWidth - 2)) * 3;
            across[x] = _lampWidth > 1 ? lx - column[x] / 3 : 0f;
        }
        var line = new float[Math.Max(2, _lampWidth) * 3];
        for (int y = 0, i = 0; y < Height; y++)
        {
            float ly = Math.Max(0f, Math.Min(_lampHeight - 1f, (y + .5f) * _lampHeight / Height - .5f));
            int row = (int)ly * _lampWidth * 3, next = Math.Min(_lampHeight - 1, (int)ly + 1) * _lampWidth * 3;
            float down = ly - (int)ly;
            for (int k = 0; k < _lampWidth * 3; k++) line[k] = falls[row + k] + (falls[next + k] - falls[row + k]) * down;
            for (int x = 0; x < Width; x++, i++)
            {
                int at = i * 4, r = planes[paint + i], g = planes[paint + texels + i], b = planes[paint + 2 * texels + i];
                picture[at + 3] = holes < 0 ? (byte)255 : planes[holes + i];
                if ((r | g | b) == 0)       // ink stays black in any light, and there is much of it
                {
                    picture[at] = picture[at + 1] = picture[at + 2] = 0;
                    continue;
                }
                int c = column[x];
                float t = across[x];
                picture[at] = Shine((byte)r, line[c] + (line[c + 3] - line[c]) * t);
                picture[at + 1] = Shine((byte)g, line[c + 1] + (line[c + 4] - line[c + 1]) * t);
                picture[at + 2] = Shine((byte)b, line[c + 2] + (line[c + 5] - line[c + 2]) * t);
            }
        }
        Smaller(picture);
    }

    /// <summary>Lets go of the paint once it is lit, and returns the page it was on. The shape stays, to be drawn and to be
    /// pointed at.</summary>
    public byte[] GiveBackPaint()
    {
        var page = _planes;
        _planes = null;
        return page;
    }

    private static byte Shine(byte paint, float light) => Shown[(int)(Math.Min(Brightest, Linear[paint] * light) * (Steps / Brightest))];

    private void Smaller(byte[] picture)
    {
        int from = 0, w = Width, h = Height;
        while (w > 1 || h > 1)
        {
            int to = from + w * h * 4, nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
            for (int y = 0; y < nh; y++)
            {
                int a = from + Math.Min(h - 1, y * 2) * w * 4, b = from + Math.Min(h - 1, y * 2 + 1) * w * 4;
                for (int x = 0, o = to + y * nw * 4; x < nw; x++, o += 4)
                {
                    int l = Math.Min(w - 1, x * 2) * 4, r = Math.Min(w - 1, x * 2 + 1) * 4;
                    int al = a + l, ar = a + r, bl = b + l, br = b + r;
                    picture[o] = (byte)((picture[al] + picture[ar] + picture[bl] + picture[br] + 2) >> 2);
                    picture[o + 1] = (byte)((picture[al + 1] + picture[ar + 1] + picture[bl + 1] + picture[br + 1] + 2) >> 2);
                    picture[o + 2] = (byte)((picture[al + 2] + picture[ar + 2] + picture[bl + 2] + picture[br + 2] + 2) >> 2);
                    picture[o + 3] = (byte)((picture[al + 3] + picture[ar + 3] + picture[bl + 3] + picture[br + 3] + 2) >> 2);
                }
            }
            from = to; w = nw; h = nh;
        }
    }

    /// <summary>Whether a line of sight meets the object. Both are given in the object's own measures.</summary>
    public bool Hit(float x, float y, float z, float dx, float dy, float dz)
    {
        // Out of its box, out of reach.
        float near = 0f, far = float.MaxValue;
        if (!Slab(x, dx, Low[0], High[0], ref near, ref far) || !Slab(y, dy, Low[1], High[1], ref near, ref far)
            || !Slab(z, dz, Low[2], High[2], ref near, ref far)) return false;
        return Meets(Solid, x, y, z, dx, dy, dz) || Meets(Cut, x, y, z, dx, dy, dz);
    }

    private static bool Slab(float at, float way, float low, float high, ref float near, ref float far)
    {
        if (Math.Abs(way) < 1e-9f) return at >= low && at <= high;
        float a = (low - at) / way, b = (high - at) / way;
        near = Math.Max(near, Math.Min(a, b));
        far = Math.Min(far, Math.Max(a, b));
        return near <= far;
    }

    private bool Meets(int[] faces, float x, float y, float z, float dx, float dy, float dz)
    {
        var p = Points;
        for (int i = 0; i < faces.Length; i += 3)
        {
            int a = faces[i] * 3, b = faces[i + 1] * 3, c = faces[i + 2] * 3;
            float e1x = p[b] - p[a], e1y = p[b + 1] - p[a + 1], e1z = p[b + 2] - p[a + 2];
            float e2x = p[c] - p[a], e2y = p[c + 1] - p[a + 1], e2z = p[c + 2] - p[a + 2];
            float nx = dy * e2z - dz * e2y, ny = dz * e2x - dx * e2z, nz = dx * e2y - dy * e2x;
            float det = e1x * nx + e1y * ny + e1z * nz;
            if (Math.Abs(det) < 1e-9f) continue;
            float tx = x - p[a], ty = y - p[a + 1], tz = z - p[a + 2];
            float u = (tx * nx + ty * ny + tz * nz) / det;
            if (u < 0f || u > 1f) continue;
            float qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x;
            float v = (dx * qx + dy * qy + dz * qz) / det;
            if (v >= 0f && u + v <= 1f && (e2x * qx + e2y * qy + e2z * qz) / det >= 0f) return true;
        }
        return false;
    }
}
