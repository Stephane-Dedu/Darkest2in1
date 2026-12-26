using System; // woven
using System.Collections.Generic; // woven
using System.Linq; // woven
using DarkestDungeon3.Core.Expedition; // woven

namespace DarkestDungeon3.Core.Dungeon;

public static class GatePassage
{
    private const float RoomAhead = 9.7f, RoomBehind = 10.2f, HallAhead = 12.4f, HallBehind = 7f;
    public const float WallHalf = 2.5f;
    private const float Sprint = 10.5f, Push = 26f, TurnSeconds = 0.14f;
    public const float ArriveSeconds = 1f;
    private const float StandSeconds = 0.95f, HallRunIn = 5f, RoomRunIn = 4.6f;
    public const float HoldSeconds = 0.05f;
    private const float Lag = 0.085f;

    public static int WayBack(ExpeditionState exp)
    {
        if (exp?.Map == null || !exp.InRoom) return -1;
        if (!exp.Map.Room(exp.RoomId).CorridorIds.Contains(exp.CameFromCorridorId)) return -1;
        return exp.CameFromCorridorId;
    }

    public static List<int> WaysOn(ExpeditionState exp)
    {
        if (exp?.Map == null || !exp.InRoom) return new List<int>();
        var room = exp.Map.Room(exp.RoomId);
        int back = WayBack(exp);
        return room.CorridorIds.Where(id => id != back).OrderBy(Turn).ThenBy(id => id).ToList();
        double Turn(int id)
        {
            var to = exp.Map.Room(exp.Map.Corridor(id).Other(room.Id));
            double turn = Math.Atan2(to.X - room.X, room.Y - to.Y);
            if (!(turn < -1E-06)) return turn;
            return turn + Math.PI * 2.0;
        }
    }

    public static bool Stands(ExpeditionState exp, bool ahead)
    {
        if (exp != null)
        {
            if (exp.InRoom)
            {
                if (!ahead) return WayBack(exp) >= 0;
                return WaysOn(exp).Count > 0;
            }
            return true;
        }
        return false;
    }

    public static bool Ahead(ExpeditionState exp, int corridor, int room) =>
        exp.InRoom ? corridor != WayBack(exp) : room == exp.HeadingRoomId;

    public static string Compass(Room from, Room to)
    {
        string obj = to.Y < from.Y ? "north" : (to.Y > from.Y ? "south" : "");
        string ew = to.X < from.X ? "west" : (to.X > from.X ? "east" : "");
        return obj + ew;
    }

    public static float X(ExpeditionViewPack.Scene scene, int squares, bool ahead)
    {
        if (!scene.IsHall) return scene.Start + (ahead ? RoomAhead : (-RoomBehind));
        if (!ahead) return scene.ViewX(0, squares, reverse: false, 360f) - 7f;
        return scene.ViewX(squares - 1, squares, reverse: false, -360f) + HallAhead;
    }

    public static float Cover(bool hall, bool ahead) => !hall || ahead ? 0.7f : 0.4f;
    public static float LeaveSeconds(float way) => 0.55f + 0.05f * Math.Abs(way);

    public static (float View, float Party) Leave(float seconds, float way, float lead, float pace)
    {
        float t = Math.Max(0f, seconds);
        float whole = LeaveSeconds(way);
        float part = Math.Min(1f, t / whole);
        float item = lead * (1f - Ease(t / 0.35f)) + way * (float)Math.Pow(part, 2.4);
        float run = way < 0f ? Math.Max(0f, t - TurnSeconds) : t;
        float from = way < 0f ? 0f : Math.Max(0f, Math.Min(Sprint, pace));
        float gain = Math.Min(run, (Sprint - from) / 26f);
        float party = from * gain + 26f * gain * gain / 2f + Sprint * (run - gain);
        return (View: item, Party: way < 0f ? (0f - party) : party);
    }

    public static (float View, float Party) Arrive(float seconds, float way, bool hall)
    {
        float left = 1f - Math.Max(0f, Math.Min(1f, seconds / 1f));
        float run = 1f - Math.Max(0f, Math.Min(1f, seconds / StandSeconds));
        return (View: (0f - (way - Cover(hall, ahead: false))) * left * left * left,
            Party: (0f - (hall ? 5f : RoomRunIn)) * run * run);
    }

    public static float ArrivingPace(float seconds, bool hall)
    {
        float run = 1f - Math.Max(0f, Math.Min(1f, seconds / StandSeconds));
        if (!(seconds < 0f)) return 2f * (hall ? 5f : RoomRunIn) * run / StandSeconds;
        return 0f;
    }

    public static float TurnedBack(float seconds, float way) => way < 0f ? Ease(seconds / 0.21000001f) : 0f;

    public static float Marks(float leaving, float arriving) =>
        arriving >= 0f ? Ease((arriving - 0.62f) / 0.3f) : 1f - Ease(leaving / 0.2f);

    public static float Follow(float lead, float step, float seconds)
    {
        if (float.IsNaN(step) || Math.Abs(step) > 2f || float.IsNaN(lead)) return 0f;
        lead = (lead - step) * (float)Math.Exp((0f - Math.Max(0f, seconds)) / Lag);
        if (!(Math.Abs(lead) < 0.01f)) return lead;
        return 0f;
    }

    private static float Ease(float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        return t * t * (3f - 2f * t);
    }
}
