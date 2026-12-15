using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Exuvia;

internal static class RecolorEngine
{
	private sealed class SrRec
	{
		internal SpriteRenderer Sr;

		internal Color Vanilla;
	}

	private sealed class PsRec
	{
		internal ParticleSystem Ps;

		internal Color Vanilla;
	}

	private const float CondEvery = 0.5f;

	private const float ApplyEvery = 2f;

	internal static bool Enabled = true;

	private static SceneColors rules = new SceneColors();

	private static string state = "";

	private static readonly Dictionary<int, SrRec> appliedSr = new Dictionary<int, SrRec>();

	private static readonly Dictionary<int, PsRec> appliedPs = new Dictionary<int, PsRec>();

	private static bool ambientApplied;

	private static Color ambLight;

	private static Color ambSky;

	private static Color ambEquator;

	private static Color ambGround;

	private static float nextCond;

	private static float nextApply;

	internal static int AppliedCount => appliedSr.Count + appliedPs.Count;

	internal static void Request()
	{
		nextCond = 0f;
		nextApply = 0f;
	}

	internal static void Tick()
	{
		float unscaledTime = Time.unscaledTime;
		try
		{
			if (unscaledTime >= nextCond)
			{
				nextCond = unscaledTime + 0.5f;
				string text = "";
				try
				{
					text = SceneManager.GetActiveScene().name ?? "";
				}
				catch (Exception)
				{
				}
				CondCtx ctx = SpriteEngine.MakeCtx();
				string text2 = (Enabled ? (StitchStore.State(ctx) + "|" + text) : "off");
				if (text2 != state)
				{
					state = text2;
					RestoreAll();
					rules = (Enabled ? StitchStore.BuildSceneColors(ctx, text) : new SceneColors());
					nextApply = 0f;
					if (!rules.Empty)
					{
						Plugin.Log.LogInfo("Exuvia: перекраска сцены " + text + ": правил для спрайтов " + rules.Renderer.Count + ", для частиц " + rules.Particle.Count + ((rules.Ambient != null) ? ", общий свет" : ""));
					}
				}
			}
			if (!rules.Empty)
			{
				if (rules.Ambient != null)
				{
					EnforceAmbient();
				}
				if (unscaledTime >= nextApply)
				{
					nextApply = unscaledTime + 2f;
					Apply();
				}
			}
		}
		catch (Exception ex2)
		{
			Plugin.Log.LogError("Exuvia: ошибка при перекраске сцены: " + ex2);
		}
	}

	private static void Apply()
	{
		int num = 0;
		if (rules.Renderer.Count > 0)
		{
			SpriteRenderer[] array = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (SpriteRenderer spriteRenderer in array)
			{
				if (spriteRenderer == null || !SceneOwned(spriteRenderer.gameObject))
				{
					continue;
				}
				int instanceID = spriteRenderer.GetInstanceID();
				if (!appliedSr.ContainsKey(instanceID))
				{
					Color color = spriteRenderer.color;
					ColorRule colorRule = Match(rules.Renderer, color);
					if (colorRule != null && (rules.Groups.Count <= 0 || InGroups(spriteRenderer.transform)))
					{
						SrRec srRec = new SrRec();
						srRec.Sr = spriteRenderer;
						srRec.Vanilla = color;
						appliedSr[instanceID] = srRec;
						spriteRenderer.color = ToColor(colorRule.New);
						num++;
					}
				}
			}
		}
		if (rules.Particle.Count > 0)
		{
			ParticleSystem[] array2 = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (ParticleSystem particleSystem in array2)
			{
				if (particleSystem == null || !SceneOwned(particleSystem.gameObject))
				{
					continue;
				}
				int instanceID2 = particleSystem.GetInstanceID();
				if (appliedPs.ContainsKey(instanceID2))
				{
					continue;
				}
				ParticleSystem.MainModule main = particleSystem.main;
				ParticleSystem.MinMaxGradient startColor = main.startColor;
				if (startColor.mode == ParticleSystemGradientMode.Color)
				{
					Color color2 = startColor.color;
					ColorRule colorRule2 = Match(rules.Particle, color2);
					if (colorRule2 != null)
					{
						PsRec psRec = new PsRec();
						psRec.Ps = particleSystem;
						psRec.Vanilla = color2;
						appliedPs[instanceID2] = psRec;
						main.startColor = new ParticleSystem.MinMaxGradient(ToColor(colorRule2.New));
						num++;
					}
				}
			}
		}
		if (num > 0)
		{
			Plugin.Log.LogInfo("Exuvia: перекрашено объектов сцены: " + num);
		}
	}

	private static ColorRule Match(List<ColorRule> list, Color color)
	{
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].Matches(color.r, color.g, color.b, color.a))
			{
				return list[i];
			}
		}
		return null;
	}

	private static Color ToColor(float[] c)
	{
		return new Color(c[0], c[1], c[2], c[3]);
	}

	private static bool SceneOwned(GameObject obj)
	{
		return !string.Equals(obj.scene.name, "DontDestroyOnLoad", StringComparison.Ordinal);
	}

	private static bool InGroups(Transform node)
	{
		string text = node.name;
		Transform parent = node.parent;
		while (parent != null)
		{
			text = parent.name + "/" + text;
			parent = parent.parent;
		}
		foreach (string group in rules.Groups)
		{
			if (text.IndexOf(group, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return true;
			}
		}
		return false;
	}

	private static void EnforceAmbient()
	{
		Color color = ToColor(rules.Ambient);
		if (!ambientApplied || !(RenderSettings.ambientLight == color))
		{
			ambLight = RenderSettings.ambientLight;
			ambSky = RenderSettings.ambientSkyColor;
			ambEquator = RenderSettings.ambientEquatorColor;
			ambGround = RenderSettings.ambientGroundColor;
			SetAmbient(color, color, color, color);
			ambientApplied = true;
		}
	}

	private static void SetAmbient(Color light, Color sky, Color equator, Color ground)
	{
		RenderSettings.ambientLight = light;
		RenderSettings.ambientSkyColor = sky;
		RenderSettings.ambientEquatorColor = equator;
		RenderSettings.ambientGroundColor = ground;
		Shader.SetGlobalColor("unity_AmbientSky", sky);
		Shader.SetGlobalColor("unity_AmbientEquator", equator);
		Shader.SetGlobalColor("unity_AmbientGround", ground);
	}

	private static void RestoreAll()
	{
		foreach (SrRec value in appliedSr.Values)
		{
			if (value.Sr != null)
			{
				value.Sr.color = value.Vanilla;
			}
		}
		appliedSr.Clear();
		foreach (PsRec value2 in appliedPs.Values)
		{
			if (!(value2.Ps == null))
			{
				ParticleSystem.MainModule main = value2.Ps.main;
				main.startColor = new ParticleSystem.MinMaxGradient(value2.Vanilla);
			}
		}
		appliedPs.Clear();
		if (ambientApplied)
		{
			ambientApplied = false;
			if (rules.Ambient != null && RenderSettings.ambientLight == ToColor(rules.Ambient))
			{
				SetAmbient(ambLight, ambSky, ambEquator, ambGround);
			}
		}
	}
}
