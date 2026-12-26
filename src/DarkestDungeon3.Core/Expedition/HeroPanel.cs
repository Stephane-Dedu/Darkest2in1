using System; // woven
using System.Collections.Generic; // woven
using System.Globalization; // woven
using System.Linq; // woven
using DarkestDungeon3.Core.Dd1; // woven

namespace DarkestDungeon3.Core.Expedition;

public static class HeroPanel
{
    public struct Stats
    {
        public float Crit, WeakestHit, StrongestHit, DamageDealt, DamageReceived, Speed, DeathblowResist;
    }

    public sealed class Row
    {
        public string Label, Value, Tip;
        public int Change;
    }

    public static List<Row> Rows(Stats own, IReadOnlyCollection<(Dd1Buff Buff, int Battles)> waiting)
    {
        var rows = new List<Row>();
        add("CRIT", "Critical hit chance", "crit_chance", own.Crit, v => Percent(Clamp(v)));
        add("DMG", "Damage, from the weakest attack to the strongest", "health_damage_dealt_percent", own.DamageDealt,
            v => Hits(own.WeakestHit * v, own.StrongestHit * v));
        add("PROT", "Protection: damage the hero does not take", "health_damage_received_percent", own.DamageReceived,
            v => Percent(Math.Min(1f, 1f - v)), lessIsBetter: true);
        add("SPD", "Speed: who acts first", "speed", own.Speed, v => Whole(v));
        rows.Add(new Row { Label = "DTH RES", Value = Percent(Clamp(own.DeathblowResist)),
            Tip = "Deathblow resistance: the chance to live through a blow at Death's Door" });
        return rows;
        void add(string label, string says, string key, float value, Func<float, string> show, bool lessIsBetter = false)
        {
            float extra = Dd1TrinketEffect.Total(waiting.Select(w => w.Buff), key);
            var why = waiting.Select(w => (Battles: w.Battles, Effect: Dd1TrinketEffect.Adapt(w.Buff)))
                .Where(w => w.Effect?.Key == key && !w.Effect.Idle).Select(w => Line(w.Effect, w.Battles));
            rows.Add(new Row { Label = label, Value = show(value + extra),
                Change = Math.Sign(lessIsBetter ? (0f - extra) : extra),
                Tip = string.Join("\n", new string[] { says }.Concat(why)) });
        }
    }

    public static List<(string File, string Tip)> Tray(bool atDeathsDoor, float deathblowResist,
        IEnumerable<TravelEffect> wounds, IReadOnlyCollection<(Dd1Buff Buff, int Battles)> waiting)
    {
        var tray = new List<(string, string)>();
        if (atDeathsDoor)
        {
            tray.Add(("tray_deathsdoor.png", "Death's Door\nThe next blow may kill: " + Percent(Clamp(deathblowResist))
                + " to live through it"));
        }
        foreach (var kind in wounds.Where(w => w.TurnsLeft > 0).GroupBy(w => w.Kind)
            .OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            tray.Add((kind.Key == "bleed" ? "tray_bleed.png" : "tray_poison.png",
                string.Join("\n", new string[] { kind.Key == "bleed" ? "Bleeding"
                : "Blight" }.Concat(kind.Select(w => $"-{Percent(w.DamageFraction)} health a turn, {w.TurnsLeft} more turn{(w.TurnsLeft == 1 ? "" : "s")}"))
                .Concat(new string[] { kind.Key == "bleed" ? "A bandage stops it" : "Antivenom cures it" }))));
        }
        var array = new bool[] { true, false };
        foreach (var good in array)
        {
            var lines = waiting.Where(w => IsGood(w.Buff) == good).Select(w => (Battles: w.Battles, Effect: Dd1TrinketEffect.Adapt(w.Buff))).Where(w => 
            {
                var item = w.Effect;
                return item != null && !item.Idle;
            }).Select(w => Line(w.Effect, w.Battles)).ToList();
            if (lines.Count > 0)
            {
                tray.Add((good ? "tray_buff.png" : "tray_debuff.png",
                    (good ? "Bonuses" : "Penalties") + "\n" + string.Join("\n", lines)));
            }
        }
        return tray;
    }

    private static bool IsGood(Dd1Buff b)
    {
        bool flag = b.Amount > 0f;
        bool flag2;
        switch (b.Stat)
        {
            case "stress_dmg_received_percent":
            case "party_surprise_chance":
            case "damage_received_percent":
                flag2 = true;
                break;
            default: flag2 = false; break;
        }
        return flag != flag2;
    }

    private static string Line(Dd1TrinketEffect effect, int battles) =>
        effect.Text + battles switch { 1 => " (1 Battle)", 0 => " (this expedition)", _ => $" ({battles} Battles)" };

    private static float Clamp(float v) => Math.Max(0f, Math.Min(1f, v));
    private static string Whole(float v) => ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
    private static string Percent(float v) => Whole(v * 100f) + "%";

    private static string Hits(float weakest, float strongest)
    {
        if (!(strongest <= 0f))
        {
            if (!(Whole(weakest) == Whole(strongest))) return Whole(weakest) + "-" + Whole(strongest);
            return Whole(strongest);
        }
        return "-";
    }
}
