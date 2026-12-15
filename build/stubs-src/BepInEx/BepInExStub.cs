using System;
using UnityEngine;

namespace BepInEx
{
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
	public class BepInPlugin : Attribute
	{
		public BepInPlugin(string GUID, string Name, string Version)
		{
		}
	}

	[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
	public class BepInIncompatibility : Attribute
	{
		public BepInIncompatibility(string incompatibilityGUID)
		{
		}
	}

	public abstract class BaseUnityPlugin : MonoBehaviour
	{
		public Logging.ManualLogSource Logger { get; protected set; }

		public Configuration.ConfigFile Config { get; protected set; }

		protected BaseUnityPlugin()
		{
			Logger = new Logging.ManualLogSource();
			Config = new Configuration.ConfigFile();
		}
	}

	public static class Paths
	{
		public static string BepInExRootPath { get; private set; }

		public static string GameRootPath { get; private set; }

		public static string PluginPath { get; private set; }

		public static string ConfigPath { get; private set; }

		public static string CachePath { get; private set; }
	}
}

namespace BepInEx.Logging
{
	public class ManualLogSource
	{
		public void LogInfo(object data)
		{
		}

		public void LogWarning(object data)
		{
		}

		public void LogError(object data)
		{
		}

		public void LogMessage(object data)
		{
		}

		public void LogDebug(object data)
		{
		}
	}
}

namespace BepInEx.Bootstrap
{
	public class PluginInfo
	{
	}

	public static class Chainloader
	{
		public static System.Collections.Generic.Dictionary<string, PluginInfo> PluginInfos { get; } = new System.Collections.Generic.Dictionary<string, PluginInfo>();
	}
}

namespace BepInEx.Configuration
{
	public class ConfigEntry<T>
	{
		public T Value { get; set; }

		public event EventHandler SettingChanged;

		public ConfigEntry()
		{
		}
	}

	public abstract class AcceptableValueBase
	{
	}

	public class AcceptableValueList<T> : AcceptableValueBase
	{
		public AcceptableValueList(params T[] acceptableValues)
		{
		}
	}

	public class AcceptableValueRange<T> : AcceptableValueBase
	{
		public AcceptableValueRange(T minValue, T maxValue)
		{
		}
	}

	public class ConfigDescription
	{
		public ConfigDescription(string description, AcceptableValueBase acceptableValues = null, params object[] tags)
		{
		}
	}

	public struct KeyboardShortcut
	{
		public KeyboardShortcut(UnityEngine.KeyCode mainKey, params UnityEngine.KeyCode[] modifiers)
		{
		}

		public bool IsDown()
		{
			return false;
		}

		public override string ToString()
		{
			return "";
		}
	}

	public class ConfigFile
	{
		public void Reload()
		{
		}

		public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description = null)
		{
			return new ConfigEntry<T>();
		}

		public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, ConfigDescription description)
		{
			return new ConfigEntry<T>();
		}
	}
}
