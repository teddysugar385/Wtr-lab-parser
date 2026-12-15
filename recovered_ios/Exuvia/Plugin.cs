using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Exuvia;

[BepInPlugin("sova.exuvia", "Exuvia", "1.1.3")]
[BepInIncompatibility("sova.wardrobe")]
public sealed class Plugin : BaseUnityPlugin
{
        public const string Guid = "sova.exuvia";

        public const string Version = "1.1.3";

        private const string OldGuid = "sova.wardrobe";

        private const string OldName = "Wardrobe";

        private const double TickBudgetMs = 12.0;

        private const double T2DBudgetMs = 4.0;

        internal static ManualLogSource Log;

        internal static bool Mobile;

        private static ConfigEntry<KeyboardShortcut> menuKey;

        private static ConfigEntry<string> language;

        internal static ConfigEntry<bool> ExclusiveOnConflict;

        private static ConfigEntry<int> maxCacheMb;

        private static ConfigEntry<int> keepRecentMb;

        private static ConfigEntry<bool> backgroundDecode;

        private static ConfigEntry<bool> useT2D;

        private static ConfigEntry<bool> useTexts;

        private static ConfigEntry<bool> useSounds;

        private static ConfigEntry<bool> useRecolor;

        private static ConfigEntry<bool> menuButtons;

        private static ConfigEntry<bool> logFrameLoad;

        private static ConfigEntry<bool> hotReload;

        private int sizesCount = -1;

        private int sizesLogged;

        private float sizesSaveAt;

        private Menu menu;

        private Action<Selectable> openFromMenu;

        private float again1;

        private float again2;

        private static bool off;

        private const float ReportEvery = 30f;

        private long loadMenu;

        private long loadAtlas;

        private long loadSprites;

        private long loadOther;

        private long loadT2D;

        private long frameTicks;

        private long worstTicks;

        private long totalTicks;

        private int loadFrames;

        private float loadReportAt;

        private int swapsSeen;

        private int swapsLogged;

        private double swapMsLogged;

        private float swapsQuietAt;

        internal static string MenuKeyName => menuKey.Value.ToString();

