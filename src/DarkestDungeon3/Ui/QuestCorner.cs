using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's quest corner (quest_info in screen.raid.darkest): a seal that opens under the pointer into the quest's name, its
/// goal and the way out. A fight keeps it, with the flag to run hanging under the seal. Once the goal is met a page asks
/// whether the party goes home; for those who stay the way home hangs on the broken seal.
/// </summary>
internal sealed class QuestCorner
{
    private enum Page { None, Due, Open, Closing, Closed }

    private const float Fade = .1f, Glance = 4.5f, Settle = .45f, Appear = .4f, Disappear = 1f, Ribbon = 132f;
    private static readonly Rect Area = new(12f, 20f, 300f, 150f), Seal = new(12f, 20f, 80f, 80f), Glow = new(-2f, 20f, 374f, 158f),
        DoneSeal = new(12f, 42f, 120f, 152f), Home = new(118f, 84f, 124f, 69f);
    private static readonly Vector2 Crest = new(948f, 590f), SealMiddle = new(68f, 80f);

    private static Session S => Session.Current;
    private static Driver D => Driver.Instance;

    private ExpeditionState _of;
    private Page _page;
    private float _open, _glance, _since, _freeSince = -1f;
    private string _name, _goal;
    private int _done;

    /// <summary>Whether the pointer is on something of the corner's. A gate behind it then leaves the click alone.</summary>
    internal bool Under(Vector2 mouse) => _page switch
    {
        Page.Open => true,
        Page.Closed or Page.Closing => DoneSeal.Contains(mouse) || HomeReach.Contains(mouse),
        _ => (_open > .5f ? Area : Seal).Contains(mouse),
    };

    /// <summary>The page that asks whether the party goes home is up: the road waits.</summary>
    internal bool Asking => _page == Page.Open;

    private static Rect HomeReach => new(Home.x + 20f, Home.y, 330f, Home.height);

    /// <param name="covering">How much of the road's own upper row a coming fight has left, or null on the road.</param>
    internal void Draw(Crawl crawl, ExpeditionState exp, float? covering = null)
    {
        if (Event.current.type == EventType.Repaint) Watch(exp, covering == null);
        if (_page is Page.Closing or Page.Closed)
        {
            DrawDone(crawl, covering);
            return;
        }
        if (_page == Page.Open) return;
        float open = Mathf.Min(_open, covering ?? 1f), flag = Mathf.Max(open, 1f - (covering ?? 1f));
        bool wayOut = exp.Quest?.CanRetreat != false;   // DD1: some plot quests can't be abandoned
        DrawBand(open, wayOut ? flag : open);
        Gui.At(Art.Overlay("quest_log.png"), Seal.x, Seal.y);
        DrawWords(open);
        if (!wayOut || flag <= 0f) return;
        bool free = covering == null && open > .5f && crawl.CanLeaveExpedition && !UiRoot.ModalOpen;
        if (!Flag(flag, free, S.Lore?.Text("retreat_raid_tooltip") ?? "Abandon Quest")) return;
        AskBox.Ask(exp.Quest?.RetreatKillCount > 0
                ? S.Lore?.Text("retreat_raid_party_kill_darkestdungeon_confirm_question")
                    ?? "The fiends are closing in and a random hero must give their life to ensure the others will escape from the Darkest Dungeon. Really abandon quest?"
                : S.Lore?.Text("retreat_confirm_raid_question")
                    ?? "Are you sure you want to retreat? The heroes will suffer the stress of defeat...",
            S.Lore?.Text("retreat_confirm_raid_answer_yes"), S.Lore?.Text("retreat_confirm_raid_answer_no"), () => D.Leave());
    }

