using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// DD1's dungeon crawl: walking corridors square by square, spending light, taking hallway stress, tripping
/// traps, eating, scouting, and stopping for fights. Fights themselves happen in DD2's combat; the caller
/// reports the outcome back with <see cref="ResolveBattle"/>.
/// </summary>
public sealed class Crawl
{
    public ExpeditionState State { get; }
    private readonly CrawlRules _rules;
    private readonly IParty _party;
    private readonly CrawlContent _content;
    private readonly List<CrawlEvent> _events = new();

    public Crawl(ExpeditionState state, CrawlRules rules, IParty party, CrawlContent content = null)
    {
        State = state;
        _rules = rules;
        _party = party;
        _content = content;
        State.PendingCurio?.RestoreLootLinks();
    }

    /// <summary>The untouched curio where the party stands (room or hall square), if any.</summary>
    public string CurioHere =>
        State.InRoom
            ? (!IsBlocked && FadedMemory.Here(State) ? FadedMemory.CurioId : CurrentRoom.CurioId != null && !CurrentRoom.CurioTaken && !IsBlocked ? CurrentRoom.CurioId : null)
            : (CurrentTile is { Content: HallContent.Curio, Resolved: false } t ? t.ContentId : null);

    /// <summary>
    /// A hero investigates the curio here, optionally using an item on it. Loot goes into the pack; whatever
    /// doesn't fit comes back in <paramref name="overflow"/> for the player to sort out, as in DD1.
    /// </summary>
    public CurioReport InteractCurio(string heroId, string itemId, out List<LootDrop> overflow) => Lay(heroId, itemId, null, out overflow);

    /// <summary>The hero who cannot keep their hands off the curio here. Nobody goes on before they have laid them on it (<see cref="GiveIn"/>).</summary>
    public Urge Drawn { get; private set; }

    /// <summary>Nothing else has to be settled first.</summary>
    public bool MayGiveIn => Drawn != null && Free;

    /// <summary>They do it, with bare hands and nobody's leave. What a thief finds the party does not see again.</summary>
    public CurioReport GiveIn(out List<LootDrop> overflow)
    {
        overflow = new List<LootDrop>();
        if (!MayGiveIn) return null;
        var urge = Drawn;
        Drawn = null;
        return Lay(urge.HeroId, null, urge, out overflow);
    }

    /// <summary>They think better of it.</summary>
    public void HoldBack() => Drawn = null;

    /// <summary>What draws a hero to curios. The plugin sets this; without it nobody is drawn to anything.</summary>
    public Func<string, IEnumerable<Urge>> Urges;

    /// <summary>The party stands before a curio nobody has touched: somebody may not be able to resist.</summary>
    private void Tempt(string curio, bool isGoal, HallTile tile = null, int roomId = -1)
    {
        if (Urges == null || isGoal || curio is null or FadedMemory.CurioId or Altar.CurioId || _content?.Curios == null) return;
        var tags = _content.Curios.TagsOf(curio);
        var party = _party.Alive.Select(h => Urges(h).Where(u => Compulsion.Speaks(u, tags)).ToList()).ToList();
        if (party.All(felt => felt.Count == 0) || Compulsion.Decide(party, tags, NextRng()) is not { } urge) return;
        Drawn = urge;
        Emit(CrawlEventType.Compelled, tile: tile, roomId: roomId, contentId: curio, heroId: urge.HeroId);
    }

    private CurioReport Lay(string heroId, string itemId, Urge urge, out List<LootDrop> overflow)
    {
        overflow = new List<LootDrop>();
        if (!CanNavigate || heroId == null || !_party.Alive.Contains(heroId)) return null;
        string curio = CurioHere;
        if (curio == null) return null;
        if (curio is FadedMemory.CurioId or Altar.CurioId) return null; // the encounter controller owns entry; supplies cannot consume it

        bool isGoal = State.InRoom ? CurrentRoom.IsQuestGoal : CurrentTile.IsQuestGoal;
        if (isGoal && State.Goal?.CurioName != null)   // the opening raid's goal is a room, and the chest in it a chest
        {
            var questReport = InteractQuestCurio(curio, heroId, itemId);
            overflow.AddRange(questReport.LeftBehind);
            return State.PendingCurio = questReport;
        }
        if (_content?.Curios == null) return null;
        // An item that does nothing on this curio, or one the pack no longer holds, must not spend the curio as an
        // investigation by hand: DD1 says nothing happens and leaves both the item and the curio.
        if (itemId != null && (State.Pack.Count(itemId) <= 0 || !_content.Curios.UsefulItems(curio).Contains(itemId))) return null;

        var report = _content.Curios.Resolve(curio, heroId, itemId, State, _party, NextRng(), _rules.Band(State.Light).TreasureDrawsIncrease / 100f);
        report.Urge = urge;
        if (State.InRoom) CurrentRoom.CurioTaken = true;
        else CurrentTile.Resolved = true;
        if (report.Summoned != null && Summon(report.Summoned)) return report;   // no scroll: the fight is the answer
        if (report.Light != 0f) ChangeLight(report.Light);
        var pickRng = NextRng();
        if (report.OutcomeType == "Loot")
        {
            if (_content.Curios.IsTreasure(curio) && _content.Dark != null)
                report.Loot.AddRange(_content.Dark.InChest(_content.Loot, State.Light, State.Quest?.Difficulty ?? 1, State.Quest?.Dungeon, pickRng));
            report.Loot = InThisLight(report.Loot);
        }
        for (int i = 0; i < report.Loot.Count; i++) report.Loot[i] = LootDrop.ResolveTrinket(report.Loot[i], TrinketOfRarity, pickRng);
        if (urge?.KeepsLoot == true) (report.Kept, report.Loot) = (report.Loot, new List<LootDrop>());

        foreach (var drop in report.Loot.ToList())
        {
            var taken = State.Pack.Take(drop, _content.Items);
            if (taken == drop) continue;
            if (taken != null) report.Loot.Insert(report.Loot.IndexOf(drop), taken);
            overflow.Add(drop);
            report.LeftBehind.Add(drop);
        }
        return State.PendingCurio = report;
    }

    /// <summary>
    /// A curio called somebody up (DD1: a torch laid on the Shambler's Altar). All light goes out, and he falls on the
    /// party where it stands. False when no table knows that fight: then it was a curio like any other.
    /// </summary>
    private bool Summon(string mash)
    {
        if (State.InRoom || CurrentTile == null) return false;
        var called = _content?.Battles?.NamedEncounter(State.Quest?.Dungeon, State.Quest?.Difficulty ?? 1, mash, NextRng());
        if (called == null || called.Count == 0) return false;
        ChangeLight(-State.Light);
        CurrentTile.Visitor = called[0];
        State.FightMonsters = null;
        EmitBattle(CrawlEventType.Battle, CurrentTile, corridor: true, NextRng());
        return true;
    }

    /// <summary>
    /// The rare visitors (DD1 monster classes) who may come before long: somebody a curio in this hall calls up, or one
    /// who wants the light or the pack nearly as they are now. For what has to be read before they do; rolls nothing.
    /// </summary>
    public List<string> VisitorsNear()
    {
        if (_content?.Battles == null || State.Ended || State.Quest == null) return new List<string>();
        var near = _content.Battles.VisitorsNear(State.Quest.Dungeon, State.Quest.Difficulty, "hall", State.Light, PackFill, State.VisitorsMet);
        if (CurrentCorridor is { } hall)
            foreach (var tile in hall.Tiles.Where(t => t.Content == HallContent.Curio && !t.Resolved))
                foreach (string mash in _content.Curios?.Summons(tile.ContentId) ?? Enumerable.Empty<string>())
                    near.AddRange(_content.Battles.NamedMonsters(State.Quest.Dungeon, State.Quest.Difficulty, mash));
        if (Visitor is { } here) near.Add(here);
        return near.Distinct().ToList();
    }

    public CurioReport LastCurio => State.PendingCurio;

    public bool DismissCurio(CurioReport report)
    {
        if (State.Ended || report == null || report != LastCurio || !CanLeave(report.LeftBehind)) return false;
        LeaveTrinkets(report.LeftBehind);
        State.PendingCurio = null;
        return true;
    }

    /// <summary>Somebody picks up what the party leaves lying (<see cref="Shrieker"/>).</summary>
    private void LeaveTrinkets(IEnumerable<LootDrop> left) =>
        State.LeftTrinkets.AddRange(left.Where(d => d.Type == "trinket" && !LootDrop.IsTrinketRarity(d.Id)).Select(d => d.Id));

    /// <summary>DD1's loot scroll: take as much of a waiting drop as fits, retaining its remainder.</summary>
    public bool TakeLeftBehind(List<LootDrop> leftBehind, int index, List<LootDrop> taken = null)
    {
        if (State.Ended || leftBehind == null || index < 0 || index >= leftBehind.Count) return false;
        var drop = leftBehind[index];
        var amount = State.Pack.Take(drop, _content.Items);
        if (amount == null) return false;
        if (amount == drop) leftBehind.RemoveAt(index);
        taken?.Add(amount);
        if (State.Goal?.Type == "gather")
        {
            if (State.PendingCurio is { OutcomeType: "Quest" } report)
                report.Text = $"Quest objective {QuestCurioProgress(State)}/{State.Goal.Amount}.";
            CheckQuest();
        }
        return true;
    }

    /// <summary>Gather progress is held quest items; activation progress is resolved quest curios.</summary>
    public static int QuestCurioProgress(ExpeditionState state) => state?.Goal?.Type == "gather"
        ? string.IsNullOrEmpty(state.Goal.QuestItem) ? 0 : state.Pack.Count(ItemCatalog.QuestKey(state.Goal.QuestItem))
        : state?.GoalProgress ?? 0;

