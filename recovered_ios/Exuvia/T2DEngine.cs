using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;

namespace Exuvia;

internal static class T2DEngine
{
        private sealed class Rep
        {
                internal Sprite Vanilla;

                internal Sprite Ours;
        }

        private sealed class Holder
        {
                internal SpriteRenderer Sr;

                internal Image Img;

                internal int Id;

                internal bool Hot;

                internal bool IsImg;

                internal int LastSprite;

                internal bool Polled;

                internal int Events;

                internal int EventsAtPoll;

                internal bool Wake;

                internal bool Asleep;

                internal bool Dead
                {
                        get
                        {
                                if (Sr == null)
                                {
                                        return Img == null;
                                }
                                return false;
                        }
                }

                internal Sprite Current
                {
                        get
                        {
                                if (!(Sr != null))
                                {
                                        if (!(Img != null))
                                        {
                                                return null;
                                        }
                                        return Img.sprite;
                                }
                                return Sr.sprite;
                        }
                }

                internal void Set(Sprite s)
                {
                        if (Sr != null)
                        {
                                Sr.sprite = s;
                        }
                        else if (Img != null)
                        {
                                Img.sprite = s;
                        }
                }
        }

        private sealed class Tex
        {
                internal Texture2D T;

                internal long Len;

                internal long Ticks;

                internal bool Failed;

                internal Texture2D Pending;

                internal bool Dropped;
        }

        private const float ScanEvery = 1.5f;

        private const float CondEvery = 0.5f;

        private const int SlicePerFrame = 400;

        private const float ColdPeriod = 0.1f;

        private const int TrustAfter = 150;

        private const int SafetyFrames = 60;

        private const float SafetyColdPeriod = 1f;

        private const int None = 0;

        private const int Touched = 1;

        private const int Replaced = 2;

        private static int pendingDecodes;

        private static bool backgroundBroken;

        private const int SceneWaitMs = 10000;

        internal static bool Enabled = true;

        private static T2DWanted wanted = new T2DWanted();

        private static string state = "";

        private static readonly Dictionary<int, Rep> byVanilla = new Dictionary<int, Rep>();

        private static readonly Dictionary<int, Sprite> vanillaOfOurs = new Dictionary<int, Sprite>();

        private static readonly Dictionary<string, Tex> textures = new Dictionary<string, Tex>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<int, Holder> hot = new Dictionary<int, Holder>();

        private static readonly List<Holder> hotList = new List<Holder>();

        private static bool hotChanged;

        private static readonly HashSet<int> seen = new HashSet<int>();

        private static readonly List<Sprite> retired = new List<Sprite>();

        private static readonly List<Holder> retry = new List<Holder>();

        private static readonly Rep NoRep = new Rep();

        private static readonly Rep NoRepTouched = new Rep();

        private static readonly List<Holder> cold = new List<Holder>();

        private static readonly Dictionary<int, Holder> coldById = new Dictionary<int, Holder>();

        private static int coldAt;

        private static readonly HashSet<int> listening = new HashSet<int>();

        private static UnityAction<SpriteRenderer> onSpriteChanged;

        private static readonly int[] seenChanges = new int[2];

        private static readonly int[] missedChanges = new int[2];

        private static readonly int[] quietChanges = new int[2];

        private static int missLogged;

        private static int wakeFailures;

        private static int awakeHot;

        private static readonly bool[] trusted = new bool[2];

        private static readonly bool[] refused = new bool[2];

        private static int sets;

        private static int finalSprite;

        private static int coldPass;

        private static SpriteRenderer[] sliceSr;

        private static Image[] sliceImg;

        private static int sliceAt;

        private static bool busy;

        private static bool patched;

        private static bool needScan = true;

        private static bool sceneJustLoaded;

        private static float nextScan;

        private static float nextCond;

        private static Stopwatch clock;

        private static double budget;

        private static int failedSets;

        private static int loggedCount = -1;

        private static readonly HashSet<string> oldWay = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static int HookCalls;

        internal static long HookTicks;

        private static int lastFound;

        internal static int SpriteCount => vanillaOfOurs.Count;

        internal static double Megabytes
        {
                get
                {
                        double num = 0.0;
                        foreach (Tex value in textures.Values)
                        {
                                if (value.T != null)
                                {
                                        num += (double)value.T.width * (double)value.T.height;
                                }
                        }
                        return num * 4.0 / 1048576.0;
                }
        }

        internal static void Request()
        {
                needScan = true;
                nextCond = 0f;
        }

        internal static void OnSceneLoaded()
        {
                sceneJustLoaded = true;
                Request();
        }

