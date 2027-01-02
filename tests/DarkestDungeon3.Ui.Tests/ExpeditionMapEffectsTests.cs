using System.Diagnostics;
using System.IO.Compression;
using DarkestDungeon3.Runtime;
using UnityEngine;
using Xunit;

namespace DarkestDungeon3.Ui.Tests
{
    public sealed class ExpeditionMapEffectsTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "dd3-map-vfx-" + Guid.NewGuid());
        private readonly string _old = Plugin.ExpeditionArtPath.Value;

        public ExpeditionMapEffectsTests()
        {
            Directory.CreateDirectory(Path.Combine(_folder, "vfx"));
            ExpeditionMapEffects.Clear();
            Plugin.ExpeditionArtPath.Value = _folder;
            Texture2D.ApiThreads.Clear();
            Pictures.Shown.Clear();
            Time.frameCount = 100;
        }

        [Fact]
        public void One_picture_a_frame_comes_from_the_background_is_shared_and_goes_when_nobody_draws_it()
        {
            WritePack("cloud.png");
            Write("cloud.png", 64, 32);
            Write("mist.png", 32, 32);
            ExpeditionMapEffects.Prepare();
            Assert.Empty(Texture2D.ApiThreads);           // finding, reading and unpacking are no work of Unity's
            Ready(3);
            Assert.Equal(new[] { (32, 32), (64, 32) }, Pictures.Shown.OrderBy(size => size));
            Assert.Equal(2, ExpeditionMapEffects.TextureCount);
            Assert.True(ExpeditionMapEffects.TryGet("gas", out _, out var gas));
            Assert.True(ExpeditionMapEffects.TryGet("forest", out _, out var forest));
            Assert.Same(gas, forest);

            Time.frameCount += 3;
            ExpeditionMapEffects.ReleaseUnused();
            Assert.Equal(2, ExpeditionMapEffects.TextureCount);
            Time.frameCount++;
            ExpeditionMapEffects.ReleaseUnused();
            Assert.Equal(0, ExpeditionMapEffects.TextureCount);
            Assert.False(ExpeditionMapEffects.TryGet("gas", out _, out _));

            Ready(3);                                     // whoever comes back gets them anew, not the ones let go
            Assert.True(ExpeditionMapEffects.TryGet("gas", out _, out var again));
            Assert.NotSame(gas, again);
            Assert.All(Texture2D.ApiThreads, thread => Assert.Equal(Environment.CurrentManagedThreadId, thread));
        }

        [Theory]
        [InlineData(4096, 1024)]
        [InlineData(1024, 4096)]
        [InlineData(1, 1024)]
        public void What_is_too_large_or_too_small_never_reaches_Unity(int width, int height)
        {
            WritePack("cloud.png");
            Write("cloud.png", width, height);
            Frames(50);
            Assert.Empty(Pictures.Shown);
            Assert.Equal(0, ExpeditionMapEffects.ReadyCount);
        }

        [Fact]
        public void A_picture_that_cannot_be_read_costs_its_own_effect_only()
        {
            WritePack("cloud.png");
            Write("cloud.png", 64, 64);
            Write("mist.png", 32, 32);
            string cloud = Path.Combine(_folder, "vfx", "cloud.png");
            File.WriteAllBytes(cloud, File.ReadAllBytes(cloud)[..60]);
            Ready(1);
            Frames(20);
            Assert.True(ExpeditionMapEffects.TryGet("mist", out _, out _));
            Assert.False(ExpeditionMapEffects.TryGet("gas", out _, out _));
        }

        [Fact]
        public void Another_folder_gets_nothing_of_the_first_and_an_empty_one_does_no_harm()
        {
            WritePack("cloud.png");
            Write("cloud.png", 64, 64);
            for (var watch = Stopwatch.StartNew(); watch.ElapsedMilliseconds < 200; Thread.Sleep(1)) ExpeditionMapEffects.Prepare();      // one frame: on its way
            Plugin.ExpeditionArtPath.Value = _folder + "-missing";
            Frames(50);
            Assert.Equal(0, ExpeditionMapEffects.TextureCount);
            Plugin.ExpeditionArtPath.Value = _folder;
            Ready(2);
        }

        private static void Frames(int count)
        {
            for (int i = 0; i < count; i++, Thread.Sleep(1))
            {
                Time.frameCount++;
                int before = Pictures.Shown.Count;
                ExpeditionMapEffects.Prepare();
                ExpeditionMapEffects.Prepare();
                Assert.InRange(Pictures.Shown.Count - before, 0, 1);
            }
        }

        private static void Ready(int count)
        {
            for (var watch = Stopwatch.StartNew(); ExpeditionMapEffects.ReadyCount < count && watch.Elapsed.TotalSeconds < 5;) Frames(1);
            Assert.Equal(count, ExpeditionMapEffects.ReadyCount);
        }

        private void WritePack(string file) => File.WriteAllText(Path.Combine(_folder, "vfx", "vfx-manifest.json"),
            "{\"effects\":[{\"id\":\"gas\",\"file\":\"" + file + "\",\"columns\":2,\"rows\":2,\"frames\":4,\"fps\":0}," +
            "{\"id\":\"forest\",\"file\":\"" + file + "\",\"columns\":2,\"rows\":2,\"frames\":4,\"fps\":0}," +
            "{\"id\":\"mist\",\"file\":\"mist.png\",\"columns\":1,\"rows\":1,\"frames\":1,\"fps\":0}]}");

        /// <summary>A clear picture of this size.</summary>
        private void Write(string name, int width, int height)
        {
            using var file = File.Create(Path.Combine(_folder, "vfx", name));
            file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            Chunk(file, "IHDR", Number(width).Concat(Number(height)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray());
            var packed = new MemoryStream();
            using (var zip = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true))
                for (int y = 0; y < height; y++) zip.Write(new byte[1 + width * 4]);
            Chunk(file, "IDAT", packed.ToArray());
            Chunk(file, "IEND", Array.Empty<byte>());
        }

        private static void Chunk(Stream file, string kind, byte[] data)
        {
            var body = System.Text.Encoding.ASCII.GetBytes(kind).Concat(data).ToArray();
            file.Write(Number(data.Length));
            file.Write(body);
            uint sum = ~0u;
            foreach (byte b in body)
            {
                sum ^= b;
                for (int i = 0; i < 8; i++) sum = (sum >> 1) ^ ((sum & 1) != 0 ? 0xEDB88320u : 0u);
            }
            file.Write(Number((int)~sum));
        }

        private static byte[] Number(int value) => new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };

        public void Dispose()
        {
            ExpeditionMapEffects.Clear();
            Plugin.ExpeditionArtPath.Value = _old;
            Directory.Delete(_folder, recursive: true);
        }
    }
}

namespace DarkestDungeon3.Runtime
{
    /// <summary>Stands for the handing over to the graphics card.</summary>
    internal static class Pictures
    {
        public static readonly List<(int Width, int Height)> Shown = new();

        public static Texture2D Show(IntPtr pixels, int width, int height, string name)
        {
            Shown.Add((width, height));
            return new Texture2D(width, height, TextureFormat.RGBA32, false) { name = name };
        }
    }
}

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type target, string method) { _ = target; _ = method; }
    }
}
