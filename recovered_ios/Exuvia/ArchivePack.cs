namespace Exuvia;

internal sealed class ArchivePack
{
	internal SkinKind Kind;

	internal string Name;

	internal string Prefix;

	internal string Marker = "";

	internal string Target;

	internal int Files;

	internal long Bytes;

	internal bool Installed;
}
