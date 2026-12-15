using UnityEngine;
using UnityEngine.UI;

namespace Exuvia;

internal sealed class T2DWake : MonoBehaviour
{
	private SpriteRenderer sr;

	private Image img;

	private int id;

	private bool looked;

	private void OnEnable()
	{
		if (!looked)
		{
			looked = true;
			sr = GetComponent<SpriteRenderer>();
			if (sr == null)
			{
				img = GetComponent<Image>();
			}
			id = ((sr != null) ? sr.GetInstanceID() : ((img != null) ? img.GetInstanceID() : 0));
		}
		T2DEngine.Woke(sr, img);
	}

	private void OnDisable()
	{
		if (id != 0)
		{
			T2DEngine.Slept(id);
		}
	}
}
