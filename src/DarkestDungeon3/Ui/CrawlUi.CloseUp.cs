using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The camera goes in on a hero whose resolve is tested, as in DD1: the words first, then the hero alone with the verdict
/// and what they have to say about it. On the road the page's own picture grows into it; in a fight, which DD2 films, it
/// comes over the fight while the words stand in the dark.
/// </summary>
internal sealed partial class CrawlUi
{
    private const float Patience = 6f;          // seconds a free page may be unable to show a hero
    private const float FilmsAhead = .3f;       // in a fight the camera is at the hero this long before the page is
    private const float FightDark = .5f;
    private CloseUp _closeUp;
    private ResolveMoments.Moment _moment;
    private float _closeTime, _waited;
    private int _closeFrame;
    private bool _verdictFell, _heroRests, _pageBusy;

    /// <summary>The camera is with a hero, on the road or in a fight.</summary>
    internal bool IsClosingUp => Shot != null;

    /// <summary>The close-up that runs.</summary>
    private ICloseUp Shot => (ICloseUp)_work ?? _closeUp;

    private static bool AtCamp(ExpeditionState exp) => ExpeditionViewStage.Seated(exp);

    /// <summary>The road's page while the camera is with a hero. False: the page is the player's.</summary>
    private bool DrawCloseUp(Crawl crawl, ExpeditionState exp)
    {
        var view = PreviewCurio == null ? ExpeditionViewStage.Instance : null;
        bool repaint = Event.current.type == EventType.Repaint;
        if (_closeUp == null)
        {
            if (!repaint || ResolveMoments.Next is not { } next || !CanCloseUp(exp, view, next)) return false;
            BeginCloseUp(next);
        }
        UiRoot.ModalOpen = true;
        HurryCloseUp();
        if (!repaint) return true;
        if (view?.ClosePicture is not { } party || !StepCloseUp(exp, view, _closeUp.Near(_closeTime)))
        {
            EndCloseUp();
            return false;
        }
        DrawShot(crawl, exp, view, party);
        DrawVerdict();
        return true;
    }

    /// <summary>The scene from where the camera is, and what is left of the page round it.</summary>
    private void DrawShot(Crawl crawl, ExpeditionState exp, ExpeditionViewStage view, Texture party)
    {
        float near = view.NearShown, page = Shot.Page(_closeTime);
        if (page < 1f) DrawHeroPicture(exp, view, party, near);
        if (page >= 1f) DrawDuskyPage(crawl, exp, view, party, near);
        else if (page > 0f) Fade(page, () => DrawDuskyPage(crawl, exp, view, party, near));
        Gui.ForgetTip();
    }

    /// <summary>The road's page, growing dark while the camera is on its way.</summary>
    private void DrawDuskyPage(Crawl crawl, ExpeditionState exp, ExpeditionViewStage view, Texture party, float near)
    {
        var frame = HeroPictureRect(near);
        Gui.Fill(Gui.WholeWindow, Color.black);
        WithScene(frame, () => DrawScene(crawl, exp, ZoneBase.Of(exp.Quest.Dungeon), partyScene: party));
        DrawCloseDark(exp, view, near, frame);
        WithScene(frame, () =>
        {
            DrawHeroes(exp, partyInScene: true);
            DrawNumbers(exp, partyInScene: true, Enlarged(near));
        });
        var old = GUI.color;
        float left = 1f - Shot.Dark(_closeTime);
        GUI.color = new Color(old.r * left, old.g * left, old.b * left, old.a);
        DrawFrame(crawl, exp, Shot.Torch(_closeTime));
        GUI.color = old;
    }

