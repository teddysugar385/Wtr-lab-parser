using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Exuvia;

internal static class HotReload
{
	private const float QuietSeconds = 0.8f;

	private const float PollSeconds = 3f;

	private const int PollEntryLimit = 4096;

	private static FileSystemWatcher watcher;

	private static bool polling;

	private static float nextPoll;

	private static string snapshot;

	private static volatile bool pollBusy;

	private static volatile string pollPending;

	private static string root = "";

	private static volatile bool dirty;

	private static long lastEvent;

	private static int reloads;

	internal static void Start(string skinsDir)
	{
		Stop();
		if (string.IsNullOrEmpty(skinsDir) || !Directory.Exists(skinsDir))
		{
			return;
		}
		root = Path.GetFullPath(skinsDir).TrimEnd('\\', '/');
		if (Plugin.Mobile)
		{
			// [patch] iOS: FileSystemWatcher is unreliable on mobile Mono runtimes - poll the folder instead.
			// [iOS r7] the snapshot is built on a background thread (no disk scans on the main thread)
			polling = true;
			snapshot = null;
			nextPoll = 0f;
			pollBusy = false;
			pollPending = null;
			Plugin.Log.LogInfo("Exuvia [mobile]: watching the Skins folder every 5 s in the background (no main-thread disk scans)");
			return;
		}
		try
		{
			watcher = new FileSystemWatcher(root);
			watcher.IncludeSubdirectories = true;
			watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite;
			watcher.InternalBufferSize = 65536;
			watcher.Changed += OnEvent;
			watcher.Created += OnEvent;
			watcher.Deleted += OnEvent;
			watcher.Renamed += OnRenamed;
			watcher.Error += delegate
			{
				Touch();
			};
			watcher.EnableRaisingEvents = true;
			Plugin.Log.LogInfo("Exuvia: слежу за папкой Skins — изменения в скинах подхватываются на лету");
		}
		catch (Exception ex)
		{
			watcher = null;
			// [patch] fall back to polling instead of giving up hot reload entirely.
			polling = true;
			snapshot = null;
			nextPoll = 0f;
			pollBusy = false;
			pollPending = null;
			Plugin.Log.LogWarning("Exuvia: слежка за папкой Skins не запустилась (" + ex.Message + ") — включил проверку папки раз в несколько секунд");
		}
	}

	internal static void Stop()
	{
		if (watcher != null)
		{
			try
			{
				watcher.EnableRaisingEvents = false;
				watcher.Dispose();
			}
			catch (Exception)
			{
			}
			watcher = null;
		}
		polling = false;
		snapshot = null;
		nextPoll = 0f;
	}

	private static void OnEvent(object sender, FileSystemEventArgs e)
	{
		if (Matters(e.FullPath))
		{
			Touch();
		}
	}

	private static void OnRenamed(object sender, RenamedEventArgs e)
	{
		if (Matters(e.FullPath) || Matters(e.OldFullPath))
		{
			Touch();
		}
	}

	private static void Touch()
	{
		lastEvent = DateTime.UtcNow.Ticks;
		dirty = true;
	}

	private static bool Matters(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return false;
		}
		string text = ((path.Length > root.Length) ? path.Substring(root.Length).TrimStart('\\', '/') : "");
		if (text.Length == 0)
		{
			return false;
		}
		int num = text.IndexOfAny(new char[2] { '\\', '/' });
		if (((num >= 0) ? text.Substring(0, num) : text).StartsWith("_"))
		{
			return false;
		}
		if (num < 0 && File.Exists(path))
		{
			return false;
		}
		string text2 = Path.GetExtension(path).ToLowerInvariant();
		if (text2 == ".tmp" || text2.EndsWith("~"))
		{
			return false;
		}
		return true;
	}

	internal static void Tick()
	{
		if (polling)
		{
			// [iOS r7] the folder snapshot runs on a background thread; the main
			// thread only collects its result and compares it
			if (pollPending != null)
			{
				string text = pollPending;
				pollPending = null;
				if (snapshot == null)
				{
					snapshot = text;
				}
				else if (text != snapshot)
				{
					snapshot = text;
					Touch();
				}
			}
			if (!pollBusy && Time.realtimeSinceStartup >= nextPoll)
			{
				nextPoll = Time.realtimeSinceStartup + (Plugin.Mobile ? 5f : 3f);
				pollBusy = true;
				string rootCopy = root;
				Thread thread = new Thread((ThreadStart)delegate
				{
					string text2 = "";
					try
					{
						text2 = SnapshotOf(rootCopy);
					}
					catch (Exception)
					{
					}
					pollPending = text2;
					pollBusy = false;
				});
				thread.IsBackground = true;
				thread.Name = "Exuvia watch";
				thread.Start();
			}
		}
		if (!dirty || (double)(DateTime.UtcNow.Ticks - lastEvent) / 10000000.0 < 0.800000011920929)
		{
			return;
		}
		dirty = false;
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			PackStore.Scan();
			StitchStore.Scan();
			Preview.Forget();
			Engine.Request();
			SpriteEngine.Request();
			T2DEngine.Request();
			RecolorEngine.Request();
			reloads++;
			Plugin.Log.LogInfo("Exuvia: файлы скинов изменились — перечитал за " + stopwatch.ElapsedMilliseconds + " мс (перезагрузок за запуск: " + reloads + ")");
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("Exuvia: перечитать скины на лету не вышло: " + ex.Message);
		}
	}

	// [patch] iOS: snapshot of the skins folder used by the polling fallback.
	private static string SnapshotOf(string rootDir)
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder(8192);
			int entries = 0;
			AppendDir(stringBuilder, rootDir, 0, ref entries);
			return stringBuilder.ToString();
		}
		catch (Exception)
		{
			return "";
		}
	}

	private static void AppendDir(StringBuilder sb, string dir, int depth, ref int entries)
	{
		if (depth > 2 || entries >= PollEntryLimit)
		{
			return;
		}
		string[] directories = Directory.GetDirectories(dir);
		foreach (string text in directories)
		{
			if (entries >= PollEntryLimit)
			{
				return;
			}
			string fileName = Path.GetFileName(text);
			if (fileName.StartsWith("_"))
			{
				continue;
			}
			entries++;
			sb.Append(fileName).Append('|').Append(Directory.GetLastWriteTimeUtc(text).Ticks).Append(';');
			AppendDir(sb, text, depth + 1, ref entries);
		}
		string[] files = Directory.GetFiles(dir);
		foreach (string text2 in files)
		{
			string fileName2 = Path.GetFileName(text2);
			string text3 = Path.GetExtension(fileName2).ToLowerInvariant();
			if (fileName2.StartsWith(".") || text3 == ".tmp" || text3.EndsWith("~"))
			{
				continue;
			}
			FileInfo fileInfo = new FileInfo(text2);
			entries++;
			sb.Append(fileName2).Append('|').Append(fileInfo.Length).Append('|').Append(fileInfo.LastWriteTimeUtc.Ticks).Append(';');
		}
	}
}
