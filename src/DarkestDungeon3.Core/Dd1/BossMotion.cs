using System;
using System.IO;
using System.Text;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>A private boss DD3P mesh. All poses share one set of UVs and triangles in Unity coordinates.</summary>
public sealed class BossMotion
{
    private const int PoseCount = 13;

    public float[] UV { get; }
    public int[] Indices { get; }
    public float[][] Poses { get; }

    private BossMotion(float[] uv, int[] indices, float[][] poses)
    {
        UV = uv;
        Indices = indices;
        Poses = poses;
    }

    public static BossMotion Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        try
        {
            if (reader.ReadUInt32() != 0x50334444 || reader.ReadUInt32() != 1) // DD3P, little endian
                throw new InvalidDataException("Unknown boss motion format");
            int vertices = reader.ReadInt32(), triangles = reader.ReadInt32();
            if (vertices is < 3 or > 65535 || triangles is < 1 or > 150000 || reader.ReadUInt32() != PoseCount)
                throw new InvalidDataException("Invalid boss mesh or pose count");
            int bytes = vertices * (2 + 3 * PoseCount) * sizeof(float) + triangles * 3 * sizeof(ushort);
            if (stream.CanSeek && stream.Length - stream.Position != bytes)
                throw new InvalidDataException("Wrong boss motion length");

            var uv = ReadFloats(reader, vertices * 2, 0, 1);
            var indices = new int[triangles * 3];
            for (int i = 0; i < indices.Length; i++)
            {
                indices[i] = reader.ReadUInt16();
                if (indices[i] >= vertices) throw new InvalidDataException("boss triangle points outside the mesh");
            }
            var poses = new float[PoseCount][];
            for (int i = 0; i < poses.Length; i++)
                poses[i] = ReadFloats(reader, vertices * 3, -4, 4);
            if (stream.ReadByte() != -1) throw new InvalidDataException("Extra bytes after the boss poses");
            return new BossMotion(uv, indices, poses);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("Truncated boss motion", ex);
        }
    }

    private static float[] ReadFloats(BinaryReader reader, int count, float min, float max)
    {
        var values = new float[count];
        for (int i = 0; i < count; i++)
        {
            float value = reader.ReadSingle();
            if (!(value >= min && value <= max)) throw new InvalidDataException("Invalid boss mesh coordinate");
            values[i] = value;
        }
        return values;
    }

    /// <summary>
    /// How much of its DD1 size a figure keeps. The four forms of the Flesh are each half again as wide as a rank here is,
    /// and stood in one another. The heads and the rear end up below a hero's height, the spine just above it.
    /// </summary>
    public static float Share(string family) =>
        family is "formless_melee" or "formless_guard" or "formless_weak" or "formless_ranged" ? .75f : 1f;

    // The Flesh has twelve different transitions. Keep the whole original sequence until combat resumes.
    // The Siren's song shows another creature altogether, the woman she pretends to be. That one stays DD1's drawing.
    // A figure with a skeleton has a clip for it, and stays what it is (BossScore.Deeds).
    public static bool UsesMesh(string pose) => pose is not ("mutate" or "dead") && !IsIllusion(pose);

    /// <summary>A pose in which the drawing shows a different body than the mesh has.</summary>
    public static bool IsIllusion(string pose) => pose == "attack_lure";

    // DD1 also uses defend during death. The fall takes precedence over that pose.
    public static string ActionFor(string pose, bool falling) => falling ? "death" : pose switch
    {
        "attack_claw" or "attack_ranged" or "attack_heal" => "special",
        "attack_debris" or "attack_gibber" or "attack_conch" or "attack_lure" => "special",
        "arrives" => "comes",
        "attack_season" or "attack_spell" or "attack_taste" => "special",
        "attack_melee" or "attack_tenderize" => "melee", "defend" => "hurt", _ => "idle"
    };
}
