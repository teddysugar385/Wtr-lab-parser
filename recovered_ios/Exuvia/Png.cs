using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Exuvia;

internal static class Png
{
	private struct Span
	{
		private readonly byte[] b;

		internal readonly int Length;

		internal byte this[int i] => b[i];

		internal Span(byte[] bytes, int len)
		{
			b = bytes;
			Length = ((bytes != null) ? Math.Min(len, bytes.Length) : 0);
		}
	}

	private sealed class IdatStream : Stream
	{
		private readonly byte[] f;

		private readonly PngHead head;

		private int seg;

		private int at;

		public override bool CanRead => true;

		public override bool CanSeek => false;

		public override bool CanWrite => false;

		public override long Length
		{
			get
			{
				throw new NotSupportedException();
			}
		}

		public override long Position
		{
			get
			{
				throw new NotSupportedException();
			}
			set
			{
				throw new NotSupportedException();
			}
		}

		internal IdatStream(byte[] file, PngHead pngHead)
		{
			f = file;
			head = pngHead;
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			int num = 0;
			while (count > 0 && seg < head.IdatAt.Count)
			{
				int num2 = head.IdatLen[seg] - at;
				if (num2 <= 0)
				{
					seg++;
					at = 0;
					continue;
				}
				int num3 = ((num2 < count) ? num2 : count);
				Buffer.BlockCopy(f, head.IdatAt[seg] + at, buffer, offset, num3);
				at += num3;
				offset += num3;
				count -= num3;
				num += num3;
			}
			return num;
		}

		public override int ReadByte()
		{
			while (seg < head.IdatAt.Count)
			{
				if (at < head.IdatLen[seg])
				{
					return f[head.IdatAt[seg] + at++];
				}
				seg++;
				at = 0;
			}
			return -1;
		}

		public override void Flush()
		{
		}

		public override long Seek(long offset, SeekOrigin origin)
		{
			throw new NotSupportedException();
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}
	}

	private const int MaxSide = 16384;

	[ThreadStatic]
	private static byte[] fileBuf;

	[ThreadStatic]
	private static byte[] inflateBuf;

	private const int KeepFileBuf = 1048576;

	private static readonly object blankGate = new object();

	private static readonly Dictionary<long, byte[]> blanks = new Dictionary<long, byte[]>();

	private static uint[] crcTable;

