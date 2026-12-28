using KERBALISM.KsmGui;
using UnityEngine;

namespace KERBALISM
{
	/// <summary>Keep the archive and the optional experiment panels reachable at any KSP UI scale.</summary>
	internal sealed class ScienceWindowBounds : MonoBehaviour
	{
		internal const int SubjectHeight = 250;
		private const float Margin = 4f;
		private KsmGuiWindow window;
		private KsmGuiVerticalScrollView subjects;

		internal static void Fit(KsmGuiWindow window, KsmGuiVerticalScrollView subjects = null)
		{
			var bounds = window.TopObject.AddOrGetComponent<ScienceWindowBounds>();
			bounds.window = window;
			bounds.subjects = subjects;
		}

		private void LateUpdate()
		{
			RectTransform root = window.TopTransform;
			Rect canvas = ((RectTransform)root.parent).rect;
			Rect rect = root.rect;
			if (rect.width <= 0 || rect.height <= 0 || canvas.width <= 2 * Margin || canvas.height <= 2 * Margin) return;

			// Leave the experiment status and action buttons at the chosen UI scale.
			// The subject list already scrolls, so give it the space left by the other panels.
			float available = canvas.height - 2 * Margin;
			if (subjects != null && subjects.TopObject.activeInHierarchy)
			{
				float fixedHeight = rect.height - subjects.TopTransform.rect.height;
				int height = Mathf.Clamp(Mathf.FloorToInt(available - fixedHeight), 70, SubjectHeight);
				if (subjects.LayoutElement.minHeight != height)
				{
					subjects.LayoutElement.minHeight = height;
					window.RebuildLayout();
				}
			}

			// Only reduce the whole window if even the fixed controls cannot fit.
			float scale = Mathf.Min(1f, Mathf.Min((canvas.width - 2 * Margin) / rect.width, available / rect.height));
			if (!Mathf.Approximately(root.localScale.x, scale)) root.localScale = Vector3.one * scale;
			Vector3 pos = root.localPosition;
			pos.x = Mathf.Clamp(pos.x, canvas.xMin + Margin - rect.xMin * scale, canvas.xMax - Margin - rect.xMax * scale);
			pos.y = Mathf.Clamp(pos.y, canvas.yMin + Margin - rect.yMin * scale, canvas.yMax - Margin - rect.yMax * scale);
			if (root.localPosition != pos) root.localPosition = pos;
		}
	}
}
