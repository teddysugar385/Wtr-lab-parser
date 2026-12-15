using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Exuvia;

internal sealed class Menu
{
        private sealed class Row
        {
                internal string Key;

                internal PackInfo P;

                internal StitchPack S;

                internal ArchiveInfo A;

                internal bool Enabled
                {
                        get
                        {
                                if (P == null)
                                {
                                        if (S != null)
                                        {
                                                return S.Enabled;
                                        }
                                        return false;
                                }
                                return P.Enabled;
                        }
                }
        }

        internal const float RefHeight = 1080f;

        private const float WindowW = 1240f;

        private const float WindowH = 820f;

        private const float ListW = 740f;

        private const float RowH = 36f;

        private static readonly Color ColOn = new Color(0.55f, 1f, 0.6f);

        private static readonly Color ColSelected = new Color(0.55f, 0.85f, 1f);

        private static readonly Color ColWarn = new Color(1f, 0.55f, 0.45f);

        private static readonly Color ColInstall = new Color(1f, 0.9f, 0.55f);

        internal bool Open;

        private static Menu current;

        internal static bool AnyOpen
        {
                get
                {
                        Menu menu = current;
                        return menu != null && menu.Open;
                }
        }

        private Vector2 scrollList;

        private string selectedKey = "";

        private string status = "";

        private Action queued;

        private readonly List<Row> rows = new List<Row>();

        private readonly Dictionary<string, string> dllNotes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private int laterAtFrame = -1;

        private Action later;

        private Selectable returnTo;

        private bool cursorWasVisible;

        private CursorLockMode cursorWasLocked;

        private HeroController blockedHero;

        private InputHandler pauseHeld;

        private int pauseBackAtFrame = -1;

        private readonly ClickBlocker blocker = new ClickBlocker();

        private GUIStyle windowStyle;

        private GUIStyle titleStyle;

        private GUIStyle headStyle;

        private GUIStyle labelStyle;

        private GUIStyle dimStyle;

        private GUIStyle textStyle;

        private GUIStyle warnStyle;

        private GUIStyle buttonStyle;

        private GUIStyle rowStyle;

        private Texture2D windowTex;

        private Texture2D shadeTex;

        internal int ItemCount => rows.Count;

        internal bool AnyEnabled
        {
                get
                {
                        foreach (Row row in rows)
                        {
                                if (row.Enabled)
                                {
                                        return true;
                                }
                        }
                        return false;
                }
        }

        internal string Status => status;

        internal void Toggle()
        {
                if (Open)
                {
                        Close();
                }
                else
                {
                        Show();
                }
        }

        internal void OpenFrom(Selectable button)
        {
                if (!Open)
                {
                        Show();
                        returnTo = button;
                }
        }

        private void Show()
        {
                current = this;
                Open = true;
                status = "";
                Reload();
                if (Installer.HasNew)
                {
                        AutoInstall();
                }
                cursorWasVisible = Cursor.visible;
                cursorWasLocked = Cursor.lockState;
                blockedHero = HeroController.SilentInstance;
                if ((UnityEngine.Object)(object)blockedHero != null)
                {
                        blockedHero.AddInputBlocker((object)this);
                }
                blocker.Show();
                HoldPause();
        }

