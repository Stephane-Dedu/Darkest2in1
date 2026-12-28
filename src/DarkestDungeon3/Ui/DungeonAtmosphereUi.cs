using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>Native atlases shared with the quest map; scene-clipped, behind props and actors.</summary>
internal static class DungeonAtmosphereUi
{
    private static readonly List<DungeonAtmosphere.Particle> Particles = new(56);
    internal static int LastDrawCount { get; private set; }
    private static DungeonAtmosphere.Scene? _frozen;
    public static void Freeze(bool uses3D) { _frozen = Current(uses3D, out var view) ? view : null; }
    public static void Unfreeze() { _frozen = null; }

    public static void Draw(string region, int seed, float seconds, float light, PanoramaCrop crop, float alpha = 1, bool graphics = false, string file = null)
        => Draw(new DungeonAtmosphere.Scene(region, seed, light, crop, alpha, file), seconds, graphics);

    private static void Draw(DungeonAtmosphere.Scene view, float seconds, bool graphics = false, float yOffset = 0)
    {
        if (!graphics && Event.current.type != EventType.Repaint) return;
        LastDrawCount = 0;
        ExpeditionMapEffects.Prepare();
        view.Fill(Particles, seconds, view.PaintedFile != null ? RegionSceneryArt.FireBounds(view.PaintedFile) : null);
        var previous = GUI.color;
        try
        {
            foreach (var particle in Particles)
            {
                if (!ExpeditionMapEffects.TryGet(particle.Effect, out var clip, out var texture)
                    || !DungeonAtmosphere.Project(particle, view.Crop, clip.Uv(seconds, particle.Phase), out var r, out var uv)) continue;
                var colour = new Color(particle.R,particle.G,particle.B,particle.Alpha*view.Alpha*previous.a);
                var rect = new Rect(r.X,r.Y+yOffset,r.Width,r.Height);
                var coords = new Rect(uv.X,uv.Y,uv.Width,uv.Height);
                if (graphics)
                {
                    // drawn directly, a picture's neutral colour is half of white
                    var (red, green, blue, share) = DungeonAtmosphere.InLinearLight(colour.r, colour.g, colour.b, colour.a);
                    Graphics.DrawTexture(rect, texture, coords, 0, 0, 0, 0, new Color(red, green, blue, share) * 0.5f);
                }
                else { GUI.color = colour; GUI.DrawTextureWithTexCoords(rect,texture,coords,true); }
                LastDrawCount++;
            }
        }
        finally { GUI.color = previous; }
    }

    public static void DrawCurrent(bool uses3D)
    {
        if (Current(uses3D, out var view)) Draw(view, Time.unscaledTime);
    }

    public static void DrawFrozen(bool graphics = false, float yOffset = 0)
    {
        if (_frozen is { } view) Draw(view, Time.unscaledTime, graphics, yOffset);
    }

    private static bool Current(bool uses3D, out DungeonAtmosphere.Scene view)
    {
        view = default;
        var d = Driver.Instance;
        var exp = d?.Expedition;
        if (exp == null || d.Crawl == null || RegionalScenery.For(ExpeditionViewStage.Scenery(exp.Quest)) is not { } plan) return false;
        var corridor = d.Crawl.CurrentCorridor;
        int seed = exp.Seed ^ (exp.InRoom ? exp.RoomId : corridor.Id);
        if (uses3D)
        {
            var stage = ExpeditionViewStage.Instance;
            view = DungeonAtmosphere.Scene.For3D(plan.Region, seed, exp.Light, stage?.ViewPixels ?? 0f,
                (stage?.Marks(exp) ?? 1f) * (1f - (stage?.Void ?? 0f)));
            return view.Alpha > 0f;
        }

        var choice = exp.InRoom ? RegionSceneryArt.RoomChoice(plan, exp.Seed, d.Crawl.CurrentRoom)
            : RegionSceneryArt.CorridorChoice(plan, exp.Seed, corridor.Id);
        var texture = RegionSceneryArt.RoomTextureFor(choice?.FileName);
        if (texture == null) return false;
        float slide = d.SceneSlide;
        var crop = exp.InRoom ? new PanoramaCrop(0,0,1,1) : CorridorPanoramaLayout.Crop(texture.width,texture.height,
            CorridorPanoramaLayout.ViewProgress(exp.TileIndex,corridor.Tiles.Count,exp.HeadingRoomId != corridor.RoomB,slide),corridor.Tiles.Count);
        view = new DungeonAtmosphere.Scene(plan.Region, seed, exp.Light, crop,
            RegionSceneryArt.RoomAlpha(choice.FileName), choice.FileName);
        return true;
    }
}
