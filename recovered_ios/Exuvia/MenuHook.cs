using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using static UnityEngine.UI.MenuButton;
using static UnityEngine.UI.PauseMenuButton;

namespace Exuvia;

internal static class MenuHook
{
        internal sealed class RowActions
        {
                internal Action Submit;

                internal Action Cancel;

                internal Func<MoveDirection, bool> Move;

                internal bool DeselectOnSubmit;
        }

        private const float CheckEvery = 0.5f;

        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static bool Enabled = true;

        private static readonly Dictionary<Selectable, RowActions> rowActions = new Dictionary<Selectable, RowActions>();

        private static Action<Selectable> open;

        private static Selectable pauseButton;

        private static MenuButton mainButton;

        private static bool pausePatched;

        internal const PauseButtonType UnknownType = (PauseButtonType)99;

        private static MethodInfo playSubmitSound;

        private static float nextCheck;

        private static GUIStyle overlayStyle;

        private static FieldInfo uiInstance;

        // [mobile] keep retrying the game-style button: the first try can happen
        // before the game has built its menus
        private static float pauseRetryAt;

        private static float mainRetryAt;

        // [iOS r5] the r4 floating button is removed for good: its builder called
        // AddComponent<Text>(), which throws NullReferenceException on the iOS Unity
        // runtime (every other component worked; the game's own texts are cloned, not
        // created), and each failed retry LEAKED a half-built black box stuck at the
        // center of the screen. The pause-menu and main-menu «Skins» buttons are the
        // only entry points now, so they are re-asserted hard every tick.
        private static bool floatCleaned;

        private static int pauseAdds;

        private static int mainAdds;

        private static bool pauseWasShown;

        private static int pauseVerifies;

        private static float warnPauseAt;

        private static float warnMainAt;

        private static float warnUiAt;

        private static MenuScreen fallbackPauseScreen;

        private static float pauseScanAt;

        private static bool pauseDumpTold;

        private static float pauseDiagAt;

        private static MethodInfo uiGetter;

        private static bool uiProbed;

        private static bool uiScanTold;

        private static float uiNextScan;

        internal static void Register(Selectable button, RowActions actions)
        {
                PatchPause();
                rowActions[button] = actions;
        }

        internal static void Unregister(Selectable button)
        {
                rowActions.Remove(button);
        }

        internal static void Tick(Action<Selectable> onOpen)
        {
                open = onOpen;
                if (!Enabled)
                {
                        return;
                }
                float unscaledTime = Time.unscaledTime;
                if (unscaledTime < nextCheck)
                {
                        return;
                }
                nextCheck = unscaledTime + 0.5f;
                CleanFloatLeftovers();
                UIManager val = Ui();
                if ((UnityEngine.Object)(object)val == null)
                {
                        // [iOS r5] no more silence: if the pause button ever stops
                        // re-appearing, the log now says exactly why
                        if (Plugin.Mobile && unscaledTime >= warnUiAt)
                        {
                                warnUiAt = unscaledTime + 10f;
                                Plugin.Log.LogInfo("Exuvia [mobile]: no UIManager yet - the pause-menu «Skins» button is waiting for the game UI.");
                        }
                        return;
                }
                bool flag = PauseShown(val);
                if (flag && !pauseWasShown)
                {
                        OnPauseOpened(val, unscaledTime);
                }
                pauseWasShown = flag;
                if ((object)pauseButton != null && pauseButton == null)
                {
                        rowActions.Remove(pauseButton);
                        pauseButton = null;
                }
                if ((UnityEngine.Object)(object)pauseButton == null && unscaledTime >= pauseRetryAt)
                {
                        // [iOS r5] the game replaces its UI between scenes; whenever the
                        // pause screen exists and our button does not, add it again
                        pauseRetryAt = unscaledTime + 2f;
                        try
                        {
                                pauseButton = AddToPause(val, pauseAdds == 0);
                        }
                        catch (Exception ex)
                        {
                                WarnPause("add failed", ex, unscaledTime);
                        }
                        if ((UnityEngine.Object)(object)pauseButton == null && (UnityEngine.Object)(object)PauseScreen(val, activeOnly: false) != null)
                        {
                                WarnPause("add returned no button", null, unscaledTime);
                        }
                }
                if ((UnityEngine.Object)(object)pauseButton != null && flag && !pauseButton.gameObject.activeSelf)
                {
                        try
                        {
                                pauseButton.gameObject.SetActive(true);
                        }
                        catch (Exception)
                        {
                        }
                }
                if (MainMenuShown(val))
                {
                        if (mainButton != null && (UnityEngine.Object)(object)mainButton == null)
                        {
                                mainButton = null;
                        }
                        if ((UnityEngine.Object)(object)mainButton == null && unscaledTime >= mainRetryAt)
                        {
                                mainRetryAt = unscaledTime + 2f;
                                try
                                {
                                        mainButton = AddToMain(val);
                                }
                                catch (Exception ex2)
                                {
                                        WarnMain(ex2, unscaledTime);
                                }
                        }
                }
                if (!((UnityEngine.Object)(object)mainButton != null))
                {
                        return;
                }
                try
                {
                        LinkMain(val);
                }
                catch (Exception)
                {
                }
        }

