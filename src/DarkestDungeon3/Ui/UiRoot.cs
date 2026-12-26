using Assets.Code.Game;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>Draws whichever screen the current phase needs, and the way in from DD2's main menu.</summary>
internal sealed class UiRoot : MonoBehaviour
{
    /// <summary>A window or prompt is up in the dungeon (keys shouldn't walk the party).</summary>
    public static bool ModalOpen;

    private readonly HamletUi _hamlet = new();
    private readonly EmbarkUi _embark = new();
    private readonly CrawlUi _crawl = new();
    private bool _embarking;

    private static readonly PageTurn PageTurn = new();
    private string _page;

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

    private void Update() => PageTurn.Advance(Time.unscaledDeltaTime);

    /// <summary>The page on screen. The dungeon and its battles are one: a battle begins and ends where the party stands,
    /// and nothing may darken there.</summary>
    private string PageOf(Driver d) => d.Phase switch
    {
        Phase.Hamlet when d.OpeningDue => "the old road",
        _ when SettingOut(d) => d.Expedition?.Quest?.MapName == "@opening" ? "the old road" : "the way out",
        Phase.Hamlet when _embarking => "the quest map",
        Phase.Hamlet => HamletStage.Instance?.Ready == true ? "the Hamlet" : "the way to the Hamlet",
        Phase.Crawling or Phase.Fighting => "the dungeon",
        _ => d.Phase.ToString(),
    };

    /// <summary>The party is on its way: the road is opening, or the place is not ready to be seen.</summary>
    private static bool SettingOut(Driver d) => d.Phase == Phase.Embarking || d.Phase == Phase.Crawling && d.Arriving;

    private int? _openingFrame;

