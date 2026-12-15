using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using UnityEngine;

namespace Exuvia;

internal static class SkinDump
{
	private sealed class Item
	{
		internal string Collection;

		internal string Atlas;

		internal string Name;

		internal P2[] Uv;

		internal int Flip;
	}

	private sealed class Sheet
	{
		internal Texture Texture;

		internal readonly List<Item> Items = new List<Item>();
	}

	private static readonly Queue<Sheet> queue = new Queue<Sheet>();

	private static int running;

	private static int written;

	private static int empty;

	private static int failed;

	private static int total;

	private static string root = "";

	private static string lastError = "";

	private static Stopwatch clock;

	internal static string Status = "";

	internal static bool Busy
	{
		get
		{
			if (queue.Count <= 0)
			{
				return running > 0;
			}
			return true;
		}
	}

	internal static string About()
	{
		return L.T("Выгрузить кадры Хорнет в папку Skins, чтобы перерисовать их и сделать свой скин.", "Export Hornet's frames into the Skins folder, to repaint them and make your own skin.");
	}

	internal static void Begin()
	{
		if (Busy)
		{
			return;
		}
		HeroController silentInstance = HeroController.SilentInstance;
		if ((UnityEngine.Object)(object)silentInstance == null)
		{
			Status = L.T("Сначала загрузи сохранение: кадры берутся с Хорнет в игре.", "Load a save first: the frames are taken from Hornet in the game.");
			return;
		}
		if (string.IsNullOrEmpty(Installer.SkinsDir))
		{
			Status = L.T("Не найдена папка Skins.", "The Skins folder was not found.");
			return;
		}
		try
		{
			List<tk2dSpriteCollectionData> list = HeroCollections(((Component)(object)silentInstance).gameObject);
			Dictionary<int, Sheet> dictionary = new Dictionary<int, Sheet>();
			total = 0;
			foreach (tk2dSpriteCollectionData item in list)
			{
				AddCollection(item, dictionary);
			}
			if (total == 0)
			{
				Status = L.T("Не нашёл кадров Хорнет.", "No Hornet frames found.");
				return;
			}
			root = FreeFolder(Path.Combine(Installer.SkinsDir, "_Hornet template"));
			Directory.CreateDirectory(Path.Combine(Path.Combine(root, "Exuvia"), "Sprites"));
			WriteReadme(root);
			written = (empty = (failed = 0));
			lastError = "";
			clock = Stopwatch.StartNew();
			foreach (Sheet value in dictionary.Values)
			{
				queue.Enqueue(value);
			}
			Status = Progress();
			Plugin.Log.LogInfo("Exuvia: заготовка скина: коллекций " + list.Count + ", кадров " + total + ", атласов " + dictionary.Count + " -> " + root);
		}
		catch (Exception ex)
		{
			queue.Clear();
			Status = L.T("Не вышло: ", "Failed: ") + ex.Message;
			Plugin.Log.LogWarning("Exuvia: заготовка скина не вышла: " + ex);
		}
	}

