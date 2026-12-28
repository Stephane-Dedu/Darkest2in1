using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dd2Data;

namespace DarkestDungeon3.Dd2;

/// <summary>What a quirk or a disease does, told from DD2's own files, so that the Hamlet knows it before DD2 has opened its libraries.</summary>
internal static class QuirkText
{
    private static readonly Dictionary<string, QuirkWords> Known = new();
    private static object _language;
    private static bool _warned;

    /// <summary>Null while the files are still being read.</summary>
    public static QuirkWords Of(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var loc = Assets.Code.Utils.Singleton<Assets.Code.Locale.Localization>.Instance;
        object language = loc?.GetLanguage();
        if (!ReferenceEquals(_language, language)) { Known.Clear(); _language = language; }
        if (Known.TryGetValue(id, out var words)) return words;
        var files = ItemText.Files;
        if (files.Status != TaskStatus.RanToCompletion) return null;
        try { return Known[id] = QuirkWords.Of(files.Result, id, key => loc?.TryGetString(key)); }
        catch (Exception e)
        {
            if (!_warned) Plugin.Log.LogWarning("[quirks] " + id + ": " + e.Message);
            _warned = true;
            return null;
        }
    }
}
