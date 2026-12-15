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

		public HarmonyMethod(Type methodType, string methodName, Type[] argumentTypes = null)
		{
		}
	}

	public class Harmony
	{
		public Harmony(string id)
		{
		}

		public MethodInfo Patch(MethodBase original, HarmonyMethod prefix = null, HarmonyMethod postfix = null, HarmonyMethod transpiler = null, HarmonyMethod finalizer = null, HarmonyMethod ilmanipulator = null)
		{
			return null;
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
