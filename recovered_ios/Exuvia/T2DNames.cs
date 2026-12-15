using System;
using System.Globalization;

namespace Exuvia;

internal static class T2DNames
{
	internal static bool IsAtlas(string textureName)
	{
		if (textureName != null)
		{
			if (!textureName.Contains("-BC7-"))
			{
				return textureName.Contains("DXT5|BC3-");
			}
			return true;
		}
		return false;
	}

	internal static string Clean(string textureName)
	{
		if (textureName == null)
		{
			return "";
		}
		string text = null;
		if (textureName.Contains("-BC7-"))
		{
			text = "-BC7-";
		}
		else if (textureName.Contains("DXT5|BC3-"))
		{
			text = "DXT5|BC3-";
		}
		else if (textureName.Contains("DXT5_BC3-"))
		{
			text = "DXT5_BC3-";
		}
		if (text == null)
		{
			return textureName;
		}
		string text2 = textureName.Substring(textureName.IndexOf(text, StringComparison.Ordinal) + text.Length);
		int num = text2.LastIndexOf('-');
		if (num <= 0)
		{
			return text2;
		}
		return text2.Substring(0, num);
	}

	internal static string ParseSizeTags(string stem, out float scale, out bool enforced)
	{
		scale = 1f;
		enforced = false;
		if (string.IsNullOrEmpty(stem))
		{
			return stem;
		}
		if (stem.Length > 2 && stem.EndsWith("@e", StringComparison.OrdinalIgnoreCase))
		{
			enforced = true;
			return stem.Substring(0, stem.Length - 2);
		}
		int num = stem.LastIndexOf("@s", StringComparison.OrdinalIgnoreCase);
		if (num <= 0 || num + 2 >= stem.Length)
		{
			return stem;
		}
		if (!float.TryParse(stem.Substring(num + 2), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || result <= 0f)
		{
			return stem;
		}
		scale = Math.Max(0.1f, Math.Min(10f, result));
		enforced = true;
		return stem.Substring(0, num);
	}
}
