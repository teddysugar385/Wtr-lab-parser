using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Exuvia;

internal static class Installer
{
	internal static string SkinsDir = "";

	internal static string CustomizerRoot = "";

	internal static string StitchRoot = "";

	internal static readonly List<ArchiveInfo> Archives = new List<ArchiveInfo>();

	internal const string PreviewFile = "preview.png";

	internal const string ExtraFile = "exuvia-extra.txt";

	internal static string LegacyCustomizerRoot = "";

	internal static string LegacyStitchRoot = "";

	internal static readonly List<string> SkippedDlls = new List<string>();

	internal static Func<string, string, string> Say = (string ru, string en) => ru;

	private static readonly Regex AtlasPng = new Regex("^atlas\\d+\\.png$", RegexOptions.IgnoreCase);

	private static readonly Regex VersionTail = new Regex("[-_ ]v?\\d+(\\.\\d+)+$", RegexOptions.IgnoreCase);

	internal static string TarPath = "";

	private static readonly Dictionary<string, string> failedStamp = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, string> failedWhy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	internal static string DoneDir => Path.Combine(SkinsDir, "_installed");

	internal static bool HasNew
	{
		get
		{
			foreach (ArchiveInfo archive in Archives)
			{
				if (!archive.Failed)
				{
					return true;
				}
			}
			return false;
		}
	}

	internal static void EnsureDir()
	{
		try
		{
			if (SkinsDir.Length != 0)
			{
				Directory.CreateDirectory(SkinsDir);
				string path = Path.Combine(SkinsDir, "README.txt");
				string text = "Exuvia: кидай сюда скины для Silksong — zip, rar, 7z или распакованную папку.\r\nПодходят скины формата Customizer и Stitchwork/Patchwork.\r\nМод сам разберёт их при запуске игры или когда откроешь экран «Скины».\r\nСкины остаются в этой папке: одна папка — один скин. Удалить скин — удалить его папку.\r\nВключать и выключать скины — на экране «Скины», прямо в игре.\r\nРазобранные архивы переезжают в папку _installed: она не нужна для работы, её можно чистить.\r\n\r\nExuvia: drop Silksong skins here — zip, rar, 7z or an unpacked folder.\r\nCustomizer and Stitchwork/Patchwork skins are supported.\r\nThey are unpacked when the game starts or when you open the Skins screen.\r\nSkins stay in this folder: one folder per skin. To remove a skin, delete its folder.\r\nTurn skins on and off on the Skins screen, inside the game.\r\nUnpacked archives are moved to the _installed folder: it is not needed, feel free to clean it.\r\n";
				string text2 = (File.Exists(path) ? File.ReadAllText(path) : null);
				if (text2 == null || (text2 != text && (text2.StartsWith("Exuvia:", StringComparison.Ordinal) || text2.StartsWith("Wardrobe:", StringComparison.Ordinal))))
				{
					File.WriteAllText(path, text);
				}
			}
		}
		catch (Exception)
		{
		}
	}

	internal static void Scan()
	{
		Archives.Clear();
		if (SkinsDir.Length == 0 || !Directory.Exists(SkinsDir))
		{
			return;
		}
		List<string> list = new List<string>();
		try
		{
			string[] files = Directory.GetFiles(SkinsDir);
			foreach (string text in files)
			{
				switch (Path.GetExtension(text).ToLowerInvariant())
				{
				case ".zip":
				case ".rar":
				case ".7z":
					list.Add(text);
					break;
				}
			}
			files = Directory.GetDirectories(SkinsDir);
			foreach (string text2 in files)
			{
				if (!Path.GetFileName(text2).StartsWith("_") && !Settled(text2))
				{
					list.Add(text2);
				}
			}
		}
		catch (Exception)
		{
			return;
		}
		list.Sort(StringComparer.OrdinalIgnoreCase);
		foreach (string item in list)
		{
			ArchiveInfo archiveInfo;
			if (Directory.Exists(item))
			{
				archiveInfo = new ArchiveInfo();
				archiveInfo.Path = item;
				archiveInfo.FileName = Path.GetFileName(item);
				archiveInfo.IsFolder = true;
			}
			else if (item.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				archiveInfo = Inspect(item);
			}
			else
			{
				archiveInfo = new ArchiveInfo();
				archiveInfo.Path = item;
				archiveInfo.FileName = Path.GetFileName(item);
				try
				{
					archiveInfo.Len = new FileInfo(item).Length;
				}
				catch (Exception)
				{
				}
			}
			if (failedStamp.TryGetValue(item, out var value) && value == Stamp(item))
			{
				archiveInfo.Failed = true;
				archiveInfo.Error = failedWhy[item];
			}
			Archives.Add(archiveInfo);
		}
	}