    /// <summary>DD1's loading screen for the opening raid (starting_save/persist.loading_screen.json: loading_screen.old_road.png).</summary>
    private static void DrawOldRoad()
    {
        Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), Color.black);
        if (Art.Dd1("loading_screen", "loading_screen.old_road.png") is { } art) GUI.DrawTexture(new Rect(0, 0, Gui.W, Gui.H), art, ScaleMode.ScaleAndCrop);
        Gui.Text(new Rect(0, 60, Gui.W, 80), Dd1Text.Get("PSN", "dungeon_name_old_road") ?? "The Old Road", 56, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        if (Dd1Text.Get("PSN", "str_old_road_tip") is { } tip)
            Gui.Text(new Rect(260, Gui.H - 170, Gui.W - 520, 110), tip, 24, Gui.Dd1Text, TextAnchor.MiddleCenter);
    }

    private void OnGUI()
    {
        if (Driver.Instance == null) return;
        Gui.Begin();
        if (HiddenWorld.LeftOut && Event.current.type == EventType.Repaint) Gui.Fill(Gui.WholeWindow, Color.black);
        // An unsaved QA fixture can queue one mouse event; it gets its own full pass, like a real input event.
        // Swap it in only after the canvas matrix is set: setting GUI.matrix recomputes Event.current.mousePosition
        // from the real cursor, so DrawPass must not set it again.
        if (CrawlSceneryCheck.TakeCrawlInput(Event.current) is { } fixture)
        {
            var real = Event.current;
            try { Event.current = fixture; DrawPass(); }
            finally { Event.current = real; }
        }
        using (FrameTally.Time("our pages")) DrawPass();
    }

    private void DrawPass()
    {
        var d = Driver.Instance;
        if (d == null) return;
        ButtonSounds.Begin();
        // A page that changed by itself (the road is ready, the town is loaded) comes up from black as well.
        string page = PageOf(d);
        if (page != _page && _page != null) PageTurn.FromBlack();
        _page = page;
        if (d.Phase == Phase.Hamlet)
            TownPage = d.OpeningDue ? "loading page" : _embarking ? _embark.Provisioning ? "provisions" : "quest map"
                : page != "the Hamlet" ? "loading page" : _hamlet.InTown ? "Hamlet" : "Hamlet, a building";
        if (PageTurn.Leaving && (Event.current.isMouse || Event.current.isKey)) Event.current.Use();
        Drag.Begin();
        GUI.depth = -1000;

        bool fullscreen = d.Phase is Phase.Hamlet or Phase.Crawling or Phase.Homecoming or Phase.Recovery;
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
                        DrawOldRoad();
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
                            Turn(() => _embarking = false);
                        }
                    }
                    else
                    {
                        _hamlet.Draw();
                        if (_hamlet.WantsEmbark)
                        {
                            _hamlet.WantsEmbark = false;
                            Turn(() => { _embarking = true; Ancestor.On("enter_quest_select"); });
                        }
                    }
                    break;
                case Phase.Embarking:
                case Phase.Crawling when d.Arriving:
                    if (d.Expedition?.Quest?.MapName == "@opening") DrawOldRoad();
                    else LoadingPage.SettingOut(d.Expedition?.Quest);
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
                        Dd1Backdrop.TakeSnapshot(_crawl.CaptureScene());
                    else if (Event.current.type == EventType.Repaint) _crawl.KeepSceneMoving();
                    float cover = Dd2Combat.CoverAlpha;
                    if (cover > 0f && Event.current.type == EventType.Repaint)
                        _crawl.DrawBackdrop(cover, Dd2Combat.LayoutBlend);
                    if (!Dd2Combat.Returning)
                    {
                        Dd1MonsterView.Draw();
                        DrawRetreatButton();
                        PassHint.Draw();
                    }
                    Gui.DrawAnnouncement();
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
        Subtitles.Draw(d, _embarking);
        Drag.Overlay();
        ButtonSounds.End();
        Gui.DrawTip();
        if (PageTurn.Dark > 0f && Event.current.type == EventType.Repaint)
            Gui.Fill(Gui.WholeWindow, new Color(0, 0, 0, PageTurn.Dark));
        DrawSaveFailure(d);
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

    /// <summary>DD1's retreat during our fights (DD2 hides its own outside Kingdoms).</summary>
    private static void DrawRetreatButton()
    {
        string why = DarkestDungeon3.Dd2.Dd2Combat.WhyNoRetreat();
        float shown = 1f - Dd2Combat.CoverAlpha;
        if (why == "Not now" || shown <= 0f) return;
        bool open = why == null && shown >= 1f;
        var r = Gui.RetreatPlace;
        var tex = Art.Panel("retreat_button.png");
        bool hover = r.Contains(Event.current.mousePosition);
        var old = GUI.color;
        GUI.color = why != null ? new Color(0.45f, 0.45f, 0.45f, shown) : new Color(1f, 1f, 1f, shown);
        if (tex != null) GUI.DrawTexture(hover && open ? new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6) : r, tex);
        else Gui.Fill(r, new Color(0.2f, 0.05f, 0.05f, 0.9f));
        GUI.color = new Color(1f, 1f, 1f, shown);
        var rules = Session.Current?.Rules;
        string label = why ?? $"Retreat ({Gui.Num(DarkestDungeon3.Dd2.Dd2Combat.RetreatChance(rules) * 100f, "0")}%)";
        if (hover || why == null) Gui.Text(new Rect(r.xMax + 10, r.y + 14, 380, 36), label, 22, why == null ? Gui.Dd1Name : Gui.Dim, TextAnchor.MiddleLeft, heading: true);
        GUI.color = old;
        bool retreatKey = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Q
            || UnityEngine.InputSystem.Keyboard.current?.qKey.wasPressedThisFrame == true;
        if (open && retreatKey && Event.current.type == EventType.KeyDown) Event.current.Use();
        if (open && (Gui.Hotspot(r) || retreatKey) && !DarkestDungeon3.Dd2.Dd2Combat.TryRetreat(rules)) Gui.Announce("The retreat fails!");
    }

    private readonly ResultsUi _results = new();

    private void DrawHomecoming(Driver d)
    {
        bool backInMenu = GameModeMgr.CurrentMode == GameModeType.MAIN_MENU && !DarkestDungeon3.Dd2.Dd2Api.Modes.IsChangingState();
        _results.Draw(d, backInMenu);
    }
}
