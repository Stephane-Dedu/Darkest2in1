using System.Collections.Generic;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>DD1's balloons in the Hamlet: beside the roster while the town lies open, beside the recruits on the stagecoach's page.</summary>
internal sealed partial class HamletUi
{
    private void DrawTalk(bool eventOpen)
    {
        if (Event.current.type != EventType.Repaint) return;
        bool coach = _panel == Panel.StageCoach;
        IReadOnlyList<HeroRecord> speakers = coach ? E.Recruits : RosterColumn.Seen(E);
        bool free = (coach || _panel == Panel.Town) && !eventOpen && !UiRoot.ModalOpen && !HeroSheet.RealmOpen && !_regionsOpen && !_exchangeOpen
            && !_recruitSheet && !Drag.Active && !Ancestor.Speaking;
        HamletTalk.Tick(speakers, E.Week, coach, free);
        DrawBalloon(speakers, coach);
    }

    /// <summary>The balloon of whoever speaks, beside them in their list.</summary>
    internal static void DrawBalloon(IReadOnlyList<HeroRecord> speakers, bool coach = false)
    {
        if (HamletTalk.Now is not { } speech) return;
        int row = -1;
        for (int i = 0; i < speakers.Count && row < 0; i++)
            if (speakers[i].Id == speech.Hero) row = i;
        if (row < 0) return;        // hired, sent away or scrolled out of sight
        var mouth = coach ? new Vector2(950f, 182f + row * 100f + 42f) : new Vector2(RosterColumn.X - 6f, RosterColumn.FirstY + row * RosterColumn.Spacing + 52f);
        Balloon.DrawBeside(mouth, speech.Line, HamletTalk.Letters, speech.Mood switch
        {
            SpeechMood.Afflicted => Balloon.Mood.Afflicted, SpeechMood.Heroic => Balloon.Mood.Heroic, _ => Balloon.Mood.Plain,
        }, 1f, HamletTalk.Shown);
    }
}
