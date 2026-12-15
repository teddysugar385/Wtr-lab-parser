using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

namespace Exuvia;

internal static class SoundEngine
{
        private const float CondEvery = 0.5f;

        internal static bool Enabled = true;

        private static Dictionary<string, string> wanted = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static string state = "";

        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<int, AudioClip> originalOfOurs = new Dictionary<int, AudioClip>();

        private static readonly Dictionary<int, string> pathOfOurs = new Dictionary<int, string>();

        private static bool patched;

        private static bool busy;

        private static float nextCond;

        private static float nextSweep;

        internal static int WantedCount => wanted.Count;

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
                        if (text == state)
                        {
                                return;
                        }
                        state = text;
                        wanted = (Enabled ? StitchStore.BuildWantedSounds(ctx) : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
                        if (wanted.Count > 0)
                        {
                                if (!patched)
                                {
                                        Patch();
                                }
                                Plugin.Log.LogInfo("Exuvia: звуков в действующих паках: " + wanted.Count);
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogError("Exuvia: ошибка при подготовке звуков: " + ex);
                }
                if (Plugin.Mobile && (wanted.Count > 0 || originalOfOurs.Count > 0) && unscaledTime >= nextSweep)
                {
                        nextSweep = unscaledTime + 0.75f;
                        Sweep();
                }
        }