    /// <summary>DD1: shift+click throws away what lies in that cell, the whole stack (quest items can't be).</summary>
    public bool Discard(string key, int stack = 1)
    {
        if (State.Ended || string.IsNullOrEmpty(key) || IsQuestItem(key)) return false;
        return State.Pack.TryUse(key, Math.Max(1, Math.Min(stack, State.Pack.Count(key))));
    }

    /// <summary>DD1 won't close a loot scroll that still holds a quest item.</summary>
    public static bool CanLeave(IEnumerable<LootDrop> leftBehind) => leftBehind == null || !leftBehind.Any(d => IsQuestItem(d.Key));

    /// <summary>Explicit returns wait for events/camp to finish and respect the quest's retreat policy.</summary>
    public bool CanLeaveExpedition => CanNavigate
        && (State.QuestComplete || State.Quest?.CanRetreat != false);

    public bool TryLeave()
    {
        if (!CanLeaveExpedition) return false;
        if (State.QuestComplete) State.Ended = true;
        else Retreat();
        return State.Ended;
    }

    private static bool IsQuestItem(string key) => key != null && key.StartsWith("quest_item+", StringComparison.Ordinal);

    /// <summary>The item an inventory-activate quest curio needs (e.g. holy water for a corrupted altar), or null.</summary>
    public string QuestItemNeededHere
    {
        get
        {
            bool isGoal = CurioHere != null && (State.InRoom ? CurrentRoom.IsQuestGoal : CurrentTile.IsQuestGoal);
            return isGoal && State.Goal is { NeedsItem: true } g ? ItemCatalog.QuestKey(g.StartingItems[0].Id) : null;
        }
    }

    private CurioReport InteractQuestCurio(string curio, string heroId, string itemId)
    {
        var goal = State.Goal;
        var report = new CurioReport { CurioId = curio, HeroId = heroId, OutcomeType = "Quest" };
        if (goal.NeedsItem)
        {
            string needed = ItemCatalog.QuestKey(goal.StartingItems[0].Id);
            if (itemId != needed || !State.Pack.TryUse(needed))
            {
                report.OutcomeType = "NeedsItem";
                report.Text = $"Something is needed here: {goal.StartingItems[0].Id.Replace('_', ' ')}.";
                return report;   // left untouched; the party can come back with the item
            }
            report.ItemUsed = needed;
        }
        else if (goal.Type == "gather" && goal.QuestItem != null)
        {
            var drop = new LootDrop { Type = "quest_item", Id = goal.QuestItem, Amount = 1 };
            report.Loot.Add(drop);
            if (_content?.Items == null || !State.Pack.TryTake(drop, _content.Items)) report.LeftBehind.Add(drop);
        }

        State.GoalProgress++;
        report.Text = $"Quest objective {QuestCurioProgress(State)}/{goal.Amount}.";
        if (State.InRoom) CurrentRoom.CurioTaken = true;
        else CurrentTile.Resolved = true;
        CheckQuest();
        return report;
    }

    /// <summary>Walk past a curio without touching it.</summary>
    public void SkipCurio()
    {
        if (!CanNavigate) return;
        if (CurioHere is FadedMemory.CurioId or Altar.CurioId) return;
        // A quest curio is never skipped for good: the quest needs it.
        if (State.InRoom) { if (CurrentRoom.CurioId != null && !CurrentRoom.IsQuestGoal) CurrentRoom.CurioTaken = true; }
        else if (CurrentTile is { Content: HallContent.Curio, IsQuestGoal: false } t) t.Resolved = true;
    }

    private DungeonMap Map => State.Map;

    public Room CurrentRoom => State.InRoom ? Map.Room(State.RoomId) : null;
    public Corridor CurrentCorridor => State.CorridorId >= 0 ? Map.Corridor(State.CorridorId) : null;
    public HallTile CurrentTile => !State.InRoom && CurrentCorridor != null ? CurrentCorridor.Tiles[State.TileIndex] : null;

    private bool HasPendingEvent => State.Hungry || State.PendingCurio != null || State.PendingSpoils != null || State.PendingEncounter != null;

    /// <summary>Traversal waits for the current event, loot, camp or encounter to finish, and for a hero who cannot leave a curio alone.
    /// Destination obstacles are separate: the party may still back away from an unopened obstacle or trap.</summary>
    public bool CanNavigate => Free && Drawn == null;
    private bool Free => !State.Ended && !HasPendingEvent && State.Camp == null;

    public bool CanEnterDoor(int roomId)
    {
        if (!CanNavigate || State.InRoom || CurrentCorridor == null) return false;
        var c=CurrentCorridor;
        if (c.Tiles.Count==0 || State.TileIndex<0 || State.TileIndex>=c.Tiles.Count || roomId<0 || roomId>=Map.Rooms.Count) return false;
        bool atEnd=(roomId==c.RoomA && State.TileIndex==0) || (roomId==c.RoomB && State.TileIndex==c.Tiles.Count-1);
        if (!atEnd) return false;
        return !IsBlocked || (roomId!=State.HeadingRoomId && CurrentTile.Content!=HallContent.Battle);
    }

    /// <summary>Room entry is an explicit door interaction, never a side effect of walking beyond a hall.</summary>
    public List<CrawlEvent> EnterDoor(int roomId)
    {
        _events.Clear();
        if (!CanEnterDoor(roomId)) return Blocked();
        if (roomId == State.HeadingRoomId && State.HungerRest > 0) State.HungerRest--;   // not for turning back
        State.CameFromCorridorId=State.CorridorId;State.CameFromTileIndex=State.TileIndex;
        State.RoomId=roomId;State.CorridorId=State.TileIndex=State.HeadingRoomId=-1;
        EnterRoom(Map.Room(roomId));
        return Flush();
    }

    /// <summary>The altar of the past stands here, and nobody has touched it yet: whom it calls is not there.</summary>
    public bool AltarHere => State.InRoom && Altar.Sleeps(CurrentRoom);

    /// <summary>A hero lays a hand on it: the old boss stands before the party.</summary>
    public List<CrawlEvent> WakeAltar(string heroId)
    {
        _events.Clear();
        if (!CanNavigate || !AltarHere || heroId == null || !_party.Alive.Contains(heroId)) return Blocked();
        CurrentRoom.CurioTaken = true;
        EmitBattle(CrawlEventType.Battle, null, corridor: false, NextRng(), State.RoomId);
        return Flush();
    }

    /// <summary>A fight or obstacle the party has to deal with before it can go on.</summary>
    public bool IsBlocked =>
        State.InRoom
            ? CurrentRoom.HasBattle && !CurrentRoom.Cleared && !AltarHere
            : CurrentTile != null && !CurrentTile.Resolved
              && (CurrentTile.Content is HallContent.Battle or HallContent.Obstacle
                  || (CurrentTile.Content == HallContent.Trap && CurrentTile.Scouted));   // DD1: a spotted trap stops the party until dealt with

    /// <summary>A fight is waiting here and can be (re)started by hand: the room's or square's own battle, or an
    /// already-rolled encounter (a camp ambush has no battle on the map) whose start failed or was fled.</summary>
    public bool FightWaiting => !State.Ended && State.Camp == null
        && (State.PendingEncounter is { Type: CrawlEventType.Battle or CrawlEventType.Ambush }
            || (IsBlocked && (State.InRoom || CurrentTile?.Content == HallContent.Battle)));

    /// <summary>Put the party in the entrance room at the start of the expedition.</summary>
    public List<CrawlEvent> Begin()
    {
        _events.Clear();
        if (State.Ended) return Blocked();
        if (State.Started) return Resume();
        State.Started = true;
        State.DepartureEstate = null;
        State.RoomId = Map.EntranceRoomId;
        EnterRoom(Map.Room(State.RoomId), enteringDungeon: true);
        return Flush();
    }

    public bool CanResume => ExpeditionRecovery.PositionIsValid(State);

    /// <summary>Present an interrupted crawl at its saved spot without walking, scouting, eating or rolling again.</summary>
    public List<CrawlEvent> Resume()
    {
        _events.Clear();
        if (!CanResume) return Blocked();
        if (State.InRoom) Emit(CrawlEventType.EnteredRoom, roomId: State.RoomId);
        else Emit(CrawlEventType.EnteredTile, tile: CurrentTile, contentId: CurrentTile.ContentId);
        var saved = ExpeditionFight.Presentation(State) ?? State.PendingEncounter;
        bool atSpot = saved != null && (State.InRoom ? saved.RoomId == State.RoomId
            : saved.RoomId == -1 && saved.CorridorId == State.CorridorId && saved.TileIndex == State.TileIndex);
        if (atSpot && saved.Type is CrawlEventType.Battle or CrawlEventType.Ambush)
            _events.Add(CopyEncounter(saved));
        else if (State.Camp == null)
        {
            // Older saves have no surprise snapshot; don't invent or reroll one.
            if (State.InRoom && IsBlocked)
                Emit(CrawlEventType.Battle, roomId: State.RoomId);
            else if (!State.InRoom && CurrentTile is { Resolved: false } tile)
            {
                if (tile.Content == HallContent.Battle) Emit(CrawlEventType.Battle, tile: tile);
                else if (tile.Content == HallContent.Obstacle) Emit(CrawlEventType.Obstacle, tile: tile, contentId: tile.ContentId);
                else if (tile.Content == HallContent.Trap && tile.Scouted) Emit(CrawlEventType.Trap, tile: tile, contentId: tile.ContentId);
            }
            if (LastCurio == null && CurioHere is { } curio) Emit(CrawlEventType.Curio, roomId: State.InRoom ? State.RoomId : -1,
                tile: CurrentTile, contentId: curio);
        }
        return Flush();
    }

