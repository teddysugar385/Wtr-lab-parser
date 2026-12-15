using System;
using System.Collections.Generic;

namespace Exuvia;

internal sealed class T2DWanted
{
	internal readonly Dictionary<string, T2DFile> ByKey = new Dictionary<string, T2DFile>(StringComparer.OrdinalIgnoreCase);

	internal readonly Dictionary<string, string> NameToKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	internal readonly HashSet<string> Ambiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	internal readonly HashSet<string> Folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	internal int Count => ByKey.Count;

	internal void Add(T2DFile file)
	{
		ByKey[file.Key] = file;
		int num = file.Key.IndexOf('/');
		if (num > 0)
		{
			Folders.Add(file.Key.Substring(0, num));
		}
		if (NameToKey.TryGetValue(file.Name, out var value))
		{
			if (!string.Equals(value, file.Key, StringComparison.OrdinalIgnoreCase) && value.IndexOf('/') >= 0 && file.Key.IndexOf('/') >= 0)
			{
				Ambiguous.Add(file.Name);
			}
		}
		else
		{
			NameToKey[file.Name] = file.Key;
		}
	}

	internal T2DFile Find(string textureName, string spriteName)
	{
		if (ByKey.Count == 0)
		{
			return null;
		}
		bool flag = T2DNames.IsAtlas(textureName);
		if (flag && ByKey.TryGetValue(T2DNames.Clean(textureName) + "/" + spriteName, out var value))
		{
			return value;
		}
		if (string.IsNullOrEmpty(spriteName))
		{
			return null;
		}
		if (!flag && !Ambiguous.Contains(spriteName) && NameToKey.TryGetValue(spriteName, out var value2) && ByKey.TryGetValue(value2, out value))
		{
			return value;
		}
		if (!ByKey.TryGetValue(spriteName, out value))
		{
			return null;
		}
		return value;
	}

	internal bool Touches(string textureName)
	{
		if (Folders.Count == 0 || string.IsNullOrEmpty(textureName))
		{
			return false;
		}
		return Folders.Contains(T2DNames.IsAtlas(textureName) ? T2DNames.Clean(textureName) : textureName);
	}
}
