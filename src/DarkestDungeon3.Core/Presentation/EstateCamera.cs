using System; // woven

namespace DarkestDungeon3.Core.Presentation;

public sealed class EstateCamera
{
    private const float Frequency = 3.4f;
    private readonly float[] _at = new float[6];
    private readonly float[] _speed = new float[6];
    private readonly float[] _to = new float[6];
    private bool _placed;
    public string Location { get; private set; }

    public PaintedEstate.View View =>
        new PaintedEstate.View(new HamletLayout.Point(_at[0], _at[1], _at[2]),
            new HamletLayout.Point(_at[3], _at[4], _at[5]));

    public void Lean(PaintedEstate estate, string location)
    {
        var place = location != null && estate.Places.TryGetValue(location, out var found) ? found : null;
        Location = place?.Location;
        var view = place?.Lean ?? estate.Overview;
        (_to[0], _to[1], _to[2]) = (view.Eye.X, view.Eye.Y, view.Eye.Z);
        (_to[3], _to[4], _to[5]) = (view.Look.X, view.Look.Y, view.Look.Z);
        if (_placed) return;
        _placed = true;
        Array.Copy(_to, _at, 6);
        Array.Clear(_speed, 0, 6);
    }

    public void Settle()
    {
        Array.Copy(_to, _at, 6);
        Array.Clear(_speed, 0, 6);
    }

    public void Reset()
    {
        _placed = false;
        Location = null;
    }

    public void Step(float seconds)
    {
        if (!float.IsNaN(seconds) && !float.IsInfinity(seconds) && !(seconds <= 0f))
        {
            seconds = Math.Min(seconds, 0.1f);
            float decay = (float)Math.Exp(-Frequency * seconds);
            for (int i = 0; i < 6; i++)
            {
                float error = _at[i] - _to[i];
                float push = _speed[i] + Frequency * error;
                _at[i] = _to[i] + (error + push * seconds) * decay;
                _speed[i] = (_speed[i] - Frequency * push * seconds) * decay;
            }
        }
    }
}
