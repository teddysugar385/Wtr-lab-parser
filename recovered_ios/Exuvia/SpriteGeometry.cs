using System;

namespace Exuvia;

internal static class SpriteGeometry
{
	internal static bool Place(P2[] pos, int sw, int sh, int w, int h, char anchor, int pivotX, int pivotY, bool flipped, P2[] outPos, out string how)
	{
		how = "";
		if (w <= sw && h <= sh)
		{
			return false;
		}
		if (sw <= 0 || sh <= 0)
		{
			return false;
		}
		float num = float.MaxValue;
		float num2 = float.MinValue;
		float num3 = float.MaxValue;
		float num4 = float.MinValue;
		for (int i = 0; i < pos.Length; i++)
		{
			if (pos[i].X < num)
			{
				num = pos[i].X;
			}
			if (pos[i].X > num2)
			{
				num2 = pos[i].X;
			}
			if (pos[i].Y < num3)
			{
				num3 = pos[i].Y;
			}
			if (pos[i].Y > num4)
			{
				num4 = pos[i].Y;
			}
		}
		float num5 = num2 - num;
		float num6 = num4 - num3;
		if (num5 < 1E-06f || num6 < 1E-06f)
		{
			return false;
		}
		float num7 = num5 / (float)sw;
		float num8 = num6 / (float)sh;
		float num9 = (float)(w - sw) * num7;
		float num10 = (float)(h - sh) * num8;
		float num12;
		float num13;
		float num14;
		float num15;
		if (pivotX >= 0 && pivotY >= 0)
		{
			int num11 = (flipped ? (w - 1 - pivotX) : pivotX);
			num12 = (float)(-num11) * num7;
			num13 = (float)(w - num11) * num7;
			num14 = (float)(-pivotY) * num8;
			num15 = (float)(h - pivotY) * num8;
			how = "опора " + pivotX + "," + pivotY;
		}
		else
		{
			char c = ((anchor == '\0') ? 'b' : anchor);
			switch (c)
			{
			case 't':
				num12 = num - num9 * 0.5f;
				num13 = num2 + num9 * 0.5f;
				num15 = num4;
				num14 = num3 - num10;
				break;
			case 'l':
				num12 = num;
				num13 = num2 + num9;
				num14 = num3 - num10 * 0.5f;
				num15 = num4 + num10 * 0.5f;
				break;
			case 'r':
				num13 = num2;
				num12 = num - num9;
				num14 = num3 - num10 * 0.5f;
				num15 = num4 + num10 * 0.5f;
				break;
			case 'c':
				num12 = num - num9 * 0.5f;
				num13 = num2 + num9 * 0.5f;
				num14 = num3 - num10 * 0.5f;
				num15 = num4 + num10 * 0.5f;
				break;
			default:
				num12 = num - num9 * 0.5f;
				num13 = num2 + num9 * 0.5f;
				num14 = num3;
				num15 = num4 + num10;
				break;
			}
			how = "якорь " + c;
		}
		float num16 = (num + num2) * 0.5f;
		float num17 = (num3 + num4) * 0.5f;
		for (int j = 0; j < pos.Length; j++)
		{
			outPos[j] = new P2((pos[j].X > num16) ? num13 : num12, (pos[j].Y > num17) ? num15 : num14);
		}
		return true;
	}

	internal static void AtlasRect(P2[] uv, int texW, int texH, out int w, out int h)
	{
		float num = float.MaxValue;
		float num2 = float.MinValue;
		float num3 = float.MaxValue;
		float num4 = float.MinValue;
		for (int i = 0; i < uv.Length; i++)
		{
			if (uv[i].X < num)
			{
				num = uv[i].X;
			}
			if (uv[i].X > num2)
			{
				num2 = uv[i].X;
			}
			if (uv[i].Y < num3)
			{
				num3 = uv[i].Y;
			}
			if (uv[i].Y > num4)
			{
				num4 = uv[i].Y;
			}
		}
		int num5 = (int)Math.Floor(num * (float)texW + 0.25f);
		int num6 = (int)Math.Ceiling(num2 * (float)texW - 0.25f);
		int num7 = (int)Math.Floor(num3 * (float)texH + 0.25f);
		int num8 = (int)Math.Ceiling(num4 * (float)texH - 0.25f);
		w = Math.Min(num6 - num5, texW);
		h = Math.Min(num8 - num7, texH);
	}

	internal static byte[] Cut(byte[] atlas, int texW, int texH, P2[] uv, int flip, out int w, out int h)
	{
		float num = float.MaxValue;
		float num2 = float.MaxValue;
		for (int i = 0; i < uv.Length; i++)
		{
			if (uv[i].X < num)
			{
				num = uv[i].X;
			}
			if (uv[i].Y < num2)
			{
				num2 = uv[i].Y;
			}
		}
		AtlasRect(uv, texW, texH, out var w2, out var h2);
		int num3 = (int)Math.Floor(num * (float)texW + 0.25f);
		int num4 = (int)Math.Floor(num2 * (float)texH + 0.25f);
		bool flag = flip != 0;
		w = (flag ? h2 : w2);
		h = (flag ? w2 : h2);
		if (w <= 0 || h <= 0)
		{
			w = (h = 0);
			return null;
		}
		byte[] array = new byte[w * h * 4];
		for (int j = 0; j < h; j++)
		{
			for (int k = 0; k < w; k++)
			{
				int num5;
				int num6;
				switch (flip)
				{
				case 1:
					num5 = j;
					num6 = w - 1 - k;
					break;
				case 2:
					num5 = h - 1 - j;
					num6 = k;
					break;
				default:
					num5 = k;
					num6 = j;
					break;
				}
				int num7 = num3 + num5;
				int num8 = num4 + num6;
				if (num7 >= 0 && num8 >= 0 && num7 < texW && num8 < texH)
				{
					Buffer.BlockCopy(atlas, (num8 * texW + num7) * 4, array, (j * w + k) * 4, 4);
				}
			}
		}
		return array;
	}

	internal static void Uvs(P2[] vanillaUv, int flip, float u0, float v0, float u1, float v1, P2[] outUv)
	{
		float num = float.MaxValue;
		float num2 = float.MinValue;
		float num3 = float.MaxValue;
		float num4 = float.MinValue;
		for (int i = 0; i < vanillaUv.Length; i++)
		{
			if (vanillaUv[i].X < num)
			{
				num = vanillaUv[i].X;
			}
			if (vanillaUv[i].X > num2)
			{
				num2 = vanillaUv[i].X;
			}
			if (vanillaUv[i].Y < num3)
			{
				num3 = vanillaUv[i].Y;
			}
			if (vanillaUv[i].Y > num4)
			{
				num4 = vanillaUv[i].Y;
			}
		}
		float num5 = num2 - num;
		float num6 = num4 - num3;
		for (int j = 0; j < vanillaUv.Length; j++)
		{
			float num7 = ((num5 > 1E-09f) ? ((vanillaUv[j].X - num) / num5) : 0.5f);
			float num8 = ((num6 > 1E-09f) ? ((vanillaUv[j].Y - num3) / num6) : 0.5f);
			float num9;
			float num10;
			switch (flip)
			{
			case 1:
				num9 = 1f - num8;
				num10 = num7;
				break;
			case 2:
				num9 = num8;
				num10 = 1f - num7;
				break;
			default:
				num9 = num7;
				num10 = num8;
				break;
			}
			outUv[j] = new P2(u0 + num9 * (u1 - u0), v0 + num10 * (v1 - v0));
		}
	}
}
