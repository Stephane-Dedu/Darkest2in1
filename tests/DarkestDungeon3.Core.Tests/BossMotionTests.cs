using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Tests;

public class BossMotionTests
{
    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    public void PlaysTheActionForEachOfThePrincesOwnSkills(char tier)
    {
        var art = Dd1MonsterArt.Read(Dd1TestInstall.Find(), "swine_prince", tier);
        Assert.NotNull(art);
        foreach (var skill in new[] { "obliterate_marked_one", "obliterate_marked_two", "obliterate_enraged" })
            Assert.Equal("melee", BossMotion.ActionFor(art.Of(skill).Pose, false));
        Assert.Equal("special", BossMotion.ActionFor(art.Of("obliterate_blind").Pose, false));
        Assert.Equal("idle", BossMotion.ActionFor("combat", false));
        Assert.Equal("hurt", BossMotion.ActionFor("defend", false));
        Assert.Equal("death", BossMotion.ActionFor("defend", true));
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    public void NecromancerSmiteAndBothSpellsUseTheirOwnMotions(char tier)
    {
        var art = Dd1MonsterArt.Read(Dd1TestInstall.Find(), "necromancer", tier);
        Assert.NotNull(art);
        Assert.Equal("melee", BossMotion.ActionFor(art.Of("unholy_smite").Pose, false));
        Assert.Equal("special", BossMotion.ActionFor(art.Of("unholy_curse").Pose, false));
        Assert.Equal("special", BossMotion.ActionFor(art.Of("unholy_judgement").Pose, false));
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    public void EachFleshFormActsAndYieldsToTheMutationFilm(char tier)
    {
        var install = Dd1TestInstall.Find();
        foreach (var (family, skill, action) in new[]
        {
            ("formless_melee", "formless_melee_attack", "melee"),
            ("formless_guard", "formless_guard_attack", "melee"),
            ("formless_ranged", "formless_ranged_attack", "special"),
            ("formless_weak", "formless_weak_heal", "special")
        })
        {
            var art = Dd1MonsterArt.Read(install, family, tier);
            Assert.NotNull(art);
            string pose = art.Of(skill).Pose;
            Assert.True(BossMotion.UsesMesh(pose));
            Assert.Equal(action, BossMotion.ActionFor(pose, false));
            Assert.Equal("death", BossMotion.ActionFor(pose, true));
        }
        Assert.False(BossMotion.UsesMesh("mutate"));
        Assert.True(BossMotion.UsesMesh("combat"));
        Assert.True(BossMotion.UsesMesh("defend"));
        Assert.False(BossMotion.UsesMesh("dead"));
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    public void TheProphetShowsHisEyesOrCallsTheDebrisDown(char tier)
    {
        var art = Dd1MonsterArt.Read(Dd1TestInstall.Find(), "prophet", tier);
        Assert.NotNull(art);
        foreach (var skill in new[] { "prophet_mark", "eye_on_you" })
            Assert.Equal("melee", BossMotion.ActionFor(art.Of(skill).Pose, false));
        foreach (var skill in new[] { "prophet_attack", "fulminate" })
            Assert.Equal("special", BossMotion.ActionFor(art.Of(skill).Pose, false));
        foreach (var skill in new[] { "prophet_mark", "eye_on_you", "prophet_attack", "fulminate" })
            Assert.True(BossMotion.UsesMesh(art.Of(skill).Pose));
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    public void TheHagSwingsHerMalletAndReachesOutForTheRest(char tier)
    {
        var art = Dd1MonsterArt.Read(Dd1TestInstall.Find(), "hag", tier);
        Assert.NotNull(art);
        Assert.Equal("melee", BossMotion.ActionFor(art.Of("hag_tenderize").Pose, false));
        foreach (var skill in new[] { "hag_season", "hag_grab", "hag_taste" })
            Assert.Equal("special", BossMotion.ActionFor(art.Of(skill).Pose, false));
        foreach (var skill in new[] { "hag_tenderize", "hag_season", "hag_grab", "hag_taste" })
            Assert.True(BossMotion.UsesMesh(art.Of(skill).Pose));
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    public void TheSirenBlowsHerConchInThreeDimensionsAndSingsInDd1sDrawing(char tier)
    {
        var art = Dd1MonsterArt.Read(Dd1TestInstall.Find(), "siren", tier);
        Assert.NotNull(art);
        foreach (var skill in new[] { "conch_horror", "conch_summon", "conch_celldisrupt" })
        {
            Assert.True(BossMotion.UsesMesh(art.Of(skill).Pose));
            Assert.Equal("special", BossMotion.ActionFor(art.Of(skill).Pose, false));
        }
        string song = art.Of("siren_song").Pose;
        Assert.True(BossMotion.IsIllusion(song));
        Assert.False(BossMotion.UsesMesh(song));
        Assert.Equal("death", BossMotion.ActionFor(song, true));
    }

    // One asymmetric triangle. Each pose has a different first vertex.
    private static byte[] Triangle()
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write("DD3P"u8);
        writer.Write(1u);
        writer.Write(3u);
        writer.Write(1u);
        writer.Write(13u);
        foreach (float f in new[] { 0f, .25f, .75f, 1f, 1f, 0f }) writer.Write(f);
        foreach (ushort index in new ushort[] { 2, 0, 1 }) writer.Write(index);
        for (int i = 0; i < 13; i++)
            foreach (float f in new[] { i * .25f, -4f, 4f, 0f, 1f, 0f, 1f, 0f, 0f }) writer.Write(f);
        return buffer.ToArray();
    }

    private sealed class Chunks(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 3));
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 3)]);
    }

    [Fact]
    public void ReadsUnityCoordinatesWithoutFlippingTheWindingOrUvAndLeavesTheStreamOpen()
    {
        using var source = new Chunks(Triangle());
        var mesh = BossMotion.Read(source);
        Assert.True(source.CanRead);
        Assert.Equal(new[] { 0f, .25f, .75f, 1f, 1f, 0f }, mesh.UV);
        Assert.Equal(new[] { 2, 0, 1 }, mesh.Indices);
        Assert.Equal(13, mesh.Poses.Length);
        for (int i = 0; i < mesh.Poses.Length; i++)
            Assert.Equal(new[] { i * .25f, -4f, 4f, 0f, 1f, 0f, 1f, 0f, 0f }, mesh.Poses[i]);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 2)]
    [InlineData(8, 2)]
    [InlineData(8, 65536)]
    [InlineData(8, -1)]
    [InlineData(12, 0)]
    [InlineData(12, 150001)]
    [InlineData(16, 12)]
    [InlineData(16, 14)]
    [InlineData(44, 3)]
    public void RejectsWrongFormatCountsAndOutOfBoundsIndices(int offset, int value)
    {
        var data = Triangle();
        BitConverter.GetBytes(value).CopyTo(data, offset);
        Assert.Throws<InvalidDataException>(() => BossMotion.Read(new Chunks(data)));
    }

    [Theory]
    [InlineData(20, -.01f)]
    [InlineData(40, 1.01f)]
    [InlineData(24, float.NaN)]
    [InlineData(50, -4.01f)]
    [InlineData(54, 4.01f)]
    [InlineData(58, float.PositiveInfinity)]
    [InlineData(514, float.NaN)]
    public void RejectsBadCoordinatesAnywhereInTheStream(int offset, float value)
    {
        var data = Triangle();
        BitConverter.GetBytes(value).CopyTo(data, offset);
        Assert.Throws<InvalidDataException>(() => BossMotion.Read(new MemoryStream(data)));
    }

    [Fact]
    public void RequiresExactlyTheDeclaredBytesWithOrWithoutSeeking()
    {
        var data = Triangle();
        foreach (var bad in new[] { data[..3], data[..19], data[..39], data[..47], data[..^1], data.Append((byte)0).ToArray() })
        {
            Assert.Throws<InvalidDataException>(() => BossMotion.Read(new MemoryStream(bad)));
            Assert.Throws<InvalidDataException>(() => BossMotion.Read(new Chunks(bad)));
        }
    }

    [Theory]
    [InlineData("melee", .22f, 2)]
    [InlineData("melee", .29f, 3)]
    [InlineData("melee", .34f, 4)]
    [InlineData("melee", .50f, 4)]
    [InlineData("melee", .64f, 5)]
    [InlineData("melee", .82f, 4)]
    [InlineData("melee", .94f, 3)]
    [InlineData("melee", 1.06f, 2)]
    [InlineData("melee", 1.25f, 0)]
    [InlineData("special", .19f, 6)]
    [InlineData("special", .28f, 7)]
    [InlineData("special", .44f, 7)]
    [InlineData("special", .68f, 8)]
    [InlineData("special", 1.25f, 0)]
    [InlineData("hurt", .10f, 9)]
    [InlineData("hurt", .37f, 10)]
    [InlineData("hurt", .85f, 0)]
    [InlineData("death", .15f, 9)]
    [InlineData("death", 1.04f, 11)]
    [InlineData("death", 1.8f, 12)]
    [InlineData("death", 80f, 12)]
    [InlineData("idle", 1.35f, 1)]
    [InlineData("idle", 3f, 0)]
    public void KeyPosesAndContacts(string action, float at, int pose)
    {
        var motion = BossMotion.Read(new MemoryStream(Triangle()));
        Assert.Equal((pose, pose, 0f), motion.Sample(action, at));
    }

    [Fact]
    public void BreathingLoopsSmoothlyAndOnlyTheIdleRepeats()
    {
        var motion = BossMotion.Read(new MemoryStream(Triangle()));
        Assert.Equal((0, 1, .5f), motion.Sample("idle", .675f));
        Assert.Equal(motion.Sample("idle", .5f), motion.Sample("idle", 3.5f));
        Assert.Equal(motion.Sample("idle", .5f), motion.Sample("unknown", .5f));
        Assert.Equal((0, 0, 0f), motion.Sample("special", 3.5f));
        Assert.Equal((0, 0, 0f), motion.Sample("death", -1));
        Assert.Equal((0, 0, 0f), motion.Sample("hurt", float.NaN));
        var swing = motion.Sample("melee", .315f);
        Assert.Equal((3, 4), (swing.From, swing.To));
        Assert.Equal(.5f, swing.Blend, 5);
    }

    [Fact]
    public void SamplingDoesNotAllocatePerFrame()
    {
        var motion = BossMotion.Read(new MemoryStream(Triangle()));
        string[] actions = { "idle", "melee", "special", "hurt", "death" };
        foreach (var action in actions) motion.Sample(action, .05f);
        long start = GC.GetAllocatedBytesForCurrentThread();
        float total = 0;
        for (int frame = 0; frame < 600; frame++)
            foreach (var action in actions) total += motion.Sample(action, frame / 120f).Blend;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.True(total > 0);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void Only_the_forms_of_the_Flesh_are_made_smaller()
    {
        foreach (var form in new[] { "formless_melee", "formless_guard", "formless_weak", "formless_ranged" })
            Assert.Equal(.75f, BossMotion.Share(form));
        foreach (var boss in new[] { "swine_prince", "necromancer", "prophet", "siren", "hag", "brigand_cannon", null })
            Assert.Equal(1f, BossMotion.Share(boss));
    }
}
