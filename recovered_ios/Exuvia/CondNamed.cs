namespace Exuvia;

internal sealed class CondNamed : CondNode
{
	internal string Name;

	internal override bool Eval(CondCtx ctx, int depth)
	{
		if (depth > 16 || ctx.Named == null)
		{
			return false;
		}
		if (!ctx.Named.TryGetValue(Name, out var value))
		{
			if (!ctx.Unknown.Contains("условие «" + Name + "»"))
			{
				ctx.Unknown.Add("условие «" + Name + "»");
			}
			return false;
		}
		return value.Eval(ctx, depth + 1);
	}
}
