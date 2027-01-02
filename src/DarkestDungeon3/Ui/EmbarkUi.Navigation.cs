using System.Collections.Generic;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Expedition;
using UnityEngine;

namespace DarkestDungeon3.Ui;

internal sealed partial class EmbarkUi
{
    private QuestOffer _quest;
    private readonly ExpeditionFormation _party = new();
    private readonly Inventory _cart = new();
    private string _error;
    private bool _provisioning;
    private float _purse = -1f;   // the gold shown at the shelves, on its way to what is left
    internal bool Preview { get; set; }

    /// <summary>How one page gives way to the next. The page root turns them through black.</summary>
    internal static System.Action<System.Action> TurnPage = change => change();

    /// <summary>One question after the other, each waiting for a yes; the first no leaves the party at the shelves.</summary>
    internal static void AskInTurn(IReadOnlyList<string> questions, System.Action<string, System.Action> ask, System.Action go, int from = 0)
    {
        if (from >= questions.Count) go();
        else ask(questions[from], () => AskInTurn(questions, ask, go, from + 1));
    }

    // The visible lineup runs back-to-front, while the campaign stores front-to-back.
    private string PartyHeroAtCell(int cell) => _party[ExpeditionFormation.Places - 1 - cell];

    private bool DrawProvisioningBack()
    {
        if (ProvisionBackButton()) LeaveTheShelves();
        else if (!StepsBack) return false;
        else if (_cart.Items.Count == 0) LeaveTheShelves();
        else AskBox.Ask("Back to the quests? What you have bought goes back on its shelf.", "Yes", "No", LeaveTheShelves);   // a key is soon pressed
        return true;
    }

    // Purchases are only charged at embark, so cancelling needs no estate refund.
    private void LeaveTheShelves() => TurnPage(() =>
    {
        _cart.Items.Clear();
        _cart.Layout.Clear();
        _error = null;
        _provisioning = false;
        _purse = -1f;
    });
}
