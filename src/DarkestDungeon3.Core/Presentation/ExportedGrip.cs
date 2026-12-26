using System; // woven
using System.Collections.Generic; // woven
using System.Linq; // woven

namespace DarkestDungeon3.Core.Presentation;

public static class ExportedGrip
{
    private const double Across = 35.0;

    public static float Seat(GltfModel model, string weapon = "R_Weapon", string index = "R_Finger1",
        string little = "R_Finger4")
    {
        var mounts = Enumerable.Range(0, model.Joints.Length).Where(num => model.Nodes[model.Joints[num]].Name == weapon)
            .ToList();
        int first = Find(index);
        int last = Find(little);
        if (mounts.Count == 0 || first < 0 || last < 0) return 0f;
        float reach = 0f;
        HumanoidWalk.Vector3 blade = default;
        foreach (var part in model.Primitives.Where(p => p.Joints != null && p.Weights != null))
        {
            for (int v = 0; v < part.VertexCount; v++)
            {
                int most = 0;
                for (int k = 1; k < 4; k++) if (part.Weights[v * 4 + k] > part.Weights[v * 4 + most]) most = k;
                int joint = part.Joints[v * 4 + most];
                if (mounts.Contains(joint))
                {
                    var at = Apply(model.InverseBind[joint], part.Positions[v * 3], part.Positions[v * 3 + 1],
                        part.Positions[v * 3 + 2]);
                    float far = HumanoidWalk.Vector3.Distance(at, HumanoidWalk.Vector3.Zero);
                    if (far > reach)
                    {
                        blade = at;
                        reach = far;
                    }
                }
            }
        }
        if (reach < 0.001f) return 0f;
        blade /= reach;
        var out_ = HumanoidWalk.Quaternion.Inverse(World(model, model.Joints[mounts[0]]).Rotation)
            .Transform(World(model, first).Position - World(model, last).Position);
        float width = HumanoidWalk.Vector3.Distance(out_, HumanoidWalk.Vector3.Zero);
        if (width < 0.0001f) return 0f;
        out_ /= width;
        double cos = blade.X * out_.X + blade.Y * out_.Y + blade.Z * out_.Z;
        double degrees = Math.Acos(Math.Max(-1.0, Math.Min(1.0, cos))) * 180.0 / Math.PI;
        if (degrees < Across) return 0f;
        var turn = Between(blade, out_, cos);
        foreach (var j in mounts) model.InverseBind[j] = Turned(turn, model.InverseBind[j]);
        return (float)degrees;
        int Find(string name) => model.Nodes.FindIndex(node => node.Name == name);
    }

    private static HumanoidWalk.Vector3 Apply(float[] m, float x, float y, float z) =>
        new HumanoidWalk.Vector3(m[0] * x + m[4] * y + m[8] * z + m[12], m[1] * x + m[5] * y + m[9] * z + m[13],
            m[2] * x + m[6] * y + m[10] * z + m[14]);

    private static HumanoidWalk.Quaternion Between(HumanoidWalk.Vector3 from, HumanoidWalk.Vector3 to, double cos)
    {
        if (cos < -0.9999)
        {
            var side = Math.Abs(from.X) < 0.9f ? new HumanoidWalk.Vector3(1f, 0f, 0f)
                : new HumanoidWalk.Vector3(0f, 1f, 0f);
            var axis = side - from * (side.X * from.X + side.Y * from.Y + side.Z * from.Z);
            return HumanoidWalk.Quaternion.Normalize(new HumanoidWalk.Quaternion(axis.X, axis.Y, axis.Z, 0f));
        }
        return HumanoidWalk.Quaternion.Normalize(new HumanoidWalk.Quaternion(from.Y * to.Z - from.Z * to.Y,
            from.Z * to.X - from.X * to.Z, from.X * to.Y - from.Y * to.X, (float)(1.0 + cos)));
    }

    private static float[] Turned(HumanoidWalk.Quaternion turn, float[] m)
    {
        var result = (float[])m.Clone();
        for (int column = 0; column < 4; column++)
        {
            var c = turn.Transform(new HumanoidWalk.Vector3(m[column * 4], m[column * 4 + 1], m[column * 4 + 2]));
            (result[column * 4], result[column * 4 + 1], result[column * 4 + 2]) = (c.X, c.Y, c.Z);
        }
        return result;
    }

    private static (HumanoidWalk.Vector3 Position, HumanoidWalk.Quaternion Rotation) World(GltfModel model, int index)
    {
        var chain = new Stack<GltfModel.Node>();
        int i = index;
        int depth = 0;
        while (i >= 0)
        {
            if (++depth > model.Nodes.Count) throw new FormatException("Cyclic model hierarchy");
            chain.Push(model.Nodes[i]);
            i = model.Nodes[i].Parent;
        }
        var position = HumanoidWalk.Vector3.Zero;
        var rotation = new HumanoidWalk.Quaternion(0f, 0f, 0f, 1f);
        float scale = 1f;
        foreach (var node in chain)
        {
            position += rotation.Transform(new HumanoidWalk.Vector3(node.Translation[0], node.Translation[1],
                node.Translation[2]) * scale);
            rotation = HumanoidWalk.Quaternion.Normalize(rotation
                * new HumanoidWalk.Quaternion(node.Rotation[0], node.Rotation[1], node.Rotation[2], node.Rotation[3]));
            scale *= node.Scale[0];
        }
        return (Position: position, Rotation: rotation);
    }
}