        private void Awake()
        {
                Log = base.Logger;
                // [patch] mobile-build self-disable removed: Exuvia now loads on Android/iOS builds too
                Mobile = Application.isMobilePlatform || Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
                if (Mobile)
                {
                        T2D.OwnForced = true;
                        Log.LogInfo("Exuvia [mobile]: dataPath=" + Application.dataPath + ", persistentDataPath=" + Application.persistentDataPath);
                        Log.LogInfo("Exuvia [mobile]: BepInEx root=" + Paths.BepInExRootPath + ", game root=" + Paths.GameRootPath + ", plugins=" + Paths.PluginPath);
                        Log.LogInfo("Exuvia [mobile]: build r8 — skin drops out mid-action fix. On iPhone the Unity setters (Material.mainTexture, SpriteRenderer.sprite, ...) have no hook points, so the mod only ever learned about materials when an apply pass happened to run. The game creates sprite collections lazily while you play (an attack pulls in its own \"… Cln\" collection, crests swap the weapon atlas), and those stayed vanilla until something unrelated ran a pass — Hornet went back to normal during the basic attack and skinned again when it ended. r8 adds a cheap paced sweep (four times a second, 2 ms budget, only pictures already in memory — no disk access, no decoding) that puts the skin back on any collection that appeared or was reset. r7 fixes stay: one paced decode stream, no picture work at scene load, queued menu texture swaps, no slow previews, textures capped at 2048 px on the GPU, background folder polling.");
                }
                Stopwatch stopwatch = Stopwatch.StartNew();
                MoveFromOldName();
                menuKey = base.Config.Bind("Keys", "Menu", new KeyboardShortcut(KeyCode.Backslash), "Открыть / закрыть окно скинов. Open / close the skins window.");
                language = base.Config.Bind("General", "Language", "auto", new ConfigDescription("Язык / language", new AcceptableValueList<string>("auto", "ru", "en")));
                ExclusiveOnConflict = base.Config.Bind("General", "ExclusiveOnConflict", defaultValue: true, "Включение пака выключает другие паки, которые заменяют те же текстуры (скин меняется целиком). Если выключить, включённые паки накладываются друг на друга по алфавиту, побеждает последний. Enabling a pack disables other packs that replace the same textures. Off = packs are layered alphabetically.");
                maxCacheMb = base.Config.Bind("General", "MaxCacheMB", Mobile ? 512 : 1500, new ConfigDescription("Сколько МБ памяти можно отдать расшифрованным скинам (0 = без предела). Лишнее выбрасывается и при надобности загружается снова. Memory limit for decoded skin textures, MB (0 = unlimited).", new AcceptableValueRange<int>(0, 8192)));
                keepRecentMb = base.Config.Bind("General", "KeepRecentMB", -1, new ConfigDescription("Сколько МБ видеопамяти держать про запас под недавно использованные скины (атласы, картинки меню и интерфейса, листы спрайтов), чтобы включать их снова мгновенно (-1 = само: пятая часть видеопамяти, не больше 1536; на видеокартах слабее 3 ГБ — 0; 0 = не держать). Video memory kept for recently disabled skins so re-enabling is instant, MB (-1 = auto, 0 = off).", new AcceptableValueRange<int>(-1, 8192)));
                backgroundDecode = base.Config.Bind("General", "BackgroundDecode", defaultValue: true, "Расшифровывать картинки скинов в фоновых потоках, чтобы игра не замирала при включении скина. Decode skin images on background threads so the game does not freeze when a skin is enabled.");
                menuButtons = base.Config.Bind("General", "MenuButtons", defaultValue: true, "Пункт «Скины» в меню паузы и в главном меню игры. Клавиша из раздела Keys работает независимо от этого. A Skins entry in the pause menu and the main menu. The key from the Keys section works either way.");
                hotReload = base.Config.Bind("General", "HotReload", defaultValue: true, "Следить за папкой Skins и подхватывать изменённые файлы скинов на лету, без перезапуска игры. Watch the Skins folder and pick up changed skin files on the fly, without restarting the game.");
                logFrameLoad = base.Config.Bind("General", "LogFrameLoad", defaultValue: false, "Раз в 30 секунд писать в журнал, сколько миллисекунд кадра тратит мод и на что (для поиска тормозов; обычно не нужно). Log the mod's per-frame cost every 30 seconds.");
                MenuHook.Enabled = menuButtons.Value;
                menuButtons.SettingChanged += delegate
                {
                        MenuHook.Enabled = menuButtons.Value;
                };
                useT2D = base.Config.Bind("Stitchwork", "Images", defaultValue: true, "Картинки T2D из Stitchwork-скинов: меню, инвентарь, фоны, эффекты. Images from Sprites\\T2D: menus, inventory, backgrounds, effects.");
                useTexts = base.Config.Bind("Stitchwork", "Texts", defaultValue: true, "Тексты из Stitchwork-скинов (папка Text). Texts from the Text folder.");
                useSounds = base.Config.Bind("Stitchwork", "Sounds", defaultValue: true, "Звуки из Stitchwork-скинов (папка Sounds). Sounds from the Sounds folder.");
                useRecolor = base.Config.Bind("Stitchwork", "Recolor", defaultValue: true, "Перекраска сцен из Stitchwork-скинов (папка Recolor). Scene recolor rules from the Recolor folder.");
                T2DEngine.Enabled = useT2D.Value;
                TextEngine.Enabled = useTexts.Value;
                SoundEngine.Enabled = useSounds.Value;
                RecolorEngine.Enabled = useRecolor.Value;
                useT2D.SettingChanged += delegate
                {
                        T2DEngine.Enabled = useT2D.Value;
                        T2DEngine.Request();
                };
                useTexts.SettingChanged += delegate
                {
                        TextEngine.Enabled = useTexts.Value;
                        TextEngine.Request();
                };
                useSounds.SettingChanged += delegate
                {
                        SoundEngine.Enabled = useSounds.Value;
                        SoundEngine.Request();
                };
                useRecolor.SettingChanged += delegate
                {
                        RecolorEngine.Enabled = useRecolor.Value;
                        RecolorEngine.Request();
                };
                L.Mode = language.Value;
                language.SettingChanged += delegate
                {
                        L.Mode = language.Value;
                };
                Engine.MaxCacheMb = maxCacheMb.Value;
                maxCacheMb.SettingChanged += delegate
                {
                        Engine.MaxCacheMb = maxCacheMb.Value;
                };
                ApplyKeepRecent();
                keepRecentMb.SettingChanged += delegate
                {
                        ApplyKeepRecent();
                };
                // [iOS r6] the iOS loader runs plugins through the Mono interpreter
                // (no JIT), so the mod's own background PNG decoder measured 50x slower
                // than on PC (63714 ms for one 4096x4096 atlas in your log). Unity's
                // native Texture2D.LoadImage does it in ~0.3-0.8 s. DecodeSync (that
                // native path) is what "background decode off" already uses on desktop,
                // so on iPhone we force exactly that mode.
                bool nativeDecode = backgroundDecode.Value && !Mobile;
                Engine.Background = nativeDecode;
                T2D.Fast = nativeDecode;
                backgroundDecode.SettingChanged += delegate
                {
                        bool again = backgroundDecode.Value && !Mobile;
                        Engine.Background = again;
                        T2D.Fast = again;
                };
                if (Mobile && backgroundDecode.Value)
                {
                        Log.LogInfo("Exuvia [mobile]: background picture decode is switched to Unity's native decoder on iPhone (the mod's own background decoder runs ~50x slower without a JIT); pictures decode on the main thread, at most one per frame, so the game stays responsive.");
                }
                PackStore.LogSink = delegate(string text)
                {
                        Log.LogWarning("Exuvia: " + text);
                };
                PackStore.Root = Path.Combine(Application.dataPath, Path.Combine("Mods", "Customizer"));
                if (Mobile && !Directory.Exists(PackStore.Root))
                {
                        string customizerDocs = Path.Combine(Application.persistentDataPath, Path.Combine("Mods", "Customizer"));
                        string customizerPlug = Path.Combine(Paths.PluginPath, "Customizer");
                        if (!Directory.Exists(customizerDocs) && !EnsureWritable(customizerDocs))
                        {
                                customizerDocs = customizerPlug;
                                EnsureWritable(customizerDocs);
                        }
                        PackStore.Root = customizerDocs;
                        Log.LogInfo("Exuvia [mobile]: Customizer pack folder: " + PackStore.Root + " (exists: " + Directory.Exists(PackStore.Root) + ")");
                }
                string skinsDir = Path.Combine(Paths.GameRootPath, "Skins");
                if (Mobile && !EnsureWritable(skinsDir))
                {
                        skinsDir = Path.Combine(Paths.BepInExRootPath, "Skins");
                        Log.LogWarning("Exuvia [mobile]: game root is not writable (" + Paths.GameRootPath + ") — skins folder: " + skinsDir);
                }
                Installer.SkinsDir = skinsDir;
                Installer.Say = L.T;
                Installer.CustomizerRoot = Installer.SkinsDir;
                Installer.StitchRoot = Installer.SkinsDir;
                PackStore.ExtraRoot = Installer.SkinsDir;
                Installer.EnsureDir();
                long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
                Installer.LegacyCustomizerRoot = PackStore.Root;
                Installer.LegacyStitchRoot = Path.Combine(Paths.GameRootPath, "Packs");
                InstallNewSkins();
                Installer.BackfillPreviews();
                Preview.CacheDir = Path.Combine(Path.Combine(Paths.CachePath, "Exuvia"), "previews");
                long num = stopwatch.ElapsedMilliseconds - elapsedMilliseconds;
                PngSizes.CacheFile = Path.Combine(Path.Combine(Paths.CachePath, "Exuvia"), "png-sizes.txt");
                PngSizes.WarmEnabled = true;
                elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
                PackStore.Scan();
                long num2 = stopwatch.ElapsedMilliseconds - elapsedMilliseconds;
                StitchStore.LogSink = delegate(string text)
                {
                        Log.LogWarning("Exuvia: " + text);
                };
                StitchStore.GameRoot = Paths.GameRootPath;
                StitchStore.PluginsRoot = Paths.PluginPath;
                StitchStore.SkinsRoot = Installer.SkinsDir;
                if (hotReload.Value)
                {
                        HotReload.Start(Installer.SkinsDir);
                }
                StitchStore.StateFile = Path.Combine(Paths.ConfigPath, "sova.exuvia.stitch.txt");
                elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
                StitchStore.Scan();
                long num3 = stopwatch.ElapsedMilliseconds - elapsedMilliseconds;
                T2D.Hook();
                SceneManager.sceneLoaded += OnSceneLoaded;
                menu = new Menu();
                // [iOS] the loader never dispatches Update/OnGUI to the plugin component,
                // so an independent heartbeat object drives the mod from here on.
                Heart.Start(this);
                SkinScreen.Init(menu, Heart.Host(this));
                openFromMenu = delegate(Selectable button)
                {
                        if (SkinScreen.Open(button))
                        {
                                return;
                        }
                        if (Plugin.Mobile)
                        {
                                // [iOS r4] the IMGUI window is not dispatched by the iOS loader,
                                // so opening it would be an invisible menu; say why instead
                                Plugin.Log.LogWarning("Exuvia [mobile]: the in-game skins screen did not open (" + SkinScreen.LastOpenFail + ") - open the pause menu and tap «Skins» again.");
                                return;
                        }
                        menu.OpenFrom(button);
                };
                if (Mobile)
                {
                        // [iOS r5] no floating button anymore (see MenuHook r5 note):
                        // the pause-menu and main-menu «Skins» buttons are the entry points
                }
                Engine.Request();
                TextEngine.Tick();
                SoundEngine.Tick();
                Log.LogInfo("Exuvia 1.1.3: скины лежат в " + Installer.SkinsDir + " (старые папки тоже читаются), скинов Customizer " + PackStore.Packs.Count + ", включено " + PackStore.EnabledCount + "; Stitchwork-паков " + StitchStore.Packs.Count + ", включено " + StitchStore.EnabledCount + ".");
                foreach (StitchPack pack in StitchStore.Packs)
                {
                        foreach (string problem in pack.Problems)
                        {
                                Log.LogWarning("Exuvia: " + pack.Name + ": " + problem);
                        }
                }
                foreach (StitchPack pack2 in StitchStore.Packs)
                {
                        if (pack2.Enabled && pack2.Sheets != null)
                        {
                                Log.LogInfo("Exuvia: " + pack2.Name + ": целых листов (Spritesheets) " + pack2.SheetCount + ", целых текстур меню и интерфейса " + pack2.WholeTextures + ((pack2.VideoDirs > 0) ? ", есть заставки" : "") + ".");
                        }
                }
                long elapsedMilliseconds2 = stopwatch.ElapsedMilliseconds;
                Log.LogInfo("Exuvia: запуск мода занял " + elapsedMilliseconds2 + " мс (папка Skins " + num + ", скины Customizer " + num2 + ", скины Stitchwork " + num3 + ", остальное " + (elapsedMilliseconds2 - num - num2 - num3) + "); картинок открыто ради размера: " + PngSizes.HeaderReads + ", отдельных запросов к диску про файл: " + FileLister.SingleStats);
                Log.LogInfo("Exuvia: видеопамять " + SystemInfo.graphicsMemorySize + " МБ (" + SystemInfo.graphicsDeviceName + "), обычная память " + SystemInfo.systemMemorySize + " МБ, ядер процессора " + Environment.ProcessorCount + "; картинки скинов расшифровываются " + (Engine.Background ? ("в фоне, потоков до " + DecodeJobs.MaxThreads) : "в главном потоке") + "; про запас под недавние скины оставляю до " + Spare.BudgetMb + " МБ.");
        }

