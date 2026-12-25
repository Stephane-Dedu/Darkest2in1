using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>Real preparation and save/reload boundaries, before any native scene is opened.</summary>
public class DepartureLifecycleTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly ItemCatalog Items = ItemCatalog.Load(Install);
    private static readonly Provisioner Provisions = Provisioner.Load(Install, Items);

    internal static Hamlet NewHamlet()
    {
        var buildings = Buildings.Load(Install);
        var estate = Hamlet.NewEstate(31, Dd1, buildings, new FakeCatalog());
        estate.QuestsCompleted = 5;
        estate.Add(Currency.Gold, 50000);
        foreach (string id in new[] { "doctor", "vestal", "resting" })
            estate.Roster.Add(new HeroRecord { Id = id, Name = id, ClassId = id == "doctor" ? "plague_doctor" : "vestal", Stress = 6 });
        estate.Roster[0].PendingBuffs.Add("one_raid_test_buff");
        return new Hamlet(estate, Dd1, buildings, new FakeCatalog());
    }

    internal static QuestOffer Quest(string region = "dd2_city") => new()
    {
        Id = "offline-e2e-" + region, Dungeon = region, Type = "explore", Length = 2,
        Difficulty = 1, MapSeed = 2026, CanRetreat = true,
        Rewards = { new Reward { Type = Currency.Gold, Amount = 500 } }
    };

    private static string EstateJson(Estate estate) => new SaveFile { Estate = estate }.ToJson();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelBeforeEntryRestoresTheWholeTownAfterDiskReload(bool opening)
    {
        var hamlet = NewHamlet();
        var party = hamlet.Estate.Roster.Take(4).ToList();
        var quest = Quest();
        var pack = new Inventory(); pack.Add(Supply.Food, 12); pack.Add(Supply.Torch, 4);
        if (opening)
        {
            var raid = hamlet.OpeningRaid()!.Value;
            quest = raid.Quest; party = raid.Party; pack = raid.Pack;
        }
        Assert.True(hamlet.StartActivity("resting", "abbey.prayer"));
        var save = new SaveFile { Estate = hamlet.Estate };
        string before = EstateJson(save.Estate);
        using var files = new SyntheticSave();
        save.Save(files.Path);
        Assert.Null(Embark.PrepareDeparture(save, hamlet, quest, party, pack, Provisions, Items,
            () => { save.Save(files.Path); return true; }, opening));
        Assert.NotNull(save.Expedition);
        save = SaveFile.Load(files.Path);
        Assert.Equal(ExpeditionLoadRoute.Refund, ExpeditionRecovery.Inspect(save));
        Assert.True(ExpeditionRecovery.CancelDeparture(save));
        Assert.Equal(before, EstateJson(save.Estate));
        Assert.Null(save.Expedition);
        Assert.False(ExpeditionRecovery.CancelDeparture(save));
        save.Save(files.Path);
        Assert.Equal(before, SaveFile.Load(files.Path).ToJson());
    }

    [Fact]
    public void FailedSaveCancelsDepartureBeforeTheHostCanStartIt()
    {
        var hamlet = NewHamlet();
        using var files = new SyntheticSave();
        new SaveFile { Estate = hamlet.Estate }.Save(files.Path);
        var slot = new CampaignSaveSlot(); slot.Select(files.Path);
        hamlet = new Hamlet(slot.Save.Estate, Dd1, hamlet.Buildings, new FakeCatalog());
        string before = slot.Save.ToJson();
        Directory.CreateDirectory(files.Path + ".bak"); // deterministic File.Replace failure, no real save touched
        var pack = new Inventory(); pack.Add(Supply.Food, 12);

        string error = Embark.PrepareDeparture(slot.Save, hamlet, Quest(), hamlet.Estate.Roster.Take(4).ToList(),
            pack, Provisions, Items, () => slot.Persist());

        Assert.NotNull(error);
        Assert.Null(slot.Save.Expedition);
        Assert.Equal(before, slot.Save.ToJson());
        Assert.Equal(before, File.ReadAllText(files.Path));
        Assert.NotNull(slot.SaveFailure);
        Directory.Delete(files.Path + ".bak");
        Assert.True(slot.Persist());
        Assert.Null(slot.SaveFailure);
        Assert.Equal(before, SaveFile.Load(files.Path).ToJson());
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("null-party")]
    [InlineData("null-hero")]
    [InlineData("unowned")]
    [InlineData("empty-id")]
    public void InvalidPartyIsRejectedBeforeItCanProduceAnUnresumableSave(string invalid)
    {
        var hamlet = NewHamlet();
        var party = hamlet.Estate.Roster.Take(4).ToList();
        if (invalid == "duplicate") party[1] = party[0];
        else if (invalid == "null-party") party = null;
        else if (invalid == "null-hero") party[1] = null!;
        else if (invalid == "unowned") party[1] = new HeroRecord { Id = "missing-from-estate", Name = "Missing", ClassId = "vestal" };
        else party[1].Id = "";
        string before = EstateJson(hamlet.Estate);
        int writes = 0;
        var save = new SaveFile { Estate = hamlet.Estate };

        Assert.NotNull(Embark.PrepareDeparture(save, hamlet, Quest(), party!, new Inventory(), Provisions, Items,
            () => { writes++; return true; }));

        Assert.Equal(0, writes);
        Assert.Null(save.Expedition);
        Assert.Equal(before, EstateJson(save.Estate));
    }

    [Fact]
    public void OldUnstartedSaveWithoutTownSnapshotStillRefundsOnlyOnce()
    {
        var save = new SaveFile { Expedition = new ExpeditionState { ProvisionCost = 120 } };
        save.Estate.Add(Currency.Gold, 400);
        Assert.True(ExpeditionRecovery.CancelDeparture(save));
        Assert.Equal(520, save.Estate.Get(Currency.Gold));
        Assert.False(ExpeditionRecovery.CancelDeparture(save));
        Assert.Equal(520, save.Estate.Get(Currency.Gold));
    }

    [Fact]
    public void AnExceptionAtTheSaveBoundaryRestoresTownBeforeReturningToTheCaller()
    {
        var hamlet = NewHamlet();
        var save = new SaveFile { Estate = hamlet.Estate };
        string before = save.ToJson();
        var failure = new IOException("synthetic save callback failure");
        var pack = new Inventory(); pack.Add(Supply.Torch, 2);

        Assert.Same(failure, Assert.Throws<IOException>(() => Embark.PrepareDeparture(save, hamlet, Quest(),
            hamlet.Estate.Roster.Take(4).ToList(), pack, Provisions, Items, () => throw failure)));

        Assert.Null(save.Expedition);
        Assert.Equal(before, save.ToJson());
    }
}

internal sealed class SyntheticSave : IDisposable
{
    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dd3-offline-e2e-" + Guid.NewGuid().ToString("N"));
    public string Path => System.IO.Path.Combine(_root, "synthetic.json");
    public SyntheticSave() => Directory.CreateDirectory(_root);
    public void Dispose()
    {
        string resolved = System.IO.Path.GetFullPath(_root);
        string temp = System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()).TrimEnd(System.IO.Path.DirectorySeparatorChar);
        if (System.IO.Path.GetDirectoryName(resolved) != temp || !System.IO.Path.GetFileName(resolved).StartsWith("dd3-offline-e2e-"))
            throw new InvalidOperationException("Refusing to remove a non-test directory.");
        Directory.Delete(resolved, recursive: true);
    }
}
