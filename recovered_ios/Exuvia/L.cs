using UnityEngine;

namespace Exuvia;

internal static class L
{
	internal static string Mode = "auto";

	internal static bool IsRu
	{
		get
		{
			if (Mode == "ru")
			{
				return true;
			}
			if (Mode == "en")
			{
				return false;
			}
			SystemLanguage systemLanguage = Application.systemLanguage;
			if (systemLanguage != SystemLanguage.Russian && systemLanguage != SystemLanguage.Ukrainian)
			{
				return systemLanguage == SystemLanguage.Belarusian;
			}
			return true;
		}
	}

	internal static string T(string ru, string en)
	{
		if (!IsRu)
		{
			return en;
		}
		return ru;
	}
}
