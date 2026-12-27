using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Library;
using Assets.Code.Resource;
using Assets.Code.Skill;
using Assets.Code.Unlock;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>Private test hero using an owned Crusader resource and independent class/stat entries.</summary>
internal static class SoulsHeroClasses
{
    private static ResourceActor _resource;
    private static readonly List<ResourceSkillBase> OwnedSkills=new();
    private static Sprite _portrait;
    internal static string Folder => Path.Combine(Plugin.HeroModelPath?.Value ?? "",ExperimentalHeroes.Vilhelm);
    internal static string ModelPath => Path.Combine(Folder,"sir_vilhelm.gltf");
    internal static readonly bool Checking = Environment.GetCommandLineArgs().Contains("-dd3-vilhelm-check");
    internal static bool Available => (Plugin.VilhelmHero?.Value == true || Checking) && File.Exists(ModelPath);
    internal static bool IsVilhelm(ActorBhv actor) => actor != null
        && Dd2Api.Actor(actor.GetActorGuid())?.ActorDataId == ExperimentalHeroes.Vilhelm;
    internal static ResourceActor Resource(string id) => id == ExperimentalHeroes.Vilhelm ? _resource : null;

    internal static IEnumerable<string> BorrowedSkills =>
        VilhelmKit.Skills.SelectMany(skill => new string[] { skill.Donor, skill.Donor + "_u" }).Distinct();

    private static readonly Dictionary<ResourceActor.PortraitIconType,Sprite> Portraits=new(), Trimmed=new();

    /// <summary>His portrait without the empty margins DD2's sheets have: our own pages fill their frames with the figure.</summary>
    internal static Sprite Figure(ResourceActor.PortraitIconType type)
    {
        if (Trimmed.TryGetValue(type,out var known) && known!=null) return known;
        var whole=Portrait(type);
        if (whole==null || !Portraits.ContainsKey(type) || !whole.texture.isReadable) return whole;
        var picture=whole.texture;
        var pixels=picture.GetPixels32();
        int left=picture.width, right=-1, low=picture.height, high=-1;
        for (int y=0;y<picture.height;y++)
            for (int x=0;x<picture.width;x++)
                if (pixels[y*picture.width+x].a>8)
                {
                    left=Math.Min(left,x); right=Math.Max(right,x); low=Math.Min(low,y); high=Math.Max(high,y);
                }
        if (right<left) return whole;
        return Trimmed[type]=Sprite.Create(picture,new Rect(left,low,right-left+1,high-low+1),new Vector2(.5f,.5f),100);
    }

    /// <summary>One of the pictures DD2 shows of a hero, cut from his own painted model (<c>tools/artkit/portraits.py</c>).
    /// Without his pack all of them are the plain one that came with the model.</summary>
    internal static Sprite Portrait(ResourceActor.PortraitIconType type=ResourceActor.PortraitIconType.Color)
    {
        if (Portraits.TryGetValue(type,out var known) && known!=null) return known;
        string file=Path.Combine(ExpeditionViewStage.PaintedRoot,"sir_vilhelm","portrait."+type switch
        {
            ResourceActor.PortraitIconType.TurnOrder => "turn", ResourceActor.PortraitIconType.CombatBar => "bar",
            ResourceActor.PortraitIconType.BlackAndWhite => "bw", ResourceActor.PortraitIconType.Map => "map",
            ResourceActor.PortraitIconType.Story => "story", _ => "color",
        }+".png");
        try
        {
            if (PackFiles.Exists(file))
            {
                var picture=new Texture2D(2,2,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp, hideFlags=HideFlags.HideAndDontSave };
                if (picture.LoadImage(PackFiles.ReadAllBytes(file),false)) return Portraits[type]=Whole(picture);
                UnityEngine.Object.Destroy(picture);
            }
        }
        catch (Exception e) { Plugin.Log.LogWarning("[vilhelm] portrait "+type+": "+e.Message); }
        if (_portrait!=null) return Portraits[type]=_portrait;
        var plain=Art.Png(Path.Combine(Folder,"portrait.png"));
        if (plain==null) return ActorResources.Get(ExperimentalHeroes.VilhelmDonor)?.GetPortraitIconByType(ResourceActor.PortraitIconType.Color);
        return Portraits[type]=_portrait=Whole(plain);
    }