        internal static void DrawOverlay(bool windowOpen)
        {
                if (!Enabled || windowOpen || open == null)
                {
                        return;
                }
                UIManager val = Ui();
                bool flag = false;
                if ((UnityEngine.Object)(object)val != null)
                {
                        flag = ((UnityEngine.Object)(object)pauseButton == null && PauseShown(val)) || ((UnityEngine.Object)(object)mainButton == null && MainMenuShown(val));
                }
                else if (Plugin.Mobile && Time.timeScale == 0f)
                {
                        // [mobile] UIManager unreachable: still offer the window while the game is paused
                        flag = true;
                }
                if (flag)
                {
                        if (overlayStyle == null)
                        {
                                overlayStyle = new GUIStyle(GUI.skin.button);
                                overlayStyle.fontSize = 20;
                        }
                        float num = (float)Screen.height / 1080f;
                        Matrix4x4 matrix = GUI.matrix;
                        GUI.matrix = Matrix4x4.Scale(new Vector3(num, num, 1f));
                        if (GUI.Button(new Rect(((float)Screen.width / num - 170f) / 2f, 20f, 170f, 44f), Label(), overlayStyle))
                        {
                                open(null);
                        }
                        GUI.matrix = matrix;
                }
        }

        internal static string Label()
        {
                return L.T("Скины", "Skins");
        }

        // ---------- [iOS r5] pause-menu entry maintenance ----------

        // [iOS r5] the r4 build leaked one half-built black box at screen center per
        // second while its floating button kept failing; sweep any leftovers once
        private static void CleanFloatLeftovers()
        {
                if (floatCleaned)
                {
                        return;
                }
                floatCleaned = true;
                try
                {
                        UnityEngine.Object[] array = Resources.FindObjectsOfTypeAll(typeof(Canvas));
                        int num = 0;
                        UnityEngine.Object[] array2 = array;
                        for (int i = 0; i < array2.Length; i++)
                        {
                                Canvas canvas = array2[i] as Canvas;
                                if (canvas == null || !(canvas.name == "Exuvia Skins Button"))
                                {
                                        continue;
                                }
                                try
                                {
                                        UnityEngine.Object.Destroy(((Component)(object)canvas).gameObject);
                                        num++;
                                }
                                catch (Exception)
                                {
                                }
                        }
                        if (num > 0)
                        {
                                Plugin.Log.LogInfo("Exuvia [mobile]: removed " + num + " leftover black box(es) of the r4 floating button.");
                        }
                }
                catch (Exception)
                {
                }
        }

        // [iOS r5] resolves the pause-menu screen to use: the UIManager's own field
        // first, then any live in-scene MenuScreen named like a pause menu (the game
        // can replace its whole UI between scenes, which is exactly what made the r3/
        // r4 button vanish after loading into the game)
        internal static MenuScreen PauseScreen(UIManager ui, bool activeOnly)
        {
                MenuScreen fieldScreen = null;
                try
                {
                        if ((UnityEngine.Object)(object)ui != null)
                        {
                                fieldScreen = ui.pauseMenuScreen;
                        }
                }
                catch (Exception)
                {
                        fieldScreen = null;
                }
                // 1) an ACTIVE pause screen always wins - the game can keep the old
                // field screen alive while showing a different, newer instance
                if (ScreenAlive(fieldScreen) && ScreenActive(fieldScreen))
                {
                        return fieldScreen;
                }
                if (ScreenAlive(fallbackPauseScreen) && ScreenActive(fallbackPauseScreen))
                {
                        return fallbackPauseScreen;
                }
                // 2) look for an active pause screen we have not met yet (throttled)
                if (Time.unscaledTime >= pauseScanAt)
                {
                        pauseScanAt = Time.unscaledTime + (Plugin.Mobile ? 5f : 2f);
                        MenuScreen menuScreen = ScanPauseScreens(fieldScreen);
                        if (ScreenAlive(menuScreen))
                        {
                                fallbackPauseScreen = menuScreen;
                                if (ScreenActive(menuScreen))
                                {
                                        return menuScreen;
                                }
                        }
                }
                // 3) nothing is active: "is the pause menu shown" callers get null,
                //    "where do I add the button" callers get the best inactive screen
                if (activeOnly)
                {
                        return null;
                }
                if (ScreenAlive(fieldScreen))
                {
                        return fieldScreen;
                }
                return (ScreenAlive(fallbackPauseScreen) ? fallbackPauseScreen : null);
        }

        private static MenuScreen ScanPauseScreens(MenuScreen known)
        {
                try
                {
                        UnityEngine.Object[] array = Resources.FindObjectsOfTypeAll(typeof(MenuScreen));
                        MenuScreen menuScreen = null;
                        UnityEngine.Object[] array2 = array;
                        for (int i = 0; i < array2.Length; i++)
                        {
                                MenuScreen menuScreen2 = (object)array2[i] as MenuScreen;
                                if (menuScreen2 == null || (UnityEngine.Object)(object)menuScreen2 == null || ReferenceEquals(menuScreen2, known))
                                {
                                        continue;
                                }
                                GameObject gameObject;
                                try
                                {
                                        gameObject = ((Component)(object)menuScreen2).gameObject;
                                }
                                catch (Exception)
                                {
                                        continue;
                                }
                                if (gameObject == null || !gameObject.scene.IsValid())
                                {
                                        // prefab assets, not live menus
                                        continue;
                                }
                                if (gameObject.name == null || gameObject.name.IndexOf("Pause", StringComparison.OrdinalIgnoreCase) < 0)
                                {
                                        continue;
                                }
                                if (((Component)(object)menuScreen2).GetComponent<MenuButtonList>() == null)
                                {
                                        continue;
                                }
                                if (gameObject.activeInHierarchy)
                                {
                                        return menuScreen2;
                                }
                                if (menuScreen == null)
                                {
                                        menuScreen = menuScreen2;
                                }
                        }
                        return menuScreen;
                }
                catch (Exception)
                {
                        return null;
                }
        }

