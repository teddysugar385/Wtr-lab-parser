using System;
using System.Collections.Generic;
using System.IO;

namespace Exuvia;

internal static class PackStore
{
	internal const string ActiveFile = "active.txt";

	internal const string Texture2DFolder = "Texture2D";

	private static readonly string[] NotCollections = new string[7] { "Texture2D", "VideoClip", "Video", "layered_images", "Exuvia", "Stitchwork", "Patchwork" };

	private static readonly string[] VideoFolders = new string[2] { "Video", "VideoClip" };

	private static readonly string[] VideoExtensions = new string[2] { ".webm", ".mp4" };

	private static readonly string[] VideoSuffixes = new string[4] { "_30", "_60", "_30_fps", "_60_fps" };

	private static Dictionary<string, string> videos;

	private static int videosVersion = -1;

	internal static string Root = "";

	internal static string ExtraRoot = "";

	private static List<PackInfo> packs = new List<PackInfo>();

	private static List<PackInfo> enabled = new List<PackInfo>();

	private static List<PackInfo> linked = new List<PackInfo>();

	internal static int Version;

	internal static Action<string> LogSink;

	internal static List<PackInfo> Packs => packs;

	internal static List<PackInfo> EnabledPacks => enabled;

	internal static int VideoCount => VideoIndex().Count;

	internal static int EnabledCount => enabled.Count;

	internal static void SetLinked(List<PackInfo> list)
	{
		linked = list ?? new List<PackInfo>();
		RebuildEnabled();
	}