    /// <summary>The same over a fight that has stopped for it.</summary>
    internal void DrawCloseUpInFight()
    {
        var exp = D.Expedition;
        var view = ExpeditionViewStage.Instance;
        bool repaint = Event.current.type == EventType.Repaint;
        if (exp == null || view == null) return;
        if (_closeUp == null)
        {
            if (!repaint) return;
            if (ResolveMoments.Of(ResolveStage.Shows) is { } stopped) BeginCloseUp(stopped);
            else
            {
                if (ResolveMoments.Next is { } next && ResolveStage.Due == 0 && !Dd2Combat.Returning) Wait(next);
                return;
            }
        }
        HurryCloseUp();
        if (!repaint) return;
        if (ResolveStage.Shows != _moment.Actor || !StepCloseUp(exp, view, _closeTime > CloseUp.Words - FilmsAhead ? 1f : 0f))
        {
            view.CloseOn(new CloseView { Hero = _moment.Actor, Size = 1f, Coloured = 1f });
            EndCloseUp();
            return;
        }
        float t = _closeTime;
        Gui.Fill(Gui.WholeWindow, new Color(0f, 0f, 0f, Mathf.Min(FightDark, _closeUp.Dark(t))));
        float cover = Mathf.Min(Mathf.Clamp01((t - CloseUp.Words) / CloseUp.In), Mathf.Clamp01((_closeUp.Ends - t) / CloseUp.Out));
        if (cover > 0f && view.NearShown >= 1f && view.ClosePicture is { } party)
        {
            if (cover >= 1f) DrawHeroPicture(exp, view, party, 1f);
            else Fade(cover, () => DrawHeroPicture(exp, view, party, 1f));
        }
        DrawVerdict();
    }

    private bool CanCloseUp(ExpeditionState exp, ExpeditionViewStage view, ResolveMoments.Moment moment)
    {
        if (_pageBusy || _sheetHeroId != null) return false;
        bool stands = view != null && !view.IsCrossing(exp) && view.Shade <= 0f && D.FadeAlpha <= 0f && Mathf.Abs(HeroStage.WalkSpeed) < .01f
            && view.PartyTextureFor(exp) != null && Rank(moment.Hero.Id) >= 0 && HeroStage.Instance.HasHeroModel(moment.Actor);
        if (!stands) Wait(moment);
        return stands;
    }

    /// <summary>The page is free, but the hero cannot be shown. After a while it is only said.</summary>
    private void Wait(ResolveMoments.Moment moment)
    {
        _waited += Time.unscaledDeltaTime;
        if (_waited < Patience) return;
        _waited = 0f;
        ResolveMoments.OnlySay(moment);
    }

    private void BeginCloseUp(ResolveMoments.Moment moment)
    {
        _moment = moment;
        _closeUp = new CloseUp(moment.Virtue, moment.Line?.Length ?? 0);
        _closeTime = _waited = 0f;
        _closeFrame = Time.frameCount;
        _verdictFell = _heroRests = false;
        Dd1Audio.Play("/general/char/resolve_test");
    }

