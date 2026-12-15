using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GlobalEnums;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UnityEngine.UI.PauseMenuButton;

namespace Exuvia;

internal static class SkinScreen
{
        private enum Ctx
        {
                None,
                Pause,
                Main
        }

        private const int VisibleRows = 6;

        private const float RowHeight = 66f;

        private const float TitleScale = 1.25f;

        private const float InfoScale = 0.62f;

        private const float DotsScale = 0.7f;

        private const float InfoWidth = 1000f;

        private const float InfoHeight = 96f;

        private const float DotsHeight = 22f;

        private const float OffAlpha = 0.45f;

        private const string OnColor = "#A9F2B4";

        private const float MarkScale = 0.72f;

        private const int InfoChars = 135;

        private const string BadColor = "#FF9C85";

        private const float StatusSeconds = 8f;

        private const float PreviewSize = 300f;

        private const float PreviewX = 640f;

        private const float PreviewY = 30f;

        private const float BusyLimit = 6f;

        private static Menu menu;

        private static MonoBehaviour host;

        private static GameObject root;

        private static MenuScreen screen;

        // [iOS r5] the pause-menu screen the skins screen was opened from; resolved
        // through MenuHook so a replaced/renamed pause screen still works
        private static MenuScreen pauseScreen;

        private static readonly List<PauseMenuButton> rows = new List<PauseMenuButton>();

        private static readonly List<Text> rowLabels = new List<Text>();

        private static PauseMenuButton backRow;

        private static Text title;

        private static Text dotsTop;

        private static Text dotsBottom;

        private static Text info;

        private static RawImage preview;

        private static readonly Dictionary<Text, string> shown = new Dictionary<Text, string>();

        private static Color baseColor = Color.white;

        private static Ctx ctx = Ctx.None;

        private static bool open;

        private static bool busy;

        private static bool broken;

        private static bool dumped;

        private static float busyUntil;

        private static Selectable returnTo;

        private static MainMenuState stateAtOpen;

        private static int offset;

        private static int activeRows = -1;

        private static float nextRefresh;

        private static float lostSince;

        private static float statusUntil;

        private static string lastStatus = "";

        private static int lastItem = -2;

        private static Selectable lastRow;

        private static InputHandler pauseHeld;

        private static int releaseAtFrame = -1;

        internal static bool IsOpen
        {
                get
                {
                        if (!open)
                        {
                                return busy;
                        }
                        return true;
                }
        }

        private static void Build(UIManager ui)
        {
                MenuScreen pauseMenuScreen = MenuHook.PauseScreen(ui, activeOnly: false);
                if ((UnityEngine.Object)(object)pauseMenuScreen == null)
                {
                        throw new Exception("нет экрана паузы");
                }
                GameObject gameObject = new GameObject("Exuvia.Holder");
                gameObject.SetActive(value: false);
                gameObject.transform.SetParent(((Component)(object)pauseMenuScreen).transform.parent, worldPositionStays: false);
                GameObject gameObject2 = null;
                try
                {
                        gameObject2 = UnityEngine.Object.Instantiate(((Component)(object)pauseMenuScreen).gameObject, gameObject.transform);
                        gameObject2.name = "Exuvia Skins Screen";
                        gameObject2.SetActive(value: false);
                        Assemble(gameObject2);
                        gameObject2.transform.SetParent(((Component)(object)pauseMenuScreen).transform.parent, worldPositionStays: false);
                        gameObject2.transform.SetSiblingIndex(((Component)(object)pauseMenuScreen).transform.GetSiblingIndex() + 1);
                }
                catch (Exception)
                {
                        if (gameObject2 != null)
                        {
                                UnityEngine.Object.Destroy(gameObject2);
                        }
                        ClearBuilt();
                        throw;
                }
                finally
                {
                        UnityEngine.Object.Destroy(gameObject);
                }
                root = gameObject2;
                Plugin.Log.LogInfo("Exuvia: экран скинов в стиле игры собран (строк на экране: " + rows.Count + ").");
        }