	internal static void Scan()
	{
		List<PackInfo> list = new List<PackInfo>();
		try
		{
			if (Directory.Exists(Root))
			{
				string[] directories = Directory.GetDirectories(Root);
				Array.Sort(directories, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
				string[] array = directories;
				foreach (string text in array)
				{
					try
					{
						list.Add(ReadPack(text));
					}
					catch (Exception ex)
					{
						Log("пак «" + Path.GetFileName(text) + "» пропущен: " + ex.Message);
					}
				}
			}
		}
		catch (Exception ex2)
		{
			Log("не удалось прочитать " + Root + ": " + ex2.Message);
		}
		try
		{
			if (ExtraRoot.Length > 0 && Directory.Exists(ExtraRoot))
			{
				string[] directories2 = Directory.GetDirectories(ExtraRoot);
				Array.Sort(directories2, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
				string[] array = directories2;
				foreach (string text2 in array)
				{
					if (!Path.GetFileName(text2).StartsWith("_") && Installer.IsCustomizerPack(text2))
					{
						try
						{
							list.Add(ReadPack(text2));
						}
						catch (Exception ex3)
						{
							Log("пак «" + Path.GetFileName(text2) + "» пропущен: " + ex3.Message);
						}
					}
				}
			}
		}
		catch (Exception ex4)
		{
			Log("не удалось прочитать " + ExtraRoot + ": " + ex4.Message);
		}
		Dictionary<PackInfo, int> order = new Dictionary<PackInfo, int>();
		for (int j = 0; j < list.Count; j++)
		{
			order[list[j]] = j;
		}
		list.Sort(delegate(PackInfo a, PackInfo b)
		{
			int num = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
			return (num == 0) ? order[a].CompareTo(order[b]) : num;
		});
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (PackInfo item in list)
		{
			dictionary.TryGetValue(item.Name, out var value);
			dictionary[item.Name] = value + 1;
			if (value > 0)
			{
				item.Name = item.Name + " (" + (value + 1) + ")";
			}
		}
		packs = list;
		RebuildEnabled();
	}

	private static PackInfo ReadPack(string dir)
	{
		PackInfo packInfo = new PackInfo();
		packInfo.Dir = dir;
		packInfo.Name = Path.GetFileName(dir);
		packInfo.Enabled = File.Exists(Path.Combine(dir, "active.txt"));
		string[] directories = Directory.GetDirectories(dir);
		foreach (string text in directories)
		{
			string fileName = Path.GetFileName(text);
			if (string.Equals(fileName, "Texture2D", StringComparison.OrdinalIgnoreCase))
			{
				packInfo.Texture2DCount = CountPng(text);
				packInfo.Texture2DDir = text;
				continue;
			}
			string[] videoFolders = VideoFolders;
			foreach (string b in videoFolders)
			{
				if (string.Equals(fileName, b, StringComparison.OrdinalIgnoreCase))
				{
					packInfo.VideoDirs.Add(text);
				}
			}
			if (IsNotCollection(fileName))
			{
				continue;
			}
			Dictionary<string, string> dictionary = null;
			foreach (FileRec item in FileLister.List(text, ".png"))
			{
				if (dictionary == null)
				{
					dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
				}
				dictionary[Path.GetFileNameWithoutExtension(item.Path)] = item.Path;
				packInfo.FileCount++;
				packInfo.Bytes += item.Len;
			}
			if (dictionary != null)
			{
				packInfo.Files[fileName] = dictionary;
			}
		}
		packInfo.VideoDirs.Sort(StringComparer.OrdinalIgnoreCase);
		return packInfo;
	}

	internal static PackInfo ReadSheets(string stitchDir, string name)
	{
		PackInfo packInfo = new PackInfo();
		packInfo.Dir = stitchDir;
		packInfo.Name = name;
		packInfo.Enabled = true;
		string path = Path.Combine(stitchDir, "Spritesheets");
		string[] directories;
		if (Directory.Exists(path))
		{
			directories = Directory.GetDirectories(path);
			foreach (string text in directories)
			{
				string fileName = Path.GetFileName(text);
				if (string.Equals(fileName, "T2D", StringComparison.OrdinalIgnoreCase))
				{
					foreach (FileRec item in FileLister.List(text, ".png"))
					{
						packInfo.Texture2DCount++;
						packInfo.Bytes += item.Len;
					}
					if (packInfo.Texture2DCount > 0)
					{
						packInfo.Texture2DDir = text;
					}
					continue;
				}
				Dictionary<string, string> dictionary = null;
				foreach (FileRec item2 in FileLister.List(text, ".png"))
				{
					if (dictionary == null)
					{
						dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
					}
					dictionary[Path.GetFileNameWithoutExtension(item2.Path)] = item2.Path;
					packInfo.FileCount++;
					packInfo.Bytes += item2.Len;
				}
				if (dictionary != null)
				{
					packInfo.Files[fileName] = dictionary;
				}
			}
		}
		string text2 = Path.Combine(Path.Combine(Path.Combine(stitchDir, "Sprites"), "T2D"), "_standalone");
		if (Directory.Exists(text2))
		{
			int num = 0;
			foreach (FileRec item3 in FileLister.List(text2, ".png"))
			{
				num++;
				packInfo.Bytes += item3.Len;
			}
			if (num > 0)
			{
				packInfo.Texture2DCount += num;
				packInfo.ExtraTexture2DDirs.Add(text2);
			}
		}
		directories = new string[3] { "Videos", "Video", "VideoClip" };
		foreach (string path2 in directories)
		{
			string text3 = Path.Combine(stitchDir, path2);
			if (Directory.Exists(text3) && HasVideo(text3))
			{
				packInfo.VideoDirs.Add(text3);
			}
		}
		if (packInfo.FileCount == 0 && packInfo.Texture2DCount == 0 && packInfo.VideoDirs.Count == 0)
		{
			return null;
		}
		return packInfo;
	}

	private static bool HasVideo(string dir)
	{
		try
		{
			string[] files = Directory.GetFiles(dir);
			for (int i = 0; i < files.Length; i++)
			{
				if (IsVideo(files[i]))
				{
					return true;
				}
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	private static bool IsVideo(string file)
	{
		string extension = Path.GetExtension(file);
		string[] videoExtensions = VideoExtensions;
		foreach (string b in videoExtensions)
		{
			if (string.Equals(extension, b, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsNotCollection(string folder)
	{
		string[] notCollections = NotCollections;
		foreach (string b in notCollections)
		{
			if (string.Equals(folder, b, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static int CountPng(string dir)
	{
		try
		{
			return Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories).Length;
		}
		catch (Exception)
		{
			return 0;
		}
	}

	private static void RebuildEnabled()
	{
		List<PackInfo> list = new List<PackInfo>();
		foreach (PackInfo pack in packs)
		{
			if (pack.Enabled)
			{
				list.Add(pack);
			}
		}
		list.AddRange(linked);
		enabled = list;
		Version++;
	}

	internal static string TextureKey(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return name;
		}
		name = name.Replace("|", "_");
		if (name.StartsWith("sactx-", StringComparison.OrdinalIgnoreCase))
		{
			int num = name.LastIndexOf('-');
			int num2 = name.Length - (num + 1);
			if (num > 0 && num < name.Length - 1 && num2 >= 6 && num2 <= 10)
			{
				bool flag = true;
				for (int i = num + 1; i < name.Length; i++)
				{
					char c = name[i];
					if ((c < '0' || c > '9') && (c < 'a' || c > 'f') && (c < 'A' || c > 'F'))
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					return name.Substring(0, num);
				}
			}
		}
		return name;
	}

	internal static string Resolve(string collection, string texture)
	{
		for (int num = enabled.Count - 1; num >= 0; num--)
		{
			if (enabled[num].Files.TryGetValue(collection, out var value) && value.TryGetValue(texture, out var value2))
			{
				return value2;
			}
		}
		return null;
	}

	internal static string VideoFor(string clipName)
	{
		if (string.IsNullOrEmpty(clipName))
		{
			return null;
		}
		Dictionary<string, string> dictionary = VideoIndex();
		if (dictionary.Count == 0)
		{
			return null;
		}
		if (dictionary.TryGetValue(clipName, out var value))
		{
			return value;
		}
		string[] videoSuffixes = VideoSuffixes;
		foreach (string text in videoSuffixes)
		{
			if (dictionary.TryGetValue(clipName + text, out value))
			{
				return value;
			}
		}
		return null;
	}

	private static Dictionary<string, string> VideoIndex()
	{
		if (videos != null && videosVersion == Version)
		{
			return videos;
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (PackInfo item in enabled)
		{
			foreach (string videoDir in item.VideoDirs)
			{
				try
				{
					if (!Directory.Exists(videoDir))
					{
						continue;
					}
					string[] files = Directory.GetFiles(videoDir);
					Array.Sort(files, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
					string[] array = files;
					foreach (string text in array)
					{
						if (IsVideo(text))
						{
							dictionary[Path.GetFileNameWithoutExtension(text)] = Path.GetFullPath(text);
						}
					}
				}
				catch (Exception ex)
				{
					if (LogSink != null)
					{
						LogSink(videoDir + ": " + ex.Message);
					}
				}
			}
		}
		videos = dictionary;
		videosVersion = Version;
		return dictionary;
	}

	internal static HashSet<string> EnabledPaths()
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (PackInfo item in enabled)
		{
			foreach (Dictionary<string, string> value in item.Files.Values)
			{
				foreach (string value2 in value.Values)
				{
					hashSet.Add(value2);
				}
			}
		}
		return hashSet;
	}

	internal static HashSet<string> Texture2DDirs()
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (PackInfo item in enabled)
		{
			if (item.Texture2DCount > 0 && !string.IsNullOrEmpty(item.Texture2DDir))
			{
				hashSet.Add(item.Texture2DDir);
			}
			foreach (string extraTexture2DDir in item.ExtraTexture2DDirs)
			{
				hashSet.Add(extraTexture2DDir);
			}
		}
		return hashSet;
	}

	internal static bool Conflicts(PackInfo a, PackInfo b)
	{
		if (a == b)
		{
			return false;
		}
		foreach (KeyValuePair<string, Dictionary<string, string>> file in a.Files)
		{
			if (!b.Files.TryGetValue(file.Key, out var value))
			{
				continue;
			}
			foreach (string key in file.Value.Keys)
			{
				if (value.ContainsKey(key))
				{
					return true;
				}
			}
		}
		return false;
	}

	internal static List<PackInfo> WouldDisable(PackInfo pack)
	{
		List<PackInfo> list = new List<PackInfo>();
		foreach (PackInfo pack2 in packs)
		{
			if (pack2.Enabled && pack2 != pack && Conflicts(pack2, pack))
			{
				list.Add(pack2);
			}
		}
		return list;
	}

	internal static string SetEnabled(PackInfo pack, bool on, bool exclusive, List<string> disabledNames)
	{
		try
		{
			if (on && exclusive)
			{
				foreach (PackInfo item in WouldDisable(pack))
				{
					DeleteMarker(item);
					item.Enabled = false;
					disabledNames?.Add(item.Name);
				}
			}
			if (on)
			{
				File.WriteAllText(Path.Combine(pack.Dir, "active.txt"), "");
			}
			else
			{
				DeleteMarker(pack);
			}
			pack.Enabled = on;
		}
		catch (Exception ex)
		{
			RebuildEnabled();
			return ex.Message;
		}
		RebuildEnabled();
		return null;
	}

	internal static string DisableAll()
	{
		string result = null;
		foreach (PackInfo pack in packs)
		{
			if (pack.Enabled)
			{
				try
				{
					DeleteMarker(pack);
					pack.Enabled = false;
				}
				catch (Exception ex)
				{
					result = ex.Message;
				}
			}
		}
		RebuildEnabled();
		return result;
	}

	private static void DeleteMarker(PackInfo pack)
	{
		string path = Path.Combine(pack.Dir, "active.txt");
		if (File.Exists(path))
		{
			File.Delete(path);
		}
	}

	private static void Log(string text)
	{
		if (LogSink != null)
		{
			LogSink(text);
		}
	}
}
