using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace Exuvia;

internal static class PngSizes
{
	private sealed class Entry
	{
		internal long Len;

		internal long Ticks;

		internal int W;

		internal int H;

		internal int Day;
	}

	private const int KeepDays = 90;

	internal static string CacheFile = "";

	internal static int HeaderReads;

	private static readonly Dictionary<string, Entry> map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

	private static bool loaded;

	private static bool dirty;

	private static readonly object gate = new object();

	internal static bool WarmEnabled;

	internal static int WarmReads;

	private static int warmRunning;

	internal static bool Dirty => dirty;

	internal static int Count => map.Count;

	private static int Today()
	{
		return (int)(DateTime.UtcNow - new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays;
	}

	internal static bool Get(string path, long len, long ticks, out int w, out int h)
	{
		if (Known(path, len, ticks, out w, out h))
		{
			if (w > 0)
			{
				return h > 0;
			}
			return false;
		}
		bool num = ReadHeader(path, out w, out h);
		HeaderReads++;
		if (!num)
		{
			w = 0;
			h = 0;
		}
		Remember(path, len, ticks, w, h);
		return num;
	}

	private static bool Known(string path, long len, long ticks, out int w, out int h)
	{
		lock (gate)
		{
			if (!loaded)
			{
				Load();
			}
			if (map.TryGetValue(path, out var value) && value.Len == len && value.Ticks == ticks)
			{
				int num = Today();
				if (value.Day != num)
				{
					value.Day = num;
					dirty = true;
				}
				w = value.W;
				h = value.H;
				return true;
			}
		}
		w = (h = 0);
		return false;
	}

	private static void Remember(string path, long len, long ticks, int w, int h)
	{
		lock (gate)
		{
			map[path] = new Entry
			{
				Len = len,
				Ticks = ticks,
				W = w,
				H = h,
				Day = Today()
			};
			dirty = true;
		}
	}

	internal static void Warm(List<FileRec> files)
	{
		if (!WarmEnabled || files == null || files.Count == 0)
		{
			return;
		}
		Thread thread = new Thread((ThreadStart)delegate
		{
			Interlocked.Increment(ref warmRunning);
			try
			{
				foreach (FileRec file in files)
				{
					if (!Known(file.Path, file.Len, file.Ticks, out var w, out var h))
					{
						if (!ReadHeader(file.Path, out w, out h))
						{
							w = 0;
							h = 0;
						}
						Remember(file.Path, file.Len, file.Ticks, w, h);
						Interlocked.Increment(ref WarmReads);
					}
				}
			}
			catch (Exception)
			{
			}
			finally
			{
				Interlocked.Decrement(ref warmRunning);
			}
		});
		thread.IsBackground = true;
		thread.Name = "Exuvia sizes";
		thread.Priority = ThreadPriority.BelowNormal;
		thread.Start();
	}

	internal static bool ReadHeader(string path, out int w, out int h)
	{
		w = 0;
		h = 0;
		try
		{
			using FileStream fileStream = File.OpenRead(path);
			byte[] array = new byte[24];
			if (fileStream.Read(array, 0, 24) < 24)
			{
				return false;
			}
			if (array[0] != 137 || array[1] != 80 || array[2] != 78 || array[3] != 71)
			{
				return false;
			}
			w = (array[16] << 24) | (array[17] << 16) | (array[18] << 8) | array[19];
			h = (array[20] << 24) | (array[21] << 16) | (array[22] << 8) | array[23];
		}
		catch (Exception)
		{
			return false;
		}
		if (w > 0)
		{
			return h > 0;
		}
		return false;
	}

	private static void Load()
	{
		loaded = true;
		try
		{
			if (CacheFile.Length == 0 || !File.Exists(CacheFile))
			{
				return;
			}
			int num = Today();
			string[] array = File.ReadAllLines(CacheFile, Encoding.UTF8);
			for (int i = 0; i < array.Length; i++)
			{
				string[] array2 = array[i].Split(new char[1] { '\t' }, 6);
				if (array2.Length != 6)
				{
					continue;
				}
				Entry entry = new Entry();
				if (long.TryParse(array2[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out entry.Len) && long.TryParse(array2[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out entry.Ticks) && int.TryParse(array2[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out entry.W) && int.TryParse(array2[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out entry.H) && int.TryParse(array2[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out entry.Day))
				{
					if (num - entry.Day > 90)
					{
						dirty = true;
					}
					else
					{
						map[array2[5]] = entry;
					}
				}
			}
		}
		catch (Exception)
		{
			map.Clear();
		}
	}

	internal static string Save()
	{
		lock (gate)
		{
			return SaveLocked();
		}
	}

	private static string SaveLocked()
	{
		if (!dirty || CacheFile.Length == 0)
		{
			return null;
		}
		dirty = false;
		try
		{
			string directoryName = Path.GetDirectoryName(CacheFile);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			StringBuilder stringBuilder = new StringBuilder(map.Count * 96);
			foreach (KeyValuePair<string, Entry> item in map)
			{
				Entry value = item.Value;
				stringBuilder.Append(value.Len.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(value.Ticks.ToString(CultureInfo.InvariantCulture))
					.Append('\t')
					.Append(value.W.ToString(CultureInfo.InvariantCulture))
					.Append('\t')
					.Append(value.H.ToString(CultureInfo.InvariantCulture))
					.Append('\t')
					.Append(value.Day.ToString(CultureInfo.InvariantCulture))
					.Append('\t')
					.Append(item.Key)
					.Append('\n');
			}
			string text = CacheFile + ".tmp";
			File.WriteAllText(text, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			if (File.Exists(CacheFile))
			{
				File.Delete(CacheFile);
			}
			File.Move(text, CacheFile);
			return null;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	internal static void Forget()
	{
		map.Clear();
		loaded = false;
		dirty = false;
		HeaderReads = 0;
	}
}
