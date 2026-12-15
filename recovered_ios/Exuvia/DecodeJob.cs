using System;

namespace Exuvia;

internal sealed class DecodeJob
{
	internal string Path;

	internal bool NeedBlank;

	internal IntPtr Dst;

	internal long DstLen;

	internal int W;

	internal int H;

	internal object Tag;

	internal object Owner;

	internal Action<DecodeJob> Done;

	internal bool Urgent;

	internal Action<DecodeJob> Work;

	internal string Problem;

	internal double Ms;
}
