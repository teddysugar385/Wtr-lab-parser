using System.Collections.Generic;

namespace Exuvia;

internal sealed class CondAny : CondNode
{
	internal readonly List<CondNode> Items = new List<CondNode>();

	internal override bool Eval(CondCtx ctx, int depth)
	{
		foreach (CondNode item in Items)
		{
			if (item.Eval(ctx, depth))
			{
				return true;
			}
		}
		return false;
	}
}