	internal static byte[] ReadFile(string path, out int len)
	{
		using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);
		long length = fileStream.Length;
		if (length > 2147483583)
		{
			throw new IOException("файл слишком большой");
		}
		len = (int)length;
		byte[] array;
		if (len > 1048576)
		{
			array = new byte[len];
		}
		else
		{
			array = fileBuf;
			if (array == null || array.Length < len)
			{
				array = (fileBuf = new byte[Math.Max(len, 65536)]);
			}
		}
		int num;
		for (int i = 0; i < len; i += num)
		{
			num = fileStream.Read(array, i, len - i);
			if (num <= 0)
			{
				throw new IOException("файл обрезан");
			}
		}
		return array;
	}

	internal static PngHead Parse(byte[] f)
	{
		return Parse(f, (f != null) ? f.Length : 0);
	}

	internal static PngHead Parse(byte[] file, int fileLen)
	{
		Span span = new Span(file, fileLen);
		PngHead pngHead = new PngHead();
		if (file == null || span.Length < 33 || span[0] != 137 || span[1] != 80 || span[2] != 78 || span[3] != 71 || span[4] != 13 || span[5] != 10 || span[6] != 26 || span[7] != 10)
		{
			pngHead.Problem = "это не PNG";
			return pngHead;
		}
		int num = 8;
		bool flag = false;
		while (num + 8 <= span.Length)
		{
			uint num2 = (uint)((span[num] << 24) | (span[num + 1] << 16) | (span[num + 2] << 8) | span[num + 3]);
			int num3 = num + 8;
			if (num2 > (uint)(span.Length - num3))
			{
				pngHead.Problem = "файл обрезан";
				return pngHead;
			}
			int num4 = (int)num2;
			byte b = span[num + 4];
			byte b2 = span[num + 5];
			byte b3 = span[num + 6];
			byte b4 = span[num + 7];
			if (b == 73 && b2 == 72 && b3 == 68 && b4 == 82)
			{
				if (num4 < 13)
				{
					pngHead.Problem = "испорчен заголовок";
					return pngHead;
				}
				uint num5 = (uint)((span[num3] << 24) | (span[num3 + 1] << 16) | (span[num3 + 2] << 8) | span[num3 + 3]);
				uint num6 = (uint)((span[num3 + 4] << 24) | (span[num3 + 5] << 16) | (span[num3 + 6] << 8) | span[num3 + 7]);
				if (num5 == 0 || num6 == 0 || num5 > 16384 || num6 > 16384)
				{
					pngHead.Problem = "странный размер картинки";
					return pngHead;
				}
				pngHead.Width = (int)num5;
				pngHead.Height = (int)num6;
				pngHead.BitDepth = span[num3 + 8];
				pngHead.ColorType = span[num3 + 9];
				if (span[num3 + 10] != 0 || span[num3 + 11] != 0)
				{
					pngHead.Problem = "неизвестный способ сжатия";
					return pngHead;
				}
				pngHead.Interlace = span[num3 + 12];
				flag = true;
			}
			else if (b == 73 && b2 == 68 && b3 == 65 && b4 == 84)
			{
				if (num4 > 0)
				{
					pngHead.IdatAt.Add(num3);
					pngHead.IdatLen.Add(num4);
				}
			}
			else if (b == 116 && b2 == 82 && b3 == 78 && b4 == 83)
			{
				pngHead.HasTrns = true;
			}
			else if (b == 73 && b2 == 69 && b3 == 78 && b4 == 68)
			{
				break;
			}
			long num7 = (long)num3 + (long)num4 + 4;
			if (num7 > span.Length)
			{
				break;
			}
			num = (int)num7;
		}
		if (!flag)
		{
			pngHead.Problem = "нет заголовка";
		}
		else if (pngHead.IdatAt.Count == 0)
		{
			pngHead.Problem = "нет данных картинки";
		}
		return pngHead;
	}

	internal unsafe static string Decode(byte[] f, PngHead head, byte* dst, long dstLen)
	{
		return Decode(f, head, dst, (head != null) ? ((long)head.Width * 4L) : 0, dstLen);
	}

	internal unsafe static string Decode(byte[] f, PngHead head, byte* dst, long dstStride, long dstLen)
	{
		if (head == null || !head.Supported)
		{
			return "такой PNG сами не читаем";
		}
		int width = head.Width;
		int height = head.Height;
		int num = ((head.ColorType == 6) ? 4 : 3);
		int num2 = width * num;
		if (dst == null || dstStride < (long)width * 4L || dstLen < dstStride * (height - 1) + (long)width * 4L)
		{
			return "под картинку выделено мало памяти";
		}
		using (IdatStream idatStream = new IdatStream(f, head))
		{
			int num3 = idatStream.ReadByte();
			int num4 = idatStream.ReadByte();
			if (num3 < 0 || num4 < 0)
			{
				return "данные обрезаны";
			}
			if ((num3 & 0xF) != 8 || ((num3 << 8) + num4) % 31 != 0 || ((uint)num4 & 0x20u) != 0)
			{
				return "неизвестный способ сжатия";
			}
			using DeflateStream deflateStream = new DeflateStream(idatStream, CompressionMode.Decompress);
			int num5 = num2 + 1;
			byte[] array = inflateBuf;
			int num6 = Math.Max(262144, num5);
			if (array == null || array.Length < num6)
			{
				array = (inflateBuf = new byte[num6]);
			}
			int num7 = 0;
			int num8 = 0;
			bool flag = false;
			byte[] array2 = ((num == 3) ? new byte[num2] : null);
			byte[] array3 = ((num == 3) ? new byte[num2] : null);
			fixed (byte* ptr5 = array)
			{
				fixed (byte* ptr = array2)
				{
					fixed (byte* ptr3 = array3)
					{
						byte* ptr2 = ptr;
						byte* ptr4 = ptr3;
						for (int i = 0; i < height; i++)
						{
							if (num7 - num8 < num5)
							{
								if (num8 > 0)
								{
									if (num7 > num8)
									{
										Buffer.BlockCopy(array, num8, array, 0, num7 - num8);
									}
									num7 -= num8;
									num8 = 0;
								}
								while (!flag && num7 < array.Length)
								{
									int num9 = deflateStream.Read(array, num7, array.Length - num7);
									if (num9 <= 0)
									{
										flag = true;
									}
									else
									{
										num7 += num9;
									}
								}
								if (num7 < num5)
								{
									return "данные обрезаны";
								}
							}
							byte* num10 = ptr5 + num8;
							num8 += num5;
							int filter = *num10;
							byte* src = num10 + 1;
							byte* ptr6 = dst + (height - 1 - i) * dstStride;
							if (num == 4)
							{
								if (!Unfilter(filter, src, ptr6, (i > 0) ? (ptr6 + dstStride) : null, num2, 4))
								{
									return "испорчены данные картинки";
								}
								continue;
							}
							if (!Unfilter(filter, src, ptr2, (i > 0) ? ptr4 : null, num2, 3))
							{
								return "испорчены данные картинки";
							}
							byte* ptr7 = ptr2;
							for (int j = 0; j < width; j++)
							{
								*ptr6 = *ptr7;
								ptr6[1] = ptr7[1];
								ptr6[2] = ptr7[2];
								ptr6[3] = byte.MaxValue;
								ptr6 += 4;
								ptr7 += 3;
							}
							byte* intPtr = ptr2;
							ptr2 = ptr4;
							ptr4 = intPtr;
						}
					}
				}
			}
		}
		return null;
	}

	private unsafe static bool Unfilter(int filter, byte* src, byte* o, byte* p, int n, int bpp)
	{
		switch (filter)
		{
		case 0:
			Buffer.MemoryCopy(src, o, n, n);
			return true;
		case 1:
		{
			int i;
			for (i = 0; i < bpp; i++)
			{
				o[i] = src[i];
			}
			for (; i < n; i++)
			{
				o[i] = (byte)(src[i] + o[i - bpp]);
			}
			return true;
		}
		case 2:
			if (p == null)
			{
				Buffer.MemoryCopy(src, o, n, n);
			}
			else
			{
				for (int i = 0; i < n; i++)
				{
					o[i] = (byte)(src[i] + p[i]);
				}
			}
			return true;
		case 3:
			if (p == null)
			{
				int i;
				for (i = 0; i < bpp; i++)
				{
					o[i] = src[i];
				}
				for (; i < n; i++)
				{
					o[i] = (byte)(src[i] + (o[i - bpp] >> 1));
				}
			}
			else
			{
				int i;
				for (i = 0; i < bpp; i++)
				{
					o[i] = (byte)(src[i] + (p[i] >> 1));
				}
				for (; i < n; i++)
				{
					o[i] = (byte)(src[i] + (o[i - bpp] + p[i] >> 1));
				}
			}
			return true;
		case 4:
			if (p == null)
			{
				int i;
				for (i = 0; i < bpp; i++)
				{
					o[i] = src[i];
				}
				for (; i < n; i++)
				{
					o[i] = (byte)(src[i] + o[i - bpp]);
				}
			}
			else
			{
				int i;
				for (i = 0; i < bpp; i++)
				{
					o[i] = (byte)(src[i] + p[i]);
				}
				for (; i < n; i++)
				{
					int num = o[i - bpp];
					int num2 = p[i];
					int num3 = p[i - bpp];
					int num4 = num2 - num3;
					if (num4 < 0)
					{
						num4 = -num4;
					}
					int num5 = num - num3;
					if (num5 < 0)
					{
						num5 = -num5;
					}
					int num6 = num + num2 - num3 - num3;
					if (num6 < 0)
					{
						num6 = -num6;
					}
					int num7 = ((num4 <= num5 && num4 <= num6) ? num : ((num5 <= num6) ? num2 : num3));
					o[i] = (byte)(src[i] + num7);
				}
			}
			return true;
		default:
			return false;
		}
	}

	internal unsafe static void Clear(byte* p, long n)
	{
		long num;
		for (num = 0L; num + 8 <= n; num += 8)
		{
			*(long*)(p + num) = 0L;
		}
		for (; num < n; num++)
		{
			p[num] = 0;
		}
	}

	internal static bool HasBlank(int w, int h)
	{
		lock (blankGate)
		{
			return blanks.ContainsKey(((long)w << 32) | (uint)h);
		}
	}

	internal static byte[] Blank(int w, int h)
	{
		long key = ((long)w << 32) | (uint)h;
		lock (blankGate)
		{
			if (blanks.TryGetValue(key, out var value))
			{
				return value;
			}
		}
		long num = h * (4L * (long)w + 1);
		byte[] array2;
		using (MemoryStream memoryStream = new MemoryStream())
		{
			using (DeflateStream deflateStream = new DeflateStream(memoryStream, CompressionLevel.Optimal, leaveOpen: true))
			{
				byte[] array = new byte[65536];
				long num2 = num;
				while (num2 > 0)
				{
					int num3 = (int)((num2 > array.Length) ? array.Length : num2);
					deflateStream.Write(array, 0, num3);
					num2 -= num3;
				}
			}
			array2 = memoryStream.ToArray();
		}
		uint v = (uint)((int)(num % 65521) << 16) | 1u;
		byte[] array3 = new byte[2 + array2.Length + 4];
		array3[0] = 120;
		array3[1] = 156;
		Buffer.BlockCopy(array2, 0, array3, 2, array2.Length);
		WriteBE(array3, array3.Length - 4, v);
		byte[] array4 = new byte[13];
		WriteBE(array4, 0, (uint)w);
		WriteBE(array4, 4, (uint)h);
		array4[8] = 8;
		array4[9] = 6;
		byte[] array5;
		using (MemoryStream memoryStream2 = new MemoryStream())
		{
			memoryStream2.Write(new byte[8] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
			WriteChunk(memoryStream2, "IHDR", array4);
			WriteChunk(memoryStream2, "IDAT", array3);
			WriteChunk(memoryStream2, "IEND", new byte[0]);
			array5 = memoryStream2.ToArray();
		}
		lock (blankGate)
		{
			blanks[key] = array5;
			return array5;
		}
	}

	internal static byte[] Encode(byte[] rgba, int w, int h, bool bottomUp)
	{
		int num = w * 4;
		byte[] array = new byte[num + 1];
		uint num2 = 1u;
		uint num3 = 0u;
		byte[] array2;
		using (MemoryStream memoryStream = new MemoryStream())
		{
			using (DeflateStream deflateStream = new DeflateStream(memoryStream, CompressionLevel.Optimal, leaveOpen: true))
			{
				for (int i = 0; i < h; i++)
				{
					int srcOffset = (bottomUp ? (h - 1 - i) : i) * num;
					Buffer.BlockCopy(rgba, srcOffset, array, 1, num);
					for (int j = 0; j <= num; j++)
					{
						num2 += array[j];
						if (num2 >= 65521)
						{
							num2 -= 65521;
						}
						num3 += num2;
						if (num3 >= 65521)
						{
							num3 -= 65521;
						}
					}
					deflateStream.Write(array, 0, array.Length);
				}
			}
			array2 = memoryStream.ToArray();
		}
		byte[] array3 = new byte[2 + array2.Length + 4];
		array3[0] = 120;
		array3[1] = 156;
		Buffer.BlockCopy(array2, 0, array3, 2, array2.Length);
		WriteBE(array3, array3.Length - 4, (num3 << 16) | num2);
		byte[] array4 = new byte[13];
		WriteBE(array4, 0, (uint)w);
		WriteBE(array4, 4, (uint)h);
		array4[8] = 8;
		array4[9] = 6;
		using MemoryStream memoryStream2 = new MemoryStream();
		memoryStream2.Write(new byte[8] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
		WriteChunk(memoryStream2, "IHDR", array4);
		WriteChunk(memoryStream2, "IDAT", array3);
		WriteChunk(memoryStream2, "IEND", new byte[0]);
		return memoryStream2.ToArray();
	}

	private static void WriteBE(byte[] b, int at, uint v)
	{
		b[at] = (byte)(v >> 24);
		b[at + 1] = (byte)(v >> 16);
		b[at + 2] = (byte)(v >> 8);
		b[at + 3] = (byte)v;
	}

	private static void WriteChunk(Stream stream, string type, byte[] data)
	{
		byte[] array = new byte[8];
		WriteBE(array, 0, (uint)data.Length);
		for (int i = 0; i < 4; i++)
		{
			array[4 + i] = (byte)type[i];
		}
		stream.Write(array, 0, 8);
		stream.Write(data, 0, data.Length);
		uint crc = Crc(array, 4, 4, uint.MaxValue);
		crc = Crc(data, 0, data.Length, crc) ^ 0xFFFFFFFFu;
		byte[] array2 = new byte[4];
		WriteBE(array2, 0, crc);
		stream.Write(array2, 0, 4);
	}

	private static uint Crc(byte[] b, int at, int count, uint crc)
	{
		uint[] array = crcTable;
		if (array == null)
		{
			array = new uint[256];
			for (uint num = 0u; num < 256; num++)
			{
				uint num2 = num;
				for (int i = 0; i < 8; i++)
				{
					num2 = (((num2 & (true ? 1u : 0u)) != 0) ? (0xEDB88320u ^ (num2 >> 1)) : (num2 >> 1));
				}
				array[num] = num2;
			}
			crcTable = array;
		}
		for (int j = 0; j < count; j++)
		{
			crc = array[(crc ^ b[at + j]) & 0xFF] ^ (crc >> 8);
		}
		return crc;
	}

	private static bool ReadFull(Stream stream, byte[] buf, int count)
	{
		int num;
		for (int i = 0; i < count; i += num)
		{
			num = stream.Read(buf, i, count - i);
			if (num <= 0)
			{
				return false;
			}
		}
		return true;
	}
}
