using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Ui;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>Prepares campaign assets without opening or changing an estate.</summary>
internal static class CampaignAssets
{
    private static bool _requested, _queued, _wayAsked;
    private static float _since;
    private static string _error;
    private static Estate _selected;
    private static ExpeditionState _expedition;
    private static readonly List<string> Heroes = new();
    private static readonly QuestOffer OldRoad = new() { MapName = Core.Dungeon.PlotMap.Opening };

    public static void Begin(Estate estate = null, ExpeditionState expedition = null)
    {
        _requested = true;
        _since = Time.unscaledTime;
        _error = null;
        _selected = estate;
        _expedition = expedition;
        _wayAsked = false;
        ActorResources.RetryFailures();
    }

    public static CampaignLoadStatus Status =>
        new CampaignLoadStatus(Session.Current != null && _queued ? 1f
            : Math.Min(Session.LoadProgress, 0.99f), Art.PreparedImages, Art.RequestedImages, Art.ScreensRead,
            Art.ScreensAsked, Heroes.Count(ActorResources.IsFinished), Heroes.Count, Session.LoadStage,
            Session.LoadError ?? _error);

    public static void Update()
    {
        if (!_requested || _error != null) return;
        if (Session.Current == null)
        {
            if (Time.unscaledTime - _since > 90f) _error = "Campaign data is taking too long to load. Retry, or return to the main menu.";
            return;
        }
        try
        {
            var session = Session.Current;
            if (!_queued)
            {
                CampaignPanelSkin.Prepare();
                Art.PrepareTown(session.Dd1);
                _queued = true;
            }
            if (!_wayAsked)
            {
                _wayAsked = true;
                LoadingPage.Expect(_expedition != null ? _expedition.Quest : _selected?.OpeningRaidPending != false ? OldRoad : null);
            }
            if (_expedition != null) Art.PrepareExpeditionScreens(_selected, _expedition);
            else Art.PrepareHamletScreens(_selected);
            // Who can be hired depends on the DLC the player owns: nobody knows that yet while this is null.
            if (ActorResources.Has(RecruitClasses.Crusader) is { } ownsCrusader)
            {
                if (Heroes.Count == 0)
                    Heroes.AddRange(RecruitClasses.For(ownsCrusader,
                        ownsDuelist: ActorResources.Has(RecruitClasses.Duelist) == true,
                        ownsAbomination: ActorResources.Has(RecruitClasses.Abomination) == true)
                        .Where(id => !RecruitClasses.IsDd1Only(id)));
                foreach (string id in Heroes) Art.Portrait(id);
            }
            if (Status.Ready)
            {
                _requested = false;
                Plugin.Log.LogInfo($"[campaign assets] prepared {Art.PreparedImages} town pictures, {Art.ScreensAsked} panel pictures, {Heroes.Count} native heroes in {Time.unscaledTime - _since:0.00}s");
            }
            else if (Time.unscaledTime - _since > 90f)
                _error = "Campaign assets are taking too long to load. Retry, or return to the main menu.";
        }
        catch (Exception e)
        {
            _error = "Campaign assets could not load: " + e.Message;
            Plugin.Log.LogError("[campaign assets] " + e);
        }
    }
}
