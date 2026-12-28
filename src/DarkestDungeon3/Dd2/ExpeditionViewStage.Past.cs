using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// What an altar of the past does to the place round it (<see cref="Altar"/>). While nobody has touched it, it only glows.
/// Then every fire and lamp of the place goes out, and the altar is the one light left while the old boss stands there.
/// When he is dead the place gets its own light back.
/// </summary>
internal sealed partial class ExpeditionViewStage
{
    private const float OutSeconds = 1.5f, BackSeconds = 2.6f;
    /// <summary>How long the altar flares up when it is touched, and how large its light is (scene units).</summary>
    private const float FlareSeconds = 1.1f, HaloSize = 5.2f, HaloHeight = 1.75f, HaloBehind = .35f;

    /// <summary>What is left of the place's paint, and the light that falls on whoever stands there.</summary>
    private static readonly Color PastShade = new(.42f, .29f, .29f);
    private static readonly HeroLight PastLight = new(1f, .84f, .80f,
        new HeroLight.Lamp(1.55f, .56f, .34f, .62f, .3f, .55f), new HeroLight.Lamp(.52f, .30f, .44f, -.75f, .35f, .3f));
    private static readonly Color HaloColour = new(1f, .22f, .08f);
    /// <summary>What falls on the altar itself then: its eyes and signs shine, its flesh is hardly there, and the old boss stands out before it.</summary>
    private static readonly HeroLight NightOnAltar = new(.21f, .14f, .15f,
        new HeroLight.Lamp(.42f, .13f, .08f, .62f, .3f, .55f), new HeroLight.Lamp(.20f, .10f, .16f, -.75f, .35f, .3f));

    private float _past, _wokenAt = -100f;
    private bool _pastWanted;
    private Mesh _haloMesh;
    private Material _haloPaint;
    private Texture2D _haloPicture;
    private MaterialPropertyBlock _haloTint;

    /// <summary>The place's light is still going out. The old boss waits for the dark.</summary>
    internal bool PastComing(Driver driver) => WantsPast(driver) && _painted && _geometry != null && _past < 1f;

    /// <summary>The dark round the altar has a light of its own: the torch darkens it no further.</summary>
    private static bool WantsPast(Driver driver) => driver is { Phase: Phase.Crawling or Phase.Fighting }
        && driver.Crawl?.CurrentRoom is { CurioId: Altar.CurioId, CurioTaken: true, Cleared: false };

    private void TickPast(Driver driver)
    {
        bool wanted = WantsPast(driver) && _painted && _geometry != null;
        if (wanted && !_pastWanted) _wokenAt = Time.unscaledTime;
        _pastWanted = wanted;
        if (driver?.Expedition is not { InRoom: true }) { _past = 0f; return; }     // the place itself was left
        _past = Mathf.MoveTowards(_past, wanted ? 1f : 0f, Mathf.Min(.1f, Time.unscaledDeltaTime) / (wanted ? OutSeconds : BackSeconds));
    }

    /// <summary>A part of the place while its light goes out: how much of it is left, and in which colour.</summary>
    private (float Strength, Color Paint) Faded(in SceneMesh part)
    {
        float left = part.Part.Kind switch
        {
            // The fires die first, one a little after the other.
            PaintedScenery.Kind.Fire or PaintedScenery.Kind.Sparks or PaintedScenery.Kind.Flame or PaintedScenery.Kind.Glow
                => 1f - Mathf.Clamp01(_past * 2.6f - .9f * Mathf.Repeat(part.Index * .381966f, 1f)),
            PaintedScenery.Kind.Shaft => 1f - Mathf.Clamp01(_past * 1.6f),
            _ => 1f,
        };
        return (left, Color.Lerp(Color.white, PastShade, Mathf.SmoothStep(0f, 1f, _past)));
    }

    private static bool IsAltar(in SceneStand stand) => stand.Name == Altar.CurioId;

    /// <summary>One that waits stands in the place on show: its light is never still.</summary>
    private bool AltarGlows
    {
        get
        {
            foreach (var stand in _standing) if (IsAltar(stand) && !stand.Used && stand.Place == _choice) return true;
            return false;
        }
    }