    private static Sprite Whole(Texture2D picture) =>
        Sprite.Create(picture,new Rect(0,0,picture.width,picture.height),new Vector2(.5f,.5f),100);

    private static readonly Dictionary<string,Sprite> Icons=new();

    /// <summary>The picture of one of his skills, or null when the mod's folder has none.</summary>
    internal static Sprite Icon(VilhelmKit.Skill skill)
    {
        if (Icons.TryGetValue(skill.Key,out var known) && known!=null) return known;
        var texture=Art.Own("vilhelm."+skill.Key);
        return Icons[skill.Key]=texture==null ? null : Whole(texture);
    }

    internal static bool TryRegister()
    {
        // The option controls new invitations. Existing visitors still need their
        // class and model when the owner later switches invitations off.
        if (!File.Exists(ModelPath)) return false;
        var classes = SingletonMonoBehaviour<Library<string,ActorDataClass>>.Instance;
        if (classes == null) return false;
        if (_resource != null && classes.GetHasLibraryKey(ExperimentalHeroes.Vilhelm)) return true;
        var database = Singleton<ResourceDatabaseActors>.Instance;
        var field = AccessTools.Field(typeof(ResourceDatabaseAddressable<ResourceDatabaseActors,ResourceActor>),"m_ResourceLocationDictionary");
        if (database == null || field?.GetValue(database) is not IDictionary locations
            || !locations.Contains(ExperimentalHeroes.VilhelmDonor)) return false;
        var donor = database.GetResource(ExperimentalHeroes.VilhelmDonor);
        if (donor == null) return false;
        ResourceActor clone=null;
        var kit=new List<ResourceSkillBase>();
        try
        {
            AddRules(); OwnTokens.Add(VilhelmKit.Sigil,"unchecked_power"); MakeSkills(kit);
            var stats = new ActorDataStats(ExperimentalHeroes.Vilhelm,Dd1SkillData.Text<ActorDataStats>(ExperimentalHeroes.VilhelmDonor));
            stats.Init(ExperimentalHeroes.Vilhelm);
            SingletonMonoBehaviour<Library<string,ActorDataStats>>.Instance.AddLibraryElement(stats,overrideCSV:true);
            var classText=string.Join("\n",Dd1SkillData.Text<ActorDataClass>(ExperimentalHeroes.VilhelmDonor)
                .Replace("\r","").Split('\n').Where(l => !l.StartsWith("skill_sets,",StringComparison.Ordinal)));
            var actorClass = new ActorDataClass(ExperimentalHeroes.Vilhelm,classText,0);
            actorClass.Init(ExperimentalHeroes.Vilhelm); actorClass.PostInit();
            classes.AddLibraryElement(actorClass,overrideCSV:true);
            clone = UnityEngine.Object.Instantiate(donor);
            clone.name = ExperimentalHeroes.Vilhelm;
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.m_StartingCombatSkills = donor.m_StartingCombatSkills.Where(s => s != null
                && (s.GetSkillId().Contains("_move") || s.GetSkillId().Contains("_pass"))).Concat(kit.Where(s => !s.name.EndsWith("_u",StringComparison.Ordinal))).ToList();
            clone.m_AdditionalCombatSkills = kit.Where(s => s.name.EndsWith("_u",StringComparison.Ordinal)).ToList();
            foreach (var (place,type) in new[] { ("m_TurnOrderIcon",ResourceActor.PortraitIconType.TurnOrder),
                ("m_CombatBarPortrait",ResourceActor.PortraitIconType.CombatBar), ("m_BWPortrait",ResourceActor.PortraitIconType.BlackAndWhite),
                ("m_ColorPortrait",ResourceActor.PortraitIconType.Color), ("m_MapPortrait",ResourceActor.PortraitIconType.Map),
                ("m_StoryPortrait",ResourceActor.PortraitIconType.Story) })
                if (Portrait(type) is { } portrait) AccessTools.Field(typeof(ResourceActor),place)?.SetValue(clone,portrait);
            if (_resource!=null) UnityEngine.Object.Destroy(_resource);
            foreach (var old in OwnedSkills) if (old!=null) UnityEngine.Object.Destroy(old);
            OwnedSkills.Clear(); OwnedSkills.AddRange(kit); _resource=clone;
            locations[ExperimentalHeroes.Vilhelm] = locations[ExperimentalHeroes.VilhelmDonor];
            ExportedHeroes.Prepare();
            Plugin.Log.LogInfo("[vilhelm] independent test class registered; owned Crusader combat kit, private DS3 rig/animations");
            return true;
        }
        catch (Exception e)
        {
            if (clone!=null) UnityEngine.Object.Destroy(clone);
            foreach (var skill in kit) if (skill!=null) UnityEngine.Object.Destroy(skill);
            Plugin.Log.LogError("[vilhelm] class registration: "+e); return false;
        }
    }

