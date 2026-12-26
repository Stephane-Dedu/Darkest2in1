using Assets.Code.Game; // woven
using Assets.Code.Inputs; // woven
using Assets.Code.Item; // woven
using Assets.Code.Library; // woven
using Assets.Code.Quirk; // woven
using Assets.Code.Utils; // woven
using DarkestDungeon3.Core.Campaign; // woven
using DarkestDungeon3.Core.Dd1; // woven
using DarkestDungeon3.Core.Dungeon; // woven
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
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

internal sealed partial class Driver
{
    private float PassageDuration => ExpeditionViewStage.Instance?.IsCrossing(Expedition) == true
        ? ExpeditionViewStage.Instance.ApproachTime : FadeSeconds;

    private int _doorTo=-1;
    private float _doorFrom;
    private Core.Expedition.Crawl _doorCrawl;
    internal bool DoorTransitioning => _doorTo>=0 && ReferenceEquals(_doorCrawl,Crawl);
    internal float DoorFade => !DoorTransitioning ? 0 : Mathf.Clamp01((Time.unscaledTime-_doorFrom)/PassageDuration);

    public bool EnterDoor(int roomId)
    {
        if (!DoorTransitioning)
        {
            var instance = ExpeditionViewStage.Instance;
            if ((object)instance == null || !instance.IsCrossing(Expedition))
            {
                Crawl crawl = Crawl;
                if (crawl != null && crawl.CanEnterDoor(roomId))
                {
                    ExpeditionViewStage.Instance?.BeginPassage(Expedition, Expedition.CorridorId, roomId, _pace);
                    StopWalking();
                    _pace = 0f;
                    _doorTo = roomId;
                    _doorFrom = Time.unscaledTime;
                    _doorCrawl = Crawl;
                    return true;
                }
            }
        }
        return true;
    }

    private bool UpdateDoorTransition()
    {
        if (!DoorTransitioning) { _doorTo=-1;_doorCrawl=null;return false; }
        if (!Crawl.CanEnterDoor(_doorTo)) { _doorTo=-1; ExpeditionViewStage.Instance?.CancelPassage(); return true; }
        if (DoorFade<1) return true;
        int target=_doorTo;_doorTo=-1;
        ExpeditionViewStage.Instance?.CrossThreshold(Expedition);
        var events=Crawl.EnterDoor(target);
        LastStepTime=-10;LastStepDir=0;WalkProgress=0;
        _wasInRoom=Expedition.InRoom;_fadeInFrom=Time.unscaledTime;
        Handle(events);
        return true;
    }
    public void Travel(int roomId)
    {
        if (!Crawl.CanNavigate || DoorTransitioning) return;
        // A different hallway arrives through the room fade. It has no previous
        // square to animate from, and must not add a second camera sweep.
        var before = (Expedition.RoomId, Expedition.CorridorId, Expedition.TileIndex);
        var events = Crawl.Travel(roomId);
        if (before != (Expedition.RoomId, Expedition.CorridorId, Expedition.TileIndex))
        {
            LastStepTime = -10f; LastStepDir = 0;
            WalkProgress = 0;
            _wasInRoom = Expedition.InRoom; _fadeInFrom = Time.unscaledTime;
        }
        Handle(events);
    }

    public void Step(bool forward) => TryStep(forward);

    private bool TryStep(bool forward)
    {
        if (!Crawl.CanNavigate || DoorTransitioning) return false;
        // A second button step would reset the easing from a new square and
        // teleport the ground underneath the feet. Held movement owns its carry.
        if (!_continuousStep && Time.unscaledTime-LastStepTime < SecondsPerSquare) return false;
        if (Crawl.IsBlocked && !forward && Crawl.CurrentTile?.Content == Core.Dungeon.HallContent.Battle) return false;
        var before = (Expedition.RoomId, Expedition.CorridorId, Expedition.TileIndex);
        var events = Crawl.Step(forward);
        bool moved = before != (Expedition.RoomId, Expedition.CorridorId, Expedition.TileIndex);
        if (moved)
        {
            if (Expedition.InRoom)
            {
                LastStepTime = -10f; LastStepDir = 0;
                WalkProgress = 0;
                _wasInRoom = true; _fadeInFrom = Time.unscaledTime;
            }
            else MarkStep(forward ? +1 : -1);
        }
        Handle(events);
        return moved;
    }

    private void MarkStep(int dir)
    {
        LastStepDir = dir;
        if (!_continuousStep) CaptureStepDuration(dir);
        // Held-key walking scrolls continuously (WalkProgress); only discrete steps get the slide animation.
        LastStepTime = _continuousStep ? -10f : Time.unscaledTime;
    }
}