        private static void Patch()
        {
                patched = true;
                if (Plugin.Mobile)
                {
                        // [mobile] AudioSource.PlayHelper / PlayOneShotHelper are Unity engine functions
                        // with no hook points on iPhone; Tick() swaps clips by scanning live sources.
                        Plugin.Log.LogInfo("Exuvia [mobile]: Unity audio hooks are unavailable on iPhone, swapping sounds by scanning audio sources.");
                        return;
                }
                try
                {
                        Harmony harmony = new Harmony("sova.exuvia.sounds");
                        MethodInfo method = typeof(AudioSource).GetMethod("PlayHelper", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[2]
                        {
                                typeof(AudioSource),
                                typeof(ulong)
                        }, null);
                        MethodInfo method2 = typeof(AudioSource).GetMethod("PlayOneShotHelper", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[3]
                        {
                                typeof(AudioSource),
                                typeof(AudioClip),
                                typeof(float)
                        }, null);
                        if (method != null)
                        {
                                harmony.Patch(method, new HarmonyMethod(typeof(SoundEngine).GetMethod("BeforePlay", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)));
                        }
                        if (method2 != null)
                        {
                                harmony.Patch(method2, new HarmonyMethod(typeof(SoundEngine).GetMethod("BeforeOneShot", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)));
                        }
                        if (method == null || method2 == null)
                        {
                                Plugin.Log.LogWarning("Exuvia: звуки: не найдены методы проигрывания Unity, часть звуков не подменится.");
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: звуки: перехват не поставился (" + ex.Message + "), звуки из паков не применяются.");
                }
        }

        private static void BeforePlay(AudioSource source)
        {
                if (busy || source == null)
                {
                        return;
                }
                try
                {
                        AudioClip audioClip = source.clip;
                        if (audioClip == null)
                        {
                                return;
                        }
                        if (originalOfOurs.TryGetValue(audioClip.GetInstanceID(), out var value))
                        {
                                if ((value != null && wanted.TryGetValue(value.name, out var value2) && value2 == pathOfOurs[audioClip.GetInstanceID()]) || value == null)
                                {
                                        return;
                                }
                                Set(source, value);
                                audioClip = value;
                        }
                        if (wanted.Count != 0)
                        {
                                AudioClip audioClip2 = Find(audioClip);
                                if (audioClip2 != null)
                                {
                                        Set(source, audioClip2);
                                }
                        }
                }
                catch (Exception)
                {
                }
        }

        private static void BeforeOneShot(ref AudioClip clip)
        {
                if (busy || clip == null || wanted.Count == 0)
                {
                        return;
                }
                try
                {
                        AudioClip audioClip = Find(clip);
                        if (audioClip != null)
                        {
                                clip = audioClip;
                        }
                }
                catch (Exception)
                {
                }
        }

        private static void Sweep()
        {
                // [mobile] hook-free stand-in for the PlayHelper/PlayOneShotHelper patches:
                // swap the clip on every live AudioSource. One-shot calls that pass a clip
                // directly are not caught and keep the vanilla sound.
                try
                {
                        AudioSource[] array = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                        for (int i = 0; i < array.Length; i++)
                        {
                                AudioSource audioSource = array[i];
                                try
                                {
                                        AudioClip audioClip = audioSource.clip;
                                        if (audioClip == null)
                                        {
                                                continue;
                                        }
                                        if (originalOfOurs.TryGetValue(audioClip.GetInstanceID(), out var value))
                                        {
                                                if ((value != null && wanted.TryGetValue(value.name, out var value2) && pathOfOurs.TryGetValue(audioClip.GetInstanceID(), out var value3) && value2 == value3) || value == null)
                                                {
                                                        continue;
                                                }
                                                Set(audioSource, value);
                                                audioClip = value;
                                        }
                                        if (wanted.Count != 0)
                                        {
                                                AudioClip audioClip2 = Find(audioClip);
                                                if (audioClip2 != null)
                                                {
                                                        Set(audioSource, audioClip2);
                                                }
                                        }
                                }
                                catch (Exception)
                                {
                                }
                        }
                }
                catch (Exception ex2)
                {
                        Plugin.Log.LogWarning("Exuvia: просмотр источников звука не удался: " + ex2.Message);
                }
        }

        private static void Set(AudioSource source, AudioClip clip)
        {
                busy = true;
                try
                {
                        source.clip = clip;
                }
                finally
                {
                        busy = false;
                }
        }

        private static AudioClip Find(AudioClip vanilla)
        {
                string name = vanilla.name;
                if (string.IsNullOrEmpty(name) || !wanted.TryGetValue(name, out var value))
                {
                        return null;
                }
                if (clips.TryGetValue(value, out var value2) && value2 != null)
                {
                        originalOfOurs[value2.GetInstanceID()] = vanilla;
                        return value2;
                }
                if (failed.Contains(value))
                {
                        return null;
                }
                value2 = Load(value, name);
                if (value2 == null)
                {
                        failed.Add(value);
                        return null;
                }
                value2.hideFlags = HideFlags.HideAndDontSave;
                clips[value] = value2;
                originalOfOurs[value2.GetInstanceID()] = vanilla;
                pathOfOurs[value2.GetInstanceID()] = value;
                if (value2.frequency != vanilla.frequency || value2.channels != vanilla.channels)
                {
                        Plugin.Log.LogInfo("Exuvia: звук " + name + ": в паке " + value2.frequency + " Гц, каналов " + value2.channels + "; в игре " + vanilla.frequency + " Гц, каналов " + vanilla.channels);
                }
                return value2;
        }

        private static AudioClip Load(string path, string name)
        {
                try
                {
                        if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                        {
                                float[] samples;
                                int channels;
                                int rate;
                                string text = Wav.Parse(File.ReadAllBytes(path), out samples, out channels, out rate);
                                if (text == null && samples.Length >= channels)
                                {
                                        AudioClip audioClip = AudioClip.Create("Exuvia " + name, samples.Length / channels, channels, rate, stream: false);
                                        audioClip.SetData(samples, 0);
                                        return audioClip;
                                }
                                if (text != null)
                                {
                                        Plugin.Log.LogInfo("Exuvia: звук " + path + ": " + text + " — пробую через Unity.");
                                }
                        }
                        return LoadWithUnity(path, name);
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: звук " + path + ": " + ex.Message);
                        return null;
                }
        }

        private static AudioClip LoadWithUnity(string path, string name)
        {
                using UnityWebRequest unityWebRequest = UnityWebRequestMultimedia.GetAudioClip("file:///" + Uri.EscapeUriString(path.Replace("\\", "/")), AudioType.UNKNOWN);
                UnityWebRequestAsyncOperation unityWebRequestAsyncOperation = unityWebRequest.SendWebRequest();
                Stopwatch stopwatch = Stopwatch.StartNew();
                while (!unityWebRequestAsyncOperation.isDone && stopwatch.ElapsedMilliseconds < 5000)
                {
                }
                if (!unityWebRequestAsyncOperation.isDone || unityWebRequest.result != UnityWebRequest.Result.Success)
                {
                        Plugin.Log.LogWarning("Exuvia: звук " + path + " не прочитан: " + (unityWebRequestAsyncOperation.isDone ? unityWebRequest.error : "слишком долго"));
                        return null;
                }
                AudioClip content = DownloadHandlerAudioClip.GetContent(unityWebRequest);
                if (content != null)
                {
                        content.name = "Exuvia " + name;
                }
                return content;
        }
}
