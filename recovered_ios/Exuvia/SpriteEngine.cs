using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;
using static tk2dSpriteDefinition;

namespace Exuvia;

internal static class SpriteEngine
{
	private sealed class Slot
	{
		internal int Page;

		internal int X;

		internal int Y;

		internal int W;

		internal int H;

		internal SpriteFile File;

		internal bool Done;
	}

	private sealed class PageJob
	{
		internal Build B;

		internal int Page;

		internal int W;

		internal int H;

		internal IntPtr Ptr;

		internal long Len;

		internal readonly List<Slot> Slots = new List<Slot>();
	}

	private sealed class Build
	{
		internal string Collection;

		internal string Signature;

		internal readonly List<Texture2D> Pages = new List<Texture2D>();

		internal readonly Dictionary<string, Slot> Slots = new Dictionary<string, Slot>();

		internal readonly Dictionary<string, Slot> ByName = new Dictionary<string, Slot>();

		internal readonly List<Slot> Queue = new List<Slot>();

		internal readonly Dictionary<long, Material> Mats = new Dictionary<long, Material>();

		internal int Next;

		internal bool Started;

		internal bool Ready;

		internal bool Disposed;

		internal int Refs;

		internal int Failed;

		internal long Pixels;

		internal string Key;

		internal bool Sync;

		internal int JobsOut;

		internal volatile bool Cancel;

		internal int DoneCount;

		internal long Used;

		internal Stopwatch Clock;
	}

	private sealed class DefRec
	{
		internal tk2dSpriteDefinition Def;

		internal Vector2[] Uvs;

		internal Vector3[] Positions;

		internal Material MatInst;

		internal Material Ours;

		internal FlipMode Flipped;
	}

	private sealed class Applied
	{
		internal tk2dSpriteCollectionData Coll;

		internal Build Build;

		internal readonly List<DefRec> Recs = new List<DefRec>();
	}

	private const int MaxPage = 4096;

	private const int Pad = 2;

	private const float ScanEvery = 1f;

	private const float CondEvery = 0.5f;

	private const float RefreshEvery = 0.3f;

	private static readonly Dictionary<int, Applied> applied = new Dictionary<int, Applied>();

	private static readonly Dictionary<string, Build> builds = new Dictionary<string, Build>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<Build> retired = new List<Build>();

	private static readonly Dictionary<string, Build> spare = new Dictionary<string, Build>(StringComparer.OrdinalIgnoreCase);

	private static int jobsOut;

	private static bool backgroundBroken;

	private static Dictionary<string, Wanted> wanted = new Dictionary<string, Wanted>(StringComparer.OrdinalIgnoreCase);

	private static string wantedState = "";

	private static readonly HashSet<int> touched = new HashSet<int>();

	private static bool needScan = true;

	private static float nextScan;

	private static float nextCond;

	private static float nextRefresh;

	private static Texture2D scratch;

	private static readonly List<string> lastUnknown = new List<string>();

	internal static string Crest = "";

	internal static string Scene = "";

	internal static bool Busy;

	internal static int DoneSprites;

	internal static int TotalSprites;

	internal static long SpareBytes
	{
		get
		{
			long num = 0L;
			foreach (Build value in spare.Values)
			{
				num += value.Pixels;
			}
			return num * 4;
		}
	}

	internal static long OldestSpare
	{
		get
		{
			long num = long.MaxValue;
			foreach (Build value in spare.Values)
			{
				if (value.Used < num)
				{
					num = value.Used;
				}
			}
			return num;
		}
	}

	internal static int AppliedSprites
	{
		get
		{
			int num = 0;
			foreach (Applied value in applied.Values)
			{
				num += value.Recs.Count;
			}
			return num;
		}
	}

	internal static double Megabytes
	{
		get
		{
			long num = 0L;
			foreach (Build value in builds.Values)
			{
				if (value.Started)
				{
					num += value.Pixels;
				}
			}
			foreach (Build item in retired)
			{
				num += item.Pixels;
			}
			foreach (Build value2 in spare.Values)
			{
				num += value2.Pixels;
			}
			return (double)num * 4.0 / 1048576.0;
		}
	}

