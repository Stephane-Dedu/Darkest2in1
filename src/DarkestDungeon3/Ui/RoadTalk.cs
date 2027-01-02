using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>DD1's balloon over whoever has the word (<see cref="Talk"/>): on the road, at the fire and in a fight.</summary>
internal static class RoadTalk
{
    private const float TalkSize = 1.12f, FlatHead = 300f;
    private static readonly Vector2 FromTheMouth = new(16f, -26f);
    private static Driver D => Driver.Instance;
    private static Vector2 _mouth;
    private static int _drawnIn = -9;

    /// <summary>Somebody new may speak: the party can be seen and nothing waits for the player's answer.</summary>
    internal static bool MayTalk(Driver driver, ExpeditionState exp)
    {
        if (UiRoot.ModalOpen || driver.FadeAlpha > 0f || ResolveMoments.Next != null || Ancestor.Speaking && !driver.Tempted) return false;
        var view = ExpeditionViewStage.Instance;
        return view == null || !view.IsCrossing(exp) && view.Shade <= 0f;
    }

    public static void Draw(ExpeditionState exp, bool partyInScene)
    {
        if (Event.current.type == EventType.Repaint && Talk.Now is { } speech && OnTheRoad(exp, speech.Hero, partyInScene) is { } head)
            DrawSpeech(speech, head);
    }

    public static void DrawInFight()
    {
        if (Event.current.type != EventType.Repaint || Talk.Now is not { } speech || D.Expedition is not { } exp) return;
        // Until the fight shows through it is the stage's hero who stands there.
        var head = Dd2Combat.CoverAlpha > .5f ? null : FightTalk.Head(D.Party.Guid(speech.Hero));
        if ((head ?? OnTheRoad(exp, speech.Hero, partyInScene: false)) is { } at) DrawSpeech(speech, at);
    }

    /// <summary>Where the road's page shows a hero's head.</summary>
    private static Vector2? OnTheRoad(ExpeditionState exp, string hero, bool partyInScene)
    {
        int rank = CrawlUi.Rank(hero);
        if (rank < 0 || rank > 3) return null;
        var stage = HeroStage.Instance;
        if (stage != null && stage.Head(D.Party.Guid(hero)) is { } head)
            return partyInScene ? ExpeditionViewStage.Instance?.OnThePage(head) : stage.OnThePage(head);
        return new Vector2(HeroFormation.X(rank, ExpeditionViewStage.Seated(exp)), CrawlUi.Feet - FlatHead);
    }

    private static void DrawSpeech(Speech speech, Vector2 head)
    {
        var mood = speech.Mood switch
        {
            SpeechMood.Afflicted => Balloon.Mood.Afflicted, SpeechMood.Heroic => Balloon.Mood.Heroic, _ => Balloon.Mood.Plain,
        };
        // All of it stays on the page.
        var room = Balloon.Around(Vector2.zero, TalkSize);
        var mouth = new Vector2(Mathf.Clamp(head.x + FromTheMouth.x, 10f - room.xMin, Gui.W - 10f - room.xMax), Mathf.Max(head.y + FromTheMouth.y, 60f - room.yMin));
        Balloon.Draw(mouth, speech.Line, Talk.Letters, mood, TalkSize, Talk.Shown);
        (_mouth, _drawnIn) = (mouth, Time.frameCount);
        if (speech.Deed == null) return;
        room = Balloon.Around(mouth, TalkSize);
        var colour = Balloon.Ink(mood);
        ExpeditionSkin.OutlinedHeading(new Rect(room.x - 60f, room.y - 28f, room.width + 120f, 32f), speech.Deed, 25f,
            new Color(colour.r, colour.g, colour.b, Talk.Shown * GUI.color.a), TextAnchor.MiddleCenter);
    }

    /// <summary>Where a sign can be read while somebody speaks: as it stands, or under the balloon and beside its tail.</summary>
    internal static Rect ClearOf(Rect sign)
    {
        if (Time.frameCount - _drawnIn > 1) return sign;
        var balloon = Balloon.Body(_mouth, TalkSize);
        if (!balloon.Overlaps(sign)) return sign;
        float beside = _mouth.x + 12f;
        var free = new Vector2(sign.xMax < beside - 36f ? sign.x : Mathf.Max(sign.x, beside), balloon.yMax + 4f);
        return new Rect(Vector2.Lerp(sign.position, free, Talk.Shown), sign.size);
    }

    /// <summary>A click or a key has the next one speak.</summary>
    public static void Hurry()
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown && !(e.type == EventType.KeyDown && e.keyCode is KeyCode.Space or KeyCode.Return or KeyCode.Escape)) return;
        Talk.Hurry();
        e.Use();
    }
}
