using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Enumeration;
using System.Runtime.CompilerServices;

namespace Exuvia;

internal static class FileLister
{
	private static bool slowOnly;

	internal static int SingleStats;

	internal static List<FileRec> List(string dir, string ext)
	{
		if (!slowOnly)
		{
			try
			{
				return Fast(dir, ext);
			}
			catch (IOException)
			{
				return new List<FileRec>();
			}
			catch (UnauthorizedAccessException)
			{
				return new List<FileRec>();
			}
			catch (Exception)
			{
				slowOnly = true;
			}
		}
		return Slow(dir, ext);
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static List<FileRec> Fast(string dir, string ext)
	{
		EnumerationOptions enumerationOptions = new EnumerationOptions();
		enumerationOptions.RecurseSubdirectories = false;
		enumerationOptions.IgnoreInaccessible = true;
		enumerationOptions.AttributesToSkip = (FileAttributes)0;
		FileSystemEnumerable<FileRec> obj = new FileSystemEnumerable<FileRec>(dir, ToRec, enumerationOptions)
		{
			ShouldIncludePredicate = IsFile
		};
		List<FileRec> list = new List<FileRec>();
		foreach (FileRec item in obj)
		{
			if (ext == null || item.Path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
			{
				list.Add(item);
			}
		}
		return list;
	}

	private static FileRec ToRec(ref FileSystemEntry entry)
	{
		FileRec result = default(FileRec);
		result.Path = entry.ToFullPath();
		result.Len = entry.Length;
		result.Ticks = entry.LastWriteTimeUtc.UtcTicks;
		return result;
	}

	private static bool IsFile(ref FileSystemEntry entry)
	{
		return !entry.IsDirectory;
	}

	private static List<FileRec> Slow(string dir, string ext)
	{
		List<FileRec> list = new List<FileRec>();
		string[] files;
		try
		{
			files = Directory.GetFiles(dir, (ext != null) ? ("*" + ext) : "*");
		}
		catch (Exception)
		{
			return list;
		}
		string[] array = files;
		FileRec item = default(FileRec);
		foreach (string text in array)
		{
			if (ext == null || text.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
			{
				item.Path = text;
				try
				{
					FileInfo fileInfo = new FileInfo(text);
					item.Len = fileInfo.Length;
					item.Ticks = fileInfo.LastWriteTimeUtc.Ticks;
					SingleStats++;
				}
				catch (Exception)
				{
					continue;
				}
				list.Add(item);
			}
		}
		return list;
	}

	internal static bool Stat(string path, out long len, out long ticks)
	{
		len = 0L;
		ticks = 0L;
		try
		{
			FileInfo fileInfo = new FileInfo(path);
			if (!fileInfo.Exists)
			{
				return false;
			}
			len = fileInfo.Length;
			ticks = fileInfo.LastWriteTimeUtc.Ticks;
			SingleStats++;
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}
}
