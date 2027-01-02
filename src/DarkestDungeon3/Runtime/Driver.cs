using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Game;
using Assets.Code.Utils;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Ui;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkestDungeon3.Runtime;

internal enum Phase
{
    Off,         // plain DD2
    Hamlet,      // our town screens
    Embarking,   // waiting for the DD2 host run to reach the road
    Recovery,    // a saved expedition needs a retry; preserve it instead of abandoning it
    Crawling,    // our dungeon screens
    Fighting,    // DD2 combat (our UI hidden)
    Homecoming,  // results screen before the Hamlet
}

/// <summary>
/// The DD1 game loop on top of DD2: Hamlet → embark (host a DD2 run) → crawl, handing fights to DD2 → homecoming.
/// Screens call into this; it calls into Core for rules and into the Dd2 bridge for anything in the game.
/// </summary>
internal sealed partial class Driver : MonoBehaviour
{
    private float _pace;
    public static Driver Instance { get; private set; }

    public Phase Phase { get; private set; } = Phase.Off;
    public Crawl Crawl { get; private set; }
    public Dd2Party Party { get; private set; }
    public List<string> Log { get; } = new();
    public List<string> HomecomingLog { get; private set; } = new();
    public CurioReport LastCurio => Crawl?.LastCurio;
    /// <summary>How the last expedition ended (the results screen).</summary>
    public HomecomingReport LastReport { get; private set; }
    public string RecoveryMessage { get; private set; }
    public bool CanResumeSaved => ExpeditionRecovery.Inspect(S?.Save) == ExpeditionLoadRoute.Resume;

    /// <summary>The hero shown in the bottom-left banner (DD1: click a hero to select).</summary>
    public string SelectedHeroId;
    /// <summary>For the corridor slide animation: when and which way the party last moved (+1 forward, -1 back).</summary>
    public float LastStepTime { get; private set; } = -10f;
    public int LastStepDir { get; private set; }

    private Session S => Session.Current;
    public ExpeditionState Expedition => S?.Save?.Expedition;

    private void Awake()
    {
        Instance = this;
        Dd2Combat.Finished += OnFightFinished;
    }

    private void OnDestroy()
    {
        Dd2Combat.Finished -= OnFightFinished;
        RegionSceneryArt.Clear();
        NativeCurioArt.Clear();
    }

    public void Say(string line)
    {
        Log.Add(line);
        if (Log.Count > 60) Log.RemoveAt(0);
        Plugin.Log.LogInfo("[dd3] " + line);
    }

    private void Update()
    {
        Footsteps();
        HeroStage.WalkDistancePixels = HeroStage.WalkSpeed = 0;
        LeftForMainMenu();
        Dd2Run.Update();
        CampaignAssets.Update();
        // Start behind the completed objective and keep preparing through both
        // results pages, including DD2's own scene transition. Never requires OnGUI.
        if (Phase == Phase.Homecoming || Phase is Phase.Crawling or Phase.Fighting && Expedition?.QuestComplete == true)
            HamletStage.Instance?.Prewarm();
        SpineArt.Update();
        Art.Update();
        if (Phase is Phase.Hamlet or Phase.Homecoming)
        {
            if (S?.Save?.Estate is { } estate) Art.PrepareHamletScreens(estate);
        }
        else if (Phase is Phase.Embarking or Phase.Crawling)
        {
            Art.PrepareExpeditionScreens(S?.Save?.Estate, Expedition);
            ExpeditionMapEffects.Prepare();
        }
        Ui.CinematicCache.Update();
        ItemText.Prime();
        CompiledAhead.Update(this);
        string region = Phase is Phase.Embarking or Phase.Crawling or Phase.Fighting ? PaintedPacks.Scenery(Expedition?.Quest) : null;
        RegionSceneryArt.Prepare(region, PaintedPacks.Paints(region));
        NativeCurioArt.Prepare(Phase is Phase.Embarking or Phase.Crawling or Phase.Fighting ? Expedition : null);
        var view = ExpeditionViewStage.Instance;
        Dd1Audio.Update(Phase, RegionalScenery.Of(Expedition?.Quest), view?.SceneName, Expedition?.Camp != null,
                        Expedition?.Light ?? 100f, Expedition is { InRoom: false },
                        boss: Expedition is { InRoom: true } && Crawl?.CurrentRoom?.Content == Core.Dungeon.RoomContent.Boss,
                        won: LastReport?.Result == "complete", fires: view?.FiresHeard ?? default,
                        quest: Soundscape.Of(Expedition?.Quest));
        Ancestor.Update(Phase);
        Talk.Tick(this);
        if (Phase == Phase.Fighting && Dd2Combat.InFight)
        {
            Dd1Backdrop.Update();
            using (FrameTally.Time("the fight watched")) Dd2Combat.Tick();
        }
        var stage = HeroStage.Instance;
        // A fight in place keeps showing the corridor heroes until the fight itself shows through: they stop, turn to
        // the enemy and step to their battle places (and back when it ends).
        bool fighting = Phase == Phase.Fighting;
        bool fightCover = fighting && Dd2Combat.InPlace && Dd2Combat.CoverAlpha > 0f;
        bool closeUp = fighting && ResolveStage.Shows != 0;   // the camera goes in on one of them, who stands as on the road
        if (fighting) HeroStage.WalkSpeed = 0f;
        stage?.SetVisible((Phase == Phase.Crawling || fightCover || closeUp) && Plugin.HeroModels.Value && !HeroStage.RendersBlack);
        if (fighting && Dd2Combat.InFight && Dd2Combat.InPlace && !closeUp)
            stage?.SetBattleBlend(Dd1Backdrop.HeroTargets, Dd2Combat.LayoutBlend, Dd2Combat.TurnBlend);
        else stage?.EndBattleBlend();
        if (closeUp && stage != null) PlaceParty(stage, camping: false);
        if (Phase != Phase.Crawling || Crawl == null) { Arriving = false; _sceneMotion.Reset(); _comingFight = null; _pace = 0f; return; }
        if (FinishExplorationDefeat()) return;
        LockRoadInput();
        if (stage != null && Plugin.HeroModels.Value)
        {
            HeroStage.HeroScale = Plugin.HeroModelScale.Value;
            PlaceParty(stage, ExpeditionViewStage.Seated(Expedition));
        }
        if (Arriving)
        {
            float waited = Time.unscaledTime - _enteredAt;
            bool allThere = ExpeditionViewStage.Instance?.SceneComing(this) != true && !HeroStage.Coming;
            if (allThere && !Rehearsing) _allThereAt = Time.unscaledTime;
            Rehearsing = allThere;
            Arriving = waited < FirstSightSeconds && !(Rehearsing && _dark);
            if (Arriving)   // nobody walks and nothing attacks before the player can see it
            {
                if (FightComing) Gui.HoldAnnouncement();
                return;
            }
            Plugin.Log.LogInfo($"[dd3] first sight of {Expedition.Quest.Dungeon} after {waited:0.00} s");
            if (_setsOut) { Ancestor.Arrive(Expedition.Quest); Talk.Arrive(this); }
            _setsOut = false;
            // a save that goes on in the middle of a fight: the player sees where, then it begins
            if (_comingFight is { } saved) _comingFight = (saved.Kind, saved.Heroes, saved.Monsters, Time.unscaledTime, saved.Trial);
            _fightNotBefore = Time.unscaledTime + ResumeBeat;
        }
        if (Ui.PauseMenu.Up) { _pace = 0f; return; }
        StartComingFight();
        if (Phase != Phase.Crawling) return;
        StepTemptation();
        if (Phase != Phase.Crawling || Crawl == null) return;
        var kb = Keyboard.current;
        Walk(kb);
        if (Phase != Phase.Crawling || Crawl == null) return;   // a step can end the expedition
        UpdateSceneMotion();
        TalkOnTheWay();
        if (Phase != Phase.Crawling || Crawl == null) return;   // the night can end it too
        if (kb != null && kb.tKey.wasPressedThisFrame)
        {
            if (kb.shiftKey.isPressed) SnuffTorch(kb.ctrlKey.isPressed); else UseTorch();
        }
    }

    private readonly List<string> _standing = new();
    private int _standingAt = -1;

    /// <summary>Who stands, from the front: the living close up behind a hero who fell, as DD1's ranks do.</summary>
    public IReadOnlyList<string> Standing
    {
        get
        {
            if (_standingAt == Time.frameCount) return _standing;
            _standingAt = Time.frameCount;
            _standing.Clear();
            if (Expedition == null || Party == null) return _standing;
            foreach (var id in Expedition.Party)
                if (Party.Guid(id) is var guid && guid != 0 && !Dd2Api.IsDead(guid)) _standing.Add(id);
            return _standing;
        }
    }

    private readonly List<uint> _ranks = new();
    private readonly List<float> _rankX = new();

