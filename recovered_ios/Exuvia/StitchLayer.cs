using System;
using System.Collections.Generic;

namespace Exuvia;

internal sealed class StitchLayer
{
	internal string Name = "";

	internal CondNode When;

	internal string WhenText = "";

	internal string Dir;

	internal readonly Dictionary<string, SpriteFile> Sprites = new Dictionary<string, SpriteFile>(StringComparer.OrdinalIgnoreCase);

	internal readonly HashSet<string> Collections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	internal readonly Dictionary<string, T2DFile> T2D = new Dictionary<string, T2DFile>(StringComparer.OrdinalIgnoreCase);

	internal readonly Dictionary<string, string> Sounds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	internal int T2DFiles;

	internal int Index;
}
