using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's help cards (shared/tutorial_popup, at its layout's places): a picture, a title, a few sentences. Each comes once in a campaign
/// when its moment does (<see cref="HelpCards"/>), and H leafs through those of the page one is on. While a card is open it takes every
/// click and key, and the party stands still.
/// </summary>
internal static class HelpPage
{
    private static readonly Rect Frame = new(220f, 20f, 1500f, 800f), Picture = new(420f, 260f, 400f, 400f), Title = new(905f, 262f, 510f, 48f),
        Words = new(830f, 326f, 660f, 300f), Close = new(1492f, 152f, 39f, 39f);
    // A card comes when nothing else is on its way, and never right after another.
    private const float Comes = .22f, Rest = 4f, RestInTown = 9f, Settled = .8f;

    private static IReadOnlyList<HelpCard> _pages;
    private static int _at;
    private static Phase _phase;
    private static float _since, _closed = -10f, _quietSince;
    private static string _moment;

    private static Estate E => Session.Current?.Save?.Estate;

    public static bool Open
    {
        get
        {
            if (_pages != null && Driver.Instance?.Phase != _phase) _pages = null;
            return _pages != null;
        }
    }

    /// <summary>A page tells what is going on in it, the most pressing first. The first card of it that is not read yet comes, once the
    /// moment has lasted a little.</summary>
    /// <param name="over">The cards are about the scroll that is open, so that one is no reason to wait.</param>
    public static void Offer(IEnumerable<string> moments, bool over = false)
    {
        if (Event.current.type != EventType.Repaint || E is not { HelpCards: true }) return;
        bool busy = Open || CinematicPlayer.Active || AskBox.Open || PauseMenu.Up || !over && UiRoot.ModalOpen;
        string next = busy ? null : HelpCards.Next(E, moments);
        if (next != _moment) (_moment, _quietSince) = (next, Time.unscaledTime);
        float rest = Driver.Instance.Phase == Phase.Hamlet ? RestInTown : Rest;
        if (next == null || Time.unscaledTime - _quietSince < Settled || Time.unscaledTime - _closed < rest) return;
        Show(next);
    }

    /// <summary>Something has to wait for a card that is about it: true as long as it is due or open.</summary>
    public static bool Holds(string id)
    {
        if (Open) return true;
        if (!HelpCards.Due(E, id)) return false;
        Show(id);
        return true;
    }

    private static void Show(string id)
    {
        E.HelpRead.Add(id);
        _moment = null;
        Turn(new[] { HelpCards.Of(id) });
    }

    private static void Turn(IReadOnlyList<HelpCard> pages)
    {
        (_pages, _at, _phase, _since) = (pages, 0, Driver.Instance.Phase, Time.unscaledTime);
        Gui.ForgetTip();
        Dd1Audio.Play("/ui/shared/window_popup");
    }

    /// <summary>H: the cards of this page, one after the other.</summary>
    public static bool Leaf(string place)
    {
        if (Open || Event.current.type != EventType.KeyDown || Event.current.keyCode != KeyCode.H || UiRoot.ModalOpen) return false;
        Event.current.Use();
        Turn(HelpCards.Pages(place));
        return true;
    }

    private static void Shut()
    {
        _pages = null;
        _closed = Time.unscaledTime;
        Dd1Audio.Play("/ui/shared/button_click");
    }

