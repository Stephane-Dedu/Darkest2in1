using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;
using Xunit;

namespace DarkestDungeon3.Ui.Tests;

public class ContinuousWalkTests
{
    private sealed class Party : IParty
    {
        public IReadOnlyList<string> Alive => new[] { "hero" };
        public float HpFraction(string id) => 1;
        public void Damage(string id, float amount, string cause) { }
        public void Heal(string id, float amount) { }
        public void AddStress(string id, int amount, string cause) { }
        public void AddStress(string id, float amount, string cause) { }
        public string AddDd1Quirk(string id, string quirk, DarkestDungeon3.Core.Rng rng) => quirk;
        public string PurgeNegative(string id) => null;
        public string CureDisease(string id) => null;
    }

    private static Driver Ready(int count, int width = 4096, int height = 768, float leg = 102.6f)
    {
        var hall = new Corridor { Id = 0, RoomA = 0, RoomB = 1 };
        for (int i = 0; i < count; i++) hall.Tiles.Add(new HallTile { Index = i, Visited = true });
        var state = new ExpeditionState { Started = true, Seed = 42, RoomId = -1, CorridorId = 0,
            TileIndex = 2, HeadingRoomId = 1, Party = { "hero" },
            Quest = new QuestOffer { Dungeon = "crypts", Type = "explore", Difficulty = 1 },
            Map = new DungeonMap { Rooms = { new Room { Id = 0, Visited = true, CorridorIds = { 0 } }, new Room { Id = 1, CorridorIds = { 0 } } },
                Corridors = { hall } } };
        return new Driver { SceneryWidth = width, SceneryHeight = height, ProjectedLegPixels = leg,
            Crawl = new Crawl(state, CrawlRules.FromDd1(Dd1Campaign.Load(Dd1TestInstall.Find()).Rules), new Party()) };
    }

    private static float Camera(Driver driver) => CorridorSceneMotion.Camera(driver.SceneryWidth, driver.SceneryHeight,
        driver.Expedition.TileIndex, driver.Crawl.CurrentCorridor.Tiles.Count, false,
        driver.StepSlide);

    [Theory]
    [InlineData(6,4096,768,154.1f,true)]
    [InlineData(6,4096,768,201.6f,true)]
    [InlineData(12,4096,768,154.1f,true)]
    [InlineData(6,0,0,154.1f,true)]
    [InlineData(6,4096,768,154.1f,false)]
    public void FirstButtonStepCannotRushFasterThanTheAcceptedSteadyWalk(int count,int width,int height,float leg,bool forward)
    {
        var d=Ready(count,width,height,leg);Time.unscaledTime=100;
        float before=Camera(d);d.Step(forward);
        Assert.InRange(Math.Abs(Camera(d)-before),0,.001f);
        float duration=d.StepAnimationSeconds,previous=Camera(d),max=0;
        int frames=(int)Math.Ceiling(duration*120);
        for(int i=1;i<=frames;i++)
        {
            float dt=duration/frames;Time.unscaledTime=100+i*dt;
            float next=Camera(d);max=Math.Max(max,Math.Abs(next-previous)/dt);previous=next;
        }
        float limit=CorridorSceneMotion.WalkingSpeedForLeg(leg)*(forward ? 1 : .5f);
        Assert.True(max<=limit+1,$"The opening button step peaks at {max:0.0}px/s, above the normal {limit:0.0}px/s walk.");
        float square=CorridorSceneMotion.PropOffset(width,height,count,1,0);
        Assert.InRange(Math.Abs(Math.Abs(Camera(d)-before)-square),0,.02f);
    }

    [Fact]
    public void ButtonPanKeepsItsCapturedDurationAndRejectsInputUntilItFinishes()
    {
        var d=Ready(6,leg:55f);Time.unscaledTime=100;d.Step(true);
        float duration=d.StepAnimationSeconds;Assert.True(duration>1.2f);
        int tile=d.Expedition.TileIndex;
        d.ProjectedLegPixels=201.6f; // A late model/scale update cannot retime an active pan.
        Time.unscaledTime=101.21f;d.Step(true);
        Assert.Equal(tile,d.Expedition.TileIndex);Assert.Equal(duration,d.StepAnimationSeconds);
        Time.unscaledTime=100+duration+.01f;d.Step(true);
        Assert.Equal(tile+1,d.Expedition.TileIndex);
        Assert.True(d.StepAnimationSeconds<duration);
    }

    // The hall's own floor movement drives the legs: how fast the ground goes by, and how often a foot lands.
    private static (float Speed, float Steps) Replay(Driver driver, bool forward = true, float dt = 1f / 60, int frames = 72)
    {
        Time.unscaledTime = 100;
        var gait = new HumanoidGait();
        float first = Camera(driver), prior = first, phase = .2f, turned = 0;
        for (int frame = 0; frame < frames; frame++)
        {
            Time.unscaledTime += dt;
            driver.AdvanceHeldTick(forward, dt);
            float camera = Camera(driver), legs = (camera - prior) / driver.ProjectedLegPixels;
            float turn = legs / gait.StrideLength(legs / dt);
            phase = HumanoidWalk.Wrap(phase + turn);
            turned += Math.Abs(turn);
            prior = camera;
        }
        return ((prior - first) / (frames * dt), 2 * turned / (frames * dt));
    }

