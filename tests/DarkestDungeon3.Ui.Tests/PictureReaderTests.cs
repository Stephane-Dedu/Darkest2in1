using System.Diagnostics;
using System.Runtime.InteropServices;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using Xunit;

namespace DarkestDungeon3.Ui.Tests;

public class PictureReaderTests
{
    private readonly List<(string Path, Texture2D Texture, string Error)> _done = new();
    private readonly List<(string Name, int Width, int Height, byte[] Pixels, int Thread)> _shown = new();

    private PictureReader Reader(int workers = 2) => new(workers, Show, (path, texture, error) => _done.Add((path, texture, error)));

    private Texture2D Show(IntPtr pixels, int width, int height, string name)
    {
        var copy = new byte[width * height * 4];
        Marshal.Copy(pixels, copy, 0, copy.Length);
        _shown.Add((name, width, height, copy, Environment.CurrentManagedThreadId));
        return new Texture2D(width, height, TextureFormat.RGBA32, false);
    }

    private static void Until(PictureReader reader, Func<bool> done)
    {
        var watch = Stopwatch.StartNew();
        for (; !done() && watch.Elapsed.TotalSeconds < 20; Thread.Sleep(1)) reader.Tick(.001);
        Assert.True(done(), "the reader did not finish");
    }

    [Fact]
    public void The_towns_first_page_comes_from_the_background_as_it_is_in_the_files()
    {
        var paths = ScreenPictures.FirstPage(Dd1TestInstall.Find()).ToArray();
        Assert.Equal(13, paths.Distinct().Count());
        Assert.All(paths, path => Assert.True(File.Exists(path), path));
        var reader = Reader();
        foreach (string path in paths)
        {
            reader.AskFirst(path);
            reader.AskFirst(path);          // twice is once
            Assert.True(reader.Waits(path));
        }
        Assert.Equal(13, reader.Left);
        Assert.Empty(_shown);
        int most = 0;
        Until(reader, () =>
        {
            most = Math.Max(most, _shown.Count - _done.Count);
            return reader.Left == 0;
        });
        Assert.Equal(0, most);
        Assert.Equal(paths.OrderBy(p => p), _done.Select(d => d.Path).OrderBy(p => p));
        Assert.All(_done, d => Assert.True(d.Texture != null && d.Error == null, d.Path + ": " + d.Error));
        Assert.All(_shown, s => Assert.Equal(Environment.CurrentManagedThreadId, s.Thread));
        for (int i = 0; i < paths.Length; i++)
        {
            var wanted = PngImage.Decode(File.ReadAllBytes(_done[i].Path));
            Assert.Equal((wanted.Width, wanted.Height), (_shown[i].Width, _shown[i].Height));
            Assert.Equal(wanted.Rgba, _shown[i].Pixels);
        }
    }

    [Fact]
    public void What_cannot_be_read_is_told_and_holds_nobody_up()
    {
        string folder = Directory.CreateTempSubdirectory("dd3_reader_").FullName;
        try
        {
            string missing = Path.Combine(folder, "missing.png"), broken = Path.Combine(folder, "broken.png"), empty = Path.Combine(folder, "empty.png");
            string good = Dd1TestInstall.Find().PathOf("campaign", "town", "town_bg.png");
            File.WriteAllBytes(broken, File.ReadAllBytes(good)[..4000]);
            File.WriteAllBytes(empty, Array.Empty<byte>());
            var reader = Reader(1);
            foreach (string path in new[] { missing, broken, empty, good }) reader.Ask(path, 100);      // one handful
            Until(reader, () => reader.Left == 0);
            Assert.Equal(new[] { missing, broken, empty, good }, _done.Select(d => d.Path));
            Assert.Equal(new[] { true, true, true, false }, _done.Select(d => d.Error != null));
            Assert.Equal(new[] { true, true, true, false }, _done.Select(d => d.Texture == null));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void What_is_wanted_soon_overtakes_the_rest_and_is_read_once()
    {
        var files = Some(40);
        var reader = Reader(1);
        foreach (string file in files) reader.Ask(file, 200000);        // each a handful of its own
        reader.AskFirst(files[30]);
        reader.AskFirst(files[31]);
        Until(reader, () => reader.Left == 0);
        Assert.Equal(new[] { files[30], files[31], files[0], files[1] }, _done.Take(4).Select(d => d.Path));
        Assert.Equal(files.OrderBy(f => f), _done.Select(d => d.Path).OrderBy(f => f));
    }

    [Fact]
    public void What_is_wanted_now_is_waited_for_only_if_somebody_is_at_it()
    {
        var files = Some(3);
        var reader = Reader(1);
        foreach (string file in files) reader.Ask(file, 200000);
        reader.Tick(0);                     // the first is under way
        reader.Want(files[2]);              // nobody is at it: the caller reads it himself
        Assert.False(reader.Waits(files[2]));
        Assert.Empty(_done);
        reader.Want(files[0]);
        Assert.Equal(files[0], Assert.Single(_done).Path);
        Assert.NotNull(_done[0].Texture);
        reader.Want("nobody asked for this");
        Until(reader, () => reader.Left == 0);
        Assert.Equal(new[] { files[0], files[1] }, _done.Select(d => d.Path));
    }

    private static string[] Some(int count) => Directory.GetFiles(Dd1TestInstall.Find().PathOf("panels", "icons_equip", "trinket"), "*.png")
        .OrderBy(f => f, StringComparer.Ordinal).Take(count).ToArray();
}
