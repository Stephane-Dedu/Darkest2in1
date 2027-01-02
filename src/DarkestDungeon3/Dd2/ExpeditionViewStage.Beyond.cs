using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// Beyond the altar of the past (<see cref="Altar"/>, <see cref="PaintedPasts"/>). When every fire of the place is out, the dark place burns
/// away from the altar's eye as a picture does, and behind it is the room of DD1's where the old boss was at home; its own light comes
/// up while the party looks round. He is fought there. When he is dead that room burns away in its turn, and the altar's place is back.
/// Without the pack, or while the room is not ready, all happens in the dark round the altar as <see cref="TickPast"/> says.
///
/// What burns is the last picture of the place without the party (<see cref="BurningSheet"/>).
/// </summary>
internal sealed partial class ExpeditionViewStage
{
    private const float LightsAfter = .06f, LightSeconds = 1.45f;
    /// <summary>How long the party stays where he fell, once nothing is left to read there.</summary>
    private const float Lingers = 1.1f;
    /// <summary>How long the party waits for the altar's place, should it not be at hand any more.</summary>
    private const float DoorPatience = 5f;
    /// <summary>How light the room beyond must be before he comes out.</summary>
    private const float LightEnough = .22f;
    private const float EyeOfAltar = 2.05f;

    private bool _beyond, _keep, _kept;
    private float _doorWaits = -1f, _staysUntil;
    private Vector2 _burnsFrom = new(960f, 380f);
    private readonly BurningSheet _sheet = new();

    /// <summary>The place on show has no exits, no curios and no floor marks of the map's: the camp, and the room beyond the altar.</summary>
    private bool Apart => _atCamp || _beyond;

    /// <summary>One place burns away before another.</summary>
    private bool Burning => _sheet.Burning;

    private float FarNow => _sheet.Far(Far);

    /// <summary>The old boss waits for the room beyond to open and its light to come up.</summary>
    internal bool BeyondOpens(Driver driver) => WantsPast(driver) && _painted && _geometry != null && Beyond(driver) is { } room && _shelf?.Failed(room) != true
        && !(_beyond && !Burning && _past <= LightEnough);

    /// <summary>The party is still there, or on its way back: nobody leaves before the altar's place stands again.</summary>
    internal bool BeyondHolds => _beyond || Burning;

    /// <summary>The room behind the altar that stands where the party is, or null. Once the old boss is dead and the party back, it is gone.</summary>
    private ExpeditionViewPack.Scene Beyond(Driver driver)
    {
        if (_catalog?.Pasts is not { Count: > 0 } rooms || driver?.Expedition is not { InRoom: true } exp || driver.Crawl?.CurrentRoom is not { CurioId: Altar.CurioId } here
            || here.Cleared && !BeyondHolds) return null;
        return Altar.Boss(exp.Quest) is { } boss && rooms.TryGetValue(boss.Key, out var room) ? room : null;
    }

    private void TickBeyond(Driver driver, bool wanted)
    {
        var exp = driver?.Expedition;
        var room = Beyond(driver);
        if (room == null || PaintedCamps.Holds(exp) && !wanted || IsCrossing(exp)) { CloseBeyond(); return; }
        if (Burning)
        {
            if (_sheet.BurnOn()) StopBurning();
            return;
        }
        if (driver.Phase != Phase.Crawling && _geometry != null)                // nothing changes behind a fight
        {
            _staysUntil = Time.unscaledTime + Lingers;
            return;
        }
        bool stays = _beyond && !WantsPast(driver) && Lingering(driver);
        bool want = WantsPast(driver) || stays;
        if (want == _beyond) { _keep = _kept = false; _doorWaits = -1f; return; }
        if (_geometry == null)
        {
            // Read back in the middle of it: the party is where it was.
            if (_catalog != null) Cross(want, burns: false);
            return;
        }
        if (want && _past < 1f || _shot.On) return;
        var next = want ? room : _catalog.Cast(exp)?.Here(exp).Place;
        if (_shelf?.Get(next) == null || TextureFor(exp) == null)
        {
            if (_doorWaits < 0f) _doorWaits = Time.unscaledTime;
            if (!want && Time.unscaledTime - _doorWaits > DoorPatience) Cross(false, burns: false);
            return;
        }
        if (_kept) Cross(want, burns: true);
        else _keep = true;
    }

    /// <summary>His body is there, and perhaps something to take or to read.</summary>
    private bool Lingering(Driver driver)
    {
        if (driver.Crawl.LastSpoils != null || Ui.UiRoot.ModalOpen || Dd2Combat.Returning || Dd2Combat.CoverAlpha > 0f || Shade > 0f) _staysUntil = Time.unscaledTime + Lingers;
        return Time.unscaledTime < _staysUntil;
    }

    private void Cross(bool there, bool burns)
    {
        _burnsFrom = EyeOnPicture();
        (_beyond, _keep, _kept, _doorWaits) = (there, false, false, -1f);
        if (!burns) { _past = 0f; return; }
        _past = 1f;
        _sheet.Light(_burnsFrom, Driver.Instance.Expedition.Seed + (there ? 1 : 2));
        Plugin.Log.LogInfo("[expedition3d] " + (there ? "the altar opens" : "the past closes"));
        if (there) Dd1Audio.Play("/general/items/torch");
    }

    /// <summary>Where the altar's eye is on the picture, or would be (points of 1920 x 720, y upwards).</summary>
    private Vector2 EyeOnPicture()
    {
        foreach (var stand in _standing)
        {
            if (!IsAltar(stand) || _camera == null) continue;
            var at = (_camera.projectionMatrix * _camera.worldToCameraMatrix).MultiplyPoint(Origin + new Vector3(stand.X, EyeOfAltar, stand.Z));
            return new Vector2(Mathf.Clamp((at.x + 1f) * 960f, 200f, 1720f), Mathf.Clamp((at.y + 1f) * 360f, 120f, 600f));
        }
        return _burnsFrom;
    }

    /// <summary>How far the light of the place on show is from what it should be. Beyond, it comes up behind the fire.</summary>
    private float PastStep(bool wanted)
    {
        float step = Mathf.Min(.1f, Time.unscaledDeltaTime);
        if (Burning && _sheet.Burnt < LightsAfter) return _past;
        return wanted && !_beyond ? Mathf.MoveTowards(_past, 1f, step / OutSeconds) : Mathf.MoveTowards(_past, 0f, step / (_beyond ? LightSeconds : BackSeconds));
    }

    /// <summary>The picture of the place that is about to burn.</summary>
    private void KeepPicture(RenderTexture picture)
    {
        if (!_keep || _kept || picture == null) return;
        _sheet.Keep(picture);
        _kept = true;
    }

    private void DrawBurning(Matrix4x4 space, Camera cam) => _sheet.Draw(space, cam, _camera, _paints.Plain);

    private void StopBurning()
    {
        _sheet.PutOut();
        _gatesChanged = true;               // one picture more, without the last flakes
    }

    private void CloseBeyond()
    {
        if (Burning) StopBurning();
        (_beyond, _keep, _kept, _doorWaits) = (false, false, false, -1f);
    }

    private void ReleaseBeyond()
    {
        CloseBeyond();
        _sheet.Release();
    }
}
