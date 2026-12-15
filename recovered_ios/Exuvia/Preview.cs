using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Exuvia;

internal static class Preview
{
	private sealed class Item
	{
		internal Texture2D Tex;

		internal bool Busy;

		internal string CacheFile;

		internal byte[] Pixels;

		internal int W;

		internal int H;
	}

	private const int Size = 320;

	private static readonly string[] OwnNames = new string[4] { "preview.png", "icon.png", "cover.png", "thumbnail.png" };

	internal static string CacheDir = "";

	private static readonly Dictionary<string, Item> items = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);

	private static readonly object owner = new object();

	private static int busy;

	internal static Texture2D Get(string dir, bool stitch)
	{
		if (string.IsNullOrEmpty(dir))
		{
			return null;
		}
		if (!items.TryGetValue(dir, out var value))
		{
			value = new Item();
			items[dir] = value;
			try
			{
				Start(value, dir, stitch);
			}
			catch (Exception ex)
			{
				Plugin.Log.LogWarning("Exuvia: превью скина не получилось (" + ex.Message + ").");
			}
		}
		return value.Tex;
	}

	internal static void Forget()
	{
		foreach (Item value in items.Values)
		{
			if (value.Tex != null)
			{
				UnityEngine.Object.Destroy(value.Tex);
			}
		}
		items.Clear();
	}

	internal static void Tick()
	{
		if (busy > 0)
		{
			while (DecodeJobs.PumpOne())
			{
			}
		}
	}

	private static void Start(Item item, string dir, bool stitch)
	{
		List<string> list = new List<string>();
		if (stitch)
		{
			list.Add(Path.GetDirectoryName(dir.TrimEnd('\\', '/')));
		}
		list.Add(dir);
		foreach (string item2 in list)
		{
			string[] ownNames = OwnNames;
			foreach (string path in ownNames)
			{
				string path2 = Path.Combine(item2, path);
				if (File.Exists(path2) && Load(item, path2))
				{
					return;
				}
			}
		}
		if (Plugin.Mobile)
		{
			// [iOS r7] no Hornet thumbnail generated from the skin atlas on mobile:
			// Thumb.Make runs the mod's own PNG decoder on a background thread, which
			// is ~50x slower without a JIT and would burn a phone core for minutes
			return;
		}
		bool crop;
		string source = Thumb.PickSource(dir, stitch, out crop);
		if (source == null)
		{
			return;
		}
		FileInfo fileInfo = new FileInfo(source);
		string text = "v3|" + source.ToLowerInvariant() + "|" + fileInfo.Length + "|" + fileInfo.LastWriteTimeUtc.Ticks;
		item.CacheFile = ((CacheDir.Length > 0) ? Path.Combine(CacheDir, Hash(text) + ".png") : null);
		if (item.CacheFile == null || !File.Exists(item.CacheFile) || !Load(item, item.CacheFile))
		{
			DecodeJob job = new DecodeJob
			{
				Owner = owner,
				Tag = item,
				Path = source,
				Work = delegate(DecodeJob j)
				{
					item.Pixels = Thumb.Make(source, crop, 320, out item.W, out item.H, out var problem, Thumb.IsHornetSheet(source));
					j.Problem = problem;
				},
				Done = Finish
			};
			item.Busy = true;
			busy++;
			DecodeJobs.Add(job);
		}
	}

	private static void Finish(DecodeJob job)
	{
		busy--;
		Item item = (Item)job.Tag;
		item.Busy = false;
		if (item.Pixels == null)
		{
			return;
		}
		try
		{
			Texture2D texture2D = new Texture2D(item.W, item.H, GraphicsFormat.R8G8B8A8_SRGB, TextureCreationFlags.None);
			texture2D.name = "Exuvia Preview";
			texture2D.LoadRawTextureData(item.Pixels);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
			item.Tex = texture2D;
			if (item.CacheFile != null)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(item.CacheFile));
				File.WriteAllBytes(item.CacheFile, texture2D.EncodeToPNG());
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("Exuvia: превью скина не получилось (" + ex.Message + ").");
		}
		item.Pixels = null;
	}

	private static bool Load(Item item, string path)
	{
		try
		{
			Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
			texture2D.name = "Exuvia Preview";
			if (!texture2D.LoadImage(File.ReadAllBytes(path), markNonReadable: true))
			{
				UnityEngine.Object.Destroy(texture2D);
				return false;
			}
			item.Tex = texture2D;
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static string Hash(string text)
	{
		ulong num = 14695981039346656037uL;
		foreach (char c in text)
		{
			num ^= c;
			num *= 1099511628211L;
		}
		return num.ToString("x16");
	}
}