        private static bool ScreenAlive(MenuScreen screen)
        {
                return screen != null && (UnityEngine.Object)(object)screen != null;
        }

        private static bool ScreenActive(MenuScreen screen)
        {
                try
                {
                        return ((Component)(object)screen).gameObject.activeInHierarchy;
                }
                catch (Exception)
                {
                        return false;
                }
        }

        // [iOS r5] fires the moment the pause menu opens: verifies (and if needed
        // re-creates) the Skins button in the screen that is actually on display
        private static void OnPauseOpened(UIManager ui, float now)
        {
                try
                {
                        MenuScreen menuScreen = PauseScreen(ui, activeOnly: true);
                        if ((UnityEngine.Object)(object)menuScreen == null)
                        {
                                return;
                        }
                        bool flag = false;
                        try
                        {
                                flag = (UnityEngine.Object)(object)pauseButton != null && ((Component)(object)pauseButton).transform.IsChildOf(((Component)(object)menuScreen).transform);
                        }
                        catch (Exception)
                        {
                                flag = false;
                        }
                        if (!flag)
                        {
                                // the button is missing, destroyed, or lives in another
                                // (replaced) pause-menu instance: (re)create it right now
                                if ((object)pauseButton != null)
                                {
                                        try
                                        {
                                                rowActions.Remove(pauseButton);
                                                UnityEngine.Object.Destroy(pauseButton.gameObject);
                                        }
                                        catch (Exception)
                                        {
                                        }
                                        pauseButton = null;
                                }
                                try
                                {
                                        pauseButton = AddToPause(ui, pauseAdds == 0);
                                }
                                catch (Exception ex)
                                {
                                        WarnPause("add on pause-open failed", ex, now);
                                }
                        }
                        if ((UnityEngine.Object)(object)pauseButton != null)
                        {
                                try
                                {
                                        if (!pauseButton.gameObject.activeSelf)
                                        {
                                                pauseButton.gameObject.SetActive(true);
                                        }
                                        ForceLayout(((Component)(object)pauseButton).transform.parent);
                                }
                                catch (Exception)
                                {
                                }
                                if (pauseVerifies < 4)
                                {
                                        pauseVerifies++;
                                        Plugin.Log.LogInfo("Exuvia [mobile]: pause menu open - «Skins» button " + Describe(pauseButton) + ".");
                                }
                        }
                        else if (now >= warnPauseAt)
                        {
                                WarnPause("still missing in the open pause menu", null, now);
                        }
                }
                catch (Exception)
                {
                }
        }

        private static string Describe(Selectable s)
        {
                try
                {
                        Transform transform = ((Component)(object)s).transform;
                        RectTransform rectTransform = transform as RectTransform;
                        string text = ((transform.parent != null) ? transform.parent.name : "?");
                        return "at sibling " + transform.GetSiblingIndex() + " under " + text + ", pos=" + ((rectTransform != null) ? rectTransform.anchoredPosition.ToString("F0") : "?") + ", active=" + s.gameObject.activeInHierarchy + ", interactable=" + s.interactable;
                }
                catch (Exception)
                {
                        return "(state unknown)";
                }
        }

        private static void ForceLayout(Transform container)
        {
                try
                {
                        if (container != null)
                        {
                                LayoutRebuilder.ForceRebuildLayoutImmediate(container as RectTransform);
                        }
                }
                catch (Exception)
                {
                }
        }

        // [iOS r5] verbose diagnostics of a failing add are throttled so a
        // permanently failing scene cannot spam the log every 2 s
        private static void DiagThrottled(bool allowed, string text)
        {
                if (!allowed || Time.unscaledTime < pauseDiagAt)
                {
                        return;
                }
                pauseDiagAt = Time.unscaledTime + 10f;
                Plugin.Log.LogInfo(text);
        }
        private static void WarnPause(string what, Exception ex, float now)
        {
                if (now < warnPauseAt)
                {
                        return;
                }
                warnPauseAt = now + 10f;
                Plugin.Log.LogWarning("Exuvia [mobile]: pause-menu «Skins» button " + what + ((ex != null) ? (": " + ex.GetType().Name + ": " + ex.Message) : " (its screen has no usable button list)") + " - retrying every 2 s.");
        }

        private static void WarnMain(Exception ex, float now)
        {
                if (now < warnMainAt)
                {
                        return;
                }
                warnMainAt = now + 10f;
                Plugin.Log.LogWarning("Exuvia [mobile]: main-menu «Skins» button failed to add: " + ex.GetType().Name + ": " + ex.Message + " - retrying every 2 s.");
        }

        // [iOS r4] engine-native tap path: EventTrigger runs through the game's own
        // EventSystem and needs no Harmony patch (which iPhone may not allow)
        internal static void WireTap(Selectable s, Action onTap, string what)
        {
                if (s == null)
                {
                        return;
                }
                WireTap(((Component)(object)s).transform, onTap, what);
        }

