using DarkestDungeon3.Core.Campaign;

namespace DarkestDungeon3.Core.Tests;

public sealed class SaveWriterTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dd3-save-writer-" + Guid.NewGuid().ToString("N"));
    public SaveWriterTests() => Directory.CreateDirectory(_root);
    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void The_game_goes_on_and_a_text_that_was_overtaken_is_not_written()
    {
        using var disk = new ManualResetEventSlim();
        using var begun = new ManualResetEventSlim();
        var written = new List<string>();
        int caller = Environment.CurrentManagedThreadId;
        var writer = new SaveWriter((path, text) =>
        {
            Assert.NotEqual(caller, Environment.CurrentManagedThreadId);
            begun.Set();
            disk.Wait();
            written.Add(path + "=" + text);
        });
        writer.Write("a", "1");
        begun.Wait();
        writer.Write("a", "2");
        writer.Write("b", "1");
        writer.Write("a", "3");
        Assert.Empty(written);              // the disk is slow, and nobody has waited for it
        disk.Set();
        writer.Settle();
        Assert.Equal(new[] { "a=1", "b=1", "a=3" }, written);
        Assert.Null(writer.Failure);
        writer.Settle();                    // nothing left to wait for
    }

    [Fact]
    public void What_must_be_there_is_there_or_says_why_and_the_next_text_makes_it_good()
    {
        bool full = true;
        var written = new List<string>();
        var writer = new SaveWriter((_, text) => { if (full) throw new IOException("the disk is full"); written.Add(text); });
        writer.Write("a", "1");
        writer.Settle();
        Assert.IsType<IOException>(writer.Failure);
        Assert.Equal("the disk is full", Assert.Throws<IOException>(() => writer.WriteNow("a", "2")).Message);
        full = false;
        writer.WriteNow("a", "3");
        Assert.Equal(new[] { "3" }, written);
        Assert.Null(writer.Failure);
        full = true;
        writer.Write("a", "4");
        writer.Forget();                    // another estate is chosen
        Assert.Null(writer.Failure);
    }

    [Fact]
    public void A_campaign_saved_that_way_is_the_one_that_was_there_when_it_was_saved()
    {
        string path = Path.Combine(_root, "estate.json");
        var writer = new SaveWriter();
        var slot = new CampaignSaveSlot();
        slot.Select(path);
        slot.Save = new SaveFile { Estate = new Estate { Name = "Synthetic", Week = 1 } };
        Assert.True(slot.Persist(null, writer.WriteNow));
        Assert.Equal(1, SaveFile.Load(path).Estate.Week);
        for (int week = 2; week <= 40; week++)
        {
            slot.Save.Estate.Week = week;
            Assert.True(slot.Persist(null, writer.Write));
        }
        slot.Save.Estate.Week = 99;         // happens while the texts are on their way
        writer.Settle();
        Assert.Equal(40, SaveFile.Load(path).Estate.Week);
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
        Assert.True(File.Exists(path + ".bak"));

        Directory.Delete(_root, true);
        File.WriteAllText(_root, "");       // no folder can be made where a file stands
        try
        {
            Assert.False(slot.Persist(null, writer.WriteNow));
            Assert.NotNull(slot.SaveFailure);
        }
        finally { File.Delete(_root); Directory.CreateDirectory(_root); }
        Assert.True(slot.Persist(null, writer.WriteNow));
        Assert.Null(slot.SaveFailure);
        Assert.Equal(99, SaveFile.Load(path).Estate.Week);
    }
}
