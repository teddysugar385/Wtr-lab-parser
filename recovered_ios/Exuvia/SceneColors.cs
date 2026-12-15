using System.Collections.Generic;

namespace Exuvia;

internal sealed class SceneColors
{
	internal readonly List<ColorRule> Renderer = new List<ColorRule>();

	internal readonly List<ColorRule> Particle = new List<ColorRule>();

	internal readonly List<string> Groups = new List<string>();

	internal float[] Ambient;

	internal bool Empty
	{
		get
		{
			if (Renderer.Count == 0 && Particle.Count == 0)
			{
				return Ambient == null;
			}
			return false;
		}
	}
}