	internal static void ForgetFailures()
	{
		failedStamp.Clear();
		failedWhy.Clear();
		foreach (ArchiveInfo archive in Archives)
		{
			archive.Failed = false;
		}
	}

	internal static void ProcessAll(List<string> installed, List<string> errors)
	{
		SkippedDlls.Clear();
		foreach (ArchiveInfo item in new List<ArchiveInfo>(Archives))
		{
			if (!item.Failed)
			{
				string value = Stamp(item.Path);
				string text = Process(item, installed);
				if (text != null)
				{
					item.Failed = true;
					item.Error = text;
					failedStamp[item.Path] = value;
					failedWhy[item.Path] = text;
					errors.Add(item.FileName + ": " + text);
				}
			}
		}
	}

	private static string Stamp(string path)
	{
		try
		{
			if (Directory.Exists(path))
			{
				return "d" + Directory.GetLastWriteTimeUtc(path).Ticks;
			}
			FileInfo fileInfo = new FileInfo(path);
			return fileInfo.Length + ":" + fileInfo.LastWriteTimeUtc.Ticks;
		}
		catch (Exception)
		{
			return "?";
		}
	}

	private static string Process(ArchiveInfo archive, List<string> installed)
	{
		try
		{
			if (archive.IsFolder)
			{
				if (InstallFolder(archive.Path, Path.GetFileName(archive.Path), installed) == 0)
				{
					return Say("в папке не найден скин (нет папок с atlasN.png, Texture2D или Stitchwork)", "no skin found in the folder (no folders with atlasN.png, Texture2D or Stitchwork)");
				}
				if (Directory.Exists(archive.Path))
				{
					if (InPlace(archive.Path))
					{
						RemoveEmptyDirs(archive.Path);
					}
					else
					{
						MoveToDone(archive.Path);
					}
				}
				return null;
			}
			if (archive.Path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				if (archive.Error != null)
				{
					return archive.Error;
				}
				if (archive.Packs.Count == 0)
				{
					return Say("в архиве не найден скин (нет папок с atlasN.png, Texture2D или Stitchwork)", "no skin found in the archive (no folders with atlasN.png, Texture2D or Stitchwork)");
				}
				int files;
				string text = Install(archive, out files);
				if (text != null)
				{
					return text;
				}
				foreach (ArchivePack pack in archive.Packs)
				{
					installed.Add(pack.Name);
				}
				MoveToDone(archive.Path);
				return null;
			}
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(archive.Path);
			string text2 = Path.Combine(SkinsDir, "_tmp");
			string text3 = Path.Combine(text2, CleanName(fileNameWithoutExtension));
			DeleteTree(text2);
			Directory.CreateDirectory(text3);
			string text4 = Untar(archive.Path, text3);
			if (text4 != null)
			{
				DeleteTree(text2);
				return text4;
			}
			int num = InstallFolder(text3, fileNameWithoutExtension, installed);
			DeleteTree(text2);
			if (num == 0)
			{
				return Say("в архиве не найден скин (нет папок с atlasN.png, Texture2D или Stitchwork)", "no skin found in the archive (no folders with atlasN.png, Texture2D or Stitchwork)");
			}
			MoveToDone(archive.Path);
			return null;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	internal static int InstallFolder(string root, string hint, List<string> installed)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		FindSkins(root, 0, list, list2);
		int num = 0;
		List<string> list3 = new List<string>();
		string[] files;
		try
		{
			files = Directory.GetFiles(root, "*.dll", SearchOption.AllDirectories);
			foreach (string path in files)
			{
				list3.Add(Path.GetFileName(path));
			}
		}
		catch (Exception)
		{
		}
		string text = null;
		files = new string[2] { "icon.png", "preview.png" };
		foreach (string path2 in files)
		{
			if (text == null && File.Exists(Path.Combine(root, path2)))
			{
				text = Path.Combine(root, path2);
			}
		}
		List<string> list4 = new List<string>();
		foreach (string item in list)
		{
			if (HasAnyFile(item))
			{
				string directoryName = Path.GetDirectoryName(item);
				string fileName = Path.GetFileName(directoryName);
				string text2 = ((!SamePath(item, root) && !SamePath(directoryName, root) && !fileName.Equals("plugins", StringComparison.OrdinalIgnoreCase)) ? CleanName(fileName) : HintName(hint));
				MergeMove(item, Path.Combine(Path.Combine(StitchRoot, text2), TargetMarker(Path.GetFileName(item))));
				list4.Add(Path.Combine(StitchRoot, text2));
				installed.Add(text2);
				num++;
			}
		}
		foreach (string item2 in list2)
		{
			string text3 = (SamePath(item2, root) ? HintName(hint) : CleanName(Path.GetFileName(item2)));
			string path3 = Path.Combine(item2, "active.txt");
			if (File.Exists(path3))
			{
				File.Delete(path3);
			}
			MergeMove(item2, Path.Combine(CustomizerRoot, text3));
			list4.Add(Path.Combine(CustomizerRoot, text3));
			installed.Add(text3);
			num++;
		}
		foreach (string item3 in list4)
		{
			try
			{
				string destFileName = Path.Combine(item3, "preview.png");
				if (text != null && list4.Count == 1 && File.Exists(text) && Directory.Exists(item3))
				{
					File.Copy(text, destFileName, overwrite: true);
				}
			}
			catch (Exception)
			{
			}
			NoteDlls(item3, list3);
		}
		return num;
	}

	private static void FindSkins(string dir, int depth, List<string> markers, List<string> packs)
	{
		if (IsMarker(Path.GetFileName(dir)))
		{
			markers.Add(dir);
		}
		else if (IsCustomizerPack(dir))
		{
			packs.Add(dir);
		}
		else if (depth < 4)
		{
			string[] directories;
			try
			{
				directories = Directory.GetDirectories(dir);
			}
			catch (Exception)
			{
				return;
			}
			Array.Sort(directories, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
			string[] array = directories;
			for (int i = 0; i < array.Length; i++)
			{
				FindSkins(array[i], depth + 1, markers, packs);
			}
		}
	}

	internal static bool InPlace(string dir)
	{
		if (SameRoot(CustomizerRoot, SkinsDir) && IsCustomizerPack(dir))
		{
			return true;
		}
		if (SameRoot(StitchRoot, SkinsDir))
		{
			string[] array = new string[3] { "Exuvia", "Stitchwork", "Patchwork" };
			foreach (string path in array)
			{
				if (NotEmpty(Path.Combine(dir, path)))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static bool Settled(string dir)
	{
		string fileName = Path.GetFileName(dir);
		if (InPlace(dir))
		{
			return string.Equals(HintName(fileName), fileName, StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private static bool SameRoot(string a, string b)
	{
		if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
		{
			return false;
		}
		try
		{
			return SamePath(a, b);
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static bool NotEmpty(string dir)
	{
		try
		{
			if (!Directory.Exists(dir))
			{
				return false;
			}
			using IEnumerator<string> enumerator = Directory.EnumerateFileSystemEntries(dir).GetEnumerator();
			if (enumerator.MoveNext())
			{
				return enumerator.Current != null;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	private static void RemoveEmptyDirs(string dir)
	{
		try
		{
			string[] directories = Directory.GetDirectories(dir);
			foreach (string text in directories)
			{
				RemoveEmptyDirs(text);
				if (!NotEmpty(text))
				{
					Directory.Delete(text, recursive: false);
				}
			}
		}
		catch (Exception)
		{
		}
	}

	internal static bool IsCustomizerPack(string dir)
	{
		try
		{
			string[] directories = Directory.GetDirectories(dir);
			foreach (string path in directories)
			{
				bool flag = Path.GetFileName(path).Equals("Texture2D", StringComparison.OrdinalIgnoreCase);
				string[] files = Directory.GetFiles(path, "*.png");
				foreach (string path2 in files)
				{
					if (flag || AtlasPng.IsMatch(Path.GetFileName(path2)))
					{
						return true;
					}
				}
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	private static bool HasAnyFile(string dir)
	{
		try
		{
			using IEnumerator<string> enumerator = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).GetEnumerator();
			if (enumerator.MoveNext())
			{
				return enumerator.Current != null;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	private static bool SamePath(string a, string b)
	{
		return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
	}

	private static string HintName(string hint)
	{
		return CleanName(VersionTail.IsMatch(hint) ? NameFromZip(hint + ".zip") : hint);
	}

	private static void MergeMove(string src, string dst)
	{
		string text = Path.GetFullPath(src).TrimEnd('\\', '/');
		string text2 = Path.GetFullPath(dst).TrimEnd('\\', '/');
		string text3 = null;
		char directorySeparatorChar = Path.DirectorySeparatorChar;
		if (text2.StartsWith(text + directorySeparatorChar, StringComparison.OrdinalIgnoreCase))
		{
			text3 = Path.Combine(Path.GetDirectoryName(text), "_tmp");
			string text4 = Path.Combine(text3, "move-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(text3);
			Directory.Move(text, text4);
			src = text4;
		}
		try
		{
			MergeMoveCore(src, dst);
		}
		finally
		{
			if (text3 != null && !NotEmpty(text3))
			{
				try
				{
					Directory.Delete(text3, recursive: false);
				}
				catch (Exception)
				{
				}
			}
		}
	}

	private static void MergeMoveCore(string src, string dst)
	{
		if (!Directory.Exists(dst))
		{
			Directory.CreateDirectory(Path.GetDirectoryName(dst));
			try
			{
				Directory.Move(src, dst);
				return;
			}
			catch (Exception)
			{
			}
		}
		string text = Path.GetFullPath(src).TrimEnd('\\', '/');
		string[] files = Directory.GetFiles(text, "*", SearchOption.AllDirectories);
		foreach (string obj in files)
		{
			string path = obj.Substring(text.Length + 1);
			string text2 = Path.Combine(dst, path);
			Directory.CreateDirectory(Path.GetDirectoryName(text2));
			if (File.Exists(text2))
			{
				File.Delete(text2);
			}
			File.Move(obj, text2);
		}
		DeleteTree(text);
	}

	private static void MoveToDone(string path)
	{
		Directory.CreateDirectory(DoneDir);
		string fileName = Path.GetFileName(path.TrimEnd('\\', '/'));
		string text = Path.GetFileNameWithoutExtension(fileName);
		string text2 = Path.GetExtension(fileName);
		bool flag = Directory.Exists(path);
		if (flag)
		{
			text = fileName;
			text2 = "";
		}
		string text3 = Path.Combine(DoneDir, fileName);
		int num = 2;
		while (File.Exists(text3) || Directory.Exists(text3))
		{
			text3 = Path.Combine(DoneDir, text + " (" + num + ")" + text2);
			num++;
		}
		if (flag)
		{
			Directory.Move(path, text3);
		}
		else
		{
			File.Move(path, text3);
		}
	}

	private static void DeleteTree(string dir)
	{
		try
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, recursive: true);
			}
		}
		catch (Exception)
		{
		}
	}

	private static string Untar(string archive, string dest)
	{
		return Say("эта сборка мода не распаковывает rar и 7z: распакуй архив сам и кинь папку в Skins или перепакуй его в zip.", "this build does not unpack rar and 7z: unpack the archive yourself and drop the folder into Skins, or repack it as a zip.");
	}

	internal static ArchiveInfo Inspect(string zipPath)
	{
		ArchiveInfo archiveInfo = new ArchiveInfo();
		archiveInfo.Path = zipPath;
		archiveInfo.FileName = Path.GetFileName(zipPath);
		try
		{
			archiveInfo.Len = new FileInfo(zipPath).Length;
			Dictionary<string, ArchivePack> dictionary = new Dictionary<string, ArchivePack>(StringComparer.OrdinalIgnoreCase);
			List<KeyValuePair<string, long>> list = new List<KeyValuePair<string, long>>();
			using (FileStream stream = File.OpenRead(zipPath))
			{
				using ZipArchive zipArchive = new ZipArchive(stream, ZipArchiveMode.Read);
				foreach (ZipArchiveEntry entry in zipArchive.Entries)
				{
					string text = entry.FullName.Replace('\\', '/');
					if (!text.EndsWith("/"))
					{
						list.Add(new KeyValuePair<string, long>(text, entry.Length));
						if (text.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
						{
							archiveInfo.HasDll = true;
							archiveInfo.Dlls.Add(text.Substring(text.LastIndexOf('/') + 1));
						}
						if (archiveInfo.Icon == null && text.Equals("icon.png", StringComparison.OrdinalIgnoreCase))
						{
							archiveInfo.Icon = entry.FullName;
						}
						else if (text.Equals("preview.png", StringComparison.OrdinalIgnoreCase))
						{
							archiveInfo.Icon = entry.FullName;
						}
					}
				}
			}
			foreach (KeyValuePair<string, long> item in list)
			{
				string[] array = item.Key.Split('/');
				for (int i = 0; i < array.Length - 1; i++)
				{
					if (IsMarker(array[i]))
					{
						string text2 = string.Join("/", array, 0, i + 1) + "/";
						if (!dictionary.ContainsKey(text2))
						{
							ArchivePack archivePack = new ArchivePack();
							archivePack.Kind = SkinKind.Stitch;
							archivePack.Prefix = text2;
							archivePack.Marker = array[i];
							string text3 = ((i > 0) ? array[i - 1] : "");
							archivePack.Name = ((text3.Length == 0 || text3.Equals("plugins", StringComparison.OrdinalIgnoreCase)) ? NameFromZip(archiveInfo.FileName) : text3);
							dictionary[text2] = archivePack;
						}
						break;
					}
				}
			}
			foreach (KeyValuePair<string, long> item2 in list)
			{
				if (UnderStitch(item2.Key, dictionary))
				{
					continue;
				}
				string[] array2 = item2.Key.Split('/');
				int num = array2.Length;
				int num2 = -1;
				if (num >= 2 && AtlasPng.IsMatch(array2[num - 1]))
				{
					num2 = num - 2;
				}
				else if (num >= 2 && array2[num - 2].Equals("Texture2D", StringComparison.OrdinalIgnoreCase) && array2[num - 1].EndsWith(".png", StringComparison.OrdinalIgnoreCase))
				{
					num2 = num - 2;
				}
				if (num2 >= 0)
				{
					string text4 = ((num2 == 0) ? "" : (string.Join("/", array2, 0, num2) + "/"));
					if (!dictionary.ContainsKey("c:" + text4))
					{
						ArchivePack archivePack2 = new ArchivePack();
						archivePack2.Kind = SkinKind.Customizer;
						archivePack2.Prefix = text4;
						archivePack2.Name = ((num2 == 0) ? NameFromZip(archiveInfo.FileName) : array2[num2 - 1]);
						dictionary["c:" + text4] = archivePack2;
					}
				}
			}
			foreach (ArchivePack value in dictionary.Values)
			{
				value.Name = CleanName(value.Name);
				value.Target = ((value.Kind == SkinKind.Stitch) ? Path.Combine(Path.Combine(StitchRoot, value.Name), TargetMarker(value.Marker)) : Path.Combine(CustomizerRoot, value.Name));
				foreach (KeyValuePair<string, long> item3 in list)
				{
					if (Belongs(item3.Key, value, dictionary))
					{
						value.Files++;
						value.Bytes += item3.Value;
					}
				}
				value.Installed = Directory.Exists(value.Target);
				if (value.Files > 0)
				{
					archiveInfo.Packs.Add(value);
				}
			}
			archiveInfo.Packs.Sort((ArchivePack a, ArchivePack b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		}
		catch (Exception ex)
		{
			archiveInfo.Error = ex.Message;
		}
		return archiveInfo;
	}

	internal static string Install(ArchiveInfo info, out int files)
	{
		files = 0;
		if (info.Error != null)
		{
			return info.Error;
		}
		if (info.Packs.Count == 0)
		{
			return Say("в архиве не найден скин", "no skin found in the archive");
		}
		try
		{
			Dictionary<string, ArchivePack> dictionary = new Dictionary<string, ArchivePack>(StringComparer.OrdinalIgnoreCase);
			foreach (ArchivePack pack in info.Packs)
			{
				dictionary[((pack.Kind == SkinKind.Stitch) ? "" : "c:") + pack.Prefix] = pack;
			}
			using (FileStream stream = File.OpenRead(info.Path))
			{
				using ZipArchive zipArchive = new ZipArchive(stream, ZipArchiveMode.Read);
				foreach (ZipArchiveEntry entry in zipArchive.Entries)
				{
					string text = entry.FullName.Replace('\\', '/');
					if (text.EndsWith("/"))
					{
						continue;
					}
					foreach (ArchivePack pack2 in info.Packs)
					{
						if (!Belongs(text, pack2, dictionary))
						{
							continue;
						}
						string text2 = text.Substring(pack2.Prefix.Length);
						if (text2.Length == 0 || (pack2.Kind == SkinKind.Customizer && text2.Equals("active.txt", StringComparison.OrdinalIgnoreCase)))
						{
							continue;
						}
						string fullPath = Path.GetFullPath(pack2.Target);
						string fullPath2 = Path.GetFullPath(Path.Combine(fullPath, text2.Replace('/', Path.DirectorySeparatorChar)));
						char directorySeparatorChar = Path.DirectorySeparatorChar;
						if (!fullPath2.StartsWith(fullPath + directorySeparatorChar, StringComparison.OrdinalIgnoreCase))
						{
							continue;
						}
						Directory.CreateDirectory(Path.GetDirectoryName(fullPath2));
						using (Stream stream2 = entry.Open())
						{
							using FileStream destination = File.Create(fullPath2);
							stream2.CopyTo(destination);
						}
						files++;
						break;
					}
				}
			}
			foreach (ArchivePack pack3 in info.Packs)
			{
				pack3.Installed = Directory.Exists(pack3.Target);
			}
			if (info.Packs.Count == 1)
			{
				ExtractIcon(info, HomeOf(info.Packs[0]), replace: true);
			}
			foreach (ArchivePack pack4 in info.Packs)
			{
				NoteDlls(HomeOf(pack4), info.Dlls);
			}
			return null;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	private static string HomeOf(ArchivePack pack)
	{
		if (pack.Kind != SkinKind.Stitch)
		{
			return pack.Target;
		}
		return Path.GetDirectoryName(pack.Target);
	}

	private static void ExtractIcon(ArchiveInfo info, string home, bool replace)
	{
		if (info.Icon == null || !Directory.Exists(home))
		{
			return;
		}
		string path = Path.Combine(home, "preview.png");
		if (!replace && (File.Exists(path) || File.Exists(Path.Combine(home, "icon.png"))))
		{
			return;
		}
		try
		{
			using FileStream stream = File.OpenRead(info.Path);
			using ZipArchive zipArchive = new ZipArchive(stream, ZipArchiveMode.Read);
			ZipArchiveEntry entry = zipArchive.GetEntry(info.Icon);
			if (entry == null)
			{
				return;
			}
			using Stream stream2 = entry.Open();
			using FileStream destination = File.Create(path);
			stream2.CopyTo(destination);
		}
		catch (Exception)
		{
		}
	}

	private static void NoteDlls(string home, List<string> dlls)
	{
		if (dlls == null || dlls.Count == 0 || !Directory.Exists(home))
		{
			return;
		}
		try
		{
			File.WriteAllLines(Path.Combine(home, "exuvia-extra.txt"), dlls.ToArray());
		}
		catch (Exception)
		{
		}
		foreach (string dll in dlls)
		{
			if (!SkippedDlls.Contains(dll))
			{
				SkippedDlls.Add(dll);
			}
		}
	}

	internal static void BackfillPreviews()
	{
		try
		{
			if (SkinsDir.Length == 0 || !Directory.Exists(DoneDir))
			{
				return;
			}
			string path = Path.Combine(DoneDir, "_previews.txt");
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			string[] array;
			if (File.Exists(path))
			{
				array = File.ReadAllLines(path);
				foreach (string item in array)
				{
					hashSet.Add(item);
				}
			}
			bool flag = false;
			array = Directory.GetFiles(DoneDir, "*.zip");
			foreach (string text in array)
			{
				string item2 = Path.GetFileName(text) + "|" + Stamp(text);
				if (!hashSet.Add(item2))
				{
					continue;
				}
				flag = true;
				ArchiveInfo archiveInfo = Inspect(text);
				if (archiveInfo.Error != null || archiveInfo.Packs.Count != 1)
				{
					continue;
				}
				ArchivePack archivePack = archiveInfo.Packs[0];
				List<string> list = new List<string> { HomeOf(archivePack) };
				string text2 = ((archivePack.Kind == SkinKind.Stitch) ? LegacyStitchRoot : LegacyCustomizerRoot);
				if (text2.Length > 0)
				{
					list.Add(Path.Combine(text2, archivePack.Name));
				}
				foreach (string item3 in list)
				{
					if (!Directory.Exists(item3))
					{
						continue;
					}
					ExtractIcon(archiveInfo, item3, replace: false);
					if (archiveInfo.Dlls.Count > 0 && !File.Exists(Path.Combine(item3, "exuvia-extra.txt")))
					{
						try
						{
							File.WriteAllLines(Path.Combine(item3, "exuvia-extra.txt"), archiveInfo.Dlls.ToArray());
						}
						catch (Exception)
						{
						}
					}
				}
			}
			if (flag)
			{
				File.WriteAllLines(path, new List<string>(hashSet).ToArray());
			}
		}
		catch (Exception)
		{
		}
	}

	private static bool IsMarker(string s)
	{
		if (!s.Equals("Exuvia", StringComparison.OrdinalIgnoreCase) && !s.Equals("Stitchwork", StringComparison.OrdinalIgnoreCase))
		{
			return s.Equals("Patchwork", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	internal static string TargetMarker(string marker)
	{
		if (!string.Equals(marker, "Exuvia", StringComparison.OrdinalIgnoreCase))
		{
			return "Stitchwork";
		}
		return "Exuvia";
	}

	private static bool UnderStitch(string name, Dictionary<string, ArchivePack> roots)
	{
		foreach (KeyValuePair<string, ArchivePack> root in roots)
		{
			if (root.Value.Kind == SkinKind.Stitch && name.StartsWith(root.Value.Prefix, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static bool Belongs(string name, ArchivePack pack, Dictionary<string, ArchivePack> roots)
	{
		if (!name.StartsWith(pack.Prefix, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (pack.Kind == SkinKind.Stitch)
		{
			return true;
		}
		if (UnderStitch(name, roots))
		{
			return false;
		}
		foreach (KeyValuePair<string, ArchivePack> root in roots)
		{
			ArchivePack value = root.Value;
			if (value != pack && value.Kind == SkinKind.Customizer && value.Prefix.Length > pack.Prefix.Length && name.StartsWith(value.Prefix, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
		}
		if (pack.Prefix.Length == 0 && name.IndexOf('/') < 0)
		{
			return false;
		}
		return true;
	}

	internal static string NameFromZip(string fileName)
	{
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
		fileNameWithoutExtension = VersionTail.Replace(fileNameWithoutExtension, "");
		int num = fileNameWithoutExtension.IndexOf('-');
		if (num > 0 && num < fileNameWithoutExtension.Length - 1)
		{
			fileNameWithoutExtension = fileNameWithoutExtension.Substring(num + 1);
		}
		if (fileNameWithoutExtension.Length <= 0)
		{
			return "Skin";
		}
		return fileNameWithoutExtension;
	}

	private static string CleanName(string s)
	{
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		foreach (char oldChar in invalidFileNameChars)
		{
			s = s.Replace(oldChar, '_');
		}
		s = s.Trim().TrimEnd('.');
		if (s.Length <= 0)
		{
			return "Skin";
		}
		return s;
	}
}
