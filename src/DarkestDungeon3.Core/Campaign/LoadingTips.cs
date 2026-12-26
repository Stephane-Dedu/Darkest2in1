using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// The advice on the loading screen of a DD2 region, as DD1 gives it for its own zones (str_crypts_tip ...). Every line
/// is true of these rules: the torch bands, the shovel, hunger, curios, and what each region's enemies do to a party.
/// </summary>
public static class LoadingTips
{
    private static readonly string[] Anywhere =
    {
        "A bright torch keeps surprises away. A dying one hides more gold, and more of everything else.",
        "An enemy you have scouted cannot take you by surprise.",
        "Rubble gives way to a shovel. Bare hands pay with blood and light.",
        "The party eats on the road. An empty pack takes its price in health and nerve.",
        "Ground you have walked costs little torchlight. New ground burns it quickly.",
        "The right supply turns a gamble into a harvest. Keep a few for the curios.",
        "Stress follows heroes home. The tavern and the abbey undo some of what the road has done.",
        "A retreat costs nerve. A burial costs more.",
    };

    private static readonly Dictionary<string, string[]> Regions = new()
    {
        ["dd2_city"] = new[]
        {
            "The faithful fight with fire. Bring heroes who can endure a burn.",
            "Whips drag heroes forward and hold them there. Bring skills that work from any rank.",
        },
        ["dd2_farm"] = new[]
        {
            "Their plates are full of blight. Antivenom earns its place in the pack.",
            "Sickness is served at this table. The sanitarium can cure what the harvest gives you.",
        },
        ["dd2_forest"] = new[]
        {
            "The Lost Battalion strikes to make you bleed. Bandages earn their place in the pack.",
            "Shields hold the front line. Reach the bishop and the drummer behind them.",
        },
        ["dd2_coast"] = new[]
        {
            "The fisherfolk throw a party out of order. Bring skills that work from any rank.",
            "Sickness comes in with the tide. The sanitarium can cure what the coast gives you.",
        },
        ["dd2_cave"] = new[]
        {
            "Swine stun first and gore after. A stunned hero needs help at once.",
            "Something skulks behind the brutes. Strike before it finds its place in the dark.",
        },
    };

    private static readonly string[] Hamlet =
    {
        "The activity log tells you what happened while the party was away.",
        "A better stagecoach brings more recruits, and room for them. It is rarely the wrong upgrade.",
        "Short of gold? Sell the trinkets nobody wears from the trinket inventory.",
        "A week passes with every expedition, won or lost.",
        "Heroes who spend the week in the tavern, the abbey or the sanitarium stay behind when you embark.",
    };

    /// <summary>A tip for the way home.</summary>
    public static string ForHamlet(int week) => Pick(Hamlet, week);

    /// <summary>The tip for one journey: the same each time that journey loads. Every other one is about the region.</summary>
    public static string For(string zone, int seed)
    {
        int pick = seed & int.MaxValue;
        if (pick % 2 == 0 && zone != null && Regions.TryGetValue(zone, out var region)) return region[pick / 2 % region.Length];
        return Anywhere[pick / 2 % Anywhere.Length];
    }

    /// <summary>One of several tips DD1 has under one id.</summary>
    public static string Pick(IReadOnlyList<string> tips, int seed) =>
        tips == null || tips.Count == 0 ? null : tips[(seed & int.MaxValue) % tips.Count];
}
