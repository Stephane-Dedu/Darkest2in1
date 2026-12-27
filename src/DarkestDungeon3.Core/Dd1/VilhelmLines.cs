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

        // Instead of an order.
        Say("ignore_command", "No.", "That order dies here.", "My blade stays where it is.");
        Say("random_command", "My way, then.", "The blade has already chosen.");
        Say("attack_friendly", "You stood too close.", "Out of my way.");
        Say("mark_self", "Here. Look at me, all of you.", "Come and put it out, then.");
        Say("change_pos_back", "Let another hold the door.", "Behind you. For now.");
        Say("change_pos_fwd", "Make way.", "I will see their faces.");
        Say("change_pos_fwd_depressed", "Front or back. It is the same ash.");
        Say("bark_stress", "You will break before I do.", "I can hear your knees from here.");
        Say("stress_heal_self", "Steady. The oath holds.", "Breathe. The flame is still there.");
        Say("stress_heal_party", "Warm yourselves at it. It will not go out.", "Heads up. I am still standing.");
        Say("buff_random_party_member", "You. Stand at my shoulder.", "Good. Strike like that again.");
        Say("buff_party", "One wall. One blade.", "No one falls today.");
        Say("heal_self", "The flame closes it.", "I have walked on worse.");

        // Refusals.
        Say("block_move", "I stand where I stand.");
        Say("block_heal", "Keep your hands off me.", "It will close by itself.");
        Say("block_buff", "I need no blessing.");
        Say("block_item", "Keep it.");
        Say("block_combat_retreat", "I do not show them my back.", "Go, then. I am not finished.");
        Say("block_camping_meal", "Give mine to the others.");
        Say("block_camping_skill_performer", "Not tonight.");
        Say("block_camping_skill_target", "Leave me to the fire.");

        // Of what befalls them.
        Say("comment_self_hit", "Who left that side open?");
        Say("comment_ally_hit", "You saw that coming. So did I.");
        Say("comment_ally_attack_hit_abusive", "Luck. Do it twice.");
        Say("comment_ally_attack_missed_abusive", "You have wounded the air.");
        Say("comment_ally_attack_missed_selfish", "Do I have to do all of it?");
        Say("comment_curio_interaction", "Hands off what you do not know.");
        Say("comment_trap_triggered", "It lay in plain sight.");

        Say("bark_deathsdoor", "Not yet, my lady.", "The flame is low... not out.");
        Say("bark_deathsdoorsurvive", "The flame says no.", "Death has my name. It can wait.");
        Say("bark_bigwound", "That one went deep.", "The plate has seen worse. I have not.");
        Say("bark_increasingstress", "The whispering grows.", "Something gnaws at the oath.");
        Say("bark_bleeddot", "I leave a trail.");
        Say("bark_poisondot", "It burns the wrong way.");
        Say("bark_firedot", "Fire. As if I had none of my own.");
        Say("critbyhero", "Kneel.", "That was mercy.", "Burn, then.");
        Say("combat_wastingtime", "Strike, or step aside.");
        Say("combat_knockback", "That one has weight.");

        // On the way and at the fire.
        Say("bark_torch_0", "The light thins.");
        Say("bark_torch_1", "My flame gives no light. Keep yours.");
        Say("bark_torch_2", "Now we are in its house.");
        Say("bark_startmoving", "Onward.");
        Say("bark_stopmoving", "Hold.");
        Say("bark_backingup", "Back. Slowly.");
        Say("bark_curiobad", "I should have left it shut.");
        Say("bark_curiomeh", "Dust.");
        Say("bark_curiogood", "Worth the dust.");
        Say("bark_hp_selfhigh", "Whole. Let us get on.");
        Say("bark_hp_selflow", "Bind it tight. There is tomorrow to get through.");
        Say("bark_stress_selflow", "It is quiet in my head tonight.");
        Say("bark_stress_selfhigh", "I hear her voice in the embers.");
        Say("bark_companionship", "I have sat at colder fires.", "You are not the worst of company.");
    }
}
