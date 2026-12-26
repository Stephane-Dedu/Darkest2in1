using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor.Events;
using Assets.Code.Combat;
using Assets.Code.Combat.Queries;
using Assets.Code.Events;
using Assets.Code.Skill.Events;
using Assets.Code.Source;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// Unsaved native fixture (-dd3-expedition-hall-battle-check): walk the generated Sprawl map to its nearest hall fight
/// with an Abomination in the party. Checks that the in-place snapshot shows the encounter square's settled camera,
/// that the hall camera does not move when the fight hands back, and that a transformed Abomination walks on in
/// human form. Rounds C2 and C3 in PARITY.md.
/// </summary>
internal static partial class CrawlSceneryCheck
{
    // A nested holder initializes on first use: the main file's ViewChecking initializer runs before this file's fields.
    private static class HallBattleFlag { internal static readonly bool On = Environment.GetCommandLineArgs().Contains("-dd3-expedition-hall-battle-check"); }
    internal static bool HallBattleChecking => HallBattleFlag.On;
    private const string Transform = "abm_transform", Human = "abm_mode_human", Beast = "abm_mode_beast";
    private static Queue<int> _hallRooms;
    private static int _hallFight = -1, _hallTarget = -1, _hallFightTile = -1;
    private static uint _abomination;
    private static bool _transformTried, _transformed;
    private static string _transformRoute;
    private static float _snapshotX;
    private static Texture _snapshotBefore;

    private static void CheckGeneratedHallBattle(Driver d)
    {
        var exp = d.Expedition;
        var view = ExpeditionViewStage.Instance;
        switch (_step)
        {
            case 1:
                if (!ViewReady(d) || !view.HasGates(exp)) return;
                Require(GeneratedRoutes.ToHallBattle(exp.Map, exp.RoomId, out var rooms, out _hallFight), "No generated hall fight reachable without another fight");
                _hallRooms = new Queue<int>(rooms);
                _battleParty = exp.Party.Select(d.Party.Guid).ToArray();
                string abomination = exp.Party.Single(id => exp.HeroClasses[id] == "abomination");
                _abomination = d.Party.Guid(abomination);
                Require(Dd2Api.Actor(_abomination)?.ActorDataMode?.Id == Human, "The Abomination did not start in human form");
                CurioCapture("expedition-start");
                Advance($"generated-hall-route-{string.Join("-", rooms)}-hall-{_hallFight}", d, 390, .5f);
                break;
            case 390:
                if (!ViewReady(d) || view.IsCrossing(exp)) return;
                _hallTarget = _hallRooms.Count > 0 ? _hallRooms.Dequeue() : exp.Map.Corridor(_hallFight).Other(exp.RoomId);
                if (_hallRooms.Count == 0 && _hallTarget == exp.Map.Corridor(_hallFight).Other(exp.RoomId))
                    _hallFightTile = GeneratedRoutes.FirstFightTile(exp.Map, _hallFight, exp.RoomId);
                d.SelectMapRoom(_hallTarget);
                Require(view.IsCrossing(exp), "Selected room exit did not open");
                Advance("depart-room-" + exp.RoomId, d, 391, .5f);
                break;
            case 391:
                if (!ViewReady(d) || view.IsCrossing(exp)) return;
                Require(!exp.InRoom && exp.HeadingRoomId == _hallTarget, "Wrong generated corridor");
                bool fightLeg = _hallFightTile >= 0;
                if (fightLeg) Require(exp.CorridorId == _hallFight, "The fight corridor was not the one entered");
                if (d.Crawl.IsBlocked)
                {
                    if (d.Crawl.CurrentTile.Content == HallContent.Obstacle) d.ClearObstacle();
                    else if (d.Crawl.CurrentTile.Content == HallContent.Trap) d.DisarmTrap();
                    else throw new InvalidOperationException("Unexpected blocking encounter on the generated route");
                    return;
                }
                if (!fightLeg && d.Crawl.CanEnterDoor(_hallTarget))
                {
                    Require(d.EnterDoor(_hallTarget), "Generated room refused its door");
                    Advance("enter-room-" + _hallTarget, d, 390, .6f);
                    break;
                }
                int before = exp.TileIndex;
                _snapshotBefore = Dd1Backdrop.Snapshot;
                d.Step(true);
                if (d.Phase == Phase.Fighting)
                {
                    Require(fightLeg && exp.CorridorId == _hallFight && exp.TileIndex == _hallFightTile && Dd2Combat.InPlace,
                        $"The fight started on hall {exp.CorridorId} tile {exp.TileIndex}, not the routed square");
                    EventManager.AddListener<EventSkillFinalizeResults>(OnBattleSkill);
                    EventManager.AddListener<EventSkillFinalizeResults>(OnHallSkill);
                    Advance("hall-fight-step", d, 392, 0);
                    break;
                }
                if (exp.TileIndex != before) Advance("ordinary-hall-step", d, 391, d.StepAnimationSeconds + .15f);
                break;
            case 392:
                // Poll each frame: the crawl hands its frame to the fight on a repaint, so this Update still sees the
                // camera of the captured frame (the stage renders again only after Driver.Update).
                Require(d.Phase == Phase.Fighting, "The hall fight ended before its snapshot");
                if (Dd1Backdrop.Snapshot == null || Dd1Backdrop.Snapshot == _snapshotBefore) return;
                Require(Dd1Backdrop.Snapshot.name == "DD3Expedition3DSnapshot", "The hall fight captured the flat fallback instead of the 3D hall");
                Require(view.HallCamera(d, out float drawn, out float focus, out float settled), "No finished 3D hall frame at the fight");
                Plugin.Log.LogInfo($"[expedition hall battle] snapshot camera x={drawn:R} focus={focus:R}; settled x={settled:R}; tile {exp.TileIndex}");
                Require(focus == 0 && Math.Abs(drawn - settled) < 1e-4f,
                    $"The hall fight froze camera x={drawn} (focus {focus}), not the encounter square's settled x={settled}");
                _snapshotX = drawn;
                _battleId = Dd2Combat.LastBattleId;
                Advance("hall-snapshot-" + _battleId, d, 393, 0);
                break;
            case 393:
                if (!Dd1Backdrop.Ready || Dd2Combat.CoverAlpha > .001f) return;
                CurioCapture("hall-fight");
                Advance("hall-fight-shown", d, 394, .2f);
                break;
            case 394:
                if (d.Phase == Phase.Fighting)
                {
                    PlayHallTurn(d);
                    return;
                }
                EventManager.RemoveListener<EventSkillFinalizeResults>(OnBattleSkill);
                EventManager.RemoveListener<EventSkillFinalizeResults>(OnHallSkill);
                var square = exp.Map.Corridor(_hallFight).Tiles[_hallFightTile];
                Require(d.Phase == Phase.Crawling && _attacks > 0 && !Dd2Combat.Retreated && exp.PendingEncounter == null &&
                    !exp.InRoom && exp.CorridorId == _hallFight && exp.TileIndex == _hallFightTile &&
                    (square.Content != HallContent.Battle || square.Resolved),
                    "Victory did not return to the resolved encounter square");
                Advance("hall-after-victory", d, 395, .8f);
                break;
            case 395:
                if (!ViewReady(d) || view.IsCrossing(exp)) return;
                Require(exp.Party.Select(d.Party.Guid).SequenceEqual(_battleParty), "Returning heroes changed identity");
                Require(view.HallCamera(d, out float after, out float lens, out _), "No finished 3D hall frame after the fight");
                Require(lens == 0 && Math.Abs(after - _snapshotX) < 1e-4f,
                    $"The hall camera moved from x={_snapshotX} to x={after} when the fight handed back");
                string data = Dd2Api.Actor(_abomination)?.ActorDataMode?.Id, drawnForm = HeroStage.Instance?.DrawnForm(_abomination);
                Plugin.Log.LogInfo($"[expedition hall battle] after victory: data form {data}, stage form {drawnForm}, transformed={_transformed} via {_transformRoute ?? "none"}");
                Require(data == Human && drawnForm == Human, $"The Abomination walks on as {drawnForm} with data form {data}");
                CurioCapture("after-hall-victory");
                if (d.Crawl.LastSpoils is { } spoils) d.DismissSpoils(spoils);
                Advance("hall-victory-reviewed", d, 396, .6f);
                break;
            case 396:
                _done = true;
                Plugin.Log.LogInfo($"[expedition hall battle] PASS generated {_battleId}, hall {_hallFight} tile {_hallFightTile}, " +
                    $"{_attacks} finalized party skills, snapshot at the settled camera x={_snapshotX:R} kept after the fight, " +
                    $"Abomination transformed={_transformed} via {_transformRoute ?? "none"} and walks on in human form");
                break;
        }
    }

