using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Combat;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal static class FightLight
{
    private const float ActorHeight = 1.9f;
    // The scenery's picture went through the road's colour table, which gives a flame's light more green and blue; what
    // falls on the enemies does not, so they get it so.
    private static readonly Color EnemyGlass = new(0.75f, 0.9f, 1.2f, 1f);
    private static readonly Dictionary<ActorBhv, ActorLamps> Enemies = new();
    private static Matrix4x4 _rest;
    private static float _nextLook;
    private static bool _failed;

    internal static void Begin(Camera camera)
    {
        _rest = camera.projectionMatrix * camera.worldToCameraMatrix;
        _nextLook = 0f;
        _failed = false;
    }

    internal static void Tick(HeroCombatPalette palette, List<ActorBhv> heroes, Camera camera)
    {
        var place = ExpeditionViewStage.Instance;
        if (_failed || place == null || palette == null || !Dd1Backdrop.ShowsPartyScene) return;
        try
        {
            foreach (var hero in heroes)
                if (hero != null) palette.Light(hero, place.LightOnFigure(ScreenX(hero.transform.position)), ActorHeight);
            if (Time.unscaledTime >= _nextLook)
            {
                _nextLook = Time.unscaledTime + 1f;
                foreach (var gone in Enemies.Keys.Where(actorBhv => actorBhv == null).ToList())
                {
                    Enemies[gone].Remove();
                    Enemies.Remove(gone);
                }
                foreach (var actor in Dd2Figures.Fighting.Select(a => a.CachedActorBhv))
                {
                    if (actor != null && actor.IsInitialized && !actor.IsLoading && !heroes.Contains(actor)
                        && !Enemies.ContainsKey(actor))
                        Enemies.Add(actor, new ActorLamps(camera));
                }
            }
            foreach (var enemy in Enemies)
            {
                if (enemy.Key != null)
                {
                    enemy.Value.Follow(enemy.Key, place.LightOnFigure(ScreenX(enemy.Key.transform.position)), ActorHeight,
                        EnemyGlass);
                }
            }
        }
        catch (Exception ex) { _failed = true; Plugin.Log.LogWarning("[fight light] off for this fight: " + ex); }
    }

    internal static void End()
    {
        foreach (var value in Enemies.Values) value.Remove();
        Enemies.Clear();
    }

    /// <summary>Where a point of the fight lies on the page, across, while the camera rests.</summary>
    internal static float ScreenX(Vector3 world)
    {
        var clip = _rest * new Vector4(world.x, world.y, world.z, 1f);
        if (clip.w <= 0.01f) return 960f;
        float s = Mathf.Min((float)Screen.width / 1920f, (float)Screen.height / 1080f);
        return ((clip.x / clip.w + 1f) * 0.5f * (float)Screen.width - ((float)Screen.width - 1920f * s) * 0.5f) / s;
    }
}
