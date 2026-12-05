using System;
using System.Collections.Generic;
using UnityEngine;

namespace KERBALISM
{
	// store and render a simple structured ui
	public sealed class Panel
	{
		public enum PanelType
		{
			unknown,
			telemetry,
			data,
			scripts,
			failures,
			config,
			log,
			connection
		}

		public Panel()
		{
			headers = new List<Header>();
			sections = new List<Section>();
			callbacks = new List<Action>();
			win_title = string.Empty;
			min_width = Styles.ScaleWidthFloat(280.0f);
			scroll_only_on_overflow = false;
			paneltype = PanelType.unknown;
		}

		public void Clear()
		{
			headers.Clear();
			sections.Clear();
			win_title = string.Empty;
			min_width = Styles.ScaleWidthFloat(280.0f);
			scroll_only_on_overflow = false;
			paneltype = PanelType.unknown;
			filter = null;
		}

		/// <summary>
		/// Show a collapsible filter section above the scroll view: a section-like header that toggles it, then
		/// a search field and the groups and tags added with AddFilterGroup() / AddFilterTag().
		/// onSearch is called with the new text ("" when empty). activeCount is shown in the header, 0 hides the clear button.
		/// </summary>
		public void SetFilterBar(string title, bool expanded, Action onToggle, string searchId, string placeholder, string searchText, Action<string> onSearch, int activeCount, string clearTooltip, Action onClear)
		{
			filter = new FilterBar
			{
				title = title,
				expanded = expanded,
				onToggle = onToggle,
				searchId = searchId,
				placeholder = placeholder,
				searchText = searchText,
				onSearch = onSearch,
				activeCount = activeCount,
				clearTooltip = clearTooltip,
				onClear = onClear
			};
		}

		public void AddFilterGroup(string title)
		{
			filter?.groups.Add(new FilterGroup { title = title });
		}

		/// <summary>Add a tag to the last filter group. A null click shows the tag as unavailable.</summary>
		public void AddFilterTag(string label, int count, bool isOn, Action click)
		{
			if (filter == null || filter.groups.Count == 0) return;

			string text;
			if (isOn)
				text = Lib.BuildString(Lib.Color(label, Lib.Kolor.Green, true), " ", Lib.Color(count.ToString(), Lib.Kolor.LightGrey));
			else if (click != null)
				text = Lib.BuildString(label, " ", Lib.Color(count.ToString(), Lib.Kolor.LightGrey));
			else
				text = Lib.Color(Lib.BuildString(label, " ", count.ToString()), Lib.Kolor.DarkGrey);

			filter.groups[filter.groups.Count - 1].tags.Add(new FilterTag { text = text, isOn = isOn, click = click, width = -1f });
		}

		public void AddHeader(string label, string tooltip = "", Action click = null)
		{
			Header h = new Header
			{
				label = label,
				tooltip = tooltip,
				click = click,
				icons = new List<Icon>(),
				leftIcon = null
			};
			headers.Add(h);
		}

		///<summary> Sets the last added header or content leading icon (doesn't support sections)</summary>
		public void SetLeftIcon(Texture2D texture, string tooltip = "", Action click = null)
		{
			Icon i = new Icon
			{
				texture = texture,
				tooltip = tooltip,
				click = click
			};

			if (sections.Count > 0)
			{
				Section p = sections[sections.Count - 1];
				p.entries[p.entries.Count - 1].leftIcon = i;
			}
			else if (headers.Count > 0)
			{
				Header h = headers[headers.Count - 1];
				h.leftIcon = i;
			}
		}

		public void AddSection(string title, string desc = "", Action left = null, Action right = null, Boolean sort = false, Action click = null, Boolean pin = false)
		{
			Section p = new Section
			{
				title = title,
				desc = desc,
				left = left,
				right = right,
				click = click,
				pin = pin,
				sort = sort,
				needsSort = false,
				entries = new List<Entry>()
			};
			sections.Add(p);
		}