        internal static void Tick(double budgetMs)
        {
                try
                {
                        float unscaledTime = Time.unscaledTime;
                        if (unscaledTime >= nextCond)
                        {
                                nextCond = unscaledTime + 0.5f;
                                RefreshWanted();
                        }
                        if (wanted.Count != 0 || vanillaOfOurs.Count != 0 || retired.Count != 0)
                        {
                                if (!patched && wanted.Count > 0)
                                {
                                        Patch();
                                }
                                clock = Stopwatch.StartNew();
                                budget = budgetMs;
                                if (sceneJustLoaded)
                                {
                                        sceneJustLoaded = false;
                                        CleanAfterSceneLoad();
                                }
                                PumpDecodes();
                                RunRetry();
                                if (wanted.Count > 0 && (needScan || unscaledTime >= nextScan))
                                {
                                        needScan = false;
                                        nextScan = unscaledTime + 1.5f;
                                        sliceSr = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                                        sliceImg = UnityEngine.Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                                        sliceAt = 0;
                                }
                                Slice((budgetMs >= 1000000.0) ? int.MaxValue : (Plugin.Mobile ? 100 : 400));
                                if (budgetMs >= 1000000.0 && pendingDecodes > 0 && !Plugin.Mobile)
                                {
                                        WaitDecodes();
                                        RunRetry();
                                }
                                Enforce();
                                PollCold();
                                Judge();
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogError("Exuvia: ошибка при подмене картинок T2D: " + ex);
                }
                finally
                {
                        clock = null;
                }
        }

        private static void RefreshWanted()
        {
                CondCtx ctx = SpriteEngine.MakeCtx();
                string text = (Enabled ? StitchStore.State(ctx) : "off");
                if (text == state)
                {
                        return;
                }
                state = text;
                RestoreAll();
                wanted = (Enabled ? StitchStore.BuildWantedT2D(ctx) : new T2DWanted());
                HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (T2DFile value in wanted.ByKey.Values)
                {
                        hashSet.Add(value.Path);
                }
                List<string> list = null;
                foreach (string key in textures.Keys)
                {
                        if (!hashSet.Contains(key))
                        {
                                if (list == null)
                                {
                                        list = new List<string>();
                                }
                                list.Add(key);
                        }
                }
                if (list != null)
                {
                        foreach (string item in list)
                        {
                                Tex tex = textures[item];
                                if (tex.T != null)
                                {
                                        UnityEngine.Object.Destroy(tex.T);
                                }
                                if (tex.Pending != null)
                                {
                                        tex.Dropped = true;
                                }
                                textures.Remove(item);
                        }
                }
                needScan = true;
                if (wanted.Count > 0)
                {
                        Plugin.Log.LogInfo("Exuvia: картинок T2D в действующих паках: " + wanted.Count);
                }
        }

        private static void RestoreAll()
        {
                int num = 0;
                busy = true;
                try
                {
                        foreach (Holder value2 in hot.Values)
                        {
                                if (!value2.Dead)
                                {
                                        Sprite current2 = value2.Current;
                                        if (!(current2 == null) && vanillaOfOurs.TryGetValue(current2.GetInstanceID(), out var value) && value != null)
                                        {
                                                value2.Set(value);
                                                num++;
                                        }
                                }
                        }
                        foreach (Holder value3 in hot.Values)
                        {
                                value3.Polled = false;
                        }
                }
                finally
                {
                        busy = false;
                }
                foreach (Rep value4 in byVanilla.Values)
                {
                        if (value4.Ours != null)
                        {
                                retired.Add(value4.Ours);
                        }
                }
                byVanilla.Clear();
                vanillaOfOurs.Clear();
                retry.Clear();
                if (num > 0)
                {
                        Plugin.Log.LogInfo("Exuvia: T2D: возвращено родных спрайтов: " + num);
                }
        }

        private static void CleanAfterSceneLoad()
        {
                foreach (Sprite item in retired)
                {
                        if (item != null)
                        {
                                UnityEngine.Object.Destroy(item);
                        }
                }
                retired.Clear();
                seen.Clear();
                List<int> list = null;
                foreach (KeyValuePair<int, Holder> item2 in hot)
                {
                        if (item2.Value.Dead)
                        {
                                if (list == null)
                                {
                                        list = new List<int>();
                                }
                                list.Add(item2.Key);
                        }
                }
                if (list != null)
                {
                        foreach (int item3 in list)
                        {
                                hot.Remove(item3);
                        }
                        hotChanged = true;
                }
                for (int num = cold.Count - 1; num >= 0; num--)
                {
                        Holder holder = cold[num];
                        if (holder.Hot || holder.Dead)
                        {
                                if (!holder.Hot)
                                {
                                        coldById.Remove(holder.Id);
                                }
                                cold[num] = cold[cold.Count - 1];
                                cold.RemoveAt(cold.Count - 1);
                        }
                }
                coldAt = 0;
                listening.Clear();
                foreach (Holder value in hot.Values)
                {
                        if (!value.Dead)
                        {
                                listening.Add(value.Id);
                        }
                }
                foreach (Holder item4 in cold)
                {
                        if (!item4.Dead)
                        {
                                listening.Add(item4.Id);
                        }
                }
                list = null;
                foreach (KeyValuePair<int, Rep> item5 in byVanilla)
                {
                        if (!(item5.Value.Vanilla != null) && !IsNone(item5.Value))
                        {
                                if (list == null)
                                {
                                        list = new List<int>();
                                }
                                list.Add(item5.Key);
                        }
                }
                if (list != null)
                {
                        foreach (int item6 in list)
                        {
                                Rep rep = byVanilla[item6];
                                if (rep.Ours != null)
                                {
                                        vanillaOfOurs.Remove(rep.Ours.GetInstanceID());
                                        UnityEngine.Object.Destroy(rep.Ours);
                                }
                                byVanilla.Remove(item6);
                        }
                }
                if (byVanilla.Count <= 60000)
                {
                        return;
                }
                list = new List<int>();
                foreach (KeyValuePair<int, Rep> item7 in byVanilla)
                {
                        if (IsNone(item7.Value))
                        {
                                list.Add(item7.Key);
                        }
                }
                foreach (int item8 in list)
                {
                        byVanilla.Remove(item8);
                }
        }

        private static int AwakeCold()
        {
                int num = 0;
                for (int i = 0; i < cold.Count; i++)
                {
                        if (!cold[i].Hot && !cold[i].Asleep)
                        {
                                num++;
                        }
                }
                return num;
        }

        private static bool IsNone(Rep rep)
        {
                if (rep != NoRep)
                {
                        return rep == NoRepTouched;
                }
                return true;
        }

        private static int Handle(SpriteRenderer renderer, Image img, Sprite cur)
        {
                if (cur == null)
                {
                        return 0;
                }
                int instanceID = cur.GetInstanceID();
                if (vanillaOfOurs.ContainsKey(instanceID))
                {
                        MarkHot(renderer, img).LastSprite = instanceID;
                        return 2;
                }
                if (!byVanilla.TryGetValue(instanceID, out var value))
                {
                        value = Build(cur, out var later);
                        if (later)
                        {
                                Holder holder = new Holder();
                                holder.Sr = renderer;
                                holder.Img = img;
                                holder.IsImg = renderer == null;
                                retry.Add(holder);
                                return 1;
                        }
                        byVanilla[instanceID] = value;
                }
                if (value.Ours == null)
                {
                        return (value == NoRepTouched) ? 1 : 0;
                }
                busy = true;
                finalSprite = instanceID;
                try
                {
                        if (renderer != null)
                        {
                                renderer.sprite = value.Ours;
                        }
                        else
                        {
                                img.sprite = value.Ours;
                        }
                        sets++;
                        finalSprite = value.Ours.GetInstanceID();
                }
                catch (Exception ex)
                {
                        if (failedSets++ < 5)
                        {
                                Plugin.Log.LogWarning("Exuvia: T2D: не поставился спрайт " + cur.name + ": " + ex.Message);
                        }
                }
                finally
                {
                        busy = false;
                }
                MarkHot(renderer, img).LastSprite = finalSprite;
                return 2;
        }

        private static Rep Build(Sprite vanilla, out bool later)
        {
                later = false;
                Texture2D texture = vanilla.texture;
                if (texture == null)
                {
                        return NoRep;
                }
                string name = texture.name;
                T2DFile t2DFile = wanted.Find(name, vanilla.name);
                if (t2DFile == null)
                {
                        if (!wanted.Touches(name))
                        {
                                return NoRep;
                        }
                        return NoRepTouched;
                }
                Texture2D texture2 = GetTexture(t2DFile, texture, out later);
                if (texture2 == null)
                {
                        if (!later)
                        {
                                return NoRepTouched;
                        }
                        return null;
                }
                try
                {
                        Rect rect = vanilla.rect;
                        Vector2 pivot = vanilla.pivot;
                        float num = vanilla.pixelsPerUnit;
                        bool flag = rect.width > 0f && rect.height > 0f;
                        Rect rect2;
                        Vector2 pivot2;
                        if (t2DFile.Enforced && texture.width > 0 && texture.height > 0 && !T2DNames.IsAtlas(name))
                        {
                                float num2 = (float)texture2.width / (float)texture.width;
                                float num3 = (float)texture2.height / (float)texture.height;
                                rect2 = new Rect(rect.x * num2, rect.y * num3, rect.width * num2, rect.height * num3);
                                rect2.width = Mathf.Min(rect2.width, (float)texture2.width - rect2.x);
                                rect2.height = Mathf.Min(rect2.height, (float)texture2.height - rect2.y);
                                pivot2 = new Vector2((rect.width > 0f) ? (pivot.x / rect.width) : 0.5f, (rect.height > 0f) ? (pivot.y / rect.height) : 0.5f);
                                num *= num2;
                        }
                        else
                        {
                                rect2 = new Rect(0f, 0f, texture2.width, texture2.height);
                                pivot2 = (flag ? new Vector2(pivot.x / rect.width, pivot.y / rect.height) : new Vector2(0.5f, 0.5f));
                                if (t2DFile.Enforced && rect.width > 0f)
                                {
                                        num = num * (float)texture2.width / rect.width;
                                }
                        }
                        if (t2DFile.Scale != 1f)
                        {
                                num /= t2DFile.Scale;
                        }
                        if (rect2.width < 1f || rect2.height < 1f || num <= 0f)
                        {
                                return NoRepTouched;
                        }
                        bool flag2 = flag && Mathf.Abs((float)texture2.width - rect.width) < 0.5f && Mathf.Abs((float)texture2.height - rect.height) < 0.5f;
                        Sprite sprite = Sprite.Create(texture2, rect2, pivot2, num, 0u, SpriteMeshType.FullRect, flag2 ? vanilla.border : Vector4.zero);
                        sprite.name = vanilla.name;
                        sprite.hideFlags = HideFlags.HideAndDontSave;
                        Rep result = new Rep
                        {
                                Vanilla = vanilla,
                                Ours = sprite
                        };
                        vanillaOfOurs[sprite.GetInstanceID()] = vanilla;
                        return result;
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: T2D: " + t2DFile.Path + ": " + ex.Message);
                        return NoRepTouched;
                }
        }

        private static Texture2D GetTexture(T2DFile file, Texture template, out bool later)
        {
                later = false;
                if (textures.TryGetValue(file.Path, out var value) && value.Len == file.Len && value.Ticks == file.Ticks)
                {
                        if (value.Pending != null)
                        {
                                later = true;
                                return null;
                        }
                        if (!value.Failed)
                        {
                                return value.T;
                        }
                        return null;
                }
                if (StartBackground(file, template))
                {
                        later = true;
                        return null;
                }
                if (clock != null && clock.Elapsed.TotalMilliseconds > budget)
                {
                        later = true;
                        return null;
                }
                if (!MobileUtil.Due())
                {
                        later = true;
                        return null;
                }
                if (value != null && value.T != null)
                {
                        UnityEngine.Object.Destroy(value.T);
                }
                value = new Tex();
                value.Len = file.Len;
                value.Ticks = file.Ticks;
                textures[file.Path] = value;
                try
                {
                        byte[] data = File.ReadAllBytes(file.Path);
                        Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                        if (!texture2D.LoadImage(data, markNonReadable: true))
                        {
                                UnityEngine.Object.Destroy(texture2D);
                                value.Failed = true;
                                Plugin.Log.LogWarning("Exuvia: T2D: не читается " + file.Path);
                                return null;
                        }
                        if (Plugin.Mobile)
                        {
                                // [iOS r7] pace the decode; T2D images are not resized here
                                // (their rects use the image's own size, unlike tk2d atlases)
                                MobileUtil.Paid();
                        }
                        texture2D.name = "Exuvia T2D " + file.Key;
                        texture2D.hideFlags = HideFlags.HideAndDontSave;
                        texture2D.wrapMode = TextureWrapMode.Clamp;
                        if (template != null)
                        {
                                texture2D.filterMode = template.filterMode;
                                texture2D.anisoLevel = template.anisoLevel;
                        }
                        value.T = texture2D;
                        return texture2D;
                }
                catch (Exception ex)
                {
                        value.Failed = true;
                        Plugin.Log.LogWarning("Exuvia: T2D: " + file.Path + ": " + ex.Message);
                        return null;
                }
        }

        private unsafe static bool StartBackground(T2DFile file, Texture template)
        {
                if (backgroundBroken || !Engine.Background || oldWay.Contains(file.Path))
                {
                        return false;
                }
                if (!PngSizes.Get(file.Path, file.Len, file.Ticks, out var w, out var h))
                {
                        return false;
                }
                if (w > SystemInfo.maxTextureSize || h > SystemInfo.maxTextureSize)
                {
                        return false;
                }
                if (textures.TryGetValue(file.Path, out var value))
                {
                        if (value.T != null)
                        {
                                UnityEngine.Object.Destroy(value.T);
                        }
                        if (value.Pending != null)
                        {
                                value.Dropped = true;
                        }
                }
                Texture2D texture2D = null;
                try
                {
                        texture2D = new Texture2D(w, h, GraphicsFormat.R8G8B8A8_SRGB, (TextureCreationFlags)1028);
                        texture2D.name = "Exuvia T2D " + file.Key;
                        texture2D.hideFlags = HideFlags.HideAndDontSave;
                        texture2D.wrapMode = TextureWrapMode.Clamp;
                        if (template != null)
                        {
                                texture2D.filterMode = template.filterMode;
                                texture2D.anisoLevel = template.anisoLevel;
                        }
                        NativeArray<byte> rawTextureData = texture2D.GetRawTextureData<byte>();
                        Tex tex = new Tex();
                        tex.Len = file.Len;
                        tex.Ticks = file.Ticks;
                        tex.Pending = texture2D;
                        textures[file.Path] = tex;
                        DecodeJob job = new DecodeJob
                        {
                                Path = file.Path,
                                Dst = (IntPtr)rawTextureData.GetUnsafePtr(),
                                DstLen = rawTextureData.Length,
                                W = w,
                                H = h,
                                Tag = tex,
                                Owner = textures,
                                Done = Decoded
                        };
                        pendingDecodes++;
                        DecodeJobs.Add(job);
                        return true;
                }
                catch (Exception ex)
                {
                        if (texture2D != null)
                        {
                                UnityEngine.Object.Destroy(texture2D);
                        }
                        backgroundBroken = true;
                        Plugin.Log.LogWarning("Exuvia: T2D: расшифровка в фоне не заработала (" + ex.Message + ") — дальше по-старому, в главном потоке");
                        return false;
                }
        }

        private static void Decoded(DecodeJob job)
        {
                pendingDecodes--;
                Tex tex = (Tex)job.Tag;
                Texture2D pending = tex.Pending;
                tex.Pending = null;
                if (pending == null)
                {
                        return;
                }
                if (tex.Dropped)
                {
                        UnityEngine.Object.Destroy(pending);
                        return;
                }
                if (job.Problem != null)
                {
                        UnityEngine.Object.Destroy(pending);
                        foreach (KeyValuePair<string, Tex> texture in textures)
                        {
                                if (texture.Value == tex)
                                {
                                        textures.Remove(texture.Key);
                                        break;
                                }
                        }
                        if (!oldWay.Contains(job.Path))
                        {
                                oldWay.Add(job.Path);
                        }
                        return;
                }
                try
                {
                        pending.Apply(updateMipmaps: false, makeNoLongerReadable: true);
                        tex.T = pending;
                }
                catch (Exception ex)
                {
                        UnityEngine.Object.Destroy(pending);
                        tex.Failed = true;
                        Plugin.Log.LogWarning("Exuvia: T2D: " + job.Path + ": " + ex.Message);
                }
        }

        private static void PumpDecodes()
        {
                if (pendingDecodes > 0)
                {
                        Stopwatch stopwatch = Stopwatch.StartNew();
                        while (DecodeJobs.PumpOne() && !(stopwatch.Elapsed.TotalMilliseconds > 4.0))
                        {
                        }
                }
        }

        private static void WaitDecodes()
        {
                Stopwatch stopwatch = Stopwatch.StartNew();
                while (pendingDecodes > 0)
                {
                        if (!DecodeJobs.PumpOne())
                        {
                                if (DecodeJobs.Outstanding == 0 && !DecodeJobs.HasDone)
                                {
                                        break;
                                }
                                if (stopwatch.ElapsedMilliseconds > 10000)
                                {
                                        Plugin.Log.LogWarning("Exuvia: T2D: картинки расшифровываются дольше " + 10 + " с — сцена откроется, не дожидаясь; наденутся по готовности.");
                                        break;
                                }
                                DecodeJobs.WaitDone(20);
                        }
                }
        }

        private static void RunRetry()
        {
                if (retry.Count == 0)
                {
                        return;
                }
                List<Holder> list = new List<Holder>(retry);
                retry.Clear();
                foreach (Holder item in list)
                {
                        if (!item.Dead)
                        {
                                Handle(item.Sr, item.Img, item.Current);
                        }
                }
        }

        private static void Patch()
        {
                patched = true;
                if (Plugin.Mobile)
                {
                        // [mobile] SpriteRenderer/Image set_sprite and OnDidApplyAnimationProperties are
                        // Unity engine functions with no hook points on iPhone; the scene sweep in Tick
                        // does all the work.
                        return;
                }
                try
                {
                        Harmony harmony = new Harmony("sova.exuvia.t2d");
                        harmony.Patch(AccessTools.PropertySetter(typeof(SpriteRenderer), "sprite"), null, new HarmonyMethod(typeof(T2DEngine).GetMethod("SrSet", BindingFlags.Static | BindingFlags.NonPublic)));
                        harmony.Patch(AccessTools.PropertySetter(typeof(Image), "sprite"), null, new HarmonyMethod(typeof(T2DEngine).GetMethod("ImgSet", BindingFlags.Static | BindingFlags.NonPublic)));
                        try
                        {
                                MethodInfo method = typeof(Image).GetMethod("OnDidApplyAnimationProperties", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                                if (method == null)
                                {
                                        throw new Exception("метод не найден");
                                }
                                harmony.Patch(method, null, new HarmonyMethod(typeof(T2DEngine).GetMethod("ImgAnimated", BindingFlags.Static | BindingFlags.NonPublic)));
                        }
                        catch (Exception ex)
                        {
                                refused[1] = true;
                                Plugin.Log.LogWarning("Exuvia: T2D: уведомление об анимации картинок интерфейса не поставилось (" + ex.Message + "), проверяю их каждый кадр.");
                        }
                }
                catch (Exception ex2)
                {
                        Plugin.Log.LogWarning("Exuvia: T2D: перехват смены спрайта не поставился (" + ex2.Message + "), работаю обходом сцены.");
                }
        }

        private static void SrSet(SpriteRenderer __instance, Sprite value)
        {
                if (busy || wanted.Count == 0 || __instance == null)
                {
                        return;
                }
                long timestamp = Stopwatch.GetTimestamp();
                Noted(__instance.GetInstanceID());
                if (value != null)
                {
                        try
                        {
                                Handle(__instance, null, value);
                        }
                        catch (Exception)
                        {
                        }
                }
                HookCalls++;
                HookTicks += Stopwatch.GetTimestamp() - timestamp;
        }

        private static void ImgSet(Image __instance, Sprite value)
        {
                if (busy || wanted.Count == 0 || __instance == null)
                {
                        return;
                }
                long timestamp = Stopwatch.GetTimestamp();
                Noted(__instance.GetInstanceID());
                if (value != null)
                {
                        try
                        {
                                Handle(null, __instance, value);
                        }
                        catch (Exception)
                        {
                        }
                }
                HookCalls++;
                HookTicks += Stopwatch.GetTimestamp() - timestamp;
        }

        private static void ImgAnimated(Image __instance)
        {
                if (!busy && wanted.Count != 0 && !(__instance == null))
                {
                        long timestamp = Stopwatch.GetTimestamp();
                        Noted(__instance.GetInstanceID());
                        try
                        {
                                Handle(null, __instance, __instance.sprite);
                        }
                        catch (Exception)
                        {
                        }
                        HookCalls++;
                        HookTicks += Stopwatch.GetTimestamp() - timestamp;
                }
        }

        private static void Slice(int count)
        {
                if (sliceSr == null && sliceImg == null)
                {
                        return;
                }
                int num = ((sliceSr != null) ? sliceSr.Length : 0);
                int num2 = ((sliceImg != null) ? sliceImg.Length : 0);
                int num3 = (int)Math.Min((long)sliceAt + (long)count, (long)num + (long)num2);
                while (sliceAt < num3)
                {
                        if (sliceAt < num)
                        {
                                SpriteRenderer spriteRenderer = sliceSr[sliceAt];
                                if (!(spriteRenderer == null))
                                {
                                        int num4 = Handle(spriteRenderer, null, spriteRenderer.sprite);
                                        int instanceID = spriteRenderer.GetInstanceID();
                                        if (seen.Add(instanceID))
                                        {
                                                if (num4 != 2 && spriteRenderer.GetComponentInParent<Animator>(includeInactive: true) != null)
                                                {
                                                        Watch(spriteRenderer, null, instanceID, num4);
                                                }
                                        }
                                        else if (num4 == 1 && coldById.ContainsKey(instanceID))
                                        {
                                                MarkHot(spriteRenderer, null);
                                        }
                                        Recheck(instanceID, spriteRenderer.gameObject);
                                }
                        }
                        else
                        {
                                Image image = sliceImg[sliceAt - num];
                                if (!(image == null))
                                {
                                        int num5 = Handle(null, image, image.sprite);
                                        int instanceID2 = image.GetInstanceID();
                                        if (seen.Add(instanceID2))
                                        {
                                                if (num5 != 2 && image.GetComponentInParent<Animator>(includeInactive: true) != null)
                                                {
                                                        Watch(null, image, instanceID2, num5);
                                                }
                                        }
                                        else if (num5 == 1 && coldById.ContainsKey(instanceID2))
                                        {
                                                MarkHot(null, image);
                                        }
                                        Recheck(instanceID2, image.gameObject);
                                }
                        }
                        sliceAt++;
                }
                if (sliceAt >= num + num2)
                {
                        sliceSr = null;
                        sliceImg = null;
                        if (vanillaOfOurs.Count != loggedCount)
                        {
                                loggedCount = vanillaOfOurs.Count;
                                Plugin.Log.LogInfo("Exuvia: T2D: объектов на сцене " + (num + num2) + ", своих спрайтов " + loggedCount + ", картинок в памяти " + textures.Count + " (~" + Megabytes.ToString("0") + " МБ), следим каждый кадр за " + hot.Count + " (из них включено " + awakeHot + "), по очереди за " + coldById.Count + " (включено " + AwakeCold() + ")" + ((wakeFailures > 0) ? (", сбоев будильника " + wakeFailures) : "") + "; " + Mode(0, "спрайты") + ", " + Mode(1, "интерфейс"));
                        }
                }
        }

        private static void Enforce()
        {
                if (hotChanged)
                {
                        hotChanged = false;
                        hotList.Clear();
                        hotList.AddRange(hot.Values);
                }
                bool flag = false;
                bool work = wanted.Count > 0;
                int frameCount = Time.frameCount;
                int num = 0;
                for (int i = 0; i < hotList.Count; i++)
                {
                        Holder holder = hotList[i];
                        if (!holder.Asleep)
                        {
                                num++;
                                if ((!trusted[holder.IsImg ? 1u : 0u] || (i + frameCount) % 60 == 0) && !Check(holder, work))
                                {
                                        flag = true;
                                }
                        }
                }
                awakeHot = num;
                if (!flag)
                {
                        return;
                }
                List<int> list = new List<int>();
                foreach (KeyValuePair<int, Holder> item in hot)
                {
                        if (item.Value.Dead)
                        {
                                list.Add(item.Key);
                        }
                }
                foreach (int item2 in list)
                {
                        hot.Remove(item2);
                }
                hotChanged = true;
        }

        private static void PollCold()
        {
                if (cold.Count == 0 || wanted.Count == 0)
                {
                        return;
                }
                bool flag = trusted[0] && trusted[1];
                float num = Mathf.Clamp01(Time.unscaledDeltaTime / (flag ? 1f : 0.1f));
                int num2 = Mathf.Max(1, Mathf.CeilToInt((float)cold.Count * num));
                for (int i = 0; i < num2 && cold.Count > 0; i++)
                {
                        if (coldAt >= cold.Count)
                        {
                                coldAt = 0;
                                coldPass++;
                        }
                        Holder holder = cold[coldAt];
                        bool flag2 = holder.Hot;
                        if (!flag2 && holder.Asleep)
                        {
                                coldAt++;
                                continue;
                        }
                        if (!flag2)
                        {
                                if (!flag && trusted[holder.IsImg ? 1u : 0u] && coldPass % 10 != 0)
                                {
                                        coldAt++;
                                        continue;
                                }
                                if (!Check(holder, work: true))
                                {
                                        flag2 = true;
                                        coldById.Remove(holder.Id);
                                }
                                else if (holder.Hot)
                                {
                                        flag2 = true;
                                }
                                else if (lastFound != 0)
                                {
                                        MarkHot(holder.Sr, holder.Img);
                                        flag2 = true;
                                }
                        }
                        if (flag2)
                        {
                                cold[coldAt] = cold[cold.Count - 1];
                                cold.RemoveAt(cold.Count - 1);
                        }
                        else
                        {
                                coldAt++;
                        }
                }
        }

        private static bool Check(Holder holder, bool work)
        {
                Sprite sprite;
                if (!holder.IsImg)
                {
                        if (holder.Sr == null)
                        {
                                return false;
                        }
                        sprite = holder.Sr.sprite;
                }
                else
                {
                        if (holder.Img == null)
                        {
                                return false;
                        }
                        sprite = holder.Img.sprite;
                }
                lastFound = 0;
                if (!work)
                {
                        holder.Polled = false;
                        return true;
                }
                int num = (holder.IsImg ? 1 : 0);
                int num2 = ((sprite != null) ? sprite.GetInstanceID() : 0);
                if (holder.Polled && num2 != holder.LastSprite)
                {
                        if (holder.Events != holder.EventsAtPoll)
                        {
                                seenChanges[num]++;
                        }
                        else
                        {
                                GameObject gameObject = (holder.IsImg ? holder.Img.gameObject : holder.Sr.gameObject);
                                if (!gameObject.activeInHierarchy)
                                {
                                        quietChanges[num]++;
                                }
                                else
                                {
                                        missedChanges[num]++;
                                        if (missLogged < 12)
                                        {
                                                missLogged++;
                                                Animator componentInParent = gameObject.GetComponentInParent<Animator>(includeInactive: true);
                                                Plugin.Log.LogInfo("Exuvia: T2D: смена без уведомления: объект " + PathOf(gameObject.transform) + (holder.IsImg ? " (интерфейс)" : " (спрайт)") + ", новая картинка " + ((sprite != null) ? sprite.name : "нет") + ", аниматор " + ((componentInParent == null) ? "нет" : (componentInParent.isActiveAndEnabled ? "работает" : "выключен")) + ", группа " + (holder.Hot ? "каждый кадр" : "по очереди") + ((!holder.IsImg) ? ((holder.Sr.enabled ? ", рисовальщик включён" : ", рисовальщик выключен") + (holder.Sr.isVisible ? ", виден" : ", не виден")) : (holder.Img.enabled ? ", картинка включена" : ", картинка выключена")));
                                        }
                                }
                        }
                }
                holder.Polled = true;
                holder.EventsAtPoll = holder.Events;
                finalSprite = num2;
                lastFound = (holder.IsImg ? Handle(null, holder.Img, sprite) : Handle(holder.Sr, null, sprite));
                holder.LastSprite = finalSprite;
                return true;
        }

        private static void Judge()
        {
                for (int i = 0; i < 2; i++)
                {
                        if (!refused[i])
                        {
                                if (missedChanges[i] > 0)
                                {
                                        refused[i] = true;
                                        bool flag = trusted[i];
                                        trusted[i] = false;
                                        Plugin.Log.LogInfo("Exuvia: T2D: " + ((i == 0) ? "спрайты" : "интерфейс") + ": смена картинки прошла без уведомления от игры (с уведомлением: " + seenChanges[i] + ") — " + (flag ? "возвращаюсь к проверке каждый кадр." : "остаюсь на проверке каждый кадр."));
                                }
                                else if (!trusted[i] && seenChanges[i] >= 150)
                                {
                                        trusted[i] = true;
                                        Plugin.Log.LogInfo("Exuvia: T2D: " + ((i == 0) ? "спрайты" : "интерфейс") + ": игра исправно сообщает о смене картинок (" + seenChanges[i] + " из " + seenChanges[i] + ") — проверка каждый кадр заменена редкой страховочной.");
                                }
                        }
                }
        }

        private static string Mode(int kind, string what)
        {
                string text = (trusted[kind] ? "по уведомлениям" : (refused[kind] ? "каждый кадр (уведомления подвели)" : "каждый кадр (уведомления проверяются)"));
                return what + ": " + text + ", смен с уведомлением " + seenChanges[kind] + ", без " + missedChanges[kind] + ", у выключенных " + quietChanges[kind];
        }

        private static string PathOf(Transform node)
        {
                string text = node.name;
                for (int i = 0; i < 3; i++)
                {
                        if (!(node.parent != null))
                        {
                                break;
                        }
                        node = node.parent;
                        text = node.name + "/" + text;
                }
                return text;
        }

        private static void Listen(Holder holder)
        {
                if (!listening.Add(holder.Id))
                {
                        return;
                }
                try
                {
                        if (holder.Sr != null)
                        {
                                if (onSpriteChanged == null)
                                {
                                        onSpriteChanged = OnSpriteChanged;
                                }
                                holder.Sr.RegisterSpriteChangeCallback(onSpriteChanged);
                        }
                }
                catch (Exception)
                {
                }
                try
                {
                        GameObject gameObject = ((holder.Sr != null) ? holder.Sr.gameObject : holder.Img.gameObject);
                        T2DWake t2DWake = gameObject.GetComponent<T2DWake>();
                        if (t2DWake == null)
                        {
                                t2DWake = gameObject.AddComponent<T2DWake>();
                        }
                        if (t2DWake != null && t2DWake.enabled)
                        {
                                holder.Wake = true;
                                holder.Asleep = !gameObject.activeInHierarchy;
                        }
                }
                catch (Exception)
                {
                        holder.Wake = false;
                        holder.Asleep = false;
                }
        }

        private static Holder Find(int id)
        {
                if (hot.TryGetValue(id, out var value) || coldById.TryGetValue(id, out value))
                {
                        return value;
                }
                return null;
        }

        internal static void Slept(int id)
        {
                Holder holder = Find(id);
                if (holder != null && holder.Wake)
                {
                        holder.Asleep = true;
                }
        }

        private static void Recheck(int id, GameObject obj)
        {
                Holder holder = Find(id);
                if (holder != null && holder.Asleep && obj.activeInHierarchy)
                {
                        holder.Asleep = false;
                        holder.Wake = false;
                        if (wakeFailures++ < 5)
                        {
                                Plugin.Log.LogInfo("Exuvia: T2D: будильник не сработал у объекта " + PathOf(obj.transform) + " — проверяю его каждый кадр.");
                        }
                }
        }

        internal static void Woke(SpriteRenderer renderer, Image img)
        {
                if (renderer == null && img == null)
                {
                        return;
                }
                Holder holder = Find((renderer != null) ? renderer.GetInstanceID() : img.GetInstanceID());
                if (holder != null)
                {
                        holder.Asleep = false;
                }
                if (busy)
                {
                        return;
                }
                long timestamp = Stopwatch.GetTimestamp();
                if (renderer != null)
                {
                        Noted(renderer.GetInstanceID());
                        if (wanted.Count > 0)
                        {
                                try
                                {
                                        Handle(renderer, null, renderer.sprite);
                                }
                                catch (Exception)
                                {
                                }
                        }
                }
                else if (img != null)
                {
                        Noted(img.GetInstanceID());
                        if (wanted.Count > 0)
                        {
                                try
                                {
                                        Handle(null, img, img.sprite);
                                }
                                catch (Exception)
                                {
                                }
                        }
                }
                HookCalls++;
                HookTicks += Stopwatch.GetTimestamp() - timestamp;
        }

        private static void OnSpriteChanged(SpriteRenderer renderer)
        {
                if (busy || renderer == null)
                {
                        return;
                }
                long timestamp = Stopwatch.GetTimestamp();
                Noted(renderer.GetInstanceID());
                if (wanted.Count > 0)
                {
                        try
                        {
                                Handle(renderer, null, renderer.sprite);
                        }
                        catch (Exception)
                        {
                        }
                }
                HookCalls++;
                HookTicks += Stopwatch.GetTimestamp() - timestamp;
        }

        private static void Noted(int id)
        {
                if (hot.TryGetValue(id, out var value) || coldById.TryGetValue(id, out value))
                {
                        value.Events++;
                }
        }

        private static void Watch(SpriteRenderer renderer, Image img, int id, int found)
        {
                if (found != 0)
                {
                        MarkHot(renderer, img);
                }
                else if (!hot.ContainsKey(id) && !coldById.ContainsKey(id))
                {
                        Holder holder = new Holder();
                        holder.Sr = renderer;
                        holder.Img = img;
                        holder.Id = id;
                        holder.IsImg = renderer == null;
                        cold.Add(holder);
                        coldById[id] = holder;
                        Listen(holder);
                }
        }

        private static Holder MarkHot(SpriteRenderer renderer, Image img)
        {
                int num = ((renderer != null) ? renderer.GetInstanceID() : img.GetInstanceID());
                if (hot.TryGetValue(num, out var value))
                {
                        return value;
                }
                if (coldById.TryGetValue(num, out value))
                {
                        coldById.Remove(num);
                }
                else
                {
                        value = new Holder();
                        value.Sr = renderer;
                        value.Img = img;
                        value.Id = num;
                        value.IsImg = renderer == null;
                }
                value.Hot = true;
                hot[num] = value;
                hotChanged = true;
                Listen(value);
                return value;
        }
}
