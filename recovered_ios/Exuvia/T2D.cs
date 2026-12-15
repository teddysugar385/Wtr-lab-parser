using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;

namespace Exuvia;

internal static class T2D
{
        private sealed class Saved
        {
                internal Texture2D Tex;

                internal Texture2D Copy;

                internal string Key;

                internal bool WasReadable;

                internal bool Applied;

                internal string ShownPath;

                internal long ShownLen;

                internal long ShownTicks;
        }

        private sealed class SkinCopy
        {
                internal string Path;

                internal long Len;

                internal long Ticks;

                internal long Bytes;

                internal Texture2D Tex;

                internal bool Ready;

                internal bool Mips;

                internal bool Native;

                internal long Used;

                internal readonly List<Saved> Waiting = new List<Saved>();
        }

        private static Stopwatch swapClock;

        private const string TypeName = "CustomizerT2DOnly.CustomizerT2DOnly";

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Dictionary<int, Saved> saved = new Dictionary<int, Saved>();

        private static bool hookTried;

        private static bool hooked;

        private static bool backupBroken;

        private static int failedCopies;

        private static FieldInfo keysField;

        private static FieldInfo mapField;

        private static MethodInfo normalize;

        private static HashSet<int> replacedIds;

        private static HashSet<int> notOurs;

        private static object owner;

        private static Dictionary<string, string> lazyPaths;

        private static bool lazyBroken;

        private static readonly byte[] NoBytes = new byte[0];

        private const double TransferBudgetMs = 4.0;

        private static Dictionary<string, FileRec> lazyRecs;

        private static readonly Dictionary<string, SkinCopy> copies = new Dictionary<string, SkinCopy>(StringComparer.OrdinalIgnoreCase);

        private static readonly Queue<KeyValuePair<SkinCopy, Saved>> transfers = new Queue<KeyValuePair<SkinCopy, Saved>>();

        private static readonly object jobOwner = new object();

        private static bool fastBroken;

        private static int copiesLoading;

        private static int transferWarnings;

        private static Stopwatch batchClock;

        private static int batchDecoded;

        private static int batchMoved;

        private static int batchOld;

        private static double batchDecodeMs;

        private static double batchUploadMs;

        private static double batchMoveMs;

        private static double batchWorstMs;

        internal static bool Fast = true;

        private const int BlankWaitFrames = 600;

        private const float ScanTick = 0.5f;

        private const double ScanBudgetMs = 0.5;

        private const float SnapshotEvery = 3f;

        private const int ForgetAfter = 16384;

        private static bool own;

        internal static bool OwnForced;

        private static bool inOwn;

