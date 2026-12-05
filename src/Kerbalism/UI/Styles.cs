using UnityEngine;

namespace KERBALISM
{
	public static class Styles
	{
		static Styles()
		{
			blackBackground = Lib.GetTexture("black-background");

			// window container
			win = new GUIStyle(HighLogic.Skin.window)
			{
				padding =
				{
					left = ScaleInteger(6),
					right = ScaleInteger(6),
					top = 0,
					bottom = 0
				}
			};

			// window title container
			title_container = new GUIStyle
			{
				stretchWidth = true,
				fixedHeight = ScaleFloat(16.0f),
				margin =
				{
					bottom = ScaleInteger(2),
					top = ScaleInteger(2)
				}
			};

			// window title text
			title_text = new GUIStyle
			{
				fontStyle = FontStyle.Bold,
				fontSize = ScaleInteger(10),
				fixedHeight = ScaleFloat(16.0f),
				alignment = TextAnchor.MiddleCenter
			};

			// subsection title container
			section_container = new GUIStyle
			{
				stretchWidth = true,
				fixedHeight = ScaleFloat(16.0f),
				normal = { background = blackBackground },
				margin =
				{
					bottom = ScaleInteger(4),
					top = ScaleInteger(4)
				}
			};

			// subsection title text
			section_text = new GUIStyle(HighLogic.Skin.label)
			{
				stretchWidth = true,
				stretchHeight = true,
				fontSize = ScaleInteger(12),
				alignment = TextAnchor.MiddleCenter,
				normal = { textColor = Color.white }
			};

			// entry row container
			entry_container = new GUIStyle
			{
				stretchWidth = true,
				fixedHeight = ScaleFloat(16.0f)
			};

			// Opt-in row container for selectable content whose label may wrap.
			entry_container_wrap = new GUIStyle
			{
				stretchWidth = true
			};

			// Compact IMGUI scrollbar matching the 10 px KsmGui scrollbars used by
			// windows such as the Science Archive.
			vertical_scrollbar = new GUIStyle(HighLogic.Skin.verticalScrollbar)
			{
				fixedWidth = ScaleFloat(10.0f)
			};
			vertical_scrollbar.normal.background = blackBackground;

			// entry label text
			entry_label = new GUIStyle(HighLogic.Skin.label)
			{
				richText = true,
				stretchWidth = true,
				stretchHeight = true,
				fontSize = ScaleInteger(12),
				alignment = TextAnchor.MiddleLeft,
				normal = { textColor = Color.white }
			};

			entry_label_nowrap = new GUIStyle(HighLogic.Skin.label)
			{
				richText = true,
				wordWrap = false,
				stretchWidth = true,
				stretchHeight = true,
				fontSize = ScaleInteger(12),
				alignment = TextAnchor.MiddleLeft,
				normal = { textColor = Color.white }
			};

			// entry value text
			entry_value = new GUIStyle(HighLogic.Skin.label)
			{
				richText = true,
				stretchWidth = true,
				stretchHeight = true,
				fontStyle = FontStyle.Bold,
				fontSize = ScaleInteger(12),
				alignment = TextAnchor.MiddleRight,
				normal = { textColor = Color.white }
			};

			// desc row container
			desc_container = new GUIStyle
			{
				stretchWidth = true,
				stretchHeight = true
			};

			// entry multi-line description
			desc = new GUIStyle(entry_label)
			{
				fontStyle = FontStyle.Italic,
				alignment = TextAnchor.UpperLeft,
				margin =
				{
					top = 0,
					bottom = 0
				},
				padding =
				{
					top = 0,
					bottom = ScaleInteger(10)
				}
			};

			// left icon
			left_icon = new GUIStyle
			{
				stretchWidth = true,
				stretchHeight = true,
				fixedWidth = ScaleFloat(16.0f),
				alignment = TextAnchor.MiddleLeft
			};

			// right icon
			right_icon = new GUIStyle
			{
				stretchWidth = true,
				stretchHeight = true,
				margin = { left = ScaleInteger(8) },
				fixedWidth = ScaleFloat(16.0f),
				alignment = TextAnchor.MiddleRight
			};

			// tooltip label style
			tooltip = new GUIStyle(HighLogic.Skin.label)
			{
				stretchWidth = true,
				stretchHeight = true,
				wordWrap = true,
				fontSize = ScaleInteger(12),
				alignment = TextAnchor.MiddleCenter,
				border = new RectOffset(0, 0, 0, 0),
				normal =
				{
					textColor = Color.white,
					background = blackBackground
				},
				margin = new RectOffset(0, 0, 0, 0),
				padding = new RectOffset(ScaleInteger(6), ScaleInteger(6), ScaleInteger(3), ScaleInteger(3))
			};

			tooltip.normal.background.wrapMode = TextureWrapMode.Repeat;

			// tooltip container style
			tooltip_container = new GUIStyle
			{
				stretchWidth = true,
				stretchHeight = true
			};

			// filter bar container (search field), black like section titles
			filter_bar = new GUIStyle
			{
				stretchWidth = true,
				fixedHeight = ScaleFloat(16.0f),
				normal = { background = blackBackground },
				margin =
				{
					bottom = ScaleInteger(4),
					top = ScaleInteger(4)
				}
			};

			// filter bar search text field, same look as the monitor vessel filter
			filter_field = new GUIStyle(HighLogic.Skin.label)
			{
				wordWrap = false,
				stretchWidth = true,
				fixedHeight = ScaleFloat(16.0f),
				fontSize = ScaleInteger(12),
				alignment = TextAnchor.MiddleLeft,
				padding = new RectOffset(ScaleInteger(4), ScaleInteger(4), 0, 0),
				margin = new RectOffset(0, 0, 0, 0),
				normal = { textColor = new Color(0.66f, 0.66f, 0.66f, 1.0f) }
			};

			// one row of filter tags
			filter_row = new GUIStyle
			{
				stretchWidth = true,
				fixedHeight = ScaleFloat(18.0f)
			};

			// filter group title, cyan bold like the configure details titles
			filter_group = new GUIStyle(HighLogic.Skin.label)
			{
				richText = true,
				wordWrap = false,
				fontSize = ScaleInteger(11),
				fontStyle = FontStyle.Bold,
				alignment = TextAnchor.MiddleLeft,
				fixedHeight = ScaleFloat(16.0f),
				padding = new RectOffset(0, 0, 0, 0),
				margin = new RectOffset(0, 0, ScaleInteger(1), ScaleInteger(1)),
				normal = { textColor = new Color(0.0f, 1.0f, 1.0f, 1.0f) }
			};

			// filter tag, inactive
			filter_tag = new GUIStyle(HighLogic.Skin.label)
			{
				richText = true,
				wordWrap = false,
				fontSize = ScaleInteger(11),
				alignment = TextAnchor.MiddleCenter,
				fixedHeight = ScaleFloat(16.0f),
				padding = new RectOffset(ScaleInteger(5), ScaleInteger(5), 0, 0),
				margin = new RectOffset(ScaleInteger(1), ScaleInteger(1), ScaleInteger(1), ScaleInteger(1)),
				normal = { textColor = Color.white }
			};

			// filter tag, active
			filter_tag_on = new GUIStyle(filter_tag)
			{
				normal = { textColor = Color.white, background = blackBackground }
			};

			smallStationHead = new GUIStyle(HighLogic.Skin.label)
			{
				fontSize = ScaleInteger(12)
			};

			smallStationText = new GUIStyle(HighLogic.Skin.label)
			{
				fontSize = ScaleInteger(12),
				normal = { textColor = Color.white }
			};

			message = new GUIStyle()
			{
				normal =
				{
					background = blackBackground,
					textColor = new Color(0.66f, 0.66f, 0.66f, 1.0f)
				},
				richText = true,
				stretchWidth = true,
				stretchHeight = true,
				fixedWidth = 0,
				fixedHeight = 0,
				fontSize = Styles.ScaleInteger(12),
				alignment = TextAnchor.MiddleCenter,
				border = new RectOffset(0, 0, 0, 0),
				padding = new RectOffset(Styles.ScaleInteger(2), Styles.ScaleInteger(2), Styles.ScaleInteger(2), Styles.ScaleInteger(2))
			};
		}

