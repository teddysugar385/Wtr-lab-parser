namespace Exuvia;

internal abstract class CondNode
{
	internal abstract bool Eval(CondCtx ctx, int depth);
}