        private void SaveSizesSoon()
        {
                if (!PngSizes.Dirty)
                {
                        sizesCount = -1;
                        return;
                }
                float unscaledTime = Time.unscaledTime;
                if (PngSizes.Count != sizesCount)
                {
                        sizesCount = PngSizes.Count;
                        sizesSaveAt = unscaledTime + 3f;
                }
                else if (!(unscaledTime < sizesSaveAt))
                {
                        SaveSizes();
                }
        }

        private void SaveSizes()
        {
                if (PngSizes.Dirty)
                {
                        int headerReads = PngSizes.HeaderReads;
                        string text = PngSizes.Save();
                        sizesCount = -1;
                        if (text != null)
                        {
                                Log.LogWarning("Exuvia: памятка размеров картинок не записалась: " + text);
                        }
                        else if (headerReads > sizesLogged)
                        {
                                Log.LogInfo("Exuvia: размеры картинок запомнены (записей " + PngSizes.Count + ", в этот запуск открыто файлов: " + headerReads + ").");
                        }
                        sizesLogged = headerReads;
                }
        }

        private void OnApplicationQuit()
        {
                HotReload.Stop();
                if (!off)
                {
                        Engine.Shutdown();
                        SaveSizes();
                }
        }

        internal static int AutoSpareMb(int vramMb, int ramMb)
        {
                if (Mobile)
                {
                        // [iOS r7] phones share RAM with the GPU and jetsam-kill apps;
                        // keep no video-memory reserve for recently disabled skins
                        return 0;
                }
                if (vramMb <= 0)
                {
                        return 512;
                }
                if (vramMb < 3000)
                {
                        return 0;
                }
                int a = Mathf.Min(vramMb / 5, 1536);
                if (ramMb > 0)
                {
                        a = Mathf.Min(a, ramMb / 8);
                }
                return Mathf.Max(a, 0);
        }

