using System.Collections.Generic;

namespace Exuvia;

internal sealed class PngHead
{
	internal int Width;

	internal int Height;

	internal int BitDepth;

	internal int ColorType;

	internal int Interlace;

	internal bool HasTrns;

	internal readonly List<int> IdatAt = new List<int>();

	internal readonly List<int> IdatLen = new List<int>();

	internal string Problem;

	internal bool Supported
	{
		get
		{
			if (Problem == null && BitDepth == 8 && Interlace == 0)
			{
				if (ColorType != 6)
				{
					if (ColorType == 2)
					{
						return !HasTrns;
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}
}
