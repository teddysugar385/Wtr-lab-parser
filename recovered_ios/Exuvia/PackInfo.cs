using System;
using System.Collections.Generic;

namespace Exuvia;

internal sealed class PackInfo
{
	internal string Name;

	internal string Dir;

	internal bool Enabled;

	internal Dictionary<string, Dictionary<string, string>> Files = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

	internal int FileCount;

	internal long Bytes;

	internal int Texture2DCount;

	internal string Texture2DDir;

	internal readonly List<string> ExtraTexture2DDirs = new List<string>();

	internal readonly List<string> VideoDirs = new List<string>();

	internal int CollectionCount => Files.Count;

	internal List<string> CollectionNames()
	{
		List<string> list = new List<string>(Files.Keys);
		list.Sort(StringComparer.OrdinalIgnoreCase);
		return list;
	}
}
