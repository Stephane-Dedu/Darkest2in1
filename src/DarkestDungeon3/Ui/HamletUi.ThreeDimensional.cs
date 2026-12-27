using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using System.Linq;
using UnityEngine;

namespace DarkestDungeon3.Ui;

internal sealed partial class HamletUi
{
    internal static readonly Rect EstateTitleBounds = new(110,30,520,90);
    internal static readonly Rect ResetViewButton = new(1340, 36, 170, 38);
    internal static readonly Rect CameraMotionButton = new(1100, 36, 230, 38);
    private string _townKeyboardFocus;

    private static void DrawTownLoading(HamletStage stage)
    {
        LoadingPage.Homeward(E.Week);
        string error = stage == null ? "Town scenery is unavailable." : stage.Failure;
        if (error == null) return;
        Gui.Fill(new Rect(460, 500, 1000, 90), new Color(0, 0, 0, .8f));
        ExpeditionSkin.Text(new Rect(480, 500, 960, 90), error, 26, ExpeditionSkin.Red, TextAnchor.MiddleCenter);
        if (stage != null && ExpeditionSkin.Button(new Rect(710, 604, 500, 65), "Retry scenery", size: 26)) stage.Retry();
        if (!HamletPreview.OwnsSession && ExpeditionSkin.Button(new Rect(80, 996, 360, 60), "Main menu", size: 24)) UiRoot.Turn(() => Driver.Instance?.LeaveHamlet());
    }

    private void DrawTownControls()
    {
        bool failed=HamletStage.Instance?.Failure!=null;
        if (TownControl(ResetViewButton, failed?"Retry scenery":"Reset view", 20))
        { if (failed) HamletStage.Instance?.Retry(); else HamletStage.Instance?.ResetView(); }
        if (TownControl(CameraMotionButton,HamletStage.MotionEnabled ? "Camera motion: On" : "Camera motion: Off",20))
            HamletStage.SetMotion(!HamletStage.MotionEnabled);
        bool hint=failed || ResetViewButton.Contains(Event.current.mousePosition) || CameraMotionButton.Contains(Event.current.mousePosition);
        if (hint) ExpeditionSkin.Text(new Rect(800, 80, 710, 26), HamletStage.Instance?.Failure ?? "Tab / arrows to select · Enter to open · Wheel / middle-drag", 18,
            HamletStage.Instance?.Failure != null ? ExpeditionSkin.Red : ExpeditionSkin.Muted, TextAnchor.MiddleRight);
    }

    private static bool TownControl(Rect rect, string label, int size)
    {
        bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
        ExpeditionSkin.Banner(rect, hover ? ExpeditionSkin.Red : ExpeditionSkin.Brass);
        ExpeditionSkin.Text(new Rect(rect.x + 12, rect.y + 4, rect.width - 24, rect.height - 8), label, size, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter, heading: true);
        if (!hover || Event.current.type != EventType.MouseDown || Event.current.button != 0) return false;
        Event.current.Use();
        return true;
    }

