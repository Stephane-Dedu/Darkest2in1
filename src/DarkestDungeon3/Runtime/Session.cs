using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// Everything loaded from the user's DD1 install plus the current save. DD1 content loads on a worker thread at
/// startup (it's all plain files); anything touching DD2 or Unity happens on the main thread.
/// </summary>
internal sealed class Session
{
    private static Session _current;
    private static string _loadError, _loadStage;
    private static int _loadStep;
    public static Session Current => Volatile.Read(ref _current);
    public static string LoadError => Volatile.Read(ref _loadError);
    public static string LoadStage => Volatile.Read(ref _loadStage) ?? "Finding Darkest Dungeon 1";
    public static float LoadProgress => Volatile.Read(ref _loadStep) / 10f;
    public static bool IsLoading => _loading != null && !_loading.IsCompleted;

    private static Task _loading;

    public Dd1Install Dd1;
    public Dd1Campaign Campaign;
    public Buildings Buildings;
    public CrawlContent Content;
    public CrawlRules Rules;
    public ResolveStress ResolveRules;
    public Dd1Lore Lore;
    /// <summary>What the heroes say.</summary>
    public HeroLines Lines;
    /// <summary>When the Ancestor speaks.</summary>
    public Narration Narration;
    public Provisioner Provisioner;
    public ZoneEncounters Zones;
    public Dd1Bestiary Bestiary;
    /// <summary>The bodies DD1's monsters have in DD2's regions, and the brains they choose with.</summary>
    public Dd1FoeBodies FoeBodies;
    public IReadOnlyDictionary<string, Dd1Brain> Brains;
    public Dd1Trinkets MemoryTrinkets;
    public Core.Dd2Data.Dd2Tables Dd2Data;
    public Core.Dd2Data.HeroPathCatalog HeroPaths;
    public TownLayout TownLayout;
    public TownArtPack TownArt;

    private readonly CampaignSaveSlot _slot = new();
    public SaveFile Save { get => _slot.Save; set => _slot.Save = value; }
    public string SavePath => _slot.Path;
    public bool SaveFailed => _slot.SaveFailure != null || Disk.Failure != null;
    private static readonly SaveWriter Disk = new();
    private static System.Exception _told;

    /// <summary>Start loading DD1 content in the background. Safe to call more than once.</summary>
    public static void BeginLoad(string configuredDd1Path, string pluginDir, string streamingAssetsPath, string hamletArtPath = null)
    {
        if (IsLoading || Current != null) return;
        Volatile.Write(ref _loadError, null);
        Volatile.Write(ref _loadStep, 0);
        Volatile.Write(ref _loadStage, "Finding Darkest Dungeon 1");
        _loading = Task.Run(delegate 
        {
            try
            {
                var dd1Install = Dd1Install.Find(configuredDd1Path);
                if (dd1Install == null)
                    Volatile.Write(ref _loadError, "Darkest Dungeon 1 was not found. Set its folder in BepInEx/config/piral.darkestdungeon3.cfg, then retry.");
                else
                {
                    Dd1Audio.Prepare(dd1Install);
                    var session = new Session { Dd1 = dd1Install };
                    Stage(0, "Reading campaign and quests");
                    session.Campaign = Dd1Campaign.Load(dd1Install);
                    Stage(1, "Reading Hamlet buildings");
                    session.Buildings = Buildings.Load(dd1Install);
                    Stage(2, "Reading expeditions and provisions");
                    session.Content = CrawlContent.Load(dd1Install);
                    Stage(3, "Reading trinkets");
                    session.MemoryTrinkets = Dd1Trinkets.LoadBase(dd1Install);
                    Stage(4, "Reading dungeon rules");
                    session.Rules = CrawlRules.FromDd1(session.Campaign.Rules);
                    session.ResolveRules = ResolveStress.Load(dd1Install, session.Campaign.Rules);
                    Stage(5, "Reading names and campaign lore");
                    session.Lore = Dd1Lore.Load(dd1Install);
                    session.Lines = HeroLines.Load(dd1Install, Path.Combine(streamingAssetsPath, "Localization", "Sources"));
                    session.Narration = Narration.Load(dd1Install);
                    Dd1Text.Prepare(dd1Install);
                    Stage(6, "Preparing the provisioner");
                    session.Provisioner = Provisioner.Load(dd1Install, session.Content.Items);
                    Stage(7, "Reading encounter mappings");
                    session.Zones = ZoneEncounters.Load(Path.Combine(pluginDir, "data", "zones.json"));
                    session.Bestiary = Dd1Bestiary.Load(Path.Combine(pluginDir, "data", "monsters.json"));
                    session.FoeBodies = Dd1FoeBodies.Load(Path.Combine(pluginDir, "data", "foes.json"));
                    session.Brains = Dd1Brain.Load(dd1Install);
                    Stage(8, "Reading DD2 heroes and equipment");
                    session.Dd2Data = Dd2Tables.Load(Path.Combine(streamingAssetsPath, "Excel"));
                    QuirkCompatibility.AllowCampaignEffects(session.Dd2Data,
                        session.Buildings.Activities.SelectMany(a => a.ForbiddenQuirks));
                    session.HeroPaths = HeroPathCatalog.Load(Path.Combine(streamingAssetsPath, "Excel"));
                    Stage(9, "Reading the town layout");
                    session.TownLayout = TownLayout.Load(dd1Install);
                    try { session.TownArt = TownArtPack.Load(hamletArtPath); }
                    catch (Exception ex)
                    {
                        Plugin.Log.LogWarning("[hamlet art] Private pack rejected; using DD1 town: " + ex.Message);
                    }
                    Volatile.Write(ref _current, session);
                    Stage(10, "Campaign data ready");
                    Plugin.Log.LogInfo($"[session] DD1 content loaded from {dd1Install.Root}: {session.Campaign.MapGen.All.Count} map configs, "
                        + $"{session.Buildings.Activities.Count} activities, {session.Content.Camping.Skills.Count} camp skills, {session.Lore.HeroNames.Count} names");
                }
            }
            catch (Exception ex2)
            {
                Volatile.Write(ref _loadError, "Loading campaign content failed: " + ex2.Message);
                Plugin.Log.LogError(ex2);
            }
        });
    }

