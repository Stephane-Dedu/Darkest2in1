using DarkestDungeon3.Dd2;
using Xunit;

namespace DarkestDungeon3.Ui.Tests;

public class AssetPrewarmLeaseTests
{
    [Fact]
    public void DuplicateWarmupDoesNotAddAnUnmatchedCountedHold()
    {
        var leases = new AssetPrewarmLeases();
        int count = 0;
        Assert.True(leases.Acquire("model", () => count++, () => count--));
        Assert.False(leases.Acquire("model", () => count++, () => count--));
        Assert.Equal(1, count);
        leases.Clear(null);
        leases.Clear(null);
        Assert.Equal(0, count);
        Assert.Equal(0, leases.Count);
    }

    [Fact]
    public void EndingWarmupLeavesTheNativeScenariosIndependentHoldIntact()
    {
        var leases = new AssetPrewarmLeases();
        int count = 1; // Native combat already owns the still-loading model.
        leases.Acquire("pending-model", () => count++, () => count--);
        Assert.Equal(2, count);
        leases.Clear(null);
        Assert.Equal(1, count); // Its operation must never be released directly by the warmup.
        count--; // Native scenario's ordinary unload.
        Assert.Equal(0, count);
    }

    [Fact]
    public void FailedAcquisitionDoesNotCreateAPhantomRelease()
    {
        var leases = new AssetPrewarmLeases();
        bool released = false;
        Assert.Throws<InvalidOperationException>(() => leases.Acquire("broken",
            () => throw new InvalidOperationException(), () => released = true));
        leases.Clear(null);
        Assert.False(released);
        Assert.Equal(0, leases.Count);
    }

    [Fact]
    public void ApplicationExitAbandonsHoldsWithoutCallingTheTornDownManager()
    {
        var leases = new AssetPrewarmLeases();
        int released = 0;
        leases.Acquire("model", () => { }, () => released++);
        leases.Acquire("clip", () => { }, () => throw new NullReferenceException());
        Assert.Equal(2, leases.Abandon());
        Assert.Equal(0, released);
        Assert.Equal(0, leases.Count);
        leases.Clear(_ => throw new InvalidOperationException("nothing left to release"));
        Assert.Equal(0, leases.Abandon());
    }

    [Fact]
    public void ShutdownFailureCannotRetainOtherAssetsOrLeakIntoTheNextQuest()
    {
        var leases = new AssetPrewarmLeases();
        int released = 0, errors = 0;
        leases.Acquire("shutdown", () => { }, () => throw new InvalidOperationException());
        leases.Acquire("model", () => { }, () => released++);
        leases.Clear(_ => errors++);
        Assert.Equal(1, released);
        Assert.Equal(1, errors);
        Assert.Equal(0, leases.Count);
        Assert.True(leases.Acquire("model", () => { }, () => released++));
        leases.Clear(null);
        Assert.Equal(2, released);
    }
}