    private void PlaceParty(HeroStage stage, bool camping)
    {
        _ranks.Clear();
        _rankX.Clear();
        foreach (var id in Standing)
        {
            _rankX.Add(HeroFormation.X(_ranks.Count, camping));
            _ranks.Add(Party.Guid(id));
        }
        stage.SetParty(_ranks, _rankX, camping);
    }

    /// <summary>The party of the next estate must not walk on through the gate the last one had chosen.</summary>
    private void ForgetTheWay()
    {
        StopWalking();
        _travelTo = _doorTo = -1;
        _doorCrawl = null;
        _mouseWalk = 0;
        _walkVelocity = _pace = WalkProgress = 0f;
        _interruptsThisStep = false;
    }

    private void LeftForMainMenu()
    {
        if (Phase is Phase.Crawling or Phase.Fighting && GameModeMgr.CurrentMode == GameModeType.MAIN_MENU)
        {
            var modes = Dd2Api.Modes;
            if (modes != null && !modes.IsChangingState())
            {
                Plugin.Log.LogInfo($"[run] left for the main menu while {Phase}; the expedition stays as last saved");
                PutAway();
                Dd2Run.Abandoned();
            }
        }
    }

    /// <summary>The expedition is on the disk; nothing of it stays in the scene.</summary>
    private void PutAway()
    {
        Dd2Combat.Abandoned();
        ResolveMoments.Clear();
        ForgetTheWay();
        _comingFight = null;
        Arriving = false;
        Crawl = null;
        Party = null;
        SelectedHeroId = null;
        HeroStage.Instance?.Clear();
        Phase = Phase.Off;
    }

    // ---------------- the pause menu ----------------

    internal bool CanPause => Phase == Phase.Hamlet ? !OpeningDue : RoadIsQuiet;

    /// <summary>Nobody goes through a gate, no fight is about to begin, and nobody's resolve is tested.</summary>
    private bool RoadIsQuiet => Phase == Phase.Crawling && Crawl != null && Expedition != null && !Arriving && !FightComing && !DoorTransitioning
        && ResolveMoments.Next == null && ExpeditionViewStage.Instance?.IsCrossing(Expedition) != true;

    internal void StandStill()
    {
        StopWalking();
        _mouseWalk = 0;
        _walkVelocity = _pace = 0f;
    }

    /// <summary>The estate and its expedition as they stand reach the disk. False: they did not, and nobody should leave.</summary>
    internal bool KeepBeforeLeaving()
    {
        bool kept = S.PersistNow();
        if (!kept) Ui.Gui.Announce($"{(Expedition != null ? "The expedition" : "Your estate")} could not be saved, so you are still here.", 4f);
        return kept;
    }

    /// <summary>Back to DD2's main menu. The expedition waits in its estate as it stands.</summary>
    internal bool LeaveForMainMenu()
    {
        if (Dd2Api.Modes?.IsChangingState() != false) { Ui.Gui.Announce("The game is still changing scenes. Try again in a moment."); return false; }
        if (!RoadIsQuiet || !KeepBeforeLeaving()) return false;
        Plugin.Log.LogInfo("[run] to the main menu from the pause menu; the expedition is saved");
        PutAway();
        Dd2Run.End();
        return true;
    }

    /// <summary>
    /// DD2 steers its stagecoach with the "Driving" input map, still live behind our crawl screen: switch it off
    /// so walking keys never drive the hidden coach. DD2 turns it back on whenever it changes mode.
    /// </summary>
    private void LockRoadInput()
    {
        if (GameModeMgr.CurrentMode != GameModeType.DRIVING) return;
        var input = Assets.Code.Utils.SingletonMonoBehaviour<Assets.Code.Inputs.InputSystemBhv>.Instance;
        input?.SetInputActionMapEnabled(GameModeType.DRIVING.m_inputMapName, false);
    }

    // ---------------- Hamlet ----------------

    public void EnterHamlet(int slot, string newEstateName = null)
    {
        ForgetTheWay();
        Crawl = null; Party = null; SelectedHeroId = null; LastReport = null; RecoveryMessage = null;
        HeroStage.Instance?.Clear(); Log.Clear(); HomecomingLog.Clear();
        Phase = Phase.Off;
        LogDd2Libraries();
        try { S.LoadOrCreate(slot, newEstateName); }
        catch (System.Exception e)
        {
            Plugin.Log.LogError("[session] estate could not load: " + e);
            RecoveryFailed("The saved estate could not be read. Its files have been kept. Return to the main menu and try again.");
            return;
        }
        var route = ExpeditionRecovery.Inspect(S.Save);
        if (route == ExpeditionLoadRoute.Refund)
        {
            var stillborn = Expedition;
            // The party never reached the dungeon (the game closed or failed during embark): call it off.
            ExpeditionRecovery.CancelDeparture(S.Save);
            Say($"The expedition never left. {stillborn.ProvisionCost} gold of provisions refunded.");
            S.Persist();
        }
        else if (route == ExpeditionLoadRoute.Resume)
        {
            ResumeExpedition();
            return;
        }
        else if (route == ExpeditionLoadRoute.Results)
        {
            Expedition.Ended = true;
            CompleteHomecoming(ExpeditionParty.Outcomes(Expedition, S.Save.Estate));
            return;
        }
        else if (route == ExpeditionLoadRoute.Invalid)
        {
            RecoveryFailed("The saved dungeon could not be restored. Your expedition has been kept.");
            return;
        }
        Phase = Phase.Hamlet;
    }

    public void ResumeExpedition()
    {
        if (!CanResumeSaved || Phase is Phase.Embarking or Phase.Fighting or Phase.Crawling) return;
        ExpeditionFight.RestoreParty(Expedition);
        _setsOut = false;
        Phase = Phase.Embarking;
        string scenery = PaintedPacks.Scenery(Expedition.Quest);
        RegionSceneryArt.Prepare(scenery, PaintedPacks.Paints(scenery));
        NativeCurioArt.Prepare(Expedition);
        Say("Returning to the saved expedition.");
        if (!Dd2Run.Start(OnRoadReady, () => RecoveryFailed("The dungeon could not open. Retry when the game is ready."), Confessions.Of(Expedition.Quest)?.Boss))
            RecoveryFailed("The game is still changing scenes. Your expedition is saved; try again in a moment.");
    }

    private void RecoveryFailed(string message)
    {
        RecoveryMessage = message;
        Phase = Phase.Recovery;
        Say(message);
    }

    public void LeaveHamlet()
    {
        S?.PersistNow();
        Phase = Phase.Off;
    }

    private static void LogDd2Libraries()
    {
        var quirks = Assets.Code.Utils.SingletonMonoBehaviour<Assets.Code.Library.Library<string, Assets.Code.Quirk.QuirkDefinition>>.Instance;
        var items = Assets.Code.Utils.SingletonMonoBehaviour<Assets.Code.Library.Library<string, Assets.Code.Item.ItemDefinition>>.Instance;
        Plugin.Log.LogInfo($"[dd2] at the Hamlet: quirk library {(quirks == null ? "missing" : quirks.GetNumberOfLibraryElements().ToString())}, " +
                           $"item library {(items == null ? "missing" : items.GetNumberOfLibraryElements().ToString())}");
    }

    // ---------------- Embark ----------------

    public string Embark(QuestOffer quest, List<HeroRecord> party, Inventory bought, bool opening = false)
    {
        string why;
        try
        {
            why = Core.Campaign.Embark.PrepareDeparture(S.Save, S.Hamlet, quest, party, bought,
                S.Provisioner, S.Content.Items, () => S.PersistNow(), opening);
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogError("[embark] the expedition could not be prepared: " + e);
            return "This expedition could not be prepared. Nothing was spent; choose another quest.";
        }
        if (why != null) return why;

        Phase = Phase.Embarking;
        string scenery = PaintedPacks.Scenery(quest);
        RegionSceneryArt.Prepare(scenery, PaintedPacks.Paints(scenery));
        NativeCurioArt.Prepare(Expedition);
        Say($"The party sets out: {quest}.");
        _setsOut = true;
        Ancestor.SetOut(quest);
        if (!Dd2Run.Start(OnRoadReady, () => RecoveryFailed("The dungeon could not open. Re-open the estate to cancel this departure."), Confessions.Of(quest)?.Boss))
            RecoveryFailed("The dungeon could not open. Re-open the estate to cancel this departure.");
        return null;
    }

    /// <summary>A new estate still has DD1's opening raid to play (the road and its bandits).</summary>
    public bool OpeningDue => Phase == Phase.Hamlet && S?.Save?.Estate is { OpeningRaidPending: true } && S.Save.Expedition == null;

