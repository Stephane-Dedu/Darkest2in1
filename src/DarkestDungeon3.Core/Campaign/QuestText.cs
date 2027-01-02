using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Campaign;

public static class QuestText
{
    private static readonly Dictionary<string,
        string> Regions = new() { ["dd2_city:explore1"] =
        "The city burns and its people feed the flames. Walk a street or two, count the pyres, and come back.",
        ["dd2_city:explore2"] = "Whole quarters have gone up in smoke. Find out which streets still lead anywhere.",
        ["dd2_city:explore3"] = "Follow the fire from the gate to the last ember, and bring back a map of what is left.",
        ["dd2_city:cleanse1"] = "Zealots roam the outer streets with torches and worse. Meet them, and learn how they fight.",
        ["dd2_city:cleanse2"] = "The faithful will not put out what they have lit. Cut them down among their own pyres.",
        ["dd2_city:cleanse3"] = "No more sermons. Clear every street, every cellar and every pulpit.",
        ["dd2_city:gather"] = "Relics of the Light lie in the ash, and the faithful would sooner burn them than share them. Bring them home.",
        ["dd2_city:activate"] = "They have turned the altars into kindling for their new god. Cleanse them before the last one burns.",
        ["dd2_city:necromancer"] = "They dug something up beneath the gallows: an altar, older than the city, and since then the hanged do not stay hanged. Lay a hand on it and the past answers. You have buried this one before.",
        ["dd2_city:prophet"] = "The Fanatics have dragged pews up to the great pyre and sit down to listen, though nobody is preaching. A black stone stands where the pulpit should be. Lay a hand on it and the old man speaks again. He knows where the stones will fall. Watch the red light, and do not stand in it.",
        ["dd2_city:librarian"] = "Somewhere in the stacks the Librarian reads on while his books burn around him. Close the last chapter.",
        ["dd2_city:exemplar"] = "The Cult has raised something among the ruins that they call perfect. The faithful climb onto its altar singing. Break it before the song spreads.",
        ["dd2_farm:explore1"] = "The fields are ripe and nobody sane would touch them. Look around, touch nothing, come back.",
        ["dd2_farm:explore2"] = "The rot has a heart somewhere among the barns. Walk the lanes until you know where it beats.",
        ["dd2_farm:explore3"] = "From the mill to the last fence every furrow is fouled. Chart all of it.",
        ["dd2_farm:cleanse1"] = "The farmhands are still hungry. See what they have become, and see that they bleed.",
        ["dd2_farm:cleanse2"] = "They eat what the fields give them, and the fields give them meat. Put an end to supper.",
        ["dd2_farm:cleanse3"] = "The tables, the cooks and the guests. Leave no mouth to feed.",
        ["dd2_farm:gather"] = "A little clean grain is left in the lofts. Take it before the rot does, or the Hamlet will starve.",
        ["dd2_farm:activate"] = "They pray to their hunger at shrines of bone and fat. Knock them down.",
        ["dd2_farm:swine_prince"] = "The ploughs struck black stone behind the barricades, and now the pigs kneel to it at night. Lay a hand on it and the lord of the sties comes back, with a squealing herald at his heels. He is fond of the little one. Remember that.",
        ["dd2_farm:formless_flesh"] = "The kitchens have been nailed shut since the last harvest. What was left on the tables has grown together, and it has not finished growing. The black stone stands under the hooks. Whatever answers it has many mouths and a single life, and every time you look it has made itself anew. Strike where it is soft.",
        ["dd2_farm:harvest_child"] = "A child sits in the middle of the harvest, and everyone who looks at it grows hungry. Do not look for long.",
        ["dd2_farm:meat_hook"] = "Someone keeps a butcher's yard behind the barns, and the meat on its posts is fresh. Follow the drag marks. Mind the chain.",
        ["dd2_forest:explore1"] = "The old battlefield has grown over, and the roots have kept the dead. Go in a little way. Come out again.",
        ["dd2_forest:explore2"] = "Paths close behind you here. Mark the trees, count the graves, and find a way through.",
        ["dd2_forest:explore3"] = "The forest has swallowed a whole campaign. Walk its lines from end to end and draw what you see.",
        ["dd2_forest:cleanse1"] = "Dead men still hold the line among the trees. Test it.",
        ["dd2_forest:cleanse2"] = "The Lost Battalion was never told to retreat. Tell them.",
        ["dd2_forest:cleanse3"] = "Every root here has a soldier in it. Dig them out, all of them.",
        ["dd2_forest:gather"] = "The army's medicine never reached the front. Find it before the roots do.",
        ["dd2_forest:activate"] = "The fallen lie where they fell, and sickness grows on them like moss. Treat the bodies before it spreads.",
        ["dd2_forest:hag"] = "Smoke stands over the coven's old hearth, though nobody has lit a fire there since the war. A black stone has come up through the ashes. Lay a hand on it and she is back at her pot, with room in it for one of you. She cooks slowly. Knock the pot over before your friend is done.",
        ["dd2_forest:brigand_cannon"] = "Deserters hold the old checkpoint, and they have dragged a black stone up to the barricade. Whoever touched it remembered a cannon, and now it stands there again with its mouth on the road. It fires when the man with the match reaches it. See that he does not.",
        ["dd2_forest:dreaming_general"] = "The General sleeps beneath the roots, and the forest dreams of war. Wake him.",
        ["dd2_forest:mother_of_threads"] = "Two sisters share one body where the roots are thickest. One breeds spiders, the other breeds mould, and both are sewing shrouds. Cut the thread.",
        ["dd2_coast:explore1"] = "The fog came in with the tide and never left. Walk the piers as far as you can see, which is not far.",
        ["dd2_coast:explore2"] = "Past the drowned houses a bell still rings. Find out who is ringing it.",
        ["dd2_coast:explore3"] = "Every pier, every cave and every wreck. Draw the coast before the sea takes it.",
        ["dd2_coast:cleanse1"] = "What crawls out of the surf was a neighbour once. Meet it at the waterline.",
        ["dd2_coast:cleanse2"] = "They come up with the tide, so be there when it turns.",
        ["dd2_coast:cleanse3"] = "Leave the beach so red that the tide thinks twice.",
        ["dd2_coast:gather"] = "The Ancestor's cargo still washes ashore, crate by crate. Get to it before the fisherfolk do.",
        ["dd2_coast:activate"] = "The old wards along the shore have gone dark. Light them, and the water will keep its distance.",
        ["dd2_coast:siren"] = "The ebb has bared a black stone on the strand, and at night somebody sings there. The men who went down to listen came home with a stranger's eyes, or not at all. Lay a hand on it and she will sing for you. Keep one eye on her and the other on your friends.",
        ["dd2_coast:drowned_crew"] = "The net loft has been empty since the great storm took its crew, and still somebody hauls on the ropes at night. There is a black stone among the floats. Lay a hand on it and the captain counts his men again. He is one short, and has an anchor ready for whoever stands in front. Cut your friend loose quickly.",
        ["dd2_coast:leviathan"] = "A shadow as long as the pier has been seen beneath it. Bring a long spear.",
        ["dd2_coast:archduke"] = "A nobleman has taken the caves below the cliffs. His guests arrive by night and never leave, and his glass is never empty. Decline the invitation in person." };

