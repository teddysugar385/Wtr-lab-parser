using System;
using System.Collections.Generic;
using System.IO;

namespace Exuvia;

internal static class Thumb
{
	private static readonly int[] HornetRect = new int[4] { 2829, 1326, 180, 221 };

	private const int HornetSheetSize = 4096;

	private const int HornetMargin = 24;

	internal static string PickSource(string dir, bool stitch, out bool crop)
	{
		crop = false;
		try
		{
			if (!stitch)
			{
				return PickAtlas(dir, out crop);
			}
			bool isStanding;
			string text = PickSprite(dir, out isStanding);
			if (text != null && isStanding)
			{
				return text;
			}
			string text2 = Path.Combine(Path.Combine(Path.Combine(dir, "Spritesheets"), "Knight"), "atlas0.png");
			if (File.Exists(text2))
			{
				crop = true;
				return text2;
			}
			if (text != null)
			{
				return text;
			}
			string text3 = Path.Combine(dir, "Spritesheets");
			return Directory.Exists(text3) ? PickAtlas(text3, out crop) : null;
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static string PickAtlas(string dir, out bool crop)
	{
		crop = true;
		string text = Path.Combine(Path.Combine(dir, "Knight"), "atlas0.png");
		if (File.Exists(text))
		{
			return text;
		}
		string text2 = null;
		long num = 0L;
		string text3 = Path.Combine(dir, "Texture2D");
		if (Directory.Exists(text3))
		{
			foreach (FileRec item in FileLister.List(text3, ".png"))
			{
				if (item.Len > num)
				{
					text2 = item.Path;
					num = item.Len;
				}
			}
		}
		if (text2 != null)
		{
			crop = false;
			return text2;
		}
		string[] directories = Directory.GetDirectories(dir);
		Array.Sort(directories, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
		string[] array = directories;
		for (int i = 0; i < array.Length; i++)
		{
			string text4 = Path.Combine(array[i], "atlas0.png");
			if (File.Exists(text4))
			{
				return text4;
			}
		}
		return null;
	}

	private static string PickSprite(string dir, out bool isStanding)
	{
		isStanding = false;
		List<string> list = new List<string>();
		list.Add(Path.Combine(Path.Combine(dir, "Sprites"), "Knight"));
		string path = Path.Combine(dir, "Sets");
		if (Directory.Exists(path))
		{
			string[] directories = Directory.GetDirectories(path);
			Array.Sort(directories, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
			string[] array = directories;
			foreach (string path2 in array)
			{
				list.Add(Path.Combine(Path.Combine(path2, "Sprites"), "Knight"));
			}
		}
		string text = null;
		string text2 = null;
		string text3 = null;
		foreach (string item in list)
		{
			if (!Directory.Exists(item))
			{
				continue;
			}
			string[] directories2 = Directory.GetDirectories(item);
			Array.Sort(directories2, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
			string[] array = directories2;
			for (int i = 0; i < array.Length; i++)
			{
				string[] files = Directory.GetFiles(array[i], "*.png");
				Array.Sort(files, (IComparer<string>?)StringComparer.OrdinalIgnoreCase);
				string[] array2 = files;
				foreach (string text4 in array2)
				{
					string text5 = Path.GetFileNameWithoutExtension(text4);
					int num = text5.IndexOf('@');
					if (num >= 0)
					{
						text5 = text5.Substring(0, num);
					}
					if (text == null)
					{
						text = text4;
					}
					if (string.Equals(text5, "idle0000", StringComparison.OrdinalIgnoreCase))
					{
						isStanding = true;
						return text4;
					}
					if (text3 == null && IsStanding(text5))
					{
						text3 = text4;
					}
					if (text2 == null && text5.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						text2 = text4;
					}
				}
			}
			if (text3 != null)
			{
				isStanding = true;
				return text3;
			}
			if (text2 != null)
			{
				return text2;
			}
			if (text != null)
			{
				return text;
			}
		}
		return text;
	}

	private static bool IsStanding(string name)
	{
		if (name.Length <= 4 || !name.StartsWith("idle", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		for (int i = 4; i < name.Length; i++)
		{
			if (name[i] < '0' || name[i] > '9')
			{
				return false;
			}
		}
		return true;
	}

	internal static bool IsHornetSheet(string path)
	{
		return (path ?? "").Replace('\\', '/').EndsWith("/Knight/atlas0.png", StringComparison.OrdinalIgnoreCase);
	}

	internal unsafe static byte[] Make(string path, bool crop, int size, out int outW, out int outH, out string problem, bool hornetSheet = false)
	{
		outW = (outH = 0);
		int len;
		byte[] array = Png.ReadFile(path, out len);
		PngHead pngHead = Png.Parse(array, len);
		if (pngHead.Problem != null)
		{
			problem = pngHead.Problem;
			return null;
		}
		if (!pngHead.Supported)
		{
			problem = "необычный вид PNG";
			return null;
		}
		int width = pngHead.Width;
		int height = pngHead.Height;
		if (width <= 0 || height <= 0 || (long)width * (long)height > 67108864)
		{
			problem = "неподходящий размер";
			return null;
		}
		byte[] array2 = new byte[(long)width * (long)height * 4];
		fixed (byte* ptr = array2)
		{
			problem = Png.Decode(array, pngHead, ptr, array2.Length);
			if (problem != null)
			{
				return null;
			}
			int x = 0;
			int y = 0;
			int cw = width;
			int ch = height;
			bool flag = crop && hornetSheet && width == height && OneHornet(ptr, width, height, out x, out y, out cw, out ch);
			if (crop && !flag)
			{
				BusiestCell(ptr, width, height, out x, out y, out cw, out ch);
			}
			return Shrink(ptr, width, x, y, cw, ch, size, out outW, out outH);
		}
	}

	private unsafe static bool OneHornet(byte* p, int w, int h, out int x0, out int y0, out int cw, out int ch)
	{
		double num = (double)w / 4096.0;
		int num2 = Math.Max(0, (int)((double)(HornetRect[0] - 24) * num));
		int num3 = Math.Max(0, (int)((double)(HornetRect[1] - 24) * num));
		int num4 = Math.Min(w, (int)((double)(HornetRect[0] + HornetRect[2] + 24) * num));
		int num5 = Math.Min(h, (int)((double)(HornetRect[1] + HornetRect[3] + 24) * num));
		x0 = num2;
		cw = num4 - num2;
		y0 = h - num5;
		ch = num5 - num3;
		if (cw < 8 || ch < 8)
		{
			return false;
		}
		bool[] array = new bool[cw * ch];
		long num6 = 0L;
		int num7 = -1;
		long num8 = long.MaxValue;
		for (int i = 0; i < ch; i++)
		{
			byte* ptr = p + ((long)(y0 + i) * (long)w + x0) * 4;
			for (int j = 0; j < cw; j++)
			{
				if (ptr[j * 4 + 3] > 32)
				{
					array[i * cw + j] = true;
					num6++;
					long num9 = j - cw / 2;
					long num10 = i - ch / 2;
					long num11 = num9 * num9 + num10 * num10;
					if (num11 < num8)
					{
						num8 = num11;
						num7 = i * cw + j;
					}
				}
			}
		}
		if (num7 < 0 || num6 < (long)cw * (long)ch / 20)
		{
			return false;
		}
		bool[] array2 = new bool[cw * ch];
		List<int> list = new List<int>();
		array2[num7] = true;
		list.Add(num7);
		int num12 = cw;
		int num13 = -1;
		int num14 = ch;
		int num15 = -1;
		while (list.Count > 0)
		{
			int num16 = list[list.Count - 1];
			list.RemoveAt(list.Count - 1);
			int num17 = num16 % cw;
			int num18 = num16 / cw;
			if (num17 < num12)
			{
				num12 = num17;
			}
			if (num17 > num13)
			{
				num13 = num17;
			}
			if (num18 < num14)
			{
				num14 = num18;
			}
			if (num18 > num15)
			{
				num15 = num18;
			}
			for (int k = Math.Max(0, num18 - 2); k <= Math.Min(ch - 1, num18 + 2); k++)
			{
				for (int l = Math.Max(0, num17 - 2); l <= Math.Min(cw - 1, num17 + 2); l++)
				{
					int num19 = k * cw + l;
					if (array[num19] && !array2[num19])
					{
						array2[num19] = true;
						list.Add(num19);
					}
				}
			}
		}
		for (int m = 0; m < ch; m++)
		{
			byte* ptr2 = p + ((long)(y0 + m) * (long)w + x0) * 4;
			for (int n = 0; n < cw; n++)
			{
				if (!array2[m * cw + n])
				{
					ptr2[n * 4 + 3] = 0;
				}
			}
		}
		x0 += num12;
		y0 += num14;
		cw = num13 - num12 + 1;
		ch = num15 - num14 + 1;
		if (cw >= 8)
		{
			return ch >= 8;
		}
		return false;
	}

	private unsafe static void BusiestCell(byte* p, int w, int h, out int x0, out int y0, out int cw, out int ch)
	{
		int num = Math.Max(1, Math.Min(w, h) / 768);
		int num2 = num;
		cw = w / num;
		ch = h / num2;
		x0 = 0;
		y0 = 0;
		long num3 = -1L;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				long num4 = 0L;
				for (int k = i * ch; k < (i + 1) * ch; k += 8)
				{
					byte* ptr = p + ((long)k * (long)w + j * cw) * 4;
					for (int l = 0; l < cw; l += 8)
					{
						if (ptr[l * 4 + 3] > 32)
						{
							num4++;
						}
					}
				}
				if (num4 > num3)
				{
					num3 = num4;
					x0 = j * cw;
					y0 = i * ch;
				}
			}
		}
	}

	private unsafe static byte[] Shrink(byte* p, int stride, int x0, int y0, int cw, int ch, int size, out int outW, out int outH)
	{
		int i;
		for (i = 1; cw / i > size || ch / i > size; i++)
		{
		}
		outW = Math.Max(1, cw / i);
		outH = Math.Max(1, ch / i);
		byte[] array = new byte[outW * outH * 4];
		for (int j = 0; j < outH; j++)
		{
			for (int k = 0; k < outW; k++)
			{
				long num = 0L;
				long num2 = 0L;
				long num3 = 0L;
				long num4 = 0L;
				for (int l = 0; l < i; l++)
				{
					byte* ptr = p + ((long)(y0 + j * i + l) * (long)stride + x0 + k * i) * 4;
					for (int m = 0; m < i; m++)
					{
						int num5 = ptr[m * 4 + 3];
						num += ptr[m * 4] * num5;
						num2 += ptr[m * 4 + 1] * num5;
						num3 += ptr[m * 4 + 2] * num5;
						num4 += num5;
					}
				}
				int num6 = (j * outW + k) * 4;
				if (num4 > 0)
				{
					array[num6] = (byte)(num / num4);
					array[num6 + 1] = (byte)(num2 / num4);
					array[num6 + 2] = (byte)(num3 / num4);
					array[num6 + 3] = (byte)(num4 / (i * i));
				}
			}
		}
		return array;
	}
}