    /// <summary>
    /// A new estate's opening, called by the UI once the cinematics are over and the Old Road's loading screen has been
    /// up a moment: the party sets out exactly like any embark (it froze when started from Update right after the
    /// cinematics), before the first week begins.
    /// </summary>
    public void EmbarkOpening()
    {
        if (!OpeningDue) return;
        var opening = S.Hamlet.OpeningRaid();
        if (opening is not { } o) { S.Save.Estate.OpeningRaidPending = false; S.Persist(); return; }
        Plugin.Log.LogInfo($"[opening] {string.Join(" and ", o.Party.Select(h => h.Name))} set out on the Old Road ({o.Quest.Dungeon}, {o.Quest.GoalId})");
        string why = Embark(o.Quest, o.Party, o.Pack, opening: true);
        if (why != null)
        {
            Plugin.Log.LogWarning("[opening] " + why);
            RecoveryFailed(why); // Keep the opening pending; a failed save/preparation must not skip it.
        }
    }

    private const float FirstSightSeconds = 10f, ResumeBeat = .8f;
    private float _fightNotBefore;
    private float _enteredAt;
    private bool _setsOut;   // a new expedition, not one that goes on from a save

    /// <summary>The party has come to the dungeon, but its scenery or its heroes are still being made. The loading page
    /// stays up until both can be seen, so nothing appears bit by bit.</summary>
    public bool Arriving { get; private set; }

    // A page's first picture takes longest: its letters, its pictures and the party's own come to the graphics card.
    private const int Rehearsals = 3;
    private const float NobodyLooks = 1f;   // a window that is not drawn rehearses nothing, and nobody is to wait for it
    private int _rehearsed;
    private float _allThereAt;
    private bool _dark;

    /// <summary>All is there. The road's page is drawn under the loading page some times before that goes.</summary>
    internal bool Rehearsing { get; private set; }

    internal void Rehearsed() => _rehearsed++;

    /// <summary>The loading page has nothing left to cover.</summary>
    internal bool MayArrive => Arriving && Rehearsing && !_dark
        && (_rehearsed >= Rehearsals || Time.unscaledTime - _allThereAt > NobodyLooks);

    /// <summary>It has gone dark: the road is the next that is seen.</summary>
    internal void Arrive() => _dark = true;

    private int _roadArtCallback;
    private void OnRoadReady()
    {
        int callback = ++_roadArtCallback;
        StartCoroutine(WaitForCurioArt(Expedition, callback));
    }

    private IEnumerator WaitForCurioArt(ExpeditionState expedition, int callback)
    {
        // Starts alongside the host's departure. A bad/missing private pack
        // cannot trap the player on the torch screen or change expedition RNG.
        float since = Time.realtimeSinceStartup;
        while (ReferenceEquals(expedition, Expedition) && callback == _roadArtCallback && Phase == Phase.Embarking)
        {
            NativeCurioArt.Prepare(expedition);
            float waited = Time.realtimeSinceStartup - since;
            bool furnished = NativeCurioArt.Ready && ExpeditionViewStage.Instance?.PropsReady(expedition) != false;
            if ((furnished || waited >= 2f) && (CombatAssetPrewarm.PartyReady || waited >= 10f)) break;
            yield return null;
        }
        if (expedition == null || !ReferenceEquals(expedition, Expedition) || callback != _roadArtCallback || Phase != Phase.Embarking)
            yield break;
        EnterRoadAfterCurioWarmup();
    }

    private void EnterRoadAfterCurioWarmup()
    {
        bool resuming = Expedition.Started;
        var heroes = Expedition.Party.Select(id => S.Save.Estate.Hero(id)).Where(h => h != null).ToList();
        var conditions = resuming ? Expedition.PartyStates : null;
        int expected = heroes.Count(h => ExpeditionParty.HeroForRestore(h, conditions != null && conditions.TryGetValue(h.Id, out var condition) ? condition : null) != null);
        Dictionary<string, uint> guids;
        using (FrameTally.Time("the party made")) guids = Dd2Heroes.BuildParty(heroes, conditions);
        if (guids.Count != expected || expected == 0)
        {
            RecoveryFailed("The party could not be restored. Your expedition is saved; try again.");
            return;
        }
        // DD1's first raid goes on from a save in which its two heroes stand on the Old Road already.
        if (!resuming && Expedition.Quest.MapName != Core.Dungeon.PlotMap.Opening)
            foreach (uint guid in guids.Values) Dd1Stress.SetOut(Dd2Api.Actor(guid));
        Party = new Dd2Party(guids, S.Catalog);
        Crawl = new Crawl(Expedition, S.Rules, Party, S.Content);
        Crawl.HeroDd1Class = id => S.Campaign.HeroUpgrades.Dd1Class(S.Save.Estate.Hero(id)?.ClassId);
        Crawl.HeroAfflicted = id => Dd1Stress.Afflicted(Dd2Api.Actor(Party.Guid(id)));
        Crawl.HeroStress = id => ResolveStress.Dd1(Dd2Api.Actor(Party.Guid(id))?.Stress ?? 0f);
        Crawl.Urges = Urges;
        Crawl.EquipmentBuffs = EquipmentBuffs;
        Crawl.TrinketOfRarity = (rarity, rng) => S.Catalog.RandomTrinket(rarity, rng);
        CapturePartyState();
        Dd2Api.Torch = Expedition.Light;
        Phase = Phase.Crawling;
        Arriving = true;
        Rehearsing = _dark = false;
        _rehearsed = 0;
        _enteredAt = Time.unscaledTime;
        Say($"{(resuming ? "Returned to" : "Entered")} {S.Zones.ZoneName(Expedition.Quest.Dungeon)}.");
        if (FadedMemory.Active(Expedition)) { StartFight(FightKind.Room, false); return; }
        Handle(resuming ? Crawl.Resume() : Crawl.Begin());
    }

    /// <summary>DD1 buffs of the trinkets a hero wears and of the quirks they have. Trinkets are read from the estate, so a homecoming
    /// resumed from a save (no crawl yet) pays the same resolve XP bonus as one finished in play.</summary>
    private IEnumerable<Core.Dd1.Dd1Buff> EquipmentBuffs(string heroId) =>
        S.Save.Estate.Hero(heroId)?.WornTrinkets.Select(Dd1TrinketData.Get).Where(t => t != null)
            .SelectMany(t => t.BuffIds).Select(S.Content.Buffs.Get).Where(b => b != null).Concat(QuirkBuffs(heroId));

    /// <summary>What a hero's quirks do by DD1's rules.</summary>
    internal IEnumerable<Core.Dd1.Dd1Buff> QuirkBuffs(string heroId) =>
        S.Save.Estate.Hero(heroId) is { } hero ? S.Campaign.Quirks.Buffs(ExpeditionParty.Now(Expedition, hero).Quirks) : Enumerable.Empty<Core.Dd1.Dd1Buff>();

    /// <summary>What draws a hero to curios: what their resolve made of them, and their quirks.</summary>
    private IEnumerable<Urge> Urges(string heroId)
    {
        if (S.Save.Estate.Hero(heroId) is not { } hero) return Enumerable.Empty<Urge>();
        var actor = Dd2Api.Actor(Party.Guid(heroId));
        var affliction = Dd1Stress.Afflicted(actor) ? Urge.Of(heroId, S.ResolveRules.Get(Dd1Stress.Trait(actor))) : null;
        var quirks = S.Campaign.Quirks.Urges(heroId, ExpeditionParty.Now(Expedition, hero).Quirks);
        return affliction == null ? quirks : quirks.Prepend(affliction);
    }

    public void CapturePartyState()
    {
        if (Party == null || Expedition == null || Crawl?.State != Expedition) return;
        var snapshots = new List<ExpeditionHeroState>();
        foreach (var id in Expedition.Party)
            if (S.Save.Estate.Hero(id) is { } hero
                && Dd2Heroes.TryCapture(hero, Party.Guid(id), Expedition.PartyStates.TryGetValue(id, out var previous) ? previous : null, out var snapshot))
                snapshots.Add(snapshot);
        ExpeditionParty.Capture(Expedition, snapshots);
    }

    // ---------------- Crawl ----------------

    public bool EnterSecretRoom() => ChangeSecretRoom(enter: true);
    public bool ExitSecretRoom() => ChangeSecretRoom(enter: false);

    private bool ChangeSecretRoom(bool enter)
    {
        if (Phase != Phase.Crawling || Crawl == null || !Crawl.CanNavigate || Ui.UiRoot.ModalOpen || _travelTo >= 0
            || (enter ? !Crawl.CanEnterSecretRoom : Crawl.CurrentRoom?.IsSecret != true)) return false;
        StopWalking(); _mouseWalk = 0; _walkVelocity = _pace = 0; WalkProgress = 0;
        int before = Expedition.RoomId;
        Handle(enter ? Crawl.EnterSecretRoom() : Crawl.ExitSecretRoom());
        if (Expedition.RoomId == before) return false;
        _interruptsThisStep = false; // this explicit transition already stopped the route
        _wasInRoom = Expedition.InRoom;
        _fadeInFrom = Time.unscaledTime;
        Dd1Audio.Door(opens: true);
        return true;
    }

