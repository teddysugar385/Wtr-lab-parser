using System.Collections.Generic;

namespace Exuvia;

internal sealed class ArchiveInfo
{
	internal string Path;

	internal string FileName;

	internal long Len;

	internal string Error;

	internal bool IsFolder;

	internal bool Failed;

	internal bool HasDll;

	internal string Icon;

	internal readonly List<string> Dlls = new List<string>();

	internal readonly List<ArchivePack> Packs = new List<ArchivePack>();

	internal bool AllInstalled
	{
		get
		{
			if (Packs.Count == 0)
			{
				return false;
			}
			foreach (ArchivePack pack in Packs)
			{
				if (!pack.Installed)
				{
					return false;
				}
			}
			return true;
		}
	}
}
