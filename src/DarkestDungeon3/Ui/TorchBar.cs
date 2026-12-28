using System.Globalization;
using System.Text;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>DD1's torch over the dungeon (torch_layout in screen.raid.darkest): two fuses that burn from their far ends down
/// to the flame, and a flame that shrinks with every step of the light. The pointer reads what the light does; a click on
/// the torch lights a new one, with Shift it takes light away.</summary>
internal sealed class TorchBar
{
    private static readonly Vector2 Flame = new(960f, 100f);
    private static readonly Rect Handle = new(860f, 35f, 200f, 130f), Strip = new(530f, 105f, 860f, 24f);
    private const float Row = 117f, Gap = 26f, Length = 400f, Thick = 4f, NameSeconds = 3.5f, EmberSize = 30f;
    private static readonly Color32 AtFlame = new(0xff, 0x7a, 0x00, 0xff), AtEnds = new(0x5f, 0x04, 0x00, 0xff);
    private static readonly string[] Loops = { "radiant_loop", "dim_loop", "shadowy_loop", "dark_loop", "out_loop" };
    private static readonly string[] Names = { "Radiant Light", "Dim Light", "Shadowy", "Dark", "Black as Pitch" };
    private static Texture2D _fuse, _ember;

    private ExpeditionState _of;
    private float _light, _shown, _heat, _named, _effectSince;
    private string _effectFolder, _effect;

    internal bool Under(Vector2 mouse) => Handle.Contains(mouse);

    internal void Draw(ExpeditionState exp, CrawlRules rules, bool input)
    {
        if (Event.current.type == EventType.Repaint)
        {
            Watch(exp);
            Paint(exp);
        }
        if (!input) return;
        var mouse = Event.current.mousePosition;
        if (Handle.Contains(mouse) || Strip.Contains(mouse)) Gui.Tip(Meaning(exp, rules));
        bool shift = Event.current.shift, all = Event.current.control;
        if (!Gui.Hotspot(Handle)) return;
        if (shift) Driver.Instance.SnuffTorch(all); else Driver.Instance.UseTorch();
    }

    /// <summary>The fuse follows the light a little behind it, so that every step on new ground is seen burning away.</summary>
    private void Watch(ExpeditionState exp)
    {
        float now = Time.unscaledTime, passed = Time.unscaledDeltaTime, light = exp.Light;
        if (_of != exp)
        {
            (_of, _light, _shown, _heat, _effect) = (exp, light, light, 0f, null);
            _named = now + NameSeconds;
            return;
        }
        if (light != _light)
        {
            int was = CrawlRules.BandIndex(_light), step = CrawlRules.BandIndex(light);
            if (light > _light) Effect("torch", "ignite");
            else if (light <= 0f) Effect("torch", "extinguish");
            else if (step != was) Effect("torch_sparks", "sparks");
            if (step != was) _named = now + NameSeconds;
            _light = light;
        }
        bool burning = _shown > light;
        _shown = Mathf.MoveTowards(_shown, light, Darkness.Pace(light - _shown) * passed);
        _heat = Mathf.MoveTowards(_heat, burning ? 1f : 0f, passed * (burning ? 5f : 1.2f));
    }

    private void Effect(string folder, string animation) =>
        (_effectFolder, _effect, _effectSince) = (folder, animation, Time.unscaledTime);