    public static void Draw()
    {
        if (!Open) return;
        var e = Event.current;
        var card = _pages[_at];
        float come = Mathf.Clamp01((Time.unscaledTime - _since) / Comes), ease = 1f - (1f - come) * (1f - come);
        var (colour, matrix) = (GUI.color, GUI.matrix);
        GUI.color = new Color(1f, 1f, 1f, ease);
        Gui.Fill(Gui.WholeWindow, new Color(0f, 0f, 0f, .55f));
        // DD1's card comes a tenth too large and settles.
        var middle = new Vector2(960f, 400f);
        GUI.matrix = matrix * Matrix4x4.TRS(middle * (1f - Mathf.Lerp(1.06f, 1f, ease)), Quaternion.identity, Vector3.one * Mathf.Lerp(1.06f, 1f, ease));
        if (Piece("background") is { } frame) GUI.DrawTexture(Frame, frame);
        else Gui.Panel(new Rect(392f, 150f, 1130f, 540f));
        if (Piece(card.Picture) is { } picture) GUI.DrawTexture(Picture, picture);
        string title = card.Title ?? Dd1Text.Get("miscellaneous", card.TitleKey) ?? HamletUi.Pretty(card.Id);
        float size = 34f;
        while (size > 20f && ExpeditionSkin.Width(HamletUi.Plain(title), size, heading: true) > Title.width) size -= 1f;
        Gui.Text(Title, HamletUi.Plain(title), size, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        string words = Sentences(card);
        size = 25f;
        while (size > 17f && Gui.TextHeight(words, size, Words.width) > Words.height) size -= 1f;
        Gui.Text(Words, words, size, Gui.Dd1Text, TextAnchor.UpperCenter);

        bool over = Close.Contains(e.mousePosition);
        if (Piece("close_icon") is { } cross) GUI.DrawTexture(over ? new Rect(Close.x - 3f, Close.y - 3f, Close.width + 6f, Close.height + 6f) : Close, cross);
        int to = _at;
        if (_pages.Count > 1)
        {
            Gui.Text(new Rect(1110f, 640f, 100f, 34f), $"{_at + 1} / {_pages.Count}", 20f, Gui.Dd1Class, TextAnchor.MiddleCenter);
            if (Gui.DdButton(new Rect(1030f, 638f, 70f, 36f), "‹", _at > 0, 24f)) to--;
            if (Gui.DdButton(new Rect(1220f, 638f, 70f, 36f), "›", _at + 1 < _pages.Count, 24f)) to++;
        }
        bool shut = Gui.Hotspot(new Rect(Close.x - 8f, Close.y - 8f, Close.width + 16f, Close.height + 16f));
        (GUI.color, GUI.matrix) = (colour, matrix);
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode is KeyCode.LeftArrow or KeyCode.A) to--;
            else if (e.keyCode is KeyCode.RightArrow or KeyCode.D) to++;
            else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space or KeyCode.Escape or KeyCode.H && come >= 1f) shut = true;
            e.Use();
        }
        to = Mathf.Clamp(to, 0, _pages.Count - 1);
        if (to != _at) { _at = to; Dd1Audio.Play("/ui/shared/button_click"); }
        if (shut) Shut();
        else if (e.isMouse || e.type == EventType.ScrollWheel) e.Use();
    }

    private static Texture2D Piece(string name) => name == null ? null : Art.Dd1("shared", "tutorial_popup", $"tutorial_popup.{name}.png");

    private static readonly Dictionary<string, string> Said = new();

    private static string Sentences(HelpCard card)
    {
        if (Said.TryGetValue(card.Id, out var said)) return said;
        string text = card.Text ?? Dd1Text.Get("miscellaneous", card.TextKey) ?? "";
        if (card.Until != null && text.IndexOf(card.Until, System.StringComparison.Ordinal) is > 0 and var end) text = text.Substring(0, end);
        if (card.And != null) text = text.TrimEnd() + " " + card.And;
        return Said[card.Id] = Dd1Format.Coloured(text, name => ColorUtility.ToHtmlStringRGB(Dd1Palette.Get(name, Gui.Dd1Text)));
    }

    /// <summary>What goes on round the party.</summary>
    public static RoadView Road(Crawl crawl, ExpeditionState exp)
    {
        var tile = crawl.CurrentTile;
        var view = new RoadView
        {
            InRoom = exp.InRoom, Curio = crawl.CurioHere != null, Spoils = exp.PendingSpoils is { } spoils && spoils.Taken.Count + spoils.LeftBehind.Count > 0,
            Camp = exp.Camp != null, QuestDone = exp.QuestComplete, Firewood = exp.Pack.Count(Supply.Firewood) > 0,
            TrapSpotted = tile is { Content: HallContent.Trap, Resolved: false, Scouted: true }, SecretDoor = crawl.CanEnterSecretRoom,
            AtDoor = !exp.InRoom && crawl.CanEnterDoor(exp.HeadingRoomId), Light = exp.Quest?.TorchBurns == false ? 100f : exp.Light, Steps = exp.StepsTaken, Read = E?.HelpRead.Count ?? 0,
            Bleeding = exp.TravelEffects.Any(harm => harm.Kind == "bleed"), Blighted = exp.TravelEffects.Any(harm => harm.Kind is "blight" or "poison"),
        };
        var party = Driver.Instance.Party;
        foreach (string hero in exp.Party)
        {
            uint body = party?.Guid(hero) ?? 0;
            if (body == 0) continue;
            if (Dd2Api.IsDead(body)) { view.Fallen++; continue; }
            if (Dd2Api.Actor(body) is not { } actor) continue;
            view.MostStress = Mathf.Max(view.MostStress, ResolveStress.Dd1(actor.Stress));
            view.AtDeathsDoor |= actor.GetIsStatusActive(Assets.Code.Actor.ActorStatusType.DEATHS_DOOR);
            if (Dd1Stress.Trait(actor) == null) continue;
            if (Dd1Stress.Afflicted(actor)) view.Afflicted = true;
            else view.Virtuous = true;
        }
        return view;
    }
}
