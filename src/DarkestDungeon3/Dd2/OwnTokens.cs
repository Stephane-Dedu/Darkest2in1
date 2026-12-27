using System;
using System.Collections;
using System.Collections.Generic;
using Assets.Code.Resource;
using Assets.Code.Token;
using Assets.Code.UI;
using Assets.Code.Utils;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// Pictures and sounds of the tokens the mod adds. DD2 asks its asset catalogue for them by the token's id, and takes the
/// id it shows a tip for from the name of what it gets. So each token has an address of its own in the catalogue, and this
/// provider answers there.
/// </summary>
internal sealed class OwnTokens : ResourceProviderBase
{
    private const string Here = "dd3.tokens";
    private static readonly Dictionary<string, ResourceToken> Made = new();
    private static OwnTokens _provider;

    public override string ProviderId => Here;
    public override void Provide(ProvideHandle asked)
    {
        bool known = Made.TryGetValue(asked.Location.PrimaryKey, out var token) && token != null;
        asked.Complete(token, known, known ? null : new KeyNotFoundException("No token " + asked.Location.PrimaryKey));
    }
    public override void Release(IResourceLocation location, object asset) { }   // it stays for the next question

    /// <summary>Makes the token <paramref name="id"/> look and sound like DD2's own <paramref name="like"/>, without the
    /// lasting effect that one draws around its bearer.</summary>
    internal static void Add(string id, string like)
    {
        var database = Singleton<ResourceDatabaseTokens>.Instance;
        var addresses = (IDictionary)AccessTools.Field(typeof(ResourceDatabaseAddressable<ResourceDatabaseTokens, ResourceToken>), "m_ResourceLocationDictionary").GetValue(database);
        try
        {
            if (!Made.TryGetValue(id, out var made) || made == null)
            {
                made = UnityEngine.Object.Instantiate(database.GetResource(like));
                made.name = id; made.hideFlags = HideFlags.HideAndDontSave; made.m_SpawnVfxData = new Assets.Code.Gfx.SpawnVfxData[0];
                Made[id] = made;
            }
            if (_provider == null) Addressables.ResourceManager.ResourceProviders.Add(_provider = new OwnTokens());
            addresses[id] = new ResourceLocationBase(id, "dd3/token/" + id, Here, typeof(ResourceToken));
            // DD2 gathered the texts that rise over a figure when the game started.
            if (SingletonMonoBehaviour<PopTextManager>.HasInstance() && SingletonMonoBehaviour<PopTextManager>.Instance is { } texts
                && AccessTools.Field(typeof(PopTextManager), "m_TokenIdToPrefab").GetValue(texts) is IDictionary rising && !rising.Contains(id))
                texts.AddModPrefabToken(made.PopTextPrefab != null ? made.PopTextPrefab : texts.m_TokenPopTextPrefab, id);
        }
        catch (Exception e)
        {
            // Then it is shown as the token it is like, name and all; the rules stay its own.
            addresses[id] = addresses[like];
            Plugin.Log.LogWarning("[tokens] " + id + " is shown as " + like + ": " + e);
        }
    }
}
