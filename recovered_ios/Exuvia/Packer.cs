using System;
using System.Collections.Generic;

namespace Exuvia;

internal static class Packer
{
	internal sealed class Item
	{
		internal int Index;

		internal int Page;

		internal int X;

		internal int Y;
	}

	internal sealed class Page
	{
		internal int W;

		internal int H;
	}

	internal sealed class Result
	{
		internal readonly List<Page> Pages = new List<Page>();

		internal readonly List<Item> Items = new List<Item>();

		internal readonly List<int> TooBig = new List<int>();
	}

	internal static Result Pack(int[] ws, int[] hs, int maxSize, int pad)
	{
		int num = ws.Length;
		Result result = new Result();
		List<int> list = new List<int>();
		long num2 = 0L;
		int num3 = 0;
		for (int i = 0; i < num; i++)
		{
			if (ws[i] + pad > maxSize || hs[i] + pad > maxSize)
			{
				result.TooBig.Add(i);
				continue;
			}
			list.Add(i);
			num2 += (long)(ws[i] + pad) * (long)(hs[i] + pad);
			if (ws[i] + pad > num3)
			{
				num3 = ws[i] + pad;
			}
		}
		if (list.Count == 0)
		{
			return result;
		}
		list.Sort(delegate(int a, int b)
		{
			int num5 = hs[b].CompareTo(hs[a]);
			if (num5 != 0)
			{
				return num5;
			}
			num5 = ws[b].CompareTo(ws[a]);
			return (num5 == 0) ? a.CompareTo(b) : num5;
		});
		int num4 = RoundUp4((int)Math.Ceiling(Math.Sqrt((double)num2 * 1.15)));
		if (num4 < num3)
		{
			num4 = RoundUp4(num3);
		}
		if (num4 > maxSize)
		{
			num4 = maxSize;
		}
		Result result2 = null;
		Result result3;
		while (true)
		{
			result3 = Shelf(list, ws, hs, num4, maxSize, pad);
			if (result3.Pages.Count == 1 || num4 >= maxSize)
			{
				break;
			}
			num4 = Math.Min(maxSize, RoundUp4((int)((double)num4 * 1.25)));
		}
		result2 = result3;
		result2.TooBig.AddRange(result.TooBig);
		return result2;
	}

	private static Result Shelf(List<int> order, int[] ws, int[] hs, int width, int maxSize, int pad)
	{
		Result result = new Result();
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		result.Pages.Add(new Page());
		foreach (int item2 in order)
		{
			int num6 = ws[item2] + pad;
			int num7 = hs[item2] + pad;
			if (num2 + num6 > width)
			{
				num3 += num4;
				num2 = 0;
				num4 = 0;
			}
			if (num3 + num7 > maxSize)
			{
				result.Pages[num].W = width;
				result.Pages[num].H = RoundUp4(Math.Max(num5, 4));
				result.Pages.Add(new Page());
				num++;
				num2 = 0;
				num3 = 0;
				num4 = 0;
				num5 = 0;
			}
			Item item = new Item();
			item.Index = item2;
			item.Page = num;
			item.X = num2 + pad / 2;
			item.Y = num3 + pad / 2;
			result.Items.Add(item);
			num2 += num6;
			if (num7 > num4)
			{
				num4 = num7;
			}
			if (num3 + num4 > num5)
			{
				num5 = num3 + num4;
			}
		}
		result.Pages[num].W = width;
		result.Pages[num].H = RoundUp4(Math.Max(num5, 4));
		return result;
	}

	private static int RoundUp4(int v)
	{
		return (v + 3) & -4;
	}
}
