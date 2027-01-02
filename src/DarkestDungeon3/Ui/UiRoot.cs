using Assets.Code.Game;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>Draws whichever screen the current phase needs, and the way in from DD2's main menu.</summary>
internal sealed class UiRoot : MonoBehaviour
{
    private static bool _modal;

    /// <summary>A scroll, a sheet or a question waits for its answer (keys shouldn't walk the party).</summary>
    public static bool ModalOpen { get => _modal || AskBox.Open || HelpPage.Open || PauseMenu.Up; set => _modal = value; }

    private readonly HamletUi _hamlet = new();
    private readonly EmbarkUi _embark = new();
    private readonly CrawlUi _crawl = new();
    private bool _embarking;

    private const string TheWayHome = "the way to the Hamlet";
    private static readonly PageTurn PageTurn = new();
    private string _page;

    /// <summary>The town is still being made, or its loading page is still up.</summary>
    internal static bool TownLoads { get; private set; } = true;

    /// <summary>For the speed report: which of the town's pages is open.</summary>
    internal static string TownPage { get; private set; }

    private void Awake()
    {
        // Every page is drawn by rectangles: without the layout pass Unity runs its code once a frame instead of twice.
        useGUILayout = false;
        gameObject.AddComponent<CampaignMenu>();
        EmbarkUi.TurnPage = Turn;
        Drag.PickedUp = ButtonSounds.PickedUp;
    }

    /// <summary>Leave this page for the next through black: the change happens in the dark.</summary>
    internal static void Turn(System.Action change) => PageTurn.To(change);

    private void Update()
    {
        PageTurn.Advance(Time.unscaledDeltaTime);
        LetLoadingPagesGo();
        bool free = !PageTakesEscape && !AskBox.Open && !HelpPage.Open && !Drag.Active && !PageTurn.Leaving && !CinematicPlayer.Active;
        PauseMenu.Update(free && _wasFree);         // the press that has just closed something has done its work
        _wasFree = free;
    }

    private bool _wasFree;

    /// <summary>Something on the page is closed by Escape, or left by it.</summary>
    private bool PageTakesEscape => Driver.Instance?.Phase == Phase.Hamlet ? _embarking || TownLoads || _hamlet.EscapeTaken : _crawl.EscapeTaken;

    /// <summary>Once all is there, a loading page darkens like every page that is left; the next one comes up out of that.</summary>
    private void LetLoadingPagesGo()
    {
        if (HamletStage.Instance?.Ready != true) TownLoads = true;
        else if (TownLoads && _page != TheWayHome) TownLoads = false;
        else if (TownLoads) Turn(() => TownLoads = false);
        if (Driver.Instance is { MayArrive: true } d) Turn(d.Arrive);
    }

    /// <summary>The page on screen. The dungeon and its battles are one: a battle begins and ends where the party stands,
    /// and nothing may darken there.</summary>
    private string PageOf(Driver d) => d.Phase switch
    {
        Phase.Hamlet when d.OpeningDue => "the old road",
        _ when SettingOut(d) => d.Expedition?.Quest?.MapName == "@opening" ? "the old road" : "the way out",
        Phase.Hamlet when _embarking => "the quest map",
        Phase.Hamlet => TownLoads ? TheWayHome : "the Hamlet",
        Phase.Crawling or Phase.Fighting => "the dungeon",
        _ => d.Phase.ToString(),
    };

    /// <summary>The party is on its way: the road is opening, or the place is not ready to be seen.</summary>
    private static bool SettingOut(Driver d) => d.Phase == Phase.Embarking || d.Phase == Phase.Crawling && d.Arriving;

    private int? _openingFrame;

    private void OnGUI()
    {
        if (Driver.Instance == null) return;
        Gui.Begin();
        if (HiddenWorld.LeftOut && Event.current.type == EventType.Repaint) Gui.Fill(Gui.WholeWindow, Color.black);
        var (what, at) = (Event.current.type, Event.current.mousePosition);
        long since = System.Diagnostics.Stopwatch.GetTimestamp();
        DrawPass();
        long took = System.Diagnostics.Stopwatch.GetTimestamp() - since;
        FrameTally.Add("our pages", took);
        if (took >= System.Diagnostics.Stopwatch.Frequency / 50)
            FrameTally.Note($"{what}{(what is EventType.Repaint or EventType.Layout ? "" : $" at {at.x:0},{at.y:0}")} on {(Driver.Instance.Phase == Phase.Hamlet ? TownPage : _page)}");
    }

