using System;
using KERBALISM.KsmGui;
using UnityEngine;
using UnityEngine.UI;

namespace KERBALISM
{
	/// <summary>Draggable KsmGui host for independent K3 panels such as body information and part configuration.</summary>
	internal sealed class ManagementPanelWindow
	{
		private readonly KsmGuiWindow window;
		private readonly ManagementTable header, content;
		private readonly KsmGuiVerticalScrollView scroll;
		private readonly ScrollRect rect;
		private bool resetScroll = true;
		private float nextRefresh;

		internal ManagementPanelWindow(Rect position, Action closed)
		{
			window = new KsmGuiWindow(KsmGuiWindow.LayoutGroupType.Vertical, isDraggable: true,
				screenAnchor: TextAnchor.UpperLeft, windowPivot: TextAnchor.UpperLeft);
			window.OnClose = closed;
			window.SizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
			window.TopTransform.anchoredPosition = new Vector2(position.x, -position.y) / Scale;
			var title = new KsmGuiVerticalLayout(window);
			title.SetLayoutElement(true);
			header = new ManagementTable(title, Dispatch);
			scroll = new KsmGuiVerticalScrollView(window, 0, 0, 0, 0, 0);
			scroll.TopObject.GetComponent<Image>().color = Color.clear;
			rect = scroll.TopObject.GetComponent<ScrollRect>();
			rect.movementType = ScrollRect.MovementType.Clamped;
			content = new ManagementTable(scroll, Dispatch);
		}

		private static float Scale => Mathf.Max(0.1f, KsmGuiMasterController.Instance.Canvas.scaleFactor);

		internal void Close() => window.Close();

		internal void ResetScroll()
		{
			resetScroll = true;
			nextRefresh = 0f;
		}

		private void Dispatch(Action action)
		{
			if (action == null || !window.TopObject.activeInHierarchy) return;
			nextRefresh = 0f;
			action();
		}

		/// <summary>Update hover/drag state every frame, even when the panel data is unchanged.</summary>
		internal bool NeedsRefresh(ref Rect position)
		{
			if (!window.TopObject.activeInHierarchy) { nextRefresh = 0f; return false; }
			var pos = window.TopTransform.anchoredPosition * Scale;
			position.position = new Vector2(Mathf.Max(0, pos.x), Mathf.Max(0, -pos.y));
			if (RectTransformUtility.RectangleContainsScreenPoint(window.TopTransform, Input.mousePosition,
				KsmGuiMasterController.Instance.Canvas.worldCamera))
			{
				GameSettings.AXIS_MOUSEWHEEL.primary.scale = 0f;
				if (Input.GetMouseButtonDown(1)) { Close(); return false; }
				content.UpdateHover();
			}
			return Time.unscaledTime >= nextRefresh;
		}

		internal void Draw(Panel panel, ref Rect position)
		{
			nextRefresh = Time.unscaledTime + 0.2f;
			float scale = Scale;
			float width = Mathf.Min(ManagementWindow.PreferredWidth, Mathf.Max(80f, Screen.width / scale));
			header.ColumnScale = content.ColumnScale = (width - 10f) / 360f;
			header.Begin();
			header.Line(22, true);
			header.Cell(null, 22);
			header.Cell(Lib.Bold(panel.Title()), center: true);
			header.Cell(null, 22, Local.SCIENCEARCHIVE_closebutton, Close, Textures.KsmGuiTexHeaderClose);
			content.Begin();
			panel.DrawInto(content, header);
			header.Finish();
			content.Finish();

			int height = Math.Min(content.ContentHeight, Math.Max(18, Mathf.FloorToInt(Screen.height * 0.8f / scale - 10f - header.ContentHeight)));
			bool dirty = ManagementWindow.SizeScroll(scroll, rect, content.ContentHeight, height);
			if (!Mathf.Approximately(window.TopTransform.rect.width, width))
			{
				window.TopTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
				dirty = true;
			}
			position.size = new Vector2(width, height + header.ContentHeight + 10f) * scale;
			position.x = Mathf.Clamp(position.x, 0f, Mathf.Max(0f, Screen.width - position.width));
			position.y = Mathf.Clamp(position.y, 0f, Mathf.Max(0f, Screen.height - position.height));
			window.TopTransform.anchoredPosition = new Vector2(position.x, -position.y) / scale;
			if (dirty || header.LayoutChanged || content.LayoutChanged) window.RebuildLayout();
			if (resetScroll)
			{
				rect.StopMovement();
				rect.verticalNormalizedPosition = 1f;
				scroll.Content.anchoredPosition = Vector2.zero;
				resetScroll = false;
			}
		}
	}
}