    /// <summary>The corner in a fight, at this opacity: DD2 has no way to run outside its Kingdoms, DD1 has this one.</summary>
    internal void DrawInFight(ExpeditionState exp, float shown)
    {
        if (exp == null || shown <= 0f) return;
        var mouse = Event.current.mousePosition;
        if (Event.current.type == EventType.Repaint) Watch(exp, free: false);
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, shown);
        string why = Dd2Combat.WhyNoRetreat();
        bool wayOut = why != "Not now";
        DrawBand(_open, wayOut ? 1f : _open);
        Gui.At(Art.Overlay("quest_log.png"), Seal.x, Seal.y);
        DrawWords(_open);
        if (wayOut)
        {
            bool open = why == null && shown >= 1f;
            string words = why ?? $"Retreat ({Gui.Num(Dd2Combat.RetreatChance(S.Rules) * 100f, "0")}%)";
            bool key = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Q
                || UnityEngine.InputSystem.Keyboard.current?.qKey.wasPressedThisFrame == true;
            if (open && key && Event.current.type == EventType.KeyDown) Event.current.Use();
            if ((Flag(1f, open, words) || open && key) && !Dd2Combat.TryRetreat(S.Rules)) Gui.Announce("The retreat fails!");
        }
        GUI.color = old;
    }

    private void Watch(ExpeditionState exp, bool free)
    {
        float now = Time.unscaledTime, passed = Time.unscaledDeltaTime;
        var (done, of) = QuestProgress.Count(exp);
        if (_of != exp)
        {
            _of = exp;
            _page = exp.QuestComplete ? Page.Closed : Page.None;
            _name = QuestText.Name(exp.Quest, id => S.Lore?.Text(id));
            _open = 0f;
            _glance = now + Glance;   // what the quest asks for, as it begins
            _goal = null;
        }
        if (_goal == null || done != _done)
        {
            if (_goal != null) _glance = now + Glance;
            _done = done;
            _goal = QuestProgress.Goal(exp.Quest, exp.Goal, id => S.Lore?.Text(id));
            if (of > 0) _goal = _goal.TrimEnd('.') + $": {done} / {of}";
        }
        bool wanted = now < _glance || (_open > 0f ? Area : Seal).Contains(Event.current.mousePosition) && !UiRoot.ModalOpen;
        _open = Mathf.MoveTowards(_open, wanted ? 1f : 0f, passed / Fade);

        if (exp.QuestComplete && _page == Page.None) _page = Page.Due;
        free &= _page == Page.Due && !UiRoot.ModalOpen && D.Crawl?.CanLeaveExpedition == true && !D.DoorTransitioning && !D.FightComing
            && D.FadeAlpha <= .001f && ExpeditionViewStage.Instance?.IsCrossing(exp) != true;
        if (!free) _freeSince = -1f;
        else if (_freeSince < 0f) _freeSince = now;
        else if (now - _freeSince >= Settle)
        {
            _page = Page.Open;
            _since = now;
            Dd1Audio.Play("/general/party/quest_goal_complete");
        }
        if (_page == Page.Closing && now - _since >= Disappear) _page = Page.Closed;
    }

    // ---- the seal, its ribbon and its words ----

    /// <summary>DD1's brush stroke behind the seal: the ribbon the flag is pinned to, and the band for the words, as long as
    /// they need.</summary>
    private void DrawBand(float words, float ribbon)
    {
        if (Event.current.type != EventType.Repaint || Art.Overlay("quest_log_glow.png") is not { } glow) return;
        const float tail = 90f;
        float w = glow.width, longer = Mathf.Max(0f, WordsWidth() - 210f);
        Part(0f, Ribbon, Glow.x, Ribbon, ribbon);
        Part(Ribbon, w - tail - Ribbon, Glow.x + Ribbon, w - tail - Ribbon + longer, words);
        Part(w - tail, tail, Glow.x + w - tail + longer, tail, words);

        void Part(float from, float take, float x, float wide, float shown)
        {
            if (shown <= 0f) return;
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * shown);
            GUI.DrawTextureWithTexCoords(new Rect(x, Glow.y, wide, Glow.height), glow, new Rect(from / w, 0f, take / w, 1f));
            GUI.color = old;
        }
    }

    private float WordsWidth() => Mathf.Max(ExpeditionSkin.Width(_name ?? "", 27f, heading: true), ExpeditionSkin.Width(_goal ?? "", 21f));

    private void DrawWords(float shown)
    {
        if (shown <= 0f) return;
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * shown);
        float wide = WordsWidth() + 12f;
        Gui.Text(new Rect(122f, 42f, wide, 32f), _name, 27f, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(122f, 72f, wide, 28f), _goal, 21f, Gui.Dd1Text, TextAnchor.MiddleLeft);
        GUI.color = old;
    }

    /// <summary>DD1's white flag on the ribbon, its words beside it under the pointer.</summary>
    private static bool Flag(float shown, bool open, string words)
    {
        var r = Gui.RetreatPlace;
        bool hover = r.Contains(Event.current.mousePosition);
        var old = GUI.color;
        float grey = open ? 1f : .45f;
        GUI.color = new Color(grey, grey, grey, old.a * shown);
        var place = hover && open ? new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f) : r;
        if (Art.Panel("retreat_button.png") is { } flag) GUI.DrawTexture(place, flag);
        else Gui.Fill(new Rect(r.x + 10f, r.y + 10f, 44f, 44f), new Color(.2f, .05f, .05f, .9f));
        GUI.color = new Color(old.r, old.g, old.b, old.a * shown);
        if (hover)
            ExpeditionSkin.OutlinedHeading(new Rect(r.xMax + 8f, r.y + 14f, 420f, 36f), words, 23f,
                new Color(Gui.Dd1Name.r, Gui.Dd1Name.g, Gui.Dd1Name.b, GUI.color.a));
        GUI.color = old;
        return open && Gui.Hotspot(r);
    }

    // ---- the goal is met ----

    /// <summary>What stays on the road of a quest that is done: DD1's broken seal, and one click home.</summary>
    private void DrawDone(Crawl crawl, float? covering)
    {
        float now = Time.unscaledTime, came = _page == Page.Closing ? now - _since : 60f;
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * Mathf.Clamp01(came / .4f) * (covering ?? 1f));
        SpineGui.Play("fx", "quest_complete_seal", "idle_exploration", now, SealMiddle);
        Gui.At(Art.Overlay("quest_complete.png"), DoneSeal.x, DoneSeal.y);
        bool open = covering == null && crawl.CanLeaveExpedition && !UiRoot.ModalOpen, hover = open && HomeReach.Contains(Event.current.mousePosition);
        var fade = GUI.color;
        ExpeditionSkin.OutlinedHeading(new Rect(134f, 48f, 360f, 36f), Words("str_quest_complete_banner", "Quest Complete!"), 30f,
            new Color(Gui.Gold.r, Gui.Gold.g, Gui.Gold.b, fade.a));
        float grey = covering != null || crawl.CanLeaveExpedition ? 1f : .45f;
        GUI.color = new Color(grey, grey, grey, fade.a);
        if (Art.Panel("quest_return_to_hamlet.png") is { } home)
            GUI.DrawTexture(hover ? new Rect(Home.x - 4f, Home.y - 2f, Home.width + 8f, Home.height + 4f) : Home, home);
        GUI.color = fade;
        var ink = hover ? Color.white : Gui.Dd1Name;
        ExpeditionSkin.OutlinedHeading(new Rect(Home.xMax - 18f, Home.y + 16f, 300f, 36f),
            Words("str_return_to_hamlet_tooltip", "Return to Hamlet"), 25f, new Color(ink.r, ink.g, ink.b, fade.a));
        GUI.color = old;
        if (!crawl.CanLeaveExpedition && covering == null && HomeReach.Contains(Event.current.mousePosition))
            Gui.Tip("Collect all quest items before returning.");
        if (open && Gui.Hotspot(HomeReach)) D.Leave();
    }

    /// <summary>DD1's page for a goal that is met: the crest unfolds, and the party goes home or goes on.</summary>
    internal void DrawPage()
    {
        if (_page is not (Page.Open or Page.Closing)) return;
        float now = Time.unscaledTime, t = now - _since;
        bool open = _page == Page.Open;
        float veil = open ? Mathf.Clamp01(t / .25f) : 1f - Mathf.Clamp01(t / (Disappear * .6f));
        Gui.Fill(Gui.WholeWindow, new Color(0f, 0f, 0f, .62f * veil));
        if (!open) SpineGui.Play("fx", "quest_complete_crest", "disappear", t, Crest, end: SpineEnd.Vanish);
        else if (t < Appear) SpineGui.Play("fx", "quest_complete_crest", "appear", t, Crest, end: SpineEnd.Stay);
        else SpineGui.Play("fx", "quest_complete_crest", "idle", t - Appear, Crest);
        if (!open) return;
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((t - .2f) / .25f));
        ExpeditionSkin.OutlinedHeading(new Rect(Crest.x - 350f, Crest.y - 4f, 700f, 60f), Words("str_quest_complete_banner", "Quest Complete!"),
            48f, new Color(Gui.Gold.r, Gui.Gold.g, Gui.Gold.b, GUI.color.a), TextAnchor.MiddleCenter);
        if (Art.Panel("quest_complete_choice_shared_frame.png") is { } frame)
            GUI.DrawTexture(new Rect(Crest.x - frame.width / 2f, Crest.y + 55f, frame.width, frame.height), frame);
        bool home = Choice(-300f, "quest_return_to_hamlet.png", Words("str_return_to_hamlet_tooltip", "Return to Hamlet"));
        bool on = Choice(0f, "quest_continue_raid.png", Words("str_continue_raid_tooltip", "Continue Adventuring"));
        GUI.color = old;
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { Event.current.Use(); on = true; }
        if (t < Appear || !home && !on) return;
        _page = on ? Page.Closing : Page.Closed;
        _since = now;
        if (home) D.Leave();
    }

    /// <summary>One half of the frame's band, from this far right of the crest: all of it takes the click.</summary>
    private static bool Choice(float left, string picture, string words)
    {
        var reach = new Rect(Crest.x + left, Crest.y + 80f, 300f, 87f);
        var middle = new Vector2(reach.x + (left < 0f ? 104f : 46f), Crest.y + 123f);
        bool hover = reach.Contains(Event.current.mousePosition);
        float grow = hover ? 1.08f : 1f;
        if (Art.Panel(picture) is { } art)
            GUI.DrawTexture(new Rect(middle.x - art.width * grow / 2f, middle.y - art.height * grow / 2f, art.width * grow, art.height * grow), art);
        Gui.Text(new Rect(middle.x + 40f, middle.y - 32f, 150f, 64f), words, 23f, hover ? Gui.Gold : Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        return Gui.Hotspot(reach);
    }

    private static string Words(string id, string otherwise) => S.Lore?.Text(id) is { Length: > 0 } dd1 ? dd1 : otherwise;
}
