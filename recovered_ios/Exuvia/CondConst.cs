namespace Exuvia;

internal sealed class CondConst : CondNode
{
	private readonly bool value;

	internal CondConst(bool v)
	{
		value = v;
	}

	internal override bool Eval(CondCtx ctx, int depth)
	{
		return value;
	}
}
