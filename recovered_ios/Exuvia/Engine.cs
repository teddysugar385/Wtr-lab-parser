using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Exuvia;

internal static class Engine
{
	private sealed class Rec
	{
		internal Material Mat;

		internal Texture Original;

		internal string OrigName;

		internal string Path;
	}

	private sealed class Cached
	{
		internal Texture2D Tex;

		internal long Len;

		internal long Ticks;

		internal bool Failed;

		internal long Used;

		internal long Bytes;

		internal bool Idle;
	}

	private sealed class Loading
	{
		internal string Path;

		internal string OrigName;

		internal long Len;

		internal long Ticks;

		internal Texture2D Tex;

		internal Texture Template;

		internal bool Mips;

		internal int W;

		internal int H;

		internal bool Started;

		internal readonly List<Waiter> Waiters = new List<Waiter>();
	}

	private sealed class Waiter
	{
		internal Material Mat;

		internal int Id;

		internal string Collection;

		internal string Orig;
	}

	private sealed class Ctx
	{
		internal Stopwatch Sw;

		internal double Budget;

		internal bool OutOfBudget;

		internal bool Pending;

		internal int Applied;

		internal int Restored;

		internal int Decoded;

		internal int Want;

		internal int Have;
	}

	private const double UploadBudgetMs = 6.0;

	private const double CreateBudgetMs = 4.0;

	private const int WaitAllLimitMs = 30000;

	private static readonly Dictionary<int, Rec> recs = new Dictionary<int, Rec>();

	private static readonly Dictionary<string, Cached> cache = new Dictionary<string, Cached>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<Texture2D> graveyard = new List<Texture2D>();

	private static readonly Dictionary<string, Loading> loading = new Dictionary<string, Loading>(StringComparer.OrdinalIgnoreCase);

	private static readonly Queue<Loading> toStart = new Queue<Loading>();

	private static readonly object jobOwner = new object();

	private static bool fresh;

	private static Stopwatch batchClock;

	private static int batchCount;

	private static int batchFallbacks;

	private static double batchDecodeMs;

	private static double batchUploadMs;

	private static double batchWorstUploadMs;

	private static double batchCreateMs;

	private static double batchWorstCreateMs;

	private static bool backgroundBroken;

	internal static bool Background = true;

	private static bool needApply;

	private static int seenVersion = -1;

	private static int pass;

	// [iOS r8] On iPhone the Unity setters (Material.mainTexture and friends) have no
	// hook points, so the mod never learns about a material the game touches on its
	// own. The game creates collections lazily while playing (an attack pulls in
	// its own "… Cln" collection, the crest swaps the weapon atlas, and so on), and
	// those stayed vanilla until some unrelated event ran a pass - that is the
	// "Hornet goes back to normal during the basic attack" report. A cheap paced
	// sweep re-checks the loaded collections ten times a second using the
	// pictures already in memory (no disk access, no decoding), so a new or reset
	// material gets the skin back before the eye can follow it.
	private const float SweepEvery = 0.1f;

	private const float ListEvery = 0.25f;

	private static float nextSweep;

	private static float nextList;

	private static tk2dSpriteCollectionData[] collections;

	private static bool fast;

	private static float lastFastLog = -100f;

	private static int fastSkipped;

	private static int sweepAt;

	internal static int MaxCacheMb = 1500;

	internal static bool Pending;

	// [iOS r6] progress of the current apply pass, shown by the skins screen
	internal static int WantTotal;

	internal static int WantHave;

	internal static long SpareBytes
	{
		get
		{
			long num = 0L;
			foreach (Cached value in cache.Values)
			{
				if (value.Idle && value.Tex != null)
				{
					num += value.Bytes;
				}
			}
			return num;
		}
	}

	internal static long OldestSpare
	{
		get
		{
			long num = long.MaxValue;
			foreach (Cached value in cache.Values)
			{
				if (value.Idle && value.Tex != null && value.Used < num)
				{
					num = value.Used;
				}
			}
			return num;
		}
	}

