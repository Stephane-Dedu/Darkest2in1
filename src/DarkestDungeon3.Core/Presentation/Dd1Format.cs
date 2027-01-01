using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// DD1 keeps its sentences as printf formats with colour marks: %d and %.0f take the next number, %s the next word, %% is
/// a percent sign, and {colour_start|...} and {colour_end} are for its own text drawing.
/// </summary>
public static class Dd1Format
{
    private static readonly Regex Marks = new(@"\{[^}]*\}"), Places = new(@"%%|%\+?(?:\.\d)?([dfs])");

    private static readonly Regex Start = new(@"\{colour_start\|([^}]*)\}"), Gaps = new(@"[ \t]*\r?\n[ \t]*");

    /// <summary>DD1's colour marks as the page's own.</summary>
    /// <param name="hex">A DD1 colour's name as rrggbb, or null for the text's own colour.</param>
    public static string Coloured(string text, Func<string, string> hex)
    {
        if (text == null) return null;
        int open = 0;
        var said = Regex.Replace(Gaps.Replace(text, "\n"), @"\{[^}]*\}", mark =>
        {
            var start = Start.Match(mark.Value);
            if (start.Success) { open++; return $"<color=#{hex(start.Groups[1].Value) ?? "ffffff"}>"; }
            if (mark.Value != "{colour_end}" || open == 0) return "";
            open--;
            return "</color>";
        });
        for (; open > 0; open--) said += "</color>";
        return said.Trim();
    }

    public static string Fill(string format, params object[] values)
    {
        if (format == null) return null;
        int next = 0;
        return Places.Replace(Marks.Replace(format, ""), place =>
        {
            if (place.Value == "%%") return "%";
            if (next >= values.Length) return "";
            object value = values[next++];
            if (place.Groups[1].Value == "s" || value is string) return Convert.ToString(value, CultureInfo.InvariantCulture);
            double number = Math.Round(Convert.ToDouble(value, CultureInfo.InvariantCulture), MidpointRounding.AwayFromZero);
            return (place.Value.StartsWith("%+") && number >= 0 ? "+" : "") + number.ToString("0", CultureInfo.InvariantCulture);
        });
    }
}