    private static CrawlEvent CopyEncounter(CrawlEvent e) => new()
    {
        Type = e.Type, RoomId = e.RoomId, CorridorId = e.CorridorId, TileIndex = e.TileIndex,
        ContentId = e.ContentId, HeroesSurprised = e.HeroesSurprised, MonstersSurprised = e.MonstersSurprised
    };

    /// <summary>From a room, step into the corridor leading to a neighbouring room.</summary>
    public List<CrawlEvent> Travel(int toRoomId)
    {
        _events.Clear();
        if (!CanNavigate || !State.InRoom || IsBlocked) return Blocked();
        var corridor = Map.FindCorridor(State.RoomId, toRoomId);
        if (corridor == null) return Blocked();

        WalkedHall.Refill(Map, corridor, _rules, State.Light, NextRng(), _content?.Traps?.OfZone(State.Quest?.Dungeon));
        State.CorridorId = corridor.Id;
        State.HeadingRoomId = toRoomId;
        State.TileIndex = corridor.RoomA == State.RoomId ? 0 : corridor.Tiles.Count - 1;
        State.RoomId = -1;
        EnterTile(forward: true);
        return Flush();
    }

    public bool CanEnterSecretRoom => CanNavigate && !State.InRoom && !IsBlocked
        && CurrentTile is { SecretRoomId: >= 0 } tile && tile.SecretRoomId < Map.Rooms.Count
        && Map.Room(tile.SecretRoomId).IsSecret
        && (tile.SecretDoorAlwaysAccessible || Map.Room(tile.SecretRoomId).Scouted || Map.Room(tile.SecretRoomId).Visited);

    public List<CrawlEvent> EnterSecretRoom()
    {
        _events.Clear();
        if (!CanEnterSecretRoom) return Blocked();
        var secret = Map.Room(CurrentTile.SecretRoomId);
        State.SecretReturnCorridorId = State.CorridorId;
        State.SecretReturnTileIndex = State.TileIndex;
        State.SecretReturnHeadingRoomId = State.HeadingRoomId;
        State.RoomId = secret.Id;
        State.CorridorId = State.TileIndex = State.HeadingRoomId = -1;
        secret.Scouted = true;
        EnterRoom(secret);
        return Flush();
    }

    public List<CrawlEvent> ExitSecretRoom()
    {
        _events.Clear();
        if (!CanNavigate || IsBlocked || !StepOutOfSecretRoom()) return Blocked();
        // Returning to the same square replays no movement, stress, light, hunger or ambush effects.
        Emit(CrawlEventType.EnteredTile, tile: CurrentTile, contentId: CurrentTile.ContentId);
        return Flush();
    }

    /// <summary>Put the party back on the hall square whose secret door it came through. False (nothing moved) when
    /// the party is not in a secret room or the remembered square is not that room's door.</summary>
    private bool StepOutOfSecretRoom()
    {
        if (CurrentRoom?.IsSecret != true
            || State.SecretReturnCorridorId < 0 || State.SecretReturnCorridorId >= Map.Corridors.Count) return false;
        var corridor = Map.Corridor(State.SecretReturnCorridorId);
        if (State.SecretReturnTileIndex < 0 || State.SecretReturnTileIndex >= corridor.Tiles.Count
            || corridor.Tiles[State.SecretReturnTileIndex].SecretRoomId != State.RoomId
            || (State.SecretReturnHeadingRoomId != corridor.RoomA && State.SecretReturnHeadingRoomId != corridor.RoomB)) return false;
        State.RoomId = -1;
        State.CorridorId = corridor.Id;
        State.TileIndex = State.SecretReturnTileIndex;
        State.HeadingRoomId = State.SecretReturnHeadingRoomId;
        State.SecretReturnCorridorId = State.SecretReturnTileIndex = State.SecretReturnHeadingRoomId = -1;
        return true;
    }

    /// <summary>Walk one square toward the room the party is heading for (forward) or back the way it came.</summary>
    public List<CrawlEvent> Step(bool forward)
    {
        _events.Clear();
        if (!CanNavigate || State.InRoom) return Blocked();
        var tile = CurrentTile;
        // An unresolved fight pins the party; an obstacle only blocks the way forward.
        if (!tile.Resolved && (tile.Content == HallContent.Battle || (forward && tile.Content == HallContent.Obstacle)))
            return Blocked();

        // DD1: passing an armed trap springs it even when spotted. Backing away leaves it alone.
        if (forward && !tile.Resolved && tile.Content == HallContent.Trap)
        {
            TriggerTrap(tile, scouted: false);
            return Flush();
        }

        var corridor = CurrentCorridor;
        int towardB = State.HeadingRoomId == corridor.RoomB ? 1 : -1;
        int dir = forward ? towardB : -towardB;
        int next = State.TileIndex + dir;

        if (next < 0 || next >= corridor.Tiles.Count)
            return Blocked();
        State.TileIndex = next;
        EnterTile(forward);
        return Flush();
    }

    /// <summary>
    /// DD1's retreat from a fight: the battle stays where it was and the party falls back the way it came: from a
    /// room to the corridor square it entered from, from a hall square one square back. No events fire on the way.
    /// </summary>
    public List<CrawlEvent> FleeBattle()
    {
        _events.Clear();
        if (State.Ended) return Blocked();
        State.ProvisionsConsumed.Clear();
        if (State.Quest?.RetreatEnds == true)
        {
            State.PendingEncounter = null;
            State.FightCheckpoint = null;
            State.Ended = State.Retreated = true;
            Emit(CrawlEventType.Retreated);
            return Flush();
        }
        if (CurrentTile is { Content: not HallContent.Battle, Visitor: not null } altar)
        {
            // Somebody a curio called up does not wait on the map: once the party has got away, he is gone.
            altar.Visitor = null;
            State.FightMonsters = null;
            State.FightAt = null;
        }
        if (State.InRoom && CurrentRoom?.IsSecret == true && StepOutOfSecretRoom())
        {
            // A secret room's only way out is the door the party found: fall back through it to that hall square.
        }
        else if (State.InRoom)
        {
            var corridor = State.CameFromCorridorId >= 0 && State.CameFromCorridorId < Map.Corridors.Count
                ? Map.Corridor(State.CameFromCorridorId) : null;
            int fromRoom = State.RoomId;
            bool wayBack = corridor != null && (corridor.RoomA == fromRoom || corridor.RoomB == fromRoom)
                && State.CameFromTileIndex >= 0 && State.CameFromTileIndex < corridor.Tiles.Count;
            // Nowhere to fall back to (the entrance room, or an entry square that is not this room's). The room's
            // own battle still holds the party there with its checkpoint, to be fought again. A fight that is not
            // the room's (a camp ambush) is simply over: otherwise the crawl would wait for ever on an encounter
            // that nothing on the map can restart.
            if (!wayBack && IsBlocked) return Flush();
            if (CurrentRoom?.CurioId == Altar.CurioId) CurrentRoom.CurioTaken = false;   // he goes back to where he was called from
            if (wayBack)
            {
                State.CorridorId = corridor.Id;
                State.TileIndex = State.CameFromTileIndex;
                State.HeadingRoomId = corridor.RoomA == fromRoom ? corridor.RoomB : corridor.RoomA;   // facing away
                State.RoomId = -1;
            }
        }
        else if (CurrentCorridor is { } corridor)
        {
            int towardB = State.HeadingRoomId == corridor.RoomB ? 1 : -1;
            int back = State.TileIndex - towardB;
            if (back < 0 || back >= corridor.Tiles.Count)
            {
                State.RoomId = back < 0 ? corridor.RoomA : corridor.RoomB;
                State.CameFromCorridorId = corridor.Id;
                State.CameFromTileIndex = State.TileIndex;
                State.CorridorId = -1;
                State.TileIndex = -1;
                State.HeadingRoomId = -1;
            }
            else State.TileIndex = back;
        }
        State.PendingEncounter = null;
        State.FightCheckpoint = null;
        Emit(CrawlEventType.Retreated);
        return Flush();
    }

    /// <summary>
    /// The Mountain's white cell sends the whole party away. The fight stays as it stands, with everybody as hurt as they are, and the
    /// party finds itself in one of the map's dead ends, with whatever waits there.
    /// </summary>
    public List<CrawlEvent> CarryOff(IEnumerable<LeftFoe> left)
    {
        _events.Clear();
        if (State.Ended) return Blocked();
        var ends = Map.Rooms.Where(r => !r.IsSecret && !r.IsQuestGoal && r.Id != State.RoomId && r.CorridorIds.Count == 1).ToList();
        if (ends.Count == 0) return FleeBattle();
        State.ProvisionsConsumed.Clear();
        var waiting = left?.Where(f => f?.Monster != null).ToList() is { Count: > 0 } foes ? foes : null;
        if (State.InRoom) { if (CurrentRoom.HasBattle) CurrentRoom.Left = waiting; }
        else if (CurrentTile is { Content: HallContent.Battle } tile) tile.Left = waiting;
        State.PendingEncounter = null;
        State.FightCheckpoint = null;
        State.FightMonsters = null;
        State.FightAt = null;
        var room = NextRng().Pick(ends);
        var way = Map.Corridor(room.CorridorIds[0]);
        // Should they have to run from what is there, they run into the one hall there is.
        (State.RoomId, State.CorridorId, State.TileIndex, State.HeadingRoomId) = (room.Id, -1, -1, -1);
        (State.CameFromCorridorId, State.CameFromTileIndex) = (way.Id, way.RoomA == room.Id ? 0 : way.Tiles.Count - 1);
        Emit(CrawlEventType.CarriedOff, roomId: room.Id);
        EnterRoom(room);
        return Flush();
    }

