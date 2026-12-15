using System;

namespace Exuvia;

internal sealed class ColorRule
{
	internal readonly float[] Old = new float[4];

	internal readonly float[] New = new float[4];

	internal float Tol = 0.05f;

	internal bool Particle;

	internal bool Matches(float r, float g, float b, float a)
	{
		if (Math.Abs(r - Old[0]) <= Tol && Math.Abs(g - Old[1]) <= Tol && Math.Abs(b - Old[2]) <= Tol)
		{
			return Math.Abs(a - Old[3]) <= Tol;
		}
		return false;
	}
}