    /// <summary>How bright the altar's own light is: a slow breath while it waits, a flare when it is touched, and then a
    /// restless flame as long as the past stands before it.</summary>
    private float AltarLight(in SceneStand stand)
    {
        float now = Time.unscaledTime;
        if (_pastWanted)
        {
            float flare = Mathf.Clamp01(1f - (now - _wokenAt) / FlareSeconds);
            return .72f + .1f * Mathf.Sin(now * 5.3f) + .06f * Mathf.Sin(now * 13.7f) + 1.1f * flare * flare;
        }
        return stand.Used ? .72f * _past : .34f + .1f * Mathf.Sin(now * 1.7f);
    }

    /// <summary>The light round the altar, for a camera that sees the place through <paramref name="space"/>.</summary>
    private void DrawHalo(in SceneStand stand, Matrix4x4 space, Camera cam)
    {
        float light = AltarLight(stand);
        if (light <= .01f) return;
        float size = HaloSize * (.92f + .16f * light);
        Shed(HaloColour * light, space * Matrix4x4.TRS(new Vector3(stand.X, HaloHeight, stand.Z + HaloBehind), Quaternion.identity, new Vector3(size, size, 1f)), cam);
    }

    private void Shed(Color light, Matrix4x4 pose, Camera cam)
    {
        if (_haloMesh == null) MakeHalo();
        _haloTint.SetColor("_BaseColor", light);
        Graphics.DrawMesh(_haloMesh, pose, _haloPaint, Layer, cam, 0, _haloTint, ShadowCastingMode.Off, receiveShadows: false, null,
            LightProbeUsage.Off, null);
    }

    /// <summary>A great fire on an object lights the air about it and the ground before it, never the same for long.</summary>
    private void DrawBlaze(in SceneStand stand, (float X, float Y, float Z, float Tall) fire, Matrix4x4 space, Camera cam)
    {
        float now = Time.unscaledTime + stand.X, light = (.86f + .08f * Mathf.Sin(now * 7.3f) + .06f * Mathf.Sin(now * 13.1f + 1f)) * CloseLight * (1f - .8f * _past);
        var at = new Vector3(stand.X + fire.X, fire.Y + fire.Tall * .34f, stand.Z + fire.Z - .3f);
        Shed(new Color(1f, .40f, .11f) * (.40f * light), Round(at, 3.7f * fire.Tall, 3.7f * fire.Tall, Quaternion.identity), cam);
        Shed(new Color(1f, .66f, .28f) * (.52f * light), Round(at, 1.35f * fire.Tall, 1.6f * fire.Tall, Quaternion.identity), cam);
        Shed(new Color(1f, .44f, .14f) * (.55f * light), Round(new Vector3(at.x, .03f, stand.Z - .5f), 3.4f * fire.Tall, 2.1f * fire.Tall, Quaternion.Euler(90f, 0f, 0f)), cam);

        Matrix4x4 Round(Vector3 middle, float wide, float high, Quaternion turned) => space * Matrix4x4.TRS(middle, turned, new Vector3(wide, high, 1f));
    }

    private void MakeHalo()
    {
        const int Side = 64;
        var dots = new Color32[Side * Side];
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float dx = (x + .5f) / Side * 2f - 1f, dy = (y + .5f) / Side * 2f - 1f;
                float light = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                byte v = (byte)(255f * light * light * (.45f + .55f * light));
                dots[y * Side + x] = new Color32(v, v, v, 255);
            }
        _haloPicture = new Texture2D(Side, Side, TextureFormat.RGBA32, mipChain: false, linear: false)
        {
            name = "DD3 the altar's light", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        _haloPicture.SetPixels32(dots);
        _haloPicture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _haloPaint = Shine(_haloPicture);
        _haloPaint.name = "DD3 the altar's light";
        _haloPaint.renderQueue = SeeThrough + ExitsAfter - 2;
        _haloTint = new MaterialPropertyBlock();
        _haloMesh = new Mesh
        {
            name = "DD3 the altar's light",
            vertices = new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f), new Vector3(-.5f, .5f, 0f), new Vector3(.5f, .5f, 0f) },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };
        _haloMesh.RecalculateBounds();
    }

    private void ReleaseHalo()
    {
        foreach (var owned in new Object[] { _haloMesh, _haloPaint, _haloPicture }) if (owned != null) Destroy(owned);
        _haloMesh = null;
        _haloPaint = null;
        _haloPicture = null;
        _past = 0f;
        _pastWanted = false;
    }
}
