using System;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1 keeps the classes of its expansions in the expansions' own folders: whoever asks for a class looks there too.</summary>
public sealed class Dd1ExpansionHeroesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dd1-" + Guid.NewGuid().ToString("N"));
    private readonly Dd1Install _dd1;

    public Dd1ExpansionHeroesTests()
    {
        Put("scripts/map_generator.darkest", "");
        Directory.CreateDirectory(Path.Combine(_root, "dungeons"));
        Hero("heroes/highwayman", trap: 40, ranks: 5);
        Hero("dlc/580100_crimson_court/features/flagellant/heroes/flagellant", trap: 0, ranks: 5);
        Hero("dlc/702540_shieldbreaker/heroes/shieldbreaker", trap: 20, ranks: 2);
        Hero("dlc/1117860_arena_mp/heroes/flagellant", trap: 90, ranks: 5);
        _dd1 = Dd1Install.Find(_root);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Put(string file, string text)
    {
        string path = Path.Combine(_root, file.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }

    private void Hero(string folder, int trap, int ranks)
    {
        string id = folder.Split('/').Last();
        Put($"{folder}/{id}.info.darkest", $"resistances: .stun 20% .poison 40% .trap {trap}%\n");
        for (int rank = 0; rank < ranks; rank++)
            foreach (string slot in new[] { "weapon", "armour" }) Put($"{folder}/icons_equip/eqp_{slot}_{rank}.png", "");
    }

    [Theory]
    [InlineData("highwayman", .4f)]
    [InlineData("flagellant", 0f)]
    [InlineData("shieldbreaker", .2f)]
    [InlineData("nobody", .4f)]
    public void AClassDisarmsTrapsAsWellAsItsOwnFileSays(string classId, float chance) =>
        Assert.Equal(chance, TrapLibrary.Load(_dd1).DisarmBase(classId), 3);

    [Theory]
    [InlineData("highwayman", 0, "heroes/highwayman/icons_equip/eqp_weapon_0.png")]
    [InlineData("flagellant", 4, "features/flagellant/heroes/flagellant/icons_equip/eqp_weapon_4.png")]
    [InlineData("shieldbreaker", 1, "702540_shieldbreaker/heroes/shieldbreaker/icons_equip/eqp_weapon_1.png")]
    public void ItsPicturesLieInItsExpansion(string classId, int rank, string file)
    {
        for (int again = 0; again < 2; again++)
            Assert.EndsWith(file, _dd1.PictureOf("heroes", classId, "icons_equip", $"eqp_weapon_{rank}.png").Replace('\\', '/'));
    }

    [Fact]
    public void WhatNobodyHasIsLookedForInTheGameItself()
    {
        string nowhere = _dd1.PathOf("heroes", "nobody", "icons_equip", "eqp_weapon_0.png");
        Assert.Equal(nowhere, _dd1.PictureOf("heroes", "nobody", "icons_equip", "eqp_weapon_0.png"));
        Assert.False(File.Exists(nowhere));
    }

    [Fact]
    public void RulesComeFromTheGameItself() =>
        Assert.False(File.Exists(_dd1.PathOf("heroes", "flagellant", "flagellant.info.darkest")));

    [Fact]
    public void TheHamletsPagesReadItAhead()
    {
        var ahead = ScreenPictures.Hamlet(_dd1, classes: new[] { "flagellant", "nobody" }).Select(Path.GetFileName).ToList();
        Assert.Equal(10, ahead.Count(name => name.StartsWith("eqp_")));
        Assert.Equal(2, ScreenPictures.Expedition(_dd1, new[] { ("shieldbreaker", 1, 0), ("nobody", 1, 1) }).Count(file => Path.GetFileName(file).StartsWith("eqp_")));
    }

    private static string Table(params (string Id, string Text)[] entries) =>
        "<root><language id=\"english\">" + string.Concat(entries.Select(e => $"<entry id=\"{e.Id}\"><![CDATA[{e.Text}]]></entry>")) + "</language></root>";

    [Fact]
    public void ItsExpansionNamesWhatItWearsAndNeverRenamesWhatDd1Names()
    {
        Put("localization/heroes.string_table.xml", Table(("highwayman_weapon_0", "Dirk"), ("town_name", "Hamlet")));
        Put("dlc/702540_shieldbreaker/localization/shieldbreaker.string_table.xml", Table(("shieldbreaker_weapon_0", "Crude Spear"), ("town_name", "Oasis")));
        Put("dlc/580100_crimson_court/features/flagellant/localization/flagellant.string_table.xml", Table(("flagellant_weapon_0", "Flail")));
        var lore = Dd1Lore.Load(_dd1);
        Assert.Equal(new[] { "Dirk", "Crude Spear", "Flail", "Hamlet" },
            new[] { "highwayman_weapon_0", "shieldbreaker_weapon_0", "flagellant_weapon_0", "town_name" }.Select(lore.Text));
    }

    [Fact]
    public void ItsExpansionBringsItsColourToo()
    {
        Put("colours/base.colours.darkest", "colour: .id common .rgba 168 168 168 255\n");
        Put("dlc/702540_shieldbreaker/colours/shieldbreaker.colours.darkest", "colour: .id shieldbreaker .rgba #e0ddce\ncolour: .id common .rgba #000000\n");
        var colours = Dd1Colours.Load(_dd1);
        Assert.Equal(0xE0DDCEFFu, colours.Rgba("shieldbreaker"));
        Assert.Equal(0xA8A8A8FFu, colours.Rgba("common"));
    }
}
