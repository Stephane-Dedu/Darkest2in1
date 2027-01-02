using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's character sheet (shared/character, character.layout.darkest) for a DD2 hero: resolve, quirks, base stats,
/// equipment with two trinket slots, combat and camping skills, resistances, diseases. DD1's Trinket Inventory
/// (RealmInventory, opened from the estate bar) sits over its right side; trinkets are dragged between the two.
/// </summary>
internal static class HeroSheet
{
    private static readonly Vector2 O = new(144, 132);          // the sheet sits where building windows do
    /// <summary>DD1's Trinket Inventory is open (from the estate bar); it stays open from hero to hero.</summary>
    public static bool RealmOpen;

    private static Session S => Session.Current;
    private static Estate E => S.Save.Estate;
    private static Texture2D Ch(string f) => Art.Dd1("shared", "character", f);
    private static Rect At(float x, float y, float w, float h) => new(O.x + x, O.y + y, w, h);

    /// <summary>
    /// Draw the sheet. <paramref name="show"/> switches hero (previous/next among <paramref name="cycle"/>, the roster
    /// by default), <paramref name="close"/> closes it. <paramref name="readOnly"/> (in the dungeon, and for a recruit): the
    /// equipment is only shown, as DD1 doesn't reach the town's stash mid-expedition. A click on a skill adds it to what the
    /// hero brings or takes it out; <paramref name="repicked"/> hears of it, and lets the page do so where it is only shown.
    /// </summary>
    public static void Draw(HeroRecord h, Action<string> show, Action close, bool readOnly = false, IReadOnlyList<string> cycle = null, Action<HeroRecord> repicked = null)
    {
        using var skin = CampaignPanelSkin.Scope();
        _readOnly = readOnly;
        // Right-click outside closes it, as in DD1.
        if (Event.current.type == EventType.MouseDown && Event.current.button == 1) { Event.current.Use(); close(); return; }
        var win = At(0, 0, 1395, 776);
        var bg = Ch("characterpanel_bg.png");
        CampaignPanelSkin.Frame(win, bg, .30f);
        var frames = Ch("characterpanel_frames.png");
        if (frames != null)
        {
            var tint = GUI.color;
            GUI.color = new Color(.72f, .73f, .67f, .38f);
            GUI.DrawTexture(At(10, 10, 1395, 776), frames);
            // The rest of the frame only shines through; the niche and its stained glass are as bright as DD1 has them.
            GUI.color = new Color(.95f, .95f, .9f, .9f);
            GUI.DrawTextureWithTexCoords(At(24, 272, 216, 474), frames, new Rect(14 / 1395f, 40 / 776f, 216 / 1395f, 474 / 776f));
            GUI.color = tint;
        }
        // The hero stands before the glass, as large as on the road, the feet where DD1 has them (700 down). Long weapons end at the
        // panels. Without a picture of them whole their bust stands in.
        var whole = Art.Standing(h.ClassId);
        if (whole != null)
        {
            var niche = At(6, 112, 226, 650);
            GUI.BeginGroup(niche);
            GUI.DrawTexture(new Rect(121 - whole.width / 4f, 588 + (Art.UnderFeet - whole.height) / 2f, whole.width / 2f, whole.height / 2f), whole);
            GUI.EndGroup();
        }
        ExpeditionSkin.Banner(At(38, 0, 700, 104), new Color(.49f, .43f, .31f));
        CampaignPanelSkin.Section(At(230, 118, 520, 216));
        CampaignPanelSkin.Section(At(230, 348, 520, 116));
        CampaignPanelSkin.Section(At(230, 492, 520, 270));
        CampaignPanelSkin.Section(At(770, 118, 590, 216));
        CampaignPanelSkin.Section(At(770, 342, 590, 118));
        CampaignPanelSkin.Section(At(770, 470, 590, 154));
        CampaignPanelSkin.Section(At(770, 634, 590, 128));
        if (whole == null && Art.HeroFigure(h.ClassId) is { } bust) Art.DrawSprite(At(18, 250, 220, 450), bust);

        // Header: name, class, resolve (campaign status).
        Gui.Text(At(76, 8, 600, 50), h.Name, 40, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(At(76, 58, 600, 34), HamletUi.Pretty(h.ClassId) + " · " + Dd2.HeroPathBridge.Name(h.ClassId, h.PathId), 22, Gui.Dd1Class, TextAnchor.MiddleLeft);
        Gui.Text(At(67, 132, 128, 56), h.ResolveLevel.ToString(), 46, Gui.Dd1Text, TextAnchor.MiddleCenter, heading: true);
        Gui.Text(At(67, 186, 128, 24), "Resolve", 17, Gui.Dd1Class, TextAnchor.MiddleCenter);
        var thresholds = S.Campaign.HeroResolveThresholds;
        if (h.ResolveLevel + 1 < thresholds.Count)
        {
            float from = thresholds[h.ResolveLevel], to = thresholds[h.ResolveLevel + 1];
            Gui.Bar(At(75, 212, 112, 6), (h.ResolveXp - from) / Mathf.Max(1, to - from), Gui.Gold);
        }

        var (quirks, stress) = ExpeditionParty.Now(Driver.Instance?.Expedition, h);
        DrawQuirks(h, quirks);
        DrawStats(h, stress);
        bool equipmentEnabled = GUI.enabled;
        GUI.enabled = equipmentEnabled && (readOnly || (h.IsAvailable && E.Roster.Contains(h)));
        try { DrawEquipment(h); }
        finally { GUI.enabled = equipmentEnabled; }
        DrawSkills(h, pick: !readOnly || repicked != null, repicked);
        DrawResistances(h);
        DrawDiseases(h, quirks);

        // Previous / next hero, dismiss, close.
        var ids = cycle ?? E.Roster.Select(x => x.Id).ToList();
        int at = Math.Max(0, ids.ToList().IndexOf(h.Id));
        var prev = At(1162, 772 - 50, 64, 48);
        var next = At(1246, 772 - 50, 64, 48);
        if (Ch("previous_hero.png") is { } p) GUI.DrawTexture(prev, p, ScaleMode.ScaleToFit);
        if (Ch("next_hero.png") is { } n) GUI.DrawTexture(next, n, ScaleMode.ScaleToFit);
        if (ids.Count > 1 && Gui.Hotspot(prev)) show(ids[(at - 1 + ids.Count) % ids.Count]);
        if (ids.Count > 1 && Gui.Hotspot(next)) show(ids[(at + 1) % ids.Count]);

        var closeRect = At(1344 - 6, 18 - 6, 46, 46);
        var x = Art.Dd1("shared", "progression", "progression_close.png");
        if (x != null) GUI.DrawTexture(closeRect, x);
        if (Gui.Hotspot(closeRect) || (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)) { close(); return; }
        if (readOnly) return;

        var dismiss = At(20, 70, 32, 32);
        if (Ch("icon_dismiss.png") is { } d) GUI.DrawTexture(dismiss, d);
        string why = S.Hamlet.WhyCantDismiss(h);
        if (why == "LastHero") why = S.Lore?.Text("str_hero_cant_dismiss_confirm") ?? "You need at least 1 hero to venture on. This one cannot be dismissed just yet.";
        if (dismiss.Contains(Event.current.mousePosition))
            Gui.Text(At(56, 70, 380, 32), why != null ? "Cannot dismiss" : _confirmDismiss == h.Id ? "Click again to dismiss for good"
                : S.Lore?.Text("character_panel_dismiss_tt") ?? "Dismiss hero", 18, why != null ? Gui.Dim : Gui.Blood, TextAnchor.MiddleLeft);
        if (Gui.Hotspot(dismiss))
        {
            if (why != null) { _confirmDismiss = null; Gui.Announce(why); Dd1Audio.Play("/ui/shared/button_invalid"); return; }
            if (_confirmDismiss == h.Id) { if (S.Hamlet.Dismiss(h.Id)) { Ancestor.On("dismiss_hero"); Dd1Audio.Play("/ui/town/let_go"); S.Persist(); } _confirmDismiss = null; close(); return; }
            _confirmDismiss = h.Id;
            // DD1's own questions: a plain confirmation, or the warning that fewer than four heroes would remain.
            Gui.Announce(S.Hamlet.DismissLeavesTooFew(h)
                ? S.Lore?.Text("str_hero_dismiss_warning_confirm") ?? "You will no longer have 4 compatible heroes to venture on with if you dismiss this hero. Are you sure you want to dismiss this hero?"
                : S.Lore?.Text("str_hero_dismiss_confirm") ?? "This will dismiss the hero permanently. Are you sure you want to dismiss this hero?", 3.5f);
        }
    }

    private static string _confirmDismiss;
    private static bool _readOnly;

    private static void Title(float centreX, float y, string text) =>
        Gui.Text(At(centreX - 250, y - 2, 500, 36), text, 24, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);

    private static void DrawQuirks(HeroRecord h, IReadOnlyList<string> quirks)
    {
        Title(464, 128, "Quirks");
        var pos = quirks.Where(q => S.Catalog.IsPositive(q) && !S.Catalog.IsDisease(q)).ToList();
        var neg = quirks.Where(q => !S.Catalog.IsPositive(q) && !S.Catalog.IsDisease(q)).ToList();
        var lockIcon = Ch("lockquirk.png");
        for (int i = 0; i < pos.Count && i < 5; i++)
        {
            Gui.Text(At(241, 172 + i * 30, 210, 28), HamletUi.QuirkName(pos[i]), 18, Gui.Gold, TextAnchor.MiddleLeft);
            Explain(h, pos[i], At(205, 172 + i * 30, 246, 28));
            if (h.LockedQuirks.Contains(pos[i]) && lockIcon != null) GUI.DrawTexture(At(205, 172 + i * 30, 28, 28), lockIcon);
        }
        for (int i = 0; i < neg.Count && i < 5; i++)
        {
            Gui.Text(At(486, 172 + i * 30, 220, 28), HamletUi.QuirkName(neg[i]), 18, Gui.Dd1Health, TextAnchor.MiddleRight);
            Explain(h, neg[i], At(486, 172 + i * 30, 252, 28));
            if (h.LockedQuirks.Contains(neg[i]) && lockIcon != null) GUI.DrawTexture(At(710, 172 + i * 30, 28, 28), lockIcon);
        }
        if (pos.Count + neg.Count == 0) Gui.Text(At(241, 180, 465, 28), "No quirks", 18, Gui.Dim, TextAnchor.MiddleCenter);
    }

    private static void Explain(HeroRecord h, string quirk, Rect line)
    {
        if (line.Contains(Event.current.mousePosition)) HamletUi.QuirkTip(quirk, h, line);
    }

    private static void DrawStats(HeroRecord h, float stress)
    {
        Title(464, 358, "Base stats");
        if (Dd2.Dd1HeroClasses.Stats(h.ClassId) is not { } c) return;
        int armourHp = new[] { 0, 10, 20, 30, 45 }[Mathf.Clamp(h.ArmorRank, 0, 4)];
        int rank = Mathf.Clamp(h.WeaponRank, 0, 4);
        var lines = new List<(string, string)>
        {
            ("Max HP", Gui.Num(Mathf.Round(c.Get("health_max") * (1f + armourHp / 100f)), "0")),
            ("Speed", Gui.Num(c.Get("speed") + new[] { 0, 0, 1, 1, 2 }[rank], "0")),
            ("Stress", Gui.Num(stress * 10f, "0") + " / 200"),
            ("Damage", $"+{new[] { 0, 10, 15, 30, 45 }[rank]}%"),
        };
        if (At(250, 422, 220, 28).Contains(Event.current.mousePosition)) Tip("At 100 stress a hero's resolve is tested. At 200 the heart gives out.");
        for (int i = 0; i < lines.Count; i++)
        {
            var (k, v) = lines[i];
            float x = 250 + (i % 2) * 235, y = 392 + (i / 2) * 30;
            Gui.Text(At(x, y, 120, 28), k, 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
            Gui.Text(At(x + 110, y, 110, 28), v, 18, Gui.Dd1Text, TextAnchor.MiddleRight);
        }
    }

    // Equipment frames painted in characterpanel_frames (equipment_pos 141,516; equipment 107,34; trinkets 321,34).
    private static Rect WeaponCell => At(281, 600, 72, 144);
    private static Rect ArmourCell => At(372, 600, 72, 144);
    private static Rect TrinketCell(int i) => At(499 + i * 90, 600, 72, 144);

    private static void DrawEquipment(HeroRecord h)
    {
        Title(464, 504, "Equipment");
        Gui.Text(At(254, 552, 216, 28), "Weapon · Armour", 19, Gui.Dd1Class, TextAnchor.MiddleCenter);
        Gui.Text(At(488, 552, 194, 28), _readOnly ? "Equipped trinkets" : "Drag to equip", 19, Gui.Dd1Class, TextAnchor.MiddleCenter);
        string dd1Class = S.Campaign.HeroUpgrades.Dd1Class(h.ClassId);
        if (Art.Dd1("heroes", dd1Class, "icons_equip", $"eqp_weapon_{Mathf.Clamp(h.WeaponRank, 0, 4)}.png") is { } w) GUI.DrawTexture(WeaponCell, w);
        if (Art.Dd1("heroes", dd1Class, "icons_equip", $"eqp_armour_{Mathf.Clamp(h.ArmorRank, 0, 4)}.png") is { } a) GUI.DrawTexture(ArmourCell, a);
        if (WeaponCell.Contains(Event.current.mousePosition)) Tip($"Weapon rank {h.WeaponRank + 1}: {Dd2.Dd2Heroes.EquipmentText("weapon", h.WeaponRank)}");
        if (ArmourCell.Contains(Event.current.mousePosition)) Tip($"Armour rank {h.ArmorRank + 1}: {Dd2.Dd2Heroes.EquipmentText("armour", h.ArmorRank)}");

        for (int i = 0; i < 2; i++)
        {
            var r = TrinketCell(i);
            ExpeditionSkin.Slot(r, selected: Drag.Hovering<TrinketDrag>(r));
            string id = h.TrinketAt(i);
            bool hover = Drag.Hovering<TrinketDrag>(r);
            if (hover && Drag.Payload is TrinketDrag over)
                Gui.Fill(new Rect(r.x, r.yMax + 2, r.width, 4), Core.Campaign.Town.TrinketEquipment.Refusal(E, S.Catalog, over.TrinketId, over.FromHero, over.FromSlot, h, i) == null ? Gui.Gold : Gui.Blood);
            if (!_readOnly && Drag.Drop<TrinketDrag>(r, out var dropped)) { Equip(h, dropped, i); return; }
            if (id == null) continue;
            string tid = id;
            if (_readOnly)
            {
                TrinketSlot(r, tid);
                if (r.Contains(Event.current.mousePosition)) TrinketTip(tid);
                continue;
            }
            Drag.Source(r, new TrinketDrag(tid, h.Id, i), rect => TrinketSlot(rect, tid));
            if (!(Drag.Payload is TrinketDrag c && c.FromHero == h.Id && c.TrinketId == tid && c.FromSlot == i)) TrinketSlot(r, tid);
            if (r.Contains(Event.current.mousePosition) && !Drag.Active) TrinketTip(tid, "Click, or drag it to the Trinket Inventory, to unequip.", r);
            if (Gui.Hotspot(r) && !Drag.JustDropped)
            {
                if (!Core.Campaign.Town.TrinketEquipment.Unequip(E, h, i)) return;
                Dd1Audio.Play("/ui/dungeon/trink_unequip");
                S.Persist();
                return;
            }
        }
    }

    private static void Equip(HeroRecord h, TrinketDrag drag, int slot)
    {
        string refusal = Core.Campaign.Town.TrinketEquipment.Refusal(E, S.Catalog, drag.TrinketId, drag.FromHero, drag.FromSlot, h, slot);
        if (refusal != null) { Gui.Announce(refusal); return; }
        if (!Core.Campaign.Town.TrinketEquipment.Transfer(E, S.Catalog, drag.TrinketId, drag.FromHero, drag.FromSlot, h, slot)) return;
        Dd1Audio.Play("/ui/dungeon/trink_equip");
        S.Persist();
    }

    private static void DrawSkills(HeroRecord h, bool pick, Action<HeroRecord> repicked)
    {
        Title(1060, 124, "Combat skills");
        var skills = Dd2.HeroSkills.ForClass(h.ClassId);
        if (skills != null)
        {
            var kit = Dd2.HeroSkills.Loadout(h);
            if (pick) SkillPicks.Count(At(1170, 126, 170, 32), skills, kit.Count, TextAnchor.MiddleRight);
            for (int i = 0; i < skills.Count && i < 14; i++)
            {
                var s = skills[i];
                var r = At(790 + (i % 7) * 80, 172 + (i / 7) * 80, 68, 68);
                bool known = Dd2.HeroSkills.Knows(h, s), brought = known && (s.AlwaysEquipped || kit.Contains(s.Id));
                SkillPicks.Picture(r, h, s, known, brought);
                if (known) LevelMarks(r, Dd2.HeroSkills.Level(h, s));
                // The words stand beside the skills, so that the others can still be seen and clicked.
                if (r.Contains(Event.current.mousePosition))
                    Gui.Tip(SkillWords(h, s, !known ? "Learn it at the Guild" : !pick ? null : s.AlwaysEquipped ? "Always comes along" : brought ? "Click to take it out" : "Click to add it"), anchor: At(784, 118, 572, 216));
                if (pick && Gui.Hotspot(r) && SkillPicks.Click(h, s)) repicked?.Invoke(h);
            }
        }
        DrawCampingSkills(h, pick && Driver.Instance?.Expedition?.Camp == null, repicked);
    }

    /// <summary>All the class can learn. As in DD1 four of those the hero knows come along, and a click turns one on or off.</summary>
    private static void DrawCampingSkills(HeroRecord h, bool pick, Action<HeroRecord> repicked)
    {
        Title(1060, 346, "Camping skills");
        var brought = CampingKit.Brought(h);
        if (pick) SkillPicks.CampCount(At(1170, 348, 170, 32), h, TextAnchor.MiddleRight);
        var all = S.Content.Camping.ForClass(h.ClassId).OrderByDescending(h.CampingSkills.Contains).ToList();
        for (int i = 0; i < all.Count && i < 7; i++)
        {
            if (S.Content.Camping.Get(all[i]) is not { } skill) continue;
            var r = At(790 + i * 80, 386, 68, 68);
            bool known = h.CampingSkills.Contains(skill.Id), along = brought.Contains(skill.Id);
            SkillPicks.CampPicture(r, skill.Id, known, along);
            if (r.Contains(Event.current.mousePosition))
                Gui.CampSkillTip(skill, !known ? "Learn it at the Survivalist" : !pick ? null : along ? "Click to take it out" : "Click to add it", At(784, 342, 572, 118));
            if (pick && Gui.Hotspot(r) && SkillPicks.Click(h, skill)) repicked?.Invoke(h);
        }
    }

    /// <summary>The Guild's five levels as marks along the foot of a skill's picture, the reached ones in gold.</summary>
    public static void LevelMarks(Rect icon, int level)
    {
        float step = icon.width / (Core.Campaign.Town.SkillLevels.Top + 1f);
        Gui.Fill(new Rect(icon.x + 3, icon.yMax - 12, icon.width - 6, 9), new Color(0, 0, 0, .75f));
        for (int i = 0; i < Core.Campaign.Town.SkillLevels.Top; i++)
            Gui.Fill(new Rect(icon.x + step * (i + 1) - 4, icon.yMax - 10, 8, 5), i < level ? Gui.Gold : new Color(.27f, .25f, .22f));
    }

    /// <summary>A hero's skill in words: its level, what the level adds, and what DD2 says of the version they use.</summary>
    public static string SkillWords(HeroRecord hero, Dd2.HeroSkills.Skill skill, string state = null)
    {
        int level = Dd2.HeroSkills.Level(hero, skill);
        string version = Dd2.HeroPathBridge.SkillId(hero, skill.Id, level), added = Dd2.SkillTraining.Words(skill.Id, version, level);
        return Dd2.HeroSkills.Name(skill.Id) + "\n" + string.Join(" · ", new[] { level > 0 ? "Level " + level : null, state }.Where(part => part != null))
            + (added.Length > 0 ? "\n" + added : "") + "\n" + Dd2.HeroPathBridge.SkillDescription(version);
    }

    private static readonly (string Key, string Name)[] Resist =
        { ("stun", "Stun"), ("blight", "Blight"), ("bleed", "Bleed"), ("burn", "Burn"), ("disease", "Disease"), ("move", "Move"), ("debuff", "Debuff"), ("death", "Deathblow") };

    private static void DrawResistances(HeroRecord h)
    {
        Title(1060, 472, "Resistances");
        if (Dd2.Dd1HeroClasses.Stats(h.ClassId) is not { } c) return;
        for (int i = 0; i < Resist.Length; i++)
        {
            float x = 800 + (i % 2) * 260, y = 512 + (i / 2) * 28;
            Gui.Text(At(x, y, 140, 26), Resist[i].Name, 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
            float v = c.Resistances.TryGetValue(Resist[i].Key, out var r) ? r : 0f;
            Gui.Text(At(x + 140, y, 90, 26), Gui.Num(v * 100f, "0") + "%", 18, Gui.Dd1Text, TextAnchor.MiddleRight);
        }
    }

    private static void DrawDiseases(HeroRecord h, IReadOnlyList<string> quirks)
    {
        Title(1060, 636, "Diseases");
        var diseases = quirks.Where(S.Catalog.IsDisease).ToList();
        if (diseases.Count == 0) Gui.Text(At(800, 674, 330, 28), "None", 18, Gui.Dim, TextAnchor.MiddleCenter);
        for (int i = 0; i < diseases.Count && i < 3; i++)
        {
            Gui.Text(At(800, 674 + i * 28, 330, 26), HamletUi.QuirkName(diseases[i]), 18, Gui.Dd1Health, TextAnchor.MiddleLeft);
            Explain(h, diseases[i], At(800, 674 + i * 28, 330, 26));
        }
    }

    // ---- trinket art and words ----

    /// <summary>A trinket in DD1's slot: the dark ground, and the border that tells how rare it is.</summary>
    public static void TrinketSlot(Rect r, string id)
    {
        if (Art.Dd1("panels", "icons_equip", "trinket", "rarity_" + Frame(id) + ".png") is { } slot)
        {
            if (Mathf.Abs(r.height - 2f * r.width) < 2f) GUI.DrawTexture(r, slot);
            else SlicedSpriteUi.Draw(r, slot, new Rect(0, 0, slot.width, slot.height), 12, 12, 12, 12, 1f);      // the wagon's are square
        }
        TrinketIcon(r, id);
    }

    /// <summary>DD1's border for a trinket. DD2 has three steps where DD1 has five: its finest take DD1's orange one.</summary>
    private static string Frame(string id)
    {
        if (Dd2.Dd1TrinketData.Get(id) is { } memory) return memory.Look;
        return (Dd2.Dd2Catalog.Tables.Trinkets.TryGetValue(id, out var t) ? t.Rarity : null) switch
        {
            "rare" => "rare", "epic" => "very_rare", "ancestral" => "ancestral", "cultist" => "darkest_dungeon", _ => "common",
        };
    }

    public static void TrinketIcon(Rect r, string id)
    {
        if (Dd2.Dd1TrinketData.Get(id) is { } memory)
        {
            var png = Art.Dd1("panels", "icons_equip", "trinket", "inv_trinket+" + memory.Id + ".png");
            if (png != null) { GUI.DrawTexture(r, png, ScaleMode.ScaleToFit); return; }
        }
        var sprite = Dd2.ItemIcons.Get(id);
        // DD1's slots are twice as tall as wide and DD2's pictures are square: they hang in the middle.
        if (sprite != null) Art.DrawSprite(r.height > r.width ? new Rect(r.x, r.center.y - r.width / 2f, r.width, r.width) : r, sprite);
        else if (Dd2.ItemIcons.HasNone(id))   // and not one that is still being read
        {
            Gui.Fill(r, new Color(0.1f, 0.08f, 0.06f, 0.9f));
            Gui.Text(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), TrinketName(id), 14, Gui.Dd1Text, TextAnchor.MiddleCenter);
        }
    }

    public static string TrinketName(string id)
    {
        if (Dd2.Dd1TrinketData.Name(id) is { } memoryName) return memoryName;
        try
        {
            var loc = Assets.Code.Utils.Singleton<Assets.Code.Locale.Localization>.Instance;
            string name = loc?.TryGetString("item_name_" + id);
            if (!string.IsNullOrEmpty(name) && !name.StartsWith("item_name_"))
                return Core.Dd2Data.TrinketDescriptions.Plain(name);
        }
        catch (Exception) { }
        string s = id.StartsWith("trinket_") ? id.Substring(8) : id;
        return HamletUi.Pretty(s.Replace("tiered_", ""));
    }

    /// <summary>DD2's type hierarchy around the campaign's native or DD1 trinket effects.</summary>
    internal sealed class TrinketDescription
    {
        internal string Name, Rarity, Requirement, Effects, Note;
        internal Color RarityColour;
    }

    internal static TrinketDescription DescribeTrinket(string id)
    {
        if (Dd2.Dd1TrinketData.Get(id) is { } memory)
        {
            // DD1 calls these trophies; here that word belongs to what the regions' masters leave.
            return new TrinketDescription { Name = TrinketName(id), Rarity = memory.Look == "trophy" ? "Boss Relic" : Session.Current.Lore.Text("trinket_rarity_" + memory.Look) ?? HamletUi.Pretty(memory.Look),
                RarityColour = RarityColour(id),
                Requirement = memory.HeroClasses.Count == 0 ? null : string.Join(", ", memory.HeroClasses.Select(HamletUi.Pretty)) + " only",
                Effects = Dd2.Dd1TrinketData.Description(id), Note = Dd2.Dd1TrinketData.Note(id) };
        }
        var t = Dd2.Dd2Catalog.Tables.Trinkets.TryGetValue(id, out var tr) ? tr : null;
        return new TrinketDescription { Name = TrinketName(id), Rarity = t == null ? "Trinket" : HamletUi.Pretty(t.Rarity),
            RarityColour = RarityColour(id), Requirement = t?.HeroClass == null ? null : $"{HamletUi.Pretty(t.HeroClass)} only",
            Effects = Dd2.ItemText.Effects(id) };
    }

    public static void TrinketTip(string id, string hint = null, Rect? anchor = null)
    {
        var item = DescribeTrinket(id);
        Gui.EquipmentTip(item.Name, item.Rarity, item.RarityColour, item.Requirement, item.Effects, hint, anchor, item.Note);
    }

    /// <summary>DD2 rarity labels retain the installed palette; DD1 memories retain their own rarity tiers.</summary>
    /// <summary>The colour of its border, for its words.</summary>
    public static Color RarityColour(string id) => Dd1Palette.Get(Frame(id), Gui.Dd1Class);

    private static void Tip(string text) => Gui.Tip(text);
}
