using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TeamCherry.Localization;
using UnityEngine;

namespace Exuvia;

internal static class TextEngine
{
        private const float CondEvery = 0.5f;

        internal static bool Enabled = true;

        private static List<string> dirs = new List<string>();

        private static string state = "";

        private static readonly Dictionary<string, Dictionary<string, string>> sheets = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static bool patched;

        private static float nextCond;

        private static bool langKnown;

        private static LanguageCode langCode;

        private static string langName = "";

        internal static int DirCount => dirs.Count;

        internal static void Request()
        {
                nextCond = 0f;
        }

        internal static void Tick()
        {
                float unscaledTime = Time.unscaledTime;
                if (unscaledTime < nextCond)
                {
                        return;
                }
                nextCond = unscaledTime + 0.5f;
                try
                {
                        CondCtx ctx = SpriteEngine.MakeCtx();
                        string text = (Enabled ? StitchStore.State(ctx) : "off");
                        if (!(text == state))
                        {
                                state = text;
                                dirs = (Enabled ? StitchStore.TextDirs(ctx) : new List<string>());
                                sheets.Clear();
                                if (dirs.Count > 0 && !patched)
                                {
                                        Patch();
                                }
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogError("Exuvia: ошибка при подготовке текстов: " + ex);
                }
        }

        private static void Patch()
        {
                patched = true;
                try
                {
                        Harmony harmony = new Harmony("sova.exuvia.texts");
                        MethodInfo method = typeof(Language).GetMethod("Get", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[2]
                        {
                                typeof(string),
                                typeof(string)
                        }, null);
                        if (method == null)
                        {
                                Plugin.Log.LogWarning("Exuvia: тексты: в игре не найден метод Language.Get, тексты из паков не применяются.");
                        }
                        else
                        {
                                harmony.Patch(method, null, new HarmonyMethod(typeof(TextEngine).GetMethod("AfterGet", BindingFlags.Static | BindingFlags.NonPublic)));
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: тексты: перехват не поставился (" + ex.Message + "), тексты из паков не применяются.");
                }
        }

        private static void AfterGet(string key, string sheetTitle, ref string __result)
        {
                if (dirs.Count == 0 || key == null || sheetTitle == null)
                {
                        return;
                }
                try
                {
                        LanguageCode val = Language.CurrentLanguage();
                        if (!langKnown || val != langCode)
                        {
                                langKnown = true;
                                langCode = val;
                                langName = val.ToString();
                        }
                        string text = langName;
                        string key2 = text + "|" + sheetTitle;
                        if (!sheets.TryGetValue(key2, out var value))
                        {
                                value = new Dictionary<string, string>();
                                foreach (string dir in dirs)
                                {
                                        foreach (KeyValuePair<string, string> item in StitchText.ParseSheet(Path.Combine(Path.Combine(dir, sheetTitle), text + ".yml")))
                                        {
                                                value[item.Key] = item.Value;
                                        }
                                }
                                sheets[key2] = value;
                                if (value.Count > 0)
                                {
                                        Plugin.Log.LogInfo("Exuvia: тексты: лист " + sheetTitle + " (" + text + "), своих строк " + value.Count);
                                }
                        }
                        if (value.Count > 0 && value.TryGetValue(key, out var value2))
                        {
                                __result = value2;
                        }
                }
                catch (Exception)
                {
                }
        }
}
