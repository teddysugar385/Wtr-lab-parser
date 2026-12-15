using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Video;

namespace Exuvia;

internal static class VideoHook
{
        private const string TheirType = "CustomizerCinematicOverlayPlayer.Plugin";

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool enabled;

        private static MethodInfo getConfig;

        private static MethodInfo getReference;

        private static MethodInfo getClip;

        private static readonly HashSet<string> told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static void Enable()
        {
                if (enabled)
                {
                        return;
                }
                if (FindType("CustomizerCinematicOverlayPlayer.Plugin") != null)
                {
                        Plugin.Log.LogInfo("Exuvia: в игре стоит CustomizerCinematic — видео-заставками скинов занимается он.");
                        return;
                }
                enabled = true;
                Harmony harmony = new Harmony("sova.exuvia.video");
                int num = 0;
                try
                {
                        Type type = FindType("TeamCherry.Cinematics.DesktopCinematicVideoPlayer");
                        Type type2 = FindType("TeamCherry.Cinematics.CinematicVideoPlayer");
                        Type type3 = FindType("TeamCherry.Cinematics.CinematicVideoPlayerConfig");
                        Type type4 = FindType("TeamCherry.Cinematics.CinematicVideoReference");
                        if (type == null || type2 == null || type3 == null || type4 == null)
                        {
                                throw new Exception("нет проигрывателя заставок TeamCherry.Cinematics");
                        }
                        MethodInfo method = type.GetMethod("GetAbsolutePath", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        getConfig = type2.GetMethod("get_Config", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        getReference = type3.GetMethod("get_VideoReference", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        getClip = type4.GetMethod("get_EmbeddedVideoClip", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (method == null || getConfig == null || getReference == null)
                        {
                                throw new Exception("нет ожидаемых методов (другая версия игры?)");
                        }
                        harmony.Patch(method, null, new HarmonyMethod(typeof(VideoHook).GetMethod("PathPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                        num++;
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: перехват проигрывателя заставок не поставился (" + ex.Message + ").");
                }
                if (!Plugin.Mobile)
                {
                        // [mobile] VideoPlayer.Prepare/Play are Unity engine functions (no hook points
                        // on iPhone); the game-side GetAbsolutePath patch above still works there.
                        try
                        {
                                HarmonyMethod prefix = new HarmonyMethod(typeof(VideoHook).GetMethod("PlayerPrefix", BindingFlags.Static | BindingFlags.NonPublic));
                                harmony.Patch(typeof(VideoPlayer).GetMethod("Prepare", Type.EmptyTypes), prefix);
                                harmony.Patch(typeof(VideoPlayer).GetMethod("Play", Type.EmptyTypes), prefix);
                                num++;
                        }
                        catch (Exception ex2)
                        {
                                Plugin.Log.LogWarning("Exuvia: перехват проигрывателей видео не поставился (" + ex2.Message + ").");
                        }
                }
                if (num > 0)
                {
                        Plugin.Log.LogInfo("Exuvia: видео-заставки из скинов (папки Video, VideoClip) подставляю сам; во включённых скинах их сейчас: " + PackStore.VideoCount + ".");
                }
        }

        private static void PathPostfix(object __instance, ref string __result)
        {
                try
                {
                        if (PackStore.VideoCount == 0)
                        {
                                return;
                        }
                        object obj = getConfig.Invoke(__instance, null);
                        UnityEngine.Object @object = ((obj != null) ? (getReference.Invoke(obj, null) as UnityEngine.Object) : null);
                        if (!(@object == null))
                        {
                                UnityEngine.Object object2 = ((getClip != null) ? (getClip.Invoke(@object, null) as UnityEngine.Object) : null);
                                string text = ((object2 != null) ? object2.name : null);
                                string text2 = PackStore.VideoFor(text);
                                if (text2 == null)
                                {
                                        text = @object.name;
                                        text2 = PackStore.VideoFor(text);
                                }
                                if (text2 != null && File.Exists(text2))
                                {
                                        __result = text2;
                                        Tell(text, text2);
                                }
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: заставку из скина подставить не вышло: " + ex.Message);
                }
        }

        private static void PlayerPrefix(VideoPlayer __instance)
        {
                Swap(__instance);
        }

        private static void Swap(VideoPlayer player)
        {
                try
                {
                        if (player == null || PackStore.VideoCount == 0 || player.source != 0)
                        {
                                return;
                        }
                        VideoClip clip = player.clip;
                        if (!(clip == null))
                        {
                                string text = PackStore.VideoFor(clip.name);
                                if (text != null && File.Exists(text))
                                {
                                        player.url = new Uri(text).AbsoluteUri;
                                        player.source = VideoSource.Url;
                                        Tell(clip.name, text);
                                }
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: видео из скина подставить не вышло: " + ex.Message);
                }
        }

        internal static void OnSceneLoaded()
        {
                if (!enabled || PackStore.VideoCount == 0)
                {
                        return;
                }
                try
                {
                        VideoPlayer[] array = UnityEngine.Object.FindObjectsByType<VideoPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                        for (int i = 0; i < array.Length; i++)
                        {
                                Swap(array[i]);
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: поиск проигрывателей видео на сцене не удался: " + ex.Message);
                }
        }

        private static void Tell(string name, string path)
        {
                if (told.Add(name + "|" + path))
                {
                        Plugin.Log.LogInfo("Exuvia: заставка «" + name + "» берётся из скина: " + Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path))) + "\\" + Path.GetFileName(path));
                }
        }

        private static Type FindType(string fullName)
        {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                foreach (Assembly assembly in assemblies)
                {
                        try
                        {
                                if (!assembly.IsDynamic)
                                {
                                        Type type = assembly.GetType(fullName, throwOnError: false);
                                        if (type != null)
                                        {
                                                return type;
                                        }
                                }
                        }
                        catch (Exception)
                        {
                        }
                }
                return null;
        }
}