    /// <summary>A click goes on to the verdict, and from the verdict back to the road.</summary>
    private void HurryCloseUp()
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown && !(e.type == EventType.KeyDown && e.keyCode is KeyCode.Space or KeyCode.Return or KeyCode.Escape)) return;
        _closeTime = Shot.Next(_closeTime);
        e.Use();
    }

    private void TickCloseTime()
    {
        if (_closeFrame == Time.frameCount) return;
        _closeFrame = Time.frameCount;
        _closeTime += Mathf.Min(.1f, Time.unscaledDeltaTime);
    }

    /// <summary>One frame further. False: it is over.</summary>
    private bool StepCloseUp(ExpeditionState exp, ExpeditionViewStage view, float near)
    {
        TickCloseTime();
        float t = _closeTime;
        if (t >= _closeUp.Ends) return false;
        if (!_verdictFell && t >= CloseUp.Words)
        {
            _verdictFell = true;
            ResolveMoments.Fall(_moment);
            HeroStage.Instance?.Act(_moment.Actor, _moment.Virtue ? "resolute" : "meltdown");
        }
        if (!_heroRests && t >= _closeUp.Leaves)
        {
            _heroRests = true;
            HeroStage.Instance?.Rest(_moment.Actor);
        }
        if (near > 0f)
            view.CloseOn(new CloseView
            {
                Hero = _moment.Actor, X = HeroFormation.X(Mathf.Max(0, Rank(_moment.Hero.Id)), AtCamp(exp) && D.Phase == Phase.Crawling),
                Near = near, Size = _closeUp.Size(t), Dark = _closeUp.Dark(t), Coloured = _closeUp.Coloured(t), Graded = _closeUp.Graded(t),
                Grade = _moment.Virtue ? CloseColours.Grade.Virtue : CloseColours.Grade.Affliction,
            });
        return true;
    }

    private void EndCloseUp()
    {
        if (!_verdictFell) ResolveMoments.Fall(_moment);
        else if (!_heroRests) HeroStage.Instance?.Rest(_moment.Actor);
        ResolveMoments.Seen(_moment);
        _closeUp = null;
        _moment = null;
    }

    // ---- what it draws ----

    /// <summary>Where the scene's picture lies; at the hero a little larger than the page, so that it can shake.</summary>
    private Rect HeroPictureRect(float near)
    {
        var (x, y, width, height) = CloseUp.Picture(near);
        var (shakeX, shakeY) = Shot.Shudder(_closeTime);
        float more = .012f * near;
        return new Rect(x - width * more / 2f + shakeX, y - height * more / 2f + shakeY, width * (1f + more), height * (1f + more));
    }

    private void DrawHeroPicture(ExpeditionState exp, ExpeditionViewStage view, Texture party, float near)
    {
        var frame = HeroPictureRect(near);
        Gui.Fill(Gui.WholeWindow, Color.black);
        GUI.DrawTexture(frame, party);
        DrawCloseDark(exp, view, near, frame);
    }

    private void DrawCloseDark(ExpeditionState exp, ExpeditionViewStage view, float near, Rect frame)
    {
        var old = GUI.color;
        // A camp has no torch whose dark could close in.
        if (AtCamp(exp)) GUI.color = new Color(old.r, old.g, old.b, old.a * near);
        if (_work != null) Darkness.Around(view.TorchOver(exp.Light), near, frame, WorkNight);
        else Darkness.Around(view.TorchOver(exp.Light), near, frame);
        GUI.color = old;
    }

    private void DrawVerdict()
    {
        float t = _closeTime;
        string tested = Dd1Format.Fill(Session.Current?.Lore?.Text("resolve_test") ?? "%s's Resolve is Tested...", _moment.Hero.Name);
        DrawLarge(new Rect(110f, 190f, 1700f, 100f), tested, 62f, Dd1Palette.Get("title", Gui.Dd1Name), _closeUp.WordsShown(t), 1f);
        var (shown, larger) = _closeUp.Verdict(t);
        if (shown <= 0f) return;
        var colour = _moment.Virtue ? Dd1Palette.Get("virtue", new Color(.88f, .87f, .81f)) : Dd1Palette.Get("afflicted", new Color(.69f, .1f, 0f));
        DrawLarge(new Rect(110f, 880f, 1700f, 130f), _moment.Words, 112f, colour, shown, larger);
        string what = Session.Current?.Lore?.Text((_moment.Virtue ? "str_virtue_description_" : "str_affliction_description_") + _moment.Trait);
        if (what != null)
            Gui.Text(new Rect(360f, 1008f, 1200f, 40f), what, 24f, new Color(.80f, .78f, .72f, shown * Mathf.Clamp01((t - CloseUp.Words - .25f) / .3f)),
                TextAnchor.MiddleCenter);
        var (letters, stands) = _closeUp.Line(t);
        if (stands > 0f)
            Balloon.Draw(new Vector2(1172f, 318f), _moment.Line, letters, _moment.Virtue ? Balloon.Mood.Heroic : Balloon.Mood.Afflicted, 1.35f, stands);
    }

    /// <summary>Words that fall into their place: drawn larger about their middle and coming to rest.</summary>
    private static void DrawLarge(Rect at, string words, float size, Color colour, float shown, float larger)
    {
        if (shown <= 0f) return;
        var canvas = GUI.matrix;
        var middle = (Vector3)at.center;
        if (larger != 1f) GUI.matrix = canvas * Matrix4x4.TRS(middle * (1f - larger), Quaternion.identity, new Vector3(larger, larger, 1f));
        ExpeditionSkin.OutlinedHeading(at, words, size, new Color(colour.r, colour.g, colour.b, shown), TextAnchor.MiddleCenter);
        GUI.matrix = canvas;
    }

    /// <summary>A part of the page that is laid out for the scene's strip, drawn where the scene's picture lies now.</summary>
    private static void WithScene(Rect frame, System.Action draw)
    {
        var canvas = GUI.matrix;
        GUI.matrix = canvas * Matrix4x4.TRS(new Vector3(frame.x, frame.y, 0f), Quaternion.identity,
            new Vector3(frame.width / 1920f, frame.height / 720f, 1f));
        draw();
        GUI.matrix = canvas;
    }

    /// <summary>A whole page at this opacity. It is put together first: its parts one by one would show through each other.</summary>
    private static void Fade(float shown, System.Action draw)
    {
        var page = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
        try
        {
            Paint(page, draw);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, shown);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, Gui.W, Gui.H), page, FightBackdropLayout.Canvas(page.width, page.height));
            GUI.color = old;
        }
        finally { RenderTexture.ReleaseTemporary(page); }
    }
}
