using System;

namespace Exuvia;

internal static class Spare
{
	internal static int BudgetMb = 1024;

	private static long stamp;

	internal static long TotalMb => (Engine.SpareBytes + T2D.SpareBytes + SpriteEngine.SpareBytes) / 1048576;

	internal static long Next()
	{
		return ++stamp;
	}

	internal static void Trim()
	{
		long num = (long)Math.Max(0, BudgetMb) * 1024L * 1024;
		Engine.RefreshIdle();
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		for (int i = 0; i < 100000; i++)
		{
			if (Engine.SpareBytes + T2D.SpareBytes + SpriteEngine.SpareBytes <= num)
			{
				break;
			}
			long oldestSpare = Engine.OldestSpare;
			long oldestSpare2 = T2D.OldestSpare;
			long oldestSpare3 = SpriteEngine.OldestSpare;
			if (oldestSpare != long.MaxValue && oldestSpare <= oldestSpare2 && oldestSpare <= oldestSpare3)
			{
				if (!Engine.EvictOldestSpare())
				{
					break;
				}
				num2++;
			}
			else if (oldestSpare2 != long.MaxValue && oldestSpare2 <= oldestSpare3)
			{
				if (!T2D.EvictOldestSpare())
				{
					break;
				}
				num3++;
			}
			else
			{
				if (oldestSpare3 == long.MaxValue || !SpriteEngine.EvictOldestSpare())
				{
					break;
				}
				num4++;
			}
		}
		if (num2 + num3 + num4 > 0)
		{
			Plugin.Log.LogInfo("Exuvia: запас недавних скинов превысил " + BudgetMb + " МБ — убрано давно не нужное: атласов " + num2 + ", картинок меню и интерфейса " + num3 + ", наборов листов спрайтов " + num4 + "; осталось про запас " + TotalMb + " МБ.");
		}
	}
}
