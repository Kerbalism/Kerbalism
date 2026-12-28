using System;
using KERBALISM.KsmGui;

namespace KERBALISM
{
	// The same K3 producers supply the classic panel and the management views. Only their
	// rendering differs. No GUILayout calls or per-frame IMGUI events are needed here.
	public sealed partial class Panel
	{
		/// <summary>Append the current panel's controls to a retained table, in display order.</summary>
		internal void DrawInto(ManagementTable table, ManagementTable pinned = null, bool showSelectors = true)
		{
			foreach (Header header in headers)
			{
				table.Line(20, true);
				DrawIcon(table, header.leftIcon);
				table.Cell(header.label, tip: header.tooltip, click: header.click, center: true);
				foreach (Icon icon in header.icons) DrawIcon(table, icon);
			}

			foreach (Section section in sections)
			{
				ManagementTable title = section.pin && pinned != null ? pinned : table;
				title.Line(3);
				title.Line(20, true);
				if (showSelectors && section.left != null)
					title.Cell(null, 22, click: section.left, icon: Textures.KsmGuiTexHeaderArrowsLeft, iconSize: 13);
				if (section.expanded.HasValue)
					title.Cell(null, 22, click: section.click, icon: ManagementIcons.Foldout(section.expanded.Value), iconSize: 13);
				title.Cell(Lib.Bold(section.title), click: section.click, center: true,
					wrap: section.expanded.HasValue, reservedWidth: 44);
				if (section.expanded.HasValue) title.Cell(null, 22, click: section.click);
				if (showSelectors && section.right != null)
					title.Cell(null, 22, click: section.right, icon: Textures.KsmGuiTexHeaderArrowsRight, iconSize: 13);

				if (!string.IsNullOrEmpty(section.desc)) table.Paragraph(section.desc, KsmGuiStyle.selectedBoxColor);
				section.SortEntries();
				foreach (Entry entry in section.entries)
				{
					if (entry.selectable)
					{
						bool selected = entry.value == SelectionMark;
						table.Line(22, background: selected ? KsmGuiStyle.selectedBoxColor : KsmGuiStyle.boxColor);
						table.Cell(entry.label, tip: entry.tooltip, click: entry.click, wrap: true, reservedWidth: 22);
						table.Cell(selected ? null : entry.value, 22, entry.tooltip, entry.click,
							selected ? Textures.toggle_green : null, center: true);
						continue;
					}
					if (entry.leftIcon == null && entry.icons.Count == 0 && string.IsNullOrEmpty(entry.value)
						&& entry.click == null && entry.hover == null && entry.rightClick == null && string.IsNullOrEmpty(entry.tooltip))
					{
						if (string.IsNullOrEmpty(entry.label)) table.Line(4);
						else table.Paragraph(entry.label, KsmGuiStyle.boxColor);
						continue;
					}

					table.Line(18, background: KsmGuiStyle.boxColor);
					DrawIcon(table, entry.leftIcon);
					// Allow clicking anywhere on an on/off setting, including its label.
					Action toggle = entry.icons.Count == 1 && string.IsNullOrEmpty(entry.value) ? entry.icons[0].click : null;
					int reserved = (entry.icons.Count + (entry.leftIcon != null ? 1 : 0)) * 22 + (string.IsNullOrEmpty(entry.value) ? 0 : 145);
					table.Cell(entry.label, tip: entry.tooltip, click: entry.click ?? toggle, hover: entry.hover,
						rightClick: entry.rightClick, wrap: true, reservedWidth: reserved);
					if (!string.IsNullOrEmpty(entry.value))
						table.Cell(entry.value, 145, entry.tooltip, entry.click, hover: entry.hover, rightClick: entry.rightClick, wrap: true);
					foreach (Icon icon in entry.icons) DrawIcon(table, icon);
				}
			}
		}

		private static void DrawIcon(ManagementTable table, Icon icon)
		{
			if (icon != null) table.Cell(null, 22, icon.tooltip, icon.click, icon.texture);
		}
	}
}