    public static string Id(QuestOffer quest)
    {
        if (!quest.IsPlot || quest.PlotId == null)
            return $"{quest.Type}+{quest.Length}+{ZoneBase.Of(quest.Dungeon)}+{quest.GoalId}";
        return quest.PlotId;
    }

    public static string Name(QuestOffer quest, Func<string, string> text)
    {
        if (Confessions.Of(quest) is { } confession) return confession.Title;
        string name = text("town_quest_name_" + Id(quest));
        if (name != null && name.Length > 0) return name;
        return quest.Type == "kill_boss" && quest.BossId != null && quest.PlotId?.StartsWith("region_", StringComparison.Ordinal) == true
            ? "Kill the " + Boss(quest.BossId) : Words(quest.Type);
    }

    /// <summary>Whom a quest is after. On the Mountain that is DD2's boss, whatever DD1 has there.</summary>
    public static string Target(QuestOffer quest) => Boss(Confessions.Of(quest)?.Id ?? quest.BossId);

    /// <summary>A boss as the letters, goals and tips call it: "Mother of Threads" for mother_of_threads.</summary>
    public static string Boss(string key) => Expedition.ZoneEncounters.BossKey(key) is var own && own != null && Called.TryGetValue(own, out string name) ? name
        : Words(own).Replace(" Of ", " of ").Replace(" The ", " the ");

    // DD1 calls the Mountain's two and the leader of the brigands otherwise than its files do. Behind DD2's five confessions: its names for their bosses.
    private static readonly Dictionary<string, string> Called = new() { ["shuffler"] = "Shuffling Horror", ["ancestor_heart"] = "Heart of Darkness", ["brigand_sapper"] = "Brigand Vvulf",
        ["denial"] = "Shackles of Denial", ["resentment"] = "Seething Sigh", ["obsession"] = "Focused Fault", ["ambition"] = "Ravenous Reach", ["cowardice"] = "Body of Work" };

    public static string Description(QuestOffer quest, Func<string, string> text)
    {
        if (Confessions.Of(quest) is { } confession) return confession.Letter;
        string dd1 = text("town_quest_description_" + Id(quest));
        bool dd1Plot = quest.IsPlot && quest.PlotId?.StartsWith("region_", StringComparison.Ordinal) != true;
        if (quest.Stolen.Count > 0)
            dd1 = $"{dd1}\n\n{Dd1Format.Fill(text("town_quest_trinket_retention_description_format"), quest.Stolen.Count)}".Trim();
        if (dd1Plot || !ZoneBase.IsExtra(quest.Dungeon)) return string.IsNullOrEmpty(dd1) ? null : dd1;
        string kind = quest.Type is "explore" or "cleanse" ? quest.Type + Math.Max(1, Math.Min(3, quest.Length))
            : quest.Type == "inventory_activate" ? "activate" : quest.Type == "kill_boss" ? quest.BossId : quest.Type;
        return Regions.TryGetValue(quest.Dungeon + ":" + kind, out var line) ? line : null;
    }

    private static string Words(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        var words = id.Split('_');
        for (int i = 0; i < words.Length; i++)
            if (words[i].Length > 0) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
        return string.Join(" ", words);
    }
}
