using DarkestDungeon3.Core.Campaign;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// What the estate has seen each item do to each curio. DD1 reminds the player of it with a small sign on the item while the curio's page
/// is open. Only trying teaches: what bare hands find is never the same twice.
/// </summary>
public static class CurioLessons
{
    /// <summary>DD1's names of the signs for an item nobody has tried here, and for one that did nothing. The first is spelled as its picture is.</summary>
    public const string Untried = "unkown", Nothing = "no_effect";

    /// <summary>Somebody tried the item there.</summary>
    /// <param name="sign">What came of it, by DD1's name of the sign. Null: nothing.</param>
    /// <returns>False if that was known.</returns>
    public static bool Learn(Estate estate, string curio, string item, string sign)
    {
        if (curio == null || item == null) return false;
        string key = Key(curio, item), seen = sign ?? Nothing;
        if (estate.CurioLessons.TryGetValue(key, out var known) && known == seen) return false;
        estate.CurioLessons[key] = seen;
        return true;
    }

    /// <summary>The sign on an item before this curio.</summary>
    public static string Sign(Estate estate, string curio, string item) =>
        estate.CurioLessons.TryGetValue(Key(curio, item), out var known) ? known : Untried;

    private static string Key(string curio, string item) => curio + "|" + item;
}