    private void Paint(ExpeditionState exp)
    {
        _fuse ??= Fuse();
        _ember ??= Ember();
        float reach = Length * Mathf.Clamp01(_shown / 100f), now = Time.unscaledTime;
        var burnt = new Color(0f, 0f, 0f, .8f);
        Gui.Fill(new Rect(Flame.x - Gap - Length, Row, Length, Thick), burnt);
        Gui.Fill(new Rect(Flame.x + Gap, Row, Length, Thick), burnt);
        if (reach > 0f)
        {
            GUI.DrawTexture(new Rect(Flame.x + Gap, Row, reach, Thick), _fuse);
            GUI.DrawTextureWithTexCoords(new Rect(Flame.x - Gap - reach, Row, reach, Thick), _fuse, new Rect(1f, 0f, -1f, 1f));
        }
        Gui.At(Art.Overlay("torch.png"), 510f, 28f);
        if (reach > 0f && reach < Length)
        {
            // The spark that eats the fuse: a glimmer while the party stands, bright while the light goes.
            var old = GUI.color;
            float glow = (.3f + .7f * _heat) * (.75f + .25f * Mathf.PerlinNoise(now * 9f, .5f));
            GUI.color = new Color(1f, .66f, .26f, glow * old.a);
            float size = EmberSize * (.7f + .5f * _heat);
            foreach (float x in new[] { Flame.x + Gap + reach, Flame.x - Gap - reach })
                GUI.DrawTexture(new Rect(x - size / 2f, Row + Thick / 2f - size / 2f, size, size), _ember);
            GUI.color = old;
        }
        SpineGui.Play("fx", "torch_flame", Loops[CrawlRules.BandIndex(exp.Light)], now, Flame);
        if (_effect != null) SpineGui.Play("fx", _effectFolder, _effect, now - _effectSince, Flame, end: SpineEnd.Vanish);
        float named = Mathf.Clamp01((_named - now) * 2f);
        if (named <= 0f) return;
        var colour = Gui.Dd1Name;
        colour.a = named * GUI.color.a;
        ExpeditionSkin.OutlinedHeading(new Rect(760f, 204f, 400f, 32f), Name(exp.Light), 25f, colour, TextAnchor.MiddleCenter);
    }

    private static string Name(float light)
    {
        int step = CrawlRules.BandIndex(light);
        string dd1 = Session.Current?.Lore?.Text("str_darkness_title_" + step);
        return string.IsNullOrEmpty(dd1) ? Names[step] : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(dd1.ToLowerInvariant());
    }

    private static string Meaning(ExpeditionState exp, CrawlRules rules)
    {
        var band = rules.Band(exp.Light);
        var lines = new StringBuilder(Name(exp.Light)).Append("\nLight ").Append(Gui.Num(Mathf.Ceil(exp.Light), "0")).Append(" of 100");
        Line("player_scout", "Scouting", band.ScoutingIncrease);
        Line("monstersSurprised", "Monsters Surprised", band.MonstersSurprisedIncrease);
        Line("heroesSurprised", "Heroes Surprised", band.HeroesSurprisedIncrease);
        Line("stress", "Stress", band.StressDamageIncrease);
        Line("loot", "Loot", band.LootGoldIncrease);
        int torches = exp.Pack.Count(Supply.Torch);
        lines.Append(torches > 0 ? $"\nClick to light a torch ({torches} in the pack)" : "\nNo torches left");
        if (exp.Light > 0f)
            lines.Append('\n').Append(Dd1Text.Get("miscellaneous", "str_reduce_torch_tip") ?? "[SHIFT+CLICK] to reduce torch")
                .Append('\n').Append(Dd1Text.Get("miscellaneous", "str_snuff_torch_tip") ?? "[SHIFT+CTRL+CLICK] to snuff out torch");
        return lines.ToString();

        void Line(string id, string otherwise, float percent)
        {
            if (percent == 0f) return;
            lines.Append('\n').Append(Session.Current?.Lore?.Text("str_darkness_" + id) ?? otherwise)
                .Append(percent > 0f ? " +" : " ").Append(Gui.Num(percent)).Append('%');
        }
    }

    /// <summary>DD1's colours for the gauge, torch_centre to torch_ends, its last twentieth fading out.</summary>
    private static Texture2D Fuse()
    {
        const int wide = 256;
        var row = new Color32[wide];
        for (int x = 0; x < wide; x++)
        {
            float along = x / (wide - 1f);
            var colour = Color32.Lerp(AtFlame, AtEnds, along);
            colour.a = (byte)(255f * Mathf.Clamp01((1f - along) / .05f));
            row[x] = colour;
        }
        return Picture("DD3 torch fuse", wide, 1, row);
    }

    private static Texture2D Ember()
    {
        const int size = 32;
        var dots = new Color32[size * size];
        for (int i = 0; i < dots.Length; i++)
        {
            float x = (i % size + .5f) / size * 2f - 1f, y = (i / size + .5f) / size * 2f - 1f;
            float near = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            dots[i] = new Color32(255, 255, 255, (byte)(255f * near * near));
        }
        return Picture("DD3 torch ember", size, size, dots);
    }

    private static Texture2D Picture(string name, int wide, int high, Color32[] pixels)
    {
        var picture = new Texture2D(wide, high, TextureFormat.RGBA32, mipChain: false)
        {
            name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        picture.SetPixels32(pixels);
        picture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return picture;
    }
}