    private void DrawThreeDimensionalTown(bool interactive)
    {
        var stage = HamletStage.Instance;
        stage?.Request();
        if (stage?.Ready != true) { DrawTownLoading(stage); return; }
        GUI.DrawTexture(new Rect(0, 0, Gui.W, Gui.H), stage.Texture);
        if (HamletPreview.OwnsSession && HamletPreview.PaintAuditRequested)
            GUI.DrawTexture(new Rect(125,685,260,220),stage.GroundPaintTexture,ScaleMode.ScaleToFit);
        var mouse = Event.current.mousePosition;
        bool overNav = mouse.x < 120 || EstateTitleBounds.Contains(mouse) || ResetViewButton.Contains(mouse) || CameraMotionButton.Contains(mouse);
        bool canHit = interactive && GUI.enabled && !_exchangeOpen && !overNav && mouse.x < RosterX && mouse.y < BarY;
        stage.SetFocus(_panel == Panel.Town ? null : _building);
        foreach (var id in HamletStage.Services) stage.SetAvailable(id, IsOpen(id));
        if (Event.current.isMouse && Event.current.type!=EventType.Repaint) _townKeyboardFocus=null;
        bool keyboardAllowed=interactive && GUI.enabled && !_exchangeOpen && !HeroSheet.RealmOpen && !_regionsOpen;
        if (keyboardAllowed) NavigateTown(stage);
        var hovered = keyboardAllowed && _townKeyboardFocus!=null ? _townKeyboardFocus : canHit ? stage.Pick(mouse) : null;
        stage.Hover(hovered);
        _hovered = hovered;
        if (hovered != null && canHit) ButtonSounds.Note(new Rect(mouse.x, mouse.y, 1, 1), false, hovered, ButtonSounds.OverHouse);
        if (canHit) stage.HandleViewInput(Event.current);
        if (hovered == null) return;
        var anchor = stage.Anchor(hovered);
        float x = Mathf.Clamp(anchor.x, 300, RosterX - 200), y = Mathf.Clamp(anchor.y - 38, 190, 880);
        Gui.Fill(new Rect(x-166,y-25,332,52),new Color(.025f,.023f,.022f,.94f));
        ExpeditionSkin.Banner(new Rect(x - 170, y - 30, 340, 60), ExpeditionSkin.Brass);
        ExpeditionSkin.OutlinedHeading(new Rect(x - 165, y - 26, 330, 50), Name(hovered), 29,
            IsOpen(hovered) ? ExpeditionSkin.Ivory : ExpeditionSkin.Muted, TextAnchor.MiddleCenter);
        bool carrying = Drag.Carrying<HeroDrag>();
        string below = !IsOpen(hovered) ? StillClosed(hovered) : !carrying ? null : TakesHeroes(hovered) ? "Let go to bring them here" : "No place for a hero";
        if (below != null)
        {
            Gui.Fill(new Rect(x - 166, y + 29, 332, 31), new Color(.025f, .023f, .022f, .86f));
            ExpeditionSkin.Text(new Rect(x - 166, y + 29, 332, 30), below, 20, carrying && (!IsOpen(hovered) || !TakesHeroes(hovered)) ? ExpeditionSkin.Red : ExpeditionSkin.Muted, TextAnchor.MiddleCenter);
        }
        if (Drag.Drop<HeroDrag>(new Rect(mouse.x - 1, mouse.y - 1, 2, 2), out var brought))
        {
            Visit(hovered, brought.HeroId);
            if (_building == hovered) stage.SetFocus(hovered);
            return;
        }
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
        {
            Event.current.Use();
            Open(hovered);
            stage.SetFocus(hovered);
        }
    }

    private void NavigateTown(HamletStage stage)
    {
        var e=Event.current;
        if (e.type!=EventType.KeyDown) return;
        if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space)
        {
            if (_townKeyboardFocus==null) return;
            e.Use(); Open(_townKeyboardFocus); stage.SetFocus(_townKeyboardFocus); return;
        }
        if (e.keyCode==KeyCode.Escape) { _townKeyboardFocus=null; e.Use(); return; }
        if (e.keyCode is not (KeyCode.Tab or KeyCode.LeftArrow or KeyCode.RightArrow or KeyCode.UpArrow or KeyCode.DownArrow)) return;
        var choices=HamletStage.Services.Select(id=>(Id:id,Point:stage.VisiblePoint(id)))
            .Where(p=>p.Point.HasValue).OrderBy(p=>p.Point.Value.y).ThenBy(p=>p.Point.Value.x).ToArray();
        if (choices.Length==0) return;
        int index=System.Array.FindIndex(choices,p=>p.Id==_townKeyboardFocus);
        if (index<0) _townKeyboardFocus=choices[e.shift?choices.Length-1:0].Id;
        else if (e.keyCode==KeyCode.Tab) _townKeyboardFocus=choices[(index+(e.shift?choices.Length-1:1))%choices.Length].Id;
        else
        {
            var direction=e.keyCode==KeyCode.LeftArrow?Vector2.left:e.keyCode==KeyCode.RightArrow?Vector2.right:
                e.keyCode==KeyCode.UpArrow?Vector2.down:Vector2.up;
            var origin=choices[index].Point.Value;
            var next=choices.Where(p=>Vector2.Dot(p.Point.Value-origin,direction)>1)
                .OrderBy(p=>{ var d=p.Point.Value-origin; return d.magnitude+2*Mathf.Abs(d.x*direction.y-d.y*direction.x); })
                .Select(p=>p.Id).FirstOrDefault();
            if (next!=null) _townKeyboardFocus=next;
        }
        e.Use();
    }
}
