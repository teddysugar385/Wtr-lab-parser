namespace Exuvia;

internal sealed class SpriteFile
{
	internal string Path;

	internal string Name;

	internal string Collection = "";

	internal string Atlas = "";

	internal char Anchor;

	internal int PivotX = -1;

	internal int PivotY = -1;

	internal long Len;

	internal long Ticks;

	private int width;

	private int height;

	private bool sized;

	internal bool HasPivot
	{
		get
		{
			if (PivotX >= 0)
			{
				return PivotY >= 0;
			}
			return false;
		}
	}

	internal int Width
	{
		get
		{
			Size();
			return width;
		}
	}

	internal int Height
	{
		get
		{
			Size();
			return height;
		}
	}

	internal bool Readable
	{
		get
		{
			Size();
			if (width > 0)
			{
				return height > 0;
			}
			return false;
		}
	}

	private void Size()
	{
		if (!sized)
		{
			sized = true;
			if (!PngSizes.Get(Path, Len, Ticks, out width, out height))
			{
				width = (height = 0);
			}
		}
	}
}