        private static void Assemble(GameObject copy)
        {
                screen = copy.GetComponent<MenuScreen>();
                if ((UnityEngine.Object)(object)screen == null)
                {
                        throw new Exception("у экрана паузы нет MenuScreen");
                }
                MenuButtonList[] componentsInChildren = copy.GetComponentsInChildren<MenuButtonList>(includeInactive: true);
                for (int i = 0; i < componentsInChildren.Length; i++)
                {
                        UnityEngine.Object.DestroyImmediate((UnityEngine.Object)(object)componentsInChildren[i]);
                }
                CanvasGroup component = copy.GetComponent<CanvasGroup>();
                if (component != null)
                {
                        component.alpha = 0f;
                        component.interactable = false;
                }
                PauseMenuButton[] componentsInChildren2 = copy.GetComponentsInChildren<PauseMenuButton>(includeInactive: true);
                if (componentsInChildren2.Length == 0)
                {
                        throw new Exception("в экране паузы нет кнопок");
                }
                PauseMenuButton val = null;
                PauseMenuButton[] array = componentsInChildren2;
                foreach (PauseMenuButton val2 in array)
                {
                        if ((UnityEngine.Object)(object)val == null && ((UnityEngine.Object)(object)val2).name == "OptionsButton")
                        {
                                val = val2;
                        }
                }
                array = componentsInChildren2;
                foreach (PauseMenuButton val3 in array)
                {
                        if ((UnityEngine.Object)(object)val == null && (UnityEngine.Object)(object)((Component)(object)val3).GetComponentInChildren<MenuButtonListCondition>(includeInactive: true) == null)
                        {
                                val = val3;
                        }
                }
                if ((UnityEngine.Object)(object)val == null)
                {
                        val = componentsInChildren2[0];
                }
                Transform parent = ((Component)(object)val).transform.parent;
                if (parent == null || parent.GetComponent<LayoutGroup>() == null)
                {
                        throw new Exception("кнопки паузы лежат не в раскладке");
                }
                Transform transform = ((parent != copy.transform && parent.parent != null && parent.parent.GetComponent<LayoutGroup>() != null) ? parent.parent : parent);
                GameObject gameObject = ((Component)(object)val).gameObject;
                AutoLocalizeTextUI[] componentsInChildren3 = gameObject.GetComponentsInChildren<AutoLocalizeTextUI>(includeInactive: true);
                for (int i = 0; i < componentsInChildren3.Length; i++)
                {
                        UnityEngine.Object.DestroyImmediate((UnityEngine.Object)(object)componentsInChildren3[i]);
                }
                MenuButtonListCondition[] componentsInChildren4 = gameObject.GetComponentsInChildren<MenuButtonListCondition>(includeInactive: true);
                for (int i = 0; i < componentsInChildren4.Length; i++)
                {
                        UnityEngine.Object.DestroyImmediate((UnityEngine.Object)(object)componentsInChildren4[i]);
                }
                EventTrigger[] componentsInChildren5 = gameObject.GetComponentsInChildren<EventTrigger>(includeInactive: true);
                foreach (EventTrigger eventTrigger in componentsInChildren5)
                {
                        if (eventTrigger.triggers != null)
                        {
                                eventTrigger.triggers.RemoveAll((EventTrigger.Entry e) => e == null || e.eventID == EventTriggerType.Submit || e.eventID == EventTriggerType.PointerClick || e.eventID == EventTriggerType.Cancel);
                        }
                }
                val.pauseButtonType = (PauseButtonType)99;
                ((Selectable)(object)val).interactable = true;
                gameObject.SetActive(value: true);
                Text text = Biggest(gameObject);
                if (text == null)
                {
                        throw new Exception("у кнопки паузы нет подписи");
                }
                baseColor = text.color;
                text.supportRichText = true;
                for (int j = 0; j < 6; j++)
                {
                        GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, parent);
                        gameObject2.name = "Exuvia Skin Row " + j;
                        RectTransform rectTransform = gameObject2.transform as RectTransform;
                        if (rectTransform != null && rectTransform.sizeDelta.y > 66f)
                        {
                                rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, 66f);
                        }
                        PauseMenuButton component2 = gameObject2.GetComponent<PauseMenuButton>();
                        int row = j;
                        MenuHook.Register((Selectable)(object)component2, new MenuHook.RowActions
                        {
                                Submit = delegate
                                {
                                        Submit(row);
                                },
                                Cancel = delegate
                                {
                                        Back(cancelSound: true);
                                },
                                Move = (MoveDirection dir) => Move(row, dir)
                        });
                        rows.Add(component2);
                        rowLabels.Add(Biggest(gameObject2));
                        if (Plugin.Mobile)
                        {
                                // [iOS r4] rows react to plain taps through the engine's
                                // EventTrigger, no Harmony patch needed
                                MenuHook.WireTap((Selectable)(object)component2, delegate
                                {
                                        Submit(row);
                                }, "skin row");
                        }
                }
                GameObject gameObject3 = UnityEngine.Object.Instantiate(gameObject, parent);
                gameObject3.name = "Exuvia Back";
                backRow = gameObject3.GetComponent<PauseMenuButton>();
                MenuHook.Register((Selectable)(object)backRow, new MenuHook.RowActions
                {
                        Submit = delegate
                        {
                                Back(cancelSound: false);
                        },
                        Cancel = delegate
                        {
                                Back(cancelSound: true);
                        },
                        Move = (MoveDirection dir) => MoveFromBack(dir),
                        DeselectOnSubmit = true
                });
                if (Plugin.Mobile)
                {
                        MenuHook.WireTap((Selectable)(object)backRow, delegate
                        {
                                Back(cancelSound: false);
                        }, "skins back");
                }
                SetText(Biggest(gameObject3), L.T("Назад", "Back"));
                title = MakeText(text, transform, "Exuvia Title", 1000f, 90f, wrap: false);
                SetText(title, MenuHook.Label());
                dotsTop = MakeText(text, parent, "Exuvia More Above", 1000f, 22f, wrap: false);
                dotsBottom = MakeText(text, parent, "Exuvia More Below", 1000f, 22f, wrap: false);
                SetText(dotsTop, "·  ·  ·");
                SetText(dotsBottom, "·  ·  ·");
                info = MakeText(text, transform, "Exuvia Info", 1000f, 96f, wrap: true);
                preview = MakePreview(copy.transform);
                array = componentsInChildren2;
                for (int i = 0; i < array.Length; i++)
                {
                        UnityEngine.Object.DestroyImmediate(((Component)(object)array[i]).gameObject);
                }
                SetAlpha(info, 0.8f);
                title.transform.SetAsFirstSibling();
                int num = ((transform == parent) ? 1 : 0);
                dotsTop.transform.SetSiblingIndex(num);
                for (int k = 0; k < rows.Count; k++)
                {
                        ((Component)(object)rows[k]).transform.SetSiblingIndex(num + 1 + k);
                }
                dotsBottom.transform.SetSiblingIndex(num + 1 + rows.Count);
                gameObject3.transform.SetSiblingIndex(num + 2 + rows.Count);
                info.transform.SetAsLastSibling();
        }

        private static RawImage MakePreview(Transform parent)
        {
                GameObject obj = new GameObject("Exuvia Preview", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage))
                {
                        layer = parent.gameObject.layer
                };
                RectTransform obj2 = (RectTransform)obj.transform;
                obj2.SetParent(parent, worldPositionStays: false);
                Vector2 anchorMin = (obj2.anchorMax = new Vector2(0.5f, 0.5f));
                obj2.anchorMin = anchorMin;
                obj2.pivot = new Vector2(0.5f, 0.5f);
                obj2.anchoredPosition = new Vector2(640f, 30f);
                obj2.sizeDelta = new Vector2(300f, 300f);
                obj.AddComponent<LayoutElement>().ignoreLayout = true;
                RawImage component = obj.GetComponent<RawImage>();
                component.raycastTarget = false;
                component.enabled = false;
                return component;
        }

        private static Text Biggest(GameObject obj)
        {
                Text text = null;
                Text[] componentsInChildren = obj.GetComponentsInChildren<Text>(includeInactive: true);
                foreach (Text text2 in componentsInChildren)
                {
                        if (text == null || text2.fontSize > text.fontSize)
                        {
                                text = text2;
                        }
                }
                return text;
        }

        private static Text MakeText(Text sample, Transform parent, string name, float width, float height, bool wrap)
        {
                GameObject gameObject = UnityEngine.Object.Instantiate(sample.gameObject, parent);
                gameObject.name = name;
                for (int num = gameObject.transform.childCount - 1; num >= 0; num--)
                {
                        UnityEngine.Object.DestroyImmediate(gameObject.transform.GetChild(num).gameObject);
                }
                ContentSizeFitter[] components = gameObject.GetComponents<ContentSizeFitter>();
                for (int i = 0; i < components.Length; i++)
                {
                        UnityEngine.Object.DestroyImmediate(components[i]);
                }
                ChangeTextFontScaleOnHandHeld[] components2 = gameObject.GetComponents<ChangeTextFontScaleOnHandHeld>();
                for (int i = 0; i < components2.Length; i++)
                {
                        UnityEngine.Object.DestroyImmediate((UnityEngine.Object)(object)components2[i]);
                }
                if (wrap)
                {
                        FixVerticalAlign[] components3 = gameObject.GetComponents<FixVerticalAlign>();
                        for (int i = 0; i < components3.Length; i++)
                        {
                                UnityEngine.Object.DestroyImmediate((UnityEngine.Object)(object)components3[i]);
                        }
                }
                Text component = gameObject.GetComponent<Text>();
                component.text = "";
                component.raycastTarget = false;
                component.supportRichText = true;
                component.resizeTextForBestFit = false;
                component.alignment = (wrap ? TextAnchor.UpperCenter : TextAnchor.MiddleCenter);
                component.horizontalOverflow = ((!wrap) ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap);
                component.verticalOverflow = VerticalWrapMode.Overflow;
                if (wrap)
                {
                        component.lineSpacing = 1f;
                }
                RectTransform obj = (RectTransform)gameObject.transform;
                Vector2 vector2 = (obj.pivot = new Vector2(0.5f, 0.5f));
                Vector2 anchorMin = (obj.anchorMax = vector2);
                obj.anchorMin = anchorMin;
                obj.sizeDelta = new Vector2(width, height);
                LayoutElement layoutElement = gameObject.GetComponent<LayoutElement>();
                if (layoutElement == null)
                {
                        layoutElement = gameObject.AddComponent<LayoutElement>();
                }
                layoutElement.minHeight = height;
                layoutElement.preferredHeight = height;
                layoutElement.preferredWidth = width;
                layoutElement.flexibleHeight = 0f;
                layoutElement.flexibleWidth = 0f;
                gameObject.SetActive(value: true);
                return component;
        }

        internal static void Init(Menu logic, MonoBehaviour coroutineHost)
        {
                menu = logic;
                host = coroutineHost;
        }

        internal static string LastOpenFail = "";

        internal static bool Open(Selectable from)
        {
                if (broken || menu == null || host == null)
                {
                        LastOpenFail = (broken ? "the game-style screen failed to build once" : "not ready yet");
                        return false;
                }
                if (open || busy)
                {
                        return true;
                }
                UIManager val = MenuHook.Ui();
                if ((UnityEngine.Object)(object)val == null)
                {
                        LastOpenFail = "game UI not ready";
                        return false;
                }
                Ctx ctx = Ctx.None;
                pauseScreen = MenuHook.PauseScreen(val, activeOnly: true);
                if ((UnityEngine.Object)(object)pauseScreen != null)
                {
                        ctx = Ctx.Pause;
                }
                else if (val.mainMenuScreen != null && val.mainMenuScreen.gameObject.activeInHierarchy)
                {
                        ctx = Ctx.Main;
                }
                if (ctx == Ctx.None || val.IsFadingMenu)
                {
                        LastOpenFail = ((ctx == Ctx.None) ? "no pause or main menu on screen" : "menu is fading");
                        return false;
                }
                try
                {
                        if (root == null)
                        {
                                ClearBuilt();
                                Build(val);
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: экран скинов в стиле игры собрать не удалось (" + ex.Message + ") — будет обычное окно.");
                        Forget(destroy: true);
                        broken = true;
                        LastOpenFail = ex.Message;
                        return false;
                }
                SkinScreen.ctx = ctx;
                returnTo = from;
                stateAtOpen = val.menuState;
                busy = true;
                busyUntil = Time.unscaledTime + 6f;
                host.StartCoroutine(OpenRoutine(val));
                return true;
        }

        private static IEnumerator OpenRoutine(UIManager ui)
        {
                menu.Prepare();
                offset = 0;
                lastItem = -2;
                lastStatus = menu.Status;
                statusUntil = ((lastStatus.Length > 0) ? (Time.unscaledTime + 8f) : 0f);
                Refresh(force: true);
                if (ctx == Ctx.Pause)
                {
                        HoldPause();
                        yield return ((MonoBehaviour)(object)ui).StartCoroutine(ui.HideMenu(pauseScreen, true));
                }
                else
                {
                        FadeTitle(ui, show: false);
                        yield return ((MonoBehaviour)(object)ui).StartCoroutine(ui.FadeOutCanvasGroup(ui.mainMenuScreen, true, false));
                }
                if (root == null)
                {
                        Forget(destroy: false);
                        yield break;
                }
                SetNavigation();
                screen.defaultHighlight = FirstRow();
                yield return ((MonoBehaviour)(object)ui).StartCoroutine(ui.ShowMenu(screen));
                if (root == null)
                {
                        Forget(destroy: false);
                        yield break;
                }
                SetNavigation();
                Refresh(force: true);
                open = true;
                busy = false;
                lostSince = 0f;
                Highlight(FirstRow());
                if (!dumped)
                {
                        dumped = true;
                        yield return null;
                        if (root != null)
                        {
                                MenuHook.Dump("устройство экрана скинов", root.transform, null);
                        }
                }
        }

        private static float lastBackAt;

        private static void Back(bool cancelSound)
        {
                if (!open || busy)
                {
                        return;
                }
                float num = Time.unscaledTime;
                if (num - lastBackAt < 0.3f)
                {
                        // [iOS r4] one tap can fire through both the EventTrigger and the
                        // game's own submit; only the first one counts
                        return;
                }
                lastBackAt = num;
                UIManager val = MenuHook.Ui();
                if ((UnityEngine.Object)(object)val == null || root == null)
                {
                        Forget(destroy: false);
                        return;
                }
                if (cancelSound && (UnityEngine.Object)(object)val.uiAudioPlayer != null)
                {
                        val.uiAudioPlayer.PlayCancel();
                }
                open = false;
                busy = true;
                busyUntil = Time.unscaledTime + 6f;
                host.StartCoroutine(BackRoutine(val));
        }

        private static IEnumerator BackRoutine(UIManager ui)
        {
                yield return ((MonoBehaviour)(object)ui).StartCoroutine(ui.HideMenu(screen, true));
                Selectable back = returnTo;
                if (ctx == Ctx.Pause)
                {
                        yield return ((MonoBehaviour)(object)ui).StartCoroutine(ui.ShowMenu(pauseScreen));
                        Highlight(back);
                        ReleasePauseSoon();
                }
                else
                {
                        ui.UIGoToMainMenu();
                        float until = Time.unscaledTime + 4f;
                        while (Time.unscaledTime < until && (UnityEngine.Object)(object)ui != null && ui.mainMenuScreen != null && (!ui.mainMenuScreen.interactable || !(ui.mainMenuScreen.alpha > 0.99f)))
                        {
                                yield return null;
                        }
                        for (int i = 0; i < 3; i++)
                        {
                                yield return null;
                        }
                        Highlight(back);
                }
                returnTo = null;
                ctx = Ctx.None;
                busy = false;
        }

        private static void Forget(bool destroy)
        {
                try
                {
                        if (root != null)
                        {
                                CanvasGroup component = root.GetComponent<CanvasGroup>();
                                if (component != null)
                                {
                                        component.alpha = 0f;
                                        component.interactable = false;
                                        component.blocksRaycasts = false;
                                }
                                root.SetActive(value: false);
                                if (destroy)
                                {
                                        UnityEngine.Object.Destroy(root);
                                }
                        }
                }
                catch (Exception)
                {
                }
                if (destroy || root == null)
                {
                        ClearBuilt();
                }
                open = false;
                busy = false;
                ctx = Ctx.None;
                returnTo = null;
                ReleasePause();
        }

        private static void ClearBuilt()
        {
                foreach (PauseMenuButton row in rows)
                {
                        MenuHook.Unregister((Selectable)(object)row);
                }
                if (backRow != null)
                {
                        MenuHook.Unregister((Selectable)(object)backRow);
                }
                rows.Clear();
                rowLabels.Clear();
                shown.Clear();
                backRow = null;
                title = (dotsTop = (dotsBottom = (info = null)));
                preview = null;
                root = null;
                screen = null;
                activeRows = -1;
        }

        private static void Recover(string why)
        {
                Plugin.Log.LogWarning("Exuvia: экран скинов: " + why + " — возвращаю меню игры.");
                Ctx ctx = SkinScreen.ctx;
                Forget(destroy: false);
                try
                {
                        UIManager val = MenuHook.Ui();
                        if (!((UnityEngine.Object)(object)val == null))
                        {
                                GameManager silentInstance = GameManager.SilentInstance;
                                MenuScreen menuScreen = MenuHook.PauseScreen(val, activeOnly: false);
                                if (ctx == Ctx.Pause && (UnityEngine.Object)(object)silentInstance != null && silentInstance.isPaused && (UnityEngine.Object)(object)menuScreen != null && !((Component)(object)menuScreen).gameObject.activeInHierarchy)
                                {
                                        ((MonoBehaviour)(object)val).StartCoroutine(val.ShowMenu(menuScreen));
                                }
                                else if (ctx == Ctx.Main && val.mainMenuScreen != null && !val.mainMenuScreen.gameObject.activeInHierarchy)
                                {
                                        val.UIGoToMainMenu();
                                }
                                if ((UnityEngine.Object)(object)silentInstance != null && (UnityEngine.Object)(object)silentInstance.inputHandler != null)
                                {
                                        silentInstance.inputHandler.StartUIInput();
                                }
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: меню игры вернуть не удалось: " + ex.Message);
                }
        }

        internal static void Tick()
        {
                try
                {
                        TickInner();
                }
                catch (Exception ex)
                {
                        Recover("ошибка (" + ex.Message + ")");
                }
        }

        private static void TickInner()
        {
                if (releaseAtFrame >= 0 && Time.frameCount >= releaseAtFrame)
                {
                        ReleasePause();
                }
                if (busy)
                {
                        if (Time.unscaledTime > busyUntil)
                        {
                                Recover("переход между меню завис");
                        }
                        else if (root != null && root.activeInHierarchy && Time.unscaledTime >= nextRefresh)
                        {
                                Refresh(force: false);
                        }
                }
                else
                {
                        if (!open)
                        {
                                return;
                        }
                        UIManager val = MenuHook.Ui();
                        if ((UnityEngine.Object)(object)val == null || root == null)
                        {
                                Forget(destroy: false);
                                return;
                        }
                        if (ctx == Ctx.Pause)
                        {
                                GameManager silentInstance = GameManager.SilentInstance;
                                if ((UnityEngine.Object)(object)silentInstance == null || !silentInstance.isPaused)
                                {
                                        Forget(destroy: false);
                                        return;
                                }
                        }
                        else if (val.menuState != stateAtOpen)
                        {
                                Forget(destroy: false);
                                return;
                        }
                        if (Plugin.Mobile)
                        {
                                // [iOS r4] the mouse wheel does not exist on touch: drag to scroll
                                TouchScroll();
                        }
                        else
                        {
                                try
                                {
                                        float y = Input.mouseScrollDelta.y;
                                        if (y > 0.01f)
                                        {
                                                Scroll(-1, sound: false);
                                        }
                                        else if (y < -0.01f)
                                        {
                                                Scroll(1, sound: false);
                                        }
                                }
                                catch (Exception)
                                {
                                }
                        }
                        EventSystem current = EventSystem.current;
                        GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
                        if (!(gameObject != null) || !gameObject.transform.IsChildOf(root.transform))
                        {
                                if (!Plugin.Mobile && EscDown())
                                {
                                        Back(cancelSound: true);
                                        return;
                                }
                                if (lostSince <= 0f)
                                {
                                        lostSince = Time.unscaledTime;
                                }
                                else if (Time.unscaledTime - lostSince > 0.4f && !val.IsFadingMenu)
                                {
                                        lostSince = 0f;
                                        Highlight((lastRow != null && lastRow.gameObject.activeInHierarchy) ? lastRow : FirstRow());
                                }
                        }
                        else
                        {
                                lostSince = 0f;
                                Selectable component = gameObject.GetComponent<Selectable>();
                                if (component != null)
                                {
                                        lastRow = component;
                                }
                        }
                        if (Time.unscaledTime >= nextRefresh)
                        {
                                Refresh(force: false);
                        }
                        UpdateInfo(gameObject);
                }
        }

        // [iOS r4] Input.GetKeyDown(KeyCode.Escape) throws "Invalid KeyCode enum" on the
        // iOS input bridge; Tick() treats exceptions as a fatal error and would close the
        // screen instantly. Every legacy input read is guarded and degrades quietly.
        private static bool escBroken;

        private static bool EscDown()
        {
                if (escBroken)
                {
                        return false;
                }
                try
                {
                        return Input.GetKeyDown(KeyCode.Escape);
                }
                catch (Exception)
                {
                        escBroken = true;
                        return false;
                }
        }

        private static bool touchBroken;

        private static float dragY;

        // [iOS r4] the mouse wheel does not exist on touch: drag the list to scroll
        private static void TouchScroll()
        {
                try
                {
                        if (Input.touchCount <= 0)
                        {
                                return;
                        }
                        Touch touch = Input.GetTouch(0);
                        if (touch.phase == TouchPhase.Began)
                        {
                                dragY = touch.position.y;
                        }
                        else if (touch.phase == TouchPhase.Moved)
                        {
                                float num = touch.position.y - dragY;
                                if (num > 90f)
                                {
                                        dragY = touch.position.y;
                                        Scroll(-1, sound: false);
                                }
                                else if (num < -90f)
                                {
                                        dragY = touch.position.y;
                                        Scroll(1, sound: false);
                                }
                        }
                }
                catch (Exception)
                {
                        touchBroken = true;
                }
        }

        private static int Total()
        {
                return DumpRow() + 1;
        }

        private static int DumpRow()
        {
                int itemCount = menu.ItemCount;
                if (itemCount <= 0)
                {
                        return 0;
                }
                return itemCount + 1;
        }

        private static void Refresh(bool force)
        {
                nextRefresh = Time.unscaledTime + 0.2f;
                if (root == null)
                {
                        return;
                }
                int num = Total();
                int num2 = Math.Min(num, rows.Count);
                offset = Mathf.Clamp(offset, 0, Math.Max(0, num - num2));
                if (num2 != activeRows || force)
                {
                        for (int i = 0; i < rows.Count; i++)
                        {
                                bool flag = i < num2;
                                if (((Component)(object)rows[i]).gameObject.activeSelf != flag)
                                {
                                        ((Component)(object)rows[i]).gameObject.SetActive(flag);
                                }
                        }
                        activeRows = num2;
                        SetNavigation();
                }
                int num3 = ((rowLabels.Count > 0 && rowLabels[0] != null) ? rowLabels[0].fontSize : 0);
                for (int j = 0; j < num2; j++)
                {
                        SetRow(rowLabels[j], offset + j, num3);
                }
                SetAlpha(dotsTop, (offset > 0) ? 0.7f : 0f);
                SetAlpha(dotsBottom, (offset + num2 < num) ? 0.7f : 0f);
                if (num3 > 0)
                {
                        SetFont(title, (float)num3 * 1.25f);
                        SetFont(info, (float)num3 * 0.62f);
                        SetFont(dotsTop, (float)num3 * 0.7f);
                        SetFont(dotsBottom, (float)num3 * 0.7f);
                }
        }

        private static void SetRow(Text label, int item, int fontSize)
        {
                if (label == null)
                {
                        return;
                }
                int num = Mathf.Max(10, Mathf.RoundToInt((float)fontSize * 0.72f));
                float alpha = 1f;
                string text2;
                if (item < menu.ItemCount)
                {
                        string text = Clean(menu.ItemName(item));
                        if (menu.ItemFailed(item))
                        {
                                text2 = text + "  <size=" + num + "><color=#FF9C85>" + L.T("не установлено", "not installed") + "</color></size>";
                                alpha = 0.8f;
                        }
                        else if (menu.ItemEnabled(item))
                        {
                                text2 = text + "  <size=" + num + "><color=#A9F2B4>" + L.T("вкл", "on") + "</color></size>";
                        }
                        else
                        {
                                text2 = text;
                                alpha = 0.45f;
                        }
                }
                else if (item == DumpRow())
                {
                        text2 = (SkinDump.Busy ? L.T("Делаю заготовку скина…", "Making a skin template…") : L.T("Сделать заготовку скина", "Make a skin template"));
                        alpha = (SkinDump.Busy ? 0.45f : 1f);
                }
                else
                {
                        text2 = L.T("Выключить все", "Disable all");
                        alpha = (menu.AnyEnabled ? 1f : 0.45f);
                }
                SetText(label, text2);
                SetAlpha(label, alpha);
        }

        private static string Clean(string name)
        {
                if (name == null)
                {
                        return "";
                }
                name = name.Replace('<', '(').Replace('>', ')').Replace('_', ' ');
                if (name.Length > 38)
                {
                        name = name.Substring(0, 36) + "...";
                }
                return name;
        }

        private static void SetText(Text label, string text)
        {
                if (!(label == null) && (!shown.TryGetValue(label, out var value) || !(value == text)))
                {
                        shown[label] = text;
                        label.text = text;
                        FixVerticalAlign component = label.GetComponent<FixVerticalAlign>();
                        if ((UnityEngine.Object)(object)component != null)
                        {
                                component.AlignAuto();
                        }
                }
        }

        private static void SetAlpha(Text label, float alpha)
        {
                if (!(label == null))
                {
                        Color color = baseColor;
                        color.a = baseColor.a * alpha;
                        if (label.color != color)
                        {
                                label.color = color;
                        }
                }
        }

        private static void SetFont(Text label, float size)
        {
                if (!(label == null))
                {
                        int num = Mathf.Max(8, Mathf.RoundToInt(size));
                        if (label.fontSize != num)
                        {
                                label.fontSize = num;
                        }
                }
        }

        private static bool Scroll(int delta, bool sound)
        {
                int num = Total();
                int num2 = Math.Min(num, rows.Count);
                int num3 = Mathf.Clamp(offset + delta, 0, Math.Max(0, num - num2));
                if (num3 == offset)
                {
                        return false;
                }
                offset = num3;
                Refresh(force: false);
                if (sound)
                {
                        UIManager val = MenuHook.Ui();
                        if ((UnityEngine.Object)(object)val != null && (UnityEngine.Object)(object)val.uiAudioPlayer != null)
                        {
                                val.uiAudioPlayer.PlaySelect();
                        }
                }
                return true;
        }

        private static Selectable FirstRow()
        {
                if (activeRows > 0 && rows.Count > 0)
                {
                        return (Selectable)(object)rows[0];
                }
                return (Selectable)(object)backRow;
        }

        private static void Highlight(Selectable target)
        {
                try
                {
                        if (target != null && target.gameObject.activeInHierarchy && target.interactable)
                        {
                                UIManager.HighlightSelectableNoSound(target);
                                lastRow = target;
                        }
                }
                catch (Exception)
                {
                }
        }

        private static void SetNavigation()
        {
                List<Selectable> list = new List<Selectable>();
                for (int i = 0; i < rows.Count; i++)
                {
                        if ((UnityEngine.Object)(object)rows[i] != null && ((Component)(object)rows[i]).gameObject.activeSelf)
                        {
                                list.Add((Selectable)(object)rows[i]);
                        }
                }
                if ((UnityEngine.Object)(object)backRow != null)
                {
                        list.Add((Selectable)(object)backRow);
                }
                for (int j = 0; j < list.Count; j++)
                {
                        Navigation navigation = default(Navigation);
                        navigation.mode = Navigation.Mode.Explicit;
                        navigation.selectOnUp = list[(j - 1 + list.Count) % list.Count];
                        navigation.selectOnDown = list[(j + 1) % list.Count];
                        list[j].navigation = navigation;
                }
        }

        private static float lastRowSubmit;

        private static void Submit(int row)
        {
                if (open && !busy)
                {
                        float num = Time.unscaledTime;
                        if (num - lastRowSubmit < 0.3f)
                        {
                                // [iOS r4] one tap can fire through both the EventTrigger and
                                // the game's own submit; only the first one counts
                                return;
                        }
                        lastRowSubmit = num;
                        int num2 = offset + row;
                        if (num2 < menu.ItemCount)
                        {
                                menu.ItemSubmit(num2);
                        }
                        else if (num2 == DumpRow())
                        {
                                SkinDump.Begin();
                        }
                        else if (num2 == menu.ItemCount)
                        {
                                menu.SubmitDisableAll();
                        }
                        lastStatus = "";
                        Refresh(force: true);
                }
        }

        private static bool Move(int row, MoveDirection dir)
        {
                if (!open || busy)
                {
                        return false;
                }
                if (dir == MoveDirection.Up && row == 0)
                {
                        return Scroll(-1, sound: true);
                }
                if (dir == MoveDirection.Down && row == activeRows - 1)
                {
                        return Scroll(1, sound: true);
                }
                return false;
        }

        private static bool MoveFromBack(MoveDirection dir)
        {
                if (!open || busy)
                {
                        return false;
                }
                int num = Total();
                int num2 = Math.Min(num, rows.Count);
                int num3 = offset;
                switch (dir)
                {
                case MoveDirection.Down:
                        num3 = 0;
                        break;
                case MoveDirection.Up:
                        num3 = Math.Max(0, num - num2);
                        break;
                }
                if (num3 != offset)
                {
                        offset = num3;
                        Refresh(force: false);
                }
                return false;
        }

        private static void UpdateInfo(GameObject selected)
        {
                if (info == null)
                {
                        return;
                }
                int num = -1;
                if (selected != null)
                {
                        if ((UnityEngine.Object)(object)backRow != null && selected == ((Component)(object)backRow).gameObject)
                        {
                                num = -3;
                        }
                        for (int i = 0; i < rows.Count; i++)
                        {
                                if ((UnityEngine.Object)(object)rows[i] != null && selected == ((Component)(object)rows[i]).gameObject)
                                {
                                        num = offset + i;
                                }
                        }
                }
                if (num != lastItem)
                {
                        lastItem = num;
                        statusUntil = 0f;
                }
                string status = menu.Status;
                if (status != lastStatus)
                {
                        lastStatus = status;
                        if (status.Length > 0)
                        {
                                statusUntil = Time.unscaledTime + 8f;
                        }
                }
                string text = "";
                if (status.Length > 0 && Time.unscaledTime < statusUntil)
                {
                        text = status;
                }
                else if (num >= 0 && num < menu.ItemCount)
                {
                        text = menu.ItemInfo(num);
                }
                else if (num >= 0 && num == DumpRow())
                {
                        text = ((SkinDump.Status.Length > 0) ? SkinDump.Status : SkinDump.About());
                }
                else if (num >= 0 && num == menu.ItemCount)
                {
                        text = L.T("Вернуть обычный вид игры.", "Back to the vanilla look.");
                }
                if (menu.ItemCount == 0 && text.Length == 0)
                {
                        text = L.T("Скинов пока нет. Кинь скин (zip, rar, 7z или папку) в папку Skins в папке игры — он появится здесь.", "No skins yet. Drop a skin (zip, rar, 7z or a folder) into the Skins folder in the game folder — it will show up here.");
                }
                string text2 = Menu.Progress();
                if (text2 != null)
                {
                        text = ((text.Length > 0) ? (text2 + "  " + text) : text2);
                }
                if (text.Length > 135)
                {
                        text = text.Substring(0, 132) + "...";
                }
                SetText(info, text);
                UpdatePreview(num);
        }

        private static void UpdatePreview(int item)
        {
                if (preview == null)
                {
                        return;
                }
                Texture texture = ((item >= 0 && item < menu.ItemCount) ? menu.ItemPreview(item) : null);
                if (texture == null)
                {
                        if (preview.enabled)
                        {
                                preview.enabled = false;
                        }
                        return;
                }
                if (preview.texture != texture)
                {
                        preview.texture = texture;
                        float num = texture.width;
                        float num2 = texture.height;
                        float num3 = 300f / Mathf.Max(1f, Mathf.Max(num, num2));
                        preview.rectTransform.sizeDelta = new Vector2(num * num3, num2 * num3);
                }
                if (!preview.enabled)
                {
                        preview.enabled = true;
                }
        }

        private static void HoldPause()
        {
                try
                {
                        releaseAtFrame = -1;
                        if (!((UnityEngine.Object)(object)pauseHeld != null))
                        {
                                GameManager silentInstance = GameManager.SilentInstance;
                                InputHandler val = (((UnityEngine.Object)(object)silentInstance != null) ? silentInstance.inputHandler : null);
                                if ((UnityEngine.Object)(object)val != null && val.PauseAllowed)
                                {
                                        val.PreventPause();
                                        pauseHeld = val;
                                }
                        }
                }
                catch (Exception)
                {
                }
        }

        private static void ReleasePauseSoon()
        {
                if ((UnityEngine.Object)(object)pauseHeld != null)
                {
                        releaseAtFrame = Time.frameCount + 3;
                }
        }

        private static void ReleasePause()
        {
                releaseAtFrame = -1;
                if (!((UnityEngine.Object)(object)pauseHeld == null))
                {
                        try
                        {
                                pauseHeld.AllowPause();
                        }
                        catch (Exception)
                        {
                        }
                        pauseHeld = null;
                }
        }

        internal static void Shutdown()
        {
                ReleasePause();
        }

        private static void FadeTitle(UIManager ui, bool show)
        {
                try
                {
                        MethodInfo method = typeof(UIManager).GetMethod(show ? "FadeInSprite" : "FadeOutSprite", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (method != null && ui.gameTitle != null)
                        {
                                ((MonoBehaviour)(object)ui).StartCoroutine((IEnumerator)method.Invoke(ui, new object[1] { ui.gameTitle }));
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: логотип игры не спрятался: " + ex.Message);
                }
                try
                {
                        FieldInfo field = typeof(UIManager).GetField("subtitleFSM", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        object obj = ((field != null) ? field.GetValue(ui) : null);
                        if (obj as UnityEngine.Object != null)
                        {
                                MethodInfo method2 = obj.GetType().GetMethod("SendEvent", new Type[1] { typeof(string) });
                                if (method2 != null)
                                {
                                        method2.Invoke(obj, new object[1] { show ? "FADE IN" : "FADE OUT" });
                                }
                        }
                }
                catch (Exception)
                {
                }
        }
}
