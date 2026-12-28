using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// What of an object lives: the arms of an altar of the past sway, wilder once it is awake. Its eyes are shut when the party
/// comes in and its candles out. Then the candles catch fire, the eyes open, look at the heroes, follow the pointer, and blink.
/// </summary>
internal sealed partial class ExpeditionViewStage
{
    private const float FirstLook = 1.3f, BetweenEyes = .45f;           // how long it sleeps on, and the second eye after the first
    private const float CandlesFirst = .8f;                             // so long before the eyes the first candle burns
    private const float BlinkSeconds = .24f, StareSeconds = 1.5f;
    private const float PointerCounts = 2.2f;                           // it loses interest in a pointer that lies still

    private sealed class Living
    {
        private readonly PropMoves _moves;
        private readonly Vector3[] _points;
        private readonly Mesh _body;
        private readonly PropGaze[] _gazes;
        private readonly float[] _open, _blinks, _glances;
        private readonly Vector2[] _toward;
        private float _clock, _unrest, _seen = -100f, _wakes;

        public Living(SceneProp prop, Mesh body, Vector3[] points)
        {
            (_moves, _body, _points) = (new PropMoves(prop), body, points);
            int eyes = 1;
            foreach (var limb in prop.Limbs) eyes = Mathf.Max(eyes, limb.Eye + 1);
            _gazes = new PropGaze[eyes];
            (_open, _blinks, _glances, _toward) = (new float[eyes], new float[eyes], new float[eyes], new Vector2[eyes]);
            Eyes = new Vector3[eyes];
            foreach (var limb in prop.Limbs) if (limb.Kind == PropLimb.Sort.Eye) Eyes[limb.Eye] = new Vector3(limb.X, limb.Y, limb.Z);
        }

        public Vector3[] Eyes { get; }

        /// <param name="roused">The past stands before it, since <paramref name="since"/>.</param>
        /// <param name="pointer">Where the pointer is from each eye (degrees), when it has just moved.</param>
        public void Live(bool roused, float since, System.Func<int, Vector2?> pointer)
        {
            float now = Time.unscaledTime, passed = Mathf.Min(.1f, Time.unscaledDeltaTime);
            if (_seen == now) return;                                    // another camera has been here in this frame
            if (now - _seen > .5f)
            {
                _wakes = now + FirstLook;
                for (int k = 0; k < _open.Length; k++) (_open[k], _blinks[k], _glances[k]) = (0f, now + 3f + k, 0f);
            }
            _seen = now;
            _unrest = Mathf.MoveTowards(_unrest, roused ? 1f : 0f, passed * .8f);
            _clock += passed * (1.05f + 1.15f * _unrest);
            bool stares = roused && now - since < StareSeconds;
            for (int k = 0; k < _gazes.Length; k++)
            {
                float open = now < _wakes + BetweenEyes * k ? 0f : stares ? 1.34f : roused ? 1.08f : 1f;
                _open[k] = Mathf.MoveTowards(_open[k], open, passed * (stares ? 5f : 1.7f));
                float blink = (now - _blinks[k]) / BlinkSeconds;
                if (blink >= 1f || stares) _blinks[k] = now + Random.Range(2.4f, 7.5f);
                if (now >= _glances[k])
                {
                    _glances[k] = now + Random.Range(1.1f, 3.8f);
                    // The heroes stand on its left and a little lower. Now and then it looks at whoever plays them.
                    _toward[k] = Random.value < .2f ? new Vector2(0f, -2f) : new Vector2(Random.Range(-33f, -19f), Random.Range(-9f, -2f));
                }
                var toward = stares ? new Vector2(0f, -1f) : k == 0 && !roused && pointer(k) is { } there ? there : _toward[k];
                float quick = 1f - Mathf.Exp(-passed * 12f);
                _gazes[k].Aside += (toward.x - _gazes[k].Aside) * quick;
                _gazes[k].Up += (toward.y - _gazes[k].Up) * quick;
                _gazes[k].Open = _open[k] * (blink is > 0f and < 1f && !stares ? Mathf.Abs(1f - 2f * blink) : 1f);
            }
            _moves.Pose(_clock, 1f + .9f * _unrest, _gazes, now - _wakes + CandlesFirst);
            var (points, to) = (_moves.Points, _moves.Now);
            for (int i = 0; i < points.Count; i++) _points[points[i]] = new Vector3(to[i * 3], to[i * 3 + 1], to[i * 3 + 2]);
            _body.vertices = _points;
        }
    }

    private Vector2 _pointer;
    private float _pointerMoved = -100f;

    /// <summary>Where the pointer is over the page.</summary>
    internal void Notice(Vector2 pointer)
    {
        if ((pointer - _pointer).sqrMagnitude < 9f) return;
        (_pointer, _pointerMoved) = (pointer, Time.unscaledTime);
    }

    private void Stir(SceneStand stand, PropShape shape, Matrix4x4 space, Camera cam)
    {
        var clip = cam.projectionMatrix * cam.worldToCameraMatrix * space * Pose(stand);
        shape.Living.Live(_pastWanted, _wokenAt, eye =>
        {
            if (Time.unscaledTime - _pointerMoved > PointerCounts || _pointer.y > 720f) return null;
            var at = clip.MultiplyPoint(shape.Living.Eyes[eye]);
            return new Vector2(Mathf.Clamp((_pointer.x - (at.x + 1f) * 960f) / 15f, -34f, 34f), Mathf.Clamp(((1f - at.y) * 360f - _pointer.y) / 15f, -20f, 20f));
        });
    }
}
