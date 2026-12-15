using System.Collections.Generic;

namespace Exuvia;

internal sealed class CondAll : CondNode
{
	internal readonly List<CondNode> Items = new List<CondNode>();

	internal override bool Eval(CondCtx ctx, int depth)
	{
		foreach (CondNode item in Items)
		{
			if (!item.Eval(ctx, depth))
			{
				return false;
			}
		}
		return true;
	}
}
