using System;
using System.Collections.Generic;
using KERBALISM.KsmGui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KERBALISM
{
	// Rows and their controls survive telemetry refreshes, including the hovered cell.
	internal sealed class ManagementTable
	{
		private readonly KsmGuiBase parent;
		private readonly Action<Action> dispatch;
		private readonly List<Row> rows = new List<Row>();
		private int rowCount;
		private Row current;
		internal int ContentHeight { get; private set; }
		internal float ColumnScale { get; set; } = 1f;
		internal bool LayoutChanged { get; private set; }
		internal RectTransform ClickedCell { get; private set; }

		internal ManagementTable(KsmGuiBase parent, Action<Action> dispatch)
		{
			this.parent = parent;
			this.dispatch = dispatch;
		}

		internal void Begin()
		{
			current = null;
			rowCount = 0;
			ContentHeight = 0;
			LayoutChanged = false;
		}

		internal void Line(int height = 17, bool header = false, Color? background = null)
		{
			if (rowCount == rows.Count) rows.Add(new Row(parent, this));
			current = rows[rowCount++];
			current.Start(height, background ?? (header ? Color.black : Color.clear));
		}

		internal void Cell(string text, int width = 0, string tip = null, Action click = null,
			Texture2D icon = null, Color? tint = null, bool center = false, Color? fill = null,
			int iconSize = 16, Func<string> hoverTip = null)
		{
			int size = Mathf.Max(1, Mathf.RoundToInt(iconSize * Mathf.Min(1f, ColumnScale)));
			current.Add(text, width == 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(width * ColumnScale)), tip, click, icon, tint ?? Color.white,
				center, fill ?? Color.clear, size, hoverTip);
		}

		// Signal, relay and data marks in the original artwork share a single 48x48 canvas.
		internal void SignalOverlays(Texture2D link, Texture2D data, Color dataColor) =>
			current.LastCell.SetOverlays(link, data, dataColor);

		internal void Section(string title, Action toggle = null, string tip = null, Texture2D icon = null)
		{
			if (rowCount > 0) Line(4);
			Line(17, true);
			Cell(title.ToUpperInvariant(), tip: tip, click: toggle, icon: icon, center: icon == null, iconSize: 12);
		}

		internal void Field(string label, string value, string tip = null)
		{
			Line();
			Cell(label, 142, tip);
			Cell(value, tip: tip);
		}

		internal void Finish()
		{
			ContentHeight = 0;
			for (int i = 0; i < rowCount; i++) ContentHeight += rows[i].Finish();
			for (int i = rowCount; i < rows.Count && rows[i].Enabled; i++)
			{
				rows[i].Enabled = false;
				LayoutChanged = true;
			}
		}

		private sealed class Row : KsmGuiHorizontalLayout
		{
			private readonly List<TableCell> cells = new List<TableCell>();
			private readonly ManagementTable table;
			private readonly Image background;
			private int cellCount;
			private int height;
			internal TableCell LastCell => cells[cellCount - 1];

			internal Row(KsmGuiBase parent, ManagementTable table) : base(parent)
			{
				this.table = table;
				background = TopObject.AddComponent<Image>();
				background.raycastTarget = false;
			}

			internal void Start(int height, Color fill)
			{
				if (!Enabled) { Enabled = true; table.LayoutChanged = true; }
				this.height = height;
				background.color = fill;
				cellCount = 0;
			}

			internal void Add(string text, int width, string tip, Action click, Texture2D icon, Color color,
				bool center, Color fill, int size, Func<string> hoverTip)
			{
				if (cellCount == cells.Count) cells.Add(new TableCell(this, table));
				int cellHeight = cells[cellCount++].Bind(text, width, tip, click, icon, color, center, fill, size, hoverTip);
				height = Math.Max(height, cellHeight);
			}

			internal int Finish()
			{
				if (LayoutElement == null || LayoutElement.preferredHeight != height)
				{
					SetLayoutElement(true, false, -1, height, -1, height);
					LayoutElement.flexibleHeight = 0f;
					table.LayoutChanged = true;
				}
				for (int i = cellCount; i < cells.Count && cells[i].Enabled; i++)
				{
					cells[i].Enabled = false;
					table.LayoutChanged = true;
				}
				return height;
			}
		}

		private sealed class TableCell : KsmGuiHorizontalLayout
		{
			private readonly KsmGuiText label;
			private readonly Button button;
			private readonly ManagementTable table;
			private readonly KsmGuiTooltip tooltip;
			private readonly Func<string> clippedLabel;
			private KsmGuiIcon image;
			private RawImage linkMark, dataMark;
			private Action action;
			private Vector2 preferredTextSize;

			internal TableCell(KsmGuiBase parent, ManagementTable table) : base(parent, 2, 2, 2, 0, 0, TextAnchor.MiddleLeft)
			{
				this.table = table;
				Image hitArea = TopObject.AddComponent<Image>();
				button = TopObject.AddComponent<Button>();
				button.targetGraphic = hitArea;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				var colors = ColorBlock.defaultColorBlock;
				colors.normalColor = colors.disabledColor = Color.clear;
				colors.selectedColor = Color.clear;
				colors.highlightedColor = new Color(1f, 1f, 1f, 0.16f);
				colors.pressedColor = new Color(1f, 1f, 1f, 0.26f);
				button.colors = colors;
				button.onClick.AddListener(() =>
				{
					table.ClickedCell = TopTransform;
					table.dispatch(action);
				});
				label = new KsmGuiText(this, string.Empty, null, TextAlignmentOptions.MidlineLeft, false, TextOverflowModes.Ellipsis);
				label.TextComponent.raycastTarget = false;
				label.SetLayoutElement(true, true, 0, 0, 0, 0);
				clippedLabel = () => preferredTextSize.x > label.TopTransform.rect.width ? label.TextComponent.text : null;
				tooltip = TopObject.AddComponent<KsmGuiTooltip>();
			}

			internal int Bind(string text, int width, string tip, Action click, Texture2D texture, Color color,
				bool center, Color fill, int size, Func<string> hoverTip)
			{
				if (!Enabled) { Enabled = true; table.LayoutChanged = true; }
				if (LayoutElement == null || LayoutElement.preferredWidth != width)
				{
					SetLayoutElement(width == 0, true, width, -1, width, 0);
					// A negative flexible width would inherit the child label's flexibility from this layout group.
					LayoutElement.flexibleWidth = width == 0 ? 1f : 0f;
					table.LayoutChanged = true;
				}
				action = click;
				button.interactable = click != null;
				var colors = button.colors;
				if (colors.normalColor != fill)
				{
					colors.normalColor = colors.selectedColor = colors.disabledColor = fill;
					button.colors = colors;
				}
				bool hasLabel = !string.IsNullOrEmpty(text);
				if (hasLabel != label.Enabled) { label.Enabled = hasLabel; table.LayoutChanged = true; }
				if (hasLabel && label.TextComponent.text != text)
				{
					label.TextComponent.text = text;
					// TMP's ellipsis also removes lines that don't fit vertically. Measure with unconstrained
					// width so only explicit line breaks and the active font determine the row height.
					preferredTextSize = label.TextComponent.GetPreferredValues(Mathf.Infinity, Mathf.Infinity);
				}
				label.TextComponent.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
				var anchor = center || !hasLabel ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
				if (LayoutGroup.childAlignment != anchor) { LayoutGroup.childAlignment = anchor; table.LayoutChanged = true; }
				if (texture != null && image == null)
				{
					image = new KsmGuiIcon(this, texture);
					image.Image.raycastTarget = false;
					image.MoveAsFirstChild();
				}
				if (image != null)
				{
					if (image.Enabled != (texture != null)) { image.Enabled = texture != null; table.LayoutChanged = true; }
					if (texture != null && image.LayoutElement.preferredWidth != size)
					{
						image.SetLayoutElement(false, false, size, size, size, size);
						table.LayoutChanged = true;
					}
					image.Image.texture = texture;
					image.SetIconColor(color);
				}
				if (linkMark != null) linkMark.enabled = false;
				if (dataMark != null) dataMark.enabled = false;
				tooltip.SetContent(tip, hoverTip ?? (hasLabel && string.IsNullOrEmpty(tip) ? clippedLabel : null));
				return Math.Max(hasLabel ? Mathf.CeilToInt(preferredTextSize.y) : 0, texture != null ? size : 0);
			}

			internal void SetOverlays(Texture2D link, Texture2D data, Color dataColor)
			{
				SetMark(ref linkMark, link, Color.white);
				SetMark(ref dataMark, data, dataColor);
			}

			private void SetMark(ref RawImage mark, Texture2D texture, Color color)
			{
				if (texture == null) return;
				if (mark == null)
				{
					mark = new GameObject("Signal overlay", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
					mark.gameObject.layer = image.TopObject.layer;
					mark.rectTransform.SetParent(image.TopTransform, false);
					mark.rectTransform.anchorMin = Vector2.zero;
					mark.rectTransform.anchorMax = Vector2.one;
					mark.rectTransform.offsetMin = mark.rectTransform.offsetMax = Vector2.zero;
					mark.raycastTarget = false;
				}
				mark.texture = texture;
				mark.color = color;
				mark.enabled = true;
			}
		}
	}
}
