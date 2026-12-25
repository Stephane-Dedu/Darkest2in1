using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor.Events;
using Assets.Code.Combat;
using Assets.Code.Combat.Events;
using Assets.Code.Combat.Queries;
using Assets.Code.Events;
using Assets.Code.Skill.Events;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

internal static partial class CrawlSceneryCheck
{
    internal static readonly bool BattleChecking = Environment.GetCommandLineArgs().Contains("-dd3-expedition-battle-check");
    private static Queue<int> _battleRoute;
    private static int _battleRoom, _battleHall, _battleTile, _nextRoom;
    private static uint[] _battleParty;
    private static int _attacks;
    private static float _nextBattleAction;
    private static string _battleId;

    // Choose a generated room fight reachable without first starting a different hall fight.
    private static Queue<int> BattleRoute(DungeonMap map, int start)
    {
        var parents = new Dictionary<int, int> { [start] = -1 };
        var todo = new Queue<int>();
        todo.Enqueue(start);
        while (todo.Count > 0)
        {
            int room = todo.Dequeue();
            if (map.Room(room).HasBattle && !map.Room(room).Cleared)
            {
                var path = new Stack<int>();
                for (int id = room; id != start; id = parents[id]) path.Push(id);
                return new Queue<int>(path);
            }
            foreach (int hall in map.Room(room).CorridorIds)
            {
                var corridor = map.Corridor(hall);
                int next = corridor.Other(room);
                if (parents.ContainsKey(next) || map.Room(next).IsSecret ||
                    corridor.Tiles.Any(t => t.Content == HallContent.Battle && !t.Resolved)) continue;
                parents[next] = room;
                todo.Enqueue(next);
            }
        }
        throw new InvalidOperationException("No unobstructed route to a generated battle room");
    }

    private static void CheckGeneratedBattle(Driver d)
    {
        var exp = d.Expedition;
        var view = ExpeditionViewStage.Instance;
        switch (_step)
        {
            case 1:
                if (!ViewReady(d) || !view.HasGates(exp)) return;
                _battleRoute = BattleRoute(exp.Map, exp.RoomId);
                _battleRoom = _battleRoute.Last();
                _battleParty = exp.Party.Select(d.Party.Guid).ToArray();
                CurioCapture("expedition-start");
                Advance("generated-room-route-" + string.Join("-", _battleRoute), d, 350, .5f);
                break;
            case 350:
                if (!ViewReady(d) || view.IsCrossing(exp) || !view.HasGates(exp)) return;
                _nextRoom = _battleRoute.Dequeue();
                d.SelectMapRoom(_nextRoom);
                Require(view.IsCrossing(exp), "Selected room exit did not open");
                Advance("depart-origin", d, 351, .5f);
                break;
            case 351:
                if (!ViewReady(d) || view.IsCrossing(exp)) return;
                Require(!exp.InRoom && exp.HeadingRoomId == _nextRoom, "Wrong generated corridor");
                if (d.Crawl.IsBlocked)
                {
                    if (d.Crawl.CurrentTile.Content == HallContent.Obstacle) d.ClearObstacle();
                    else if (d.Crawl.CurrentTile.Content == HallContent.Trap) d.DisarmTrap();
                    else throw new InvalidOperationException("Unexpected blocking encounter on generated route");
                    return;
                }
                if (d.Crawl.CanEnterDoor(_nextRoom))
                {
                    if (_nextRoom == _battleRoom)
                    {
                        _battleHall = exp.CorridorId;
                        _battleTile = exp.TileIndex;
                        CurioCapture("before-battle-door");
                    }
                    Advance("at-threshold", d, 352, .6f);
                    break;
                }
                int before = exp.TileIndex;
                d.Step(true);
                if (exp.TileIndex != before) Advance("ordinary-hall-step", d, 351, d.StepAnimationSeconds + .15f);
                break;
            case 352:
                Require(d.EnterDoor(_nextRoom), "Generated room refused its door");
                Advance("enter-room", d, _nextRoom == _battleRoom ? 353 : 350, .6f);
                break;
            case 353:
                if (d.Phase != Phase.Fighting || !Dd1Backdrop.Ready || Dd2Combat.CoverAlpha > .001f) return;
                Require(exp.InRoom && exp.RoomId == _battleRoom && exp.CameFromCorridorId == _battleHall &&
                    exp.CameFromTileIndex == _battleTile && Dd2Combat.InPlace, "Battle moved away from the selected room");
                _battleId = Dd2Combat.LastBattleId;
                Require(!string.IsNullOrEmpty(_battleId) && Dd1Backdrop.Snapshot != null, "Missing native encounter or snapshot");
                CurioCapture("room-fight");
                Advance("fight-snapshot-" + Dd1Backdrop.Snapshot.name + "-" + _battleId, d, 354, .5f);
                break;
            case 354:
                Require(Dd1Backdrop.Snapshot?.name == "DD3Expedition3DSnapshot", "Native fight captured the flat fallback instead of the destination's 3D scene");
                EventManager.AddListener<EventSkillFinalizeResults>(OnBattleSkill);
                Advance("native-turns", d, 355, .2f);
                break;
            case 355:
                if (d.Phase == Phase.Fighting)
                {
                    PlayExpeditionTurn(d);
                    return;
                }
                EventManager.RemoveListener<EventSkillFinalizeResults>(OnBattleSkill);
                Require(d.Phase == Phase.Crawling && _attacks > 0 && !Dd2Combat.Retreated &&
                    exp.RoomId == _battleRoom && d.Crawl.CurrentRoom.Cleared && exp.PendingEncounter == null &&
                    exp.CameFromCorridorId == _battleHall && exp.CameFromTileIndex == _battleTile,
                    "Victory did not return to the cleared room and its incoming endpoint");
                Advance("room-after-victory", d, 356, .6f);
                break;
            case 356:
                if (!ViewReady(d) || view.IsCrossing(exp)) return;
                Require(exp.Party.Select(d.Party.Guid).SequenceEqual(_battleParty), "Returning heroes changed identity");
                CurioCapture("after-victory");
                if (d.Crawl.LastSpoils is { } spoils) d.DismissSpoils(spoils);
                Advance("victory-reviewed", d, 357, .6f);
                break;
            case 357:
                d.SelectMapRoom(exp.Map.Corridor(_battleHall).Other(_battleRoom));
                Require(view.IsCrossing(exp), "The return gate did not open");
                Advance("back-to-hall", d, 358, .6f);
                break;
            case 358:
                if (!ViewReady(d) || view.IsCrossing(exp)) return;
                Require(!exp.InRoom && exp.CorridorId == _battleHall && exp.TileIndex == _battleTile,
                    "Wrong corridor endpoint on leaving the cleared room");
                CurioCapture("returned-hall");
                Advance("original-endpoint", d, 359, .6f);
                break;
            case 359:
                _done = true;
                Plugin.Log.LogInfo($"[expedition battle] PASS generated {_battleId}, room {_battleRoom}, hall {_battleHall} tile {_battleTile}, {_attacks} finalized party skills, 3D destination snapshot and return");
                break;
        }
    }

