using System;
using UnityEngine;

namespace Exuvia;

// [iOS r7] shared pacing for heavy main-thread work on touch devices.
// On iPhone the plugin runs under the Mono interpreter (no JIT), and Unity's
// native Texture2D.LoadImage still costs hundreds of ms for a 4096x4096 skin
// atlas. r6 decoded one texture per frame, which on a big skin meant a burst
// of multi-hundred-ms hitches back to back - the game looked frozen. Every
// heavy decode now goes through this gate: after one decode the mod stays
// quiet for a moment and lets the game run frames in between.
internal static class MobileUtil
{
	// [iOS r7] largest skin texture side uploaded on mobile. Customizer atlases
	// use normalised UVs, so a 4096x4096 atlas scaled to 2048x2048 maps every
	// sprite identically and uses 4x less memory (a big skin drops from ~1.1 GB
	// to ~0.3 GB, which matters on phones).
	internal const int MaxTex = 2048;

	private const float Cooldown = 0.35f;

	private static float nextAt;

	internal static bool Due()
	{
		return !Plugin.Mobile || Time.realtimeSinceStartup >= nextAt;
	}

	internal static void Paid(float cooldown = Cooldown)
	{
		if (Plugin.Mobile)
		{
			nextAt = Time.realtimeSinceStartup + cooldown;
		}
	}

	internal static void Reset()
	{
		nextAt = 0f;
	}

	internal static Texture2D Cap(Texture2D src, int max = MaxTex)
	{
		if (src == null || !Plugin.Mobile)
		{
			return src;
		}
		int w = src.width;
		int h = src.height;
		if (w <= max && h <= max)
		{
			return src;
		}
		RenderTexture rt = null;
		Texture2D dst = null;
		RenderTexture prev = RenderTexture.active;
		try
		{
			float k = (float)max / (float)Mathf.Max(w, h);
			int nw = Mathf.Max(1, Mathf.RoundToInt((float)w * k));
			int nh = Mathf.Max(1, Mathf.RoundToInt((float)h * k));
			rt = RenderTexture.GetTemporary(nw, nh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
			rt.filterMode = FilterMode.Bilinear;
			Graphics.Blit(src, rt);
			RenderTexture.active = rt;
			dst = new Texture2D(nw, nh, TextureFormat.RGBA32, mipChain: false);
			dst.ReadPixels(new Rect(0f, 0f, (float)nw, (float)nh), 0, 0);
			dst.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			RenderTexture.active = prev;
			RenderTexture.ReleaseTemporary(rt);
			rt = null;
			UnityEngine.Object.Destroy(src);
			return dst;
		}
		catch (Exception)
		{
			RenderTexture.active = prev;
			if (rt != null)
			{
				RenderTexture.ReleaseTemporary(rt);
			}
			if (dst != null)
			{
				UnityEngine.Object.Destroy(dst);
			}
			return src;
		}
	}
}
