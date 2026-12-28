using System;
using KERBALISM.KsmGui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KERBALISM
{
	// Render beside the clicked control, outside either scroll view's mask.
	internal sealed class ManagementPopup
	{
		private KsmGuiVerticalLayout panel;
		private readonly Action<Action> dispatch;
		private RectTransform anchor;
		private readonly Vector3[] corners = new Vector3[4];

		internal ManagementPopup(Action<Action> dispatch) => this.dispatch = dispatch;

		internal bool Hovered => panel != null && RectTransformUtility.RectangleContainsScreenPoint(
			panel.TopTransform, Input.mousePosition, KsmGuiMasterController.Instance.Canvas.worldCamera);

		internal void Open(RectTransform target, Action<Action<string, Action>> build)
		{
			Close();
			if (target == null) return;
			anchor = target;
			panel = new KsmGuiVerticalLayout(null, 0, 5, 5, 2, 2);
			panel.TopTransform.SetParent(KsmGuiMasterController.Instance.KsmGuiTransform, false);
			panel.TopTransform.pivot = new Vector2(0f, 1f);
			var background = panel.TopObject.AddComponent<Image>();
			background.color = Color.black;
			var border = panel.TopObject.AddComponent<Outline>();
			border.effectColor = Color.white;
			border.effectDistance = Vector2.one;
			panel.TopObject.AddComponent<KsmGuiWindow.KsmGuiInputLock>().rectTransform = panel.TopTransform;
			float height = 4f;
			float width = 45f;
			var canvas = KsmGuiMasterController.Instance.KsmGuiTransform;
			build((caption, action) =>
			{
				var entry = new KsmGuiText(panel, caption, alignement: TextAlignmentOptions.MidlineLeft);
				Vector2 preferred = entry.TextComponent.GetPreferredValues(caption, Mathf.Max(1f, canvas.rect.width - 12f), Mathf.Infinity);
				int rowHeight = Mathf.Max(18, Mathf.CeilToInt(preferred.y) + 3);
				entry.SetLayoutElement(true, false, 0, rowHeight, 0, rowHeight);
				width = Mathf.Max(width, preferred.x + 12f);
				height += rowHeight;
				var button = entry.TopObject.AddComponent<Button>();
				button.targetGraphic = entry.TextComponent;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				var colors = button.colors;
				colors.highlightedColor = Lib.KolorToColor(Lib.Kolor.Yellow);
				button.colors = colors;
				button.onClick.AddListener(() => { Close(); dispatch(action); });
			});
			panel.TopTransform.sizeDelta = new Vector2(Mathf.Min(Mathf.Ceil(width), canvas.rect.width), height);
			KsmGuiTooltipController.Instance.HideTooltip();
			Position();
		}

		internal void Update()
		{
			if (panel == null) return;
			if (anchor == null || !anchor.gameObject.activeInHierarchy || Input.GetKeyDown(KeyCode.Escape)
				|| ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) && !Hovered))
				Close();
			else Position();
		}

		private void Position()
		{
			var canvas = KsmGuiMasterController.Instance.KsmGuiTransform;
			anchor.GetWorldCorners(corners);
			Vector2 left = canvas.InverseTransformPoint(corners[1]);
			Vector2 right = canvas.InverseTransformPoint(corners[2]);
			Vector2 size = panel.TopTransform.rect.size;
			Rect bounds = canvas.rect;
			float x = left.x - size.x;
			if (x < bounds.xMin) x = right.x;
			panel.TopTransform.localPosition = new Vector3(
				Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x)),
				Mathf.Clamp(left.y + size.y * 0.5f, Mathf.Min(bounds.yMax, bounds.yMin + size.y), bounds.yMax), 0);
		}

		internal void Close()
		{
			if (panel == null) return;
			panel.TopObject.SetActive(false);
			UnityEngine.Object.Destroy(panel.TopObject);
			panel = null;
			anchor = null;
		}
	}
}
