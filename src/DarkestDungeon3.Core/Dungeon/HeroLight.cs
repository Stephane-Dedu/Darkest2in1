using System;

namespace DarkestDungeon3.Core.Dungeon;

public readonly struct HeroLight
{
    public readonly float R, G, B;
    public readonly Lamp Right, Left;

    public static readonly HeroLight None = new(1f, 1f, 1f, new Lamp(0f, 0f, 0f, 1f, 0f, -0.4f),
        new Lamp(0f, 0f, 0f, -1f, 0f, -0.4f));

    /// <summary>A hero the camera has come to see: lit well wherever they stand, from the front and a little from behind.</summary>
    public static readonly HeroLight Seen = new(1.5f, 1.44f, 1.36f, new Lamp(1f, 0.92f, 0.8f, 0.72f, -0.42f, -0.55f),
        new Lamp(0.42f, 0.44f, 0.5f, -0.85f, -0.35f, 0.4f));

    /// <summary>The same for a hero who has overcome themselves: gold falls on them from above.</summary>
    public static readonly HeroLight Exalted = new(2.1f, 1.98f, 1.72f, new Lamp(1.9f, 1.55f, 0.95f, 0.5f, -0.78f, -0.38f),
        new Lamp(0.95f, 0.78f, 0.5f, -0.7f, -0.6f, 0.4f));

    public HeroLight(float r, float g, float b, Lamp right, Lamp left)
    {
        R = r;
        G = g;
        B = b;
        Right = right;
        Left = left;
    }

    /// <summary>The light on something small that is lit from all sides alike: so much of the air's light and of the lamps'.
    /// Where it would be brighter than "most" it is less bright, not of another colour.</summary>
    public (float R, float G, float B) Even(float air, float lamps, float least, float most)
    {
        float r = R * air + (Right.R + Left.R) * lamps, g = G * air + (Right.G + Left.G) * lamps, b = B * air + (Right.B + Left.B) * lamps;
        float part = most / Math.Max(most, Math.Max(r, Math.Max(g, b)));
        return (Math.Max(least, r * part), Math.Max(least, g * part), Math.Max(least, b * part));
    }

    public readonly struct Lamp
    {
        public readonly float R, G, B, X, Y, Z;
        public float Strength => Math.Max(R, Math.Max(G, B));

        public Lamp(float r, float g, float b, float x, float y, float z)
        {
            R = r;
            G = g;
            B = b;
            X = x;
            Y = y;
            Z = z;
        }

        internal Lamp Mirrored() => new Lamp(R, G, B, -X, Y, Z);
        internal Lamp Dimmed(float by) => new Lamp(R * by, G * by, B * by, X, Y, Z);

        internal static Lamp Mix(in Lamp a, in Lamp b, float t) =>
            new Lamp(Lerp(a.R, b.R, t), Lerp(a.G, b.G, t), Lerp(a.B, b.B, t), Lerp(a.X, b.X, t), Lerp(a.Y, b.Y, t),
                Lerp(a.Z, b.Z, t));

        internal bool Near(in Lamp other, float step)
        {
            if (Math.Abs(R - other.R) < step && Math.Abs(G - other.G) < step && Math.Abs(B - other.B) < step)
            {
                if (!(Strength < step))
                    return Math.Abs(X - other.X) + Math.Abs(Y - other.Y) + Math.Abs(Z - other.Z) < 0.06f;
                return true;
            }
            return false;
        }
    }

    public HeroLight Mirrored() => new HeroLight(R, G, B, Left.Mirrored(), Right.Mirrored());

    public static HeroLight Mix(in HeroLight a, in HeroLight b, float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        return new HeroLight(Lerp(a.R, b.R, t), Lerp(a.G, b.G, t), Lerp(a.B, b.B, t), Lamp.Mix(in a.Right, in b.Right, t),
            Lamp.Mix(in a.Left, in b.Left, t));
    }

    /// <summary>The same light with only this share of it left.</summary>
    public HeroLight Dimmed(float left) => new HeroLight(R * left, G * left, B * left, Right.Dimmed(left), Left.Dimmed(left));

    public HeroLight Unlit() =>
        new HeroLight(R, G, B, new Lamp(0f, 0f, 0f, Right.X, Right.Y, Right.Z),
            new Lamp(0f, 0f, 0f, Left.X, Left.Y, Left.Z));

    public HeroLight Through(float r, float g, float b)
    {
        return new HeroLight(R, G, B, Glass(in Right), Glass(in Left));
        Lamp Glass(in Lamp l) => new Lamp(l.R * r, l.G * g, l.B * b, l.X, l.Y, l.Z);
    }

    public HeroLight Scaled(float strength)
    {
        if (strength <= 1f) return Mix(in None, in this, strength);
        return new HeroLight(R, G, B, More(in Right), More(in Left));
        Lamp More(in Lamp l) => new Lamp(l.R * strength, l.G * strength, l.B * strength, l.X, l.Y, l.Z);
    }

    /// <summary>The same light with less of its colour (0: grey, 1: as it is). A wall may glow like the fire beside it;
    /// a figure lit as strongly loses the colours it is known by.</summary>
    public HeroLight Calm(float colour, float lamps)
    {
        var (r, g, b) = Paler(R, G, B, colour);
        return new HeroLight(r, g, b, Pale(in Right), Pale(in Left));

        Lamp Pale(in Lamp l)
        {
            var (red, green, blue) = Paler(l.R, l.G, l.B, lamps);
            return new Lamp(red, green, blue, l.X, l.Y, l.Z);
        }
    }

    private static (float R, float G, float B) Paler(float r, float g, float b, float left)
    {
        float grey = 0.2126f * r + 0.7152f * g + 0.0722f * b;
        return (Lerp(grey, r, left), Lerp(grey, g, left), Lerp(grey, b, left));
    }

    public HeroLight Burning(float flicker) => new HeroLight(R, G, B, Right.Dimmed(flicker), Left.Dimmed(flicker));

    public bool Near(in HeroLight other)
    {
        if (Math.Abs(R - other.R) < 0.015f && Math.Abs(G - other.G) < 0.015f && Math.Abs(B - other.B) < 0.015f
            && Right.Near(in other.Right, 0.03f))
            return Left.Near(in other.Left, 0.03f);
        return false;
    }

    public static HeroLight Campfire(float toFire, float flicker, bool night = false)
    {
        float reach = toFire / 3.2f;
        float strength = 4.4f * flicker / (1f + reach * reach);
        float length = (float)Math.Sqrt(toFire * toFire + 1.6899998f + 0.80999994f);
        var fire = new Lamp(strength, strength * 0.47f, strength * 0.15f, toFire / length, -1.3f / length, -0.9f / length);
        float b;
        float g;
        float r;
        if (!night)
        {
            float num = 0.84f;
            float num2 = 0.8f;
            b = num2;
            g = num;
            r = 0.9f;
        }
        else
        {
            float num2 = 0.66f;
            float num = 0.68f;
            b = num;
            g = num2;
            r = 0.7f;
        }
        if (!(toFire >= 0f)) return new HeroLight(r, g, b, None.Right, fire);
        return new HeroLight(r, g, b, fire, None.Left);
    }

    public static float Flicker(float seconds) =>
        1f + 0.06f * (float)Math.Sin(seconds * 7f) + 0.04f * (float)Math.Sin(seconds * 13f);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
