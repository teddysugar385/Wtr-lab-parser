using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Exuvia;

internal static class StitchStore
{
	internal static string GameRoot = "";

	internal static string PluginsRoot = "";

	internal static string SkinsRoot = "";

	internal static string StateFile = "";

	internal static Action<string> LogSink = delegate
	{
	};

	internal static readonly List<StitchPack> Packs = new List<StitchPack>();

	internal static int Version;

	private static HashSet<string> enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private static bool stateLoaded;

	internal const string OwnMarker = "Exuvia";

	internal static int EnabledCount
	{
		get
		{
			int num = 0;
			foreach (StitchPack pack in Packs)
			{
				if (pack.Enabled)
				{
					num++;
				}
			}
			return num;
		}
	}

	internal static string Key(string collection, string atlas, string sprite)
	{
		return (collection + "|" + atlas + "|" + sprite).ToLowerInvariant();
	}

	internal static List<StitchPack> EnabledPacks()
	{
		List<StitchPack> list = new List<StitchPack>();
		foreach (StitchPack pack in Packs)
		{
			if (pack.Enabled)
			{
				list.Add(pack);
			}
		}
		return list;
	}

	internal static void Scan()
	{
		LoadState();
		List<StitchPack> list = new List<StitchPack>();
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			if (GameRoot.Length > 0)
			{
				string text = Path.Combine(GameRoot, "Packs");
				if (Directory.Exists(text))
				{
					foreach (string item in SafeDirs(text))
					{
						string[] array = new string[2] { "Stitchwork", "Patchwork" };
						foreach (string path in array)
						{
							TryAdd(Path.Combine(item, path), list, seen);
						}
					}
				}
			}
			if (PluginsRoot.Length > 0 && Directory.Exists(PluginsRoot))
			{
				FindMarkers(PluginsRoot, 0, list, seen);
			}
			if (SkinsRoot.Length > 0 && Directory.Exists(SkinsRoot))
			{
				foreach (string item2 in SafeDirs(SkinsRoot))
				{
					if (!Path.GetFileName(item2).StartsWith("_"))
					{
						string[] array = new string[3] { "Exuvia", "Stitchwork", "Patchwork" };
						foreach (string path2 in array)
						{
							TryAdd(Path.Combine(item2, path2), list, seen);
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			LogSink("не удалось просмотреть папки Stitchwork-паков: " + ex.Message);
		}
		list.Sort((StitchPack a, StitchPack b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (StitchPack item3 in list)
		{
			dictionary.TryGetValue(item3.Name, out var value);
			dictionary[item3.Name] = value + 1;
			if (value > 0)
			{
				item3.Name = item3.Name + " (" + (value + 1) + ")";
			}
			item3.Enabled = enabled.Contains(item3.Name);
		}
		Packs.Clear();
		Packs.AddRange(list);
		Version++;
		PushSheets();
	}

	private static void WarmSizes()
	{
		List<FileRec> list = new List<FileRec>();
		foreach (StitchPack pack in Packs)
		{
			if (!pack.Enabled)
			{
				continue;
			}
			foreach (StitchLayer layer in pack.Layers)
			{
				foreach (SpriteFile value in layer.Sprites.Values)
				{
					list.Add(new FileRec
					{
						Path = value.Path,
						Len = value.Len,
						Ticks = value.Ticks
					});
				}
				foreach (T2DFile value2 in layer.T2D.Values)
				{
					list.Add(new FileRec
					{
						Path = value2.Path,
						Len = value2.Len,
						Ticks = value2.Ticks
					});
				}
			}
		}
		PngSizes.Warm(list);
	}

	private static void PushSheets()
	{
		WarmSizes();
		List<PackInfo> list = new List<PackInfo>();
		foreach (StitchPack pack in Packs)
		{
			if (pack.Enabled && pack.Sheets != null)
			{
				list.Add(pack.Sheets);
			}
		}
		PackStore.SetLinked(list);
	}

	private static void FindMarkers(string dir, int depth, List<StitchPack> found, HashSet<string> seen)
	{
		if (depth > 4)
		{
			return;
		}
		foreach (string item in SafeDirs(dir))
		{
			string fileName = Path.GetFileName(item);
			if (!string.Equals(fileName, "Exuvia", StringComparison.OrdinalIgnoreCase) && !string.Equals(fileName, "Wardrobe", StringComparison.OrdinalIgnoreCase))
			{
				if (string.Equals(fileName, "Stitchwork", StringComparison.OrdinalIgnoreCase) || string.Equals(fileName, "Patchwork", StringComparison.OrdinalIgnoreCase))
				{
					TryAdd(item, found, seen);
				}
				else
				{
					FindMarkers(item, depth + 1, found, seen);
				}
			}
		}
	}

	private static IEnumerable<string> SafeDirs(string dir)
	{
		try
		{
			return Directory.GetDirectories(dir);
		}
		catch (Exception)
		{
			return new string[0];
		}
	}

	private static void TryAdd(string dir, List<StitchPack> found, HashSet<string> seen)
	{
		if (!Directory.Exists(dir))
		{
			return;
		}
		string fullPath = Path.GetFullPath(dir);
		if (!seen.Add(fullPath))
		{
			return;
		}
		try
		{
			StitchPack stitchPack = Load(fullPath);
			if (stitchPack != null)
			{
				found.Add(stitchPack);
			}
		}
		catch (Exception ex)
		{
			LogSink("пак " + fullPath + " не прочитан: " + ex.Message);
		}
	}

	internal static StitchPack Load(string dir)
	{
		if (!Directory.Exists(Path.Combine(dir, "Sprites")) && !Directory.Exists(Path.Combine(dir, "Sets")) && !Directory.Exists(Path.Combine(dir, "Spritesheets")))
		{
			return null;
		}
		StitchPack stitchPack = new StitchPack();
		stitchPack.Dir = dir;
		stitchPack.Own = string.Equals(Path.GetFileName(dir), "Exuvia", StringComparison.OrdinalIgnoreCase);
		string fileName = Path.GetFileName(Path.GetDirectoryName(dir));
		stitchPack.Name = ((fileName != null && fileName.Length > 0) ? fileName : Path.GetFileName(dir));
		JObject jObject = ReadJson(Path.Combine(dir, "pack.json"), stitchPack);
		if (jObject != null)
		{
			string text = Str(jObject, "name");
			if (text.Length > 0)
			{
				stitchPack.Name = text;
			}
			stitchPack.Author = Str(jObject, "author");
			stitchPack.Description = Str(jObject, "description");
		}
		List<KeyValuePair<string, JToken>> list = new List<KeyValuePair<string, JToken>>();
		JObject jObject2 = ReadJson(Path.Combine(dir, "conditions.json"), stitchPack);
		if (jObject2 != null)
		{
			if (jObject2["conditions"] is JObject jObject3)
			{
				foreach (JProperty item in jObject3.Properties())
				{
					stitchPack.Named[item.Name] = Cond.Parse(item.Value);
				}
			}
			if (jObject2["sets"] is JArray jArray)
			{
				foreach (JToken item2 in jArray)
				{
					JObject jObject4 = item2 as JObject;
					string text2 = ((jObject4 != null) ? Str(jObject4, "name") : ((item2.Type == JTokenType.String) ? ((string?)item2) : ""));
					if (text2.Length != 0)
					{
						list.Add(new KeyValuePair<string, JToken>(text2, jObject4?["when"]));
					}
				}
			}
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string text3 = Path.Combine(dir, "Sets");
		foreach (KeyValuePair<string, JToken> item3 in list)
		{
			if (!hashSet.Add(item3.Key))
			{
				continue;
			}
			StitchLayer stitchLayer = NewLayer(item3.Key, Path.Combine(text3, item3.Key));
			if (item3.Value == null)
			{
				if (stitchPack.Named.ContainsKey(item3.Key))
				{
					stitchLayer.When = new CondNamed
					{
						Name = item3.Key
					};
					stitchLayer.WhenText = item3.Key;
				}
			}
			else
			{
				stitchLayer.When = Cond.Parse(item3.Value);
				stitchLayer.WhenText = ((item3.Value.Type == JTokenType.String) ? ((string?)item3.Value) : "условие");
			}
			stitchPack.Layers.Add(stitchLayer);
		}
		if (Directory.Exists(text3))
		{
			List<string> list2 = new List<string>(SafeDirs(text3));
			list2.Sort(StringComparer.OrdinalIgnoreCase);
			foreach (string item4 in list2)
			{
				string fileName2 = Path.GetFileName(item4);
				if (hashSet.Add(fileName2))
				{
					StitchLayer stitchLayer2 = NewLayer(fileName2, item4);
					stitchLayer2.When = new CondNamed
					{
						Name = fileName2
					};
					stitchLayer2.WhenText = fileName2;
					stitchPack.Layers.Add(stitchLayer2);
				}
			}
		}
		stitchPack.Layers.Add(NewLayer("", dir));
		for (int i = 0; i < stitchPack.Layers.Count; i++)
		{
			StitchLayer stitchLayer3 = stitchPack.Layers[i];
			stitchLayer3.Index = i;
			ScanLayer(stitchLayer3, stitchPack);
			foreach (string collection in stitchLayer3.Collections)
			{
				stitchPack.Collections.Add(collection);
			}
			stitchPack.SpriteCount += stitchLayer3.Sprites.Count;
			stitchPack.T2DFiles += stitchLayer3.T2DFiles;
		}
		CountExtras(stitchPack, dir);
		try
		{
			stitchPack.Sheets = PackStore.ReadSheets(dir, stitchPack.Name);
		}
		catch (Exception ex)
		{
			stitchPack.Problems.Add("Spritesheets: " + ex.Message);
		}
		if (stitchPack.Sheets != null)
		{
			foreach (string key in stitchPack.Sheets.Files.Keys)
			{
				stitchPack.Collections.Add(key);
			}
			stitchPack.Bytes += stitchPack.Sheets.Bytes;
		}
		if (stitchPack.SpriteCount == 0 && stitchPack.T2DFiles == 0 && stitchPack.SheetCount == 0 && stitchPack.WholeTextures == 0)
		{
			return null;
		}
		return stitchPack;
	}

	private static StitchLayer NewLayer(string name, string dir)
	{
		return new StitchLayer
		{
			Name = name,
			Dir = dir
		};
	}

	private static void ScanLayer(StitchLayer layer, StitchPack pack)
	{
		string text = Path.Combine(layer.Dir, "Sprites");
		if (!Directory.Exists(text))
		{
			return;
		}
		foreach (string item in SafeDirs(text))
		{
			string fileName = Path.GetFileName(item);
			if (string.Equals(fileName, "T2D", StringComparison.OrdinalIgnoreCase))
			{
				ScanT2D(item, layer, pack);
				continue;
			}
			foreach (string item2 in SafeDirs(item))
			{
				string fileName2 = Path.GetFileName(item2);
				foreach (FileRec item3 in FileLister.List(item2, ".png"))
				{
					SpriteFile spriteFile = NewSprite(item3.Path, item3.Len, item3.Ticks);
					spriteFile.Collection = fileName;
					spriteFile.Atlas = fileName2;
					layer.Sprites[Key(fileName, fileName2, spriteFile.Name)] = spriteFile;
					layer.Collections.Add(fileName);
					pack.Bytes += spriteFile.Len;
				}
			}
		}
	}

	private static void ScanT2D(string root, StitchLayer layer, StitchPack pack)
	{
		List<string> list = new List<string>(SafeDirs(root));
		list.Sort(StringComparer.OrdinalIgnoreCase);
		foreach (string item in list)
		{
			string fileName = Path.GetFileName(item);
			AddT2DFiles(item, string.Equals(fileName, "_standalone", StringComparison.OrdinalIgnoreCase) ? null : fileName, layer, pack);
		}
		AddT2DFiles(root, null, layer, pack);
	}

	private static void AddT2DFiles(string dir, string atlas, StitchLayer layer, StitchPack pack)
	{
		List<FileRec> list = FileLister.List(dir, ".png");
		list.Sort((FileRec a, FileRec b) => StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path));
		foreach (FileRec item in list)
		{
			T2DFile t2DFile = new T2DFile();
			t2DFile.Path = item.Path;
			t2DFile.Name = T2DNames.ParseSizeTags(Path.GetFileNameWithoutExtension(item.Path), out t2DFile.Scale, out t2DFile.Enforced);
			if (!string.IsNullOrEmpty(t2DFile.Name))
			{
				t2DFile.Key = ((atlas != null) ? (atlas + "/" + t2DFile.Name) : t2DFile.Name);
				t2DFile.Len = item.Len;
				t2DFile.Ticks = item.Ticks;
				if (!layer.T2D.ContainsKey(t2DFile.Key))
				{
					layer.T2D[t2DFile.Key] = t2DFile;
					layer.T2DFiles++;
					pack.Bytes += t2DFile.Len;
				}
			}
		}
	}

	private static int CountFiles(string dir, string pattern)
	{
		try
		{
			return Directory.GetFiles(dir, pattern, SearchOption.AllDirectories).Length;
		}
		catch (Exception)
		{
			return 0;
		}
	}

	private static void CountExtras(StitchPack pack, string dir)
	{
		foreach (StitchLayer layer in pack.Layers)
		{
			string path = Path.Combine(layer.Dir, "Sounds");
			if (Directory.Exists(path))
			{
				string[] array;
				try
				{
					array = Directory.GetFiles(path, "*.*", SearchOption.AllDirectories);
				}
				catch (Exception)
				{
					array = new string[0];
				}
				Array.Sort(array, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
				string[] array2 = array;
				foreach (string text in array2)
				{
					string text2 = Path.GetExtension(text).ToLowerInvariant();
					if (!(text2 != ".wav") || !(text2 != ".ogg") || !(text2 != ".mp3") || !(text2 != ".aiff") || !(text2 != ".aif"))
					{
						string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text);
						if (!layer.Sounds.ContainsKey(fileNameWithoutExtension))
						{
							layer.Sounds[fileNameWithoutExtension] = text;
							pack.SoundFiles++;
						}
					}
				}
			}
			if (Directory.Exists(Path.Combine(layer.Dir, "Recolor")) || Directory.Exists(Path.Combine(layer.Dir, "Recolour")))
			{
				pack.HasRecolor = true;
			}
			if (Directory.Exists(Path.Combine(layer.Dir, "Text")))
			{
				pack.HasText = true;
			}
		}
		if (Directory.Exists(Path.Combine(dir, "Text")))
		{
			pack.HasText = true;
		}
	}

	internal static SpriteFile NewSprite(string path, long len, long ticks)
	{
		SpriteFile spriteFile = new SpriteFile();
		spriteFile.Path = path;
		spriteFile.Len = len;
		spriteFile.Ticks = ticks;
		ParseName(Path.GetFileNameWithoutExtension(path), spriteFile);
		return spriteFile;
	}

	internal static SpriteFile ReadSprite(string path)
	{
		if (!FileLister.Stat(path, out var len, out var ticks))
		{
			return null;
		}
		SpriteFile spriteFile = NewSprite(path, len, ticks);
		if (!spriteFile.Readable)
		{
			return null;
		}
		return spriteFile;
	}

	internal static void ParseName(string stem, SpriteFile file)
	{
		file.Name = stem;
		file.Anchor = '\0';
		file.PivotX = (file.PivotY = -1);
		int num = stem.LastIndexOf('@');
		if (num <= 0 || num == stem.Length - 1)
		{
			return;
		}
		string text = stem.Substring(num + 1);
		if (text.Length == 1 && "tblrc".IndexOf(char.ToLowerInvariant(text[0])) >= 0)
		{
			file.Name = stem.Substring(0, num);
			file.Anchor = char.ToLowerInvariant(text[0]);
		}
		else if (text.Length > 3 && (text[0] == 'p' || text[0] == 'P'))
		{
			int num2 = text.IndexOf('_');
			if (num2 > 1 && int.TryParse(text.Substring(1, num2 - 1), out var result) && int.TryParse(text.Substring(num2 + 1), out var result2) && result >= 0 && result2 >= 0)
			{
				file.Name = stem.Substring(0, num);
				file.PivotX = result;
				file.PivotY = result2;
			}
		}
	}

	private static JObject ReadJson(string path, StitchPack pack)
	{
		if (!File.Exists(path))
		{
			return null;
		}
		try
		{
			string text = File.ReadAllText(path);
			if (text.Length > 0 && text[0] == '\ufeff')
			{
				text = text.Substring(1);
			}
			return JObject.Parse(text);
		}
		catch (Exception ex)
		{
			pack.Problems.Add(Path.GetFileName(path) + ": " + ex.Message);
			return null;
		}
	}

	private static string Str(JObject json, string key)
	{
		JToken jToken = json[key];
		if (jToken == null || jToken.Type != JTokenType.String)
		{
			return "";
		}
		return (string?)jToken;
	}

	private static void LoadState()
	{
		if (stateLoaded)
		{
			return;
		}
		stateLoaded = true;
		enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			if (StateFile.Length <= 0 || !File.Exists(StateFile))
			{
				return;
			}
			string[] array = File.ReadAllLines(StateFile);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.Length > 0)
				{
					enabled.Add(text);
				}
			}
		}
		catch (Exception ex)
		{
			LogSink("не прочитан список включённых Stitchwork-паков: " + ex.Message);
		}
	}

	private static string SaveState()
	{
		try
		{
			if (StateFile.Length == 0)
			{
				return null;
			}
			string directoryName = Path.GetDirectoryName(StateFile);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			List<string> list = new List<string>(enabled);
			list.Sort(StringComparer.OrdinalIgnoreCase);
			File.WriteAllLines(StateFile, list.ToArray());
			return null;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	internal static string SetEnabled(StitchPack pack, bool on)
	{
		LoadState();
		if (on)
		{
			enabled.Add(pack.Name);
		}
		else
		{
			enabled.Remove(pack.Name);
		}
		pack.Enabled = on;
		Version++;
		PushSheets();
		return SaveState();
	}

	internal static string DisableAll()
	{
		LoadState();
		enabled.Clear();
		foreach (StitchPack pack in Packs)
		{
			pack.Enabled = false;
		}
		Version++;
		PushSheets();
		return SaveState();
	}

	internal static string State(CondCtx ctx)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(Version).Append(';');
		foreach (StitchPack pack in Packs)
		{
			if (pack.Enabled)
			{
				ctx.Named = pack.Named;
				stringBuilder.Append(pack.Name).Append(':').Append(pack.ActiveSignature(ctx, out var _))
					.Append(';');
			}
		}
		return stringBuilder.ToString();
	}

	internal static Dictionary<string, Wanted> BuildWanted(CondCtx ctx)
	{
		Dictionary<string, Wanted> dictionary = new Dictionary<string, Wanted>(StringComparer.OrdinalIgnoreCase);
		foreach (StitchPack pack in Packs)
		{
			if (!pack.Enabled)
			{
				continue;
			}
			ctx.Named = pack.Named;
			pack.ActiveSignature(ctx, out var active);
			foreach (KeyValuePair<string, SpriteFile> item in pack.Effective(active))
			{
				SpriteFile value = item.Value;
				if (!dictionary.TryGetValue(value.Collection, out var value2))
				{
					value2 = new Wanted();
					value2.Collection = value.Collection;
					dictionary[value.Collection] = value2;
				}
				value2.Files[(value.Atlas + "|" + value.Name).ToLowerInvariant()] = value;
			}
		}
		foreach (Wanted value3 in dictionary.Values)
		{
			value3.Seal();
		}
		return dictionary;
	}

	internal static T2DWanted BuildWantedT2D(CondCtx ctx)
	{
		T2DWanted t2DWanted = new T2DWanted();
		foreach (StitchLayer item in ActiveLayersBottomUp(ctx))
		{
			foreach (T2DFile value in item.T2D.Values)
			{
				t2DWanted.Add(value);
			}
		}
		return t2DWanted;
	}

	internal static Dictionary<string, string> BuildWantedSounds(CondCtx ctx)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (StitchLayer item in ActiveLayersBottomUp(ctx))
		{
			foreach (KeyValuePair<string, string> sound in item.Sounds)
			{
				dictionary[sound.Key] = sound.Value;
			}
		}
		return dictionary;
	}

	internal static SceneColors BuildSceneColors(CondCtx ctx, string scene)
	{
		SceneColors sceneColors = new SceneColors();
		if (string.IsNullOrEmpty(scene))
		{
			return sceneColors;
		}
		foreach (StitchLayer item in ActiveLayersBottomUp(ctx))
		{
			string[] array = new string[2] { "Recolor", "Recolour" };
			foreach (string path in array)
			{
				StitchRecolor.LoadFile(Path.Combine(Path.Combine(item.Dir, path), scene + ".txt"), sceneColors);
			}
		}
		return sceneColors;
	}

	internal static List<string> TextDirs(CondCtx ctx)
	{
		List<string> list = new List<string>();
		foreach (StitchLayer item in ActiveLayersBottomUp(ctx))
		{
			string text = Path.Combine(item.Dir, "Text");
			if (Directory.Exists(text))
			{
				list.Add(text);
			}
		}
		return list;
	}

	internal static List<StitchLayer> ActiveLayersBottomUp(CondCtx ctx)
	{
		List<StitchLayer> list = new List<StitchLayer>();
		foreach (StitchPack pack in Packs)
		{
			if (pack.Enabled)
			{
				ctx.Named = pack.Named;
				pack.ActiveSignature(ctx, out var active);
				for (int num = active.Count - 1; num >= 0; num--)
				{
					list.Add(active[num]);
				}
			}
		}
		return list;
	}

	internal static bool Shares(StitchPack pack, IEnumerable<string> collections)
	{
		foreach (string collection in collections)
		{
			if (pack.Collections.Contains(collection))
			{
				return true;
			}
		}
		return false;
	}
}
