using UnityEngine;

namespace DarkestDungeon3.Ui;

internal sealed partial class EmbarkUi
{
    // Only native button art is substituted; production cancellation owns cart and selection state.
    private bool ProvisionBackButton() => Gui.DdButton(new Rect(30, 1000, 300, 60), "Back to quests", size: 26);

    internal bool EscapePressed;
    private bool StepsBack => EscapePressed;
}

/// <summary>What was asked, for a test to answer.</summary>
internal static class AskBox
{
    internal static string Asked;
    internal static System.Action Yes;
    internal static void Ask(string question, string yes, string no, System.Action then) => (Asked, Yes) = (question, then);
}