		public void AddContent(string label, string value = "", string tooltip = "", Action click = null, Action hover = null, Action rightClick = null)
		{
			Entry e = new Entry
			{
				label = label,
				value = value,
				tooltip = tooltip,
				click = click,
				hover = hover,
				rightClick = rightClick,
				selectable = false,
				icons = new List<Icon>()
			};
			if (sections.Count > 0) {
				Section section = sections[sections.Count - 1];
				section.entries.Add(e);
				section.needsSort = section.sort;
			}
		}

		/// <summary>Adds an opt-in, whole-row selectable entry that can grow when its label wraps.</summary>
		public void AddSelectableContent(string label, string value, string tooltip, Action click)
		{
			Entry e = new Entry
			{
				label = label,
				value = value,
				tooltip = tooltip,
				click = click,
				hover = null,
				selectable = true,
				icons = new List<Icon>()
			};
			if (sections.Count > 0)
			{
				Section section = sections[sections.Count - 1];
				section.entries.Add(e);
				section.needsSort = section.sort;
			}
		}

		///<summary> Adds an icon to the last added header or content (doesn't support sections) </summary>
		public void AddRightIcon(Texture2D texture, string tooltip = "", Action click = null)
		{
			Icon i = new Icon
			{
				texture = texture,
				tooltip = tooltip,
				click = click
			};
			if (sections.Count > 0)
			{
				Section p = sections[sections.Count - 1];
				p.entries[p.entries.Count - 1].icons.Add(i);
			}
			else if (headers.Count > 0)
			{
				Header h = headers[headers.Count - 1];
				h.icons.Add(i);
			}
		}

		/// <summary>Render section titles explicitly pinned above the panel scroll view.</summary>
		public void RenderPinned()
		{
			if (filter != null) RenderFilterBar();

			foreach (Section section in sections)
				if (section.pin) RenderSectionTitle(section);
		}

