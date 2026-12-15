using System;
using System.Collections.Generic;

namespace Exuvia;

internal sealed class CondLeaf : CondNode
{
	internal CondKind Kind;

	internal readonly List<string> Values = new List<string>();

	internal override bool Eval(CondCtx ctx, int depth)
	{
		foreach (string value in Values)
		{
			switch (Kind)
			{
			case CondKind.Crest:
				if (string.Equals(ctx.Crest, value, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				break;
			case CondKind.Scene:
				if (string.Equals(ctx.Scene, value, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				break;
			case CondKind.SceneContains:
				if (ctx.Scene != null && ctx.Scene.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
				break;
			case CondKind.PackActive:
				if (ctx.PackActive != null && ctx.PackActive(value))
				{
					return true;
				}
				break;
			}
		}
		return false;
	}
}