    private static void OnBattleSkill(EventSkillFinalizeResults result)
    {
        if (!OwnsSession || _battleParty == null || !_battleParty.Contains(result.PerformerGuid)) return;
        _attacks++;
        Plugin.Log.LogInfo($"[expedition battle] native skill {result.SkillId}; hero {result.PerformerGuid}; targets {string.Join(",", result.TargetGuids)}");
    }

    private static void PlayExpeditionTurn(Driver d)
    {
        if (Time.unscaledTime < _nextBattleAction || Dd2Combat.Returning) return;
        var combat = SingletonMonoBehaviour<CombatBhv>.Instance;
        if (combat == null || combat.CurrentBattleState != BattleState.IN_TURN_SELECT) return;
        uint guid = combat.CurrentActorGuid;
        if (!d.Party.Guids.Contains(guid)) return;
        _nextBattleAction = Time.unscaledTime + 1;
        var skills = Dd2Api.Actor(guid).GetEquippedCombatSkillIds();
        var wounded = _battleParty.Where(t => Dd2Api.Actor(t) is { IsLiving: true } hero &&
                hero.HpRaw <= hero.CurrentHpMax * .4f)
            .OrderBy(t => Dd2Api.Actor(t).HpRaw / (float)Math.Max(1, Dd2Api.Actor(t).CurrentHpMax)).ToList();
        if (wounded.Count > 0)
        {
            foreach (string heal in skills.Where(id => id == "pd_battlefield_medicine" || id == "gr_absinthe"))
            {
                if (!QueryIsValidSkill.Trigger(guid, heal).IsValid) continue;
                EventSkillSelectionChanged.Trigger(true, guid, heal, true, false);
                var legal = QuerySelectedSkillTargets.Trigger(guid, heal).m_ValidTargetActorGuids;
                uint patient = wounded.FirstOrDefault(legal.Contains);
                if (patient == 0) continue;
                EventSelectActor.Trigger(patient, true);
                return;
            }
        }
        string clearingSkill = null;
        uint blockingCorpse = 0;
        foreach (string id in skills)
        {
            if (!QueryIsValidSkill.Trigger(guid, id).IsValid) continue;
            EventSkillSelectionChanged.Trigger(true, guid, id, true, false);
            var targets = QuerySelectedSkillTargets.Trigger(guid, id).m_ValidTargetActorGuids;
            foreach (uint target in targets.Where(t => !_battleParty.Contains(t) && Dd2Api.Actor(t) != null)
                         .OrderBy(t => Dd2Api.Actor(t).HpRaw))
            {
                var actor = Dd2Api.Actor(target);
                if (actor.ActorDataId?.Contains("corpse") == true)
                {
                    if (clearingSkill == null) { clearingSkill = id; blockingCorpse = target; }
                    continue;
                }
                EventSelectActor.Trigger(target, true);
                return;
            }
        }
        // When every remaining enemy is out of reach, a legal hit on a corpse can bring it forward.
        if (clearingSkill != null)
        {
            EventSkillSelectionChanged.Trigger(true, guid, clearingSkill, true, false);
            EventSelectActor.Trigger(blockingCorpse, true);
            return;
        }
        Plugin.Log.LogInfo($"[expedition battle] pass: hero {guid}, equipped {string.Join(",", skills)}");
        EventBattlePass.Trigger(guid);
    }
}
