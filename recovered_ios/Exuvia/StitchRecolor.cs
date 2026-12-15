using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Exuvia;

internal static class StitchRecolor
{
	internal static bool TryParseHex(string s, float[] c)
	{
		if (string.IsNullOrEmpty(s))
		{
			return false;
		}
		if (s[0] == '#')
		{
			s = s.Substring(1);
		}
		if (s.Length != 6 && s.Length != 8)
		{
			return false;
		}
		if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
		{
			return false;
		}
		if (s.Length == 6)
		{
			result = (result << 8) | 0xFFu;
		}
		c[0] = (float)((result >> 24) & 0xFFu) / 255f;
		c[1] = (float)((result >> 16) & 0xFFu) / 255f;
		c[2] = (float)((result >> 8) & 0xFFu) / 255f;
		c[3] = (float)(result & 0xFFu) / 255f;
		return true;
	}

	internal static bool TryParseRule(string line, out ColorRule rule)
	{
		rule = null;
		line = line.Trim();
		bool particle = false;
		if (line.StartsWith("particle:", StringComparison.OrdinalIgnoreCase))
		{
			particle = true;
			line = line.Substring(9).Trim();
		}
		int num = line.IndexOf("->", StringComparison.Ordinal);
		if (num < 0)
		{
			return false;
		}
		string s = line.Substring(0, num).Trim();
		string text = line.Substring(num + 2).Trim();
		ColorRule colorRule = new ColorRule
		{
			Particle = particle
		};
		int num2 = text.IndexOf(' ');
		if (num2 > 0)
		{
			if (float.TryParse(text.Substring(num2 + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				colorRule.Tol = Math.Max(0.001f, Math.Min(0.5f, result));
			}
			text = text.Substring(0, num2).Trim();
		}
		if (!TryParseHex(s, colorRule.Old) || !TryParseHex(text, colorRule.New))
		{
			return false;
		}
		rule = colorRule;
		return true;
	}

	internal static void LoadFile(string file, SceneColors into)
	{
		if (!File.Exists(file))
		{
			return;
		}
		string[] array = File.ReadAllLines(file);
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim().TrimStart('\ufeff');
			if (text.Length == 0)
			{
				continue;
			}
			if (text.StartsWith("group:", StringComparison.OrdinalIgnoreCase))
			{
				string text2 = text.Substring(6).Trim();
				if (text2.Length > 0 && !into.Groups.Contains(text2))
				{
					into.Groups.Add(text2);
				}
			}
			else if (text.StartsWith("ambient:", StringComparison.OrdinalIgnoreCase))
			{
				float[] array2 = new float[4];
				if (TryParseHex(text.Substring(8).Trim(), array2))
				{
					into.Ambient = array2;
				}
			}
			else
			{
				if (!TryParseRule(text, out var rule))
				{
					continue;
				}
				List<ColorRule> list = (rule.Particle ? into.Particle : into.Renderer);
				int num = -1;
				for (int j = 0; j < list.Count; j++)
				{
					if (Close(list[j].Old, rule.Old))
					{
						num = j;
						break;
					}
				}
				if (num >= 0)
				{
					list[num] = rule;
				}
				else
				{
					list.Add(rule);
				}
			}
		}
	}

	private static bool Close(float[] a, float[] b)
	{
		for (int i = 0; i < 4; i++)
		{
			if (Math.Abs(a[i] - b[i]) > 0.002f)
			{
				return false;
			}
		}
		return true;
	}
}
