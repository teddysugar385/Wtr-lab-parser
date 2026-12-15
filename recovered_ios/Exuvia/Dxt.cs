using System;

namespace Exuvia;

internal static class Dxt
{
	internal static long Size(int w, int h, int levels, int blockBytes)
	{
		long num = 0L;
		for (int i = 0; i < levels; i++)
		{
			int num2 = Math.Max(1, w >> i);
			int num3 = Math.Max(1, h >> i);
			num += (long)((num2 + 3) / 4) * (long)((num3 + 3) / 4) * blockBytes;
		}
		return num;
	}

	internal unsafe static string Encode(byte[] rgba, int w, int h, int levels, bool bc3, byte* dst, long dstLen)
	{
		int num = (bc3 ? 16 : 8);
		if (dst == null || dstLen < Size(w, h, levels, num))
		{
			return "под сжатую картинку выделено мало памяти";
		}
		byte[] array = rgba;
		int num2 = w;
		int num3 = h;
		byte* ptr = dst;
		byte[] array2 = new byte[64];
		for (int i = 0; i < levels; i++)
		{
			if (i > 0)
			{
				int num4 = Math.Max(1, num2 >> 1);
				int num5 = Math.Max(1, num3 >> 1);
				array = Half(array, num2, num3, num4, num5);
				num2 = num4;
				num3 = num5;
			}
			for (int j = 0; j < num3; j += 4)
			{
				for (int k = 0; k < num2; k += 4)
				{
					for (int l = 0; l < 4; l++)
					{
						int num6 = Math.Min(j + l, num3 - 1);
						for (int m = 0; m < 4; m++)
						{
							int num7 = Math.Min(k + m, num2 - 1);
							int num8 = (num6 * num2 + num7) * 4;
							int num9 = (l * 4 + m) * 4;
							array2[num9] = array[num8];
							array2[num9 + 1] = array[num8 + 1];
							array2[num9 + 2] = array[num8 + 2];
							array2[num9 + 3] = array[num8 + 3];
						}
					}
					if (bc3)
					{
						AlphaBlock(array2, ptr);
						ColorBlock(array2, ptr + 8);
					}
					else
					{
						ColorBlock(array2, ptr);
					}
					ptr += num;
				}
			}
		}
		return null;
	}

	private static byte[] Half(byte[] src, int w, int h, int nw, int nh)
	{
		byte[] array = new byte[nw * nh * 4];
		for (int i = 0; i < nh; i++)
		{
			int num = Math.Min(i * 2, h - 1);
			int num2 = Math.Min(i * 2 + 1, h - 1);
			for (int j = 0; j < nw; j++)
			{
				int num3 = Math.Min(j * 2, w - 1);
				int num4 = Math.Min(j * 2 + 1, w - 1);
				int num5 = (num * w + num3) * 4;
				int num6 = (num * w + num4) * 4;
				int num7 = (num2 * w + num3) * 4;
				int num8 = (num2 * w + num4) * 4;
				int num9 = (i * nw + j) * 4;
				for (int k = 0; k < 4; k++)
				{
					array[num9 + k] = (byte)(src[num5 + k] + src[num6 + k] + src[num7 + k] + src[num8 + k] + 2 >> 2);
				}
			}
		}
		return array;
	}

	private unsafe static void AlphaBlock(byte[] block, byte* o)
	{
		int num = 255;
		int num2 = 0;
		for (int i = 0; i < 16; i++)
		{
			int num3 = block[i * 4 + 3];
			if (num3 < num)
			{
				num = num3;
			}
			if (num3 > num2)
			{
				num2 = num3;
			}
		}
		*o = (byte)num2;
		o[1] = (byte)num;
		ulong num4 = 0uL;
		if (num2 != num)
		{
			for (int j = 0; j < 16; j++)
			{
				int num5 = block[j * 4 + 3];
				int num6 = ((num2 - num5) * 7 + (num2 - num) / 2) / (num2 - num);
				num4 |= (ulong)((long)(num6 switch
				{
					7 => 1, 
					0 => 0, 
					_ => num6 + 1, 
				}) << 3 * j);
			}
		}
		for (int k = 0; k < 6; k++)
		{
			o[2 + k] = (byte)(num4 >> 8 * k);
		}
	}

	private static int To565(int r, int g, int b)
	{
		return ((r * 31 + 127) / 255 << 11) | ((g * 63 + 127) / 255 << 5) | ((b * 31 + 127) / 255);
	}

	private static void From565(int c, out int r, out int g, out int b)
	{
		r = (c >> 11) & 0x1F;
		r = (r << 3) | (r >> 2);
		g = (c >> 5) & 0x3F;
		g = (g << 2) | (g >> 4);
		b = c & 0x1F;
		b = (b << 3) | (b >> 2);
	}

	private unsafe static void ColorBlock(byte[] block, byte* o)
	{
		int num = 255;
		int num2 = 255;
		int num3 = 255;
		int num4 = 0;
		int num5 = 0;
		int num6 = 0;
		for (int i = 0; i < 16; i++)
		{
			int num7 = block[i * 4];
			int num8 = block[i * 4 + 1];
			int num9 = block[i * 4 + 2];
			if (num7 < num)
			{
				num = num7;
			}
			if (num7 > num4)
			{
				num4 = num7;
			}
			if (num8 < num2)
			{
				num2 = num8;
			}
			if (num8 > num5)
			{
				num5 = num8;
			}
			if (num9 < num3)
			{
				num3 = num9;
			}
			if (num9 > num6)
			{
				num6 = num9;
			}
		}
		int num10 = num4 - num >> 4;
		int num11 = num5 - num2 >> 4;
		int num12 = num6 - num3 >> 4;
		num = Math.Min(255, num + num10);
		num2 = Math.Min(255, num2 + num11);
		num3 = Math.Min(255, num3 + num12);
		num4 = Math.Max(0, num4 - num10);
		num5 = Math.Max(0, num5 - num11);
		num6 = Math.Max(0, num6 - num12);
		int num13 = To565(num4, num5, num6);
		int num14 = To565(num, num2, num3);
		uint num15 = 0u;
		if (num13 != num14)
		{
			if (num13 < num14)
			{
				int num16 = num13;
				num13 = num14;
				num14 = num16;
			}
			From565(num13, out var r, out var g, out var b);
			From565(num14, out var r2, out var g2, out var b2);
			int num17 = r2 - r;
			int num18 = g2 - g;
			int num19 = b2 - b;
			int num20 = num17 * num17 + num18 * num18 + num19 * num19;
			for (int j = 0; j < 16; j++)
			{
				byte num21 = block[j * 4];
				int num22 = block[j * 4 + 1];
				int num23 = block[j * 4 + 2];
				int num24 = (num21 - r) * num17 + (num22 - g) * num18 + (num23 - b) * num19;
				int num25 = ((num20 > 0) ? ((num24 * 3 * 2 + num20) / (num20 * 2)) : 0);
				if (num25 < 0)
				{
					num25 = 0;
				}
				else if (num25 > 3)
				{
					num25 = 3;
				}
				num15 |= (uint)(num25 switch
				{
					1 => 2, 
					3 => 1, 
					0 => 0, 
					_ => 3, 
				} << 2 * j);
			}
		}
		*o = (byte)num13;
		o[1] = (byte)(num13 >> 8);
		o[2] = (byte)num14;
		o[3] = (byte)(num14 >> 8);
		o[4] = (byte)num15;
		o[5] = (byte)(num15 >> 8);
		o[6] = (byte)(num15 >> 16);
		o[7] = (byte)(num15 >> 24);
	}
}