    // ---- DD1 walking: hold D/→ to walk the hallway (A/← backs up at half speed); in a room the arrows pick the exit ----

    private bool _continuousStep;

    /// <summary>Where the party stands in its square, from -0.5 (just in from behind) to +0.5 (about to leave
    /// ahead), + toward the heading: the hallway scrolls by this much. It stays put when the party stops, as in DD1;
    /// the next square is entered at the halfway mark.</summary>
    public float WalkProgress { get; private set; }

    /// <summary>The party is walking right now (held key or auto-walk): heroes bob.</summary>
    public bool IsMovingNow => Mathf.Abs(_walkVelocity) > 0.01f || IsWalking || Time.unscaledTime - LastStepTime < SecondsPerSquare;
    private float _walkVelocity;

    /// <summary>
    /// DD1 walking. In a hallway the party walks continuously: hold D/→ (A/← backs up at half speed), or follow a
    /// route picked on the map. Squares are entered as the party walks into them. Rooms are left through a fade, by
    /// the arrows (the exit that way on the map) or by the route.
    /// </summary>
    private void Walk(UnityEngine.InputSystem.Keyboard kb)
    {
        _walkVelocity = 0f;
        var view = ExpeditionViewStage.Instance;
        if (view is not null && view.Arriving(Expedition) && !view.MayWalk(Expedition))
        {
            _pace = 0f;
            MouseWalk();
            return;
        }
        if (view is not null && view.CampChanging || UpdateDoorTransition())
        {
            _mouseWalk = 0;
            _pace = 0f;
            return;
        }
        if (!Crawl.CanNavigate || Ui.UiRoot.ModalOpen)
        {
            _mouseWalk = 0;
            _pace = 0f;
            if (_travelTo >= 0) view?.CancelPassage();
            _travelTo = -1;
            StopWalking();
            return;
        }
        if (Expedition.InRoom != _wasInRoom) { _wasInRoom = Expedition.InRoom; _fadeInFrom = Time.unscaledTime; }
        if (_travelTo >= 0)
        {
            WalkProgress = (_pace = 0f);
            if (!(Time.unscaledTime - _travelFrom < PassageDuration))
            {
                int to = _travelTo;
                _travelTo = -1;
                view?.CrossThreshold(Expedition);
                Travel(to);
                if (Expedition == null) return;   // the last of the party died on the way in
                WalkProgress = Expedition.InRoom ? 0f : -0.45f;
                _wasInRoom = Expedition.InRoom;
                _fadeInFrom = Time.unscaledTime;
                if (_interruptsThisStep)
                {
                    StopWalking();
                    _interruptsThisStep = false;
                }
            }
            return;
        }
        int mouse = MouseWalk();
        bool right = mouse > 0 || (kb != null && (kb.dKey.isPressed || kb.rightArrowKey.isPressed));
        bool left = mouse < 0 || (kb != null && (kb.aKey.isPressed || kb.leftArrowKey.isPressed));

        if (Expedition.InRoom)
        {
            WalkProgress = (_pace = 0f);
            if (Crawl.IsBlocked)
            {
                StopWalking();
                return;
            }
            bool rightNow = kb != null && (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame);
            bool leftNow = kb != null && (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame);
            bool touch = kb != null && kb.wKey.wasPressedThisFrame;
            if (Ui.RoadScrolls.Reading) return;   // the keys are the curio's
            if (touch && Crawl.CurioHere != null && Touch()) return;
            bool up = touch || kb != null && kb.upArrowKey.wasPressedThisFrame;
            bool down = kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame);
            Vector2 dir = rightNow ? Vector2.right
                : (leftNow ? Vector2.left : (up ? Vector2.down : (down ? Vector2.up : Vector2.zero)));
            if (Crawl.CurrentRoom.IsSecret && dir != Vector2.zero) ExitSecretRoom();
            else if (dir != Vector2.zero)
            {
                int exit = ExitToward(dir);
                if (exit >= 0)
                {
                    StopWalking();
                    BeginTravel(exit);
                }
            }
            else
            {
                if (!IsWalking) return;
                if (_routeTargetTile.corridor >= 0)
                {
                    BeginTravel(Expedition.Map.Corridor(_routeTargetTile.corridor).Other(Expedition.RoomId));
                    return;
                }
                while (_route.Count > 0 && _route.Peek() == Expedition.RoomId) _route.Dequeue();
                if (_route.Count == 0) StopWalking();
                else BeginTravel(_route.Peek());
            }
        }
        else if (!(Time.unscaledTime - LastStepTime < SecondsPerSquare))
        {
            if (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) && Touch()) return;
            int intent = !_comingFight.HasValue ? (right ^ left ? (right ? 1 : -1) : 0) : 0;
            if (intent != 0 || _comingFight.HasValue) StopWalking();
            else if (IsWalking) intent = RouteIntent();
            AdvanceWalk(intent, Time.unscaledDeltaTime, view?.RunningIn ?? 0f);
        }
    }

    /// <summary>DD1's key for what is before the party, W or the up arrow: a curio's page opens, a hero goes to a trap that was spotted,
    /// or the party enters the door it stands at.</summary>
    private bool Touch()
    {
        if (_comingFight.HasValue || Crawl.IsBlocked) return false;
        bool trap = Crawl.CurrentTile is { Content: Core.Dungeon.HallContent.Trap, Resolved: false, Scouted: true };
        if (Crawl.CurioHere != null || trap)
        {
            StopWalking();
            _pace = 0f;
            Ui.HallThings.Touch(trap);
            return true;
        }
        if (Expedition.InRoom) return false;
        if (Crawl.CanEnterSecretRoom) { StopWalking(); _pace = 0f; EnterSecretRoom(); return true; }
        int ahead = Expedition.HeadingRoomId;
        return EnterDoor(ahead) || EnterDoor(Crawl.CurrentCorridor.Other(ahead));
    }

    private int _mouseWalk;

    /// <summary>DD1: hold the mouse button at the right of the hallway to walk on, at the left to back up.</summary>
    private int MouseWalk()
    {
        var m = UnityEngine.InputSystem.Mouse.current;
        if (m == null || !m.leftButton.isPressed || Ui.Drag.Active) return _mouseWalk = 0;
        if (m.leftButton.wasPressedThisFrame)
        {
            var p = m.position.ReadValue();
            float x = p.x * 1920f / Screen.width, y = (Screen.height - p.y) * 1080f / Screen.height;
            _mouseWalk = y > 160 && y < 700 ? (x > 1210 ? 1 : x < 200 ? -1 : 0) : 0;
        }
        return _mouseWalk;
    }

    /// <summary>Which way the map route goes from here in the hallway: +1 ahead, -1 back, 0 arrived.</summary>
    private int RouteIntent()
    {
        var c = Crawl.CurrentCorridor;
        if (_routeTargetTile.corridor >= 0)
        {
            int idx = _routeTargetTile.tile;
            if (_routeTargetTile.corridor != c.Id || Expedition.TileIndex == idx) { StopWalking(); return 0; }
            return (idx > Expedition.TileIndex) == (Expedition.HeadingRoomId == c.RoomB) ? 1 : -1;
        }
        int next = _route.Count > 0 ? _route.Peek() : _routeTargetRoom;
        if (next < 0) { StopWalking(); return 0; }
        return Expedition.HeadingRoomId == next ? 1 : -1;
    }

    // ---- DD1's fades: out of a room into a hallway, and into a room at the end of one ----

    private const float FadeSeconds = 0.3f;
    private int _travelTo = -1;
    private float _travelFrom, _fadeInFrom = -10f;
    private bool _wasInRoom;

    private float _nextFootstep;

    private void BeginTravel(int roomId)
    {
        if (ExpeditionViewStage.Instance is { } view && (view.IsCrossing(Expedition) || view.BeyondHolds)) return;
        var edge = Expedition.Map.FindCorridor(Expedition.RoomId, roomId);
        if (edge != null) ExpeditionViewStage.Instance?.BeginPassage(Expedition, edge.Id, Expedition.RoomId, 0f);
        Dd1Audio.Door(opens: true);
        _travelTo = roomId;
        _travelFrom = Time.unscaledTime;
    }

    /// <summary>How dark the scene is from a transition (0 clear .. 1 black).</summary>
    public float FadeAlpha
    {
        get
        {
            float now = Time.unscaledTime;
            if (ExpeditionViewStage.Instance?.IsCrossing(Expedition) == true) return 0;
            if (_travelTo >= 0) return Mathf.Clamp01((now - _travelFrom) / FadeSeconds);
            float fadeIn = 1f - Mathf.Clamp01((now - _fadeInFrom) / (FadeSeconds * 1.4f));
            return Mathf.Clamp01(Mathf.Max(fadeIn, DoorFade));
        }
    }

    private bool _interruptsThisStep;

    /// <summary>The room exit closest to a direction on the map (DD1 rooms are left by their doors to the map's neighbours).</summary>
    private int ExitToward(Vector2 dir)
    {
        var map = Expedition.Map;
        var here = map.Room(Expedition.RoomId);
        int best = -1;
        float bestScore = 0.3f;
        foreach (int n in map.Neighbours(here.Id))
        {
            var r = map.Room(n);
            var delta = new Vector2(r.X - here.X, r.Y - here.Y);
            if (delta == Vector2.zero) continue;
            float score = Vector2.Dot(delta.normalized, dir);
            if (score > bestScore) { bestScore = score; best = n; }
        }
        return best;
    }

    public void UseTorch()
    {
        float before = Expedition.Light;
        Handle(Crawl.UseTorch());
        if (Expedition.Light > before) Dd1Audio.Play("/general/items/torch");   // the torch itself flares up
    }

    /// <summary>DD1: Shift takes a quarter of the light away, Shift and Ctrl all of it, for those who trade safety for loot.</summary>
    public void SnuffTorch(bool all) => Handle(Crawl.SnuffTorch(all ? 100f : 25f));

    /// <summary>A monster's skill eats at the party's light. DD2 fights by a light of its own, and what is left of that is the
    /// party's again when the fight ends.</summary>
    internal void Darken(int amount)
    {
        if (Crawl == null) return;
        Crawl.Darken(amount);
        Dd2Api.Torch = Expedition.Light;
        Ui.Gui.Announce("The darkness deepens.");
    }

    public void Fight()
    {
        if (Crawl != null && Phase == Phase.Crawling && Crawl.FightWaiting)
        {
            bool inRoom = Expedition.InRoom;
            Room room = inRoom ? Crawl.CurrentRoom : null;
            var pending = Expedition.PendingEncounter;
            var kind = pending != null && pending.Type == CrawlEventType.Ambush && pending.ContentId == "camp"
                ? FightKind.CampAmbush : (room != null && (room.Content == RoomContent.Boss || Crawl.ConfessionIn(room) != null) && !room.Cleared ? FightKind.Boss
                : (inRoom ? FightKind.Room : FightKind.Hall));
            StartWhenReady(kind, pending?.HeroesSurprised ?? false, pending?.MonstersSurprised ?? false);
        }
    }

    private bool _lair;   // the battle that is fought is the quest's boss
    private int _debugFights;
    private bool _exportedBossFight;

    /// <summary>Testing (F1): a hall fight against a lone Lost Battalion knight, which the private exported model
    /// (<see cref="ExportedBoss"/>) stands in for.</summary>
    public void DebugExportedBossFight()
    {
        if (Phase != Phase.Crawling || FadedMemory.Active(Expedition)) return;
        _exportedBossFight = true;
        try { StartFight(FightKind.Hall, heroesSurprised: false); }
        finally { _exportedBossFight = false; }
    }

    /// <summary>Testing (F11): start a hall fight right here; alternately the heroes and the monsters are surprised.</summary>
    public void DebugFight()
    {
        if (Phase != Phase.Crawling) return;
        bool heroes = _debugFights++ % 2 == 0;
        StartFight(FightKind.Hall, heroesSurprised: heroes, monstersSurprised: !heroes);
    }

    private BossTrial _calling, _trial;   // the test fight being started, and the one that is on; null for every other

    /// <summary>Testing (Ctrl+1 to 8 for DD1's bosses, with Shift for DD2's, Ctrl+Alt+1 to 5 for those of the confessions): a fight with that boss right here, as strong as
    /// this quest is hard. The expedition does not count it. Test estates only.</summary>
    public void DebugBossFight(int number, bool dd1s, bool confessions = false)
    {
        if (Ui.PauseMenu.Up || FightComing || Phase is Phase.Fighting or Phase.Embarking) return;
        if (Phase != Phase.Crawling || Expedition == null) { RefuseBoss("Start an expedition in one of DD2's regions first, then call the boss."); return; }
        if (!BossTrial.Allowed(S.SavePath)) { RefuseBoss("Boss test fights only work on the test estates (2, 9 and 10)."); return; }
        if (!ZoneBase.IsExtra(Expedition.Quest.Dungeon)) { RefuseBoss("Boss test fights need one of DD2's regions."); return; }
        if (!Crawl.CanNavigate || Crawl.FightWaiting || FadedMemory.Active(Expedition) || ExpeditionFight.Current(Expedition) != null)
        {
            RefuseBoss("Finish what is happening here first, then call the boss.");
            return;
        }
        var bosses = confessions ? BossTrial.Confessions : BossTrial.All(S.Zones, dd1s);
        if (number < 0 || number >= bosses.Count) return;
        StopWalking();
        var trial = bosses[number];
        Say($"Test fight: the {QuestText.Boss(trial.Boss.Key)}.");
        // Nobody could foresee who comes: they are read first, like everybody else of a quest.
        int difficulty = Expedition.Quest.Difficulty;
        var rng = FightRng();
        var plan = trial.Plan(S.Zones, difficulty, rng);
        CombatAssetPrewarm.Expect(plan, trial.Monsters(S.Content.Battles, difficulty, rng));
        StartWhenReady(FightKind.Boss, heroesSurprised: false, monstersSurprised: false, trial);
    }

    private Rng FightRng() => new(Expedition.Seed * 7 + Expedition.BattlesWon * 131 + Expedition.StepsTaken);

    /// <summary>Why the key does nothing. The log alone left the owner guessing.</summary>
    private void RefuseBoss(string why)
    {
        Say(why);
        Ui.Gui.Announce(why, 3.5f);
    }

    private void StartFight(FightKind kind, bool heroesSurprised, bool monstersSurprised = false)
    {
        var quest = Expedition.Quest;
        var rng = FightRng();
        var confession = kind == FightKind.Boss && _calling == null && Expedition.InRoom && !FadedMemory.Active(Expedition) ? Crawl.ConfessionIn(Crawl.CurrentRoom) : null;
        var plan = _calling?.Plan(S.Zones, quest.Difficulty, rng) ?? S.Zones.Plan(quest.Dungeon, quest.Difficulty, kind, rng, confession?.Id ?? quest.BossId);
        if (_calling == null && quest.MapName == Core.Dungeon.PlotMap.Opening && plan.NativePresentation) plan.Enemies = S.Zones.OldRoadEnemies(kind);
        if (_exportedBossFight) plan.Enemies = new List<string> { ExportedBoss.Donor };
        var checkpoint = _exportedBossFight || _calling != null ? null : ExpeditionFight.Current(Expedition);
        bool memory = FadedMemory.Active(Expedition);
        if (memory && !FadedMemoryController.TryPlan(Expedition, Party, out plan, out _))
        {
            RecoveryFailed("The memory is waiting for its encounter resources. Your return is saved.");
            return;
        }
        // DD1's wandering bosses are DD2's too: whoever took this fight over comes with DD2's own battle.
        string visitor = kind == FightKind.Hall && !memory && !_exportedBossFight ? Crawl.Visitor : null;
        var visit = visitor != null && checkpoint == null ? S.Zones.VisitorPlan(quest.Dungeon, quest.Difficulty, visitor, rng) : null;
        plan = visit ?? plan;
        if (_calling?.Monsters(S.Content.Battles, quest.Difficulty, rng) is { } called)
        {
            plan.Enemies = Dd1FoeClasses.HaveBodies(called) ? Dd1FoeClasses.Group(called) : null;
            Plugin.Log.LogInfo($"[boss] [{string.Join(", ", called)}]{(plan.Enemies == null ? " could not be made" : "")}");
            if (plan.Enemies == null) { Say("This boss could not be made (see the log)."); return; }
        }
        // DD1's encounter tables pick the monsters. In DD1's regions DD2 look-alikes fight in their place; in DD2's most
        // fights are DD1's groups on bodies of DD2, the rest are the region's own natives. Bosses keep DD2's battles.
        if (visit == null && !memory && !_exportedBossFight && checkpoint == null && kind != FightKind.Boss)
        {
            string where = kind == FightKind.Room ? "room" : "hall";
            if (!Core.Dungeon.ZoneBase.OnDd2sStage(quest.Dungeon) && S.Bestiary != null)
            {
                var monsters = Crawl.FightMonsters(where);
                plan.Enemies = S.Bestiary.Translate(monsters, rng, Dd2Combat.EnemySize);
                Plugin.Log.LogInfo($"[combat] DD1 encounter [{string.Join(", ", monsters)}] -> {(plan.Enemies != null ? string.Join(", ", plan.Enemies) : "zone table")}");
            }
            else if (plan.NativePresentation && quest.MapName != Core.Dungeon.PlotMap.Opening)
            {
                var monsters = Crawl.GroupInDd2sRegion(where, Dd1FoeClasses.HaveBodies);
                plan.Enemies = monsters == null ? null : Dd1FoeClasses.Group(monsters);
                Plugin.Log.LogInfo($"[combat] {(monsters == null ? "the region's natives" : "DD1 encounter [" + string.Join(", ", monsters) + "]" + (plan.Enemies == null ? ", which could not be made: natives" : ""))}");
            }
        }
        // One of DD2's confessions: its own battle. DD1's group of that room only says what is found there (Crawl.ResolveBattle).
        else if (confession != null)
        {
            if (checkpoint == null) Crawl.FightMonsters(Crawl.CurrentRoom.Content == RoomContent.Boss ? "boss" : "room");
            Plugin.Log.LogInfo($"[confession] {confession.Id}: {plan.Battle}");
        }
        // A boss DD1's map names (the Shrieker) fights as itself in DD2's regions too, where it has a body; so do the Mountain's,
        // the one at the Hamlet's door, and those an altar of the past calls back.
        else if (kind == FightKind.Boss && _calling == null && plan.NativePresentation && !memory && !_exportedBossFight && checkpoint == null
            && (Crawl.CurrentRoom?.MashName != null || !CampaignRegions.IsRegion(quest.Dungeon) || Altar.Boss(quest) != null)
            && Crawl.FightMonsters("boss") is var named && Dd1FoeClasses.HaveBodies(named))
        {
            plan.Enemies = Dd1FoeClasses.Group(named);
            Plugin.Log.LogInfo($"[combat] DD1's own [{string.Join(", ", named)}]{(plan.Enemies == null ? ", which could not be made: " + plan.Battle : "")}");
        }
        if (checkpoint != null)
        {
            plan = checkpoint.Plan();
            heroesSurprised = checkpoint.HeroesSurprised;
            monstersSurprised = checkpoint.MonstersSurprised;
        }
        ConfessionFights.Ready(confession ?? Confessions.Find(_calling?.Boss.Key));
        Dd2Combat.WoundedAlready(_calling == null && kind is FightKind.Room or FightKind.Boss or FightKind.Hall ? Crawl.FoesLeft : null);
        CapturePartyState();
        var guids = Standing.Select(Party.Guid).ToList();
        var buffs = Crawl.FightBuffs().Select(b => (Party.Guid(b.Hero), b.Buff)).Where(b => b.Item1 != 0).ToList();
        if (Dd2Combat.Start(plan, guids, Expedition.Light, heroesSurprised, buffs, monstersSurprised,
                (battle, arena) =>
                {
                    // A test fight leaves no checkpoint: a restarted game comes back to the expedition, not to the fight.
                    if (_calling == null && checkpoint == null && !ExpeditionFight.Record(Expedition, plan, battle, arena, heroesSurprised, monstersSurprised))
                    {
                        Say("The fight is waiting for a complete party checkpoint.");
                        return false;
                    }
                    return S.PersistNow();
                }))
        {
            // DD1's own monster art over the DD2 stand-ins (only for a translated DD1 encounter).
            Dd1Audio.Play(kind == FightKind.CampAmbush ? "/general/combat/ambush" : "/general/combat/start",
                ("start_condition", heroesSurprised ? 2f : monstersSurprised ? 1f : 0f));
            Dd1MonsterView.Prepare(memory ? new[] { Expedition.FadedMemory.BossId } : !_exportedBossFight && !plan.NativePresentation && plan.Enemies != null && Dd2Combat.LastBattleId == "dd3_dd1_encounter" ? Expedition.FightMonsters : null, plan.Enemies);
            if (_exportedBossFight) ExportedBoss.Arm();
            // Heroes drawn with DD1's art: a memory's whole party, and DD1-only classes (the Shieldbreaker) always.
            var heroArt = Dd1HeroClasses.Dd1Art(Expedition.Party, Party.Guid);
            if (memory && FadedMemoryController.HeroArt(Expedition, Party) is { } memoryArt)
                foreach (var pair in memoryArt) heroArt[pair.Key] = pair.Value;
            if (heroArt.Count > 0 && !Dd1MonsterView.PrepareHeroes(heroArt)) Plugin.Log.LogWarning("[dd1art] DD1 hero sprites could not be prepared");
            Phase = Phase.Fighting;
            _trial = _calling;
            _lair = kind == FightKind.Boss && _calling == null;
            var boss = _calling?.Boss ?? (_lair ? Altar.Boss(quest) : null);
            bool old = boss is { Altar: true };
            if (old) Dd1FoeLooks.FromTheDark();
            if (DrawnFoes.AsItWas(boss)) DrawnFoes.AsTheyWere();
            if (!memory && !old && _calling == null) Ancestor.Fight(quest, _lair, visitor, _lair ? plan.Enemies?.Select(c => Dd1FoeClasses.Of(c)?.Monster).FirstOrDefault(m => m != null) : null);      // of an old boss he spoke when the altar was touched
            if (memory) S.Persist();      // every other fight went to the disk before it began, all of it
        }
        else if (memory) RecoveryFailed("The memory could not open. Retry the saved expedition when the game is ready.");
        else Say("The fight could not start (see the log).");
    }

    private void OnFightFinished(bool wiped)
    {
        if (Phase != Phase.Fighting) return;
        Expedition.Light = Dd2Api.Torch;
        var trial = _trial;
        _trial = null;
        if (wiped || Party.Alive.Count == 0)
        {
            Say("The party has fallen.");
            Expedition.Ended = true;
            FinishExpedition();
            return;
        }
        if (trial != null)
        {
            CapturePartyState();
            Crawl.EndTrial();
            Phase = Phase.Crawling;
            Say($"The test fight with the {QuestText.Boss(trial.Boss.Key)} is over. The expedition goes on as before.");
            S.Persist();
            return;
        }
        if (Dd2Combat.CarriedOff is { } left && !FadedMemory.Active(Expedition))
        {
            // DD1's white cell: the party is somewhere else, and whoever it fought is still where it was.
            Phase = Phase.Crawling;
            Announce("The party is torn away...");
            Handle(Crawl.CarryOff(left));
            S.Persist();
            return;
        }
        if (Dd2Combat.Retreated)
        {
            if (FadedMemory.Active(Expedition)) { ReturnFromMemory(false); return; }
            // DD1: the fight stays where it was; the party falls back the way it came.
            Handle(Crawl.FleeBattle());
            Dd1Audio.Play("/general/combat/retreat");
            Announce("The party retreats!");
            Phase = Phase.Crawling;
            Ancestor.On("battle_retreat");
            if (Expedition.Ended) FinishExpedition();       // from the Shrieker's perch there is only the way home
            else S.Persist();
            return;
        }
        if (FadedMemory.Active(Expedition)) { ReturnFromMemory(true); return; }
        string visitor = Crawl.Visitor;
        CapturePartyState();
        Handle(Crawl.ResolveBattle(ExpeditionParty.Strip(Expedition, S.Save.Estate, ExpeditionParty.Fallen(Expedition))));
        Dd1Audio.Play("/general/combat/victory");
        if (Crawl.LastSpoils is { } spoils)
            Plugin.Log.LogInfo($"[loot] {spoils.Kind} fight ({string.Join(" ", spoils.Dd1Monsters)}): " +
                               $"took {string.Join(", ", spoils.Taken)}; left {string.Join(", ", spoils.LeftBehind)}");
        Phase = Phase.Crawling;
        Ancestor.Win(Expedition.Quest, _lair, visitor);
        S.Persist();
    }

    /// <summary>Whom a trap has just caught, for the page's camera, which takes it from here.</summary>
    internal string Caught { get; set; }

    public void ClearObstacle(bool byHand = false)
    {
        string obstacle = Crawl.CurrentTile?.ContentId, image = Crawl.ImageSpeaks;
        bool shovel = !byHand && Expedition.Pack.Count(Supply.Shovel) > 0;
        var events = Crawl.ClearObstacle(byHand);
        if (image != null) Ancestor.Speak("ancestor_talk", image);
        else if (events.Any(e => e.Type == CrawlEventType.ObstacleCleared))
        {
            Dd1Audio.Play("/props/obstacles/" + obstacle + (shovel ? "" : "_by_hand"));
            if (byHand) Ancestor.On("obstacle_clear_no_item");
        }
        Handle(events);
    }
    /// <summary>The player's answer to a hungry party: a meal for everyone, or none.</summary>
    public void AnswerHunger(bool eat) => Handle(Crawl.AnswerHunger(eat));
    /// <summary>DD1: the selected hero tries to disarm the spotted trap. False: it went off.</summary>
    public bool DisarmTrap()
    {
        var events = Crawl.DisarmTrap(SelectedHeroId);
        bool sprung = events.Any(e => e.Type == CrawlEventType.TrapSprung);
        Handle(events);
        Caught = null;   // whoever tried is on the page already
        return !sprung;
    }

    /// <summary>The curio is heard first, then what it leaves on the hero.</summary>
    private const float QuirkAfter = .9f;

    /// <summary>What came of it, or null.</summary>
    public CurioReport Investigate(string heroId, string itemId)
    {
        if (Crawl?.CurioHere == FadedMemory.CurioId)
        {
            if (Phase != Phase.Crawling || !Crawl.CanNavigate || Party?.Alive.Contains(heroId) != true) return null;
            if (itemId != null) { Say("No offering is required. Confront the past by hand."); return null; }
            if (!FadedMemoryController.Ready(Expedition, Party)) { Say("This memory cannot yet take form."); return null; }
            if (!FadedMemory.Enter(Expedition, heroId, null)) return null;
            if (!S.PersistNow()) { Expedition.FadedMemory.Stage = "ready"; return null; }
            StopWalking();
            Say("What was buried has endured.");
            StartFight(FightKind.Room, false);
            return null;
        }
        if (Crawl?.CurioHere == Altar.CurioId) { TouchAltar(heroId, itemId); return null; }
        return Found(heroId, Crawl.InteractCurio(heroId, itemId, out var overflow), overflow);
    }

    /// <summary>The party hears and sees what came of a curio.</summary>
    private CurioReport Found(string heroId, CurioReport report, List<LootDrop> overflow)
    {
        if (report != null) Dd1Audio.Play("/props/curios/" + S.Content.Curios.SoundOf(report.CurioId), ("item_index", report.ItemNumber), ("result_category", report.Category(S.Catalog.IsPositive)));
        if (report?.ItemUsed is { } used && S.Content.Curios.SignOf(report.CurioId, used) is { } sign) CurioLessons.Learn(S.Save.Estate, report.CurioId, used, sign);
        if (report?.Summoned != null && Crawl.FightWaiting)
        {
            // The Shambler's Altar: no scroll, he is there.
            StopWalking();
            Dd2Api.Torch = Expedition.Light;
            Announce(report.Text ?? "Something answers from the dark!");
            S.Persist();
            Fight();
            return report;
        }
        if (report != null)
        {
            Dd2Api.Torch = Expedition.Light;
            Say($"{S.Save.Estate.Hero(heroId)?.Name}: {RoadScrolls.CurioTold(report)}" +
                (report.Loot.Count > 0 ? " Found " + string.Join(", ", report.Loot) + "." : "")
                + (report.Kept.Count > 0 ? " Keeps " + string.Join(", ", report.Kept) + "." : ""));
            if (report.Scouted) Dd1Audio.Play("/general/map/scout_start");
            if (report.QuirkGained != null) Dd1Audio.PlayAfter(QuirkAfter, S.Catalog.IsPositive(report.QuirkGained) ? "/general/char/quirk_pos" : "/general/char/quirk_neg");
            // Said when its scroll is closed. DD1: a thief makes no secret of it, an afflicted friend has the next word, else one time in four
            // who opened it.
            if (report.Kept.Count > 0) Talk.Say(heroId, "keep_loot_string", patience: 60f);
            if (!FriendsComment(heroId, "comment_curio_interaction", patience: 60f) && Talk.Chance(HeroTalk.Remark))
                Talk.Say(heroId, HeroTalk.OfTheCurio(report.Category(S.Catalog.IsPositive)), patience: 60f);
            foreach (var drop in overflow) Say($"No room for {drop}: make room in the pack to take it.");
            if (Expedition.QuestComplete) Say("The quest is complete! You may return to the Hamlet.");
            if (overflow.Count > 0) Ancestor.On("inventory_full");
            else if (report.Loot.Count > 0) Ancestor.On("loot");
        }
        S.Persist();
        return report;
    }

    /// <summary>How long the old boss lets the party wait in the dark.</summary>
    private const float AltarHolds = 2.8f;

    /// <summary>A hand on the altar of the past: the light goes out, the Ancestor speaks, and the old boss is there.</summary>
    private void TouchAltar(string heroId, string itemId)
    {
        if (Phase != Phase.Crawling) return;
        if (itemId != null) { Say("The altar asks for no offering."); return; }
        var events = Crawl.WakeAltar(heroId);
        if (events.All(e => e.Type != CrawlEventType.Battle)) return;
        StopWalking();
        Dd1Audio.Play("/props/curios/eldritch_altar");
        Dd1Audio.Play("/general/map/torch_out");
        Ancestor.Fight(Expedition.Quest, lair: true);
        _fightNotBefore = Time.unscaledTime + AltarHolds;
        Handle(events);
    }

    private void ReturnFromMemory(bool victory)
    {
        if (!FadedMemory.Finish(Expedition, S.Content.Items, victory))
        {
            RecoveryFailed("The memory's return checkpoint needs repair. The expedition remains saved.");
            return;
        }
        Phase = Phase.Crawling;
        Dd1Audio.Play(victory ? "/general/combat/victory" : "/general/combat/retreat");
        Say(Expedition.PendingCurio.Text);
        S.Persist();
        Plugin.Log.LogInfo($"[memory] returned: {Expedition.FadedMemory.Stage}; rewards {string.Join(",", Expedition.PendingCurio.Loot)}; quest complete {Expedition.QuestComplete}");
    }

    public void DebugMemory()
    {
        if (System.IO.Path.GetFileName(S?.SavePath) != "estate_2.json" || Phase != Phase.Crawling
            || Crawl?.CanNavigate != true || !Expedition.InRoom || Crawl.IsBlocked || FadedMemory.Active(Expedition)) return;
        Expedition.FadedMemory = null;
        FadedMemory.Place(Expedition, "crypts", "necromancer_A", 1, test: true);
        S.Persist();
        Say("Faded Memory placed here. Click the mirror, then Confront the past.");
    }

    public void DismissCurio(CurioReport report)
    {
        if (Crawl?.DismissCurio(report) == true) S.Persist();
    }

    /// <summary>Uses a supply on a hero. What it did, or null if it did nothing and is still in the pack.</summary>
    public string UseSupply(string hero, string item)
    {
        string done = Crawl.UseSupply(hero, item);
        if (done == null) return null;
        Dd1Audio.Play(item == Supply.Food ? "/general/party/eat" : "/general/items/" + item);
        S.Persist();
        return done;
    }

    public void MakeCamp()
    {
        if (!Crawl.CanCamp) return;
        Dd1Audio.Play("/general/map/camp_start");
        Dd1Audio.Expect(Expedition.CampSkills.Values.SelectMany(known => known).Select(skill => "/camp/skill/" + skill));
        Ancestor.On("camp");
        Handle(Crawl.MakeCamp());
    }
    public bool EatMeal(Meal meal)
    {
        if (!Crawl.EatMeal(meal)) return false;
        if (meal != Meal.None) Dd1Audio.Play("/general/party/eat");
        S.Persist();
        return true;
    }
    public bool UseCampSkill(string hero, string skill, string target)
    {
        if (TurningIn || !Crawl.UseCampSkill(hero, skill, target)) return false;
        if (!Crawl.CampSkillRefused) Talk.Say(hero, "bark_" + skill);
        Dd1Audio.Play("/camp/skill/" + skill);
        S.Persist();
        return true;
    }
    public void DismissSpoils(BattleSpoils report)
    {
        if (Crawl?.DismissSpoils(report) == true) S.Persist();
    }
    public void BreakCamp()
    {
        if (!Crawl.CanContinueCamp) return;
        Dd1Audio.Play("/general/map/camp_end");
        var events = Crawl.BreakCamp();
        if (PaintedCamps.Attacked(Expedition))
        {
            ExpeditionViewStage.Instance?.Rouse();
            var stage = HeroStage.Instance;
            if (stage is not null && Plugin.HeroModels.Value) PlaceParty(stage, camping: false);
        }
        Handle(events);
    }

    /// <summary>Leave the dungeon: after the quest is done, or as a retreat before it is.</summary>
    public void Leave()
    {
        if (Crawl?.TryLeave() != true) { Say("The expedition cannot be left yet."); return; }
        if (Expedition.Retreated) Say("The party retreats.");
        Dd1Audio.Play("/general/map/exit_dungeon");
        FinishExpedition();
    }

    /// <summary>Events that should stop an auto-walk (DD1 stops for anything you need to look at).</summary>
    private int _interrupts;

    /// <summary>How long a fight waits for its enemies to be read, for the party to stand, and for the stars.</summary>
    private const float FightPatience = 8f, RunOutPatience = 3f, StarPatience = 5f;
    private float _fightPatience = FightPatience;
    private (FightKind Kind, bool Heroes, bool Monsters, float Since, BossTrial Trial)? _comingFight;

    private void Handle(List<CrawlEvent> events)
    {
        Dd2Api.Torch = Expedition.Light;
        FightKind? fight = null;
        bool surprised = false, monstersSurprised = false;
        foreach (var e in events)
        {
            switch (e.Type)
            {
                case CrawlEventType.Battle:
                    // DD1 starts the fight the moment the party walks into it.
                    var room = e.RoomId >= 0 ? Expedition.Map.Room(e.RoomId) : null;
                    var asked = Crawl.ConfessionIn(room);
                    fight = asked != null || room?.Content == Core.Dungeon.RoomContent.Boss ? FightKind.Boss : e.RoomId >= 0 ? FightKind.Room : FightKind.Hall;
                    surprised = e.HeroesSurprised;
                    monstersSurprised = e.MonstersSurprised;
                    Announce(e.HeroesSurprised ? "Ambush! The heroes are surprised!" : e.MonstersSurprised ? "The enemy is caught unawares!"
                        : room?.CurioId == Altar.CurioId ? "The past answers!" : asked != null ? $"The mountain asks for a confession: {asked.Title}." : "Enemies ahead!");
                    break;
                case CrawlEventType.Ambush:
                    fight = e.ContentId == "camp" ? FightKind.CampAmbush : FightKind.Hall;
                    surprised = e.HeroesSurprised;
                    monstersSurprised = e.MonstersSurprised;
                    Announce(e.ContentId == "camp" ? "The camp is ambushed in the night!" : "Something stirs in the dark...");
                    if (e.ContentId == "camp") Talk.Someone("night_ambush_bark_" + new Rng(Expedition.Seed + Expedition.CampsMade).Next(4), patience: 8f);
                    break;
                case CrawlEventType.TrapSprung:
                    Dd1Audio.Play("/props/traps/" + (e.ContentId ?? "spikes"));
                    Announce($"{S.Save.Estate.Hero(e.HeroId)?.Name ?? "The party"} springs the trap!");
                    Caught = e.HeroId;
                    FriendsComment(e.HeroId, "comment_trap_triggered", patience: 6f);
                    Ancestor.On("trap");
                    break;
                case CrawlEventType.TrapDisarmed:
                    Dd1Audio.Play("/props/traps/" + (e.ContentId ?? "spikes") + "_disarm");
                    Announce($"{S.Save.Estate.Hero(e.HeroId)?.Name ?? "The party"} disarms the trap.");
                    break;
                // These open a scroll of their own, which says it all.
                case CrawlEventType.Trap: Interrupt("A trap lies ahead."); break;
                case CrawlEventType.Obstacle:
                    if (Crawl.ImageSpeaks != null) { Interrupt("Somebody stands in the way."); break; }
                    Interrupt("The way is blocked.");
                    Ancestor.On("obstacle", Core.Dungeon.ZoneBase.Of(Expedition.Quest.Dungeon));
                    break;
                case CrawlEventType.Hunger: Interrupt("The party is hungry."); break;
                case CrawlEventType.ObstacleCleared: if (S.Content.Obstacles?.Get(e.ContentId)?.AncestorTalk != true) Say("The way is clear."); break;
                case CrawlEventType.Curio: _interrupts++; Say($"There is something here: {e.ContentId}."); break;
                case CrawlEventType.Compelled: Interrupt($"{S.Save.Estate.Hero(e.HeroId)?.Name ?? "Somebody"} cannot resist it."); break;
                case CrawlEventType.Ate:
                    Dd1Audio.Play("/general/party/eat");
                    Say("The party eats.");
                    break;
                case CrawlEventType.Starving:
                    Say("The party goes without food.");
                    Ancestor.On("hunger_starve");
                    break;
                case CrawlEventType.Scouted:
                    Dd1Audio.Play("/general/map/scout_start");
                    Announce("Scouting reveals the way ahead.");
                    break;
                // The quest's corner opens its own page for it, once the party has come to rest.
                case CrawlEventType.QuestComplete: Interrupt("The quest is complete."); break;
                case CrawlEventType.Stress: break;
            }
        }
        if (FinishExplorationDefeat()) return;
        S.Persist();
        if (fight is { } kind) StartWhenReady(kind, surprised, monstersSurprised);
    }

    public bool FightComing => _comingFight.HasValue;

    internal bool PartyStands
    {
        get
        {
            if (_pace == 0f)
            {
                var instance = ExpeditionViewStage.Instance;
                if (instance is null) return true;
                return !instance.Moves(Expedition);
            }
            return false;
        }
    }

    private void StartWhenReady(FightKind kind, bool heroesSurprised, bool monstersSurprised, BossTrial trial = null)
    {
        if (!Arriving && CombatAssetPrewarm.Ready && PartyStands && !StarsComing && !BeyondOpens && Time.unscaledTime >= _fightNotBefore && !Explained(kind))
        {
            Begin(kind, heroesSurprised, monstersSurprised, trial);
            return;
        }
        _comingFight = (kind, heroesSurprised, monstersSurprised, Time.unscaledTime, trial);
        if (!CombatAssetPrewarm.Ready) CombatAssetPrewarm.Hurry();
    }

    /// <summary>The dark is still spreading round the party (<see cref="ExpeditionViewStage.StarsComing"/>).</summary>
    private bool StarsComing => ExpeditionViewStage.Instance?.StarsComing(this) == true;

    /// <summary>The altar is still opening into the old boss's own room (<see cref="ExpeditionViewStage.BeyondOpens"/>).</summary>
    private bool BeyondOpens => ExpeditionViewStage.Instance?.BeyondOpens(this) == true;
    private const float BeyondPatience = 10f;

    /// <summary>The first fight of a campaign waits until its help card has been read.</summary>
    private static bool Explained(FightKind kind) => Ui.HelpPage.Holds("combat");

    private void StartComingFight()
    {
        if (_comingFight is not { } coming) return;
        float waited = Time.unscaledTime - coming.Since;
        if (Time.unscaledTime < _fightNotBefore || !PartyStands && waited < RunOutPatience || StarsComing && waited < StarPatience || BeyondOpens && waited < BeyondPatience
            || !CombatAssetPrewarm.Ready && waited < _fightPatience || Explained(coming.Kind))
        {
            Gui.HoldAnnouncement();
            return;
        }
        _comingFight = null;
        _fightPatience = CombatAssetPrewarm.Ready ? FightPatience : 1f;
        Plugin.Log.LogInfo($"[combat timing] the fight waited {waited * 1000f:0} ms for the party to stand and its enemies to be read{(CombatAssetPrewarm.Ready ? "" : ", which they are not yet")}");
        Begin(coming.Kind, coming.Heroes, coming.Monsters, coming.Trial);
    }

    private void Begin(FightKind kind, bool heroesSurprised, bool monstersSurprised, BossTrial trial)
    {
        _calling = trial;
        using var _ = FrameTally.Time("a fight started");
        try { StartFight(kind, heroesSurprised, monstersSurprised); }
        finally { _calling = null; }
    }

    private void Announce(string text)
    {
        Interrupt(text);
        Ui.Gui.Announce(text);
    }

    /// <summary>Stops the party for something that shows itself, with no banner over it.</summary>
    private void Interrupt(string text)
    {
        _interrupts++;
        _interruptsThisStep = true;
        Say(text);
    }

    // ---------------- Homecoming ----------------

    private void FinishExpedition()
    {
        CapturePartyState();
        CompleteHomecoming(ExpeditionParty.Outcomes(Expedition, S.Save.Estate));
    }

    private bool FinishExplorationDefeat()
    {
        if (Crawl?.CheckPartyDefeat() != true) return false;
        StopWalking();
        Say("The party has fallen.");
        FinishExpedition();
        return true;
    }

    private void CompleteHomecoming(List<HeroOutcome> outcomes)
    {
        var exp = Expedition;
        ExpeditionViewStage.Instance?.KeepFarewell(exp);
        var rng = new Rng(exp.Seed * 31 + exp.StepsTaken);
        foreach (var hero in outcomes.Where(o => !o.Died)) hero.DiseaseResistance = Party?.Resistance(hero.HeroId, "disease") ?? 0f;
        LastReport = Homecoming.Report(S.Save.Estate, S.Campaign, exp, outcomes, S.Content.Items, rarity => S.Catalog.RandomTrinket(rarity, rng), EquipmentBuffs,
            S.Catalog);
        HomecomingLog = LastReport.Log;
        S.Hamlet.SendForTheExperienced(LastReport.Heroes.Where(h => h.Died).Select(h => h.ResolveBefore));
        S.Save.Expedition = null;
        ResolveMoments.Clear();
        S.Persist();
        Crawl = null;
        Party = null;
        HeroStage.Instance?.Clear();
        Phase = Phase.Homecoming;
        // DD1 ends with a film, which speaks for itself; the results wait behind it.
        if (LastReport.Result == "complete" && FilmOf(exp.Quest) is { } film) Ui.CinematicPlayer.Play(film);
        else Ancestor.Judge(exp.Quest, LastReport.Result == "complete");
        if (Dd2Run.Hosting) Dd2Run.End();
    }

    /// <summary>The film DD1 shows when this quest is won, or null.</summary>
    internal static string FilmOf(Core.Campaign.QuestOffer quest) => quest?.IsPlot == true ? Session.Current?.Campaign?.Goals?.Plot.FirstOrDefault(p => p.Id == quest.PlotId)?.Film : null;

    public void BackToHamlet() => Phase = Phase.Hamlet;
}