	private static List<tk2dSpriteCollectionData> HeroCollections(GameObject hero)
	{
		List<tk2dSpriteCollectionData> list = new List<tk2dSpriteCollectionData>();
		HashSet<int> hashSet = new HashSet<int>();
		tk2dSpriteAnimator[] componentsInChildren = hero.GetComponentsInChildren<tk2dSpriteAnimator>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			tk2dSpriteAnimation library = componentsInChildren[i].Library;
			if ((UnityEngine.Object)(object)library == null || library.clips == null)
			{
				continue;
			}
			tk2dSpriteAnimationClip[] clips = library.clips;
			foreach (tk2dSpriteAnimationClip val in clips)
			{
				if (val == null || val.frames == null)
				{
					continue;
				}
				tk2dSpriteAnimationFrame[] frames = val.frames;
				foreach (tk2dSpriteAnimationFrame val2 in frames)
				{
					if (val2 != null && (UnityEngine.Object)(object)val2.spriteCollection != null && hashSet.Add(((UnityEngine.Object)(object)val2.spriteCollection).GetInstanceID()))
					{
						list.Add(val2.spriteCollection);
					}
				}
			}
		}
		tk2dBaseSprite[] componentsInChildren2 = hero.GetComponentsInChildren<tk2dBaseSprite>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			tk2dSpriteCollectionData collection = componentsInChildren2[i].Collection;
			if ((UnityEngine.Object)(object)collection != null && hashSet.Add(((UnityEngine.Object)(object)collection).GetInstanceID()))
			{
				list.Add(collection);
			}
		}
		return list;
	}

	private static void AddCollection(tk2dSpriteCollectionData coll, Dictionary<int, Sheet> sheets)
	{
		tk2dSpriteDefinition[] spriteDefinitions = coll.spriteDefinitions;
		if (spriteDefinitions == null)
		{
			return;
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		tk2dSpriteDefinition[] array = spriteDefinitions;
		foreach (tk2dSpriteDefinition val in array)
		{
			if (val == null || string.IsNullOrEmpty(val.name))
			{
				continue;
			}
			SpriteEngine.OriginalOf(val, out var uvs, out var flipped, out var material);
			if (uvs == null || uvs.Length != 4 || material == null)
			{
				continue;
			}
			Texture texture = Engine.NativeOf(material);
			if (texture == null)
			{
				continue;
			}
			string text = FirstWord(((val.material != null) ? val.material : material).name).ToLowerInvariant();
			if (hashSet.Add(text + "|" + val.name))
			{
				Item item = new Item();
				item.Collection = ((UnityEngine.Object)(object)coll).name;
				item.Atlas = text;
				item.Name = val.name;
				item.Uv = new P2[4];
				for (int j = 0; j < 4; j++)
				{
					item.Uv[j] = new P2(uvs[j].x, uvs[j].y);
				}
				item.Flip = (((int)flipped == 1) ? 1 : (((int)flipped == 2) ? 2 : 0));
				if (!sheets.TryGetValue(texture.GetInstanceID(), out var value))
				{
					value = new Sheet();
					value.Texture = texture;
					sheets[texture.GetInstanceID()] = value;
				}
				value.Items.Add(item);
				total++;
			}
		}
	}

	internal static void Tick()
	{
		if (!Busy)
		{
			return;
		}
		if (queue.Count > 0 && running < 2)
		{
			Sheet sheet = queue.Dequeue();
			byte[] pixels = null;
			int w;
			int h;
			try
			{
				pixels = ReadBack(sheet.Texture, out w, out h);
			}
			catch (Exception ex)
			{
				w = (h = 0);
				lastError = ex.Message;
			}
			if (pixels == null)
			{
				Interlocked.Add(ref failed, sheet.Items.Count);
			}
			else
			{
				Interlocked.Increment(ref running);
				int tw = w;
				int th = h;
				Thread thread = new Thread((ThreadStart)delegate
				{
					Work(sheet, pixels, tw, th);
				});
				thread.IsBackground = true;
				thread.Name = "Exuvia dump";
				thread.Start();
			}
		}
		Status = Progress();
		if (!Busy)
		{
			Finish();
		}
	}

	private static void Work(Sheet sheet, byte[] atlas, int texW, int texH)
	{
		try
		{
			string path = Path.Combine(Path.Combine(root, "Exuvia"), "Sprites");
			foreach (Item item in sheet.Items)
			{
				try
				{
					int w;
					int h;
					byte[] array = SpriteGeometry.Cut(atlas, texW, texH, item.Uv, item.Flip, out w, out h);
					if (array == null)
					{
						Interlocked.Increment(ref empty);
						continue;
					}
					string text = Path.Combine(Path.Combine(path, Safe(item.Collection)), Safe(item.Atlas));
					Directory.CreateDirectory(text);
					File.WriteAllBytes(Path.Combine(text, Safe(item.Name) + ".png"), Png.Encode(array, w, h, bottomUp: true));
					Interlocked.Increment(ref written);
				}
				catch (Exception ex)
				{
					lastError = ex.Message;
					Interlocked.Increment(ref failed);
				}
			}
		}
		finally
		{
			Interlocked.Decrement(ref running);
		}
	}

	private static byte[] ReadBack(Texture texture, out int w, out int h)
	{
		w = texture.width;
		h = texture.height;
		bool flag = true;
		Texture2D texture2D = texture as Texture2D;
		if (texture2D != null)
		{
			flag = texture2D.isDataSRGB;
		}
		RenderTexture temporary = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, (!flag) ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
		RenderTexture active = RenderTexture.active;
		Texture2D texture2D2 = null;
		try
		{
			Graphics.Blit(texture, temporary);
			RenderTexture.active = temporary;
			texture2D2 = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, !flag);
			texture2D2.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, recalculateMipMaps: false);
			return texture2D2.GetRawTextureData();
		}
		finally
		{
			RenderTexture.active = active;
			RenderTexture.ReleaseTemporary(temporary);
			if (texture2D2 != null)
			{
				UnityEngine.Object.Destroy(texture2D2);
			}
		}
	}

	private static void Finish()
	{
		if (clock != null)
		{
			clock.Stop();
			string text = L.T("Заготовка готова: ", "Template ready: ") + written + L.T(" кадров в папке ", " frames in the folder ") + "Skins\\" + Path.GetFileName(root) + L.T(". Перерисуй нужные, убери «_» в начале имени папки — и скин появится здесь.", ". Repaint the ones you want, remove the \"_\" at the start of the folder name, and the skin will show up here.");
			if (failed > 0)
			{
				text = text + L.T(" Не вышло: ", " Failed: ") + failed + ".";
			}
			Status = text;
			Plugin.Log.LogInfo("Exuvia: заготовка скина готова за " + clock.ElapsedMilliseconds + " мс: кадров " + written + ", пустых " + empty + ", не вышло " + failed + ((lastError.Length > 0) ? (" (" + lastError + ")") : "") + " -> " + root);
			clock = null;
		}
	}

	private static string Progress()
	{
		int num = written + empty + failed;
		return L.T("Делаю заготовку скина: ", "Making a skin template: ") + num + " / " + total;
	}

	private static string FreeFolder(string basePath)
	{
		if (!Directory.Exists(basePath))
		{
			return basePath;
		}
		int num = 2;
		string text;
		while (true)
		{
			text = basePath + " " + num;
			if (!Directory.Exists(text))
			{
				break;
			}
			num++;
		}
		return text;
	}

	private static string Safe(string name)
	{
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		char[] array = name.ToCharArray();
		for (int i = 0; i < array.Length; i++)
		{
			if (Array.IndexOf(invalidFileNameChars, array[i]) >= 0)
			{
				array[i] = '_';
			}
		}
		string text = new string(array).Trim();
		if (text.Length <= 0)
		{
			return "_";
		}
		return text;
	}

	private static string FirstWord(string s)
	{
		if (string.IsNullOrEmpty(s))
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

	private static void WriteReadme(string dir)
	{
		string contents = "Exuvia skin template / заготовка скина Exuvia\r\n\r\nEN\r\n1. Exuvia\\Sprites\\<collection>\\<atlas>\\ holds Hornet's frames as they look in the game.\r\n   The main body is the \"Knight\" collection.\r\n2. Repaint the frames you want in any image editor. Keep the file names.\r\n   A picture may be bigger than the original frame; it grows from the bottom centre.\r\n   Frames you did not change can be deleted: the game shows its own for them.\r\n3. Rename this folder: remove the \"_\" at the start (and give it your skin's name).\r\n   The skin appears in the Exuvia menu.\r\n4. To share the skin, zip this folder.\r\n\r\nRU\r\n1. В Exuvia\\Sprites\\<коллекция>\\<атлас>\\ лежат кадры Хорнет в том виде, в каком они в игре.\r\n   Основное тело — коллекция «Knight».\r\n2. Перерисуй нужные кадры в любом редакторе. Имена файлов не меняй.\r\n   Картинка может быть больше родного кадра: она растёт от середины снизу.\r\n   Кадры, которые ты не менял, можно удалить — для них игра покажет свои.\r\n3. Переименуй эту папку: убери «_» в начале (и дай имя своего скина).\r\n   Скин появится в меню Exuvia.\r\n4. Чтобы поделиться скином, упакуй эту папку в zip.\r\n";
		File.WriteAllText(Path.Combine(dir, "README.txt"), contents);
	}
}