	internal static int LoadingCount => loading.Count;

	internal static int AppliedCount => recs.Count;

	internal static int CachedCount
	{
		get
		{
			int num = 0;
			foreach (Cached value in cache.Values)
			{
				if (value.Tex != null)
				{
					num++;
				}
			}
			return num;
		}
	}

	internal static double CachedMegabytes
	{
		get
		{
			double num = 0.0;
			foreach (Cached value in cache.Values)
			{
				if (value.Tex != null)
				{
					num += (double)value.Bytes;
				}
			}
			return num / 1048576.0;
		}
	}

	private static bool StartLoad(string path, long len, long ticks, string origName, Texture template)
	{
		if (!PngSizes.Get(path, len, ticks, out var w, out var h))
		{
			return false;
		}
		if (w > SystemInfo.maxTextureSize || h > SystemInfo.maxTextureSize)
		{
			return false;
		}
		Loading loading = new Loading();
		loading.Path = path;
		loading.OrigName = origName;
		loading.Len = len;
		loading.Ticks = ticks;
		loading.Template = template;
		loading.W = w;
		loading.H = h;
		loading.Mips = template == null || template.mipmapCount > 1;
		if (Engine.loading.Count == 0 && batchClock == null)
		{
			batchClock = Stopwatch.StartNew();
			batchCount = 0;
			batchFallbacks = 0;
			batchDecodeMs = (batchUploadMs = (batchWorstUploadMs = (batchCreateMs = (batchWorstCreateMs = 0.0))));
		}
		Engine.loading[path] = loading;
		toStart.Enqueue(loading);
		return true;
	}

	private unsafe static bool Begin(Loading load)
	{
		Texture2D texture2D = null;
		try
		{
			TextureCreationFlags textureCreationFlags = (TextureCreationFlags)1028;
			if (load.Mips)
			{
				textureCreationFlags |= TextureCreationFlags.MipChain;
			}
			texture2D = new Texture2D(load.W, load.H, GraphicsFormat.R8G8B8A8_SRGB, textureCreationFlags);
			texture2D.hideFlags = HideFlags.HideAndDontSave;
			NativeArray<byte> rawTextureData = texture2D.GetRawTextureData<byte>();
			long num = (long)load.W * (long)load.H * 4;
			if (rawTextureData.Length < num)
			{
				throw new InvalidOperationException("память текстуры меньше ожидаемой");
			}
			DecodeJob job = new DecodeJob
			{
				Path = load.Path,
				Dst = (IntPtr)rawTextureData.GetUnsafePtr(),
				DstLen = num,
				W = load.W,
				H = load.H,
				Tag = load,
				Owner = jobOwner,
				Done = Finish
			};
			load.Tex = texture2D;
			load.Started = true;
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
			Plugin.Log.LogWarning("Exuvia: расшифровка в фоне не заработала (" + ex.Message + ") — читаю картинки по-старому, в главном потоке.");
			return false;
		}
	}