        private static bool EnsureWritable(string dir)
        {
                try
                {
                        Directory.CreateDirectory(dir);
                        File.WriteAllText(Path.Combine(dir, "exuvia-write-test.tmp"), "ok");
                        File.Delete(Path.Combine(dir, "exuvia-write-test.tmp"));
                        return true;
                }
                catch (Exception)
                {
                        return false;
                }
        }

        private static void ApplyKeepRecent()
        {
                int num = keepRecentMb.Value;
                if (num < 0)
                {
                        num = AutoSpareMb(SystemInfo.graphicsMemorySize, SystemInfo.systemMemorySize);
                }
                Spare.BudgetMb = num;
        }

        private void MoveFromOldName()
        {
                try
                {
                        string text = Path.Combine(Paths.ConfigPath, "sova.wardrobe.cfg");
                        string text2 = Path.Combine(Paths.ConfigPath, "sova.exuvia.cfg");
                        if (File.Exists(text) && !File.Exists(text2))
                        {
                                File.Copy(text, text2);
                                base.Config.Reload();
                                Log.LogInfo("Exuvia: настройки взяты из прежнего sova.wardrobe.cfg.");
                        }
                        string text3 = Path.Combine(Paths.ConfigPath, "sova.wardrobe.stitch.txt");
                        string text4 = Path.Combine(Paths.ConfigPath, "sova.exuvia.stitch.txt");
                        if (File.Exists(text3) && !File.Exists(text4))
                        {
                                File.Copy(text3, text4);
                        }
                        string text5 = Path.Combine(Paths.CachePath, "Wardrobe");
                        string text6 = Path.Combine(Paths.CachePath, "Exuvia");
                        if (Directory.Exists(text5) && !Directory.Exists(text6))
                        {
                                Directory.Move(text5, text6);
                        }
                }
                catch (Exception ex)
                {
                        Log.LogWarning("Exuvia: не удалось забрать настройки прежней версии (" + ex.Message + ").");
                }
        }

