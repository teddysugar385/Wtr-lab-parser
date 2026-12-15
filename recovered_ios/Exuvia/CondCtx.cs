using System;
using System.Collections.Generic;

namespace Exuvia;

internal sealed class CondCtx
{
	internal string Crest = "";

	internal string Scene = "";

	internal Func<string, bool> PackActive;

	internal Dictionary<string, CondNode> Named;

	internal List<string> Unknown = new List<string>();
}
