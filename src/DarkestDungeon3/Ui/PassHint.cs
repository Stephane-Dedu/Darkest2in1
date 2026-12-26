using System.Reflection; // woven
using Assets.Code.Combat; // woven
using Assets.Code.UI; // woven
using Assets.Code.Utils; // woven
using DarkestDungeon3.Dd2; // woven
using HarmonyLib; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Ui;

internal static class PassHint
{
    private static readonly FieldInfo PassButton = AccessTools.Field(typeof(SkillSelectionBhv), "m_passButtonBhv");
    private static readonly Vector3[] Corners = new Vector3[4];
    private static SkillSelectionBhv _bar;
    private static float _lookAgain;

    internal static void Draw()
    {
        if (Event.current.type != EventType.Repaint || !Dd2Combat.InFight || Dd2Combat.CoverAlpha > 0.05f) return;
        var combat = SingletonMonoBehaviour<CombatBhv>.Instance;
        if (combat == null || !combat.IsBattleRunning || combat.CurrentBattleState != BattleState.IN_TURN_SELECT)
            return;
        if (_bar == null)
        {
            if (Time.unscaledTime < _lookAgain) return;
            _lookAgain = Time.unscaledTime + 1f;
            _bar = Object.FindObjectOfType<SkillSelectionBhv>();
            if (_bar == null) return;
        }
        if (!(PassButton?.GetValue(_bar)is SkillButtonBhv { isActiveAndEnabled: not false,
            transform: RectTransform place } pass) || pass.GetComponentInChildren<HoldToActionBhv>() == null)
            return;
        var componentsInParent = pass.GetComponentsInParent<CanvasGroup>();
        for (int i = 0; i < componentsInParent.Length; i++) if (componentsInParent[i].alpha < 0.9f) return;
        var canvas = pass.GetComponentInParent<Canvas>();
        canvas = canvas != null ? canvas.rootCanvas : null;
        var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        place.GetWorldCorners(Corners);
        var low = RectTransformUtility.WorldToScreenPoint(cam, Corners[0]);
        var high = RectTransformUtility.WorldToScreenPoint(cam, Corners[2]);
        if (!(high.x - low.x < 8f) && !(low.y < 0f) && !(high.x > (float)Screen.width))
        {
            var under = Gui.FromScreen(new Vector2((low.x + high.x) / 2f, (float)Screen.height - low.y));
            Gui.Text(new Rect(under.x - 90f, under.y + 2f, 180f, 26f), "Hold to pass", 18f, Gui.Dim,
                TextAnchor.UpperCenter);
        }
    }
}