	private static void Finish(DecodeJob job)
	{
		if (!(job.Tag is Loading loading))
		{
			return;
		}
		if (!Engine.loading.TryGetValue(loading.Path, out var value) || value != loading)
		{
			if (loading.Tex != null)
			{
				UnityEngine.Object.Destroy(loading.Tex);
			}
			return;
		}
		Engine.loading.Remove(loading.Path);
		Cached value2;
		Texture2D texture2D = (cache.TryGetValue(loading.Path, out value2) ? value2.Tex : null);
		if (job.Problem != null)
		{
			if (loading.Tex != null)
			{
				UnityEngine.Object.Destroy(loading.Tex);
			}
			batchFallbacks++;
			Plugin.Log.LogInfo("Exuvia: " + ShortName(loading.Path) + ": в фоне не вышло (" + job.Problem + "), читаю в главном потоке.");
			DecodeSync(loading.Path, loading.Len, loading.Ticks, loading.OrigName, loading.Template, texture2D, null);
			fresh = true;
			return;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			loading.Tex.Apply(loading.Mips, makeNoLongerReadable: true);
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("Exuvia: " + ShortName(loading.Path) + ": текстура не отправилась в видеокарту (" + ex.Message + ")");
			UnityEngine.Object.Destroy(loading.Tex);
			Cached cached = new Cached();
			cached.Len = loading.Len;
			cached.Ticks = loading.Ticks;
			if (texture2D != null)
			{
				cached.Tex = texture2D;
				cached.Bytes = SizeOf(texture2D);
			}
			else
			{
				cached.Failed = true;
			}
			cache[loading.Path] = cached;
			return;
		}
		double totalMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
		Dress(loading.Tex, loading.OrigName, loading.Template);
		Cached cached2 = new Cached();
		cached2.Len = loading.Len;
		cached2.Ticks = loading.Ticks;
		cached2.Tex = loading.Tex;
		cached2.Used = Spare.Next();
		cached2.Bytes = SizeOf(loading.Tex);
		cache[loading.Path] = cached2;
		if (texture2D != null && texture2D != loading.Tex)
		{
			graveyard.Add(texture2D);
		}
		fresh = true;
		for (int i = 0; i < loading.Waiters.Count; i++)
		{
			Waiter waiter = loading.Waiters[i];
			if (!(waiter.Mat == null))
			{
				string text = PackStore.Resolve(waiter.Collection, waiter.Orig);
				if (text != null && string.Equals(text, loading.Path, StringComparison.OrdinalIgnoreCase))
				{
					Put(waiter.Mat, waiter.Id, waiter.Orig, loading.Path, loading.Tex);
				}
			}
		}
		batchCount++;
		batchDecodeMs += job.Ms;
		batchUploadMs += totalMilliseconds;
		if (totalMilliseconds > batchWorstUploadMs)
		{
			batchWorstUploadMs = totalMilliseconds;
		}
		Plugin.Log.LogInfo("Exuvia: " + ShortName(loading.Path) + " " + loading.Tex.width + "x" + loading.Tex.height + ", в фоне " + job.Ms.ToString("0") + " мс, в видеокарту " + totalMilliseconds.ToString("0.0") + " мс" + (loading.Mips ? ", с мип-уровнями" : ""));
	}

	private static void BatchEnd()
	{
		if (batchClock != null && loading.Count <= 0)
		{
			if (batchCount > 0 || batchFallbacks > 0)
			{
				Plugin.Log.LogInfo("Exuvia: текстуры скинов загружены в фоне: " + batchCount + " шт. за " + batchClock.ElapsedMilliseconds + " мс (потоков до " + DecodeJobs.MaxThreads + "; расшифровка суммарно " + batchDecodeMs.ToString("0") + " мс — в фоне; отправка в видеокарту суммарно " + batchUploadMs.ToString("0") + " мс, самая долгая " + batchWorstUploadMs.ToString("0.0") + " мс; создание пустых текстур суммарно " + batchCreateMs.ToString("0") + " мс, самое долгое " + batchWorstCreateMs.ToString("0.0") + " мс — это заминки игры)" + ((batchFallbacks > 0) ? ("; по-старому прочитано: " + batchFallbacks) : ""));
			}
			batchClock = null;
		}
	}