    private static void Stage(int step, string label)
    {
        Volatile.Write(ref _loadStage, label);
        Volatile.Write(ref _loadStep, step);
    }

    // ---------------- saves ----------------

    public static string SaveDir => Path.Combine(Application.persistentDataPath, "DarkestDungeon3");

    public static string SlotPath(int slot) => EstateSlots.PathFor(SaveDir, slot);

    public static void DeleteEstate(int slot)
    {
        if (Driver.Instance?.Phase != Phase.Off) throw new InvalidOperationException("Return to the main menu before deleting an estate.");
        Settle();
        EstateSlots.Delete(SaveDir, slot);
        if (string.Equals(Current?.SavePath, SlotPath(slot), StringComparison.OrdinalIgnoreCase)) Current._slot.Clear();
    }

    public bool HasSave(int slot) => File.Exists(SlotPath(slot));

    public Dd2Catalog Catalog => _catalog ??= new Dd2Catalog(Lore);
    private Dd2Catalog _catalog;

    public Hamlet Hamlet => Save?.Estate == null ? null : new Hamlet(Save.Estate, Campaign, Buildings, Catalog, Content.Camping);

    public void LoadOrCreate(int slot, string newEstateName = null)
    {
        Disk.Forget();
        _slot.Select(SlotPath(slot));
        if (newEstateName != null && Save != null)
            throw new IOException("This estate slot is already occupied. Return to the menu and create another estate.");
        if (Save == null)
        {
            Save = new SaveFile { Estate = Hamlet.NewEstate(Environment.TickCount, Campaign, Buildings, Catalog, Content.Camping) };
            if (!string.IsNullOrWhiteSpace(newEstateName)) Save.Estate.Name = newEstateName.Trim();
            Plugin.Log.LogInfo($"[session] new estate in slot {slot}");
            if (!PersistNow()) throw new IOException("The new estate could not be saved.");
            // DD1 opens a new campaign with its cinematics: "House of Ruin", then "The Old Road".
            Ui.CinematicPlayer.Play(Core.Dd1.Dd1Cinematic.Opening);
        }
        else
        {
            if (Save.RecoveredFromBackup) Plugin.Log.LogWarning($"[session] slot {slot} recovered from its previous-save backup");
            Plugin.Log.LogInfo($"[session] loaded slot {slot}: week {Save.Estate.Week}, {Save.Estate.Roster.Count} heroes");
        }
        Migrate(Save.Estate);
        Save.ToJson();      // the first time takes ten times as long: here nobody waits for a click
    }

    /// <summary>One-time fixes for estates saved by older builds of the mod.</summary>
    private void Migrate(Estate estate)
    {
        // Campaign/layout migration is owned by Core. Loading must not complete or pay the tutorial.
        var repairs = Hamlet.RepairEstate();
        if (Talismans.Return(estate, Save.Expedition?.Pack) is > 0 and var talismans) repairs.Add($"{talismans} Talismans of the Flame from the Darkest Dungeon's first quest");
        foreach (var line in repairs) Plugin.Log.LogInfo("[session] repaired: " + line);
        if (repairs.Count > 0) Persist();
    }

    /// <summary>The campaign as it stands goes to the disk, and the game goes on meanwhile.</summary>
    public bool Persist() => Keep(Disk.Write);

    /// <summary>The same, and it has arrived when this returns: before anything that must not happen without it.</summary>
    public bool PersistNow() => Keep(Disk.WriteNow);

    /// <summary>Whatever is still on its way to the disk arrives.</summary>
    public static void Settle() => Disk.Settle();

    private bool Keep(Action<string, string> put)
    {
        using var _ = FrameTally.Time("the campaign saved");
        if (Disk.Failure is { } late && late != _told) Plugin.Log.LogError("Saving failed: " + (_told = late));
        bool saved = _slot.Persist(() =>
        {
            var driver = Driver.Instance;
            if (Save?.Expedition != null && driver?.Crawl?.State == Save.Expedition
                && driver.Party != null && driver.Phase is Phase.Crawling or Phase.Fighting)
                driver.CapturePartyState();
        }, put);
        if (!saved && _slot.SaveFailure != null) Plugin.Log.LogError("Saving failed: " + _slot.SaveFailure);
        return saved;
    }
}
