using System;
using System.Reflection;

namespace HarmonyLib
{
	public class HarmonyMethod
	{
		public HarmonyMethod()
		{
		}

		public HarmonyMethod(MethodInfo method)
		{
		}

		public HarmonyMethod(Type type, string methodName)
		{
		}
	}

	public class Harmony
	{
		public Harmony(string id)
		{
		}

		public void Patch(MethodBase original, HarmonyMethod prefix = null, HarmonyMethod postfix = null)
		{
		}
	}

	public static class AccessTools
	{
		public static MethodInfo PropertySetter(Type type, string name)
		{
			return null;
		}

		public static MethodInfo Method(Type type, string name)
		{
			return null;
		}
	}
}