    /// <summary>His skills and all they need, in DD2's rules.</summary>
    internal static void AddRules()
    {
        foreach (var (kind,id,text) in VilhelmKit.Rules) OwnRules.Add(kind,id,text);
        foreach (var skill in VilhelmKit.Skills)
        {
            OwnRules.Add("Unlock",skill.Id+"_u","m_RequirementIds,"+skill.Id+",\nm_CostId,hero_skill_upgrade,\n");
            foreach (bool mastered in new[] { false,true })
            {
                string source=skill.Donor+(mastered ? "_u" : ""), id=skill.Id+(mastered ? "_u" : "");
                string text=Dd1SkillData.Text<ActorDataSkill>(source);
                if (text.Length==0) throw new InvalidOperationException("Missing native skill "+source);
                string stats=VilhelmKit.StatsText(Dd1SkillData.Text<ActorDataStats>(source),skill,mastered);
                if (stats.Length>0) OwnRules.Add("ActorDataStats",id,stats);
                string effects=VilhelmKit.EffectsText(Core.Dd2Data.OpenStuns.Rewrite(Dd1SkillData.Text<ActorDataEffects>(source)),skill,mastered);
                if (effects.Length>0) OwnRules.Add("ActorDataEffects",id,effects);
                OwnRules.Add("ActorDataSkill",id,VilhelmKit.SkillText(text,skill,mastered));
            }
        }
    }

    /// <summary>The camera, the moments and the picture of every skill, taken from the donor's.</summary>
    private static void MakeSkills(List<ResourceSkillBase> made)
    {
        foreach (var skill in VilhelmKit.Skills) foreach (string rank in new[] { "","_u" })
        {
            var resource=Singleton<ResourceDatabaseSkills>.Instance.GetResource(skill.Donor+rank);
            if (resource==null) throw new InvalidOperationException("Missing native skill "+skill.Donor+rank);
            var copy=UnityEngine.Object.Instantiate(resource); copy.name=skill.Id+rank; copy.hideFlags=HideFlags.HideAndDontSave;
            AccessTools.Field(typeof(ResourceSkillBase),"m_DataSkillIdOverride")?.SetValue(copy,null);
            AccessTools.Field(typeof(ResourceSkillBase),"m_SelectSkillIdOverride")?.SetValue(copy,skill.Donor);
            if (Icon(skill) is { } picture) copy.m_SkillSprite=picture;
            made.Add(copy);
        }
    }
}

/// <summary>His own words on DD2's pages and tips, found where DD2 finds its own, so that it fills in their colours.</summary>
[HarmonyPatch(typeof(Assets.Code.Locale.Localization),nameof(Assets.Code.Locale.Localization.GetLocalizedStrings))]
internal static class SoulsHeroWords
{
    private static readonly Dictionary<string,IReadOnlyList<string>> Own =
        VilhelmKit.Words.ToDictionary(w => w.Key,w => (IReadOnlyList<string>)new[] { w.Value });
    private static bool Prefix(string key,ref IReadOnlyList<string> __result)
    {
        if (key==null || !Own.TryGetValue(key,out var words)) return true;
        __result=words; return false;
    }
}
