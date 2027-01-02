using Assets.Code.Game;
using Assets.Code.Inputs;
using Assets.Code.UI.Managers;
using Assets.Code.UI.Screens;
using Assets.Code.Utils;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkestDungeon3.Ui;

/// <summary>
/// Escape in the town and on an expedition: go on, DD2's own settings, the main menu or the desktop. DD2's pause menu opened
/// behind the mod's page, where nobody could see it, and its way out of a run ends DD2's run instead of keeping the expedition.
/// In a fight, which DD2 shows itself, its menu stays.
/// </summary>
internal static class PauseMenu
{
    private enum State { Closed, Open, Settings, Leaving }

    private const float Patience = 3f, LeavingAtMost = 30f, Appear = .12f;
    private static readonly Rect First = new(710f, 392f, 500f, 72f);
    private const float Step = 92f;

    private static State _state, _before;     // and what was on screen before DD2's settings
    private static Phase _over;
    private static float _since;
    private static bool _settingsSeen;

    /// <summary>The page under it waits: nobody walks and nothing begins.</summary>
    internal static bool Up => _state is State.Open or State.Settings;

    /// <summary>DD2's settings are on screen, and the mod's page is not.</summary>
    internal static bool InSettings => _state == State.Settings;

    /// <summary>On the way to the main menu: black until DD2 is there.</summary>
    internal static bool Leaving => _state == State.Leaving;

    private static CommonUiBhv Dd2 => SingletonMonoBehaviour<CommonUiBhv>.Instance;

    /// <summary>Once per frame, before the pages are drawn.</summary>
    /// <param name="free">Nothing else on the page is closed by this key.</param>
    internal static void Update(bool free)
    {
        var driver = Driver.Instance;
        if (driver == null) return;
        float passed = Time.unscaledTime - _since;
        if (_state == State.Leaving)
        {
            bool there = GameModeMgr.CurrentMode == GameModeType.MAIN_MENU && Dd2Api.Modes?.IsChangingState() == false;
            if (there || passed > LeavingAtMost) Become(State.Closed);
            return;
        }
        if (Up && driver.Phase != _over)       // the expedition went on without asking
        {
            if (InSettings && Dd2 != null && Dd2.IsOptionsMenuActive()) Dd2.HideOptionsMenu();
            Become(State.Closed);
            return;
        }
        if (InSettings)
        {
            bool shown = Dd2 != null && Dd2.IsOptionsMenuActive();
            _settingsSeen |= shown;
            if (shown || !_settingsSeen && passed < Patience) return;
            if (!_settingsSeen) Plugin.Log.LogWarning("[pause] DD2's settings did not open");
            Become(_before);
            return;
        }
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        if (_state == State.Open) Become(State.Closed);
        else if (free && driver.CanPause)
        {
            driver.StandStill();
            Drag.Cancel();
            _over = driver.Phase;
            Become(State.Open);
        }
    }

    private static void Become(State state) => (_state, _since) = (state, Time.unscaledTime);

    /// <summary>The menu over the page. It takes every click and key, as a question does.</summary>
    internal static void Draw()
    {
        if (_state != State.Open) return;
        var e = Event.current;
        if (e.isKey) { e.Use(); return; }               // the keys are read once a frame, in Update
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((Time.unscaledTime - _since) / Appear));
        Gui.Fill(Gui.WholeWindow, new Color(0f, 0f, 0f, .68f));
        Gui.Text(new Rect(660f, 268f, 600f, 80f), "Paused", 54f, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        bool resume = Row(0, "Resume"), settings = Row(1, "Settings"), menu = Row(2, "Main menu"), quit = Row(3, "Quit to desktop");
        Gui.Text(new Rect(560f, First.y + 4f * Step + 8f, 800f, 40f), _over == Phase.Hamlet ? "Leaving saves your estate."
            : "Leaving saves the expedition. You come back to where you stand.", 22f, Gui.Dd1Text, TextAnchor.MiddleCenter);
        GUI.color = old;
        if (resume) Become(State.Closed);
        else if (settings) OpenSettings();
        else if (menu) Leave();
        else if (quit) { if (Driver.Instance.KeepBeforeLeaving()) Application.Quit(); else Become(State.Closed); }
    }

    private static bool Row(int row, string text) =>
        Gui.DdButton(new Rect(First.x, First.y + row * Step, First.width, First.height), text, enabled: true, 30f);

    private static void Leave()
    {
        var driver = Driver.Instance;
        if (driver.Phase != Phase.Hamlet) { Become(driver.LeaveForMainMenu() ? State.Leaving : State.Closed); return; }
        Become(State.Closed);               // behind the town DD2 has been in its menu all the time
        UiRoot.Turn(driver.LeaveHamlet);
    }

    /// <summary>DD2's settings in the place of the page on screen, which comes back after them.</summary>
    internal static void OpenSettings()
    {
        if (Dd2 == null) return;
        _settingsSeen = false;
        (_before, _over) = (_state, Driver.Instance.Phase);
        Become(State.Settings);
        Dd2.ShowOptionsMenu(isPrimaryPauseMenu: false);
    }

    /// <summary>DD2 hears Escape on its road and in its menu as well, which go on behind the mod's pages.</summary>
    [HarmonyPatch(typeof(CommonUiBhv), "HandleInputPauseMenu")]
    private static class NoMenuBehindOurPages
    {
        private static bool Prefix(CommonUiBhv __instance, InputActionDelegateValues values)
        {
            if ((Driver.Instance?.Phase ?? Phase.Off) is Phase.Off or Phase.Fighting) return !Leaving;
            if (!InSettings) return false;
            // One press closes the settings, as it does from DD2's own pause menu. Whatever they opened on top closes first.
            var top = SingletonMonoBehaviour<ScreenStackBhv>.Instance?.GetTopMostCloseableWithHotkeyScreen();
            if (top?.m_screenObj != null && top.m_screenObj.GetComponent<OptionsMenuUiBhv>() == null) return true;
            if (values.m_performed) __instance.HideOptionsMenu();
            return false;
        }
    }
}
