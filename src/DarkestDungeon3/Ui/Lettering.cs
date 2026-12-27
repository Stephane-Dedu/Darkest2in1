using System;
using System.IO;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The letters of the mod's own pages: DD1's headings and the open letters DD1 writes its texts in, made into two fonts by
/// tools/artkit/letters.py and kept among the painted packs. Where that file is missing, or the engine does not take it,
/// the pages are written in DD2's.
/// </summary>
internal static class Lettering
{
    // Only these fonts have this letter, a small box in a place one and a half times as wide as the font is high.
    private const char Mark = '\uE0DD';
    private const float MarkWidth = 1.5f;

    private static Font _heading, _body;
    private static bool _asked;

    internal static Font Of(bool heading)
    {
        if (!_asked)
        {
            _asked = true;
            try { Load(Path.Combine(ExpeditionViewStage.PaintedRoot, "letters.bundle")); }
            catch (Exception e) { Plugin.Log.LogWarning("[letters] " + e.Message + "; DD2's own are used"); }
        }
        return heading ? _heading : _body;
    }

    private static void Load(string path)
    {
        if (!File.Exists(path)) return;
        // Should the engine die of this file, the note stays behind and the next start leaves the file alone.
        string note = Path.Combine(Session.SaveDir, "letters.trying");
        if (File.Exists(note)) throw new InvalidOperationException($"the last start ended while opening {path} (delete {note} to try again)");
        File.WriteAllText(note, path);
        try { Open(path); }
        finally { File.Delete(note); }
    }

    private static void Open(string path)
    {
        var bundle = AssetBundle.LoadFromFile(path);
        if (bundle == null) throw new InvalidOperationException("the engine does not open " + path);
        Font heading = null, body = null;
        foreach (var font in bundle.LoadAllAssets<Font>())
            if (font.name == "heading") heading = font;
            else if (font.name == "body") body = font;
        if (!Writes(heading) || !Writes(body)) throw new InvalidOperationException("the engine does not write with " + path);
        (_heading, _body) = (heading, body);
        Plugin.Log.LogInfo("[letters] headings and texts in DD1's letters");
    }

    /// <summary>Whether what this font writes comes from the file, not from some font of the system in its place.</summary>
    private static bool Writes(Font font)
    {
        const int size = 40;
        if (font == null || !font.HasCharacter(Mark)) return false;
        font.RequestCharactersInTexture("A" + Mark, size);
        return font.GetCharacterInfo(Mark, out var mark, size) && Mathf.Abs(mark.advance - MarkWidth * size) < 2f
            && font.GetCharacterInfo('A', out var letter, size) && letter.glyphHeight > size / 3;
    }
}
