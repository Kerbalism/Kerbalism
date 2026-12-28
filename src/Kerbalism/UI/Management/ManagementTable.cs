using System;
using System.Collections.Generic;
using KERBALISM.KsmGui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
		private CellButton hovered;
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

		// Part highlights expire every frame, independently of the telemetry refresh interval.
		internal void UpdateHover() => hovered?.Hover?.Invoke();

		internal void Line(int height = 17, bool header = false, Color? background = null)
		{
			if (rowCount == rows.Count) rows.Add(new Row(parent, this));
			current = rows[rowCount++];
			current.Start(height, background ?? (header ? Color.black : Color.clear));
		}

		internal void Cell(string text, int width = 0, string tip = null, Action click = null,
			Texture2D icon = null, Color? tint = null, bool center = false, Color? fill = null,
			int iconSize = 16, Func<string> hoverTip = null, Action hover = null, Action rightClick = null,
			bool wrap = false, int reservedWidth = 0)
		{
			int size = Mathf.Max(1, Mathf.RoundToInt(iconSize * Mathf.Min(1f, ColumnScale)));
			// Leave room for the scrollbar, cell padding and any other fixed-width cells.
			float space = width > 0 ? width * ColumnScale - 4f : ColumnScale * (360f - reservedWidth) - 16f;
			float maxWidth = wrap ? Mathf.Max(1f, space - (icon != null ? size + 2 : 0)) : Mathf.Infinity;
			current.Add(text, width == 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(width * ColumnScale)), tip, click, icon, tint ?? Color.white,
				center, fill ?? Color.clear, size, hoverTip, hover, rightClick, maxWidth);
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

		internal void Field(string label, string value, string tip = null, Action click = null, int labelWidth = 142)
		{
			Line(background: KsmGuiStyle.boxColor);
			Cell(label, labelWidth, tip, click, wrap: true);
			Cell(value, tip: tip, click: click, wrap: true, reservedWidth: labelWidth);
		}

		/// <summary>Full-width text for descriptions, notifications and empty states.</summary>
		internal void Paragraph(string text, Color? background = null)
		{
			Line(background: background);
			Cell(text, wrap: true);
		}

		internal void Finish()
		{
			ContentHeight = 0;
			for (int i = 0; i < rowCount; i++) ContentHeight += rows[i].Finish();
			for (int i = rowCount; i < rows.Count && rows[i].Enabled; i++)
			{
				rows[i].Hide();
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
				bool center, Color fill, int size, Func<string> hoverTip, Action hover, Action rightClick, float maxWidth)
			{
				if (cellCount == cells.Count) cells.Add(new TableCell(this, table));
				int cellHeight = cells[cellCount++].Bind(text, width, tip, click, icon, color, center, fill, size, hoverTip, hover, rightClick, maxWidth);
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
					cells[i].Hide();
					table.LayoutChanged = true;
				}
				return height;
			}

			internal void Hide()
			{
				Enabled = false;
				for (int i = 0; i < cellCount; ++i) cells[i].Hide();
			}
		}

		private sealed class CellButton : Button
		{
			internal ManagementTable Table;
			internal Action Hover, RightClick;

			public override void OnPointerEnter(PointerEventData data)
			{
				base.OnPointerEnter(data);
				Table.hovered = this;
			}

			public override void OnPointerExit(PointerEventData data)
			{
				base.OnPointerExit(data);
				if (Table.hovered == this) Table.hovered = null;
			}

			protected override void OnDisable()
			{
				if (Table != null && Table.hovered == this) Table.hovered = null;
				base.OnDisable();
			}

			public override void OnPointerClick(PointerEventData data)
			{
				if (data.button == PointerEventData.InputButton.Right && RightClick != null)
				{
					Table.dispatch(RightClick);
					data.Use();
					return;
				}
				base.OnPointerClick(data);
			}
		}

		private sealed class TableCell : KsmGuiHorizontalLayout
		{
			private readonly KsmGuiText label;
			private readonly CellButton button;
			private readonly ManagementTable table;
			private readonly KsmGuiTooltip tooltip;
			private readonly Func<string> clippedLabel;
			private KsmGuiIcon image;
			private RawImage linkMark, dataMark;
			private Action action;
			private Vector2 preferredTextSize;
			private float measuredWidth;

			internal TableCell(KsmGuiBase parent, ManagementTable table) : base(parent, 2, 2, 2, 0, 0, TextAnchor.MiddleLeft)
			{
				this.table = table;
				Image hitArea = TopObject.AddComponent<Image>();
				button = TopObject.AddComponent<CellButton>();
				button.Table = table;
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
				bool center, Color fill, int size, Func<string> hoverTip, Action hover, Action rightClick, float maxWidth)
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
				button.Hover = hover;
				button.RightClick = rightClick;
				button.interactable = click != null || rightClick != null;
				var colors = button.colors;
				if (colors.normalColor != fill)
				{
					colors.normalColor = colors.selectedColor = colors.disabledColor = fill;
					button.colors = colors;
				}
				bool hasLabel = !string.IsNullOrEmpty(text);
				if (hasLabel != label.Enabled) { label.Enabled = hasLabel; table.LayoutChanged = true; }
				if (hasLabel && (label.TextComponent.text != text || maxWidth != measuredWidth))
				{
					measuredWidth = maxWidth;
					label.TextComponent.enableWordWrapping = !float.IsInfinity(maxWidth);
					label.TextComponent.text = text;
					preferredTextSize = label.TextComponent.GetPreferredValues(maxWidth, Mathf.Infinity);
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

			// A pooled row can outlive the vessel or part behind its previous callbacks.
			internal void Hide()
			{
				Enabled = false;
				action = button.Hover = button.RightClick = null;
				tooltip.SetContent(null, null);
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
