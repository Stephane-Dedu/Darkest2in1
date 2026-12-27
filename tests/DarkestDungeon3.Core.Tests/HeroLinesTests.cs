using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HeroLinesTests
{
    private const string Table = "<root><language id=\"english\">"
        + "<entry id=\"leper+str_afflicted_selfish\"><![CDATA[Alms!]]></entry>\n<entry id=\"leper+str_afflicted_selfish\"><![CDATA[ Mine. ]]></entry>"
        + "<entry id=\"str_afflicted_selfish\"><![CDATA[Me first.]]></entry><entry id=\"str_bark_torch_0\"><![CDATA[So dark...]]></entry>"
        + "<entry id=\"str_ignore_command_abusive\"><![CDATA[NOT VALID<--ERROR in ACTOUT LOGIC]]></entry><entry id=\"hero_name\"><![CDATA[Baldwin]]></entry>"
        + "</language><language id=\"french\"><entry id=\"str_bark_torch_0\"><![CDATA[Il fait noir...]]></entry></language></root>";

    [Fact]
    public void A_class_has_its_own_lines_and_the_others_share_theirs()
    {
        var lines = new HeroLines();
        lines.Read(Table);
        Assert.Equal(4, lines.Count);
        Assert.Contains(lines.Pick("leper", "afflicted", "selfish", new Rng(1)), new[] { "Alms!", "Mine." });
        Assert.Equal("Me first.", lines.Pick("vestal", "afflicted", "selfish", new Rng(1)));
        Assert.Equal("So dark...", lines.Pick("vestal", "bark_torch_0", null, new Rng(1)));
        Assert.Equal("So dark...", lines.Pick("vestal", "bark_torch_0", "selfish", new Rng(1)));
        Assert.Null(lines.Pick("vestal", "ignore_command", "abusive", new Rng(1)));
    }

    [Fact]
    public void Every_hero_of_the_mod_says_something_to_every_verdict()
    {
        var dd1 = Dd1TestInstall.Find();
        var lines = HeroLines.Load(dd1);
        var rules = ResolveStress.Load(dd1, Core.Campaign.Dd1Campaign.Load(dd1).Rules);
        string[] classes = { "abomination", "bounty_hunter", "crusader", "duelist", "flagellant", "grave_robber", "hellion", "highwayman", "jester",
            "leper", "man_at_arms", "occultist", "plague_doctor", "runaway", "shieldbreaker", "sir_vilhelm", "vestal" };
        // The Flagellant knows no other affliction than his rapture (DD2's Toxic here).
        var silent = from c in classes from trait in rules.Traits.Where(t => t.Generated)
            where c != "flagellant" || trait.Virtuous
            where lines.Pick(c, trait.Virtuous ? "virtued" : "afflicted", trait.Id, new Rng(3)) == null
            select c + " " + trait.Id;
        Assert.Empty(silent);
        Assert.NotNull(lines.Pick("flagellant", "afflicted", "berserk", new Rng(3)));
        var alike = classes.Where(c => c != "flagellant" && lines.Pick(c, "afflicted", "paranoid", new Rng(3)) == lines.Pick("nobody", "afflicted", "paranoid", new Rng(3)));
        Assert.Empty(alike);   // nobody makes do with the shared lines there
    }
}