    private void DrawPass()
    {
        var d = Driver.Instance;
        if (d == null) return;
        if (PauseMenu.InSettings) { Gui.BlockInput(false); return; }      // DD2's page, and DD2's clicks
        if (PauseMenu.Leaving)
        {
            Gui.BlockInput(true);
            if (Event.current.type == EventType.Repaint) Gui.Fill(Gui.WholeWindow, Color.black);
            return;
        }
        ButtonSounds.Begin();
        // A page that changed by itself (the road is ready, the town is loaded) comes up from black as well.
        string page = PageOf(d);
        if (page != _page && _page != null) PageTurn.FromBlack();
        _page = page;
        if (d.Phase == Phase.Hamlet)
            TownPage = d.OpeningDue ? "loading page" : _embarking ? _embark.Provisioning ? "provisions" : "quest map"
                : page != "the Hamlet" ? "loading page" : _hamlet.InTown ? "Hamlet" : "Hamlet, a building";
        if (PageTurn.Leaving && (Event.current.isMouse || Event.current.isKey)) Event.current.Use();
        if (AskBox.Open && Event.current.type != EventType.Repaint)
        {
            AskBox.Draw();
            ButtonSounds.End();
            return;
        }
        if (PauseMenu.Up && Event.current.type != EventType.Repaint)
        {
            PauseMenu.Draw();
            ButtonSounds.End();
            return;
        }
        if (HelpPage.Open && Event.current.type != EventType.Repaint)
        {
            HelpPage.Draw();
            ButtonSounds.End();
            return;
        }
        Drag.Begin();
        GUI.depth = -1000;

        bool fullscreen = d.Phase is Phase.Hamlet or Phase.Crawling or Phase.Homecoming or Phase.Recovery || ResolveStage.Shows != 0;
        Gui.BlockInput(fullscreen || CinematicPlayer.Active);
        if (CinematicPlayer.Active)
        {
            Drag.Cancel();
            try { CinematicPlayer.Draw(); } catch (System.Exception e) { Plugin.Log.LogError(e); }
            DrawSaveFailure(d);
            return;
        }

        try
        {
            switch (d.Phase)
            {
                case Phase.Hamlet:
                    if (d.OpeningDue)
                    {
                        _openingFrame ??= Time.frameCount;
                        LoadingPage.OldRoad();
                        if (Time.frameCount > _openingFrame.Value && Event.current.type == EventType.Repaint)
                        {
                            _openingFrame = null;
                            d.EmbarkOpening();
                        }
                    }
                    else if (_embarking)
                    {
                        _embark.Draw();
                        if (_embark.WantsBack)
                        {
                            _embark.WantsBack = false;
                            Turn(() => _embarking = HeroSheet.RealmOpen = false);
                        }
                    }
                    else
                    {
                        _hamlet.Draw();
                        if (_hamlet.WantsEmbark)
                        {
                            _hamlet.WantsEmbark = false;
                            Turn(() => { _embarking = true; HeroSheet.RealmOpen = false; Ancestor.On("enter_quest_select"); });
                        }
                    }
                    break;
                case Phase.Embarking:
                case Phase.Crawling when d.Arriving:
                    if (d.Phase == Phase.Crawling && d.Rehearsing && Event.current.type == EventType.Repaint)
                    {
                        _crawl.Rehearse();
                        d.Rehearsed();
                    }
                    LoadingPage.SettingOut(d.Expedition?.Quest);
                    _embarking = false;
                    break;
                case Phase.Recovery:
                    _embarking = false;
                    Gui.Fill(new Rect(0f, 0f, 1920f, 1080f), Color.black);
                    Gui.Text(new Rect(460f, 350f, 1000f, 80f), "Your expedition is saved", 48f, Gui.Dd1Name,
                        TextAnchor.MiddleCenter, heading: true);
                    Gui.Text(new Rect(460f, 450f, 1000f, 100f), d.RecoveryMessage, 26f, Gui.Dd1Text,
                        TextAnchor.MiddleCenter);
                    if (d.CanResumeSaved && Gui.DdButton(new Rect(710f, 620f, 500f, 72f), "Resume expedition",
                        enabled: true, 30f))
                        d.ResumeExpedition();
                    if (Gui.DdButton(new Rect(710f, 720f, 500f, 72f), "Main menu", enabled: true, 30f))
                    {
                        d.LeaveHamlet();
                        if (Dd2Run.Hosting) Dd2Run.End();
                    }
                    break;
                case Phase.Crawling: _crawl.Draw(); break;
                case Phase.Fighting:
                {
                    if (Event.current.type == EventType.Repaint && Dd1Backdrop.CanCaptureSnapshot(d))
                        Dd1Backdrop.TakeSnapshot(_crawl.Scene.Capture());
                    else if (Event.current.type == EventType.Repaint) _crawl.Scene.KeepMoving();
                    float cover = Dd2Combat.CoverAlpha;
                    if (cover > 0f && Event.current.type == EventType.Repaint)
                        _crawl.DrawBackdrop(cover, Dd2Combat.LayoutBlend);
                    if (!Dd2Combat.Returning)
                    {
                        Dd1MonsterView.Draw();
                        _crawl.DrawFightCorner(1f - Dd2Combat.CoverAlpha);
                        PassHint.Draw();
                        CaptiveSign.Draw();
                        AimSign.Draw();
                        LivesSign.Draw();
                        Offering.Draw();
                    }
                    if (!_crawl.IsClosingUp) RoadTalk.DrawInFight();
                    Gui.DrawAnnouncement();
                    _crawl.DrawCloseUpInFight();
                    break;
                }
                case Phase.Homecoming: DrawHomecoming(d); break;
                case Phase.Off: break;
            }
        }
        catch (System.Exception e)
        {
            // One bad frame must not kill the UI for good.
            Plugin.Log.LogError(e);
        }
        Help(d);
        Subtitles.Draw(d, _embarking, quiet: _crawl.IsClosingUp || d.Phase == Phase.Hamlet && !_embarking && _hamlet.OptionsOpen);
        Drag.Overlay();
        if (HelpPage.Open)
        {
            Gui.ForgetTip();
            HelpPage.Draw();
        }
        if (AskBox.Open)
        {
            Gui.ForgetTip();
            AskBox.Draw();
        }
        if (PauseMenu.Up)
        {
            Gui.ForgetTip();
            PauseMenu.Draw();
        }
        ButtonSounds.End();
        Gui.DrawTip();
        if (PageTurn.Dark > 0f && Event.current.type == EventType.Repaint)
            Gui.Fill(Gui.WholeWindow, new Color(0, 0, 0, PageTurn.Dark));
        DrawSaveFailure(d);
    }