    private static void OnHallSkill(EventSkillFinalizeResults result)
    {
        if (!OwnsSession || result.PerformerGuid != _abomination || result.SkillId != Transform) return;
        _transformed = true;
        _transformRoute = "native skill";
        Plugin.Log.LogInfo($"[expedition hall battle] {Transform} finalized; data form {Dd2Api.Actor(_abomination)?.ActorDataMode?.Id}");
    }

    /// <summary>On the Abomination's first turn, transform; otherwise play the ordinary expedition turn.</summary>
    private static void PlayHallTurn(Driver d)
    {
        if (!_transformTried && Time.unscaledTime >= _nextBattleAction && !Dd2Combat.Returning)
        {
            var combat = SingletonMonoBehaviour<CombatBhv>.Instance;
            if (combat != null && combat.CurrentBattleState == BattleState.IN_TURN_SELECT && combat.CurrentActorGuid == _abomination)
            {
                _transformTried = true;
                _nextBattleAction = Time.unscaledTime + 1;
                if (QueryIsValidSkill.Trigger(_abomination, Transform).IsValid)
                {
                    EventSkillSelectionChanged.Trigger(true, _abomination, Transform, true, false);
                    EventSelectActor.Trigger(_abomination, true);
                    return;
                }
                // The skill needs the hero story unlock herostory_ABM_04, which a QA profile may lack. Change the form
                // through DD2's own mode event (as HeroPathsCheck does), which updates the data and every model.
                var actor = Dd2Api.Actor(_abomination);
                var beast = actor.ActorDataClass.Modes.Single(m => m.Id == Beast);
                var type = typeof(Assets.Code.Actor.ActorInstance).Assembly.GetType("Assets.Code.Actor.Events.EventActorChangeMode", true);
                AccessTools.Method(type, "Trigger").Invoke(null, new object[]
                    { actor.ActorGuid, -1, actor.ActorDataMode.Id, beast.Id, SourceType.DEBUG, "dd3_hall_battle_check" });
                Require(actor.ActorDataMode == beast, "The native mode event did not transform the Abomination");
                _transformed = true;
                _transformRoute = "mode event (abm_transform locked)";
                Plugin.Log.LogInfo($"[expedition hall battle] {Transform} unavailable on this profile; native mode event changed the form to {Beast}");
                return;
            }
        }
        PlayExpeditionTurn(d);
    }
}