    /// <summary>What is left of the life of those who wait here, from the front, or null where they are unhurt.</summary>
    public IReadOnlyList<float> FoesLeft => Waiting?.Select(f => f.Life).ToList();

    private List<LeftFoe> Waiting => (State.InRoom ? CurrentRoom?.Left : CurrentTile?.Left) is { Count: > 0 } left ? left : null;

    /// <summary>Report a won fight at the party's current spot.</summary>
    /// <summary>The last battle or camping loot batch, including drops that still need pack space.</summary>
    public BattleSpoils LastSpoils { get => State.PendingSpoils; private set => State.PendingSpoils = value; }

    /// <summary>Close the current loot scroll; DD1 won't leave quest items, and a stale scroll can't clear a new one.</summary>
    public bool DismissSpoils(BattleSpoils report)
    {
        if (State.Ended || report == null || report != LastSpoils || !CanLeave(report.LeftBehind)) return false;
        LeaveTrinkets(report.LeftBehind);
        State.PendingSpoils = null;
        return true;
    }

    /// <summary>A test fight (<see cref="BossTrial"/>) is over, however it went: no spoils, and whoever and whatever waits here still does.</summary>
    public void EndTrial()
    {
        State.FightCheckpoint = null;
        State.ProvisionsConsumed.Clear();
    }

    /// <param name="fallen">What heroes wore who fell in this fight. DD1 lays it among the spoils.</param>
    public List<CrawlEvent> ResolveBattle(IEnumerable<string> fallen = null)
    {
        _events.Clear();
        if (State.Ended) return Blocked();
        State.PendingEncounter = null;
        State.FightCheckpoint = null;
        State.BattlesWon++;
        State.ProvisionsConsumed.Clear();
        LastSpoils = TakeSpoils(State.InRoom ? (CurrentRoom.Content == RoomContent.Boss ? "boss" : "room") : "hall");
        foreach (string trinket in fallen ?? Enumerable.Empty<string>())
        {
            Pocket(new LootDrop { Type = "trinket", Id = trinket, Amount = 1 }, LastSpoils);
        }
        CountDownBuffs();
        if (State.InRoom)
        {
            var room = CurrentRoom;
            room.Cleared = true;
            room.Left = null;
            if (room.Content is RoomContent.GuardedCurio or RoomContent.GuardedTreasure && room.CurioId != null)
                Emit(CrawlEventType.Curio, roomId: room.Id, contentId: room.CurioId);
            if (!room.CurioTaken) Tempt(room.CurioId, room.IsQuestGoal, roomId: room.Id);
        }
        else if (CurrentTile != null)
        {
            CurrentTile.Resolved = true;
            CurrentTile.Visitor = null;
            CurrentTile.Left = null;
        }
        CheckQuest();
        return Flush();
    }

    /// <summary>The DD1 buffs (camp skills, town visits) each living hero carries into the next fight.</summary>
    public List<(string Hero, Dd1Buff Buff)> FightBuffs()
    {
        var list = new List<(string, Dd1Buff)>();
        if (_content?.Buffs == null) return list;
        foreach (var kv in State.PendingBuffs)
        {
            if (!_party.Alive.Contains(kv.Key)) continue;
            foreach (var id in kv.Value.Distinct())
            {
                var buff = _content.Buffs.Get(id);
                if (buff != null && buff.InDungeon)
                {
                    var here = Here(buff);
                    if (here != null) list.Add((kv.Key, here));
                }
            }
        }
        return list;
    }

    private Dd1Buff Here(Dd1Buff buff)
    {
        if (!(buff.Rule != "in_dungeon"))
        {
            if (buff.RuleString == ZoneBase.Of(State.Quest?.Dungeon) == buff.Unless) return null;
            return buff.Always();
        }
        return buff;
    }

    public float Bonus(string hero, string stat, string sub = "") =>
        FightBuffs().Where(b => b.Hero == hero && b.Buff.Rule == "always" && b.Buff.Stat == stat && b.Buff.Sub == sub)
            .Sum(b => b.Buff.Amount);

    public int BattlesLeft(string hero, Dd1Buff buff) =>
        State.BuffBattlesLeft.TryGetValue(hero + "|" + buff.Id, out var left) ? left : buff.Battles;

    /// <summary>After a fight: buffs that last a number of battles (DD1 "combat_end") count down.</summary>
    private void CountDownBuffs()
    {
        if (_content?.Buffs == null) return;
        foreach (var hero in State.PendingBuffs.Keys.ToList())
        {
            var keep = new List<string>();
            foreach (var id in State.PendingBuffs[hero].Distinct())
            {
                var buff = _content.Buffs.Get(id);
                string key = hero + "|" + id;
                if (buff == null || (buff.Battles == 0 && !State.BuffBattlesLeft.ContainsKey(key))) { keep.Add(id); continue; }
                int left = (State.BuffBattlesLeft.TryGetValue(key, out var l) ? l : buff.Battles) - 1;
                if (left > 0) { State.BuffBattlesLeft[key] = left; keep.Add(id); }
                else State.BuffBattlesLeft.Remove(key);
            }
            State.PendingBuffs[hero] = keep;
        }
    }

    /// <summary>Supplies used on a living hero. Consume only when a heal or treatment succeeds.</summary>
    public string UseSupply(string heroId, string key)
    {
        if (State.Ended || heroId == null || key == null || !_party.Alive.Contains(heroId)) return null;
        if (State.Pack.Count(key)<=0) return null;
        if (key == Supply.Food)
        {
            // DD1: a provision eaten from the pack heals provision_hp_heal (5%) of max HP.
            if (_party.HpFraction(heroId) >= 1f) return null;
            int eaten = State.ProvisionsConsumed.TryGetValue(heroId, out var count) ? count : 0;
            if (eaten >= _rules.MaxProvisionsBeforeFull) return null;
            if ((_party as IResolveParty)?.Allows(heroId,"block_item")==false) return null;
            if (!State.Pack.TryUse(Supply.Food)) return null;
            State.ProvisionsConsumed[heroId] = eaten + 1;
            _party.Heal(heroId, _rules.ProvisionHeal);
            return $"Ate a provision: +{Math.Round(_rules.ProvisionHeal * 100)}% health.";
        }
        string cured = key == Supply.Bandage ? "bleed" : key == Supply.Antivenom ? "blight" : null;
        if (cured != null && State.TravelEffects.Any(e => e.HeroId == heroId && e.Kind == cured))
        {
            if ((_party as IResolveParty)?.Allows(heroId,"block_item")==false) return null;
            if (!State.Pack.TryUse(key)) return null;
            State.TravelEffects.RemoveAll(e => e.HeroId == heroId && e.Kind == cured);
            return cured == "bleed" ? "Bleeding stopped." : "Blight cured.";
        }
        if (key == Supply.HolyWater)
        {
            if ((_party as IResolveParty)?.Allows(heroId,"block_item")==false) return null;
            if (!State.Pack.TryUse(Supply.HolyWater)) return null;
            // DD1 effect "holy_water": four resistance buffs for 3 battles.
            if (!State.PendingBuffs.TryGetValue(heroId, out var list)) State.PendingBuffs[heroId] = list = new List<string>();
            foreach (var id in new[] { "holy_water_blight_resist", "holy_water_bleed_resist", "holy_water_disease_resist", "holy_water_debuff_resist" })
            {
                if (!list.Contains(id)) list.Add(id);
                State.BuffBattlesLeft[heroId + "|" + id] = 3;
            }
            return "Blessed: resistances up for 3 battles.";
        }
        return null;
    }

    public bool IsFull(string heroId) => heroId != null && State.ProvisionsConsumed.TryGetValue(heroId, out int n)
        && n >= _rules.MaxProvisionsBeforeFull;

    /// <summary>Where the party stands, as a key for the fight waiting there.</summary>
    private string FightSpot => State.InRoom ? "room:" + State.RoomId : $"hall:{State.CorridorId}:{State.TileIndex}";

    /// <summary>The confession whose boss waits in this room, or null: DD2's fight for it takes the place of DD1's there. DD1's group
    /// still says what is found when it is won.</summary>
    public Campaign.Confession ConfessionIn(Room room) => Campaign.Confessions.In(State.Quest, Map, room);

    /// <summary>The DD1 monsters of the fight about to start here: a hand-made map's set fight (its named mash row), else
    /// DD1's encounter table for the zone and quest difficulty (hall, room, boss). After a retreat the same group is still
    /// waiting at that spot.</summary>
    public List<string> FightMonsters(string kind)
    {
        if (State.Ended) return new List<string>();
        if (State.FightMonsters is { Count: > 0 } waiting && State.FightAt == FightSpot) return waiting;
        string named = State.InRoom ? CurrentRoom?.MashName : CurrentTile?.MashName;
        int difficulty = State.Quest?.Difficulty ?? 1;
        State.FightMonsters = Visitor is { } visitor ? new List<string> { visitor }
            : Waiting is { } left ? left.Select(f => f.Monster).ToList()
            : (named != null ? _content?.Battles?.NamedEncounter(State.Quest?.Dungeon, difficulty, named, NextRng()) : null)
              ?? (kind == "boss" ? _content?.Battles?.BossEncounter(State.Quest?.Dungeon, difficulty, Altar.Boss(State.Quest)?.Monster ?? State.Quest?.BossId, NextRng()) : null)
              ?? _content?.Battles?.RollEncounter(State.Quest?.Dungeon, difficulty, kind, NextRng()) ?? new List<string>();
        State.FightAt = FightSpot;
        return State.FightMonsters;
    }