		public void Render()
		{
			// headers
			foreach (Header h in headers)
			{
				GUILayout.BeginHorizontal(Styles.entry_container);
				if (h.leftIcon != null)
				{
					GUILayout.Label(new GUIContent(h.leftIcon.texture, h.leftIcon.tooltip), Styles.left_icon);
					if (h.leftIcon.click != null && Lib.IsClicked())
						callbacks.Add(h.leftIcon.click);
				}
				GUILayout.Label(new GUIContent(h.label, h.tooltip), Styles.entry_label_nowrap);
				if (h.click != null && Lib.IsClicked()) callbacks.Add(h.click);
				foreach (Icon i in h.icons)
				{
					GUILayout.Label(new GUIContent(i.texture, i.tooltip), Styles.right_icon);
					if (i.click != null && Lib.IsClicked()) callbacks.Add(i.click);
				}
				GUILayout.EndHorizontal();
				GUILayout.Space(Styles.ScaleFloat(10.0f));
			}

			// sections
			foreach (Section p in sections)
			{
				if (!p.pin) RenderSectionTitle(p);

				// description
				if (p.desc.Length > 0)
				{
					GUILayout.BeginHorizontal(Styles.desc_container);
					GUILayout.Label(p.desc, Styles.desc);
					GUILayout.EndHorizontal();
				}

				// entries
				if(p.needsSort) {
					p.needsSort = false;
					p.entries.Sort((a, b) => string.Compare(a.label, b.label, StringComparison.Ordinal));
				}
				foreach (Entry e in p.entries)
				{
					// Selectable rows use the same fixed-height container as normal
					// content so Height() matches layout (avoids bottom-row flicker).
					GUILayout.BeginHorizontal(Styles.entry_container);
					if (e.leftIcon != null)
					{
						GUILayout.Label(new GUIContent(e.leftIcon.texture, e.leftIcon.tooltip), Styles.left_icon);
						if (e.leftIcon.click != null && Lib.IsClicked())
							callbacks.Add(e.leftIcon.click);
					}
					if (e.selectable)
						GUILayout.Label(new GUIContent(e.label, e.tooltip), Styles.entry_label_nowrap, GUILayout.Height(Styles.entry_label.fontSize));
					else
						GUILayout.Label(new GUIContent(e.label, e.tooltip), Styles.entry_label, GUILayout.Height(Styles.entry_label.fontSize));
					if (e.hover != null && Lib.IsHover()) callbacks.Add(e.hover);
					if (e.selectable)
						GUILayout.Label(new GUIContent(e.value, e.tooltip), Styles.entry_value, GUILayout.Width(Styles.ScaleWidthFloat(20.0f)), GUILayout.Height(Styles.entry_value.fontSize));
					else
						GUILayout.Label(new GUIContent(e.value, e.tooltip), Styles.entry_value, GUILayout.Height(Styles.entry_value.fontSize));
					if (!e.selectable && e.click != null && Lib.IsClicked()) callbacks.Add(e.click);
					if (!e.selectable && e.rightClick != null && Lib.IsClicked(1))
					{
						callbacks.Add(e.rightClick);
						Event.current.Use();
					}
					if (e.hover != null && Lib.IsHover()) callbacks.Add(e.hover);
					foreach (Icon i in e.icons)
					{
						GUILayout.Label(new GUIContent(i.texture, i.tooltip), Styles.right_icon);
						if (i.click != null && Lib.IsClicked()) callbacks.Add(i.click);
					}
					GUILayout.EndHorizontal();

					if (e.selectable)
					{
						Rect rowRect = GUILayoutUtility.GetLastRect();
						if (Event.current.type == EventType.MouseDown
							&& Event.current.button == 0
							&& rowRect.Contains(Event.current.mousePosition))
						{
							callbacks.Add(e.click);
							Event.current.Use();
						}
						else if (Event.current.type == EventType.Repaint
							&& rowRect.Contains(Event.current.mousePosition))
						{
							Color previousColor = GUI.color;
							GUI.color = new Color(1.0f, 1.0f, 1.0f, 0.12f);
							GUI.DrawTexture(rowRect, Texture2D.whiteTexture);
							GUI.color = previousColor;
						}
						// Slightly roomier gaps between configure dropdown options.
						GUILayout.Space(Styles.ScaleFloat(4.0f));
					}
				}

				// spacing
				GUILayout.Space(Styles.ScaleFloat(10.0f));
			}

			// call callbacks
			if (Event.current.type == EventType.Repaint)
			{
				foreach (Action func in callbacks) func();
				callbacks.Clear();
			}
		}