	private static void WaitAll()
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (true)
		{
			Kick(double.MaxValue);
			if (DecodeJobs.PumpOne())
			{
				continue;
			}
			if (loading.Count == 0)
			{
				break;
			}
			if (DecodeJobs.Outstanding == 0)
			{
				if (!DecodeJobs.HasDone && toStart.Count <= 0)
				{
					Abandon("фоновые потоки не вернули");
					break;
				}
				continue;
			}
			if (stopwatch.ElapsedMilliseconds > 30000)
			{
				Plugin.Log.LogWarning("Exuvia: расшифровка в фоне идёт дольше " + 30 + " с — сцена откроется, не дожидаясь; текстуры наденутся по готовности.");
				break;
			}
			DecodeJobs.WaitDone(20);
		}
		BatchEnd();
	}

	private static void CancelQueued()
	{
		List<DecodeJob> list = DecodeJobs.DropQueued(jobOwner);
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].Tag is Loading loading)
			{
				if (Engine.loading.TryGetValue(loading.Path, out var value) && value == loading)
				{
					Engine.loading.Remove(loading.Path);
				}
				if (loading.Tex != null)
				{
					UnityEngine.Object.Destroy(loading.Tex);
				}
			}
		}
		while (toStart.Count > 0)
		{
			Loading loading2 = toStart.Dequeue();
			if (Engine.loading.TryGetValue(loading2.Path, out var value2) && value2 == loading2)
			{
				Engine.loading.Remove(loading2.Path);
			}
		}
	}

	private static void Abandon(string why)
	{
		Plugin.Log.LogWarning("Exuvia: " + why + " текстур: " + loading.Count + " — попробую загрузить их заново.");
		loading.Clear();
		toStart.Clear();
	}

	internal static void Shutdown()
	{
		DecodeJobs.Shutdown(1500);
	}

	private static void PurgeDead()
	{
		List<int> list = null;
		foreach (KeyValuePair<int, Rec> rec in recs)
		{
			if (!(rec.Value.Mat != null))
			{
				if (list == null)
				{
					list = new List<int>();
				}
				list.Add(rec.Key);
			}
		}
		if (list == null)
		{
			return;
		}
		foreach (int item in list)
		{
			recs.Remove(item);
		}
	}

	private static void Trim()
	{
		if (cache.Count == 0)
		{
			return;
		}
		RefreshIdle();
		Spare.Trim();
		if (MaxCacheMb <= 0)
		{
			return;
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (Rec value in recs.Values)
		{
			if (value.Path != null)
			{
				hashSet.Add(value.Path);
			}
		}
		long num = (long)MaxCacheMb * 1024L * 1024;
		long num2 = 0L;
		List<KeyValuePair<string, Cached>> list = new List<KeyValuePair<string, Cached>>();
		foreach (KeyValuePair<string, Cached> item in cache)
		{
			if (!(item.Value.Tex == null) && !item.Value.Idle)
			{
				num2 += item.Value.Bytes;
				if (!hashSet.Contains(item.Key))
				{
					list.Add(item);
				}
			}
		}
		if (num2 <= num)
		{
			return;
		}
		list.Sort((KeyValuePair<string, Cached> a, KeyValuePair<string, Cached> b) => a.Value.Used.CompareTo(b.Value.Used));
		int num3 = 0;
		foreach (KeyValuePair<string, Cached> item2 in list)
		{
			if (num2 <= num)
			{
				break;
			}
			num2 -= item2.Value.Bytes;
			Evict(item2.Key);
			num3++;
		}
		if (num3 > 0)
		{
			Plugin.Log.LogInfo("Exuvia: текстуры включённых скинов превысили " + MaxCacheMb + " МБ, убрано давно не нужных: " + num3);
		}
	}

	internal static void RefreshIdle()
	{
		if (cache.Count == 0)
		{
			return;
		}
		HashSet<string> hashSet = PackStore.EnabledPaths();
		HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (Rec value in recs.Values)
		{
			if (value.Path != null)
			{
				hashSet2.Add(value.Path);
			}
		}
		List<string> list = null;
		foreach (KeyValuePair<string, Cached> item in cache)
		{
			bool flag = !hashSet.Contains(item.Key) && !hashSet2.Contains(item.Key);
			item.Value.Idle = flag && item.Value.Tex != null;
			if (flag && item.Value.Tex == null)
			{
				if (list == null)
				{
					list = new List<string>();
				}
				list.Add(item.Key);
			}
		}
		if (list == null)
		{
			return;
		}
		foreach (string item2 in list)
		{
			Evict(item2);
		}
	}

	internal static bool EvictOldestSpare()
	{
		string text = null;
		long num = long.MaxValue;
		foreach (KeyValuePair<string, Cached> item in cache)
		{
			if (item.Value.Idle && item.Value.Tex != null && item.Value.Used < num)
			{
				num = item.Value.Used;
				text = item.Key;
			}
		}
		if (text == null)
		{
			return false;
		}
		Evict(text);
		return true;
	}

	private static void Evict(string path)
	{
		if (cache.TryGetValue(path, out var value))
		{
			if (value.Tex != null)
			{
				UnityEngine.Object.Destroy(value.Tex);
			}
			cache.Remove(path);
		}
	}

	private static void FlushGraveyard()
	{
		foreach (Texture2D item in graveyard)
		{
			if (item != null)
			{
				UnityEngine.Object.Destroy(item);
			}
		}
		graveyard.Clear();
	}

	internal static void Request()
	{
		needApply = true;
		nextList = 0f;
	}

	internal static void Tick(double budgetMs)
	{
		if (loading.Count > 0)
		{
			Kick(4.0);
			Drain();
		}
		bool wants = needApply || seenVersion != PackStore.Version || (loading.Count == 0 && (fresh || Pending));
		if (wants)
		{
			if (Plugin.Mobile && Pending && !MobileUtil.Due())
			{
				// [iOS r7] while pictures are still pending, the retry waits for the
				// pace gate; otherwise the material scan would re-run every frame
				return;
			}
			Apply(budgetMs);
			nextSweep = Time.unscaledTime + SweepEvery;
			return;
		}
		if (Plugin.Mobile)
		{
			Sweep();
		}
	}

	/// Safety sweep: re-apply the skin to collections that appeared or were reset
	/// while playing, using only pictures that are already in memory.
	private static void Sweep()
	{
		if (PackStore.EnabledCount == 0 && recs.Count == 0)
		{
			return;
		}
		float unscaledTime = Time.unscaledTime;
		if (unscaledTime < nextSweep)
		{
			return;
		}
		nextSweep = unscaledTime + SweepEvery;
		ApplySweep();
	}

	private static void ApplySweep()
	{
		fastSkipped = 0;
		Ctx ctx = new Ctx();
		ctx.Sw = Stopwatch.StartNew();
		ctx.Budget = 2.0;
		fast = true;
		try
		{
			Pass(ctx);
			PurgeDead();
			FlushGraveyard();
		}
		catch (Exception ex)
		{
			Plugin.Log.LogError("Exuvia: ошибка при проверке скинов: " + ex);
		}
		finally
		{
			fast = false;
		}
		if (ctx.Pending)
		{
			Pending = true;
		}
		float unscaledTime = Time.unscaledTime;
		if (ctx.Applied > 0 && unscaledTime - lastFastLog >= 5f)
		{
			// the sweep can fire many times a second while the game resets textures;
			// one line every few seconds is enough to follow it in a log
			lastFastLog = unscaledTime;
			Plugin.Log.LogInfo("Exuvia: скин возвращён на место: текстур " + ctx.Applied + ", " + ctx.Sw.ElapsedMilliseconds + " мс" + ((fastSkipped > 0) ? (", картинок не в памяти: " + fastSkipped) : ""));
		}
	}

	private static tk2dSpriteCollectionData[] Collections()
	{
		float unscaledTime = Time.unscaledTime;
		if (collections == null || unscaledTime >= nextList)
		{
			nextList = unscaledTime + ListEvery;
			collections = Resources.FindObjectsOfTypeAll<tk2dSpriteCollectionData>();
		}
		return collections;
	}

	private static void Kick(double budgetMs)
	{
		if (toStart.Count == 0)
		{
			return;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (toStart.Count > 0)
		{
			Loading loading = toStart.Dequeue();
			if (Engine.loading.TryGetValue(loading.Path, out var value) && value == loading)
			{
				double totalMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
				if (!Begin(loading))
				{
					Engine.loading.Clear();
					toStart.Clear();
					needApply = true;
					break;
				}
				double num = stopwatch.Elapsed.TotalMilliseconds - totalMilliseconds;
				batchCreateMs += num;
				if (num > batchWorstCreateMs)
				{
					batchWorstCreateMs = num;
				}
				if (stopwatch.Elapsed.TotalMilliseconds >= budgetMs)
				{
					break;
				}
			}
		}
	}

	private static void Drain()
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (DecodeJobs.PumpOne() && !(stopwatch.Elapsed.TotalMilliseconds >= 6.0))
		{
		}
		if (loading.Count > 0 && toStart.Count == 0 && DecodeJobs.Outstanding == 0 && !DecodeJobs.HasDone)
		{
			Abandon("фоновые потоки не вернули");
		}
		BatchEnd();
	}

	internal static void Apply(double budgetMs)
	{
		needApply = false;
		fresh = false;
		bool num = seenVersion != PackStore.Version;
		seenVersion = PackStore.Version;
		pass++;
		if (num)
		{
			CancelQueued();
		}
		if (PackStore.EnabledCount == 0 && recs.Count == 0 && cache.Count == 0 && loading.Count == 0)
		{
			Pending = false;
			return;
		}
		Ctx ctx = new Ctx();
		ctx.Sw = Stopwatch.StartNew();
		ctx.Budget = budgetMs;
		try
		{
			Pass(ctx);
			if (budgetMs >= 1000000.0 && loading.Count > 0 && !Plugin.Mobile)
			{
				WaitAll();
				ctx.Pending = false;
				Pass(ctx);
			}
			PurgeDead();
			if (!ctx.Pending)
			{
				Trim();
			}
			FlushGraveyard();
		}
		catch (Exception ex)
		{
			Plugin.Log.LogError("Exuvia: ошибка при применении скинов: " + ex);
		}
		Pending = ctx.Pending;
		WantTotal = ctx.Want;
		WantHave = ctx.Have;
		if (ctx.Applied > 0 || ctx.Restored > 0 || ctx.Decoded > 0)
		{
			Plugin.Log.LogInfo("Exuvia: применено " + ctx.Applied + ", возвращено " + ctx.Restored + ", расшифровано PNG " + ctx.Decoded + ", ждут " + (ctx.Pending ? "да" : "нет") + ", " + ctx.Sw.ElapsedMilliseconds + " мс");
		}
	}

	private static void Pass(Ctx ctx)
	{
		if (fast)
		{
			// [iOS r8] sweep: walk the cached collection list from where the last sweep
			// stopped, so a big scene is covered over a few sweeps without ever costing
			// more than the small budget
			tk2dSpriteCollectionData[] cachedList = Collections();
			if (cachedList == null || cachedList.Length == 0)
			{
				return;
			}
			int count = cachedList.Length;
			int visited = 0;
			while (visited < count)
			{
				if (visited > 0 && ctx.Sw.Elapsed.TotalMilliseconds > ctx.Budget)
				{
					ctx.OutOfBudget = true;
					break;
				}
				ProcessCollection(cachedList[(sweepAt + visited) % count], ctx);
				visited++;
			}
			sweepAt = (sweepAt + visited) % count;
			return;
		}
		tk2dSpriteCollectionData[] array = Resources.FindObjectsOfTypeAll<tk2dSpriteCollectionData>();
		collections = array;
		nextList = Time.unscaledTime + ListEvery;
		foreach (tk2dSpriteCollectionData val in array)
		{
			if (Plugin.Mobile && ctx.OutOfBudget)
			{
				return;
			}
			ProcessCollection(val, ctx);
		}
	}

	private static void ProcessCollection(tk2dSpriteCollectionData val, Ctx ctx)
	{
		if ((UnityEngine.Object)(object)val == null)
		{
			return;
		}
		string name = ((UnityEngine.Object)(object)val).name;
		Material[] materials = val.materials;
		Process(materials, name, ctx);
		Material[] materialInsts = val.materialInsts;
		if (materialInsts != null && materialInsts != materials)
		{
			Process(materialInsts, name, ctx);
		}
	}

	private static void Process(Material[] mats, string collection, Ctx ctx)
	{
		if (mats == null)
		{
			return;
		}
		foreach (Material material in mats)
		{
			if (Plugin.Mobile && (ctx.OutOfBudget || (fast && ctx.Sw.Elapsed.TotalMilliseconds > ctx.Budget)))
			{
				ctx.OutOfBudget = true;
				return;
			}
			if (material == null)
			{
				continue;
			}
			int instanceID = material.GetInstanceID();
			Rec value;
			bool flag = recs.TryGetValue(instanceID, out value);
			string text = (flag ? value.OrigName : MainTexName(material));
			if (string.IsNullOrEmpty(text))
			{
				continue;
			}
			string text2 = PackStore.Resolve(collection, text);
			if (text2 != null)
			{
				Texture template = (flag ? value.Original : material.mainTexture);
				bool later;
				Texture2D texture = GetTexture(text2, text, template, ctx, out later);
				if (later)
				{
					ctx.Pending = true;
					if (loading.TryGetValue(text2, out var value2))
					{
						AddWaiter(value2, material, instanceID, collection, text);
					}
				}
				else if (!(texture == null))
				{
					ctx.Have++;
				}
				ctx.Want++;
				if (!(texture == null) && Put(material, instanceID, text, text2, texture))
				{
					ctx.Applied++;
				}
			}
			else if (flag)
			{
				if (value.Original != null)
				{
					material.mainTexture = value.Original;
				}
				recs.Remove(instanceID);
				ctx.Restored++;
			}
		}
	}

	private static bool Put(Material material, int id, string orig, string path, Texture2D tex)
	{
		if (!recs.TryGetValue(id, out var value))
		{
			value = new Rec();
			value.Mat = material;
			value.Original = material.mainTexture;
			value.OrigName = orig;
			recs[id] = value;
		}
		value.Path = path;
		if (material.mainTexture == tex)
		{
			return false;
		}
		material.mainTexture = tex;
		return true;
	}

	private static void AddWaiter(Loading load, Material material, int id, string collection, string orig)
	{
		for (int i = 0; i < load.Waiters.Count; i++)
		{
			if (load.Waiters[i].Id == id)
			{
				return;
			}
		}
		Waiter waiter = new Waiter();
		waiter.Mat = material;
		waiter.Id = id;
		waiter.Collection = collection;
		waiter.Orig = orig;
		load.Waiters.Add(waiter);
	}

	internal static Texture NativeOf(Material material)
	{
		if (material == null)
		{
			return null;
		}
		if (recs.TryGetValue(material.GetInstanceID(), out var value) && value.Original != null)
		{
			return value.Original;
		}
		if (!material.HasProperty("_MainTex"))
		{
			return null;
		}
		return material.mainTexture;
	}

	private static string MainTexName(Material material)
	{
		if (!material.HasProperty("_MainTex"))
		{
			return null;
		}
		Texture mainTexture = material.mainTexture;
		if (!(mainTexture != null))
		{
			return null;
		}
		return mainTexture.name;
	}

	private static Texture2D GetTexture(string path, string origName, Texture template, Ctx ctx, out bool later)
	{
		later = false;
		if (fast)
		{
			// [iOS r8] the sweep only uses pictures that are already in memory: no disk
			// access, no decoding, no allocations. Anything else is picked up by the
			// next paced apply pass (which the caller requests via ctx.Pending).
			if (cache.TryGetValue(path, out var cached))
			{
				if (cached.Tex != null)
				{
					cached.Used = Spare.Next();
					return cached.Tex;
				}
				if (cached.Failed)
				{
					// [iOS r10] a path that already failed to decode has nothing to wait
					// for: without this the sweep would keep the pass pending forever
					return null;
				}
			}
			fastSkipped++;
			later = true;
			return null;
		}
		long length;
		long ticks;
		try
		{
			FileInfo fileInfo = new FileInfo(path);
			if (!fileInfo.Exists)
			{
				return null;
			}
			length = fileInfo.Length;
			ticks = fileInfo.LastWriteTimeUtc.Ticks;
		}
		catch (Exception)
		{
			return null;
		}
		Texture2D texture2D = null;
		if (cache.TryGetValue(path, out var value))
		{
			if (value.Len == length && value.Ticks == ticks)
			{
				if (value.Failed)
				{
					return null;
				}
				if (value.Tex != null)
				{
					value.Used = Spare.Next();
					return value.Tex;
				}
			}
			else
			{
				texture2D = value.Tex;
			}
		}
		if (loading.ContainsKey(path) || (Background && !backgroundBroken && StartLoad(path, length, ticks, origName, template)))
		{
			later = true;
			return texture2D;
		}
		if (ctx.OutOfBudget)
		{
			later = true;
			return texture2D;
		}
		// [iOS r7] one heavy picture at a time on mobile, with a quiet gap after each
		if (!MobileUtil.Due())
		{
			later = true;
			return texture2D;
		}
		return DecodeSync(path, length, ticks, origName, template, texture2D, ctx);
	}

	private static Texture2D DecodeSync(string path, long len, long ticks, string origName, Texture template, Texture2D stale, Ctx ctx)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		Texture2D texture2D = null;
		string text = null;
		try
		{
			byte[] data = File.ReadAllBytes(path);
			texture2D = new Texture2D(2, 2);
			if (!texture2D.LoadImage(data, markNonReadable: true))
			{
				text = "Unity не смог прочитать PNG";
				UnityEngine.Object.Destroy(texture2D);
				texture2D = null;
			}
		}
		catch (Exception ex)
		{
			text = ex.Message;
			if (texture2D != null)
			{
				UnityEngine.Object.Destroy(texture2D);
			}
			texture2D = null;
		}
		Cached cached = new Cached();
		cached.Len = len;
		cached.Ticks = ticks;
		if (texture2D == null)
		{
			Plugin.Log.LogWarning("Exuvia: " + path + ": " + text);
			if (stale != null)
			{
				cached.Tex = stale;
				cached.Bytes = SizeOf(stale);
				cache[path] = cached;
				return stale;
			}
			cached.Failed = true;
			cache[path] = cached;
			return null;
		}
		if (stale != null)
		{
			graveyard.Add(stale);
		}
		if (Plugin.Mobile)
		{
			texture2D = MobileUtil.Cap(texture2D);
			MobileUtil.Paid();
		}
		Dress(texture2D, origName, template);
		cached.Tex = texture2D;
		cached.Used = Spare.Next();
		cached.Bytes = SizeOf(texture2D);
		cache[path] = cached;
		Plugin.Log.LogInfo("Exuvia: " + ShortName(path) + " " + texture2D.width + "x" + texture2D.height + ", " + stopwatch.ElapsedMilliseconds + " мс (в главном потоке)");
		if (ctx != null)
		{
			ctx.Decoded++;
			if (ctx.Sw.Elapsed.TotalMilliseconds > ctx.Budget)
			{
				ctx.OutOfBudget = true;
			}
		}
		return texture2D;
	}

	private static void Dress(Texture2D texture, string origName, Texture template)
	{
		texture.name = origName;
		texture.hideFlags = HideFlags.HideAndDontSave;
		if (template != null)
		{
			texture.filterMode = template.filterMode;
			texture.wrapMode = template.wrapMode;
			texture.anisoLevel = template.anisoLevel;
		}
	}

	private static long SizeOf(Texture2D texture)
	{
		long num = (long)texture.width * (long)texture.height * 4;
		if (texture.mipmapCount <= 1)
		{
			return num;
		}
		return num * 4 / 3;
	}

	private static string ShortName(string path)
	{
		return Path.GetFileName(Path.GetDirectoryName(path)) + "\\" + Path.GetFileName(path);
	}
}
