using System;
using System.Linq;
using DarkestDungeon3.Core.Expedition;
using Xunit;
using Xunit.Abstractions;

namespace DarkestDungeon3.Core.Tests;

/// <summary>Whether gold makes the player choose, found out by playing whole campaigns (<see cref="CampaignWalk"/>).</summary>
public class MoneyTests
{
    private readonly ITestOutputHelper _out;
    public MoneyTests(ITestOutputHelper output) => _out = output;

    /// <summary>
    /// DD1 keeps gold a little short: every week picks between rest, steel and skill. Before the Guild taught five levels a
    /// sensible player's purse outgrew every wish from the sixtieth week on.
    /// </summary>
    [Fact]
    public void Gold_stays_short_for_a_whole_campaign()
    {
        const int Weeks = 60, Span = 10;
        var content = CrawlContent.Load(Dd1TestInstall.Find());
        var campaigns = Enumerable.Range(1, 5).Select(seed => new CampaignWalk(seed, content).Play(Weeks).Weeks).ToList();
        _out.WriteLine("weeks     purse  wished  have/wish | food  rest  cure  gear  skill trinket  left | found  gems  reward | difficulty heroes dead | guild smith resolve steel");
        for (int from = 0; from < Weeks; from += Span)
        {
            var weeks = campaigns.SelectMany(c => c.Skip(from).Take(Span)).ToList();
            int A(Func<CampaignWalk.Week, int> f) => (int)weeks.Average(f);
            float F(Func<CampaignWalk.Week, float> f) => weeks.Average(f);
            float pays = weeks.Sum(w => (float)w.Purse) / weeks.Sum(w => (float)w.Wished);
            _out.WriteLine($"{from + 1,2}-{from + Span,2} {A(w => w.Purse),8} {A(w => w.Wished),7} {pays,9:0.00} | {A(w => w.Provisions),5} {A(w => w.Relief),5} {A(w => w.Cures),5} {A(w => w.Gear),5} {A(w => w.Skills),5} {A(w => w.Trinkets),6} {A(w => w.Left),6} | {A(w => w.Found),5} {A(w => w.Gems),5} {A(w => w.Reward),6} | {F(w => w.Difficulty),5:0.0} {F(w => w.Heroes),6:0.0} {F(w => w.Dead),5:0.00} | {F(w => w.Guild),4:0.0} {F(w => w.Smith),4:0.0} {F(w => w.Resolve),4:0.0} {F(w => w.Steel),4:0.0}");
            // The first weeks have little to sell; after them the purse pays for a part of what there is, and most of it goes.
            if (from == 0) continue;
            Assert.InRange(pays, .1f, .5f);
            Assert.True(A(w => w.Left) < A(w => w.Purse) / 2, $"weeks {from + 1} to {from + Span}: {A(w => w.Left)} of {A(w => w.Purse)} gold stay in the purse");
        }
        // Short, not ruined: the next quest can be provisioned.
        Assert.InRange(campaigns.SelectMany(c => c).Count(w => w.ShortOfProvisions), 0, 5 * Weeks / 20);
    }
}