    /// <summary>In one of DD2's regions: the group of DD1's monsters that holds this place, or null where the region's own
    /// do. Two fights in three are DD1's, never with the same group twice in a row, and whoever held a place the party
    /// fled from is still there when it comes back.</summary>
    /// <param name="stands">Whether everyone in a group has a body in DD2.</param>
    public List<string> GroupInDd2sRegion(string kind, Func<IReadOnlyList<string>, bool> stands)
    {
        if (State.Ended || _content?.Battles == null) return null;
        // DD1's hand-made maps say who waits where.
        if ((State.InRoom ? CurrentRoom?.MashName : CurrentTile?.MashName) != null)
            return FightMonsters(kind) is { Count: > 0 } named && stands(named) ? named : null;
        if (State.FightAt != FightSpot)
        {
            State.FightAt = FightSpot;
            State.FightMonsters = unchecked((uint)(State.Seed + State.BattlesWon)) % 3 == 0 ? null : NewGroup(kind, stands);
        }
        return State.FightMonsters is { Count: > 0 } group ? group : null;
    }

    private List<string> NewGroup(string kind, Func<IReadOnlyList<string>, bool> stands)
    {
        var rng = NextRng();
        for (int i = 0; i < 12; i++)
        {
            var group = _content.Battles.RollEncounter(State.Quest?.Dungeon, State.Quest?.Difficulty ?? 1, kind, rng);
            string name = string.Join(" ", group);
            if (group.Count == 0 || name == State.LastGroup || !stands(group)) continue;
            State.LastGroup = name;
            return group;
        }
        return null;
    }

    /// <summary>The rare visitor waiting where the party stands (DD1's wandering bosses), else null.</summary>
    public string Visitor => State.InRoom ? null : CurrentTile?.Visitor;

    /// <summary>DD1's torch line "Loot": the darker it is, the more gold the party finds in one place.</summary>
    private List<LootDrop> InThisLight(IEnumerable<LootDrop> drops)
    {
        float more = 1f + _rules.Band(State.Light).LootGoldIncrease / 100f;
        var merged = LootDrop.Merge(drops);
        foreach (var gold in merged.Where(d => d.Type == Campaign.Currency.Gold)) gold.Amount = (int)Math.Round(gold.Amount * more);
        return merged;
    }

    private BattleSpoils TakeSpoils(string kind)
    {
        var spoils = new BattleSpoils { Kind = kind };
        if (_content?.Battles == null || _content.Loot == null) return spoils;
        // A visitor fights in a battle of his own and the bandits of the Old Road are DD2's, so nobody may have asked yet who was here.
        if (Visitor != null || (State.InRoom ? CurrentRoom?.MashName : CurrentTile?.MashName) != null) FightMonsters(kind);
        List<LootDrop> drops;
        if (State.FightMonsters is { Count: > 0 } fought && State.FightAt == FightSpot)
        {
            spoils.Dd1Monsters = new List<string>(fought);
            drops = _content.Battles.RollFor(_content.Loot, fought, State.Quest?.Dungeon, State.Quest?.Difficulty ?? 1, NextRng());
        }
        else drops = _content.Battles.Roll(_content.Loot, State.Quest?.Dungeon, State.Quest?.Difficulty ?? 1, kind, NextRng(), out spoils.Dd1Monsters);
        State.FightMonsters = null;
        State.FightAt = null;
        var pick = NextRng();
        if (_content.Dark != null)
            drops.AddRange(_content.Dark.AfterFight(_content.Loot, spoils.Dd1Monsters.Count, State.Light, State.Quest?.Difficulty ?? 1, State.Quest?.Dungeon, pick));
        drops = InThisLight(drops).Select(d => LootDrop.ResolveTrinket(d, TrinketOfRarity, pick)).ToList();
        foreach (var drop in drops) Pocket(drop, spoils);
        return spoils;
    }

    /// <summary>What fits of a find goes into the pack, the rest waits on the scroll.</summary>
    private void Pocket(LootDrop drop, BattleSpoils spoils)
    {
        var taken = _content?.Items == null ? null : State.Pack.Take(drop, _content.Items);
        if (taken != null) spoils.Taken.Add(taken);
        if (taken != drop) spoils.LeftBehind.Add(drop);
    }

    /// <summary>The Ancestor's image stands before the party (the Mountain's last hall): DD1's name for what he says this time, by how many of his images have
    /// been heard; null where nobody of the kind stands.</summary>
    public string ImageSpeaks
    {
        get
        {
            bool Is(HallTile tile) => tile?.Content == HallContent.Obstacle && _content?.Obstacles?.Get(tile.ContentId)?.AncestorTalk == true;
            return CurrentTile is { Resolved: false } here && Is(here) ? "ancestor_talk_" + CurrentCorridor.Tiles.Count(tile => tile.Resolved && Is(tile)) : null;
        }
    }

    /// <summary>Clear the obstacle ahead: with a shovel, or by hand (damage and stress, as in DD1). A party that would
    /// rather keep its shovel can choose to do it by hand.</summary>
    public List<CrawlEvent> ClearObstacle(bool byHand = false)
    {
        _events.Clear();
        if (!CanNavigate) return Blocked();
        var tile = CurrentTile;
        if (tile == null || tile.Content != HallContent.Obstacle || tile.Resolved) return Blocked();

        var obstacle = _content?.Obstacles?.Get(tile.ContentId);
        if (obstacle?.AncestorTalk != true && (byHand || !State.Pack.TryUse(Supply.Shovel)))
        {
            var rng = NextRng();
            ChangeLight(obstacle?.TorchChange ?? -20f);
            foreach (var hero in _party.Alive)
            {
                float health = obstacle?.HealthFraction ?? -0.05f;
                if (health < 0) _party.Damage(hero, -health, "obstacle");
                if (obstacle != null)
                    foreach (var effect in obstacle.FailEffects) _content.Curios.ApplyEffect(effect, hero, _party, rng, state: State);
                else StressDd1(hero, 15, rng, "obstacle");
            }
        }
        tile.Resolved = true;
        Emit(CrawlEventType.ObstacleCleared, tile: tile, contentId: tile.ContentId);
        return Flush();
    }

    /// <summary>A spotted trap: the chosen hero (DD1: whoever is selected) tries to disarm it, with the bonus for seeing
    /// it coming. Failing springs it on them.</summary>
    public List<CrawlEvent> DisarmTrap(string heroId = null)
    {
        _events.Clear();
        if (!CanNavigate) return Blocked();
        var tile = CurrentTile;
        if (tile == null || tile.Content != HallContent.Trap || tile.Resolved) return Blocked();
        TriggerTrap(tile, scouted: true, heroId);
        return Flush();
    }

    /// <summary>Picks a trinket of a DD1 rarity (rarity, rng → trinket id) so loot holds real trinkets; the plugin
    /// sets this (DD2's trinkets). Without it, trinket drops stay as rarities and are picked at homecoming.</summary>
    public Func<string, Rng, string> TrinketOfRarity;

    /// <summary>A hero's DD1 class (for its trap disarm chance); the plugin sets this.</summary>
    public Func<string, string> HeroDd1Class;
    /// <summary>What a hero's trinkets do by DD1's rules, and their quirks.</summary>
    public Func<string, IEnumerable<Dd1Buff>> EquipmentBuffs;
    public Func<string, bool> HeroAfflicted;
    /// <summary>In DD1's points.</summary>
    public Func<string, float> HeroStress;

    /// <summary>What the trinkets and quirks of a hero do just now, in this light, at the camp, with the life they have left.</summary>
    private IEnumerable<Dd1Buff> TrinketBuffs(string hero)
    {
        if (EquipmentBuffs?.Invoke(hero) is not { } worn) return Enumerable.Empty<Dd1Buff>();
        var now = Now(hero);
        return worn.Where(b => b != null && Dd1TrinketEffect.Holds(b, now));
    }

    private Dd1TrinketEffect.Moment Now(string hero) => new()
    {
        Torch = State.Light, Life = _party.HpFraction(hero), Rank = _party.Alive.TakeWhile(h => h != hero).Count() + 1, Camping = State.Camp != null,
        Stress = HeroStress?.Invoke(hero) ?? 0f, Region = ZoneBase.Of(State.Quest?.Dungeon), InHall = !State.InRoom, Backing = Backing,
    };

    /// <summary>The party's last step took it back the way it came.</summary>
    public bool Backing { get; private set; }

    /// <summary>What a hero's trinkets and quirks leave of something (1: all of it, 0: nothing).</summary>
    private float Worn(string hero, string stat, string sub = "") => Dd1TrinketEffect.Left(EquipmentBuffs?.Invoke(hero), stat, sub, Now(hero));

    /// <summary>DD1's chance: the class's trap stat, +40% for a spotted trap, minus the difficulty's penalty.</summary>
    public float TrapDisarmChance(string heroId, bool scouted)
    {
        int difficulty = Math.Min(State.Quest?.Difficulty ?? 1, _rules.TrapDifficultyPenalty.Length - 1);
        float chance = (_content?.Traps?.DisarmBase(HeroDd1Class?.Invoke(heroId)) ?? 0.4f)
                       + (scouted ? _rules.TrapScoutDisarmBonus : 0f) - _rules.TrapDifficultyPenalty[difficulty];
        chance += TrinketBuffs(heroId).Where(b => b.Stat == "resistance" && b.Sub == "trap").Sum(b => b.Amount);
        return Math.Max(0f, Math.Min(0.95f, chance));
    }

    public List<CrawlEvent> UseTorch()
    {
        _events.Clear();
        if (State.Ended) return Blocked();
        if (State.Light < 100 && State.Pack.TryUse(Supply.Torch)) ChangeLight(_rules.TorchLight);
        return Flush();
    }