        internal static void WireTap(Transform tapTarget, Action onTap, string what)
        {
                try
                {
                        if (tapTarget == null || onTap == null)
                        {
                                return;
                        }
                        EventTrigger eventTrigger = tapTarget.GetComponent<EventTrigger>();
                        if (eventTrigger == null)
                        {
                                eventTrigger = tapTarget.gameObject.AddComponent<EventTrigger>();
                        }
                        if (eventTrigger.triggers == null)
                        {
                                eventTrigger.triggers = new List<EventTrigger.Entry>();
                        }
                        EventTrigger.Entry entry = new EventTrigger.Entry();
                        entry.eventID = EventTriggerType.PointerClick;
                        entry.callback = new EventTrigger.TriggerEvent();
                        entry.callback.AddListener(delegate(BaseEventData data)
                        {
                                try
                                {
                                        onTap();
                                }
                                catch (Exception ex)
                                {
                                        Plugin.Log.LogWarning("Exuvia [mobile]: tap on '" + what + "': " + ex.Message);
                                }
                        });
                        eventTrigger.triggers.Add(entry);
                }
                catch (Exception ex2)
                {
                        Plugin.Log.LogWarning("Exuvia [mobile]: tap wiring for '" + what + "' failed: " + ex2.Message);
                }
        }

        private static UIManager ScanForUi()
        {
                UnityEngine.Object[] array = null;
                try
                {
                        array = UnityEngine.Object.FindObjectsByType(typeof(UIManager), FindObjectsInactive.Include, FindObjectsSortMode.None);
                }
                catch (Exception)
                {
                }
                if (array == null || array.Length == 0)
                {
                        try
                        {
                                array = UnityEngine.Object.FindObjectsOfType(typeof(UIManager));
                        }
                        catch (Exception)
                        {
                        }
                }
                UIManager uIManager = PickUi(array, liveOnly: true);
                if (uIManager != null)
                {
                        return uIManager;
                }
                if (array != null && array.Length != 0)
                {
                        return PickUi(array, liveOnly: false);
                }
                try
                {
                        array = Resources.FindObjectsOfTypeAll(typeof(UIManager));
                }
                catch (Exception)
                {
                }
                return PickUi(array, liveOnly: false);
        }

        private static UIManager PickUi(UnityEngine.Object[] found, bool liveOnly)
        {
                if (found == null)
                {
                        return null;
                }
                for (int i = 0; i < found.Length; i++)
                {
                        object obj = found[i];
                        if (!(obj is UIManager))
                        {
                                continue;
                        }
                        UIManager uIManager = (UIManager)obj;
                        if (uIManager == null || (UnityEngine.Object)(object)uIManager == null)
                        {
                                continue;
                        }
                        if (liveOnly)
                        {
                                try
                                {
                                        if (!((Component)(object)uIManager).gameObject.activeInHierarchy)
                                        {
                                                continue;
                                        }
                                }
                                catch (Exception)
                                {
                                }
                        }
                        return uIManager;
                }
                return null;
        }

