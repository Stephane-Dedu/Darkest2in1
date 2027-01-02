using System.Collections.Generic;
using Assets.Code.Combat;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2's close-up of a skill. From one picture to the next whoever strikes and whoever is struck stand seven units nearer, drawn by a camera of
/// their own over everything else, and all others stand in the dark. After a second they go home, while the camera goes back to the row.
/// Here is who stands there, and how much of their way home is left.
/// </summary>
internal static class FightCloseUp
{
    private const float Half = .75f;               // of a man's width
    private const float Nearer = .5f;              // less than that is no close-up of this kind: a death by poison is filmed where they stand
    private const float Large = 1.85f;             // whoever is no taller at rest is filmed as DD2 does it, whatever they do
    private const float Looks = .1f, Follows = 5f; // how often a large one is looked at while it moves, and how fast the camera learns of it
    private const float Dims = .94f, Lifts = .22f; // what the others lose of their light, and what DD2's extra lamp adds to those who are in it

    /// <summary>A fighter's place in the row, and in the close-up.</summary>
    internal sealed class Way
    {
        public Vector3 Row, Near;
        public bool Goes;
        internal bool In, Known;

        // How far a foe with a body of DD2's own reaches from its feet: at rest, at most since the cut, and what the camera knows of that.
        internal Mesh Body;
        internal Vector3[] Rest, Most, Reaches;
        internal float Looked;
    }

    private static readonly Dictionary<CombatActorBhv, Way> Ways = new();

    /// <summary>1 while they stand there, falling to 0 on their way home.</summary>
    internal static float Share { get; private set; }

    /// <summary>The left edge of whoever of them stands farthest to the left, at the height of a breast.</summary>
    internal static Vector3? Leftmost { get; private set; }

    /// <summary>DD2's own camera for them, or null while it is off: whoever stands there is hidden from the fight's other camera by everybody it draws.</summary>
    internal static Camera Lens { get; private set; }
    internal static int Layer { get; private set; } = -1;

    internal static bool Holds(CombatActorBhv fighter) => fighter != null && fighter.gameObject.activeInHierarchy && fighter.ZoomInState != CombatActorBhv.ZoomInType.None;

    /// <summary>Once DD2 has moved everybody, before its camera is looked at.</summary>
    internal static void Tick()
    {
        float share = 0f;
        Leftmost = null;
        bool measures = Dd2Combat.CoverAlpha <= 0f;         // one of them a frame, once they are seen standing there
        foreach (var fighter in Dd2Figures.Fighting)
        {
            if (fighter == null) continue;
            var at = fighter.transform.position;
            if (!Ways.TryGetValue(fighter, out var way)) Ways[fighter] = way = new Way { Row = at, Near = at };
            if (fighter.ZoomInState == CombatActorBhv.ZoomInType.None)
            {
                // Who has just been let go of keeps both places for a moment: of the dead a figure may still be on its way home.
                if (!way.In) (way.Row, way.Near) = (at, at);
                (way.In, way.Goes) = (false, false);
                if (measures && !way.Known) (way.Known, measures) = (true, !Measures(fighter, way));
                continue;
            }
            Watch(fighter, way);
            if (!way.In || (at - way.Row).sqrMagnitude > (way.Near - way.Row).sqrMagnitude) way.Near = at;
            way.In = true;
            float far = Vector3.Distance(way.Near, way.Row);
            if (!(way.Goes = far > Nearer)) continue;
            share = Mathf.Max(share, Vector3.Distance(at, way.Row) / far);
            var edge = at + new Vector3(-Half, 1f, 0f);
            if (Leftmost is not { } left || edge.x < left.x) Leftmost = edge;
        }
        Share = Mathf.Clamp01(share);
        if (Share > 0f) return;
        foreach (var one in Ways)
            if (!Holds(one.Key)) one.Value.Goes = false;            // the dead of this close-up
    }

    private static bool Measures(CombatActorBhv fighter, Way way)
    {
        if (fighter.ActorInstance == null || fighter.ActorInstance.TeamIndex == BattleTeams.HERO_TEAM_INDEX || Girth.Body(fighter) is not { } body || body == way.Body) return false;
        (way.Body, way.Rest) = (body, Girth.Measure(fighter));
        return true;
    }

    // A cannon that is hit throws up its barrel, a giant swings his arms: the camera makes room for that too, at once where they stand so from the first picture on.
    private static void Watch(CombatActorBhv fighter, Way way)
    {
        float now = Time.unscaledTime;
        if (!way.In) Measures(fighter, way);
        if (way.Rest == null || way.Rest[0].y < Large) { way.Reaches = null; return; }
        if (!way.In) (way.Most, way.Looked) = (Girth.Larger(way.Rest, Girth.Measure(fighter)), now);
        else if (now - way.Looked > Looks) (way.Most, way.Looked) = (Girth.Larger(way.Most, Girth.Measure(fighter)), now);
        if (!way.In || way.Reaches == null) { way.Reaches = way.Most; return; }
        if (way.Reaches == way.Most) return;
        var learnt = new Vector3[way.Most.Length];
        for (int i = 0; i < learnt.Length; i++) learnt[i] = Vector3.MoveTowards(way.Reaches[i], way.Most[i], Follows * Time.unscaledDeltaTime);
        way.Reaches = learnt;
    }

    /// <summary>The foes in it with a body of DD2's own, also one who has just died there: where they stand, and how far they reach from there (<see cref="Girth"/>).</summary>
    internal static IEnumerable<(Vector3 Feet, Vector3[] Reaches)> Bodies()
    {
        foreach (var one in Ways)
            if (one.Value is { Goes: true, Reaches: { } reaches } way)
                yield return (Holds(one.Key) ? one.Key.transform.position : Vector3.Lerp(way.Row, way.Near, Share), reaches);
    }

    /// <summary>How far this one stands there from the next before it, towards the heroes. Two of one rank each stand one unit apart.</summary>
    internal static float Room(CombatActorBhv fighter)
    {
        if (Of(fighter) is not { } own) return 1f;
        float room = float.MaxValue;
        foreach (var one in Ways)
        {
            float apart = own.Near.x - one.Value.Near.x;
            if (one.Value.Goes && one.Key != null && apart > .2f) room = Mathf.Min(room, apart);
        }
        return room == float.MaxValue ? 1f : room;
    }

    internal static Way Of(CombatActorBhv fighter) => fighter != null && Ways.TryGetValue(fighter, out var way) ? way : null;

    /// <summary>What a figure has of its light: those outside the close-up hardly any, those in it a little more.</summary>
    internal static float Light(bool inIt) => inIt ? 1f + Lifts * Share : 1f - Dims * Share;

    /// <summary>Which cameras DD2 has on now.</summary>
    internal static void Look(Camera[] cameras, int count)
    {
        if (Layer < 0) Layer = LayerMask.NameToLayer("Foreground");
        Lens = null;
        for (int i = 0; i < count && Lens == null; i++)
            if (Layer >= 0 && cameras[i].targetTexture == null && cameras[i].cullingMask == 1 << Layer) Lens = cameras[i];
    }

    internal static void End()
    {
        Ways.Clear();
        Share = 0f;
        (Lens, Leftmost) = (null, null);
    }
}
