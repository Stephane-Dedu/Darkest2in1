using System;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The dungeon, laid out like DD1's raid screen (positions from DD1's scripts/layout/screen.raid.darkest):
/// scene and party on top, torch above, banner + hero panel bottom-left, map/inventory bottom-right. The page decides what is drawn
/// in which order and who gets a click first; each part of it is a class of its own.
/// </summary>
internal sealed partial class CrawlUi : IHands
{
    /// <summary>Where the heroes stand, from the top of the page.</summary>
    internal const float Feet = 680;

    private readonly TorchBar _torch = new();
    private readonly QuestCorner _quest = new();
    private readonly ReachSign _sign = new();
    private readonly HeroNumbers _numbers = new();
    private readonly PartyPanel _panel = new();
    private readonly PackPanel _pack = new();
    private readonly CrawlMapUi _map = new();
    private readonly CampPage _camp = new();
    private readonly RoadScrolls _scrolls;
    private readonly Core.Presentation.MapOrPack _corner = new();
    private string _sheetHeroId;   // the hero whose DD1 sheet is open (right-click)

    public CrawlUi() => _scrolls = new RoadScrolls(this);

    /// <summary>The upper strip, and the same as a picture for a fight.</summary>
    public RoadScene Scene { get; } = new();

    /// <summary>A right-click on this rect (used up, so nothing else sees it).</summary>
    internal static bool RightClicked(Rect r)
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 1 || !r.Contains(e.mousePosition)) return false;
        e.Use();
        return true;
    }

    /// <summary>Something on the page is closed by Escape, or the camera is with a hero: the key is not for the pause menu.</summary>
    internal bool EscapeTaken => _sheetHeroId != null || _quest.Asking || IsClosingUp;
    /// <summary>The player is in the middle of something: no help card now.</summary>
    internal bool IsBusy => EscapeTaken || _work != null || _scrolls.CurioOpen || D.Tempted;

    private static Session S => Session.Current;
    private static Driver D => Driver.Instance;

    public void Draw()
    {
        var crawl = D.Crawl;
        var exp = D.Expedition;
        if (crawl == null || exp == null) return;
        if (Event.current.type == EventType.Repaint) ExpeditionViewStage.Instance?.Notice(Event.current.mousePosition);
        string zone = Core.Dungeon.ZoneBase.Of(exp.Quest.Dungeon);   // DD1 props and art fallback
        SelectWhoStands();
        // While a hero sheet is open, the dungeon under it is only painted: clicks belong to the sheet.
        if (_sheetHeroId != null && Event.current.type != EventType.Repaint && S.Save.Estate.Hero(_sheetHeroId) is { } open)
        {
            UiRoot.ModalOpen = true;
            DrawHeroSheet(open);
            return;
        }

        // The page that asks whether the party goes home takes every click as well: the heroes' skills lie right under its choices.
        if (_quest.Asking && Event.current.type != EventType.Repaint)
        {
            UiRoot.ModalOpen = true;
            _quest.DrawPage();
            return;
        }

        if (DrawWork(crawl, exp) || DrawCloseUp(crawl, exp)) return;
        if (Event.current.type == EventType.Repaint && _scrolls.CurioOpenHere(crawl)) ExpeditionViewStage.Instance?.Inspect();
        var view = HallThings.PreviewCurio == null ? ExpeditionViewStage.Instance : null;
        var partyScene = view?.PartyTextureFor(exp);
        // What lies or hangs over the scene goes before the gates and the things behind it.
        var mouse = Event.current.mousePosition;
        bool scene = SignsFree && !crawl.FightWaiting && !_quest.Under(mouse) && (exp.Quest?.TorchBurns == false || !_torch.Under(mouse));
        RoadScene.Draw(crawl, exp, zone, input: scene, partyScene: partyScene);
        if (scene) _sign.Touch(crawl, exp, SignsFree);
        float partyAlpha = view != null ? view.PartyVisibility(exp) * view.Marks(exp) : 1f;
        if (partyScene == null) DrawModels(partyAlpha);
        if (view != null && view.Outgoing(exp, out float opacity) is { } outgoing && opacity > 0f)
        {
            var tint = GUI.color;
            GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * opacity);
            GUI.DrawTexture(new Rect(0, 0, Gui.W, 720), outgoing);
            GUI.color = tint;
            partyAlpha *= 1f - opacity;
        }
        RoadScene.DrawDark(exp);
        if (exp.Camp == null) _camp.Forget();
        else if (view is null || !view.PaintsCamp(exp)) CampPage.DrawFlatFire();
        _numbers.Watch(exp);
        if (partyAlpha > 0)
        {
            var original = GUI.color;
            GUI.color = new Color(original.r, original.g, original.b, original.a * partyAlpha);
            DrawHeroes(exp, partyInScene: partyScene != null);
            RoadTalk.Draw(exp, partyScene != null);
            _numbers.Draw(exp, partyScene != null);
            PassageDoors.DrawHallSigns();
            if (scene) _sign.Draw(crawl, exp, SignsFree);
            GUI.color = original;
        }
        float fade = Mathf.Max(D.FadeAlpha, view?.Shade ?? 0f);
        if (fade > 0.001f) Gui.Fill(new Rect(0, 0, Gui.W, 720), new Color(0, 0, 0, fade));
        DrawFrame(crawl, exp);
        UiRoot.ModalOpen = false;
        if (_sheetHeroId != null && S.Save.Estate.Hero(_sheetHeroId) is { } sheetHero)
        {
            UiRoot.ModalOpen = true;
            Gui.ForgetTip();
            Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), new Color(0, 0, 0, 0.55f));
            DrawHeroSheet(sheetHero);
            Gui.DrawAnnouncement();
            return;
        }
        if (_scrolls.DrawSpoils(crawl)) UiRoot.ModalOpen = true;
        else if (_scrolls.DrawCurioResult(exp)) UiRoot.ModalOpen = true;   // a scroll to read first
        else if (_scrolls.DrawHunger(crawl, exp)) UiRoot.ModalOpen = true;
        else if (exp.Camp != null) _camp.Draw(crawl, exp);
        else if (!_quest.Asking) { _scrolls.DrawPrompt(crawl, exp); DrawSecretControls(crawl, exp); }
        Gui.DrawAnnouncement(exp.Camp != null ? CampPage.NoticeY : Gui.NoticeY);
        if (_quest.Asking)
        {
            UiRoot.ModalOpen = true;
            Gui.ForgetTip();
        }
        _quest.DrawPage();
        _pageBusy = UiRoot.ModalOpen;
        if (ResolveMoments.Next != null) UiRoot.ModalOpen = true;   // the party stops for whoever breaks
    }

    /// <summary>The page as the player will see it first, for a loading page to cover: no button of it can be pressed or heard.</summary>
    public void Rehearse()
    {
        if (D.Crawl is not { } crawl || D.Expedition is not { } exp) return;
        bool enabled = GUI.enabled;
        GUI.enabled = false;
        SelectWhoStands();
        var party = ExpeditionViewStage.Instance?.PartyTextureFor(exp);
        RoadScene.Draw(crawl, exp, Core.Dungeon.ZoneBase.Of(exp.Quest.Dungeon), input: false, partyScene: party);
        DrawHeroes(exp, partyInScene: party != null);
        DrawFrame(crawl, exp);
        Gui.ForgetTip();
        GUI.enabled = enabled;
    }

    /// <summary>Nothing lies over the scene that a curio's sign would be in the way of.</summary>
    private bool SignsFree => !_scrolls.CurioOpen && !_pageBusy && !_quest.Asking && _sheetHeroId == null;

    /// <summary>A hero's page on the road. As in DD1 they may change the skills they fight with whenever no fight is on.</summary>
    private void DrawHeroSheet(Core.Campaign.HeroRecord hero) =>
        HeroSheet.Draw(hero, id => _sheetHeroId = id, () => _sheetHeroId = null, readOnly: true, cycle: D.Standing, repicked: changed =>
        {
            if (D.Expedition is { } exp) exp.CampSkills[changed.Id] = CampingKit.Brought(changed);
            if (Dd2Api.Actor(D.Party?.Guid(changed.Id) ?? 0) is { } actor) HeroSkills.Equip(changed, actor);
        });

    /// <summary>The quest's corner over a fight, at this opacity.</summary>
    public void DrawFightCorner(float shown) => _quest.DrawInFight(D.Expedition, shown);

    /// <summary>What frames the scene: the torch and the quest above, the party's panel and the map below.</summary>
    /// <param name="top">How much of the torch is left: a fight has DD2's own row up there, so it goes while the heroes turn
    /// to the enemy and comes back with the road. The quest's corner stays, which the fight has in the same place.</param>
    private void DrawFrame(Crawl crawl, ExpeditionState exp, float? top = null)
    {
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * (top ?? 1f));
        if (exp.Camp == null && exp.Quest?.TorchBurns != false) _torch.Draw(exp, S.Rules, input: top == null && !_quest.Asking);
        GUI.color = old;
        _quest.Draw(crawl, exp, top);
        bool pack = _corner.Pack;
        if (_work == null) _corner.Needs(_scrolls.NeedsPack(crawl, exp));   // a hero at a thing: its page has only stepped aside
        if (top == null && !_quest.Asking && Event.current is { type: EventType.KeyDown, keyCode: KeyCode.Tab } tab)
        {
            tab.Use();
            _corner.Choose(!_corner.Pack);
        }
        try
        {
            if (_panel.Draw(exp, _camp, _corner) is { } asked) _sheetHeroId = asked;
        }
        catch (NullReferenceException) { }   // DD2 tearing its actors down (leaving the dungeon)
        if (_map.Watch(exp)) _corner.Choose(pack: false);   // the scouts are back: the map is what they talk about
        if (_corner.Pack != pack) Dd1Audio.Play("/ui/dungeon/button_pickup");
        if (_corner.Pack) _pack.Draw(crawl, exp, _scrolls); else _map.Draw(exp, WalkTo, Choose);
    }

    /// <summary>The dungeon scene and the party only (painted while DD2 sets up a fight), at this opacity.</summary>
    /// <param name="layout">A fight in place: 0 the crawl's layout, 1 the fight's (the scene sits where the fight shows
    /// it, the stage heroes stand where DD2 put them).</param>
    public void DrawBackdrop(float alpha, float layout = 0f)
    {
        var crawl = D.Crawl;
        var exp = D.Expedition;
        if (crawl == null || exp == null) return;
        if (alpha >= 1f)
        {
            DrawCover(crawl, exp, layout);
            return;
        }
        PagePicture.Fade(alpha, () => DrawCover(crawl, exp, layout));
    }

    private void DrawCover(Crawl crawl, ExpeditionState exp, float layout)
    {
        // The stage has drawn no heroes this frame: the party in the scene's own picture stands in for them.
        if (layout <= 0f && !HeroStage.Fresh && ExpeditionViewStage.Instance?.PartyTextureFor(exp) is { } walk)
        {
            Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), Color.black);
            RoadScene.Draw(crawl, exp, Core.Dungeon.ZoneBase.Of(exp.Quest.Dungeon), partyScene: walk);
            RoadScene.DrawDark(exp);
            DrawHeroes(exp, partyInScene: true);
            DrawFrame(crawl, exp, 1f - Dd2Combat.TurnBlend);
            return;
        }
        if (Dd1Backdrop.Snapshot is { } snapshot)
        {
            // A fight in place: the fight shows this same scene, so one opaque copy crossfades without darkening.
            // Only what the scene leaves uncovered is filled, as the fight's backdrop does.
            float top = Dd1Backdrop.SceneShift * layout;
            if (top > 0f) Gui.Fill(new Rect(0, 0, Gui.W, top), Color.black);
            Gui.Fill(new Rect(0, top + 720, Gui.W, Gui.H - top - 720), Color.black);
            GUI.DrawTextureWithTexCoords(new Rect(0, top, Gui.W, 720), snapshot, FightBackdropLayout.SceneStrip(snapshot.width, snapshot.height));
            DungeonAtmosphereUi.DrawFrozen(yOffset: top);
        }
        else
        {
            Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), Color.black);
            RoadScene.Draw(crawl, exp, Core.Dungeon.ZoneBase.Of(exp.Quest.Dungeon));
        }
        DrawModels(1f);
        RoadScene.DrawDark(exp, Dd1Backdrop.SceneShift * layout);
        DrawHeroes(exp, marks: 1f - layout);
        if (ExpeditionViewStage.Instance?.Shade is { } shade && shade > 0f)
            Gui.Fill(new Rect(0, 0, Gui.W, 720 + Dd1Backdrop.SceneShift * layout), new Color(0, 0, 0, shade));
        DrawFrame(crawl, exp, 1f - Dd2Combat.TurnBlend);
    }

    /// <summary>DD2's hero models once the stage has found a way to light them; DD2's hero art until then.</summary>
    private static Texture Models => Plugin.HeroModels.Value && HeroStage.Lit ? HeroStage.Instance?.Texture : null;

    /// <summary>The party as its own stage films it, for a scene that does not have it in its picture.</summary>
    private static void DrawModels(float alpha)
    {
        if (alpha <= 0f || Models is not { } models) return;
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * alpha);
        GUI.DrawTexture(new Rect(0f, 0f, 1920f, 720f), models);
        GUI.color = old;
    }

    // ---------------- party ----------------

    /// <param name="marks">How much of the shadows, bars and pips at the DD1 rank positions is left: they go while a
    /// fight in place moves the stage heroes to their battle places, where DD2 has its own.</param>
    private void DrawHeroes(ExpeditionState exp, float marks = 1f, bool partyInScene = false)
    {
        var shadow = Art.Overlay("charactershadow_med.png");
        var selected = Art.Overlay("selected_1.png");
        var target = !_camp.Aims ? null : Art.Overlay("target_h_1.png");
        bool camping = ExpeditionViewStage.Seated(exp);
        var models = Models;
        if (models != null && marks <= 0f) return;
        var page = GUI.color;
        if (models != null) GUI.color = new Color(page.r, page.g, page.b, page.a * marks);
        var standing = D.Standing;
        for (int rank = 0; rank < standing.Count && rank < 4; rank++)
        {
            string id = standing[rank];
            var hero = S.Save.Estate.Hero(id);
            uint guid = D.Party.Guid(id);
            var actor = Dd2Api.Actor(guid);
            if (actor == null) continue;
            float x = Core.Presentation.HeroFormation.X(rank, camping);
            var contact = partyInScene ? ExpeditionViewStage.Instance?.PartyContact(x) : null;
            x = contact?.x ?? x;
            float feet = contact?.y ?? Feet;

            if (shadow != null) GUI.DrawTexture(new Rect(x - 85, feet - 30, 170, 50), shadow);
            bool aim = _camp.AimsAt(id);
            if (aim && target != null) GUI.DrawTexture(new Rect(x - 87f, feet - 196f, 175f, 206f), target);
            else if (id == D.SelectedHeroId && selected != null)
                GUI.DrawTexture(new Rect(x - 87f, feet - 196f, 175f, 206f), selected);

            bool shownModel = models != null && Dd2.HeroStage.Instance.HasHeroModel(guid);
            var sprite = shownModel ? null : Art.HeroFigure(hero?.ClassId);
            bool large = sprite != null && sprite != Art.Portrait(hero?.ClassId);
            // At camp the two front ranks sit on the far side of the fire, facing back toward it.
            bool facingLeft = Core.Presentation.HeroFormation.FacesLeft(rank, camping);
            // DD1's walk: each hero bobs a little, out of step with the others.
            float bob = Mathf.Abs(HeroStage.WalkSpeed) > .01f && !camping
                ? Mathf.Abs(Mathf.Sin((float)D.SceneTravel / 50 + rank * 1.3f)) * -9f : 0;
            if (sprite != null) Art.DrawSprite(large ? new Rect(x - 120, feet - 420 + bob, 240, 430) : new Rect(x - 80, feet - 230 + bob, 160, 220), sprite, flipX: facingLeft);
            else if (models == null) Gui.Text(new Rect(x - 80, feet - 150, 160, 60), hero?.Name, 26, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);

            // DD1: a red health bar and ten stress pips at the hero's feet.
            Gui.Bar(new Rect(x - 55, feet + 10, 110, 9), Dd2Api.HpFraction(actor), Gui.Dd1Health);
            PartyPanel.DrawStressPips(x - 50, feet + 24, actor.Stress, actor.StressMax);
            Gui.Tip(new Rect(x-55,feet+22,110,18).Contains(Event.current.mousePosition) ? Dd1Stress.Description(actor) : null);
            _panel.DrawTray(id, actor, x, feet);

            var hit = new Rect(x - 80, feet - 240, 160, 290);
            if (RightClicked(hit)) _sheetHeroId = id;   // DD1: right-click a hero for their sheet
            if (Drag.Hovering<PackStack>(hit) || Drag.Hovering<TrinketDrag>(hit)) Gui.Fill(new Rect(x - 60, feet + 40, 120, 4), Gui.Gold);
            if (Drag.Drop<PackStack>(hit, out var supply)) PackPanel.UseItemOn(id, supply.Key, D.Crawl);
            if (Drag.Drop<TrinketDrag>(hit, out var worn)) PackPanel.Give(worn, id);
            if (aim && hit.Contains(Event.current.mousePosition))
                Gui.Fill(new Rect(x - 60f, feet + 40f, 120f, 4f), new Color(0.35f, 0.85f, 0.2f));
            if (Gui.Hotspot(hit))
            {
                if (aim) _camp.Give(id);
                else if (_camp.Aims) Dd1Audio.Play("/ui/shared/button_invalid");
                else D.SelectedHeroId = id;
            }
        }
        GUI.color = page;
    }

    /// <summary>A hero's rank on the road, 0 in front; -1 for who is not on it.</summary>
    internal static int Rank(string hero)
    {
        var standing = D.Standing;
        for (int i = 0; i < standing.Count; i++) if (standing[i] == hero) return i;
        return -1;
    }

    /// <summary>The panel never tells of the dead, not even while the road comes back from the fight that killed them.</summary>
    internal static void SelectWhoStands()
    {
        if (Rank(D.SelectedHeroId) < 0) D.SelectedHeroId = D.Standing.Count > 0 ? D.Standing[0] : null;
    }

    // ---------------- the map's clicks ----------------

    private static void WalkTo(int hall, int tile)
    {
        Dd1Audio.Play("/ui/dungeon/button_room");
        D.WalkToTile(hall, tile);
    }

    private static void Choose(int room)
    {
        Dd1Audio.Play("/ui/dungeon/button_room");
        D.SelectMapRoom(room);
    }

    private static void DrawSecretControls(Crawl crawl, ExpeditionState exp)
    {
        if (exp.Camp != null || crawl.IsBlocked) return;
        bool returning = crawl.CurrentRoom?.IsSecret == true;
        if (!returning && !crawl.CanEnterSecretRoom) return;
        var button = new Rect(1600, 630, 300, 56);
        if (Gui.DdButton(button, returning ? "Return to Corridor" : "Enter Secret Room", size: 23))
        {
            if (returning) D.ExitSecretRoom(); else D.EnterSecretRoom();
        }
    }
}