    /// <summary>Snuff the torch (DD1 lets you trade safety for loot and surprise).</summary>
    public List<CrawlEvent> SnuffTorch(float amount = 25f)
    {
        _events.Clear();
        if (State.Ended) return Blocked();
        ChangeLight(-amount);
        return Flush();
    }

    // ---- camping ----

    /// <summary>DD1 camps need firewood and a safe (cleared) room.</summary>
    public bool CanCamp => CanNavigate && State.InRoom && !IsBlocked && !AltarHere && State.Pack.Count(Supply.Firewood) > 0;

    /// <summary>Camp controls wait until the current result or encounter has finished.</summary>
    public bool CanContinueCamp => !State.Ended && State.Camp != null && !HasPendingEvent;

    public List<CrawlEvent> MakeCamp()
    {
        _events.Clear();
        if (!CanCamp) return Blocked();
        State.Pack.TryUse(Supply.Firewood);
        State.Camp = new CampState { RespiteLeft = _rules.CampPoints };
        State.CampsMade++;
        State.HungerRest = _rules.HungerRest;
        // DD1 restores light during camp intro, before provisions and skills can change it.
        ChangeLight(_rules.CampRestoreTorch);
        return Flush();
    }

    /// <summary>Food for each living hero by meal size. Not enough food means no meal at all.</summary>
    public int MealCost(Meal meal) => meal == Meal.None ? 0
        : Math.Min(MostFood, Math.Max(1, (int)Math.Ceiling(_party.Alive.Sum(Rations) * _rules.Meals[meal].RationsPer)));

    /// <summary>A stack of food is all a party eats at one sitting.</summary>
    private const int MostFood = 12;

    /// <summary>What one hero needs: a ration, and what their trinkets and quirks make of it (rounded as the Unity port does).</summary>
    private int Rations(string hero) => (int)Math.Round(Worn(hero, "food_consumption_percent"));

    public string DescribeMeal(Meal meal) => _rules.DescribeMeal(meal);

    public bool EatMeal(Meal meal)
    {
        if (!CanContinueCamp || State.Camp.Ate) return false;
        if (!State.Pack.TryUse(Supply.Food, MealCost(meal)) && MealCost(meal) > 0) return false;
        var (_, heal, stress) = _rules.Meals[meal];
        var rng = NextRng();
        foreach (var hero in _party.Alive)
        {
            if (meal!=Meal.None && (_party as IResolveParty)?.Allows(hero,"block_camping_meal")==false) continue;
            if (heal > 0) _party.Heal(hero, heal);
            else if (heal < 0) Starve(hero, -heal, "hunger");
            if (stress != 0) StressDd1(hero, stress > 0 ? stress * Worn(hero, "stress_dmg_received_percent", "camping_eat") : stress, rng, "meal");
        }
        State.Camp.Ate = true;
        return true;
    }

    public string WhyCantUseCampSkill(string heroId, string skillId)
    {
        if (State.Ended) return "Expedition ended.";
        var camp = State.Camp;
        var skill = _content?.Camping?.Get(skillId);
        if (camp == null) return "Not camping.";
        if (!CanContinueCamp) return "Finish the current event first.";
        if (skill == null) return "Unknown skill.";
        if (!_party.Alive.Contains(heroId)) return "Dead.";
        if (!State.CampSkills.TryGetValue(heroId, out var known) || !known.Contains(skillId)) return "Not known.";
        if (skill.Cost > camp.RespiteLeft) return "Not enough respite.";
        if (skill.NeedsTarget && _party.Alive.Count < 2) return "No companion to use it on.";
        if (camp.Uses.TryGetValue(heroId + ":" + skillId, out var used) && used >= skill.UseLimit) return "Already used.";
        return null;
    }

    private bool Meets(CampEffect effect, string hero) =>
        effect.Needs?.All(need => need switch { "religious" => IsReligious(hero), "not_religious" => !IsReligious(hero),
            "afflicted" => HeroAfflicted?.Invoke(hero) ?? false,
            "has_deaths_door_recovery_buffs" => _party.HpFraction(hero) <= 0f, _ => true }) ?? true;

    private bool IsReligious(string hero)
    {
        string cls = HeroDd1Class?.Invoke(hero);
        if (cls != null) return _content.Camping.Religious.Contains(cls);
        return false;
    }

    /// <summary>The last camp skill cost its respite, but the hero would not do it.</summary>
    public bool CampSkillRefused { get; private set; }

    /// <summary>Use a camp skill. Individual-target skills need a target hero.</summary>
    public bool UseCampSkill(string heroId, string skillId, string targetId = null)
    {
        if (WhyCantUseCampSkill(heroId, skillId) != null) return false;
        var skill = _content.Camping.Get(skillId);
        if (skill.NeedsTarget && (targetId == null || targetId == heroId || !_party.Alive.Contains(targetId)))
            return false;

        var camp = State.Camp;
        camp.RespiteLeft -= skill.Cost;
        string key = heroId + ":" + skillId;
        camp.Uses[key] = (camp.Uses.TryGetValue(key, out var n) ? n : 0) + 1;

        CampSkillRefused = (_party as IResolveParty)?.Allows(heroId,"block_camping_skill_performer")==false;
        if (CampSkillRefused) return true;
        var accepted=new Dictionary<string,bool>();

        var rng = NextRng();
        var loot = new List<LootDrop>();
        double roll = 0.0;
        foreach (var effect in skill.Effects)
        {
            if (effect.From == 0f) roll = rng.NextDouble();
            if (roll < (double)effect.From || roll >= (double)(effect.From + effect.Chance)) continue;
            foreach (var t in (effect.Selection switch { "self" => new string[] { heroId },
                "individual" => new string[] { targetId }, "party" => _party.Alive.ToArray(),
                "party_other" => _party.Alive.Where(h => h != heroId).ToArray(), _ => new string[] { heroId } })
                .Where(hero => Meets(effect, hero)))
            {
                if (!accepted.TryGetValue(t, out var allows))
                {
                    bool num = (_party as IResolveParty)?.Allows(t, "block_camping_skill_target") ?? true;
                    allows = num;
                    accepted[t] = num;
                }
                if (allows) ApplyCampEffect(effect, heroId, t, rng, loot);
            }
        }
        if (loot.Count > 0)
        {
            LastSpoils = new BattleSpoils { Kind = "camp" };
            foreach (var drop in loot) Pocket(drop, LastSpoils);
        }
        return true;
    }

    /// <param name="by">Whose skill it is: some are better at comforting and healing.</param>
    private void ApplyCampEffect(CampEffect effect, string by, string hero, Rng rng, List<LootDrop> loot)
    {
        switch (effect.Type)
        {
            case "stress_heal_amount": StressDd1(hero, -effect.Amount * Worn(by, "stress_heal_percent"), rng, "camp"); break;
            case "stress_damage_amount": StressDd1(hero, effect.Amount, rng, "camp"); break;
            case "health_heal_max_health_percent": _party.Heal(hero, effect.Amount * Worn(by, "hp_heal_percent")); break;
            case "health_damage_max_health_percent": _party.Damage(hero, effect.Amount, "camp"); break;
            case "remove_disease": _party.CureDisease(hero); break;
            case "remove_bleeding": State.TravelEffects.RemoveAll(e => e.HeroId == hero && e.Kind == "bleed"); break;
            case "remove_poison": State.TravelEffects.RemoveAll(e => e.HeroId == hero && e.Kind == "blight"); break;
            case "reduce_ambush_chance": State.Camp.AmbushReduction += effect.Amount; break;
            case "reduce_torch": ChangeLight(-effect.Amount); break;
            case "buff":
                if (effect.BuffId is { } buff)
                {
                    if (!State.PendingBuffs.TryGetValue(hero, out var list)) State.PendingBuffs[hero] = list = new List<string>();
                    if (!list.Contains(buff)) list.Add(buff);
                    State.BuffBattlesLeft.Remove(hero + "|" + buff);
                }
                break;
            case "loot":
                if (_content?.Loot != null && !string.IsNullOrEmpty(effect.SubType))
                    foreach (var d in _content.Loot.Roll(effect.SubType, Math.Max(1, (int)effect.Amount), State.Quest?.Difficulty ?? 1, State.Quest?.Dungeon ?? "", rng))
                    {
                        var drop = LootDrop.ResolveTrinket(d, TrinketOfRarity, rng);
                        loot.Add(drop);
                    }
                break;
            case "refresh_camp_skill_uses":
                foreach (var used in State.Camp.Uses.Keys.Where(k => k.StartsWith(hero + ":")).ToList()) State.Camp.Uses.Remove(used);
                break;
            // DD2 owns death's door recovery.
        }
    }

    /// <summary>The respite is over: what the party says round the fire before it sleeps, once a camp. Whoever hears it may
    /// feel it (<see cref="Hear"/>).</summary>
    public List<HeroTalk.Remarked> TalkRoundTheFire(IReadOnlyList<HeroTalk.Camper> party)
    {
        if (!CanContinueCamp || State.Camp.Talked) return new List<HeroTalk.Remarked>();
        State.Camp.Talked = true;
        return HeroTalk.RoundTheFire(party, State.Pack.Count(Supply.Firewood), State.Pack.Count(Supply.Food), _rules.TalkChance, NextRng());
    }

    /// <summary>Something was said that weighs on everybody.</summary>
    /// <param name="effect">DD1's name of what it does ("BarkStress"), or null.</param>
    public void Hear(string effect)
    {
        if (effect == null || State.Ended || _content?.Curios == null) return;
        var rng = NextRng();
        foreach (var hero in _party.Alive) _content.Curios.ApplyEffect(effect, hero, _party, rng, state: State);
    }

