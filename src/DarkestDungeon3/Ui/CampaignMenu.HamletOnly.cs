using System.Collections.Generic;
using Assets.Code.UI.Screens;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DarkestDungeon3.Ui;

/// <summary>The build in which only the Hamlet is played (<see cref="Edition"/>): DD2's menu keeps its settings, profile, films, notes and the way out, but what leads to its
/// own campaigns is put away. "The Hamlet" stands in its place, and is the button DD2 itself goes to first.</summary>
internal sealed partial class CampaignMenu
{
    // Confessions with its second page, Kingdoms, and the other side of the menu, where DD2's own mods have campaigns and saves of theirs.
    private static readonly string[] OwnCampaigns =
    {
        "m_confessionsContainer", "m_confessionsPrevButton", "m_continueButton", "m_newGameButton", "m_kingdomsMainMenuButton", "m_modsToggle", "m_modOpen", "m_modInitialContainer",
        "m_modConfessionContainer", "m_modContinueButton", "m_modNewGameButton", "m_modKingdomsButton", "m_importSaveButton",
    };

    private readonly List<GameObject> _putAway = new();

    private void PutDd2sCampaignsAway()
    {
        _putAway.Clear();
        foreach (string name in OwnCampaigns)
            if (Part(name) is { } part) _putAway.Add(part);
        // DD2 goes to this one by itself: after the opening, on the way back from a page, and when a key is pressed with nothing chosen.
        AccessTools.Field(typeof(MainMenuUiScreenBhv), "m_confessionsButton")?.SetValue(_screen, _entry.gameObject);
        if (Part("m_selectOnEmptyFallback") is { } nothing) nothing.GetComponent<SelectOnEmptyFallbackBhv>()?.SetGameObjectToAutoSelect(_entry.gameObject);
        _entry.navigation = new Navigation { mode = Navigation.Mode.Automatic };
        KeepAway();
        Plugin.Log.LogInfo($"[campaign menu] the Hamlet only: {_putAway.Count} of {OwnCampaigns.Length} parts of DD2's menu are put away");
    }

    /// <summary>DD2 brings them back whenever it thinks of it: a profile that changes, a campaign that could go on.</summary>
    private void KeepAway()
    {
        foreach (var part in _putAway)
            if (part != null && part.activeSelf) part.SetActive(false);
    }

    private GameObject Part(string field) => AccessTools.Field(typeof(MainMenuUiScreenBhv), field)?.GetValue(_screen) switch
    {
        GameObject part when part != null => part,
        Component part when part != null => part.gameObject,
        _ => null,
    };
}
