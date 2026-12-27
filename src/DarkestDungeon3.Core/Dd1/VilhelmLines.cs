namespace DarkestDungeon3.Core.Dd1;

/// <summary>Sir Vilhelm's lines, written for this mod: neither game knows him. A sworn knight with a black flame, sparing
/// with words and with patience.</summary>
internal static class VilhelmLines
{
    private const string Class = "sir_vilhelm+str_";

    internal static void AddTo(HeroLines lines)
    {
        void Say(string occasion, params string[] said)
        {
            foreach (string line in said) lines.Add(Class + occasion, line);
        }

        Say("afflicted_abusive", "Stand straight, or kneel for good.", "I have buried better company than this.",
            "You call that a guard? A child would laugh.");
        Say("afflicted_fearful", "The flame gutters. Something stands behind it.", "Do not leave me in this dark.",
            "I have seen how this ends.");
        Say("afflicted_depressed", "My lady will find another knight.", "Ash does not burn twice.",
            "An oath is a long time to be tired.");
        Say("afflicted_irrational", "Hush. The embers are counting us.", "The blade wants the left hand today.",
            "We walked this hall before we were born.");
        Say("afflicted_masochistic", "Let it burn. It is the only warm thing here.", "Deeper. I barely felt it.",
            "Pain is the last vow I have kept.");
        Say("afflicted_paranoid", "Which of you opened the door?", "I hear one of you sharpening it.",
            "No one guards my back. No one.");
        Say("afflicted_selfish", "My oath names none of you.", "Carry your own dead.", "I came for my own reasons. I leave with them.");
        Say("virtued_stalwart", "I was made a wall. Let them come and lean on it.", "Nothing here moves me.");
        Say("virtued_courageous", "Behind me, all of you.", "The dark? I brought it with me.");
        Say("virtued_focused", "Quiet now. One stroke.", "I see where it will fall.");
        Say("virtued_powerful", "Feel the weight of it!", "The onyx drinks deep today.");
        Say("virtued_vigorous", "I could walk to the world's edge.", "My blood remembers the fire.");
        Say("bark_deathsdoor", "Not yet, my lady.", "The flame is low... not out.");
        Say("critbyhero", "Kneel.", "That was mercy.", "Burn, then.");
    }
}