        private static void InstallNewSkins()
        {
                try
                {
                        Installer.Scan();
                        if (!Installer.HasNew)
                        {
                                return;
                        }
                        Stopwatch stopwatch = Stopwatch.StartNew();
                        List<string> list = new List<string>();
                        List<string> list2 = new List<string>();
                        Installer.ProcessAll(list, list2);
                        if (list.Count > 0)
                        {
                                Log.LogInfo("Exuvia: из папки Skins установлено: " + string.Join(", ", list.ToArray()) + " (" + stopwatch.ElapsedMilliseconds + " мс)");
                        }
                        foreach (string item in list2)
                        {
                                Log.LogWarning("Exuvia: из папки Skins не установлено: " + item);
                        }
                        if (Installer.SkippedDlls.Count > 0)
                        {
                                Log.LogInfo("Exuvia: в архивах скинов были свои моды авторов (" + string.Join(", ", Installer.SkippedDlls.ToArray()) + ") — их не ставлю: это чужой код. Нужны — положите их в BepInEx\\plugins сами (архив лежит в Skins\\_installed).");
                        }
                }
                catch (Exception ex)
                {
                        Log.LogWarning("Exuvia: не удалось разобрать папку Skins: " + ex.Message);
                }
        }

        private void Start()
        {
                if (!off)
                {
                        T2D.Hook();
                        T2D.EnableOwn();
                        VideoHook.Enable();
                }
        }

        private void OnDestroy()
        {
                if (!off)
                {
                        SceneManager.sceneLoaded -= OnSceneLoaded;
                        SaveSizes();
                        if (menu != null)
                        {
                                menu.Shutdown();
                        }
                        SkinScreen.Shutdown();
                }
        }

        internal static bool CustomizerLoaded()
        {
                try
                {
                        return Chainloader.PluginInfos.ContainsKey("customizer");
                }
                catch (Exception)
                {
                        return false;
                }
        }

