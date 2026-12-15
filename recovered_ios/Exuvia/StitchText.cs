using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Exuvia;

internal static class StitchText
{
	internal static Dictionary<string, string> ParseSheet(string path)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		if (!File.Exists(path))
		{
			return dictionary;
		}
		string[] array = File.ReadAllLines(path);
		foreach (string text in array)
		{
			if (text.StartsWith("#") || text.Trim().Length == 0)
			{
				continue;
			}
			int num = text.IndexOf(':');
			if (num >= 0)
			{
				string text2 = text.Substring(0, num).Trim().TrimStart('\ufeff');
				if (text2.Length != 0)
				{
					dictionary[text2] = Unquote(text.Substring(num + 1));
				}
			}
		}
		return dictionary;
	}

	internal static string Unquote(string raw)
	{
		string text = raw.Trim();
		int num = text.LastIndexOf('"');
		if (text.Length == 0 || text[0] != '"' || num <= 0)
		{
			return text.Trim('"').Replace("\\\"", "\"");
		}
		StringBuilder stringBuilder = new StringBuilder(num);
		for (int i = 1; i < num; i++)
		{
			char c = text[i];
			if (c == '\\' && i + 1 < num && (text[i + 1] == '\\' || text[i + 1] == '"'))
			{
				c = text[++i];
			}
			stringBuilder.Append(c);
		}
		return stringBuilder.ToString();
	}
}
