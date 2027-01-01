using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dungeon;

public sealed class SceneLight
{
    public const string FileName = "light.json";
    public const int MaxBytes = 524288;
    private const int Numbers = 15, MaxSamples = 400;
    private readonly float _first, _step;
    private readonly HeroLight[] _samples;

    private SceneLight(float first, float step, HeroLight[] samples)
    {
        _first = first;
        _step = step;
        _samples = samples;
    }

    public HeroLight At(float x)
    {
        float at = (x - _first) / _step;
        if (!(at > 0f)) return _samples[0];
        int last = _samples.Length - 1;
        if (at >= (float)last) return _samples[last];
        int i = (int)at;
        return HeroLight.Mix(in _samples[i], in _samples[i + 1], at - (float)i);
    }

    public static Dictionary<string, SceneLight> Parse(string json)
    {
        var doc = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling =
            DuplicatePropertyNameHandling.Error });
        if ((int?)doc["version"] != 1 || !(doc["scenes"] is JObject scenes))
            throw new InvalidDataException("Scene light has the wrong version");
        var result = new Dictionary<string, SceneLight>(StringComparer.Ordinal);
        foreach (var scene in scenes.Properties())
        {
            if (!(scene.Value is JArray { Count: >= 32 } row) || (row.Count - 2) % Numbers != 0
                || (row.Count - 2) / Numbers > MaxSamples)
                throw new InvalidDataException("Scene light of " + scene.Name + " is not a whole number of steps");
            var n = new float[row.Count];
            for (int i = 0; i < n.Length; i++)
            {
                if (row[i].Type is not (JTokenType.Integer or JTokenType.Float))
                    throw new InvalidDataException("Scene light needs numbers");
                n[i] = (float)row[i];
                if (float.IsNaN(n[i]) || Math.Abs(n[i]) > 200f)
                    throw new InvalidDataException("Scene light is out of range");
            }
            if (n[1] < 0.05f) throw new InvalidDataException("Scene light needs a step");
            var samples = new HeroLight[(n.Length - 2) / Numbers];
            for (int s = 0; s < samples.Length; s++)
            {
                int o = 2 + s * Numbers;
                if (n[o] < 0.1f || n[o + 1] < 0.1f || n[o + 2] < 0.1f || n[o] > 8f || n[o + 1] > 8f || n[o + 2] > 8f)
                    throw new InvalidDataException("Scene tint is out of range");
                samples[s] = new HeroLight(n[o], n[o + 1], n[o + 2], Lamp(o + 3), Lamp(o + 9));
            }
            result.Add(scene.Name, new SceneLight(n[0], n[1], samples));
            HeroLight.Lamp Lamp(int num)
            {
                if (n[num] < 0f || n[num + 1] < 0f || n[num + 2] < 0f || n[num] > 30f || n[num + 1] > 30f
                    || n[num + 2] > 30f)
                    throw new InvalidDataException("Scene lamp is out of range");
                return new HeroLight.Lamp(n[num], n[num + 1], n[num + 2], n[num + 3], n[num + 4], n[num + 5]);
            }
        }
        return result;
    }
}
