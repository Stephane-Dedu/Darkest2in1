using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Presentation;

public enum SpeechMood { Plain, Afflicted, Heroic }

/// <summary>One line of a hero, as long as it is waited for or being said.</summary>
public sealed class Speech
{
    public string Hero, Occasion, Line;
    /// <summary>What they do while they say it ("Fearful: refuses to act"), or null.</summary>
    public string Deed;
    public SpeechMood Mood;
    /// <summary>It explains what happens instead of an order that was given: a fight waits until it has been said.</summary>
    public bool Act;
    /// <summary>How long the hero waits for the word, in seconds.</summary>
    public float Patience = 4f;
    /// <summary>What the line does, once it is said.</summary>
    public Action Said;
    internal float Waited;
}

/// <summary>
/// One hero speaks at a time, as in DD1, whose times these are (shared/ui.layout.darkest, bark_layout). The others wait
/// for the word as long as what they wanted to say still makes sense.
/// </summary>
public sealed class TalkTurns
{
    public const float PerLetter = .03f, PerLetterRead = .06f, Shortest = 1f, In = .2f, Out = .2f, Between = .2f;
    private const float Glance = 1.8f, GlanceAfter = .5f;
    private const int Most = 4;

    private readonly List<Speech> _waiting = new();
    private float _since, _silent = Between;

    /// <summary>Who has the word, or null.</summary>
    public Speech Now { get; private set; }
    public bool Silent => Now == null && _waiting.Count == 0;

    public void Ask(Speech speech)
    {
        if (string.IsNullOrEmpty(speech?.Line)) return;
        int place = speech.Act ? _waiting.Count(s => s.Act) : _waiting.Count;
        _waiting.Insert(place, speech);
        if (_waiting.Count > Most && _waiting.FindIndex(s => !s.Act && s.Patience < float.MaxValue) is >= 0 and var least) _waiting.RemoveAt(least);
    }

    /// <summary>Time goes on. True: somebody has just begun.</summary>
    /// <param name="free">The next may begin: they can be seen, and nothing else asks for attention.</param>
    public bool Tick(float seconds, bool free)
    {
        if (Now != null)
        {
            _since += seconds;
            if (_since < Stands(Now.Line.Length) + Out) { Wait(seconds); return false; }
            Now = null;
            _silent = 0f;
        }
        else _silent += seconds;
        Wait(seconds);
        if (!free || _waiting.Count == 0 || _silent < Between) return false;
        Now = _waiting[0];
        _waiting.RemoveAt(0);
        _since = 0f;
        Now.Said?.Invoke();
        return true;
    }

    private void Wait(float seconds)
    {
        foreach (var speech in _waiting) speech.Waited += seconds;
        _waiting.RemoveAll(s => s.Waited > s.Patience);
    }

    /// <summary>It is being said, or will be.</summary>
    public bool Has(Speech speech) => speech != null && (Now == speech || _waiting.Contains(speech));

    /// <summary>The one who speaks comes to an end now.</summary>
    public void Hurry()
    {
        if (Now != null) _since = Math.Max(_since, Stands(Now.Line.Length));
    }

    public void Clear()
    {
        _waiting.Clear();
        Now = null;
        _silent = Between;
    }

    /// <summary>A fight waits: until an act has been said, as DD1 waits for every line, and for a remark until it can be read.</summary>
    public bool Holds => Now != null ? _since < (Now.Act ? Stands(Now.Line.Length) : Math.Min(Glance, Now.Line.Length * PerLetter + GlanceAfter))
        : _waiting.Any(s => s.Act);

    public static float Stands(int letters) => Math.Max(Shortest, letters * PerLetterRead);

    /// <summary>How many of the line's letters stand already.</summary>
    public int Letters => Now == null ? 0 : Math.Min(Now.Line.Length, 1 + (int)(_since / PerLetter));

    /// <summary>How much of the balloon there is, 0 to 1.</summary>
    public float Shown => Now == null ? 0f
        : Math.Min((float)Math.Sin(Math.Min(1f, _since / In) * Math.PI / 2), Math.Max(0f, Math.Min(1f, (Stands(Now.Line.Length) + Out - _since) / Out)));
}
