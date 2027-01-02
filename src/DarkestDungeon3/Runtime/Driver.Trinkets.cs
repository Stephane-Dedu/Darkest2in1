using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;

namespace DarkestDungeon3.Runtime;

/// <summary>DD1's party changes its trinkets on the road too, whenever no fight is near: between the pack and the heroes, and among them.</summary>
internal sealed partial class Driver
{
    private const string NotNow = "Not now.";

    public bool MayChangeTrinkets => Phase == Phase.Crawling && Party != null && Crawl is { FightWaiting: false } && !FadedMemory.Active(Expedition);

    /// <summary>A hero puts on a trinket from the pack; what they wore there lies in its place then.</summary>
    /// <returns>Why not, or null.</returns>
    public string WearTrinket(string heroId, string trinket, int place, int slot)
    {
        if (!MayChangeTrinkets || !Party.Alive.Contains(heroId)) return NotNow;
        var hero = S.Save.Estate.Hero(heroId);
        string refusal = TrinketEquipment.PackRefusal(S.Catalog, Expedition.Pack, trinket, hero, slot);
        if (refusal != null) return refusal;
        TrinketEquipment.PutOn(S.Catalog, Expedition.Pack, trinket, place, hero, slot);
        Dressed("/ui/dungeon/trink_equip", hero);
        return null;
    }

    /// <summary>A hero takes a trinket off. Put down on another trinket, the two change places.</summary>
    public string TakeOffTrinket(string heroId, int slot, int place)
    {
        if (!MayChangeTrinkets || !Party.Alive.Contains(heroId)) return NotNow;
        if (TrinketEquipment.Packed(Expedition.Pack.At(place)) is { } other) return WearTrinket(heroId, other, place, slot);
        var hero = S.Save.Estate.Hero(heroId);
        if (!TrinketEquipment.TakeOff(Expedition.Pack, S.Content.Items, hero, slot, place)) return "There is no room in the pack.";
        Dressed("/ui/dungeon/trink_unequip", hero);
        return null;
    }

    /// <summary>A trinket goes from one hero to another, or into the same hero's other slot.</summary>
    public string PassTrinket(string from, int fromSlot, string to, int slot)
    {
        if (!MayChangeTrinkets || !Party.Alive.Contains(from) || !Party.Alive.Contains(to)) return NotNow;
        var estate = S.Save.Estate; var giver = estate.Hero(from); var taker = estate.Hero(to);
        string trinket = giver?.TrinketAt(fromSlot), refusal = TrinketEquipment.Refusal(estate, S.Catalog, trinket, from, fromSlot, taker, slot);
        if (refusal != null) return refusal;
        if (TrinketEquipment.Transfer(estate, S.Catalog, trinket, from, fromSlot, taker, slot)) Dressed("/ui/dungeon/trink_equip", giver, taker);
        return null;
    }

    private void Dressed(string sound, params HeroRecord[] heroes)
    {
        foreach (var hero in heroes.Distinct()) Dd2Heroes.Dress(hero, Dd2Api.Actor(Party.Guid(hero.Id)));
        Dd1Audio.Play(sound);
        CapturePartyState();
        S.Persist();
    }
}
