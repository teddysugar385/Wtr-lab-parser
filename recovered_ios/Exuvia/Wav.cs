using System;

namespace Exuvia;

internal static class Wav
{
	internal static string Parse(byte[] b, out float[] samples, out int channels, out int rate)
	{
		samples = null;
		channels = 0;
		rate = 0;
		if (b == null || b.Length < 44 || b[0] != 82 || b[1] != 73 || b[2] != 70 || b[3] != 70 || b[8] != 87 || b[9] != 65 || b[10] != 86 || b[11] != 69)
		{
			return "это не WAV";
		}
		int num = 0;
		int num2 = 0;
		int num3 = -1;
		int num4 = 0;
		int num5 = 12;
		while (num5 + 8 <= b.Length)
		{
			char c = (char)b[num5];
			string text = c.ToString();
			c = (char)b[num5 + 1];
			string text2 = c.ToString();
			c = (char)b[num5 + 2];
			string text3 = c.ToString();
			c = (char)b[num5 + 3];
			string text4 = text + text2 + text3 + c;
			long num6 = BitConverter.ToUInt32(b, num5 + 4);
			int num7 = num5 + 8;
			if (text4 == "fmt " && num7 + 16 <= b.Length)
			{
				num = BitConverter.ToUInt16(b, num7);
				channels = BitConverter.ToUInt16(b, num7 + 2);
				rate = BitConverter.ToInt32(b, num7 + 4);
				num2 = BitConverter.ToUInt16(b, num7 + 14);
				if (num == 65534 && num6 >= 26 && num7 + 26 <= b.Length)
				{
					num = BitConverter.ToUInt16(b, num7 + 24);
				}
			}
			else if (text4 == "data")
			{
				num3 = num7;
				num4 = (int)Math.Min(num6, (long)b.Length - (long)num7);
				break;
			}
			long num8 = num7 + num6 + (num6 & 1);
			if (num8 <= num5 || num8 > int.MaxValue)
			{
				break;
			}
			num5 = (int)num8;
		}
		if (num3 < 0 || channels <= 0 || rate <= 0)
		{
			return "в WAV нет звуковых данных";
		}
		if (num != 1 && num != 3)
		{
			return "сжатый WAV (вид " + num + ") не поддерживается, нужен обычный PCM";
		}
		int num9 = num2 / 8;
		if (num9 < 1 || num9 > 4 || (num == 3 && num2 != 32))
		{
			return "WAV с разрядностью " + num2 + " бит не поддерживается";
		}
		int num10 = num4 / num9;
		num10 -= num10 % channels;
		float[] array = new float[num10];
		int num11 = num3;
		int num12 = 0;
		while (num12 < num10)
		{
			if (num == 3)
			{
				array[num12] = BitConverter.ToSingle(b, num11);
			}
			else
			{
				switch (num9)
				{
				case 1:
					array[num12] = (float)(b[num11] - 128) / 128f;
					break;
				case 2:
					array[num12] = (float)(short)(b[num11] | (b[num11 + 1] << 8)) / 32768f;
					break;
				case 3:
					array[num12] = (float)(((sbyte)b[num11 + 2] << 16) | (b[num11 + 1] << 8) | b[num11]) / 8388608f;
					break;
				default:
					array[num12] = (float)BitConverter.ToInt32(b, num11) / 2.1474836E+09f;
					break;
				}
			}
			num12++;
			num11 += num9;
		}
		samples = array;
		return null;
	}
}
