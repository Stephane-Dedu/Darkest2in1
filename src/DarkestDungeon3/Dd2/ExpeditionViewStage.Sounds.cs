using System.Collections.Generic;
using System.IO;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>What the place that is shown gives its sound.</summary>
internal sealed partial class ExpeditionViewStage
{
    private readonly List<FireSound.Fire> _fires = new();
    private (List<SceneMesh>, bool, int) _firesOf;

    /// <summary>The hall or room that stands here, by the name of its scenery. Null at camp and while nothing is up.</summary>
    internal string SceneName => _geometry == null || _atCamp || _choice == null ? null : Path.GetFileNameWithoutExtension(_choice.File);

    /// <summary>How its fires are heard from where the camera is.</summary>
    internal (float Loudness, float Pan) FiresHeard
    {
        get
        {
            if (_geometry == null || _atCamp || _choice == null) return default;
            if (_firesOf != (_sceneMeshes, _mirrored, _times))
            {
                _firesOf = (_sceneMeshes, _mirrored, _times);
                _fires.Clear();
                foreach (var part in _sceneMeshes)
                {
                    if (part.Part.Kind != PaintedScenery.Kind.Fire) continue;
                    var middle = part.Local.MultiplyPoint3x4(part.Mesh.bounds.center);
                    for (int n = 0; n < _times; n++)
                        _fires.Add(new FireSound.Fire(ExpeditionPassage.SceneryX(middle.x, _choice.Start, _choice.End, _mirrored) + n * (_choice.End - _choice.Start), middle.z,
                            part.Mesh.bounds.size.y));
                }
            }
            float across = _choice.Width / 1920f;
            return FireSound.Heard(_fires, _viewX + (960f - _choice.AnchorX) * across, 960f * across);
        }
    }
}
