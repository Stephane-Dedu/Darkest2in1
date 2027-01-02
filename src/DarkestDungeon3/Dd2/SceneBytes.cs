using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>A scene as it was read: its shapes and its pictures, before Unity has anything of it. <see cref="KitReader"/> and <see cref="PaintedReader"/>
/// make it beside the game, <see cref="KitBuilder"/> and <see cref="PaintedBuilder"/> build it on the game's own thread.</summary>
internal sealed class SceneBytes
{
    public GltfModel Model;
    public Dictionary<string, byte[]> Textures;
    public Dictionary<string, SharedPaints.Page> Pictures;
    public long OwnBytes;           // of pages no other place had read
    public Dictionary<string, Texture2D> Uploaded;
    public List<(Vector3[] Points, Vector2[] Uv)> Shapes;
    public readonly Dictionary<byte[], byte[]> Hd = new();
    public int DetailCount;
    public bool Native;
    public SceneBytes Landscape, Landing;
    public bool TwoWay;
    public bool Painted => Pictures != null;
}

/// <summary>All that stands between two places of a region: a painted gate with its signpost, or the earlier frames, leaves and roads.</summary>
internal sealed class GateData
{
    internal SceneBytes Frame, Leaf, Horizon, Lanterns, Threshold, Trail, Road, Gate, Post, Board, Passing;
    internal SceneSolids GateSolids, PostSolids;
    internal List<SceneSolids> BoardSolids;

    /// <summary>Nobody builds it any more: the pages it was read for go back.</summary>
    internal void GiveBack()
    {
        foreach (var part in new[] { Trail, Road, Gate, Post, Board, Passing })
        {
            if (part?.Pictures == null) continue;
            foreach (var page in part.Pictures.Values) page.Release();
            part.Pictures.Clear();
        }
    }
}