        internal void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
                Stopwatch stopwatch = Stopwatch.StartNew();
                int headerReads = PngSizes.HeaderReads;
                T2D.Prune();
                T2D.Rescan();
                VideoHook.OnSceneLoaded();
                // [iOS r7] a scene load does no picture work at all on mobile: everything
                // is requested and the paced per-frame ticks apply it. Desktop keeps the
                // synchronous scene-load path (fast with JIT + background decode).
                if (Mobile)
                {
                        Engine.Request();
                        SpriteEngine.Request();
                        T2DEngine.OnSceneLoaded();
                        TextEngine.Request();
                        SoundEngine.Request();
                        RecolorEngine.Request();
                }
                else
                {
                        Engine.Apply(double.MaxValue);
                        SpriteEngine.Request();
                        SpriteEngine.Tick(double.MaxValue);
                        SpriteEngine.Tick(0.0);
                        T2DEngine.OnSceneLoaded();
                        T2DEngine.Tick(double.MaxValue);
                        TextEngine.Request();
                        SoundEngine.Request();
                        RecolorEngine.Request();
                }
                float unscaledTime = Time.unscaledTime;
                again1 = unscaledTime + 0.6f;
                again2 = unscaledTime + 2.5f;
                if (stopwatch.ElapsedMilliseconds >= 200)
                {
                        Log.LogInfo("Exuvia: при загрузке сцены " + scene.name + " скины заняли " + stopwatch.ElapsedMilliseconds + " мс (картинок открыто ради размера: " + (PngSizes.HeaderReads - headerReads) + ").");
                }
        }

        private bool MenuKeyIsDown()
        {
                try
                {
                        return menuKey.Value.IsDown();
                }
                catch (Exception)
                {
                        // [iOS r4] never let one bad key read kill the frame; disable the
                        // hotkey for this session instead (on mobile the menu opens by UI)
                        keyBroken = true;
                        return false;
                }
        }

        internal void UpdateBody()
        {
                if (off)
                {
                        return;
                }
                long timestamp = Stopwatch.GetTimestamp();
                // [iOS r4] r3 died right here every frame: KeyboardShortcut.IsDown() reads
                // Input.GetKey(KeyCode.Backslash), and the iOS loader's input bridge rejects
                // keyboard KeyCodes ("Invalid KeyCode enum"), so the exception aborted the
                // WHOLE UpdateBody - every texture engine and the menu buttons never ran.
                // Touch devices have no menu hotkey at all: skip the read on mobile.
                if (!keyBroken && !Plugin.Mobile && !SkinScreen.IsOpen && MenuKeyIsDown())
                {
                        menu.Toggle();
                }
                // [iOS r4] every subsystem is isolated: one throwing system must not
                // starve the others the way the single bad key read did in r3
                try
                {
                        menu.Update();
                }
                catch (Exception ex)
                {
                        WarnPart("menu", ex);
                }
                try
                {
                        MenuHook.Tick(openFromMenu);
                        SkinScreen.Tick();
                }
                catch (Exception ex2)
                {
                        WarnPart("menu buttons", ex2);
                }
                try
                {
                        float unscaledTime = Time.unscaledTime;
                        if (again1 > 0f && unscaledTime >= again1)
                        {
                                again1 = 0f;
                                Engine.Request();
                                SpriteEngine.Request();
                                T2DEngine.Request();
                                RecolorEngine.Request();
                                T2D.Rescan();
                        }
                        if (again2 > 0f && unscaledTime >= again2)
                        {
                                again2 = 0f;
                                Engine.Request();
                                SpriteEngine.Request();
                                T2DEngine.Request();
                                RecolorEngine.Request();
                                T2D.Rescan();
                        }
                }
                catch (Exception ex3)
                {
                        WarnPart("rescan timers", ex3);
                }
                try
                {
                        Engine.Tick(12.0);
                        T2D.Tick();
                        Preview.Tick();
                        SkinDump.Tick();
                        HotReload.Tick();
                }
                catch (Exception ex4)
                {
                        WarnPart("engines", ex4);
                }
                long timestamp2 = Stopwatch.GetTimestamp();
                try
                {
                        SpriteEngine.Tick(12.0);
                }
                catch (Exception ex5)
                {
                        WarnPart("sprites", ex5);
                }
                long timestamp4 = Stopwatch.GetTimestamp();
                try
                {
                        TextEngine.Tick();
                        SoundEngine.Tick();
                        RecolorEngine.Tick();
                        SaveSizesSoon();
                        ReportSwaps();
                }
                catch (Exception ex6)
                {
                        WarnPart("misc", ex6);
                }
                long timestamp5 = Stopwatch.GetTimestamp();
                loadMenu += timestamp2 - timestamp;
                loadOther += timestamp5 - timestamp4;
                frameTicks = timestamp5 - timestamp;
        }

        private int warnCount;

        private void WarnPart(string what, Exception ex)
        {
                warnCount++;
                if (warnCount <= 3 || warnCount % 900 == 0)
                {
                        Log.LogWarning("Exuvia [mobile]: tick part '" + what + "' failed: " + ex.GetType().Name + ": " + ex.Message);
                }
        }

        private static bool keyBroken;

        private void Update()
        {
                if (!off && !Heart.Running)
                {
                        UpdateBody();
                }
        }

        private void CloseFrame(long lateTicks)
        {
                loadT2D += lateTicks;
                long num = frameTicks + lateTicks;
                frameTicks = 0L;
                totalTicks += num;
                if (num > worstTicks)
                {
                        worstTicks = num;
                }
                loadFrames++;
                float unscaledTime = Time.unscaledTime;
                if (loadReportAt <= 0f)
                {
                        loadReportAt = unscaledTime + 30f;
                }
                else if (!(unscaledTime < loadReportAt))
                {
                        if (logFrameLoad.Value && loadFrames > 0)
                        {
                                double num2 = 1000.0 / (double)Stopwatch.Frequency;
                                double num3 = loadFrames;
                                double num4 = (double)T2DEngine.HookTicks * num2;
                                double num5 = (double)totalTicks * num2 / num3 + num4 / num3;
                                Log.LogInfo("Exuvia: нагрузка на кадр за " + 30f.ToString("0") + " с (" + (num3 / 30.0).ToString("0") + " кадров/с): в среднем " + num5.ToString("0.00") + " мс, худший кадр " + ((double)worstTicks * num2).ToString("0.0") + " мс. По частям, мс на кадр: картинки T2D " + ((double)loadT2D * num2 / num3).ToString("0.00") + ", перехват смены картинок " + (num4 / num3).ToString("0.00") + " (" + ((double)T2DEngine.HookCalls / num3).ToString("0") + " раз за кадр), спрайты " + ((double)loadSprites * num2 / num3).ToString("0.00") + ", атласы " + ((double)loadAtlas * num2 / num3).ToString("0.00") + ", меню " + ((double)loadMenu * num2 / num3).ToString("0.00") + ", прочее " + ((double)loadOther * num2 / num3).ToString("0.00") + ".");
                        }
                        loadMenu = (loadAtlas = (loadSprites = (loadOther = (loadT2D = (worstTicks = (totalTicks = 0L))))));
                        loadFrames = 0;
                        T2DEngine.HookCalls = 0;
                        T2DEngine.HookTicks = 0L;
                        loadReportAt = unscaledTime + 30f;
                }
        }

        private void ReportSwaps()
        {
                if (T2D.SwapCount != swapsLogged)
                {
                        float unscaledTime = Time.unscaledTime;
                        if (T2D.SwapCount != swapsSeen)
                        {
                                swapsSeen = T2D.SwapCount;
                                swapsQuietAt = unscaledTime + 2f;
                        }
                        else if (!(unscaledTime < swapsQuietAt))
                        {
                                Log.LogInfo("Exuvia: подмена текстур меню и интерфейса: " + (T2D.SwapCount - swapsLogged) + " шт. за " + (T2D.SwapMs - swapMsLogged).ToString("0") + " мс.");
                                swapsLogged = T2D.SwapCount;
                                swapMsLogged = T2D.SwapMs;
                        }
                }
        }

        internal void LateUpdateBody()
        {
                if (!off)
                {
                        long timestamp = Stopwatch.GetTimestamp();
                        menu.KeepCursor();
                        T2DEngine.Tick(4.0);
                        CloseFrame(Stopwatch.GetTimestamp() - timestamp);
                }
        }

        private void LateUpdate()
        {
                if (!off && !Heart.Running)
                {
                        LateUpdateBody();
                }
        }

        internal void OnGuiBody()
        {
                if (!off)
                {
                        if (menu.Open)
                        {
                                menu.Draw();
                        }
                        else if (!SkinScreen.IsOpen)
                        {
                                MenuHook.DrawOverlay(windowOpen: false);
                        }
                }
        }

        private void OnGUI()
        {
                if (!off && !Heart.Running)
                {
                        OnGuiBody();
                }
        }
}
