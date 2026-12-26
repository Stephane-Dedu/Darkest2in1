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
using DarkestDungeon3.Dd2; // woven
using DarkestDungeon3.Ui; // woven
using System.Collections.Generic; // woven
using System.Collections; // woven
using System.IO; // woven
using System.Linq; // woven
using System; // woven
using UnityEngine.InputSystem; // woven
using UnityEngine;

namespace DarkestDungeon3.Runtime;

internal sealed partial class Driver
{
    private void AdvanceWalk(int intent, float deltaTime, float carried = 0f)
    {
        _walkVelocity = 0f;
        if (intent > 0 && Crawl.IsBlocked)
        {
            StopWalking();
            intent = 0;
        }
        if (intent == 0 && _pace == 0f) return;
        bool forward = _pace != 0f ? (_pace > 0f) : (intent > 0);
        var hall = Crawl.CurrentCorridor;
        bool atDoor = Crawl.CanEnterDoor(forward ? Expedition.HeadingRoomId : hall.Other(Expedition.HeadingRoomId));
        float square = WalkingSquarePixels;
        float left = forward && Crawl.IsBlocked ? ((0f - WalkProgress) * square)
            : (atDoor ? ((0.5f - (forward ? WalkProgress : (0f - WalkProgress))) * square) : float.PositiveInfinity);
        _pace = CorridorSceneMotion.Pace(_pace, intent, WalkingPixelsPerSecond, left, deltaTime, carried);
        if (_pace == 0f)
        {
            if (left <= 0f) StopWalking();
            return;
        }
        float movement = CorridorSceneMotion.WalkingDelta(deltaTime, square, _pace);
        _walkVelocity = deltaTime > 0f ? (movement / deltaTime) : 0f;
        if (movement == 0f) return;
        forward = movement > 0f;
        float beforeProgress = WalkProgress;
        WalkProgress += movement;
        if (Mathf.Abs(WalkProgress) < 0.5f) return;
        if (atDoor)
        {
            WalkProgress = forward ? 0.5f : (-0.5f);
            _walkVelocity = (_pace = 0f);
            StopWalking();
            return;
        }
        float carry = WalkProgress - Mathf.Sign(WalkProgress);
        _continuousStep = true;
        bool moved;
        try { moved = TryStep(forward); }
        finally { _continuousStep = false; }
        if (Expedition == null)
        {
            WalkProgress = (_pace = 0f);
            StopWalking();
            return;
        }
        if (!moved)
        {
            WalkProgress = beforeProgress;
            _walkVelocity = (_pace = 0f);
            StopWalking();
            return;
        }
        WalkProgress = Expedition.InRoom ? 0f : carry;
        if (Expedition.InRoom) Dd1Audio.Play("/general/map/room_transition");
        if (_interruptsThisStep || IsWalking && Crawl.CurioHere != null)
        {
            _interruptsThisStep = false;
            StopWalking();
        }
        if (_routeTargetTile.corridor >= 0 && !Expedition.InRoom && Expedition.TileIndex == _routeTargetTile.tile)
            StopWalking();
    }
}