        internal static UIManager Ui()
        {
                try
                {
                        if (!uiProbed)
                        {
                                uiProbed = true;
                                Type type = typeof(UIManager);
                                uiInstance = type.GetField("_instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                                if (uiInstance == null)
                                {
                                        // [mobile] the iOS build may spell the singleton differently
                                        string[] array = new string[5] { "instance", "Instance", "s_instance", "s_Instance", "UI" };
                                        foreach (string name in array)
                                        {
                                                uiInstance = type.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                                                if (uiInstance != null)
                                                {
                                                        break;
                                                }
                                        }
                                }
                                if (uiInstance == null)
                                {
                                        FieldInfo[] fields = type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                                        foreach (FieldInfo fieldInfo in fields)
                                        {
                                                if (fieldInfo.FieldType == typeof(UIManager))
                                                {
                                                        uiInstance = fieldInfo;
                                                        break;
                                                }
                                        }
                                }
                                PropertyInfo[] properties = type.GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                                foreach (PropertyInfo propertyInfo in properties)
                                {
                                        if (propertyInfo.PropertyType == typeof(UIManager) && propertyInfo.GetGetMethod(nonPublic: true) != null)
                                        {
                                                uiGetter = propertyInfo.GetGetMethod(nonPublic: true);
                                                break;
                                        }
                                }
                                if (Plugin.Mobile)
                                {
                                        Plugin.Log.LogInfo("Exuvia [mobile]: UIManager singleton: " + ((uiInstance != null) ? ("static field " + uiInstance.Name) : ((uiGetter != null) ? ("static property " + uiGetter.Name) : "not found by name, will scan the scene")) + ".");
                                }
                        }
                        UIManager uIManager = null;
                        if (uiInstance != null)
                        {
                                UIManager uIManager2 = uiInstance.GetValue(null) as UIManager;
                                // [iOS r5] the game can leave the singleton holding a
                                // destroyed wrapper after a scene change; returning that
                                // wrapper silently killed every pause-button retry
                                if (uIManager2 != null && (UnityEngine.Object)(object)uIManager2 != null)
                                {
                                        uIManager = uIManager2;
                                }
                        }
                        if (uIManager == null && uiGetter != null)
                        {
                                UIManager uIManager3 = uiGetter.Invoke(null, null) as UIManager;
                                if (uIManager3 != null && (UnityEngine.Object)(object)uIManager3 != null)
                                {
                                        uIManager = uIManager3;
                                }
                        }
                        if (uIManager != null)
                        {
                                if (UiActive(uIManager))
                                {
                                        return uIManager;
                                }
                                // alive but inactive: the game may have several UIManagers
                                // (one per scene); prefer an active one from the scene
                                float unscaledTime2 = Time.unscaledTime;
                                if (unscaledTime2 >= uiNextScan)
                                {
                                        uiNextScan = unscaledTime2 + (Plugin.Mobile ? 5f : 1.5f);
                                        UIManager uIManager4 = ScanForUi();
                                        if (uIManager4 != null && (UnityEngine.Object)(object)uIManager4 != null && UiActive(uIManager4) && !ReferenceEquals(uIManager4, uIManager))
                                        {
                                                return uIManager4;
                                        }
                                }
                                return uIManager;
                        }
                        float unscaledTime = Time.unscaledTime;
                        if (unscaledTime >= uiNextScan)
                        {
                                uiNextScan = unscaledTime + (Plugin.Mobile ? 5f : 1.5f);
                                UIManager uIManager2 = ScanForUi();
                                if (uIManager2 != null)
                                {
                                        if (!uiScanTold)
                                        {
                                                uiScanTold = true;
                                                Plugin.Log.LogInfo("Exuvia [mobile]: UIManager taken by scene scan (the singleton field was missing or empty).");
                                        }
                                        return uIManager2;
                                }
                        }
                        return null;
                }
                catch (Exception)
                {
                        return null;
                }
        }

        private static bool UiActive(UIManager ui)
        {
                try
                {
                        return ((Component)(object)ui).gameObject.activeInHierarchy;
                }
                catch (Exception)
                {
                        return false;
                }
        }

        private static bool PauseShown(UIManager ui)
        {
                // [iOS r5] also sees pause screens the UIManager field does not point at
                return (UnityEngine.Object)(object)PauseScreen(ui, activeOnly: true) != null;
        }

        private static bool MainMenuShown(UIManager ui)
        {
                if (ui.mainMenuScreen != null && ui.mainMenuScreen.gameObject.activeInHierarchy && ui.mainMenuScreen.alpha > 0.5f)
                {
                        return (UnityEngine.Object)(object)ui.mainMenuButtons != null;
                }
                return false;
        }

        private static Selectable AddToPause(UIManager ui, bool verbose)
        {
                MenuScreen pauseMenuScreen = PauseScreen(ui, activeOnly: false);
                if ((UnityEngine.Object)(object)pauseMenuScreen == null)
                {
                        return null;
                }
                MenuButtonList val = ((Component)(object)pauseMenuScreen).GetComponent<MenuButtonList>();
                if ((UnityEngine.Object)(object)val == null)
                {
                        val = ((Component)(object)pauseMenuScreen).GetComponentInChildren<MenuButtonList>(includeInactive: true);
                }
                if ((UnityEngine.Object)(object)val == null)
                {
                        DiagThrottled(verbose, "Exuvia: в меню паузы нет списка кнопок (MenuButtonList).");
                        return null;
                }
                FieldInfo field = typeof(MenuButtonList).GetField("entries", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                Type nestedType = typeof(MenuButtonList).GetNestedType("Entry", BindingFlags.Public | BindingFlags.NonPublic);
                FieldInfo fieldInfo = ((nestedType != null) ? nestedType.GetField("selectable", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null);
                Array array = ((field != null) ? (field.GetValue(val) as Array) : null);
                if (array == null || fieldInfo == null || array.Length == 0)
                {
                        DiagThrottled(verbose, "Exuvia: список кнопок меню паузы пуст или устроен иначе.");
                        return null;
                }
                List<Selectable> list = new List<Selectable>();
                foreach (object item in array)
                {
                        Selectable selectable = ((item != null) ? (fieldInfo.GetValue(item) as Selectable) : null);
                        if (selectable != null)
                        {
                                list.Add(selectable);
                        }
                }
                if (list.Count == 0)
                {
                        return null;
                }
                Selectable selectable2 = list[list.Count - 1];
                Selectable selectable3 = null;
                int num = list.Count - 2;
                while (num >= 0 && selectable3 == null)
                {
                        if (list[num] is PauseMenuButton || list[num] is MenuButton)
                        {
                                selectable3 = list[num];
                        }
                        num--;
                }
                if (selectable3 == null && (selectable2 is PauseMenuButton || selectable2 is MenuButton))
                {
                        selectable3 = selectable2;
                }
                if (selectable3 == null)
                {
                        DiagThrottled(verbose, "Exuvia: в меню паузы нет кнопки-образца (виды кнопок: " + Kinds(list) + ").");
                        return null;
                }
                if (verbose && !pauseDumpTold)
                {
                        pauseDumpTold = true;
                        Dump("устройство меню паузы", ((Component)(object)pauseMenuScreen).transform, selectable3.transform);
                }
                Selectable selectable4 = CloneBefore(selectable3, selectable2, (list.Count > 1) ? list[list.Count - 2] : null, list);
                if (selectable4 == null)
                {
                        DiagThrottled(verbose, "Exuvia: копия кнопки меню паузы не получилась (образец: " + selectable3.name + ").");
                        return null;
                }
                object obj = Activator.CreateInstance(nestedType, nonPublic: true);
                fieldInfo.SetValue(obj, selectable4);
                CopyEntryExtras(nestedType, array, fieldInfo, selectable3, obj, selectable4);
                Array array2 = Array.CreateInstance(nestedType, array.Length + 1);
                int num2 = array.Length - 1;
                int i = 0;
                int num3 = 0;
                for (; i < array2.Length; i++)
                {
                        if (i == num2)
                        {
                                array2.SetValue(obj, i);
                        }
                        else
                        {
                                array2.SetValue(array.GetValue(num3++), i);
                        }
                }
                field.SetValue(val, array2);
                FieldInfo field2 = typeof(MenuButtonList).GetField("isDirty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field2 != null)
                {
                        field2.SetValue(val, true);
                }
                try
                {
                        if (((Component)(object)val).gameObject.activeInHierarchy)
                        {
                                val.SetupActive();
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: меню паузы не пересобралось сразу: " + ex.Message);
                }
                pauseAdds++;
                ForceLayout(selectable4.transform.parent);
                if (pauseAdds <= 2)
                {
                        Dump("устройство меню паузы (после добавления)", ((Component)(object)pauseMenuScreen).transform, selectable4.transform);
                }
                Plugin.Log.LogInfo("Exuvia [mobile]: «Skins» button added to the pause menu (#" + pauseAdds + ", menu " + (((Component)(object)pauseMenuScreen).gameObject.activeInHierarchy ? "open" : "closed") + ", образец: " + selectable3.name + ", перед: " + selectable2.name + ") - " + Describe(selectable4) + ".");
                return selectable4;
        }

        private static void CopyEntryExtras(Type entryType, Array entries, FieldInfo selField, Selectable donor, object entry, Selectable made)
        {
                try
                {
                        object obj = null;
                        foreach (object entry2 in entries)
                        {
                                if (entry2 != null && selField.GetValue(entry2) == donor)
                                {
                                        obj = entry2;
                                }
                        }
                        if (obj == null)
                        {
                                return;
                        }
                        FieldInfo field = entryType.GetField("alsoAffectParent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (field != null)
                        {
                                field.SetValue(entry, field.GetValue(obj));
                        }
                        FieldInfo field2 = entryType.GetField("group", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (field2 != null && field2.GetValue(obj) as CanvasGroup != null)
                        {
                                CanvasGroup componentInParent = made.GetComponentInParent<CanvasGroup>();
                                if (componentInParent != null && componentInParent.transform.IsChildOf(made.transform.parent))
                                {
                                        field2.SetValue(entry, componentInParent);
                                }
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: свойства пункта меню не перенеслись: " + ex.Message);
                }
        }

        internal static void Dump(string what, Transform root, Transform donor)
        {
                try
                {
                        StringBuilder stringBuilder = new StringBuilder("Exuvia: " + what + ":");
                        DumpNode(root, 0, stringBuilder, donor);
                        Plugin.Log.LogInfo(stringBuilder.ToString());
                }
                catch (Exception)
                {
                }
        }

        private static void DumpNode(Transform node, int depth, StringBuilder builder, Transform donor)
        {
                if (depth > 6)
                {
                        return;
                }
                builder.Append('\n').Append(new string(' ', depth * 2)).Append(node.name);
                RectTransform rectTransform = node as RectTransform;
                if (rectTransform != null)
                {
                        builder.Append(" pos=").Append(rectTransform.anchoredPosition.ToString("F0")).Append(" size=")
                                .Append(rectTransform.rect.size.ToString("F0"));
                }
                if (!node.gameObject.activeSelf)
                {
                        builder.Append(" (выкл)");
                }
                List<string> list = new List<string>();
                Component[] components = node.GetComponents<Component>();
                foreach (Component component in components)
                {
                        if (component != null && !(component is Transform) && !(component is CanvasRenderer))
                        {
                                list.Add(component.GetType().Name);
                        }
                }
                if (list.Count > 0)
                {
                        builder.Append(" [").Append(string.Join(",", list.ToArray())).Append("]");
                }
                if (!(node.GetComponent<Selectable>() != null) || (!(donor == null) && (!(node != donor) || donor.IsChildOf(node))))
                {
                        for (int j = 0; j < node.childCount; j++)
                        {
                                DumpNode(node.GetChild(j), depth + 1, builder, donor);
                        }
                }
        }

        private static string Kinds(List<Selectable> list)
        {
                List<string> list2 = new List<string>();
                foreach (Selectable item in list)
                {
                        list2.Add(item.name + ":" + item.GetType().Name);
                }
                return string.Join(", ", list2.ToArray());
        }

        internal static void PatchPause()
        {
                if (!pausePatched)
                {
                        pausePatched = true;
                        Harmony harmony = new Harmony("sova.exuvia.menu");
                        playSubmitSound = typeof(MenuSelectable).GetMethod("PlaySubmitSound", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        TryPatch(harmony, typeof(PauseMenuButton).GetMethod("OnSubmit", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), typeof(MenuHook).GetMethod("PauseSubmit", BindingFlags.Static | BindingFlags.NonPublic), "нажатие");
                        TryPatch(harmony, typeof(PauseMenuButton).GetMethod("OnCancel", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), typeof(MenuHook).GetMethod("PauseCancel", BindingFlags.Static | BindingFlags.NonPublic), "отмена");
                        TryPatch(harmony, typeof(Selectable).GetMethod("OnMove", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), typeof(MenuHook).GetMethod("AnyMove", BindingFlags.Static | BindingFlags.NonPublic), "стрелки");
                }
        }

        private static void TryPatch(Harmony harmony, MethodInfo target, MethodInfo prefix, string what)
        {
                try
                {
                        if (target == null || prefix == null)
                        {
                                throw new Exception("метод не найден");
                        }
                        harmony.Patch(target, new HarmonyMethod(prefix));
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: перехват кнопок меню (" + what + ") не поставился: " + ex.Message);
                }
        }

        private static bool PauseSubmit(PauseMenuButton __instance)
        {
                if (!rowActions.TryGetValue((Selectable)(object)__instance, out var value))
                {
                        return true;
                }
                try
                {
                        if (!((Selectable)(object)__instance).interactable)
                        {
                                return false;
                        }
                        if (__instance.flashEffect != null)
                        {
                                __instance.flashEffect.ResetTrigger("Flash");
                                __instance.flashEffect.SetTrigger("Flash");
                        }
                        if (value.DeselectOnSubmit)
                        {
                                ((MenuSelectable)__instance).ForceDeselect();
                        }
                        if (playSubmitSound != null)
                        {
                                playSubmitSound.Invoke(__instance, null);
                        }
                        if (value.Submit != null)
                        {
                                value.Submit();
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: нажатие кнопки меню: " + ex.Message);
                }
                return false;
        }

        private static bool PauseCancel(PauseMenuButton __instance)
        {
                if (!rowActions.TryGetValue((Selectable)(object)__instance, out var value) || value.Cancel == null)
                {
                        return true;
                }
                try
                {
                        value.Cancel();
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: отмена в меню: " + ex.Message);
                }
                return false;
        }

        private static bool AnyMove(Selectable __instance, AxisEventData eventData)
        {
                if (rowActions.Count == 0 || eventData == null)
                {
                        return true;
                }
                if (!rowActions.TryGetValue(__instance, out var value) || value.Move == null)
                {
                        return true;
                }
                try
                {
                        return !value.Move(eventData.moveDir);
                }
                catch (Exception)
                {
                        return true;
                }
        }

        private static MenuButton AddToMain(UIManager ui)
        {
                MainMenuOptions mainMenuButtons = ui.mainMenuButtons;
                if ((UnityEngine.Object)(object)mainMenuButtons == null || (UnityEngine.Object)(object)mainMenuButtons.quitButton == null)
                {
                        return null;
                }
                MenuButton val = (((UnityEngine.Object)(object)mainMenuButtons.optionsButton != null) ? mainMenuButtons.optionsButton : mainMenuButtons.startButton);
                if ((UnityEngine.Object)(object)val == null)
                {
                        return null;
                }
                Selectable selectOnUp = ((Selectable)(object)mainMenuButtons.quitButton).navigation.selectOnUp;
                Selectable selectable = CloneBefore((Selectable)(object)val, (Selectable)(object)mainMenuButtons.quitButton, (selectOnUp != null) ? selectOnUp : ((Selectable)(object)val));
                MenuButton val2 = (MenuButton)(object)((selectable is MenuButton) ? selectable : null);
                if ((UnityEngine.Object)(object)val2 == null)
                {
                        return null;
                }
                mainAdds++;
                Plugin.Log.LogInfo("Exuvia [mobile]: «Skins» button added to the main menu (#" + mainAdds + ", above Quit) - " + Describe((Selectable)(object)val2) + ".");
                return val2;
        }

        private static void LinkMain(UIManager ui)
        {
                MainMenuOptions mainMenuButtons = ui.mainMenuButtons;
                if ((UnityEngine.Object)(object)mainMenuButtons == null || (UnityEngine.Object)(object)mainMenuButtons.quitButton == null || (UnityEngine.Object)(object)mainButton == null || !MainMenuShown(ui))
                {
                        return;
                }
                MenuButton quitButton = mainMenuButtons.quitButton;
                Navigation navigation = ((Selectable)(object)quitButton).navigation;
                if (!(navigation.selectOnUp == (UnityEngine.Object)(object)mainButton))
                {
                        Selectable selectOnUp = navigation.selectOnUp;
                        Navigation navigation2 = ((Selectable)(object)mainButton).navigation;
                        navigation2.mode = Navigation.Mode.Explicit;
                        navigation2.selectOnUp = selectOnUp;
                        navigation2.selectOnDown = (Selectable)(object)quitButton;
                        ((Selectable)(object)mainButton).navigation = navigation2;
                        if (selectOnUp != null && selectOnUp != (UnityEngine.Object)(object)mainButton)
                        {
                                Navigation navigation3 = selectOnUp.navigation;
                                navigation3.selectOnDown = (Selectable)(object)mainButton;
                                selectOnUp.navigation = navigation3;
                        }
                        navigation.selectOnUp = (Selectable)(object)mainButton;
                        ((Selectable)(object)quitButton).navigation = navigation;
                }
        }

        private static Selectable CloneBefore(Selectable donor, Selectable next, Selectable prev)
        {
                return CloneBefore(donor, next, prev, null);
        }

        private static Selectable CloneBefore(Selectable donor, Selectable next, Selectable prev, List<Selectable> centred)
        {
                Transform transform = CommonParent(donor.transform, next.transform);
                if (transform == null)
                {
                        return null;
                }
                Transform transform2 = ChildUnder(transform, donor.transform);
                Transform transform3 = ChildUnder(transform, next.transform);
                Transform transform4 = ((prev != null) ? ChildUnder(transform, prev.transform) : null);
                if (transform2 == null || transform3 == null || transform2 == transform)
                {
                        return null;
                }
                GameObject gameObject = UnityEngine.Object.Instantiate(transform2.gameObject, transform);
                gameObject.name = "Exuvia Skins Button";
                Selectable selectable = (Selectable)gameObject.GetComponentInChildren(donor.GetType(), includeInactive: true);
                if (selectable == null)
                {
                        UnityEngine.Object.Destroy(gameObject);
                        return null;
                }
                EventTrigger[] componentsInChildren = gameObject.GetComponentsInChildren<EventTrigger>(includeInactive: true);
                foreach (EventTrigger eventTrigger in componentsInChildren)
                {
                        if (eventTrigger.triggers != null)
                        {
                                eventTrigger.triggers.RemoveAll((EventTrigger.Entry e) => e == null || e.eventID == EventTriggerType.Submit || e.eventID == EventTriggerType.PointerClick);
                        }
                }
                AutoLocalizeTextUI[] componentsInChildren2 = gameObject.GetComponentsInChildren<AutoLocalizeTextUI>(includeInactive: true);
                for (int i = 0; i < componentsInChildren2.Length; i++)
                {
                        UnityEngine.Object.DestroyImmediate((UnityEngine.Object)(object)componentsInChildren2[i]);
                }
                MenuButtonListCondition[] componentsInChildren3 = gameObject.GetComponentsInChildren<MenuButtonListCondition>(includeInactive: true);
                for (int i = 0; i < componentsInChildren3.Length; i++)
                {
                        UnityEngine.Object.DestroyImmediate((UnityEngine.Object)(object)componentsInChildren3[i]);
                }
                MenuButton asMenu = (MenuButton)(object)((selectable is MenuButton) ? selectable : null);
                PauseMenuButton val = (PauseMenuButton)(object)((selectable is PauseMenuButton) ? selectable : null);
                if ((UnityEngine.Object)(object)asMenu != null)
                {
                        if (asMenu.OnSubmitPressed == null)
                        {
                                asMenu.OnSubmitPressed = new UnityEvent();
                        }
                        for (int j = 0; j < asMenu.OnSubmitPressed.GetPersistentEventCount(); j++)
                        {
                                asMenu.OnSubmitPressed.SetPersistentListenerState(j, UnityEventCallState.Off);
                        }
                        asMenu.OnSubmitPressed.RemoveAllListeners();
                        asMenu.OnSubmitPressed.AddListener(delegate
                        {
                                if (open != null)
                                {
                                        open((Selectable)(object)asMenu);
                                }
                        });
                        asMenu.buttonType = (MenuButtonType)0;
                        if (Plugin.Mobile)
                        {
                                // [iOS r4] the OnSubmit Harmony patch may have no hook point on
                                // iPhone: a plain EventTrigger tap opens the window too
                                WireTap((Selectable)(object)asMenu, delegate
                                {
                                        if (open != null)
                                        {
                                                open((Selectable)(object)asMenu);
                                        }
                                }, "main menu Skins");
                        }
                }
                else
                {
                        if (!((UnityEngine.Object)(object)val != null))
                        {
                                UnityEngine.Object.Destroy(gameObject);
                                return null;
                        }
                        val.pauseButtonType = (PauseButtonType)99;
                        Selectable self = (Selectable)(object)val;
                        Register((Selectable)(object)val, new RowActions
                        {
                                Submit = delegate
                                {
                                        if (open != null)
                                        {
                                                open(self);
                                        }
                                },
                                DeselectOnSubmit = true
                        });
                        if (Plugin.Mobile)
                        {
                                // [iOS r4] same engine-native tap path for the pause button
                                WireTap(self, delegate
                                {
                                        if (open != null)
                                        {
                                                open(self);
                                        }
                                }, "pause Skins");
                        }
                }
                selectable.interactable = true;
                Text text = null;
                Text[] componentsInChildren4 = gameObject.GetComponentsInChildren<Text>(includeInactive: true);
                foreach (Text text2 in componentsInChildren4)
                {
                        if (text == null || text2.fontSize > text.fontSize)
                        {
                                text = text2;
                        }
                }
                if (text != null)
                {
                        text.text = Label();
                }
                gameObject.transform.SetSiblingIndex(transform3.GetSiblingIndex());
                if (transform.GetComponent<LayoutGroup>() == null)
                {
                        RectTransform rectTransform = transform3 as RectTransform;
                        RectTransform rectTransform2 = gameObject.transform as RectTransform;
                        RectTransform rectTransform3 = transform4 as RectTransform;
                        if (rectTransform != null && rectTransform2 != null)
                        {
                                Vector2 vector = ((rectTransform3 != null && rectTransform3 != rectTransform) ? (rectTransform.anchoredPosition - rectTransform3.anchoredPosition) : new Vector2(0f, 0f - rectTransform.rect.height));
                                if (vector.sqrMagnitude < 1f)
                                {
                                        vector = new Vector2(0f, 0f - Mathf.Max(40f, rectTransform.rect.height));
                                }
                                rectTransform2.anchorMin = rectTransform.anchorMin;
                                rectTransform2.anchorMax = rectTransform.anchorMax;
                                rectTransform2.pivot = rectTransform.pivot;
                                rectTransform2.anchoredPosition = rectTransform.anchoredPosition;
                                rectTransform.anchoredPosition += vector;
                                if (centred != null)
                                {
                                        HashSet<Transform> hashSet = new HashSet<Transform>();
                                        Vector2 vector2 = vector * 0.5f;
                                        foreach (Selectable item in centred)
                                        {
                                                RectTransform rectTransform4 = ((item != null) ? (ChildUnder(transform, item.transform) as RectTransform) : null);
                                                if (rectTransform4 != null && hashSet.Add(rectTransform4))
                                                {
                                                        rectTransform4.anchoredPosition -= vector2;
                                                }
                                        }
                                        if (hashSet.Add(rectTransform2))
                                        {
                                                rectTransform2.anchoredPosition -= vector2;
                                        }
                                }
                        }
                }
                gameObject.SetActive(value: true);
                return selectable;
        }

        private static Transform CommonParent(Transform a, Transform b)
        {
                if (a == b)
                {
                        return a.parent;
                }
                Transform parent = a.parent;
                while (parent != null)
                {
                        if (b.IsChildOf(parent))
                        {
                                return parent;
                        }
                        parent = parent.parent;
                }
                return null;
        }

        private static Transform ChildUnder(Transform container, Transform node)
        {
                Transform transform = node;
                while (transform != null && transform.parent != container)
                {
                        transform = transform.parent;
                }
                return transform;
        }
}
