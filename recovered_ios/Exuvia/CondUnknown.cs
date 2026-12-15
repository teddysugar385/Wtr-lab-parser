namespace Exuvia;

internal sealed class CondUnknown : CondNode
{
	internal string What;

	internal override bool Eval(CondCtx ctx, int depth)
	{
		if (!ctx.Unknown.Contains(What))
		{
			ctx.Unknown.Add(What);
		}
		return false;
	}
}