    [Theory]
    [InlineData(6, 4096, 768)]
    [InlineData(12, 4096, 768)]
    [InlineData(20, 4096, 768)]
    [InlineData(6, 0, 0)]
    public void TheGroundGoesByAtOneSpeedInEveryHall(int count, int width, int height)
    {
        var driver = Ready(count, width, height, 154.1f);
        Replay(driver, frames: 40);
        Assert.InRange(Replay(driver, frames: 40).Speed, .99f * CorridorSceneMotion.WalkingSpeedForLeg(154.1f),
            1.01f * CorridorSceneMotion.WalkingSpeedForLeg(154.1f));
    }

    [Theory]
    [InlineData(55f)]
    [InlineData(102.6f)]
    [InlineData(154.1f)]
    [InlineData(201.6f)]
    public void EveryRigTakesTheStepsOfARunNotAShuffle(float leg)
    {
        var driver = Ready(20, leg: leg);
        Replay(driver, frames: 40);
        Assert.InRange(Replay(driver, frames: 40).Steps, 2.2f, 3.2f);
    }

    [Theory]
    [InlineData(4096, 768)]
    [InlineData(0, 0)]
    public void ARenderStallCannotTeleportTheFloor(int width, int height)
    {
        var driver = Ready(6, width, height, 154.1f);
        Time.unscaledTime = 100;
        Replay(driver, frames: 40);
        float before = Camera(driver);
        Time.unscaledTime += .8f;
        driver.AdvanceHeldTick(true, .8f);
        Assert.InRange(Camera(driver) - before, 0, .11f * CorridorSceneMotion.WalkingSpeedForLeg(154.1f));
    }

    [Fact]
    public void ThePartyBacksUpMoreSlowlyThanItAdvances()
    {
        var driver = Ready(12, leg: 154.1f);
        driver.Expedition.TileIndex = 9;
        Replay(driver, forward: false, frames: 40);
        float limit = CorridorSceneMotion.WalkingSpeedForLeg(154.1f);
        Assert.InRange(Replay(driver, forward: false, frames: 40).Speed, -.41f * limit, -.39f * limit);
    }

    [Fact]
    public void TheFrameRateDoesNotChangeTheWay()
    {
        var slow = Replay(Ready(20), dt: 1f / 30, frames: 45);
        var fast = Replay(Ready(20), dt: 1f / 144, frames: 216);
        Assert.InRange(Math.Abs(slow.Speed / fast.Speed - 1), 0, .03f);
    }

    [Fact]
    public void ThePartyGathersPaceAndRunsOutWhenTheKeyIsLetGo()
    {
        var driver = Ready(20, leg: 154.1f); Time.unscaledTime = 100;
        const float dt = 1f / 60;
        driver.AdvanceHeldTick(true, dt);
        float first = driver.Pace;
        for (int i = 0; i < 60; i++) driver.AdvanceHeldTick(true, dt);
        Assert.InRange(first, 1, .2f * driver.Pace);
        float before = Camera(driver);
        driver.ReleaseTick(dt);
        Assert.True(driver.Pace > 0 && Camera(driver) > before);
        for (int i = 0; i < 60; i++) driver.ReleaseTick(dt);
        Assert.Equal(0, driver.Pace);
    }

    [Fact]
    public void CrossingASquareKeepsTheExactWay()
    {
        var driver = Ready(12, leg: 154.1f); Time.unscaledTime = 100;
        const float dt = 1f / 60;
        for (int i = 0; i < 60; i++) driver.AdvanceHeldTick(true, dt);
        int crossed = 0;
        for (int i = 0; i < 90; i++)
        {
            int tile = driver.Expedition.TileIndex;
            float before = Camera(driver);
            driver.AdvanceHeldTick(true, dt);
            if (driver.Expedition.TileIndex != tile) crossed++;
            Assert.InRange(driver.WalkProgress, -.5f, .5f);
            Assert.InRange(Camera(driver) - before, driver.Pace * dt - .01f, driver.Pace * dt + .01f);
        }
        Assert.True(crossed > 1);
    }

    [Fact]
    public void TheWalkEasesToItsStopAtTheGateAndGoesNoFurther()
    {
        var driver = Ready(6, leg: 154.1f); Time.unscaledTime = 100;
        const float dt = 1f / 60;
        float full = CorridorSceneMotion.WalkingSpeedForLeg(154.1f), last = full;
        int frames = 0;
        for (; frames < 600 && !(driver.Expedition.TileIndex == 5 && driver.WalkProgress >= .5f); frames++)
        {
            driver.AdvanceHeldTick(true, dt);
            if (driver.Pace > 0) last = driver.Pace;
        }
        Assert.InRange(frames, 10, 400);
        Assert.InRange(last, 1, .5f * full);
        Assert.False(driver.Expedition.InRoom);
        float atGate = Camera(driver);
        driver.AdvanceHeldTick(true, dt);
        Assert.Equal(atGate, Camera(driver));
        Assert.False(driver.Expedition.InRoom);
    }
}