        private void HoldPause()
        {
                try
                {
                        pauseBackAtFrame = -1;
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

        private void ReleasePause(bool now)
        {
                if ((UnityEngine.Object)(object)pauseHeld == null)
                {
                        pauseBackAtFrame = -1;
                        return;
                }
                if (!now)
                {
                        pauseBackAtFrame = Time.frameCount + 3;
                        return;
                }
                try
                {
                        pauseHeld.AllowPause();
                }
                catch (Exception)
                {
                }
                pauseHeld = null;
                pauseBackAtFrame = -1;
        }

        internal void Shutdown()
        {
                Open = false;
                ReleasePause(now: true);
        }

        internal void Close()
        {
                if (!Open)
                {
                        return;
                }
                Open = false;
                if ((UnityEngine.Object)(object)blockedHero != null)
                {
                        blockedHero.RemoveInputBlocker((object)this);
                }
                blockedHero = null;
                blocker.Hide();
                ReleasePause(now: false);
                Cursor.visible = cursorWasVisible;
                Cursor.lockState = cursorWasLocked;
                Selectable selectable = returnTo;
                returnTo = null;
                try
                {
                        if (selectable != null && selectable.gameObject.activeInHierarchy && selectable.interactable)
                        {
                                selectable.Select();
                        }
                }
                catch (Exception)
                {
                }
        }

        private void Reload()
        {
                Stopwatch stopwatch = Stopwatch.StartNew();
                PackStore.Scan();
                StitchStore.Scan();
                Installer.Scan();
                if (stopwatch.ElapsedMilliseconds > 100)
                {
                        Plugin.Log.LogInfo("Exuvia: перечитывание списка скинов заняло " + stopwatch.ElapsedMilliseconds + " мс.");
                }
                BuildRows();
                Engine.Request();
                SpriteEngine.Request();
                RequestExtras();
        }

        private static void RequestExtras()
        {
                T2DEngine.Request();
                TextEngine.Request();
                SoundEngine.Request();
                RecolorEngine.Request();
        }

        private void BuildRows()
        {
                rows.Clear();
                dllNotes.Clear();
                foreach (PackInfo pack in PackStore.Packs)
                {
                        rows.Add(new Row
                        {
                                Key = "c:" + pack.Name,
                                P = pack
                        });
                }
                foreach (StitchPack pack2 in StitchStore.Packs)
                {
                        rows.Add(new Row
                        {
                                Key = "s:" + pack2.Name,
                                S = pack2
                        });
                }
                foreach (ArchiveInfo archive in Installer.Archives)
                {
                        rows.Add(new Row
                        {
                                Key = "z:" + archive.FileName,
                                A = archive
                        });
                }
        }

        // [iOS r4] Input.GetKeyDown(KeyCode.Escape) throws "Invalid KeyCode enum" on the
        // iOS input bridge; guard it so the menu update can never die on touch devices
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

        internal void Update()
        {
                if (Open && (UnityEngine.Object)(object)blockedHero == null && (UnityEngine.Object)(object)HeroController.SilentInstance != null)
                {
                        blockedHero = HeroController.SilentInstance;
                        blockedHero.AddInputBlocker((object)this);
                }
                if (!Open && pauseBackAtFrame >= 0 && Time.frameCount >= pauseBackAtFrame)
                {
                        ReleasePause(now: true);
                }
                if (Open && !Plugin.Mobile && EscDown())
                {
                        Close();
                        return;
                }
                if (queued != null)
                {
                        Action action = queued;
                        queued = null;
                        action();
                }
                if (laterAtFrame >= 0 && Time.frameCount >= laterAtFrame)
                {
                        laterAtFrame = -1;
                        Action action2 = later;
                        later = null;
                        action2?.Invoke();
                }
        }

        private void Later(Action action)
        {
                later = action;
                laterAtFrame = Time.frameCount + 2;
        }

        internal void KeepCursor()
        {
                if (Open)
                {
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                }
        }

        private void Toggle(PackInfo pack)
        {
                bool flag = !pack.Enabled;
                bool value = Plugin.ExclusiveOnConflict.Value;
                HashSet<string> before = PackStore.Texture2DDirs();
                List<string> list = new List<string>();
                string text = PackStore.SetEnabled(pack, flag, value, list);
                if (text != null)
                {
                        status = L.T("Не вышло: ", "Failed: ") + text;
                        return;
                }
                if (flag && value)
                {
                        foreach (StitchPack pack2 in StitchStore.Packs)
                        {
                                if (pack2.Enabled && StitchStore.Shares(pack2, pack.CollectionNames()))
                                {
                                        StitchStore.SetEnabled(pack2, on: false);
                                        list.Add(pack2.Name);
                                }
                        }
                }
                selectedKey = "c:" + pack.Name;
                Engine.Request();
                SpriteEngine.Request();
                RequestExtras();
                string text2;
                if (flag)
                {
                        text2 = L.T("Включён: ", "Enabled: ") + pack.Name;
                        if (list.Count > 0)
                        {
                                text2 = text2 + L.T(". Выключен: ", ". Disabled: ") + string.Join(", ", list.ToArray());
                        }
                        text2 += ".";
                }
                else
                {
                        text2 = L.T("Выключен: ", "Disabled: ") + pack.Name + ".";
                }
                TexturesChanged(before, out var gained, out var lost);
                if (gained || lost)
                {
                        text2 += MenuTextures(text2, gained, lost);
                }
                status = text2;
        }

        private static void TexturesChanged(HashSet<string> before, out bool gained, out bool lost)
        {
                HashSet<string> hashSet = PackStore.Texture2DDirs();
                gained = false;
                lost = false;
                foreach (string item in hashSet)
                {
                        if (!before.Contains(item))
                        {
                                gained = true;
                        }
                }
                foreach (string item2 in before)
                {
                        if (!hashSet.Contains(item2))
                        {
                                lost = true;
                        }
                }
        }

        private void Toggle(StitchPack pack)
        {
                bool flag = !pack.Enabled;
                List<string> list = new List<string>();
                HashSet<string> before = PackStore.Texture2DDirs();
                if (flag && Plugin.ExclusiveOnConflict.Value)
                {
                        foreach (StitchPack pack2 in StitchStore.Packs)
                        {
                                if (pack2 != pack && pack2.Enabled && StitchStore.Shares(pack2, pack.Collections))
                                {
                                        StitchStore.SetEnabled(pack2, on: false);
                                        list.Add(pack2.Name);
                                }
                        }
                        foreach (PackInfo item in new List<PackInfo>(PackStore.Packs))
                        {
                                if (item.Enabled && StitchStore.Shares(pack, item.CollectionNames()))
                                {
                                        PackStore.SetEnabled(item, on: false, exclusive: false, new List<string>());
                                        list.Add(item.Name);
                                }
                        }
                }
                string text = StitchStore.SetEnabled(pack, flag);
                selectedKey = "s:" + pack.Name;
                Engine.Request();
                SpriteEngine.Request();
                RequestExtras();
                string text2 = (flag ? L.T("Включён: ", "Enabled: ") : L.T("Выключен: ", "Disabled: ")) + pack.Name + ".";
                if (list.Count > 0)
                {
                        text2 = text2 + L.T(" Выключен: ", " Disabled: ") + string.Join(", ", list.ToArray()) + ".";
                }
                if (flag)
                {
                        text2 += L.T(" Спрайты загружаются.", " Sprites are loading.");
                }
                TexturesChanged(before, out var gained, out var lost);
                if (gained || lost)
                {
                        text2 += MenuTextures(text2, gained, lost);
                }
                if (text != null)
                {
                        text2 = text2 + L.T(" Выбор не сохранился: ", " The choice was not saved: ") + text;
                }
                status = text2;
        }

        private void AutoInstall()
        {
                status = L.T("В папке Skins есть новое, устанавливаю — игра может замереть на несколько секунд…", "Found new items in the Skins folder, installing — the game may freeze for a few seconds…");
                Later(delegate
                {
                        List<string> list = new List<string>();
                        List<string> list2 = new List<string>();
                        Installer.ProcessAll(list, list2);
                        Preview.Forget();
                        Reload();
                        string text = "";
                        if (list.Count > 0)
                        {
                                text = L.T("Установлено: ", "Installed: ") + string.Join(", ", list.ToArray()) + L.T(". Скин выключен — нажми «Включить».", ". The skin is off — press Enable.");
                                string text2 = list[0];
                                foreach (Row row in rows)
                                {
                                        if (row.P == null || !(row.P.Name == text2))
                                        {
                                                if (row.S == null)
                                                {
                                                        continue;
                                                }
                                                if (!(row.S.Name == text2))
                                                {
                                                        string dir = row.S.Dir;
                                                        char directorySeparatorChar = Path.DirectorySeparatorChar;
                                                        string text3 = directorySeparatorChar.ToString();
                                                        directorySeparatorChar = Path.DirectorySeparatorChar;
                                                        if (dir.IndexOf(text3 + text2 + directorySeparatorChar, StringComparison.OrdinalIgnoreCase) < 0)
                                                        {
                                                                continue;
                                                        }
                                                }
                                        }
                                        selectedKey = row.Key;
                                        break;
                                }
                        }
                        if (Installer.SkippedDlls.Count > 0)
                        {
                                text = text + ((text.Length > 0) ? " " : "") + SkippedText(string.Join(", ", Installer.SkippedDlls.ToArray()));
                        }
                        if (list2.Count > 0)
                        {
                                foreach (string item in list2)
                                {
                                        Plugin.Log.LogWarning("Exuvia: не установлено: " + item);
                                }
                                text = text + ((text.Length > 0) ? " " : "") + L.T("Не установлено: ", "Not installed: ") + list2[0] + ((list2.Count > 1) ? (L.T(" (и ещё ", " (and ") + (list2.Count - 1) + ")") : "");
                        }
                        status = text;
                });
        }

        private void RetryInstall()
        {
                Installer.ForgetFailures();
                AutoInstall();
        }

        private void DisableAll()
        {
                bool flag = PackStore.Texture2DDirs().Count > 0;
                string text = PackStore.DisableAll();
                string text2 = StitchStore.DisableAll();
                Engine.Request();
                SpriteEngine.Request();
                RequestExtras();
                if (text != null || text2 != null)
                {
                        status = L.T("Не вышло: ", "Failed: ") + (text ?? text2);
                        return;
                }
                status = L.T("Все скины выключены (обычные текстуры).", "All skins off (vanilla textures).");
                if (flag)
                {
                        status += MenuTextures(status, gained: false, lost: true);
                }
        }

        private string MenuTextures(string note, bool gained, bool lost)
        {
                string restartNote = L.T(" Меню и интерфейс станут обычными после перезапуска игры.", " Menus and UI go back to normal after a game restart.");
                if (!gained)
                {
                        if (!T2D.Available())
                        {
                                return "";
                        }
                        if (!T2D.CanRestore)
                        {
                                return restartNote;
                        }
                }
                Later(delegate
                {
                        string text = T2D.Reload();
                        string text2 = ((text != null) ? (L.T(" Меню и интерфейс не применились: ", " Menus and UI failed: ") + text) : ((!gained) ? L.T(" Меню и интерфейс снова обычные.", " Menus and UI are back to normal.") : L.T(" Меню и интерфейс применены.", " Menus and UI applied.")));
                        if (text == null && lost && !T2D.CanRestore)
                        {
                                text2 += restartNote;
                        }
                        status = note + text2;
                });
                if (!gained)
                {
                        return L.T(" Возвращаю обычные меню и интерфейс…", " Restoring the normal menus and UI…");
                }
                return L.T(" Применяю меню и интерфейс, это может занять несколько секунд…", " Applying menus and UI, this can take a few seconds…");
        }

        private void Rescan()
        {
                Reload();
                status = L.T("Список обновлён", "List refreshed");
                if (Installer.HasNew)
                {
                        AutoInstall();
                }
        }

        internal void Draw()
        {
                EnsureStyles();
                KeepCursor();
                float num = (float)Screen.height / 1080f;
                Matrix4x4 matrix = GUI.matrix;
                GUI.matrix = Matrix4x4.Scale(new Vector3(num, num, 1f));
                float num2 = (float)Screen.width / num;
                GUI.DrawTexture(new Rect(0f, 0f, num2, 1080f), shadeTex);
                Rect position = new Rect((num2 - 1240f) / 2f, 130f, 1240f, 820f);
                GUI.Box(position, GUIContent.none, windowStyle);
                GUILayout.BeginArea(new Rect(position.x + 22f, position.y + 16f, position.width - 44f, position.height - 32f));
                GUILayout.Label(L.T("Exuvia — скины", "Exuvia — skins"), titleStyle);
                if (Plugin.CustomizerLoaded())
                {
                        GUILayout.Label(L.T("Customizer.dll всё ещё загружен. Exuvia его заменяет: переименуй Customizer.dll в .off, иначе работа дублируется.", "Customizer.dll is still loaded. Exuvia replaces it: rename Customizer.dll to .off or the work is done twice."), warnStyle);
                }
                GUILayout.Space(6f);
                Row row = null;
                foreach (Row row2 in rows)
                {
                        if (row2.Key == selectedKey)
                        {
                                row = row2;
                        }
                }
                GUILayout.BeginHorizontal();
                DrawList();
                GUILayout.Space(18f);
                GUILayout.BeginVertical();
                GUILayout.Label(L.T("О скине", "Skin info"), headStyle);
                if (row == null)
                {
                        GUILayout.Label(L.T("Выбери скин слева.", "Pick a skin on the left."), dimStyle);
                }
                else if (row.P != null)
                {
                        DrawDetails(row.P);
                }
                else if (row.S != null)
                {
                        DrawDetails(row.S);
                }
                else
                {
                        DrawDetails(row.A);
                }
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
                GUILayout.FlexibleSpace();
                DrawFooter();
                GUILayout.EndArea();
                GUI.matrix = matrix;
        }

        private void DrawList()
        {
                GUILayout.BeginVertical(GUILayout.Width(740f));
                GUILayout.Label(L.T("Скины", "Skins"), headStyle);
                scrollList = GUILayout.BeginScrollView(scrollList, GUILayout.Height(470f));
                for (int i = 0; i < rows.Count; i++)
                {
                        Row row = rows[i];
                        GUILayout.BeginHorizontal();
                        string text = ((row.P != null) ? ((row.Enabled ? "[x]  " : "[  ]  ") + row.P.Name) : ((row.S == null) ? (L.T("не установлено:  ", "not installed:  ") + row.A.FileName) : ((row.Enabled ? "[x]  " : "[  ]  ") + row.S.Name + "   · Stitchwork")));
                        GUI.backgroundColor = ((row.Key == selectedKey) ? ColSelected : Color.white);
                        if (GUILayout.Button(text, rowStyle))
                        {
                                selectedKey = row.Key;
                        }
                        Row target = row;
                        if (row.A != null)
                        {
                                GUI.backgroundColor = ColInstall;
                                if (GUILayout.Button(L.T("Повторить", "Retry"), buttonStyle, GUILayout.Width(170f)))
                                {
                                        selectedKey = row.Key;
                                        queued = RetryInstall;
                                }
                        }
                        else
                        {
                                GUI.backgroundColor = (row.Enabled ? ColOn : Color.white);
                                if (GUILayout.Button(row.Enabled ? L.T("Выключить", "Disable") : L.T("Включить", "Enable"), buttonStyle, GUILayout.Width(170f)))
                                {
                                        if (target.P != null)
                                        {
                                                queued = delegate
                                                {
                                                        Toggle(target.P);
                                                };
                                        }
                                        else
                                        {
                                                queued = delegate
                                                {
                                                        Toggle(target.S);
                                                };
                                        }
                                }
                        }
                        GUI.backgroundColor = Color.white;
                        GUILayout.EndHorizontal();
                }
                if (rows.Count == 0)
                {
                        GUILayout.Label(L.T("Скинов нет. Кинь скин (zip, rar, 7z или папку) в папку Skins в папке игры и нажми «Обновить список».", "No skins. Drop a skin (zip, rar, 7z or a folder) into the Skins folder in the game folder and press Refresh list."), textStyle);
                }
                GUILayout.EndScrollView();
                GUILayout.Label(L.T("Новый скин: кинь zip, rar, 7z или папку в Skins (в папке игры) — установится сам.", "New skin: drop a zip, rar, 7z or a folder into Skins (in the game folder) — it installs itself."), dimStyle);
                GUILayout.EndVertical();
        }

        private void DrawDetails(PackInfo pack)
        {
                GUILayout.Label(pack.Name, labelStyle);
                GUILayout.Label(L.T("Формат Customizer. Состояние: ", "Customizer format. State: ") + (pack.Enabled ? L.T("включён", "enabled") : L.T("выключен", "disabled")), dimStyle);
                GUILayout.Label(L.T("Коллекций: ", "Collections: ") + pack.CollectionCount + L.T(",  файлов: ", ",  files: ") + pack.FileCount + ",  " + ((double)pack.Bytes / 1048576.0).ToString("0.0") + L.T(" МБ", " MB"), dimStyle);
                GUILayout.Space(4f);
                GUILayout.Label(L.T("Заменяет: ", "Replaces: ") + Summary(pack.CollectionNames(), pack.Texture2DCount > 0), textStyle);
                if (pack.Texture2DCount > 0)
                {
                        GUILayout.Space(4f);
                        GUILayout.Label(L.T("Есть папка Texture2D (" + pack.Texture2DCount + " файлов: меню, интерфейс, часть Хорнет).", "Has a Texture2D folder (" + pack.Texture2DCount + " files: menus, UI, part of Hornet)."), textStyle);
                }
                if (!pack.Enabled && Plugin.ExclusiveOnConflict.Value)
                {
                        List<PackInfo> list = PackStore.WouldDisable(pack);
                        if (list.Count > 0)
                        {
                                GUILayout.Space(4f);
                                GUILayout.Label(L.T("Включение выключит: ", "Enabling will disable: ") + Names(list), warnStyle);
                        }
                }
        }

        private void DrawDetails(StitchPack pack)
        {
                GUILayout.Label(pack.Name + ((pack.Author.Length > 0) ? (L.T("  — автор ", "  — by ") + pack.Author) : ""), labelStyle);
                GUILayout.Label(L.T("Формат Stitchwork. Состояние: ", "Stitchwork format. State: ") + (pack.Enabled ? L.T("включён", "enabled") : L.T("выключен", "disabled")), dimStyle);
                if (!pack.Own)
                {
                        GUILayout.Label(StitchNote() + ".", dimStyle);
                }
                if (pack.Description.Length > 0)
                {
                        GUILayout.Label(pack.Description, textStyle);
                }
                GUILayout.Label(L.T("Спрайтов: ", "Sprites: ") + pack.SpriteCount + L.T(",  коллекций: ", ",  collections: ") + pack.Collections.Count + ",  " + ((double)pack.Bytes / 1048576.0).ToString("0.0") + L.T(" МБ", " MB"), dimStyle);
                GUILayout.Space(4f);
                List<string> list = new List<string>(pack.Collections);
                list.Sort(StringComparer.OrdinalIgnoreCase);
                GUILayout.Label(L.T("Заменяет: ", "Replaces: ") + Summary(list, hasTexture2D: false), textStyle);
                StringBuilder stringBuilder = new StringBuilder();
                if (pack.SheetCount > 0)
                {
                        stringBuilder.Append(L.T("целые листы спрайтов (", "whole sprite sheets (") + pack.SheetCount + ")");
                }
                if (pack.WholeTextures > 0)
                {
                        stringBuilder.Append(((stringBuilder.Length > 0) ? ", " : "") + L.T("целые текстуры меню и интерфейса (", "whole menu and UI textures (") + pack.WholeTextures + ")");
                }
                if (pack.VideoDirs > 0)
                {
                        stringBuilder.Append(((stringBuilder.Length > 0) ? ", " : "") + L.T("заставки", "cutscene videos"));
                }
                if (pack.T2DFiles > 0)
                {
                        stringBuilder.Append(((stringBuilder.Length > 0) ? ", " : "") + L.T("картинки меню, инвентаря, фонов и эффектов (", "menu, inventory, background and effect images (") + pack.T2DFiles + ")");
                }
                if (pack.SoundFiles > 0)
                {
                        stringBuilder.Append(((stringBuilder.Length > 0) ? ", " : "") + L.T("звуки (", "sounds (") + pack.SoundFiles + ")");
                }
                if (pack.HasText)
                {
                        stringBuilder.Append(((stringBuilder.Length > 0) ? ", " : "") + L.T("тексты", "texts"));
                }
                if (pack.HasRecolor)
                {
                        stringBuilder.Append(((stringBuilder.Length > 0) ? ", " : "") + L.T("перекраска сцен", "scene recolor"));
                }
                if (stringBuilder.Length > 0)
                {
                        GUILayout.Space(4f);
                        GUILayout.Label(L.T("Также применяются: ", "Also applied: ") + stringBuilder?.ToString() + ".", textStyle);
                }
                GUILayout.Label(L.T("Свою DLL автора (если она есть в архиве) мод не ставит.", "The author's own DLL (if the archive has one) is not installed."), dimStyle);
                if (pack.Problems.Count > 0)
                {
                        GUILayout.Label(L.T("Проблемы в паке: ", "Pack problems: ") + pack.Problems.Count + L.T(" (подробности в логе)", " (see the log)"), warnStyle);
                }
        }

        private void DrawDetails(ArchiveInfo archive)
        {
                GUILayout.Label(archive.FileName, labelStyle);
                GUILayout.Label(archive.IsFolder ? L.T("Папка в Skins", "Folder in Skins") : (L.T("Архив в папке Skins,  ", "Archive in the Skins folder,  ") + ((double)archive.Len / 1048576.0).ToString("0.0") + L.T(" МБ", " MB")), dimStyle);
                if (archive.Error != null)
                {
                        GUILayout.Label(L.T("Не установилось: ", "Not installed: ") + archive.Error, warnStyle);
                        GUILayout.Label(L.T("Исправь и нажми «Повторить», либо убери это из папки Skins.", "Fix it and press Retry, or remove it from the Skins folder."), dimStyle);
                }
                else
                {
                        GUILayout.Label(L.T("Ещё не установлено. Нажми «Обновить список».", "Not installed yet. Press Refresh list."), textStyle);
                }
        }

        private void DrawFooter()
        {
                if (status.Length > 0)
                {
                        GUILayout.Label(status, textStyle);
                }
                GUILayout.Label(EngineLine(), dimStyle);
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(L.T("Всё выключить", "Disable all"), buttonStyle, GUILayout.Width(220f)))
                {
                        queued = DisableAll;
                }
                if (GUILayout.Button(L.T("Обновить список", "Refresh list"), buttonStyle, GUILayout.Width(220f)))
                {
                        queued = Rescan;
                }
                if (GUILayout.Button(L.T("Закрыть", "Close") + "  [" + Plugin.MenuKeyName + "]", buttonStyle, GUILayout.Width(220f)))
                {
                        queued = Close;
                }
                GUILayout.EndHorizontal();
        }

        private static string EngineLine()
        {
                string text = L.T("Атласов подменено: ", "Atlases replaced: ") + Engine.AppliedCount + " (~" + Engine.CachedMegabytes.ToString("0") + L.T(" МБ)", " MB)") + L.T(",  спрайтов: ", ",  sprites: ") + SpriteEngine.AppliedSprites + " (~" + SpriteEngine.Megabytes.ToString("0") + L.T(" МБ)", " MB)") + L.T(",  картинок T2D: ", ",  T2D images: ") + T2DEngine.SpriteCount + " (~" + T2DEngine.Megabytes.ToString("0") + L.T(" МБ)", " MB)");
                if (SpriteEngine.Busy)
                {
                        text = L.T("Загружаю спрайты ", "Loading sprites ") + SpriteEngine.DoneSprites + "/" + SpriteEngine.TotalSprites + "…  " + text;
                }
                else if (Engine.Pending)
                {
                        text = L.T("Загружаю текстуры…  ", "Loading textures…  ") + text;
                }
                return text;
        }

        private static string Names(List<PackInfo> list)
        {
                StringBuilder stringBuilder = new StringBuilder();
                for (int i = 0; i < list.Count; i++)
                {
                        if (i > 0)
                        {
                                stringBuilder.Append(", ");
                        }
                        stringBuilder.Append(list[i].Name);
                }
                return stringBuilder.ToString();
        }

        private static string Summary(List<string> names, bool hasTexture2D)
        {
                if (names.Count == 0)
                {
                        if (!hasTexture2D)
                        {
                                return L.T("ничего (нет подходящих файлов)", "nothing (no matching files)");
                        }
                        return L.T("только папка Texture2D (см. ниже)", "only the Texture2D folder (see below)");
                }
                StringBuilder stringBuilder = new StringBuilder();
                for (int i = 0; i < names.Count && i < 6; i++)
                {
                        if (i > 0)
                        {
                                stringBuilder.Append(", ");
                        }
                        stringBuilder.Append(names[i]);
                }
                if (names.Count > 6)
                {
                        stringBuilder.Append(L.T(" и ещё ", " and ") + (names.Count - 6) + L.T("", " more"));
                }
                return stringBuilder.ToString();
        }

        private static Texture2D Solid(Color color)
        {
                Texture2D texture2D = new Texture2D(1, 1);
                texture2D.SetPixel(0, 0, color);
                texture2D.Apply();
                texture2D.hideFlags = HideFlags.HideAndDontSave;
                return texture2D;
        }

        private void EnsureStyles()
        {
                if (windowStyle == null || !(windowTex != null))
                {
                        windowTex = Solid(new Color(0.06f, 0.07f, 0.1f, 0.96f));
                        shadeTex = Solid(new Color(0f, 0f, 0f, 0.45f));
                        windowStyle = new GUIStyle(GUI.skin.box);
                        windowStyle.normal.background = windowTex;
                        labelStyle = new GUIStyle(GUI.skin.label);
                        labelStyle.fontSize = 20;
                        labelStyle.alignment = TextAnchor.MiddleLeft;
                        labelStyle.wordWrap = false;
                        labelStyle.clipping = TextClipping.Clip;
                        labelStyle.fixedHeight = 36f;
                        labelStyle.normal.textColor = Color.white;
                        dimStyle = new GUIStyle(labelStyle);
                        dimStyle.normal.textColor = new Color(0.7f, 0.74f, 0.8f);
                        headStyle = new GUIStyle(labelStyle);
                        headStyle.fontSize = 22;
                        headStyle.fontStyle = FontStyle.Bold;
                        titleStyle = new GUIStyle(headStyle);
                        titleStyle.fontSize = 28;
                        titleStyle.fixedHeight = 42f;
                        textStyle = new GUIStyle(GUI.skin.label);
                        textStyle.fontSize = 19;
                        textStyle.wordWrap = true;
                        textStyle.alignment = TextAnchor.UpperLeft;
                        textStyle.normal.textColor = Color.white;
                        warnStyle = new GUIStyle(textStyle);
                        warnStyle.normal.textColor = ColWarn;
                        buttonStyle = new GUIStyle(GUI.skin.button);
                        buttonStyle.fontSize = 19;
                        buttonStyle.fixedHeight = 36f;
                        buttonStyle.wordWrap = false;
                        buttonStyle.clipping = TextClipping.Clip;
                        rowStyle = new GUIStyle(buttonStyle);
                        rowStyle.alignment = TextAnchor.MiddleLeft;
                }
        }

        internal string ItemName(int i)
        {
                Row row = rows[i];
                if (row.P == null)
                {
                        if (row.S == null)
                        {
                                return row.A.FileName;
                        }
                        return row.S.Name;
                }
                return row.P.Name;
        }

        internal bool ItemEnabled(int i)
        {
                return rows[i].Enabled;
        }

        internal bool ItemFailed(int i)
        {
                return rows[i].A != null;
        }

        internal Texture ItemPreview(int i)
        {
                if (i < 0 || i >= rows.Count)
                {
                        return null;
                }
                Row row = rows[i];
                if (row.P != null)
                {
                        return Preview.Get(row.P.Dir, stitch: false);
                }
                if (row.S != null)
                {
                        return Preview.Get(row.S.Dir, stitch: true);
                }
                return null;
        }

        private string DllNote(string home)
        {
                if (string.IsNullOrEmpty(home))
                {
                        return "";
                }
                if (dllNotes.TryGetValue(home, out var value))
                {
                        return value;
                }
                value = "";
                try
                {
                        string path = Path.Combine(home, "exuvia-extra.txt");
                        if (File.Exists(path))
                        {
                                string text = string.Join(", ", File.ReadAllLines(path)).Trim();
                                if (text.Length > 0)
                                {
                                        value = SkippedText(text);
                                }
                        }
                }
                catch (Exception)
                {
                }
                dllNotes[home] = value;
                return value;
        }

        private static string SkippedText(string names)
        {
                return L.T("Мод автора " + names + " не поставлен (он в архиве).", "The author's " + names + " was not installed (it is in the archive).");
        }

        internal static string StitchNote()
        {
                return L.T("Сделан для Stitchwork, полная поддержка только там", "Made for Stitchwork, fully supported only there");
        }

        internal string ItemInfo(int i)
        {
                Row row = rows[i];
                if (row.A != null)
                {
                        if (row.A.Error == null)
                        {
                                return L.T("Ещё не установлено. Нажми, чтобы установить.", "Not installed yet. Press to install.");
                        }
                        return L.T("Не установилось: ", "Not installed: ") + row.A.Error + L.T(" Нажми, чтобы повторить.", " Press to retry.");
                }
                string text = (row.Enabled ? L.T("Включён", "On") : L.T("Выключен", "Off"));
                string text2 = DllNote((row.P != null) ? row.P.Dir : Path.GetDirectoryName(row.S.Dir.TrimEnd('\\', '/')));
                if (text2.Length > 0)
                {
                        text = text + ". " + text2.TrimEnd('.');
                }
                if (row.S != null)
                {
                        string text3 = ((row.S.Description.Length > 0) ? row.S.Description : ((row.S.Author.Length > 0) ? (L.T("автор ", "by ") + row.S.Author) : ((row.S.SpriteCount > 0) ? (L.T("спрайтов: ", "sprites: ") + row.S.SpriteCount) : (L.T("листов: ", "sheets: ") + row.S.SheetCount))));
                        if (row.S.Description.Length > 0 && row.S.Author.Length > 0)
                        {
                                text3 = text3 + L.T(" — автор ", " — by ") + row.S.Author;
                        }
                        return text + ". " + (row.S.Own ? "" : (StitchNote() + ". ")) + text3;
                }
                return text + L.T(". Меняет: ", ". Changes: ") + Plainly(row.P.CollectionNames(), row.P.Texture2DCount > 0) + ".";
        }

        private static string Plainly(List<string> names, bool hasTexture2D)
        {
                bool flag = false;
                int num = 0;
                foreach (string name in names)
                {
                        if (name.StartsWith("Knight", StringComparison.OrdinalIgnoreCase) || name.IndexOf("Hornet", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                                flag = true;
                        }
                        else
                        {
                                num++;
                        }
                }
                List<string> list = new List<string>();
                if (flag)
                {
                        list.Add(L.T("Хорнет", "Hornet"));
                }
                if (hasTexture2D)
                {
                        list.Add(L.T("меню и интерфейс", "menus and UI"));
                }
                if (num > 0)
                {
                        list.Add(L.T("прочее (предметы, эффекты, враги): ", "other (items, effects, enemies): ") + num);
                }
                if (list.Count == 0)
                {
                        return L.T("ничего (нет подходящих файлов)", "nothing (no matching files)");
                }
                return string.Join(", ", list.ToArray());
        }

        internal void ItemSubmit(int i)
        {
                if (i >= 0 && i < rows.Count)
                {
                        Row row = rows[i];
                        if (row.P != null)
                        {
                                Toggle(row.P);
                        }
                        else if (row.S != null)
                        {
                                Toggle(row.S);
                        }
                        else
                        {
                                RetryInstall();
                        }
                }
        }

        internal void SubmitDisableAll()
        {
                DisableAll();
        }

        internal void Prepare()
        {
                status = "";
                Reload();
                if (Installer.HasNew)
                {
                        AutoInstall();
                }
        }

        internal static string Progress()
        {
                if (SpriteEngine.Busy)
                {
                        return L.T("Загружаю спрайты ", "Loading sprites ") + SpriteEngine.DoneSprites + "/" + SpriteEngine.TotalSprites + "…";
                }
                if (Engine.Pending)
                {
                        if (Engine.WantTotal > 0)
                        {
                                return L.T("Загружаю текстуры ", "Loading textures ") + Math.Min(Engine.WantHave, Engine.WantTotal) + "/" + Engine.WantTotal + "…";
                        }
                        return L.T("Загружаю текстуры…", "Loading textures…");
                }
                return null;
        }
}