    /// <summary>DD1's help cards: the page on screen says what is going on, H leafs through what belongs to it.</summary>
    private void Help(Driver d)
    {
        if (PageTurn.Leaving || PageTurn.Dark > .01f) return;
        if (d.Phase == Phase.Hamlet && !d.OpeningDue)
        {
            if (_embarking) HelpPage.Offer(new[] { _embark.Provisioning ? "supplies" : "questparty" });
            else if (!TownLoads) HelpPage.Offer(HelpCards.InTown(Session.Current.Save.Estate, _hamlet.OpenHouse));
            HelpPage.Leaf(_embarking ? HelpCards.Quest : HelpCards.Town);
        }
        else if (d.Phase == Phase.Crawling && !d.Arriving && d.Crawl != null && d.Expedition is { } exp && !d.FightComing && !_crawl.IsBusy)
        {
            var road = HelpPage.Road(d.Crawl, exp);
            HelpPage.Offer(d.OnItsWay ? System.Array.Empty<string>() : HelpCards.OnTheRoad(road), over: road.Spoils || road.Camp);
            HelpPage.Leaf(HelpCards.Road);
        }
    }

    private static void DrawSaveFailure(Driver driver)
    {
        if (driver.Phase == Phase.Off || Session.Current?.SaveFailed != true) return;
        // Stay visible across phase changes. Only a successful save or a different estate clears the failure.
        Gui.Fill(new Rect(340, 18, 1240, 78), Gui.Blood);
        Gui.Text(new Rect(356, 22, 1208, 70),
            "Saving failed. Your latest progress is not saved. Check disk space or folder permissions. The next save will retry.",
            24, Gui.Parchment, TextAnchor.MiddleCenter);
    }

    private readonly ResultsUi _results = new();

    private void DrawHomecoming(Driver d)
    {
        bool backInMenu = GameModeMgr.CurrentMode == GameModeType.MAIN_MENU && !DarkestDungeon3.Dd2.Dd2Api.Modes.IsChangingState();
        _results.Draw(d, backInMenu);
    }
}
