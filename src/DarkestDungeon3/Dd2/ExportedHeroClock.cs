using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Animation.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

namespace DarkestDungeon3.Dd2;

/// <summary>Read the presentation DD2 is actually evaluating, including Timeline takeover.</summary>
internal sealed class ExportedHeroClock
{
    /// <summary>What DD2 shows of its own hero right now.</summary>
    internal readonly struct Moment
    {
        internal readonly string Name;           // the animation clip
        internal readonly float Progress;        // through that clip, 0..1
        internal readonly bool Timeline;         // a skill's timeline plays it, not the hero's animator
        internal readonly float Since, Total;    // seconds since that timeline struck, and how long it takes in all

        internal Moment(string name, float progress, bool timeline = false, float since = 0f, float total = 0f) =>
            (Name, Progress, Timeline, Since, Total) = (name, progress, timeline, since, total);
    }

    internal static readonly Moment Standing = new("crusader_idle_A", 0f);

    private TimelineAsset _timeline;
    private readonly List<(string Name, double Start, double End)> _parts = new();
    private float _total;
    private readonly List<AnimatorClipInfo> _playing = new();
    private AnimationClip _clip;
    private string _clipName;

    internal Moment Read(ActorBhv actor, Animator animator)
    {
        if (actor.GetAnimatorWeightFromPlayableDirector() > .5f)
        {
            Cut(actor.GetCurrentTimelineAsset());
            double time = actor.GetPlayableDirectorTime();
            for (int i = _parts.Count - 1; i >= 0; i--)
            {
                var (name, start, end) = _parts[i];
                if (time < start || time > end + .001) continue;
                if (string.IsNullOrEmpty(name)) break;
                return new Moment(name, Mathf.Clamp01((float)((time - start) / (end - start))), timeline: true,
                    (float)(time - _parts[0].Start), _total);
            }
        }
        bool next = animator.IsInTransition(0) && animator.GetNextAnimatorClipInfoCount(0) > 0;
        var info = next ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        _playing.Clear();
        if (next) animator.GetNextAnimatorClipInfo(0, _playing);
        else animator.GetCurrentAnimatorClipInfo(0, _playing);
        AnimationClip clip = null;
        float most = -1f;
        foreach (var playing in _playing)
            if (playing.weight > most) (clip, most) = (playing.clip, playing.weight);
        if (clip == null) return new Moment(Standing.Name, Mathf.Clamp01(info.normalizedTime));
        if (clip != _clip) (_clip, _clipName) = (clip, clip.name);
        return new Moment(_clipName, Mathf.Clamp01(info.normalizedTime));
    }

    private void Cut(TimelineAsset timeline)
    {
        if (timeline == _timeline) return;
        _timeline = timeline;
        _parts.Clear();
        if (timeline == null) return;
        foreach (var clip in timeline.GetOutputTracks().OfType<AnimationTrack>().Where(t => !t.mutedInHierarchy)
                     .SelectMany(t => t.GetClips()).OrderBy(c => c.start))
        {
            var animation = clip.asset as AnimationPlayableAsset;
            _parts.Add((animation?.clip?.name ?? (animation as AnimationOverridePlayableAsset)?.DefaultClip?.SubObjectName, clip.start, clip.end));
        }
        _total = _parts.Count == 0 ? 0f : (float)(_parts.Max(p => p.End) - _parts[0].Start);
    }
}
