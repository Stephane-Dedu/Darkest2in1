using System;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// A scroll does not pop up beside the party: it fades in while it settles into its place. One that was away for a moment,
/// or another one in its place, starts over.
/// </summary>
internal sealed class ScrollEntrance
{
    private const float Seconds = .22f, Above = 30f;

    private object _scroll;
    private float _since;
    private int _seen = -10;

    /// <summary>Draw the scroll within this, every frame it is up. <paramref name="sound"/> is what it opens with.</summary>
    public Place Enter(object scroll, string sound = null)
    {
        if (!Equals(scroll, _scroll) || Time.frameCount - _seen > 1)
        {
            _since = Time.unscaledTime;
            if (sound != null) Dd1Audio.Play(sound);
        }
        (_scroll, _seen) = (scroll, Time.frameCount);
        float left = 1f - Mathf.Clamp01((Time.unscaledTime - _since) / Seconds);
        return new Place(left * left);
    }

    public readonly struct Place : IDisposable
    {
        private readonly Color _colour;
        private readonly Matrix4x4 _matrix;

        internal Place(float away)
        {
            (_colour, _matrix) = (GUI.color, GUI.matrix);
            if (away <= 0f) return;
            GUI.color = new Color(_colour.r, _colour.g, _colour.b, _colour.a * (1f - away));
            GUI.matrix = _matrix * Matrix4x4.Translate(new Vector3(0f, -Above * away, 0f));
        }

        public void Dispose() => (GUI.color, GUI.matrix) = (_colour, _matrix);
    }
}
