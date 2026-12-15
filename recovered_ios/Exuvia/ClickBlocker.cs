using System;
using UnityEngine;
using UnityEngine.UI;

namespace Exuvia;

internal sealed class ClickBlocker
{
	private GameObject root;

	internal void Show()
	{
		try
		{
			if (root == null)
			{
				Build();
			}
			root.SetActive(value: true);
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("Exuvia: не удалось поставить защиту от кликов: " + ex.Message);
		}
	}

	internal void Hide()
	{
		if (root != null)
		{
			root.SetActive(value: false);
		}
	}

	private void Build()
	{
		root = new GameObject("Exuvia.ClickBlocker");
		UnityEngine.Object.DontDestroyOnLoad(root);
		Canvas canvas = root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 32767;
		root.AddComponent<GraphicRaycaster>();
		GameObject gameObject = new GameObject("Wall", typeof(RectTransform));
		gameObject.transform.SetParent(root.transform, worldPositionStays: false);
		RectTransform obj = (RectTransform)gameObject.transform;
		obj.anchorMin = Vector2.zero;
		obj.anchorMax = Vector2.one;
		obj.offsetMin = Vector2.zero;
		obj.offsetMax = Vector2.zero;
		Image image = gameObject.AddComponent<Image>();
		image.color = new Color(0f, 0f, 0f, 0.004f);
		image.raycastTarget = true;
	}
}