    /// <summary>Strike camp, preserving skill torch changes, and roll for a night ambush.</summary>
    public List<CrawlEvent> BreakCamp()
    {
        _events.Clear();
        if (!CanContinueCamp) return Blocked();
        var rng = NextRng();
        float ambush = Math.Max(0f, _rules.AmbushCampChance - State.Camp.AmbushReduction);
        if (!State.Camp.Ate) foreach (var hero in _party.Alive) StressDd1(hero, _rules.Meals[Meal.None].StressDd1, rng, "no meal");
        State.Camp = null;
        if (rng.Chance(ambush))
        {
            // DD1: the night ambush snuffs the torch (ambush_torch_reduction -100); the fight starts in the dark.
            ChangeLight(_rules.AmbushTorchChange);
            State.PendingEncounter = new CrawlEvent { Type = CrawlEventType.Ambush, RoomId = State.RoomId, HeroesSurprised = true, ContentId = "camp" };
            _events.Add(CopyEncounter(State.PendingEncounter));
        }
        return Flush();
    }

    public void Retreat()
    {
        if (!CanLeaveExpedition || State.Quest?.CanRetreat == false) return;
        State.Retreated = true;
        State.Ended = true;
    }

    // ---- internals ----

    private void EnterTile(bool forward)
    {
        var tile = CurrentTile;
        var rng = NextRng();
        State.StepsTaken++;
        Drawn = null;
        Backing = !forward;
        TickTravelEffects();

        HallwayStress(forward, rng);
        ChangeLight(-(tile.Visited ? _rules.LightLossVisitedTile : _rules.LightLossNewTile));

        bool fresh = tile.Fresh, untouched = !tile.Visited || fresh;
        tile.Visited = true;
        tile.Fresh = false;
        if (tile.SecretRoomId >= 0 && tile.SecretDoorAlwaysAccessible)
            Map.Room(tile.SecretRoomId).Scouted = true;
        Emit(CrawlEventType.EnteredTile, tile: tile, contentId: tile.ContentId);
        if (tile.Resolved) return;

        switch (tile.Content)
        {
            // A fight the party fled is still here: walking back into it starts it again, as a room's does.
            case HallContent.Battle:
                EmitBattle(fresh ? CrawlEventType.Ambush : CrawlEventType.Battle, tile, corridor: true, rng);
                break;
            // A party that has eaten lately walks on, and the square keeps its hunger for another time.
            case HallContent.Hunger when State.HungerRest <= 0:
                tile.Resolved = true;
                HungerCheck();
                break;
            case HallContent.Trap when untouched:
                if (tile.Scouted) Emit(CrawlEventType.Trap, tile: tile, contentId: tile.ContentId);
                else TriggerTrap(tile, scouted: false);
                break;
            case HallContent.Obstacle when untouched:
                Emit(CrawlEventType.Obstacle, tile: tile, contentId: tile.ContentId);
                break;
            case HallContent.Curio:
                if (untouched) Emit(CrawlEventType.Curio, tile: tile, contentId: tile.ContentId);
                Tempt(tile.ContentId, tile.IsQuestGoal, tile);   // DD1 asks again every time they pass
                break;
        }
    }

    private void EnterRoom(Room room, bool enteringDungeon = false)
    {
        bool firstVisit = !room.Visited;
        room.Visited = true;
        Drawn = null;
        Backing = false;
        Emit(CrawlEventType.EnteredRoom, roomId: room.Id);

        if (firstVisit && !room.IsSecret) Scout(room, enteringDungeon);

        bool altar = Altar.Sleeps(room);
        if (room.HasBattle && !room.Cleared && !altar)
            EmitBattle(CrawlEventType.Battle, null, corridor: false, NextRng(), room.Id);
        else
        {
            if (firstVisit && room.CurioId != null && (altar || room.Content is RoomContent.Curio or RoomContent.Treasure))
                Emit(CrawlEventType.Curio, roomId: room.Id, contentId: room.CurioId);
            if (!altar && !room.CurioTaken) Tempt(room.CurioId, room.IsQuestGoal, roomId: room.Id);
        }

        CheckQuest();
    }

    private void HallwayStress(bool forward, Rng rng)
    {
        if (forward && CurrentTile.Content != HallContent.Empty) return;
        var alive = _party.Alive;
        if (alive.Count == 0) return;
        float chance = forward ? _rules.StressChanceForward : _rules.StressChanceBack;
        if (!rng.Chance(chance)) return;
        var band = _rules.Band(State.Light);
        float dd1 = (forward ? _rules.StressDd1Forward : _rules.StressDd1Back) * (1f + band.StressDamageIncrease / 100f);
        StressDd1(rng.Pick(alive), dd1, rng, "hallway");
    }

    /// <summary>
    /// Preserve small DD1 stress amounts exactly on the compatible fractional native scale.
    /// </summary>
    private void StressDd1(string hero, float dd1Amount, Rng rng, string cause)
    {
        if (dd1Amount < 0f) dd1Amount *= Worn(hero, "stress_heal_received_percent");
        float points = (float)Math.Round(dd1Amount,MidpointRounding.AwayFromZero) / CrawlRules.Dd1StressPerDd2Point;
        if (points == 0) return;
        _party.AddStress(hero, points, cause);
        Emit(CrawlEventType.Stress, heroId: hero, amount: points, contentId: cause);
    }

    /// <summary>Hunger stops the party, and the player decides: a meal for everyone, or none at all.</summary>
    private void HungerCheck()
    {
        if (_party.Alive.Count == 0) return;
        State.Hungry = true;
        State.HungerRest = _rules.HungerRest;
        Emit(CrawlEventType.Hunger, amount: _party.Alive.Count);
    }

    /// <summary>Food for one meal: what every hero still alive needs.</summary>
    public int MealForAll => Math.Min(MostFood, Math.Max(1, _party.Alive.Sum(Rations)));
    public bool CanEat => State.Hungry && State.Pack.Count(Supply.Food) >= MealForAll;
    public float MealHeals => _rules.HungerHealFraction;
    public float StarvingHurts => _rules.StarveHpFraction;

    /// <summary>The player's answer to a hungry party. DD1 knows no half meal: everybody eats, or everybody starves.</summary>
    public List<CrawlEvent> AnswerHunger(bool eat)
    {
        _events.Clear();
        if (State.Ended || !State.Hungry || (eat && !CanEat)) return Blocked();
        State.Hungry = false;
        var alive = _party.Alive;
        if (eat)
        {
            int food = MealForAll;
            State.Pack.TryUse(Supply.Food, food);
            foreach (var hero in alive) _party.Heal(hero, _rules.HungerHealFraction);
            Emit(CrawlEventType.Ate, amount: food);
            return Flush();
        }
        var rng = NextRng();
        foreach (var hero in alive)
        {
            Starve(hero, _rules.StarveHpFraction, "starvation");
            StressDd1(hero, _rules.StarveStressDd1 * Worn(hero, "stress_dmg_received_percent", "hunger"), rng, "starvation");
        }
        Emit(CrawlEventType.Starving, amount: alive.Count);
        return Flush();
    }

    /// <summary>Hunger takes this part of a hero's life, unless a trinket keeps it off.</summary>
    private void Starve(string hero, float fraction, string cause)
    {
        fraction *= Worn(hero, "starving_damage_percent");
        if (fraction > 0f) _party.Damage(hero, fraction, cause);
    }

    private void TickTravelEffects()
    {
        foreach (var effect in State.TravelEffects.ToArray())
        {
            if (!_party.Alive.Contains(effect.HeroId)) { State.TravelEffects.Remove(effect); continue; }
            effect.StepProgress += Math.Max(0f, _rules.DotHallwayStepRatio);
            while (effect.StepProgress >= 1f && effect.TurnsLeft > 0)
            {
                effect.StepProgress -= 1f;
                _party.Damage(effect.HeroId, effect.DamageFraction, effect.Kind);
                effect.TurnsLeft--;
            }
            if (effect.TurnsLeft <= 0) State.TravelEffects.Remove(effect);
        }
    }

    private void TriggerTrap(HallTile tile, bool scouted, string heroId = null)
    {
        var rng = NextRng();
        tile.Resolved = true;
        var trap = _content?.Traps?.Get(tile.ContentId, State.Quest?.Difficulty ?? 1);
        // DD1: walking into an unseen trap springs it; only a deliberate disarm gets a roll.
        var hero = heroId != null && _party.Alive.Contains(heroId) ? heroId : _party.Alive.FirstOrDefault();
        if (scouted && rng.Chance(TrapDisarmChance(hero, scouted)))
        {
            if (hero != null && trap != null)
                foreach (var e in trap.SuccessEffects) _content.Curios.ApplyEffect(e, hero, _party, rng, state: State);
            Emit(CrawlEventType.TrapDisarmed, tile: tile, contentId: tile.ContentId, heroId: hero);
            return;
        }
        tile.Sprung = true;
        if (hero != null)
        {
            if (trap != null)
            {
                if (trap.HealthFraction < 0) _party.Damage(hero, -trap.HealthFraction, "trap");
                foreach (var e in trap.FailEffects) _content.Curios.ApplyEffect(e, hero, _party, rng, state: State);
            }
            else
            {
                _party.Damage(hero, 0.2f, "trap");
                StressDd1(hero, 15, rng, "trap");
            }
        }
        Emit(CrawlEventType.TrapSprung, tile: tile, contentId: tile.ContentId, heroId: hero);
    }

    public float ScoutChance(bool enteringDungeon) =>
        (enteringDungeon ? _rules.ScoutEntryChance
            : (_rules.ScoutChanceBase + _rules.Band(State.Light).ScoutingIncrease / 100f))
            + _party.Alive.SelectMany(TrinketBuffs).Concat(FightBuffs().Select(b => b.Buff))
            .Where(b => b.Stat == "scouting_chance").Sum(b => b.Amount);

