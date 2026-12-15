using System;
using System.Collections.Generic;

namespace Exuvia;

internal sealed class Wanted
{
	internal string Collection;

	internal readonly Dictionary<string, SpriteFile> Files = new Dictionary<string, SpriteFile>();

	internal string Signature = "";

	internal void Seal()
	{
		List<string> list = new List<string>(Files.Keys);
		list.Sort(StringComparer.Ordinal);
		ulong num = 1469598103934665603uL;
		foreach (string item in list)
		{
			SpriteFile spriteFile = Files[item];
			num = Mix(num, item);
			num = Mix(num, spriteFile.Path);
			num = (num ^ (ulong)spriteFile.Len) * 1099511628211L;
			num = (num ^ (ulong)spriteFile.Ticks) * 1099511628211L;
		}
		Signature = list.Count + ":" + num.ToString("x");
	}

	private static ulong Mix(ulong h, string s)
	{
		for (int i = 0; i < s.Length; i++)
		{
			h = (h ^ s[i]) * 1099511628211L;
		}
		return h;
	}
}
