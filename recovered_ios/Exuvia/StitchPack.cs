using System;
using System.Collections.Generic;
using System.Text;

namespace Exuvia;

internal sealed class StitchPack
{
	internal string Name;

	internal string Author = "";

	internal string Description = "";

	internal string Dir;

	internal bool Enabled;

	internal readonly List<StitchLayer> Layers = new List<StitchLayer>();

	internal readonly Dictionary<string, CondNode> Named = new Dictionary<string, CondNode>(StringComparer.OrdinalIgnoreCase);

	internal readonly HashSet<string> Collections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	internal int SpriteCount;

	internal int T2DFiles;

	internal int SoundFiles;

	internal bool HasText;

	internal bool HasRecolor;

	internal long Bytes;

	internal List<string> Problems = new List<string>();

	internal PackInfo Sheets;

	internal bool Own;

	internal int SheetCount
	{
		get
		{
			if (Sheets == null)
			{
				return 0;
			}
			return Sheets.FileCount;
		}
	}

	internal int WholeTextures
	{
		get
		{
			if (Sheets == null)
			{
				return 0;
			}
			return Sheets.Texture2DCount;
		}
	}

	internal int VideoDirs
	{
		get
		{
			if (Sheets == null)
			{
				return 0;
			}
			return Sheets.VideoDirs.Count;
		}
	}

	internal string ActiveSignature(CondCtx ctx, out List<StitchLayer> active)
	{
		active = new List<StitchLayer>();
		StringBuilder stringBuilder = new StringBuilder();
		foreach (StitchLayer layer in Layers)
		{
			if (layer.When == null || layer.When.Eval(ctx, 0))
			{
				active.Add(layer);
				stringBuilder.Append(layer.Index).Append(',');
			}
		}
		return stringBuilder.ToString();
	}

	internal Dictionary<string, SpriteFile> Effective(List<StitchLayer> active)
	{
		Dictionary<string, SpriteFile> dictionary = new Dictionary<string, SpriteFile>(StringComparer.OrdinalIgnoreCase);
		for (int num = active.Count - 1; num >= 0; num--)
		{
			foreach (KeyValuePair<string, SpriteFile> sprite in active[num].Sprites)
			{
				dictionary[sprite.Key] = sprite.Value;
			}
		}
		return dictionary;
	}
}