    /// <summary>DD1 scouting reveals six hallway squares, or twelve on a critical success, along each branch.</summary>
    private void Scout(Room room, bool enteringDungeon = false)
    {
        if (State.Quest?.ScoutingEnabled == false) return;   // DD1: no scouting in the Darkest Dungeon
        var rng = NextRng();
        float chance = ScoutChance(enteringDungeon);
        if (chance <= 1f && !rng.Chance(chance)) return;
        bool critical = rng.Chance(_rules.ScoutCriticalChance * (chance > 1f ? chance : 1f));
        int revealed = Map.ScoutFrom(room.Id, critical ? 12 : 6, revealSecrets: critical);
        if (revealed > 0) Emit(CrawlEventType.Scouted, roomId: room.Id, amount: revealed);
    }

    /// <summary>
    /// DD1's surprise weights before normalization: room/corridor base, torch band and active hero buffs.
    /// A lone hero loses the party base before modifiers. Forced ambushes bypass weights and surprise only heroes.
    /// </summary>
    public (float Heroes, float Monsters) SurpriseChances(bool corridor, bool known, bool ambush)
    {
        if (State.Quest?.SurpriseEnabled == false && !ambush) return (0f, 0f);   // DD1: no surprise in the Darkest Dungeon
        if (ambush) return (1f, 0f);
        var band = _rules.Band(State.Light);
        float heroes = known ? (corridor ? _rules.SurpriseKnownCorridorParty : _rules.SurpriseKnownRoomParty)
            : corridor ? _rules.SurpriseCorridorParty : _rules.SurpriseRoomParty;
        float monsters = known ? (corridor ? _rules.SurpriseKnownCorridorMonsters : _rules.SurpriseKnownRoomMonsters)
            : corridor ? _rules.SurpriseCorridorMonsters : _rules.SurpriseRoomMonsters;
        if (_party.Alive.Count == 1) heroes = 0f;
        heroes += band.HeroesSurprisedIncrease / 100f;
        monsters += band.MonstersSurprisedIncrease / 100f;
        foreach (var buff in _party.Alive.SelectMany(TrinketBuffs))
        {
            if (buff.Stat == "party_surprise_chance") heroes += buff.Amount;
            if (buff.Stat == "monsters_surprise_chance") monsters += buff.Amount;
        }
        foreach (var (_, buff) in FightBuffs())
        {
            if (buff.Stat == "party_surprise_chance") heroes += buff.Amount;
            else if (buff.Stat == "monsters_surprise_chance") monsters += buff.Amount;
        }
        return (Math.Max(0f, Math.Min(heroes, _rules.SurpriseMaxParty)), Math.Max(0f, Math.Min(monsters, _rules.SurpriseMaxMonsters)));
    }

    private void EmitBattle(CrawlEventType type, HallTile tile, bool corridor, Rng rng, int roomId = -1)
    {
        bool known = tile != null ? tile.Scouted : roomId >= 0 && Map.Room(roomId) is { Scouted: true };
        // A roaming corridor fight is native ac_battle, not a forced camp ambush.
        // BreakCamp supplies the forced camp encounter separately.
        var (heroes, monsters) = SurpriseChances(corridor, known, ambush: false);
        // Native 1405fe3d0 inserts none first, then party, then monsters and draws once over their total.
        float none = Math.Max(0.25f, Math.Min(1f, 1f - (heroes + monsters)));
        double draw = rng.NextDouble() * (none + heroes + monsters);
        bool heroesSurprised = draw >= none && draw < none + heroes;
        bool monstersSurprised = draw >= none + heroes;

        if (corridor && tile is { MashName: null, Visitor: null } && RareVisitor(rng) is { } visitor)
        {
            tile.Visitor = visitor;
            State.VisitorsMet.Add(visitor);
            State.FightMonsters = null;
        }
        var rule = SurpriseRuleAt(tile, roomId);
        heroesSurprised = rule.AlwaysSurprises || heroesSurprised && rule.CanSurprise;
        monstersSurprised = !heroesSurprised && monstersSurprised && rule.CanBeSurprised;

        var e = new CrawlEvent
        {
            Type = type,
            RoomId = roomId,
            HeroesSurprised = heroesSurprised,
            MonstersSurprised = monstersSurprised,
        };
        if (tile != null)
        {
            e.CorridorId = State.CorridorId;
            e.TileIndex = tile.Index;
        }
        State.PendingEncounter = CopyEncounter(e);
        _events.Add(e);
    }

    /// <summary>DD1's wandering bosses: a hall fight in total darkness can be the Shambler's, and one with a pack that is
    /// nearly full the Collector's. A fight the party fled keeps whoever was there.</summary>
    private string RareVisitor(Rng rng)
    {
        if (_content?.Battles == null || State.FightMonsters is { Count: > 0 } && State.FightAt == FightSpot) return null;
        return _content.Battles.Visitor(State.Quest?.Dungeon, State.Quest?.Difficulty ?? 1, "hall", State.Light, PackFill,
            State.VisitorsMet, rng);
    }

    /// <summary>How much of the pack's slots is taken, 0 to 1.</summary>
    private float PackFill => _content?.Items == null ? 0f : State.Pack.SlotsUsed(_content.Items) / (float)Inventory.Slots;

    /// <summary>DD1's bosses neither surprise the party nor are surprised, and the Shambler always comes as a surprise.</summary>
    private BattleLoot.SurpriseRule SurpriseRuleAt(HallTile tile, int roomId)
    {
        var room = tile == null && roomId >= 0 ? Map.Room(roomId) : null;
        if (room?.Content == RoomContent.Boss) return new BattleLoot.SurpriseRule(false, false, false);
        if (_content?.Battles == null) return BattleLoot.SurpriseRule.Ordinary;
        string named = tile != null ? tile.MashName : room?.MashName;
        return _content.Battles.SurpriseOf(tile?.Visitor != null ? new List<string> { tile.Visitor }
            : named != null ? _content.Battles.NamedMonsters(State.Quest?.Dungeon, State.Quest?.Difficulty ?? 1, named) : null);
    }

    /// <summary>Native ExploreRoom target, shared by completion and the quest HUD.</summary>
    public static int ExploreRoomTarget(ExpeditionState state)
    {
        var goal = state.Goal;
        int roomCount = state.Map.QuestRooms.Count();
        // Native ExploreRoom::OnRaidStart excludes secret rooms and truncates the percentage target.
        return goal?.Type == "explore_room"
            ? goal.Amount != 0 ? goal.Amount : (int)(roomCount * goal.Percentage)
            : (int)(roomCount * 0.9f);
    }

    /// <summary>Mark the quest done once its goal is met (called as the party moves and fights).</summary>
    public void CheckQuest()
    {
        if (State.Ended || State.QuestComplete || State.Quest == null || _party.Alive.Count == 0) return;
        var goal = State.Goal;
        bool done = goal?.Type == "tutorial_room"
            // DD1's opening raid: reach the last room and win its fight.
            ? Map.Rooms.Any(r => r.IsQuestGoal && r.Visited && (!r.HasBattle || r.Cleared))
            : State.Quest.Type switch
        {
            "explore" => Map.QuestRooms.Count(r => r.Visited) >= ExploreRoomTarget(State),
            "cleanse" => Map.Rooms.Where(r => r.HasBattle).All(r => r.Cleared),
            "kill_boss" => Map.BossRoomId >= 0 && Map.Room(Map.BossRoomId).Cleared,
            "gather" when goal != null && goal.Amount > 0 => QuestCurioProgress(State) >= goal.Amount,
            "activate" or "inventory_activate" when goal != null && goal.Amount > 0 => State.GoalProgress >= goal.Amount,
            _ => Map.QuestRooms.Count(r => r.Visited) >= (int)(Map.QuestRooms.Count() * 0.9f),
        };
        if (!done) return;
        State.QuestComplete = true;
        Emit(CrawlEventType.QuestComplete);
    }

    /// <summary>A DD1 monster skill darkened the torch (DD1's "Darkness" effects, .torch_decrease) during a fight.</summary>
    public List<CrawlEvent> Darken(float amount)
    {
        _events.Clear();
        if (State.Ended) return Blocked();
        if (amount > 0) ChangeLight(-amount);
        return Flush();
    }

    private void ChangeLight(float delta)
    {
        if (State.Quest?.TorchBurns == false) return;
        float before = State.Light;
        State.Light = Math.Max(0f, Math.Min(100f, State.Light + delta));
        if (Math.Abs(State.Light - before) > 0.001f) Emit(CrawlEventType.LightChanged, amount: State.Light);
    }

    private Rng NextRng() => new(unchecked(State.Seed * 31 + ++State.RandomCounter * 977));

    private List<CrawlEvent> Blocked()
    {
        Emit(CrawlEventType.Blocked);
        return Flush();
    }

    private void Emit(CrawlEventType type, HallTile tile = null, int roomId = -1, string contentId = null,
                      string heroId = null, float amount = 0)
    {
        _events.Add(new CrawlEvent
        {
            Type = type,
            RoomId = roomId,
            CorridorId = tile != null ? State.CorridorId : -1,
            TileIndex = tile?.Index ?? -1,
            ContentId = contentId,
            HeroId = heroId,
            Amount = amount,
        });
    }

    private List<CrawlEvent> Flush()
    {
        CheckPartyDefeat();
        var copy = new List<CrawlEvent>(_events);
        _events.Clear();
        return copy;
    }

    public bool CheckPartyDefeat()
    {
        if (State.Party.Count == 0 || _party.Alive.Count > 0) return false;
        State.Ended = true;
        State.PendingEncounter = null;
        _events.RemoveAll(e => e.Type is CrawlEventType.Battle or CrawlEventType.Ambush);
        return true;
    }
}
