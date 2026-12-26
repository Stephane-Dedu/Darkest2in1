using System;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>DD1's box for a question that waits for its answer (shared/confirm_dialog, at its layout's places). While it is
/// open it takes every click and key, whatever page lies under it.</summary>
internal static class AskBox
{
    private static readonly Rect Frame = new(540f, 200f, 840f, 600f), Question = new(682f, 396f, 520f, 160f);
    private const float AnswerX = 698f, AnswerY = 570f, AnswerStep = 55f, Appear = .15f;

    private static string _question, _yes, _no;
    private static Action _then;
    private static Phase _phase;
    private static float _since;

    public static bool Open
    {
        get
        {
            if (_then != null && Driver.Instance?.Phase != _phase) _then = null;   // the page it was asked on is gone
            return _then != null;
        }
    }

    /// <param name="then">What the first answer does. The second one, and Escape, only close the box.</param>
    public static void Ask(string question, string yes, string no, Action then)
    {
        (_question, _yes, _no, _then) = (question, yes ?? "Yes", no ?? "No", then);
        _phase = Driver.Instance.Phase;
        _since = Time.unscaledTime;
    }

    public static void Draw()
    {
        if (!Open) return;
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((Time.unscaledTime - _since) / Appear));
        Gui.Fill(Gui.WholeWindow, new Color(0f, 0f, 0f, .55f));
        if (Art.Dd1("shared", "confirm_dialog", "confirm_dialog.background.png") is { } frame) GUI.DrawTexture(Frame, frame);
        else Gui.Panel(new Rect(647f, 300f, 600f, 390f));
        float size = 30f;
        while (size > 20f && Gui.TextHeight(_question, size, Question.width) > Question.height) size -= 2f;
        Gui.Text(Question, _question, size, Gui.Dd1Text, TextAnchor.MiddleCenter);
        bool yes = Answer(0, _yes), no = Answer(1, _no);
        GUI.color = old;
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { Event.current.Use(); no = true; }
        if (!yes && !no) return;
        var then = _then;
        _then = null;
        if (yes) then();
    }

    private static bool Answer(int row, string text)
    {
        var r = new Rect(AnswerX, AnswerY + row * AnswerStep, 500f, 38f);
        bool hover = r.Contains(Event.current.mousePosition);
        if (hover) Gui.At(Art.Dd1("shared", "confirm_dialog", "confirm_dialog.answer_text_selected_overlay.png"), r.x + 17f, r.y - 21f);
        Gui.Text(new Rect(r.x, r.y - 2f, r.width, r.height + 4f), text, 32f, hover ? Gui.Gold : Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        return Gui.Hotspot(r);
    }
}