		/// <summary>
		/// for some unkwnown reason since KSP 1.8 IMGUI background textures are dropped on scene changes
		/// so we reload then on every OnLoad()
		/// </summary>
		public static void ReloadBackgroundStyles()
		{
			section_container.normal.background = blackBackground;
			vertical_scrollbar.normal.background = blackBackground;
			tooltip.normal.background = blackBackground;
			message.normal.background = blackBackground;
			filter_bar.normal.background = blackBackground;
			filter_tag_on.normal.background = blackBackground;
		}

		public static int ScaleInteger(int val)
		{
			return (int)(val * Settings.UIScale * GameSettings.UI_SCALE * GameSettings.UI_SCALE_APPS);
		}

		public static float ScaleFloat(float val)
		{
			return val * Settings.UIScale * GameSettings.UI_SCALE * GameSettings.UI_SCALE_APPS;
		}

		// Increasing font size does not affect width as much as height. To avoid excessively wide UIs we scale with UIPanelWidthSScale rather than	UIScale
		public static float ScaleWidthFloat(float val)
		{
			return val * Settings.UIPanelWidthScale * GameSettings.UI_SCALE * GameSettings.UI_SCALE_APPS;
		}

		public static uint ScaleStringLength(int val)
		{
			return (uint)ScaleWidthFloat(val / (Settings.UIScale * Settings.UIScale * GameSettings.UI_SCALE * GameSettings.UI_SCALE_APPS));
		}