        private static HashSet<string> ownKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static Dictionary<string, int[]> ownSizes = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);

        private static Texture2D[] scan;

        private static int scanAt;

        private static float nextScanTick;

        private static float snapshotAt;

        private static int blankWaits;

        private static int batchPlain;

        private static double batchPlainMs;

        internal static int SwapCount;

        internal static double SwapMs;

        private static bool dxtBroken;

        private static readonly HashSet<string> sizeWarned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static Type cached;

        // [iOS r7] menu/UI texture swaps are queued on mobile and decoded one at
        // a time with a pause between them (see MobileUtil); decoding them inline
        // during the scene scan froze the game for seconds at a time
        private sealed class PendingSwap
        {
                internal Saved Backup;

                internal FileRec Rec;

                internal bool HasRec;
        }

        private static readonly List<PendingSwap> pendingSwaps = new List<PendingSwap>();

        internal static bool Own => own;

        internal static bool CanRestore
        {
                get
                {
                        if (hooked)
                        {
                                return !backupBroken;
                        }
                        return false;
                }
        }

        internal static long SpareBytes => CopiesBytes();

        internal static long OldestSpare
        {
                get
                {
                        long num = long.MaxValue;
                        foreach (SkinCopy value in copies.Values)
                        {
                                if (Evictable(value) && value.Used < num)
                                {
                                        num = value.Used;
                                }
                        }
                        return num;
                }
        }

        internal static void Hook()
        {
                if (own || OwnForced || hooked || hookTried)
                {
                        return;
                }
                Type type = FindType();
                if (type == null)
                {
                        return;
                }
                hookTried = true;
                try
                {
                        keysField = type.GetField("_keys", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        mapField = type.GetField("_map", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        normalize = type.GetMethod("NormalizeName", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        MethodInfo method = type.GetMethod("GetTexturePackDirsToScan", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        MethodInfo method2 = type.GetMethod("TrySwap", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (keysField == null || mapField == null || normalize == null || method == null || method2 == null || type.GetField("_replacedIds", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) == null || type.GetField("_notOurTex", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) == null)
                        {
                                throw new Exception("нет ожидаемых полей или методов (другая версия?)");
                        }
                        Harmony harmony = new Harmony("sova.exuvia.t2d");
                        harmony.Patch(method, new HarmonyMethod(typeof(T2D).GetMethod("DirsPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
                        harmony.Patch(method2, new HarmonyMethod(typeof(T2D).GetMethod("SwapPrefix", BindingFlags.Static | BindingFlags.NonPublic)), new HarmonyMethod(typeof(T2D).GetMethod("SwapPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                        hooked = true;
                        Plugin.Log.LogInfo("Exuvia: меню и интерфейс из скинов (Texture2D) теперь выключаются без перезапуска игры.");
                        try
                        {
                                MethodInfo method3 = type.GetMethod("BuildOverrideMap", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                                if (method3 == null)
                                {
                                        throw new Exception("нет BuildOverrideMap");
                                }
                                harmony.Patch(method3, new HarmonyMethod(typeof(T2D).GetMethod("BuildPrefix", BindingFlags.Static | BindingFlags.NonPublic)), new HarmonyMethod(typeof(T2D).GetMethod("BuildPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                        }
                        catch (Exception ex)
                        {
                                lazyBroken = true;
                                Plugin.Log.LogWarning("Exuvia: быстрое чтение картинок меню и интерфейса не включилось: " + ex.Message);
                        }
                }
                catch (Exception ex2)
                {
                        Plugin.Log.LogWarning("Exuvia: перехват CustomizerT2D не поставился (" + ex2.Message + ") — меню и интерфейс скина будут выключаться только после перезапуска игры.");
                }
        }

        private static bool BuildPrefix(object __instance, out Stopwatch __state)
        {
                __state = Stopwatch.StartNew();
                if (lazyBroken)
                {
                        lazyPaths = null;
                        lazyRecs = null;
                        return true;
                }
                try
                {
                        Type fieldType = mapField.FieldType;
                        Type type = fieldType.GetGenericArguments()[1];
                        IDictionary dictionary = (IDictionary)Activator.CreateInstance(fieldType, StringComparer.OrdinalIgnoreCase);
                        Dictionary<string, string> dictionary2 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        Dictionary<string, FileRec> dictionary3 = new Dictionary<string, FileRec>(StringComparer.OrdinalIgnoreCase);
                        Dictionary<string, int[]> dictionary4 = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
                        object instance = __instance;
                        Collect((string name) => Normalize(instance, name), dictionary3, dictionary4);
                        foreach (KeyValuePair<string, FileRec> item in dictionary3)
                        {
                                int[] array = dictionary4[item.Key];
                                dictionary[item.Key] = Activator.CreateInstance(type, NoBytes, array[0], array[1]);
                                dictionary2[item.Key] = item.Value.Path;
                        }
                        mapField.SetValue(__instance, dictionary);
                        keysField.SetValue(__instance, new HashSet<string>(dictionary2.Keys, StringComparer.OrdinalIgnoreCase));
                        lazyPaths = dictionary2;
                        lazyRecs = dictionary3;
                        return false;
                }
                catch (Exception ex)
                {
                        lazyBroken = true;
                        lazyPaths = null;
                        lazyRecs = null;
                        Plugin.Log.LogWarning("Exuvia: быстрое чтение картинок меню и интерфейса не сработало (" + ex.Message + ") — дальше их читает сам CustomizerT2D.");
                        return true;
                }
        }

        private static void Collect(Func<string, string> keyOf, Dictionary<string, FileRec> recs, Dictionary<string, int[]> sizes)
        {
                List<PackInfo> list = new List<PackInfo>();
                foreach (PackInfo pack in PackStore.Packs)
                {
                        if (pack.Enabled && HasWhole(pack))
                        {
                                list.Add(pack);
                        }
                }
                list.Sort((PackInfo x, PackInfo y) => StringComparer.OrdinalIgnoreCase.Compare(x.Dir, y.Dir));
                foreach (PackInfo enabledPack in PackStore.EnabledPacks)
                {
                        if (HasWhole(enabledPack) && !list.Contains(enabledPack))
                        {
                                list.Add(enabledPack);
                        }
                }
                foreach (PackInfo item in list)
                {
                        List<string> list2 = new List<string>();
                        if (!string.IsNullOrEmpty(item.Texture2DDir))
                        {
                                list2.Add(item.Texture2DDir);
                        }
                        list2.AddRange(item.ExtraTexture2DDirs);
                        foreach (string item2 in list2)
                        {
                                foreach (FileRec item3 in FileLister.List(item2, ".png"))
                                {
                                        string text = keyOf(Path.GetFileNameWithoutExtension(item3.Path));
                                        if (text != null && (PngSizes.Get(item3.Path, item3.Len, item3.Ticks, out var w, out var h) || SizeByDecoding(item3.Path, out w, out h)))
                                        {
                                                recs[text] = item3;
                                                sizes[text] = new int[2] { w, h };
                                        }
                                }
                        }
                }
        }

        private static bool HasWhole(PackInfo pack)
        {
                if (string.IsNullOrEmpty(pack.Texture2DDir))
                {
                        return pack.ExtraTexture2DDirs.Count > 0;
                }
                return true;
        }

        private static bool SizeByDecoding(string path, out int w, out int h)
        {
                w = 0;
                h = 0;
                Texture2D texture2D = null;
                try
                {
                        texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                        if (!texture2D.LoadImage(File.ReadAllBytes(path), markNonReadable: false))
                        {
                                return false;
                        }
                        w = texture2D.width;
                        h = texture2D.height;
                        return w > 0 && h > 0;
                }
                catch (Exception)
                {
                        return false;
                }
                finally
                {
                        if (texture2D != null)
                        {
                                UnityEngine.Object.Destroy(texture2D);
                        }
                }
        }

        private static void BuildPostfix(object __instance, Stopwatch __state)
        {
                try
                {
                        if (__state != null)
                        {
                                long elapsedMilliseconds = __state.ElapsedMilliseconds;
                                int num = ((keysField.GetValue(__instance) is HashSet<string> hashSet) ? hashSet.Count : 0);
                                if (elapsedMilliseconds >= 30 || num > 0)
                                {
                                        Plugin.Log.LogInfo("Exuvia: список картинок меню и интерфейса: " + num + " шт. за " + elapsedMilliseconds + " мс" + ((lazyPaths != null) ? " (без расшифровки)." : " (читал сам CustomizerT2D)."));
                                }
                        }
                }
                catch (Exception)
                {
                }
        }

        private static bool DirsPrefix(ref List<string> __result)
        {
                try
                {
                        List<string> list = new List<string>();
                        foreach (PackInfo pack in PackStore.Packs)
                        {
                                if (pack.Enabled && !string.IsNullOrEmpty(pack.Dir))
                                {
                                        list.Add(pack.Dir);
                                }
                        }
                        list.Sort(StringComparer.OrdinalIgnoreCase);
                        __result = list;
                        return false;
                }
                catch (Exception)
                {
                        return true;
                }
        }

        private static bool SwapPrefix(object __instance, Texture2D tex, ref bool __result, out string __state)
        {
                __state = null;
                if (backupBroken)
                {
                        return true;
                }
                try
                {
                        if (tex == null)
                        {
                                return true;
                        }
                        int instanceID = tex.GetInstanceID();
                        if (owner != __instance)
                        {
                                owner = __instance;
                                Type type = __instance.GetType();
                                replacedIds = type.GetField("_replacedIds", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(__instance) as HashSet<int>;
                                notOurs = type.GetField("_notOurTex", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(__instance) as HashSet<int>;
                        }
                        if (replacedIds != null && replacedIds.Contains(instanceID))
                        {
                                return true;
                        }
                        if (notOurs != null && notOurs.Contains(instanceID))
                        {
                                return true;
                        }
                        if (!(keysField.GetValue(__instance) is HashSet<string> { Count: not 0 } hashSet))
                        {
                                return true;
                        }
                        string text = Normalize(__instance, tex.name);
                        if (text == null || !hashSet.Contains(text))
                        {
                                return true;
                        }
                        IDictionary dictionary = mapField.GetValue(__instance) as IDictionary;
                        object obj = ((dictionary != null && dictionary.Contains(text)) ? dictionary[text] : null);
                        if (obj == null)
                        {
                                return true;
                        }
                        Type type2 = obj.GetType();
                        int num = (int)type2.GetField("Item2").GetValue(obj);
                        int num2 = (int)type2.GetField("Item3").GetValue(obj);
                        if (tex.width != num || tex.height != num2)
                        {
                                return true;
                        }
                        if (!saved.TryGetValue(instanceID, out var value))
                        {
                                try
                                {
                                        Backup(tex, instanceID, text);
                                        saved.TryGetValue(instanceID, out value);
                                }
                                catch (Exception ex)
                                {
                                        if (failedCopies < 5)
                                        {
                                                Plugin.Log.LogWarning("Exuvia: копия родной текстуры " + tex.name + " не снялась (" + ex.Message + ") — она вернётся к обычной только после перезапуска игры.");
                                        }
                                        failedCopies++;
                                }
                        }
                        if (value != null && Fast && !fastBroken && replacedIds != null && lazyRecs != null && lazyRecs.TryGetValue(text, out var value2) && FastSwap(value, value2))
                        {
                                replacedIds.Add(instanceID);
                                __result = true;
                                return false;
                        }
                        swapClock = Stopwatch.StartNew();
                        if (lazyPaths != null && lazyPaths.TryGetValue(text, out var value3))
                        {
                                byte[] array;
                                try
                                {
                                        array = File.ReadAllBytes(value3);
                                }
                                catch (Exception)
                                {
                                        array = NoBytes;
                                }
                                dictionary[text] = Activator.CreateInstance(type2, array, num, num2);
                                __state = text;
                        }
                        if (value != null)
                        {
                                value.Applied = true;
                                value.ShownPath = null;
                        }
                }
                catch (Exception ex3)
                {
                        backupBroken = true;
                        Plugin.Log.LogWarning("Exuvia: не удалось сохранить родную текстуру перед подменой (" + ex3.Message + ") — меню и интерфейс скина будут выключаться только после перезапуска игры.");
                }
                return true;
        }

        private static void SwapPostfix(object __instance, string __state, bool __result)
        {
                try
                {
                        if (swapClock != null)
                        {
                                if (__result)
                                {
                                        SwapCount++;
                                        SwapMs += swapClock.Elapsed.TotalMilliseconds;
                                }
                                swapClock = null;
                        }
                        if (__state != null)
                        {
                                IDictionary dictionary = mapField.GetValue(__instance) as IDictionary;
                                object obj = ((dictionary != null && dictionary.Contains(__state)) ? dictionary[__state] : null);
                                if (obj != null)
                                {
                                        Type type = obj.GetType();
                                        dictionary[__state] = Activator.CreateInstance(type, NoBytes, type.GetField("Item2").GetValue(obj), type.GetField("Item3").GetValue(obj));
                                }
                        }
                }
                catch (Exception)
                {
                }
        }

        private static string Normalize(object instance, string name)
        {
                return normalize.Invoke(normalize.IsStatic ? null : instance, new object[1] { name }) as string;
        }

        private static void Backup(Texture2D tex, int id, string key)
        {
                bool isReadable = tex.isReadable;
                Texture2D copy = CloneGpu(tex, "Exuvia backup " + tex.name, isReadable);
                saved[id] = new Saved
                {
                        Tex = tex,
                        Copy = copy,
                        Key = key,
                        WasReadable = isReadable,
                        Applied = false
                };
        }

        private static Texture2D CloneGpu(Texture2D tex, string name, bool keepReadable)
        {
                int mipCount = Math.Max(1, tex.mipmapCount);
                TextureFormat textureFormat = tex.format;
                switch (textureFormat)
                {
                case TextureFormat.DXT1Crunched:
                        textureFormat = TextureFormat.DXT1;
                        break;
                case TextureFormat.DXT5Crunched:
                        textureFormat = TextureFormat.DXT5;
                        break;
                case TextureFormat.ETC_RGB4Crunched:
                        textureFormat = TextureFormat.ETC_RGB4;
                        break;
                case TextureFormat.ETC2_RGBA8Crunched:
                        textureFormat = TextureFormat.ETC2_RGBA8;
                        break;
                }
                Texture2D texture2D = new Texture2D(tex.width, tex.height, textureFormat, mipCount, !tex.isDataSRGB);
                if (texture2D == null)
                {
                        throw new Exception("видеокарта не создала текстуру вида " + textureFormat);
                }
                try
                {
                        if (texture2D.graphicsFormat != tex.graphicsFormat || texture2D.mipmapCount != tex.mipmapCount)
                        {
                                throw new Exception("копия получилась другого вида: " + texture2D.graphicsFormat.ToString() + "/" + texture2D.mipmapCount + " вместо " + tex.graphicsFormat.ToString() + "/" + tex.mipmapCount);
                        }
                        texture2D.name = name;
                        texture2D.hideFlags = HideFlags.HideAndDontSave;
                        texture2D.Apply(updateMipmaps: false, !keepReadable);
                        Graphics.CopyTexture(tex, texture2D);
                        return texture2D;
                }
                catch (Exception)
                {
                        UnityEngine.Object.Destroy(texture2D);
                        throw;
                }
        }

        internal static bool Available()
        {
                if (!own)
                {
                        return FindType() != null;
                }
                return true;
        }

        private static bool FastSwap(Saved backup, FileRec rec)
        {
                if (backup.Applied && backup.ShownPath != null && string.Equals(backup.ShownPath, rec.Path, StringComparison.OrdinalIgnoreCase) && backup.ShownLen == rec.Len && backup.ShownTicks == rec.Ticks)
                {
                        return true;
                }
                if (IsDxt(backup.Tex))
                {
                        return DxtSwap(backup, rec);
                }
                if (copies.TryGetValue(rec.Path, out var value) && value.Ready && (value.Len != rec.Len || value.Ticks != rec.Ticks))
                {
                        DropCopy(value);
                        value = null;
                }
                if (value == null)
                {
                        value = StartCopy(backup, rec);
                        if (value == null)
                        {
                                return false;
                        }
                }
                if (!value.Waiting.Contains(backup))
                {
                        value.Waiting.Add(backup);
                }
                if (value.Ready)
                {
                        if (NeedsBlank(backup.Tex, value.Tex) && !Png.HasBlank(backup.Tex.width, backup.Tex.height))
                        {
                                DecodeJobs.Add(new DecodeJob
                                {
                                        NeedBlank = true,
                                        W = backup.Tex.width,
                                        H = backup.Tex.height,
                                        Owner = jobOwner
                                });
                        }
                        Flush(value);
                }
                return true;
        }

        private static bool IsDxt(Texture2D tex)
        {
                TextureFormat format = tex.format;
                if (format != TextureFormat.DXT1 && format != TextureFormat.DXT5 && format != TextureFormat.DXT1Crunched)
                {
                        return format == TextureFormat.DXT5Crunched;
                }
                return true;
        }

        private static bool DxtSwap(Saved backup, FileRec rec)
        {
                Texture2D tex = backup.Tex;
                if (copies.TryGetValue(rec.Path, out var value))
                {
                        if (value.Ready && value.Native && value.Tex != null && value.Len == rec.Len && value.Ticks == rec.Ticks && SameKind(tex, value.Tex))
                        {
                                Stopwatch stopwatch = Stopwatch.StartNew();
                                Graphics.CopyTexture(value.Tex, tex);
                                backup.Applied = true;
                                backup.ShownPath = value.Path;
                                backup.ShownLen = value.Len;
                                backup.ShownTicks = value.Ticks;
                                value.Used = Spare.Next();
                                SwapCount++;
                                SwapMs += stopwatch.Elapsed.TotalMilliseconds;
                                return true;
                        }
                        if (!value.Ready)
                        {
                                if (value.Native && value.Len == rec.Len && value.Ticks == rec.Ticks && value.Tex != null && SameKind(tex, value.Tex))
                                {
                                        if (!value.Waiting.Contains(backup))
                                        {
                                                value.Waiting.Add(backup);
                                        }
                                        return true;
                                }
                                return false;
                        }
                        DropCopy(value);
                }
                if (!dxtBroken)
                {
                        SkinCopy skinCopy = StartDxtCopy(backup, rec);
                        if (skinCopy != null)
                        {
                                skinCopy.Waiting.Add(backup);
                                return true;
                        }
                }
                OldSwap(backup, rec.Path, rec.Len, rec.Ticks);
                if (!backup.Applied || backup.ShownPath == null)
                {
                        return true;
                }
                try
                {
                        Texture2D texture2D = CloneGpu(tex, "Exuvia skin " + tex.name, keepReadable: false);
                        SkinCopy skinCopy2 = new SkinCopy();
                        skinCopy2.Path = rec.Path;
                        skinCopy2.Len = rec.Len;
                        skinCopy2.Ticks = rec.Ticks;
                        skinCopy2.Tex = texture2D;
                        skinCopy2.Ready = true;
                        skinCopy2.Native = true;
                        skinCopy2.Mips = texture2D.mipmapCount > 1;
                        skinCopy2.Bytes = (long)texture2D.width * (long)texture2D.height * ((texture2D.mipmapCount > 1) ? 4 : 3) / 3;
                        skinCopy2.Used = Spare.Next();
                        copies[rec.Path] = skinCopy2;
                }
                catch (Exception ex)
                {
                        if (transferWarnings++ < 5)
                        {
                                Plugin.Log.LogInfo("Exuvia: копия подменённой текстуры " + tex.name + " не снялась (" + ex.Message + ") — она будет подменяться по-старому.");
                        }
                }
                return true;
        }

        private unsafe static SkinCopy StartDxtCopy(Saved backup, FileRec rec)
        {
                Texture2D texture2D = null;
                try
                {
                        Texture2D tex = backup.Tex;
                        GraphicsFormat graphicsFormat = tex.graphicsFormat;
                        bool bc3 = tex.format == TextureFormat.DXT5 || tex.format == TextureFormat.DXT5Crunched;
                        int levels = Math.Max(1, tex.mipmapCount);
                        TextureCreationFlags textureCreationFlags = (TextureCreationFlags)1028;
                        if (levels > 1)
                        {
                                textureCreationFlags |= TextureCreationFlags.MipChain;
                        }
                        texture2D = new Texture2D(tex.width, tex.height, graphicsFormat, levels, textureCreationFlags);
                        texture2D.hideFlags = HideFlags.HideAndDontSave;
                        texture2D.name = "Exuvia skin " + tex.name;
                        if (!SameKind(tex, texture2D))
                        {
                                throw new Exception("копия получилась другого вида: " + texture2D.graphicsFormat.ToString() + "/" + texture2D.mipmapCount + " вместо " + tex.graphicsFormat.ToString() + "/" + tex.mipmapCount);
                        }
                        NativeArray<byte> rawTextureData = texture2D.GetRawTextureData<byte>();
                        long num = Dxt.Size(tex.width, tex.height, levels, bc3 ? 16 : 8);
                        if (rawTextureData.Length < num)
                        {
                                throw new InvalidOperationException("память текстуры меньше ожидаемой (" + rawTextureData.Length + " < " + num + ")");
                        }
                        SkinCopy skinCopy = new SkinCopy();
                        skinCopy.Path = rec.Path;
                        skinCopy.Len = rec.Len;
                        skinCopy.Ticks = rec.Ticks;
                        skinCopy.Tex = texture2D;
                        skinCopy.Mips = false;
                        skinCopy.Native = true;
                        skinCopy.Bytes = num;
                        DecodeJob obj = new DecodeJob
                        {
                                Path = rec.Path,
                                Dst = (IntPtr)rawTextureData.GetUnsafePtr(),
                                DstLen = rawTextureData.Length,
                                W = tex.width,
                                H = tex.height,
                                Tag = skinCopy,
                                Owner = jobOwner,
                                Urgent = true,
                                Done = CopyDone
                        };
                        int w = tex.width;
                        int h = tex.height;
                        obj.Work = delegate(DecodeJob j)
                        {
                                int len;
                                byte[] array = Png.ReadFile(j.Path, out len);
                                PngHead pngHead = Png.Parse(array, len);
                                if (pngHead.Problem != null)
                                {
                                        j.Problem = pngHead.Problem;
                                }
                                else if (!pngHead.Supported)
                                {
                                        j.Problem = "необычный PNG";
                                }
                                else if (pngHead.Width != w || pngHead.Height != h)
                                {
                                        j.Problem = "размер картинки не тот, что ожидался";
                                }
                                else
                                {
                                        byte[] array2 = new byte[(long)w * (long)h * 4];
                                        fixed (byte* dst = array2)
                                        {
                                                j.Problem = Png.Decode(array, pngHead, dst, array2.Length);
                                        }
                                        if (j.Problem == null)
                                        {
                                                j.Problem = Dxt.Encode(array2, w, h, levels, bc3, (byte*)(void*)j.Dst, j.DstLen);
                                        }
                                }
                        };
                        if (batchClock == null)
                        {
                                batchClock = Stopwatch.StartNew();
                                batchDecoded = (batchMoved = (batchOld = (batchPlain = 0)));
                                batchDecodeMs = (batchUploadMs = (batchMoveMs = (batchWorstMs = (batchPlainMs = 0.0))));
                        }
                        copies[rec.Path] = skinCopy;
                        copiesLoading++;
                        DecodeJobs.Add(obj);
                        return skinCopy;
                }
                catch (Exception ex)
                {
                        if (texture2D != null)
                        {
                                UnityEngine.Object.Destroy(texture2D);
                        }
                        dxtBroken = true;
                        Plugin.Log.LogWarning("Exuvia: сжатие частиц в фоне не заработало (" + ex.Message + ") — подменяю их по-старому.");
                        return null;
                }
        }

        private static bool NeedsBlank(Texture2D tex, Texture2D like)
        {
                if (!SameKind(tex, like))
                {
                        return GraphicsFormatUtility.IsCompressedFormat(tex.graphicsFormat);
                }
                return false;
        }

        private unsafe static SkinCopy StartCopy(Saved backup, FileRec rec)
        {
                Texture2D texture2D = null;
                try
                {
                        Texture2D tex = backup.Tex;
                        bool flag = backup.Copy != null && backup.Copy.mipmapCount > 1;
                        TextureCreationFlags textureCreationFlags = (TextureCreationFlags)1028;
                        if (flag)
                        {
                                textureCreationFlags |= TextureCreationFlags.MipChain;
                        }
                        texture2D = new Texture2D(tex.width, tex.height, tex.isDataSRGB ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm, textureCreationFlags);
                        texture2D.hideFlags = HideFlags.HideAndDontSave;
                        texture2D.name = "Exuvia skin " + tex.name;
                        NativeArray<byte> rawTextureData = texture2D.GetRawTextureData<byte>();
                        long num = (long)tex.width * (long)tex.height * 4;
                        if (rawTextureData.Length < num)
                        {
                                throw new InvalidOperationException("память текстуры меньше ожидаемой");
                        }
                        SkinCopy skinCopy = new SkinCopy();
                        skinCopy.Path = rec.Path;
                        skinCopy.Len = rec.Len;
                        skinCopy.Ticks = rec.Ticks;
                        skinCopy.Tex = texture2D;
                        skinCopy.Mips = flag;
                        skinCopy.Bytes = (flag ? (num * 4 / 3) : num);
                        DecodeJob job = new DecodeJob
                        {
                                Path = rec.Path,
                                Dst = (IntPtr)rawTextureData.GetUnsafePtr(),
                                DstLen = num,
                                W = tex.width,
                                H = tex.height,
                                Tag = skinCopy,
                                Owner = jobOwner,
                                Done = CopyDone,
                                NeedBlank = NeedsBlank(tex, texture2D)
                        };
                        if (batchClock == null)
                        {
                                batchClock = Stopwatch.StartNew();
                                batchDecoded = (batchMoved = (batchOld = (batchPlain = 0)));
                                batchDecodeMs = (batchUploadMs = (batchMoveMs = (batchWorstMs = (batchPlainMs = 0.0))));
                        }
                        copies[rec.Path] = skinCopy;
                        copiesLoading++;
                        DecodeJobs.Add(job);
                        return skinCopy;
                }
                catch (Exception ex)
                {
                        if (texture2D != null)
                        {
                                UnityEngine.Object.Destroy(texture2D);
                        }
                        fastBroken = true;
                        Plugin.Log.LogWarning("Exuvia: быстрая подмена меню и интерфейса не заработала (" + ex.Message + ") — подменяю по-старому.");
                        return null;
                }
        }

        private static void CopyDone(DecodeJob job)
        {
                if (!(job.Tag is SkinCopy skinCopy))
                {
                        return;
                }
                copiesLoading = Math.Max(0, copiesLoading - 1);
                if (!copies.TryGetValue(skinCopy.Path, out var value) || value != skinCopy)
                {
                        if (skinCopy.Tex != null)
                        {
                                UnityEngine.Object.Destroy(skinCopy.Tex);
                        }
                        return;
                }
                if (job.Problem != null)
                {
                        copies.Remove(skinCopy.Path);
                        if (skinCopy.Tex != null)
                        {
                                UnityEngine.Object.Destroy(skinCopy.Tex);
                        }
                        Plugin.Log.LogInfo("Exuvia: " + Path.GetFileName(skinCopy.Path) + ": в фоне не вышло (" + job.Problem + "), подменяю в главном потоке.");
                        foreach (Saved item in skinCopy.Waiting)
                        {
                                if (Wanted(item, skinCopy.Path))
                                {
                                        OldSwap(item, skinCopy.Path, skinCopy.Len, skinCopy.Ticks);
                                }
                        }
                        skinCopy.Waiting.Clear();
                        return;
                }
                Stopwatch stopwatch = Stopwatch.StartNew();
                try
                {
                        skinCopy.Tex.Apply(skinCopy.Mips, makeNoLongerReadable: true);
                }
                catch (Exception ex)
                {
                        copies.Remove(skinCopy.Path);
                        UnityEngine.Object.Destroy(skinCopy.Tex);
                        Plugin.Log.LogWarning("Exuvia: " + Path.GetFileName(skinCopy.Path) + ": картинка не отправилась в видеокарту (" + ex.Message + "), подменяю по-старому.");
                        foreach (Saved item2 in skinCopy.Waiting)
                        {
                                if (Wanted(item2, skinCopy.Path))
                                {
                                        OldSwap(item2, skinCopy.Path, skinCopy.Len, skinCopy.Ticks);
                                }
                        }
                        skinCopy.Waiting.Clear();
                        return;
                }
                skinCopy.Ready = true;
                skinCopy.Used = Spare.Next();
                batchDecoded++;
                batchDecodeMs += job.Ms;
                double totalMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
                batchUploadMs += totalMilliseconds;
                if (totalMilliseconds > batchWorstMs)
                {
                        batchWorstMs = totalMilliseconds;
                }
                Flush(skinCopy);
        }

        private static void Flush(SkinCopy copy)
        {
                foreach (Saved item in copy.Waiting)
                {
                        transfers.Enqueue(new KeyValuePair<SkinCopy, Saved>(copy, item));
                }
                copy.Waiting.Clear();
        }

        private static bool Wanted(Saved backup, string path)
        {
                if (backup.Tex != null && lazyPaths != null && lazyPaths.TryGetValue(backup.Key, out var value))
                {
                        return string.Equals(value, path, StringComparison.OrdinalIgnoreCase);
                }
                return false;
        }

        private static bool SameKind(Texture2D a, Texture2D b)
        {
                if (a.width == b.width && a.height == b.height && a.graphicsFormat == b.graphicsFormat)
                {
                        return a.mipmapCount == b.mipmapCount;
                }
                return false;
        }

        private static bool Transfer(SkinCopy copy, Saved backup)
        {
                if (copy.Tex == null || !Wanted(backup, copy.Path))
                {
                        return true;
                }
                Texture2D tex = backup.Tex;
                Stopwatch stopwatch = Stopwatch.StartNew();
                try
                {
                        if (!SameKind(tex, copy.Tex))
                        {
                                if (GraphicsFormatUtility.IsCompressedFormat(tex.graphicsFormat))
                                {
                                        if (!Png.HasBlank(tex.width, tex.height) && blankWaits < 600)
                                        {
                                                blankWaits++;
                                                return false;
                                        }
                                        if (!tex.LoadImage(Png.Blank(tex.width, tex.height), markNonReadable: false))
                                        {
                                                throw new Exception("текстура не приняла пустую картинку");
                                        }
                                        double totalMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
                                        batchPlain++;
                                        batchPlainMs += totalMilliseconds;
                                }
                                else if (tex.isReadable && tex.Reinitialize(copy.Tex.width, copy.Tex.height, copy.Tex.graphicsFormat, copy.Tex.mipmapCount > 1))
                                {
                                        tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                                }
                        }
                        if (SameKind(tex, copy.Tex))
                        {
                                Graphics.CopyTexture(copy.Tex, tex);
                        }
                        else if (tex.width != copy.Tex.width || tex.height != copy.Tex.height || !Graphics.ConvertTexture(copy.Tex, tex))
                        {
                                throw new Exception("видеокарта не смогла скопировать (текстура " + tex.width + "x" + tex.height + " " + tex.graphicsFormat.ToString() + ")");
                        }
                        backup.Applied = true;
                        backup.ShownPath = copy.Path;
                        backup.ShownLen = copy.Len;
                        backup.ShownTicks = copy.Ticks;
                        copy.Used = Spare.Next();
                        double totalMilliseconds2 = stopwatch.Elapsed.TotalMilliseconds;
                        SwapCount++;
                        SwapMs += totalMilliseconds2;
                        batchMoved++;
                        batchMoveMs += totalMilliseconds2;
                        if (totalMilliseconds2 > batchWorstMs)
                        {
                                batchWorstMs = totalMilliseconds2;
                        }
                }
                catch (Exception ex)
                {
                        if (transferWarnings++ < 5)
                        {
                                Plugin.Log.LogWarning("Exuvia: быстрая подмена текстуры " + tex.name + " не вышла (" + ex.Message + ") — подменяю по-старому.");
                        }
                        OldSwap(backup, copy.Path, copy.Len, copy.Ticks);
                }
                return true;
        }

        private static void OldSwap(Saved backup, string path, long len, long ticks)
        {
                Stopwatch stopwatch = Stopwatch.StartNew();
                try
                {
                        if (!(backup.Tex == null))
                        {
                                if (!backup.Tex.LoadImage(File.ReadAllBytes(path), markNonReadable: false))
                                {
                                        throw new Exception("Unity не смог прочитать картинку");
                                }
                                backup.Applied = true;
                                backup.ShownPath = path;
                                backup.ShownLen = len;
                                backup.ShownTicks = ticks;
                                SwapCount++;
                                SwapMs += stopwatch.Elapsed.TotalMilliseconds;
                                batchOld++;
                                MobileUtil.Paid(0.2f);
                        }
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: текстура " + ((backup.Tex != null) ? backup.Tex.name : "?") + " не подменилась: " + ex.Message);
                }
        }

        private static void QueueSwap(Saved backup, FileRec rec)
        {
                for (int i = 0; i < pendingSwaps.Count; i++)
                {
                        PendingSwap pendingSwap = pendingSwaps[i];
                        if (pendingSwap.Backup == backup)
                        {
                                pendingSwap.Rec = rec;
                                pendingSwap.HasRec = true;
                                return;
                        }
                }
                PendingSwap item = new PendingSwap();
                item.Backup = backup;
                item.Rec = rec;
                item.HasRec = true;
                pendingSwaps.Add(item);
        }

        private static void ProcessPending()
        {
                if (pendingSwaps.Count == 0 || !MobileUtil.Due())
                {
                        return;
                }
                PendingSwap item = pendingSwaps[0];
                pendingSwaps.RemoveAt(0);
                if (item.Backup != null && item.Backup.Tex != null && item.HasRec && Wanted(item.Backup, item.Rec.Path))
                {
                        OldSwap(item.Backup, item.Rec.Path, item.Rec.Len, item.Rec.Ticks);
                        MobileUtil.Paid(0.2f);
                }
        }

        private static void DropCopy(SkinCopy copy)
        {
                if (copies.TryGetValue(copy.Path, out var value) && value == copy)
                {
                        copies.Remove(copy.Path);
                }
                if (copy.Tex != null)
                {
                        UnityEngine.Object.Destroy(copy.Tex);
                }
        }

        internal static void Tick()
        {
                if (own && ownKeys.Count > 0)
                {
                        try
                        {
                                OwnScanTick();
                        }
                        catch (Exception)
                        {
                                scan = null;
                        }
                }
                if (Plugin.Mobile)
                {
                        ProcessPending();
                }
                if (copiesLoading == 0 && transfers.Count == 0 && batchClock == null)
                {
                        return;
                }
                if (copiesLoading > 0 || transfers.Count > 0)
                {
                        Stopwatch stopwatch = Stopwatch.StartNew();
                        while (DecodeJobs.PumpOne() && !(stopwatch.Elapsed.TotalMilliseconds >= 4.0))
                        {
                        }
                        if (copiesLoading > 0 && DecodeJobs.Outstanding == 0 && !DecodeJobs.HasDone)
                        {
                                Plugin.Log.LogWarning("Exuvia: фоновые потоки не вернули картинок меню и интерфейса: " + copiesLoading + ".");
                                foreach (SkinCopy item2 in new List<SkinCopy>(copies.Values))
                                {
                                        if (!item2.Ready)
                                        {
                                                copies.Remove(item2.Path);
                                        }
                                }
                                copiesLoading = 0;
                        }
                }
                if (transfers.Count > 0)
                {
                        Stopwatch stopwatch2 = Stopwatch.StartNew();
                        int count = transfers.Count;
                        while (count-- > 0 && transfers.Count > 0)
                        {
                                KeyValuePair<SkinCopy, Saved> item = transfers.Dequeue();
                                if (!Transfer(item.Key, item.Value))
                                {
                                        transfers.Enqueue(item);
                                }
                                if (stopwatch2.Elapsed.TotalMilliseconds >= 4.0)
                                {
                                        break;
                                }
                        }
                        if (transfers.Count == 0)
                        {
                                blankWaits = 0;
                        }
                }
                if (batchClock != null && copiesLoading == 0 && transfers.Count == 0)
                {
                        if (batchDecoded + batchMoved + batchOld > 0)
                        {
                                Plugin.Log.LogInfo("Exuvia: меню и интерфейс: в текстуры игры перенесено картинок: " + batchMoved + " за " + batchClock.ElapsedMilliseconds + " мс (расшифровано в фоне: " + batchDecoded + ", суммарно " + batchDecodeMs.ToString("0") + " мс; отправка в видеокарту " + batchUploadMs.ToString("0") + " мс, перенос " + batchMoveMs.ToString("0") + " мс, из него превращение сжатых текстур игры в несжатые: " + batchPlain + " шт., " + batchPlainMs.ToString("0") + " мс; самая долгая заминка " + batchWorstMs.ToString("0.0") + " мс" + ((batchOld > 0) ? ("; по-старому подменено: " + batchOld) : "") + "); готовых картинок в памяти: " + copies.Count + " (~" + CopiesBytes() / 1048576 + " МБ)");
                        }
                        batchClock = null;
                        TrimCopies();
                }
        }

        private static long CopiesBytes()
        {
                long num = 0L;
                foreach (SkinCopy value in copies.Values)
                {
                        num += value.Bytes;
                }
                return num;
        }

        internal static void EnableOwn()
        {
                if (!own && (OwnForced || FindType() == null))
                {
                        own = true;
                        if (OwnForced && FindType() != null)
                        {
                                Plugin.Log.LogInfo("Exuvia [mobile]: CustomizerT2D is installed, but its Unity hook points do not work on mobile — Exuvia uses its own scan-based Texture2D engine instead.");
                        }
                        hooked = true;
                        replacedIds = new HashSet<int>();
                        notOurs = new HashSet<int>();
                        if (!Plugin.Mobile)
                        {
                                // [mobile] Material/SpriteRenderer/Image setters are Unity engine
                                // functions with no hook points on iPhone: the loader accepts the
                                // patches silently but they never run. The periodic OwnScanTick
                                // sweep applies everything there instead.
                                try
                                {
                                        Harmony harmony = new Harmony("sova.exuvia.t2d.own");
                                        PatchOwn(harmony, typeof(Material).GetProperty("mainTexture").GetSetMethod(), typeof(T2D).GetMethod("OwnTexture", BindingFlags.Static | BindingFlags.NonPublic), "Material.mainTexture");
                                        PatchOwn(harmony, typeof(Material).GetMethod("SetTexture", new Type[2]
                                        {
                                                typeof(string),
                                                typeof(Texture)
                                        }), typeof(T2D).GetMethod("OwnTexture", BindingFlags.Static | BindingFlags.NonPublic), "Material.SetTexture");
                                        PatchOwn(harmony, typeof(SpriteRenderer).GetProperty("sprite").GetSetMethod(), typeof(T2D).GetMethod("OwnSprite", BindingFlags.Static | BindingFlags.NonPublic), "SpriteRenderer.sprite");
                                        PatchOwn(harmony, typeof(Image).GetProperty("sprite").GetSetMethod(), typeof(T2D).GetMethod("OwnSprite", BindingFlags.Static | BindingFlags.NonPublic), "Image.sprite");
                                }
                                catch (Exception ex)
                                {
                                        Plugin.Log.LogWarning("Exuvia: перехваты для меню и интерфейса не поставились (" + ex.Message + ") — текстуры будут находиться только обходом.");
                                }
                        }
                        BuildOwn();
                        Plugin.Log.LogInfo("Exuvia: CustomizerT2D не найден — меню и интерфейс скинов (папки Texture2D) подменяю сам; картинок во включённых скинах: " + ownKeys.Count + ".");
                        if (ownKeys.Count > 0)
                        {
                                ScanAll();
                        }
                }
        }

        private static void PatchOwn(Harmony harmony, MethodBase target, MethodInfo postfix, string what)
        {
                try
                {
                        if (target == null || postfix == null)
                        {
                                throw new Exception("не найден");
                        }
                        harmony.Patch(target, null, new HarmonyMethod(postfix));
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: перехват " + what + " не поставился (" + ex.Message + ").");
                }
        }

        private static void OwnTexture(Texture value)
        {
                if (ownKeys.Count != 0)
                {
                        Texture2D texture2D = value as Texture2D;
                        if (texture2D != null)
                        {
                                OwnTry(texture2D);
                        }
                }
        }

        private static void OwnSprite(Sprite value)
        {
                if (ownKeys.Count == 0 || value == null)
                {
                        return;
                }
                try
                {
                        Texture2D texture = value.texture;
                        if (texture != null)
                        {
                                OwnTry(texture);
                        }
                }
                catch (Exception)
                {
                }
        }

        private static void BuildOwn()
        {
                Stopwatch stopwatch = Stopwatch.StartNew();
                pendingSwaps.Clear();
                Dictionary<string, FileRec> dictionary = new Dictionary<string, FileRec>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, int[]> sizes = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
                try
                {
                        Collect(PackStore.TextureKey, dictionary, sizes);
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: список картинок меню и интерфейса не составился: " + ex.Message);
                }
                Dictionary<string, string> dictionary2 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, FileRec> item in dictionary)
                {
                        dictionary2[item.Key] = item.Value.Path;
                }
                lazyPaths = dictionary2;
                lazyRecs = dictionary;
                ownSizes = sizes;
                ownKeys = new HashSet<string>(dictionary2.Keys, StringComparer.OrdinalIgnoreCase);
                if (stopwatch.ElapsedMilliseconds >= 30 || ownKeys.Count > 0)
                {
                        Plugin.Log.LogInfo("Exuvia: список картинок меню и интерфейса: " + ownKeys.Count + " шт. за " + stopwatch.ElapsedMilliseconds + " мс (без расшифровки).");
                }
        }

        private static void OwnTry(Texture2D tex)
        {
                if (inOwn)
                {
                        return;
                }
                inOwn = true;
                try
                {
                        int instanceID = tex.GetInstanceID();
                        if (replacedIds.Contains(instanceID) || notOurs.Contains(instanceID))
                        {
                                return;
                        }
                        if (replacedIds.Count > 16384 || notOurs.Count > 16384)
                        {
                                replacedIds.Clear();
                                notOurs.Clear();
                        }
                        string text = PackStore.TextureKey(tex.name);
                        int[] value = null;
                        if (text == null || !lazyRecs.TryGetValue(text, out var value2) || !ownSizes.TryGetValue(text, out value) || tex.width != value[0] || tex.height != value[1])
                        {
                                if (text != null && value != null && sizeWarned.Add(text))
                                {
                                        Plugin.Log.LogWarning("Exuvia: картинка скина для текстуры " + tex.name + " другого размера (" + value[0] + "x" + value[1] + " вместо " + tex.width + "x" + tex.height + ") — не подменяю.");
                                }
                                notOurs.Add(instanceID);
                                return;
                        }
                        if (!saved.TryGetValue(instanceID, out var value3) && !backupBroken)
                        {
                                try
                                {
                                        Backup(tex, instanceID, text);
                                        saved.TryGetValue(instanceID, out value3);
                                }
                                catch (Exception ex)
                                {
                                        if (failedCopies < 5)
                                        {
                                                Plugin.Log.LogWarning("Exuvia: копия родной текстуры " + tex.name + " не снялась (" + ex.Message + ") — она вернётся к обычной только после перезапуска игры.");
                                        }
                                        failedCopies++;
                                }
                        }
                        if (value3 != null)
                        {
                                if (!Fast || fastBroken)
                                {
                                        if (Plugin.Mobile)
                                        {
                                                replacedIds.Add(instanceID);
                                                if (value3.ShownPath == null || !string.Equals(value3.ShownPath, value2.Path, StringComparison.OrdinalIgnoreCase) || value3.ShownLen != value2.Len || value3.ShownTicks != value2.Ticks)
                                                {
                                                        QueueSwap(value3, value2);
                                                }
                                                return;
                                        }
                                        OldSwap(value3, value2.Path, value2.Len, value2.Ticks);
                                }
                                else if (!FastSwap(value3, value2))
                                {
                                        OldSwap(value3, value2.Path, value2.Len, value2.Ticks);
                                }
                                replacedIds.Add(instanceID);
                                return;
                        }
                        // [iOS r7] no native backup was taken: this decodes straight into the
                        // game's texture, so it waits for the pace gate and is simply retried on
                        // the next sweep if the gate is closed (nothing is marked as not-ours)
                        if (Plugin.Mobile && !MobileUtil.Due())
                        {
                                return;
                        }
                        bool flag = false;
                        try
                        {
                                flag = tex.LoadImage(File.ReadAllBytes(value2.Path), markNonReadable: false);
                        }
                        catch (Exception)
                        {
                        }
                        if (flag)
                        {
                                replacedIds.Add(instanceID);
                                SwapCount++;
                                MobileUtil.Paid(0.2f);
                        }
                        else
                        {
                                notOurs.Add(instanceID);
                        }
                }
                catch (Exception ex3)
                {
                        if (transferWarnings++ < 5)
                        {
                                Plugin.Log.LogWarning("Exuvia: подмена текстуры меню и интерфейса не вышла: " + ex3.Message);
                        }
                }
                finally
                {
                        inOwn = false;
                }
        }

        private static void ScanAll()
        {
                if (Plugin.Mobile)
                {
                        // [iOS r7] never walk every loaded Texture2D in one frame on mobile;
                        // OwnScanTick takes the snapshot and handles it in 0.5 ms slices
                        scan = null;
                        snapshotAt = -100f;
                        nextScanTick = 0f;
                        return;
                }
                Texture2D[] array = Resources.FindObjectsOfTypeAll<Texture2D>();
                for (int i = 0; i < array.Length; i++)
                {
                        if (array[i] != null)
                        {
                                OwnTry(array[i]);
                        }
                }
                scan = null;
        }

        internal static void Rescan()
        {
                if (!own || ownKeys.Count == 0)
                {
                        return;
                }
                try
                {
                        ScanAll();
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia: обход текстур меню и интерфейса не удался: " + ex.Message);
                }
        }

        private static void OwnScanTick()
        {
                float unscaledTime = Time.unscaledTime;
                if (unscaledTime < nextScanTick)
                {
                        return;
                }
                nextScanTick = unscaledTime + 0.5f;
                if (scan == null)
                {
                        if (unscaledTime - snapshotAt < (Plugin.Mobile ? 8f : 3f))
                        {
                                return;
                        }
                        scan = Resources.FindObjectsOfTypeAll<Texture2D>();
                        scanAt = 0;
                        snapshotAt = unscaledTime;
                }
                Stopwatch stopwatch = Stopwatch.StartNew();
                while (scanAt < scan.Length)
                {
                        Texture2D texture2D = scan[scanAt++];
                        if (texture2D != null)
                        {
                                OwnTry(texture2D);
                        }
                        if (stopwatch.Elapsed.TotalMilliseconds >= 0.5)
                        {
                                break;
                        }
                }
                if (scanAt >= scan.Length)
                {
                        scan = null;
                }
        }

        private static string ReloadOwn()
        {
                Stopwatch stopwatch = Stopwatch.StartNew();
                int swapCount = SwapCount;
                replacedIds.Clear();
                notOurs.Clear();
                BuildOwn();
                if (ownKeys.Count > 0)
                {
                        ScanAll();
                }
                long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
                RestoreUnwanted(ownKeys);
                Plugin.Log.LogInfo("Exuvia: меню и интерфейс перечитаны за " + stopwatch.ElapsedMilliseconds + " мс (подменено сразу: " + (SwapCount - swapCount) + ", ждут переноса: " + transfers.Count + ", расшифровываются в фоне: " + copiesLoading + ", возврат родных: " + (stopwatch.ElapsedMilliseconds - elapsedMilliseconds) + " мс).");
                return null;
        }

        private static void TrimCopies()
        {
                Spare.Trim();
        }

        private static bool Evictable(SkinCopy copy)
        {
                if (copy.Ready && copy.Waiting.Count == 0)
                {
                        return transfers.Count == 0;
                }
                return false;
        }

        internal static bool EvictOldestSpare()
        {
                SkinCopy skinCopy = null;
                foreach (SkinCopy value in copies.Values)
                {
                        if (Evictable(value) && (skinCopy == null || value.Used < skinCopy.Used))
                        {
                                skinCopy = value;
                        }
                }
                if (skinCopy == null)
                {
                        return false;
                }
                DropCopy(skinCopy);
                return true;
        }

        internal static string Reload()
        {
                try
                {
                        if (own)
                        {
                                return ReloadOwn();
                        }
                        Type type = FindType();
                        if (type == null)
                        {
                                return L.T("CustomizerT2D не найден", "CustomizerT2D not found");
                        }
                        Hook();
                        PropertyInfo property = type.GetProperty("Instance", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        MethodInfo method = type.GetMethod("ForceReloadAllTextures", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (property == null || method == null)
                        {
                                return L.T("В CustomizerT2D нет нужных методов (другая версия?)", "CustomizerT2D has no expected methods (other version?)");
                        }
                        object value = property.GetValue(null, null);
                        UnityEngine.Object @object = value as UnityEngine.Object;
                        if (value == null || @object == null)
                        {
                                return L.T("CustomizerT2D ещё не запущен", "CustomizerT2D is not running yet");
                        }
                        Stopwatch stopwatch = Stopwatch.StartNew();
                        int swapCount = SwapCount;
                        method.Invoke(value, null);
                        long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
                        if (hooked)
                        {
                                RestoreUnwanted(keysField.GetValue(value) as HashSet<string>);
                        }
                        Plugin.Log.LogInfo("Exuvia: меню и интерфейс перечитаны за " + stopwatch.ElapsedMilliseconds + " мс (подменено сразу: " + (SwapCount - swapCount) + ", ждут переноса: " + transfers.Count + ", расшифровываются в фоне: " + copiesLoading + ", возврат родных: " + (stopwatch.ElapsedMilliseconds - elapsedMilliseconds) + " мс).");
                        return null;
                }
                catch (Exception ex)
                {
                        Exception ex2 = ((ex.InnerException != null) ? ex.InnerException : ex);
                        Plugin.Log.LogWarning("Exuvia: не удалось перечитать картинки меню и интерфейса: " + ex2);
                        return ex2.Message;
                }
        }

        internal static void Prune()
        {
                if (saved.Count == 0)
                {
                        return;
                }
                foreach (KeyValuePair<int, Saved> item in new List<KeyValuePair<int, Saved>>(saved))
                {
                        if (!(item.Value.Tex != null))
                        {
                                if (item.Value.Copy != null)
                                {
                                        UnityEngine.Object.Destroy(item.Value.Copy);
                                }
                                saved.Remove(item.Key);
                        }
                }
        }

        private static void RestoreUnwanted(HashSet<string> keys)
        {
                int num = 0;
                int num2 = 0;
                int num3 = 0;
                int num4 = 0;
                foreach (KeyValuePair<int, Saved> item in new List<KeyValuePair<int, Saved>>(saved))
                {
                        Saved value = item.Value;
                        if (value.Tex == null)
                        {
                                num4++;
                                if (value.Copy != null)
                                {
                                        UnityEngine.Object.Destroy(value.Copy);
                                }
                                saved.Remove(item.Key);
                        }
                        else
                        {
                                if (!value.Applied || (keys != null && keys.Contains(value.Key)))
                                {
                                        continue;
                                }
                                bool flag = false;
                                try
                                {
                                        if (value.ShownPath != null && copies.TryGetValue(value.ShownPath, out var value2))
                                        {
                                                value2.Used = Spare.Next();
                                        }
                                        flag = RestoreOne(value);
                                        if (flag)
                                        {
                                                num++;
                                        }
                                        else
                                        {
                                                num2++;
                                        }
                                        value.Applied = false;
                                        value.ShownPath = null;
                                }
                                catch (Exception ex)
                                {
                                        num3++;
                                        Plugin.Log.LogWarning("Exuvia: текстура " + value.Tex.name + " не вернулась к родной: " + ex.Message);
                                }
                                if (flag)
                                {
                                        if (value.Copy != null)
                                        {
                                                UnityEngine.Object.Destroy(value.Copy);
                                        }
                                        saved.Remove(item.Key);
                                }
                        }
                }
                if (num + num2 + num3 > 0)
                {
                        Plugin.Log.LogInfo("Exuvia: родной вид возвращён текстурам: " + (num + num2) + ((num2 > 0) ? (" (из них в несжатом виде: " + num2 + ")") : "") + ((num3 > 0) ? (", не вышло: " + num3) : "") + ((num4 > 0) ? ("; уже выгружено игрой: " + num4) : "") + "; копий в памяти: " + saved.Count);
                }
        }

        private static bool RestoreOne(Saved backup)
        {
                Texture2D tex = backup.Tex;
                Texture2D copy = backup.Copy;
                if (copy == null)
                {
                        throw new Exception("копия пропала");
                }
                bool flag = tex.width == copy.width && tex.height == copy.height && tex.graphicsFormat == copy.graphicsFormat && tex.mipmapCount == copy.mipmapCount;
                bool flag2 = Fast && !fastBroken && backup.ShownPath != null;
                if (!flag && tex.isReadable && !flag2 && tex.Reinitialize(copy.width, copy.height, copy.graphicsFormat, copy.mipmapCount > 1))
                {
                        tex.Apply(updateMipmaps: false, !backup.WasReadable);
                        flag = tex.graphicsFormat == copy.graphicsFormat && tex.mipmapCount == copy.mipmapCount;
                }
                if (flag)
                {
                        Graphics.CopyTexture(copy, tex);
                        return true;
                }
                if (!Graphics.ConvertTexture(copy, tex))
                {
                        throw new Exception("видеокарта не смогла скопировать");
                }
                return false;
        }

        private static Type FindType()
        {
                if (cached != null)
                {
                        return cached;
                }
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                foreach (Assembly assembly in assemblies)
                {
                        try
                        {
                                if (!assembly.IsDynamic)
                                {
                                        Type type = assembly.GetType("CustomizerT2DOnly.CustomizerT2DOnly", throwOnError: false);
                                        if (type != null)
                                        {
                                                cached = type;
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
