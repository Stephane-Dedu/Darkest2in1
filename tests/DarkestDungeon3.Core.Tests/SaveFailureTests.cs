using DarkestDungeon3.Core.Campaign;

namespace DarkestDungeon3.Core.Tests;

public class SaveFailureTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dd3-save-error-" + Guid.NewGuid().ToString("N"));
    public SaveFailureTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void AFailedWriteKeepsTheLastSaveAndRemainsVisibleUntilASuccessfulRetry()
    {
        string path = Path.Combine(_root, "synthetic.json");
        var original = new SaveFile { Estate = new Estate { Name = "Synthetic", Week = 2 } };
        original.Save(path);
        string oldBytes = File.ReadAllText(path);
        var slot = new CampaignSaveSlot();
        slot.Select(path);
        slot.Save.Estate.Week = 3;
        Directory.CreateDirectory(path + ".bak"); // File.Replace cannot replace a directory with the backup.

        Assert.False(slot.Persist());

        Assert.NotNull(slot.SaveFailure);
        Assert.Equal(oldBytes, File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
        Assert.False(slot.Persist());
        Assert.NotNull(slot.SaveFailure);
        Directory.Delete(path + ".bak");
        Assert.True(slot.Persist());
        Assert.Null(slot.SaveFailure);
        Assert.Equal(3, SaveFile.Load(path).Estate.Week);
        Assert.Equal(2, SaveFile.Load(path + ".bak").Estate.Week);
    }

    [Fact]
    public void AFailedPartyCaptureAlsoReportsFailureWithoutWritingTheSave()
    {
        string path = Path.Combine(_root, "synthetic.json");
        var slot = new CampaignSaveSlot();
        slot.Select(path);
        slot.Save = new SaveFile();

        Assert.False(slot.Persist(() => throw new InvalidOperationException("synthetic capture failure")));

        Assert.IsType<InvalidOperationException>(slot.SaveFailure);
        Assert.False(File.Exists(path));
        slot.Clear();
        Assert.Null(slot.SaveFailure);
        Assert.Null(slot.Save);
        Assert.Null(slot.Path);
    }

    [Fact]
    public void PartyStateIsCapturedExactlyOnceBeforeThePayloadIsWritten()
    {
        string path = Path.Combine(_root, "synthetic.json");
        var slot = new CampaignSaveSlot();
        slot.Select(path);
        slot.Save = new SaveFile();
        int captured = 0;

        Assert.True(slot.Persist(() => { captured++; slot.Save.Estate.Week = 17; }));

        Assert.Equal(1, captured);
        Assert.Equal(17, SaveFile.Load(path).Estate.Week);
        Assert.Null(slot.SaveFailure);
    }

    public void Dispose()
    {
        string resolved = Path.GetFullPath(_root);
        Assert.Equal(Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar), Path.GetDirectoryName(resolved));
        Assert.StartsWith("dd3-save-error-", Path.GetFileName(resolved));
        Directory.Delete(resolved, true);
    }
}
