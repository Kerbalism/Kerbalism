using KERBALISM.KsmGui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KERBALISM
{
	/// <summary>One non-interactive, wrapping label for the existing K3 message queue.</summary>
	internal sealed class ManagementNotification : KsmGuiBase
	{
		private readonly KsmGuiText label;
		private Vector2 lastCanvas;

		internal ManagementNotification() : base(null)
		{
			TopTransform.SetParentFixScale(KsmGuiMasterController.Instance.KsmGuiTransform);
			TopTransform.SetAnchorsAndPosition(TextAnchor.LowerCenter, TextAnchor.LowerCenter);
			var background = TopObject.AddComponent<Image>();
			background.color = new Color(0f, 0f, 0f, 0.88f);
			background.raycastTarget = false;
			label = new KsmGuiText(this, string.Empty, alignement: TextAlignmentOptions.Center);
			label.TextComponent.raycastTarget = false;
			label.TopTransform.anchorMin = Vector2.zero;
			label.TopTransform.anchorMax = Vector2.one;
			label.TopTransform.offsetMin = new Vector2(8f, 5f);
			label.TopTransform.offsetMax = new Vector2(-8f, -5f);
		}

		internal void Show(string message)
		{
			Vector2 canvas = KsmGuiMasterController.Instance.KsmGuiTransform.rect.size;
			if (Enabled && lastCanvas == canvas && label.TextComponent.text == message) return;
			Enabled = true;
			lastCanvas = canvas;
			label.TextComponent.text = message;
			float maxWidth = Mathf.Max(1f, Mathf.Min(520f, canvas.x - 36f));
			float width = Mathf.Min(maxWidth, Mathf.Ceil(label.TextComponent.GetPreferredValues(message).x));
			float height = Mathf.Ceil(label.TextComponent.GetPreferredValues(message, width, Mathf.Infinity).y) + 10f;
			TopTransform.sizeDelta = new Vector2(width + 16f, height);
			TopTransform.anchoredPosition = new Vector2(0f, Mathf.Max(0f, Mathf.Min(266f, canvas.y * 0.34f, canvas.y - height)));
			TopTransform.SetAsLastSibling();
		}
	}
}
