using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KERBALISM.KsmGui
{
	public class KsmGuiTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
	{
		private string tooltipText;
		private Func<string> content;
		private bool hovering;

		public void OnPointerEnter(PointerEventData eventData)
		{
			hovering = true;
			KsmGuiTooltipController.Instance.ShowTooltip(content != null ? content() : tooltipText);
		}

		public void OnPointerExit(PointerEventData eventData) => Hide();
		private void OnDisable() => Hide();

		private void Hide()
		{
			if (hovering && KsmGuiTooltipController.Instance != null)
				KsmGuiTooltipController.Instance.HideTooltip();
			hovering = false;
		}

		public void SetTooltipText(string text) => SetContent(text, null);

		internal void SetContent(string text, Func<string> onHover)
		{
			if (onHover == null && content == null && tooltipText == text) return;
			tooltipText = text;
			content = onHover;
			if (hovering) KsmGuiTooltipController.Instance.ShowTooltip(content != null ? content() : tooltipText);
		}
	}
}