		void RenderFilterBar()
		{
			// header, same look as the section titles. The empty left icon keeps the title centered.
			GUILayout.BeginHorizontal(Styles.section_container);
			GUILayout.Label(Textures.empty, Styles.left_icon);
			string headerTitle = filter.activeCount > 0
				? Lib.BuildString(filter.title, " ", Lib.Color(Lib.BuildString("(", filter.activeCount.ToString(), ")"), Lib.Kolor.Green, true))
				: filter.title;
			GUILayout.Label(Lib.BuildString(headerTitle, filter.expanded ? "  ▲" : "  ▼"), Styles.section_text);
			bool clearClicked = false;
			if (filter.activeCount > 0)
			{
				GUILayout.Label(new GUIContent(Textures.close, filter.clearTooltip), Styles.right_icon);
				clearClicked = Lib.IsClicked();
				if (clearClicked)
				{
					callbacks.Add(filter.onClear);
					Event.current.Use();
				}
			}
			else
			{
				GUILayout.Label(Textures.empty, Styles.right_icon);
			}
			GUILayout.EndHorizontal();
			if (!clearClicked && Event.current.type == EventType.MouseDown && Event.current.button == 0
				&& GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
			{
				callbacks.Add(filter.onToggle);
				Event.current.Use();
			}

			if (!filter.expanded)
				return;

			// search field
			GUILayout.BeginHorizontal(Styles.filter_bar);
			string shown = filter.searchText.Length == 0 ? filter.placeholder : filter.searchText;
			string typed = Lib.TextFieldPlaceholder(filter.searchId, shown, filter.placeholder, Styles.filter_field);
			string value = typed == filter.placeholder ? string.Empty : typed;
			if (value != filter.searchText)
			{
				filter.searchText = value;
				filter.onSearch(value);
			}
			GUILayout.EndHorizontal();

			// tag rows: group title on the left, tags wrapping in the remaining width
			float labelWidth = FilterLabelWidth();
			float available = FilterTagsWidth();
			foreach (FilterGroup g in filter.groups)
			{
				if (g.tags.Count == 0) continue;

				float x = 0f;
				GUILayout.BeginHorizontal(Styles.filter_row);
				GUILayout.Label(g.title, Styles.filter_group, GUILayout.Width(labelWidth));
				foreach (FilterTag t in g.tags)
				{
					float w = TagWidth(t);
					if (x > 0f && x + w > available)
					{
						GUILayout.FlexibleSpace();
						GUILayout.EndHorizontal();
						GUILayout.BeginHorizontal(Styles.filter_row);
						GUILayout.Label(string.Empty, Styles.filter_group, GUILayout.Width(labelWidth));
						x = 0f;
					}

					GUILayout.Label(t.text, t.isOn ? Styles.filter_tag_on : Styles.filter_tag, GUILayout.Width(w - Styles.filter_tag.margin.horizontal));
					if (t.click != null)
					{
						Rect r = GUILayoutUtility.GetLastRect();
						if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
						{
							callbacks.Add(t.click);
							Event.current.Use();
						}
						else if (Event.current.type == EventType.Repaint && r.Contains(Event.current.mousePosition))
						{
							// same hover highlight as the selectable rows
							Color previousColor = GUI.color;
							GUI.color = new Color(1.0f, 1.0f, 1.0f, 0.12f);
							GUI.DrawTexture(r, Texture2D.whiteTexture);
							GUI.color = previousColor;
						}
					}
					x += w;
				}
				GUILayout.FlexibleSpace();
				GUILayout.EndHorizontal();
			}
			GUILayout.Space(Styles.ScaleFloat(6.0f));
		}

		float FilterLabelWidth() => Styles.ScaleWidthFloat(62.0f);

		float FilterTagsWidth() => min_width - Styles.win.padding.horizontal - FilterLabelWidth() - Styles.ScaleWidthFloat(4.0f);

		/// <summary>width of a tag including its margins</summary>
		static float TagWidth(FilterTag t)
		{
			if (t.width < 0f)
				t.width = Styles.filter_tag.CalcSize(new GUIContent(t.text)).x + Styles.filter_tag.margin.horizontal;
			return t.width;
		}

		int FilterRowCount(FilterGroup g)
		{
			float available = FilterTagsWidth();
			int rows = 1;
			float x = 0f;
			foreach (FilterTag t in g.tags)
			{
				float w = TagWidth(t);
				if (x > 0f && x + w > available) { rows++; x = 0f; }
				x += w;
			}
			return rows;
		}

		void RenderSectionTitle(Section section)
		{
			GUILayout.BeginHorizontal(Styles.section_container);
			if (section.left != null)
			{
				GUILayout.Label(Textures.left_arrow, Styles.left_icon);
				if (Lib.IsClicked()) callbacks.Add(section.left);
			}
			GUILayout.Label(section.title, Styles.section_text);
			if (section.right != null)
			{
				GUILayout.Label(Textures.right_arrow, Styles.right_icon);
				if (Lib.IsClicked()) callbacks.Add(section.right);
			}
			GUILayout.EndHorizontal();
			if (section.click != null && Event.current.type == EventType.MouseDown
				&& Event.current.button == 0
				&& GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
			{
				callbacks.Add(section.click);
				Event.current.Use();
			}
		}

		public float Height()
		{
			float h = 0.0f;

			h += Styles.ScaleFloat((float)headers.Count * 27.0f);

			if (filter != null)
			{
				h += Styles.section_container.fixedHeight + Styles.section_container.margin.vertical;
				if (filter.expanded)
				{
					h += Styles.filter_bar.fixedHeight + Styles.filter_bar.margin.vertical + Styles.ScaleFloat(6.0f);
					foreach (FilterGroup g in filter.groups)
						if (g.tags.Count > 0) h += FilterRowCount(g) * Styles.filter_row.fixedHeight;
				}
			}

			foreach (Section p in sections)
			{
				h += Styles.ScaleFloat(34.0f);
				foreach (Entry e in p.entries)
				{
					h += Styles.entry_container.fixedHeight;
					if (e.selectable)
						h += Styles.ScaleFloat(4.0f);
				}
				if (p.desc.Length > 0)
				{
					h += Styles.desc.CalcHeight(new GUIContent(p.desc), min_width - Styles.ScaleWidthFloat(20.0f));
				}
			}

			return h;
		}

		// utility: decrement an index, warping around 0
		public void Prev(ref int index, int count)
		{
			index = (index == 0 ? count : index) - 1;
		}

		// utility: increment an index, warping around a max
		public void Next(ref int index, int count)
		{
			index = (index + 1) % count;
		}

		// utility: toggle a flag
		public void Toggle(ref bool b)
		{
			b = !b;
		}

		// merge another panel with this one
		public void Add(Panel p)
		{
			headers.AddRange(p.headers);
			sections.AddRange(p.sections);
		}

		// collapse all sections into one
		public void Collapse(string title)
		{
			if (sections.Count > 0)
			{
				sections[0].title = title;
				for (int i = 1; i < sections.Count; ++i) sections[0].entries.AddRange(sections[i].entries);
			}
			while (sections.Count > 1) sections.RemoveAt(sections.Count - 1);
		}

		// return true if panel has no sections or titles
		public bool Empty()
		{
			return sections.Count == 0 && headers.Count == 0;
		}

		// set title metadata
		public void Title(string s)
		{
			win_title = s;
		}

		// set width metadata
		// - width never shrink
		public void Width(float w)
		{
			min_width = Math.Max(w, min_width);
		}

		/// <summary>
		/// Grow the window to fit all panel content and only use a vertical
		/// ScrollView when the content exceeds the screen-height limit.
		/// </summary>
		public void ScrollOnlyOnOverflow()
		{
			scroll_only_on_overflow = true;
		}

		// get medata
		public string Title() { return win_title; }
		public float Width() { return min_width; }
		public bool UsesOverflowOnlyScrollbar() { return scroll_only_on_overflow; }

		sealed class Header
		{
			public string label;
			public string tooltip;
			public Action click;
			public List<Icon> icons;
			public Icon leftIcon;
		}

		sealed class Section
		{
			public string title;
			public string desc;
			public Action left;
			public Action right;
			public Action click;
			public Boolean pin;
			public Boolean sort;
			public Boolean needsSort;
			public List<Entry> entries;
		}

		sealed class Entry
		{
			public string label;
			public string value;
			public string tooltip;
			public Action click;
			public Action rightClick;
			public Action hover;
			public Boolean selectable;
			public List<Icon> icons;
			public Icon leftIcon;
		}

		sealed class Icon
		{
			public Texture2D texture;
			public string tooltip;
			public Action click;
		}

		List<Header> headers;    // fat entries to show before the first section
		List<Section> sections;  // set of sections
		List<Action> callbacks;  // functions to call on input events
		string win_title;        // metadata stored in panel
		float min_width;         // metadata stored in panel
		bool scroll_only_on_overflow; // opt-in: scroll only when screen height is exceeded
		public PanelType paneltype;
		FilterBar filter;        // optional filter bar rendered above the scroll view

		sealed class FilterBar
		{
			public string title;
			public bool expanded;
			public Action onToggle;
			public string searchId;
			public string placeholder;
			public string searchText;
			public Action<string> onSearch;
			public int activeCount;
			public string clearTooltip;
			public Action onClear;
			public List<FilterGroup> groups = new List<FilterGroup>();
		}

		sealed class FilterGroup
		{
			public string title;
			public List<FilterTag> tags = new List<FilterTag>();
		}

		sealed class FilterTag
		{
			public string text;
			public bool isOn;
			public Action click;
			public float width;
		}
	}
} // KERBALISM