		public static Texture2D GetUIScaledTexture(string name, int width = 16, int height =16, float prescalar = 1.0f)
		{
			Texture2D texture = Lib.GetTexture(name, width, height);

			Lib.ScaleTexture(texture, ScaleInteger((int)(texture.width / prescalar)), ScaleInteger((int)(texture.height / prescalar)));

			return texture;
		}

		// styles
		private static Texture2D blackBackground;
		public static GUIStyle win;                       // window
		public static GUIStyle title_container;           // window title container
		public static GUIStyle title_text;                // window title text
		public static GUIStyle section_container;         // container for a section subtitle
		public static GUIStyle section_text;              // text for a section subtitle
		public static GUIStyle entry_container;           // container for a row
		public static GUIStyle entry_container_wrap;      // selectable row container that allows wrapped labels
		public static GUIStyle vertical_scrollbar;         // compact scrollbar for IMGUI popup windows
		public static GUIStyle entry_label;               // left content for a row
		public static GUIStyle entry_label_nowrap;        // left content for a row that doesn't wrap
		public static GUIStyle entry_value;               // right content for a row
		public static GUIStyle desc_container;            // multi-line description container
		public static GUIStyle desc;                      // multi-line description content
		public static GUIStyle left_icon;                 // an icon on the left
		public static GUIStyle right_icon;                // an icon on the right
		public static GUIStyle tooltip;                   // tooltip label
		public static GUIStyle tooltip_container;         // tooltip label container
		public static GUIStyle smallStationHead;
		public static GUIStyle smallStationText;
		public static GUIStyle message;
		public static GUIStyle filter_bar;                // filter bar search field container
		public static GUIStyle filter_field;              // filter bar search text field
		public static GUIStyle filter_row;                // filter bar row of tags
		public static GUIStyle filter_group;              // filter bar group title
		public static GUIStyle filter_tag;                // filter bar tag
		public static GUIStyle filter_tag_on;             // filter bar active tag
	}
} // KERBALISM
