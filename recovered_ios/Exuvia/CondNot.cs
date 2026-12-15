namespace Exuvia;

internal sealed class CondNot : CondNode
{
	internal CondNode Inner;

	internal override bool Eval(CondCtx ctx, int depth)
	{
		return !Inner.Eval(ctx, depth);
	}
}