	internal static void OriginalOf(tk2dSpriteDefinition def, out Vector2[] uvs, out FlipMode flipped, out Material material)
	{
		uvs = def.uvs;
		flipped = (FlipMode)(int)def.flipped;
		material = ((def.material != null) ? def.material : def.materialInst);
		foreach (Applied value in applied.Values)
		{
			foreach (DefRec rec in value.Recs)
			{
				if (rec.Def == def)
				{
					uvs = rec.Uvs;
					flipped = (FlipMode)(int)rec.Flipped;
					Material material2 = ((rec.MatInst != null) ? rec.MatInst : def.material);
					if (material2 != null)
					{
						material = material2;
					}
					return;
				}
			}
		}
	}

	private static void ApplyTo(tk2dSpriteCollectionData collection, int id, Build build)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		Applied applied = new Applied();
		applied.Coll = collection;
		applied.Build = build;
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		Dictionary<int, string> dictionary = new Dictionary<int, string>();
		P2[] array = new P2[4];
		P2[] array2 = new P2[4];
		P2[] array3 = new P2[4];
		P2[] array4 = new P2[4];
		tk2dSpriteDefinition[] spriteDefinitions = collection.spriteDefinitions;
		foreach (tk2dSpriteDefinition val in spriteDefinitions)
		{
			if (val == null || string.IsNullOrEmpty(val.name))
			{
				continue;
			}
			Material material = ((val.materialInst != null) ? val.materialInst : val.material);
			if (material == null)
			{
				continue;
			}
			Material material2 = ((val.material != null) ? val.material : material);
			int instanceID = material2.GetInstanceID();
			if (!dictionary.TryGetValue(instanceID, out var value))
			{
				value = (dictionary[instanceID] = FirstWord(material2.name).ToLowerInvariant());
			}
			string text2 = val.name.ToLowerInvariant();
			if ((!build.Slots.TryGetValue(value + "|" + text2, out var value2) && !build.ByName.TryGetValue(text2, out value2)) || !value2.Done)
			{
				continue;
			}
			if (val.positions == null || val.positions.Length != 4 || val.uvs == null || val.uvs.Length != 4)
			{
				num++;
				continue;
			}
			bool flag = (int)val.flipped > 0;
			int flip = (((int)val.flipped == 1) ? 1 : (((int)val.flipped == 2) ? 2 : 0));
			for (int j = 0; j < 4; j++)
			{
				array[j] = new P2(val.positions[j].x, val.positions[j].y);
				array4[j] = new P2(val.uvs[j].x, val.uvs[j].y);
			}
			int num4 = 0;
			int num5 = 0;
			Texture texture = Engine.NativeOf(material);
			if (texture != null)
			{
				SpriteGeometry.AtlasRect(array4, texture.width, texture.height, out var w, out var h);
				num4 = (flag ? h : w);
				num5 = (flag ? w : h);
			}
			string how;
			bool flag2 = num4 > 0 && num5 > 0 && SpriteGeometry.Place(array, num4, num5, value2.W, value2.H, value2.File.Anchor, value2.File.PivotX, value2.File.PivotY, flag, array2, out how);
			if (flag)
			{
				num3++;
			}
			Texture2D texture2D = build.Pages[value2.Page];
			float u = (float)value2.X / (float)texture2D.width;
			float u2 = (float)(value2.X + value2.W) / (float)texture2D.width;
			float v = (float)value2.Y / (float)texture2D.height;
			float v2 = (float)(value2.Y + value2.H) / (float)texture2D.height;
			SpriteGeometry.Uvs(array4, flip, u, v, u2, v2, array3);
			DefRec defRec = new DefRec();
			defRec.Def = val;
			defRec.Uvs = val.uvs;
			defRec.Positions = val.positions;
			defRec.MatInst = val.materialInst;
			defRec.Flipped = val.flipped;
			defRec.Ours = MaterialFor(build, material, value2.Page, texture);
			applied.Recs.Add(defRec);
			Vector2[] array5 = new Vector2[4];
			for (int k = 0; k < 4; k++)
			{
				array5[k] = new Vector2(array3[k].X, array3[k].Y);
			}
			val.uvs = array5;
			if (flag2)
			{
				Vector3[] array6 = new Vector3[4];
				for (int l = 0; l < 4; l++)
				{
					array6[l] = new Vector3(array2[l].X, array2[l].Y, val.positions[l].z);
				}
				val.positions = array6;
				num2++;
			}
			val.flipped = (FlipMode)0;
			val.materialInst = defRec.Ours;
		}
		if (applied.Recs.Count != 0)
		{
			build.Refs++;
			SpriteEngine.applied[id] = applied;
			touched.Add(id);
			Plugin.Log.LogInfo("Exuvia: " + ((UnityEngine.Object)(object)collection).name + ": подменено спрайтов " + applied.Recs.Count + " из " + spriteDefinitions.Length + ((num2 > 0) ? (", увеличенных " + num2) : "") + ((num3 > 0) ? (", повёрнутых в атласе " + num3) : "") + ((num > 0) ? (", пропущено со сложной формой " + num) : "") + ", " + stopwatch.Elapsed.TotalMilliseconds.ToString("0.0") + " мс");
		}
	}

	private static Material MaterialFor(Build build, Material original, int page, Texture template)
	{
		long key = ((long)original.GetInstanceID() << 8) ^ (uint)page;
		if (build.Mats.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		value = new Material(original);
		value.name = original.name;
		value.hideFlags = HideFlags.HideAndDontSave;
		Texture2D texture2D = build.Pages[page];
		if (template != null)
		{
			texture2D.filterMode = template.filterMode;
			texture2D.anisoLevel = template.anisoLevel;
		}
		value.mainTexture = texture2D;
		build.Mats[key] = value;
		return value;
	}

	private static bool Intact(Applied record)
	{
		if (record.Recs.Count == 0)
		{
			return true;
		}
		DefRec defRec = record.Recs[0];
		DefRec defRec2 = record.Recs[record.Recs.Count - 1];
		if (defRec.Def.materialInst == defRec.Ours)
		{
			return defRec2.Def.materialInst == defRec2.Ours;
		}
		return false;
	}

	private static void Restore(Applied record, int id)
	{
		foreach (DefRec rec in record.Recs)
		{
			rec.Def.uvs = rec.Uvs;
			rec.Def.positions = rec.Positions;
			rec.Def.flipped = rec.Flipped;
			if (rec.Def.materialInst == rec.Ours || rec.Def.materialInst == null)
			{
				rec.Def.materialInst = rec.MatInst;
			}
		}
		applied.Remove(id);
		touched.Add(id);
		Release(record.Build);
	}

	private static void Release(Build build)
	{
		build.Refs--;
	}

	private static void Retire(Build build)
	{
		if (!retired.Contains(build))
		{
			if (!build.Ready && build.JobsOut > 0)
			{
				build.Cancel = true;
				int count = DecodeJobs.DropQueued(build).Count;
				build.JobsOut -= count;
				jobsOut -= count;
			}
			retired.Add(build);
		}
	}

	private static void RefreshSprites()
	{
		int num = 0;
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			tk2dBaseSprite[] array = UnityEngine.Object.FindObjectsByType<tk2dBaseSprite>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (tk2dBaseSprite val in array)
			{
				if ((UnityEngine.Object)(object)val == null)
				{
					continue;
				}
				tk2dSpriteCollectionData collection = val.Collection;
				if ((UnityEngine.Object)(object)collection == null || !touched.Contains(((UnityEngine.Object)(object)collection).GetInstanceID()))
				{
					continue;
				}
				MeshFilter component = ((Component)(object)val).GetComponent<MeshFilter>();
				if (!(component == null) && !(component.sharedMesh == null))
				{
					try
					{
						val.ForceBuild();
						num++;
					}
					catch (Exception ex)
					{
						Plugin.Log.LogWarning("Exuvia: не перерисовался спрайт " + ((UnityEngine.Object)(object)val).name + ": " + ex.Message);
					}
				}
			}
		}
		finally
		{
			touched.Clear();
		}
		if (num > 0)
		{
			Plugin.Log.LogInfo("Exuvia: перерисовано спрайтов на сцене: " + num + " за " + stopwatch.Elapsed.TotalMilliseconds.ToString("0.0") + " мс");
		}
	}

	private static void Cleanup()
	{
		bool flag = false;
		for (int num = retired.Count - 1; num >= 0; num--)
		{
			Build build = retired[num];
			if (build.Refs <= 0 && build.JobsOut <= 0)
			{
				retired.RemoveAt(num);
				if (build.Ready && !build.Cancel && !build.Disposed && build.Key != null && Spare.BudgetMb > 0)
				{
					if (spare.TryGetValue(build.Key, out var value) && value != build)
					{
						Dispose(value);
					}
					build.Used = Spare.Next();
					spare[build.Key] = build;
					flag = true;
				}
				else
				{
					Dispose(build);
				}
			}
		}
		if (flag)
		{
			Spare.Trim();
		}
	}

	internal static bool EvictOldestSpare()
	{
		Build build = null;
		foreach (Build value in spare.Values)
		{
			if (build == null || value.Used < build.Used)
			{
				build = value;
			}
		}
		if (build == null)
		{
			return false;
		}
		spare.Remove(build.Key);
		Dispose(build);
		return true;
	}

	private static void Dispose(Build build)
	{
		if (build.Disposed)
		{
			return;
		}
		build.Disposed = true;
		foreach (Material value in build.Mats.Values)
		{
			if (value != null)
			{
				UnityEngine.Object.Destroy(value);
			}
		}
		foreach (Texture2D page in build.Pages)
		{
			if (page != null)
			{
				UnityEngine.Object.Destroy(page);
			}
		}
		build.Mats.Clear();
		build.Pages.Clear();
	}

	private static string FirstWord(string s)
	{
		if (s == null)
		{
			return "";
		}
		int num = s.IndexOf(' ');
		if (num <= 0)
		{
			return s;
		}
		return s.Substring(0, num);
	}

	internal static void Request()
	{
		needScan = true;
		nextCond = 0f;
	}

	internal static void Tick(double budgetMs)
	{
		if (StitchStore.EnabledCount == 0 && applied.Count == 0 && builds.Count == 0 && retired.Count == 0)
		{
			Busy = false;
			return;
		}
		try
		{
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime >= nextCond)
			{
				nextCond = unscaledTime + 0.5f;
				if (RefreshWanted())
				{
					needScan = true;
				}
			}
			if (needScan || unscaledTime >= nextScan)
			{
				needScan = false;
				nextScan = unscaledTime + 1f;
				Scan();
			}
			Work(budgetMs);
			if (touched.Count > 0 && (!Busy || budgetMs >= 1000000.0 || unscaledTime >= nextRefresh))
			{
				RefreshSprites();
				nextRefresh = unscaledTime + 0.3f;
			}
			if (touched.Count == 0)
			{
				Cleanup();
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogError("Exuvia: ошибка при подмене спрайтов: " + ex);
		}
	}

	internal static CondCtx MakeCtx()
	{
		CondCtx condCtx = new CondCtx();
		ReadGameState();
		condCtx.Crest = Crest;
		condCtx.Scene = Scene;
		condCtx.PackActive = delegate(string name)
		{
			foreach (StitchPack pack in StitchStore.Packs)
			{
				if (pack.Enabled && string.Equals(pack.Name, name, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		};
		return condCtx;
	}

	private static bool RefreshWanted()
	{
		CondCtx condCtx = MakeCtx();
		string text = StitchStore.State(condCtx);
		if (text == wantedState)
		{
			return false;
		}
		Dictionary<string, Wanted> dictionary = StitchStore.BuildWanted(condCtx);
		foreach (string item in condCtx.Unknown)
		{
			if (!lastUnknown.Contains(item))
			{
				lastUnknown.Add(item);
				Plugin.Log.LogWarning("Exuvia: не умею проверять " + item + " — считаю, что оно не выполняется.");
			}
		}
		wantedState = text;
		wanted = dictionary;
		return true;
	}

	private static void ReadGameState()
	{
		string text = "";
		string text2 = "";
		try
		{
			GameManager silentInstance = GameManager.SilentInstance;
			if ((UnityEngine.Object)(object)silentInstance != null)
			{
				text = silentInstance.sceneName;
				if (silentInstance.playerData != null)
				{
					text2 = silentInstance.playerData.CurrentCrestID;
				}
			}
		}
		catch (Exception)
		{
		}
		if (string.IsNullOrEmpty(text))
		{
			try
			{
				text = SceneManager.GetActiveScene().name;
			}
			catch (Exception)
			{
				text = "";
			}
		}
		Scene = text ?? "";
		Crest = text2 ?? "";
	}

	private static void Scan()
	{
		List<int> list = null;
		foreach (KeyValuePair<int, Applied> item in applied)
		{
			if (!((UnityEngine.Object)(object)item.Value.Coll != null))
			{
				if (list == null)
				{
					list = new List<int>();
				}
				list.Add(item.Key);
			}
		}
		if (list != null)
		{
			foreach (int item2 in list)
			{
				Release(applied[item2].Build);
				applied.Remove(item2);
			}
		}
		tk2dSpriteCollectionData[] array = Resources.FindObjectsOfTypeAll<tk2dSpriteCollectionData>();
		foreach (tk2dSpriteCollectionData val in array)
		{
			if ((UnityEngine.Object)(object)val == null)
			{
				continue;
			}
			int instanceID = ((UnityEngine.Object)(object)val).GetInstanceID();
			applied.TryGetValue(instanceID, out var value);
			if ((wanted.Count == 0 && value == null) || val.materialInsts == null || val.spriteDefinitions == null)
			{
				continue;
			}
			wanted.TryGetValue(((UnityEngine.Object)(object)val).name, out var value2);
			if (value2 == null)
			{
				if (value != null)
				{
					Restore(value, instanceID);
				}
				continue;
			}
			Build build = GetBuild(value2);
			if (!build.Started)
			{
				Start(build, value2);
			}
			if (!build.Ready)
			{
				continue;
			}
			if (value != null && value.Build == build)
			{
				if (!Intact(value))
				{
					Restore(value, instanceID);
					ApplyTo(val, instanceID, build);
				}
			}
			else
			{
				if (value != null)
				{
					Restore(value, instanceID);
				}
				ApplyTo(val, instanceID, build);
			}
		}
		List<string> list2 = null;
		foreach (KeyValuePair<string, Build> build3 in builds)
		{
			if (!wanted.ContainsKey(build3.Key))
			{
				if (list2 == null)
				{
					list2 = new List<string>();
				}
				list2.Add(build3.Key);
			}
		}
		if (list2 == null)
		{
			return;
		}
		foreach (string item3 in list2)
		{
			Build build2 = builds[item3];
			builds.Remove(item3);
			Retire(build2);
		}
	}

	private static Build GetBuild(Wanted want)
	{
		if (builds.TryGetValue(want.Collection, out var value))
		{
			if (value.Signature == want.Signature)
			{
				return value;
			}
			builds.Remove(want.Collection);
			Retire(value);
		}
		string text = want.Collection + "\n" + want.Signature;
		for (int i = 0; i < retired.Count; i++)
		{
			Build build = retired[i];
			if (!(build.Key != text) && !build.Cancel && !build.Disposed && build.Ready)
			{
				retired.RemoveAt(i);
				builds[want.Collection] = build;
				return build;
			}
		}
		if (spare.TryGetValue(text, out value))
		{
			spare.Remove(text);
			builds[want.Collection] = value;
			Plugin.Log.LogInfo("Exuvia: " + value.Collection + ": листы взяты из запаса (без расшифровки)");
			return value;
		}
		value = new Build();
		value.Collection = want.Collection;
		value.Signature = want.Signature;
		value.Key = text;
		builds[want.Collection] = value;
		return value;
	}

	private static void Start(Build build, Wanted want)
	{
		build.Started = true;
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, SpriteFile> file in want.Files)
		{
			if (file.Value.Readable)
			{
				list.Add(file.Key);
			}
			else
			{
				Plugin.Log.LogWarning("Exuvia: картинка не читается, пропускаю: " + file.Value.Path);
			}
		}
		list.Sort(StringComparer.Ordinal);
		int count = list.Count;
		int[] array = new int[count];
		int[] array2 = new int[count];
		for (int i = 0; i < count; i++)
		{
			SpriteFile spriteFile = want.Files[list[i]];
			array[i] = spriteFile.Width;
			array2[i] = spriteFile.Height;
		}
		Packer.Result result = Packer.Pack(array, array2, 4096, 2);
		foreach (int item in result.TooBig)
		{
			Plugin.Log.LogWarning("Exuvia: слишком большая картинка, пропускаю: " + want.Files[list[item]].Path);
		}
		Dictionary<string, int> dictionary = new Dictionary<string, int>();
		foreach (Packer.Item item2 in result.Items)
		{
			SpriteFile spriteFile2 = want.Files[list[item2.Index]];
			Slot slot = new Slot();
			slot.Page = item2.Page;
			slot.X = item2.X;
			slot.Y = item2.Y;
			slot.W = spriteFile2.Width;
			slot.H = spriteFile2.Height;
			slot.File = spriteFile2;
			build.Slots[list[item2.Index]] = slot;
			build.Queue.Add(slot);
			string key = spriteFile2.Name.ToLowerInvariant();
			dictionary.TryGetValue(key, out var value);
			dictionary[key] = value + 1;
			build.ByName[key] = slot;
		}
		foreach (KeyValuePair<string, int> item3 in dictionary)
		{
			if (item3.Value > 1)
			{
				build.ByName.Remove(item3.Key);
			}
		}
		build.Queue.Sort((Slot x, Slot y) => (x.Page == y.Page) ? ((x.Y == y.Y) ? x.X.CompareTo(y.X) : x.Y.CompareTo(y.Y)) : x.Page.CompareTo(y.Page));
		build.Clock = Stopwatch.StartNew();
		if (!Engine.Background || backgroundBroken || !StartBackground(build, result))
		{
			build.Sync = true;
			foreach (Packer.Page page in result.Pages)
			{
				Texture2D texture2D = new Texture2D(page.W, page.H, TextureFormat.RGBA32, mipChain: false);
				texture2D.name = "Exuvia " + build.Collection + " " + build.Pages.Count;
				texture2D.hideFlags = HideFlags.HideAndDontSave;
				texture2D.wrapMode = TextureWrapMode.Clamp;
				texture2D.SetPixels32(new Color32[page.W * page.H]);
				build.Pages.Add(texture2D);
				build.Pixels += (long)page.W * (long)page.H;
			}
		}
		Plugin.Log.LogInfo("Exuvia: " + build.Collection + ": спрайтов из пака " + build.Queue.Count + ", листов " + build.Pages.Count + " (~" + build.Pixels * 4 / 1048576 + " МБ)");
	}

	private unsafe static bool StartBackground(Build build, Packer.Result result)
	{
		List<Texture2D> list = new List<Texture2D>();
		List<DecodeJob> list2 = new List<DecodeJob>();
		bool urgent = string.Equals(build.Collection, "Knight", StringComparison.OrdinalIgnoreCase);
		try
		{
			for (int i = 0; i < result.Pages.Count; i++)
			{
				Packer.Page page = result.Pages[i];
				Texture2D texture2D = new Texture2D(page.W, page.H, GraphicsFormat.R8G8B8A8_SRGB, (TextureCreationFlags)1028);
				list.Add(texture2D);
				texture2D.name = "Exuvia " + build.Collection + " " + i;
				texture2D.hideFlags = HideFlags.HideAndDontSave;
				texture2D.wrapMode = TextureWrapMode.Clamp;
				NativeArray<byte> rawTextureData = texture2D.GetRawTextureData<byte>();
				long num = (long)page.W * (long)page.H * 4;
				if (rawTextureData.Length < num)
				{
					throw new InvalidOperationException("память листа меньше ожидаемой");
				}
				PageJob pageJob = new PageJob();
				pageJob.B = build;
				pageJob.Page = i;
				pageJob.W = page.W;
				pageJob.H = page.H;
				pageJob.Ptr = (IntPtr)rawTextureData.GetUnsafePtr();
				pageJob.Len = num;
				DecodeJob decodeJob = new DecodeJob();
				decodeJob.Tag = pageJob;
				decodeJob.Owner = build;
				decodeJob.Work = PageWork;
				decodeJob.Done = PageDone;
				decodeJob.Urgent = urgent;
				list2.Add(decodeJob);
			}
			foreach (Slot item in build.Queue)
			{
				((PageJob)list2[item.Page].Tag).Slots.Add(item);
			}
		}
		catch (Exception ex)
		{
			foreach (Texture2D item2 in list)
			{
				if (item2 != null)
				{
					UnityEngine.Object.Destroy(item2);
				}
			}
			backgroundBroken = true;
			Plugin.Log.LogWarning("Exuvia: сборка листов спрайтов в фоне не заработала (" + ex.Message + ") — собираю по-старому, в главном потоке.");
			return false;
		}
		foreach (Texture2D item3 in list)
		{
			build.Pages.Add(item3);
			build.Pixels += (long)item3.width * (long)item3.height;
		}
		build.JobsOut = list2.Count;
		jobsOut += list2.Count;
		foreach (DecodeJob item4 in list2)
		{
			DecodeJobs.Add(item4);
		}
		return true;
	}

	private unsafe static void PageWork(DecodeJob job)
	{
		PageJob pageJob = (PageJob)job.Tag;
		Build b = pageJob.B;
		byte* ptr = (byte*)(void*)pageJob.Ptr;
		long dstStride = (long)pageJob.W * 4L;
		Png.Clear(ptr, pageJob.Len);
		for (int i = 0; i < pageJob.Slots.Count; i++)
		{
			if (b.Cancel)
			{
				break;
			}
			Slot slot = pageJob.Slots[i];
			try
			{
				int len;
				byte[] array = Png.ReadFile(slot.File.Path, out len);
				PngHead pngHead = Png.Parse(array, len);
				if (pngHead.Problem == null && pngHead.Supported && pngHead.Width == slot.W && pngHead.Height == slot.H && slot.X >= 0 && slot.Y >= 0 && slot.X + slot.W <= pageJob.W && slot.Y + slot.H <= pageJob.H)
				{
					long num = ((long)slot.Y * (long)pageJob.W + slot.X) * 4;
					if (Png.Decode(array, pngHead, ptr + num, dstStride, pageJob.Len - num) == null)
					{
						slot.Done = true;
					}
				}
			}
			catch (Exception)
			{
			}
			Interlocked.Increment(ref b.DoneCount);
		}
	}

	private static void PageDone(DecodeJob job)
	{
		PageJob pageJob = (PageJob)job.Tag;
		Build b = pageJob.B;
		b.JobsOut--;
		jobsOut--;
		if (b.Cancel || b.Disposed)
		{
			return;
		}
		if (job.Problem != null)
		{
			Plugin.Log.LogWarning("Exuvia: " + b.Collection + ": лист " + pageJob.Page + " в фоне не собрался (" + job.Problem + ") — собираю в главном потоке.");
			b.Pages[pageJob.Page].SetPixels32(new Color32[pageJob.W * pageJob.H]);
			foreach (Slot slot in pageJob.Slots)
			{
				slot.Done = false;
			}
		}
		if (b.JobsOut == 0)
		{
			FinishBuild(b);
		}
	}

	private static void FinishBuild(Build build)
	{
		int num = 0;
		foreach (Slot item in build.Queue)
		{
			if (!item.Done)
			{
				num++;
				Decode(build, item);
				if (!item.Done)
				{
					build.Pages[item.Page].SetPixels32(item.X, item.Y, item.W, item.H, new Color32[item.W * item.H]);
				}
			}
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		foreach (Texture2D page in build.Pages)
		{
			page.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		}
		build.Next = build.Queue.Count;
		build.Ready = true;
		needScan = true;
		Plugin.Log.LogInfo("Exuvia: " + build.Collection + ": листы готовы за " + ((build.Clock != null) ? build.Clock.ElapsedMilliseconds : 0) + " мс (в фоне; отправка в видеокарту " + stopwatch.Elapsed.TotalMilliseconds.ToString("0.0") + " мс" + ((num > 0) ? ("; дочитано в главном потоке: " + num) : "") + ")" + ((build.Failed > 0) ? (", не прочитано файлов: " + build.Failed) : ""));
	}

	private static void Pump(bool wait)
	{
		if (jobsOut <= 0)
		{
			return;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		if (!wait)
		{
			while (DecodeJobs.PumpOne() && !(stopwatch.Elapsed.TotalMilliseconds >= 4.0))
			{
			}
		}
		else
		{
			while (jobsOut > 0 && stopwatch.ElapsedMilliseconds < 30000)
			{
				if (!DecodeJobs.PumpOne())
				{
					if (DecodeJobs.Outstanding == 0 && !DecodeJobs.HasDone)
					{
						break;
					}
					DecodeJobs.WaitDone(20);
				}
			}
		}
		if (jobsOut <= 0 || DecodeJobs.Outstanding != 0 || DecodeJobs.HasDone)
		{
			return;
		}
		Plugin.Log.LogWarning("Exuvia: фоновые потоки не вернули листов спрайтов: " + jobsOut + " — собираю в главном потоке.");
		jobsOut = 0;
		foreach (Build value in builds.Values)
		{
			if (value.JobsOut == 0 || value.Ready)
			{
				continue;
			}
			value.JobsOut = 0;
			foreach (Texture2D page in value.Pages)
			{
				page.SetPixels32(new Color32[page.width * page.height]);
			}
			foreach (Slot item in value.Queue)
			{
				item.Done = false;
			}
			value.Sync = true;
			value.Next = 0;
		}
		foreach (Build item2 in retired)
		{
			item2.JobsOut = 0;
		}
	}

	private static void Work(double budgetMs)
	{
		int num = 0;
		int num2 = 0;
		bool busy = false;
		Pump(budgetMs >= 1000000.0);
		Stopwatch stopwatch = Stopwatch.StartNew();
		foreach (Build value in builds.Values)
		{
			if (!value.Started)
			{
				continue;
			}
			num += value.Queue.Count;
			if (value.Ready)
			{
				num2 += value.Queue.Count;
				continue;
			}
			if (!value.Sync)
			{
				num2 += Math.Min(value.Queue.Count, value.DoneCount);
				busy = true;
				continue;
			}
			while (value.Next < value.Queue.Count && stopwatch.Elapsed.TotalMilliseconds < budgetMs)
			{
				Decode(value, value.Queue[value.Next]);
				value.Next++;
			}
			num2 += value.Next;
			if (value.Next >= value.Queue.Count)
			{
				foreach (Texture2D page in value.Pages)
				{
					page.Apply(updateMipmaps: false, makeNoLongerReadable: true);
				}
				value.Ready = true;
				needScan = true;
				Plugin.Log.LogInfo("Exuvia: " + value.Collection + ": листы готовы" + ((value.Failed > 0) ? (", не прочитано файлов: " + value.Failed) : ""));
			}
			else
			{
				busy = true;
			}
		}
		Busy = busy;
		DoneSprites = num2;
		TotalSprites = num;
	}

	private static void Decode(Build build, Slot slot)
	{
		try
		{
			byte[] data = File.ReadAllBytes(slot.File.Path);
			if (scratch == null)
			{
				scratch = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
				scratch.hideFlags = HideFlags.HideAndDontSave;
			}
			if (!scratch.LoadImage(data, markNonReadable: false) || scratch.width != slot.W || scratch.height != slot.H)
			{
				build.Failed++;
				Plugin.Log.LogWarning("Exuvia: не читается " + slot.File.Path);
			}
			else
			{
				build.Pages[slot.Page].SetPixels32(slot.X, slot.Y, slot.W, slot.H, scratch.GetPixels32());
				slot.Done = true;
			}
		}
		catch (Exception ex)
		{
			build.Failed++;
			Plugin.Log.LogWarning("Exuvia: " + slot.File.Path + ": " + ex.Message);
		}
	}
}
