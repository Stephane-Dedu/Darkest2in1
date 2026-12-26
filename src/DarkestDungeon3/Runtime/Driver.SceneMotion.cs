using Assets.Code.Game; // woven
using Assets.Code.Inputs; // woven
using Assets.Code.Item; // woven
using Assets.Code.Library; // woven
using Assets.Code.Quirk; // woven
using Assets.Code.Utils; // woven
using DarkestDungeon3.Core.Campaign; // woven
using DarkestDungeon3.Core.Dd1; // woven
using DarkestDungeon3.Core.Expedition; // woven
using DarkestDungeon3.Core.Presentation; // woven
using DarkestDungeon3.Core; // woven
using DarkestDungeon3.Ui; // woven
using System.Collections.Generic; // woven
using System.Collections; // woven
using System.IO; // woven
using System.Linq; // woven
using System; // woven
using UnityEngine.InputSystem; // woven
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

internal sealed partial class Driver
{
    private readonly CorridorSceneMotion _sceneMotion = new();

    private float _heardAt, _stoodAt;
    private int _footfall;
    private static readonly System.Random StepNoise = new();
    public float SceneSlide => StepSlide;
    public double SceneTravel => _sceneMotion.Travel;

    private float WalkingPixelsPerSecond
    {
        get
        {
            if (!Plugin.HeroModels.Value) return 640f;
            return HeroStage.Instance?.WalkingSpeedLimit ?? 640f;
        }
    }
    private float WalkingSquarePixels
    {
        get
        {
            var (texture, _) = CorridorPainting();
            return CorridorSceneMotion.PropOffset(texture != null ? texture.width : 0, texture != null ? texture.height : 0,
                Crawl.CurrentCorridor.Tiles.Count, 1, 0);
        }
    }

    private (Texture2D Texture, string Art) CorridorPainting()
    {
        var corridor = Crawl.CurrentCorridor;
        var plan = RegionalScenery.For(Expedition.Quest.Dungeon);
        var choice = plan != null ? RegionSceneryArt.CorridorChoice(plan, Expedition.Seed, corridor.Id) : null;
        var texture = RegionSceneryArt.RoomAlpha(choice?.FileName) >= .999f
            ? RegionSceneryArt.RoomTextureFor(choice?.FileName) : null;
        return (texture, texture != null ? choice.FileName : null);
    }

    private void Footsteps()
    {
        for (_footfall = HeroStage.Recent(_footfall); _footfall < HeroStage.FootfallCount; _footfall++)
        {
            if (Phase == Phase.Crawling && !(Time.unscaledTime < _nextFootstep))
            {
                var tuple = HeroStage.Footfall(_footfall);
                float x = tuple.X;
                float force = tuple.Force;
                float level = Mathf.Lerp(0.27f, 0.25f, force) * (0.75f + 0.5f * (float)StepNoise.NextDouble());
                Dd1Audio.Play("/general/party/hero_step", null, level, (x - 960f) / 960f * 0.35f);
                _heardAt = Time.unscaledTime;
                _nextFootstep = _heardAt + 0.04f;
            }
        }
        float speed = Phase == Phase.Crawling && Time.unscaledDeltaTime > 0f
            ? (Mathf.Abs(HeroStage.WalkDistancePixels) / Time.unscaledDeltaTime) : 0f;
        if (speed < 60f) _stoodAt = Time.unscaledTime;
        if (!(Time.unscaledTime < _nextFootstep) && !(Time.unscaledTime - Mathf.Max(_heardAt, _stoodAt) < 0.5f))
        {
            Dd1Audio.Play("/general/party/hero_step");
            _nextFootstep = Time.unscaledTime + (speed < WalkingPixelsPerSecond * 0.6f ? 0.6f : 0.35f);
        }
    }

    private void UpdateSceneMotion()
    {
        if (Phase != Phase.Crawling || Expedition == null || Expedition.InRoom || Expedition.Camp != null || Crawl == null)
        { _sceneMotion.Reset(); return; }
        var corridor = Crawl.CurrentCorridor;
        var hall = Ui.CrawlUi.PreviewCurio == null ? ExpeditionViewStage.Instance?.ActiveHall(Expedition) : null;
        bool reverse = Expedition.HeadingRoomId != corridor.RoomB;
        int count = corridor.Tiles.Count;
        int width = 0, height = 0;
        string art;
        float camera;
        if (hall != null)
        {
            art = hall.File;
            camera = hall.TravelPixels(Expedition.TileIndex, count, reverse, SceneSlide);
        }
        else
        {
            var (texture, painting) = CorridorPainting();
            art = painting;
            width = texture != null ? texture.width : 0;
            height = texture != null ? texture.height : 0;
            camera = CorridorSceneMotion.Camera(width, height, Expedition.TileIndex, count, reverse, SceneSlide);
        }
        // A view switch starts a fresh camera baseline for the same walk.
        float distance = _sceneMotion.Sample(Expedition.Seed,corridor.Id,Expedition.HeadingRoomId,
            art,width,height,camera);
        HeroStage.WalkDistancePixels = distance;
        // Exported native clips also follow distance, rather than a separate held-key clock.
        HeroStage.WalkSpeed = Time.unscaledDeltaTime > 0 ? distance / (100 * Time.unscaledDeltaTime) : 0;
    }
}
