using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;


namespace KERBALISM
{
	// a window containing a panel
	public sealed class Window
	{
		// click through locks
		private bool clickThroughLocked = false;
		private const ControlTypes WindowLockTypes = ControlTypes.MANNODE_ADDEDIT | ControlTypes.MANNODE_DELETE | ControlTypes.MAP_UI |
			ControlTypes.TARGETING | ControlTypes.VESSEL_SWITCHING | ControlTypes.TWEAKABLES | ControlTypes.EDITOR_UI | ControlTypes.EDITOR_SOFT_LOCK | ControlTypes.UI;

		// - width: window width in pixel
		// - left: initial window horizontal position
		// - top: initial window vertical position
		public Window(uint width, uint left, uint top)
		{
			// generate unique id
			win_id = Lib.RandomInt(int.MaxValue);

			// setup window geometry
			win_rect = new Rect((float)left, (float)top, (float)width, 0.0f);

			// setup dragbox geometry
			drag_rect = new Rect(0.0f, 0.0f, (float)width, Styles.ScaleFloat(20.0f));

			// initialize tooltip utility
			tooltip = new Tooltip();
		}

		public void Open(Action<Panel> refresh)
		{
			Open(refresh, false);
		}

		internal void Open(Action<Panel> refresh, bool useManagement)
		{
			if (management != null && !useManagement) Close();
			this.refresh = refresh;
			if (useManagement && management == null)
			{
				ReleaseLocks();
				management = new ManagementPanelWindow(win_rect, () =>
				{
					management = null;
					this.refresh = null;
					panel = null;
				});
			}
			ResetScroll();
		}

		public bool IsCurrentRefreshTarget(Action<Panel> refresh)
		{
			return this.refresh != null && this.refresh.Target == refresh.Target && this.refresh.Method == refresh.Method;
		}

		internal bool UsesManagement => management != null;

		internal void SwitchRenderer(bool useManagement)
		{
			if (refresh != null && useManagement != UsesManagement) Open(refresh, useManagement);
		}

		public void Close()
		{
			management?.Close();
			ReleaseLocks();
			refresh = null;
			panel = null;
		}

		private void ReleaseLocks()
		{
			if (!clickThroughLocked) return;
			InputLockManager.RemoveControlLock("KerbalismWindowLock");
			clickThroughLocked = false;
		}

		public void Update()
		{
			if (refresh != null)
			{
				if (management != null && !management.NeedsRefresh(ref win_rect)) return;
				// initialize or clear panel
				if (panel == null) panel = new Panel();
				else panel.Clear();

				// refresh panel content
				refresh(panel);

				// if panel is empty, close the window
				if (panel == null || panel.Empty()) Close();
				else management?.Draw(panel, ref win_rect);
			}
		}

		public void On_gui()
		{
			// window is considered closed if panel is null
			if (panel == null || management != null) return;

			// adapt window size to panel
			// - clamp to screen height
			win_rect.width = Math.Min(panel.Width(), Screen.width * 0.8f);
			float desiredHeight = Styles.ScaleFloat(20.0f) + panel.Height();
			float maxHeight = Screen.height * 0.8f;
			content_overflows = panel.UsesOverflowOnlyScrollbar() && desiredHeight > maxHeight;
			win_rect.height = Math.Min(desiredHeight, maxHeight);

			// clamp the window to the screen, so it can't be dragged outside
			float offset_x = Math.Max(0.0f, -win_rect.xMin) + Math.Min(0.0f, Screen.width - win_rect.xMax);
			float offset_y = Math.Max(0.0f, -win_rect.yMin) + Math.Min(0.0f, Screen.height - win_rect.yMax);
			win_rect.xMin += offset_x;
			win_rect.xMax += offset_x;
			win_rect.yMin += offset_y;
			win_rect.yMax += offset_y;

			// draw the window
			win_rect = GUILayout.Window(win_id, win_rect, Draw_window, "", Styles.win);

			// Draw_window can close the window and clear the panel.
			if (panel == null) return;

			// Tooltips are drawn after the window in screen space so they aren't clipped
			// or constrained by the parent panel.
			tooltip.Draw();

			// get mouse over state
			//bool mouse_over = win_rect.Contains(Event.current.mousePosition);
			bool mouse_over = win_rect.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));

			// disable camera mouse scrolling on mouse over
			if (mouse_over)
			{
				GameSettings.AXIS_MOUSEWHEEL.primary.scale = 0.0f;
			}

			// Disable Click through
			if (mouse_over && !clickThroughLocked)
			{
				InputLockManager.SetControlLock(WindowLockTypes, "KerbalismWindowLock");
				clickThroughLocked = true;
			}
			if (!mouse_over && clickThroughLocked)
			{
				InputLockManager.RemoveControlLock("KerbalismWindowLock");
				clickThroughLocked = false;
			}
		}

		void Draw_window(int _)
		{
			// render window title
			GUILayout.BeginHorizontal(Styles.title_container);
			GUILayout.Label(Textures.empty, Styles.left_icon);
			GUILayout.Label(panel.Title().ToUpper(), Styles.title_text);
			GUILayout.Label(Textures.close, Styles.right_icon);
			bool b = Lib.IsClicked();
			GUILayout.EndHorizontal();
			if (b) { Close(); return; }

			// Keep explicitly pinned section titles outside the scrolling viewport.
			panel.RenderPinned();

			if (panel.UsesOverflowOnlyScrollbar() && !content_overflows)
			{
				// Configure content fits: render directly so no scrollbar is created.
				scroll_pos = Vector2.zero;
				panel.Render();
			}
			else
			{
				GUIStyle verticalScrollbar = panel.UsesOverflowOnlyScrollbar()
					? Styles.vertical_scrollbar
					: HighLogic.Skin.verticalScrollbar;
				scroll_pos = GUILayout.BeginScrollView(
					scroll_pos,
					HighLogic.Skin.horizontalScrollbar,
					verticalScrollbar);
				panel.Render();
				GUILayout.EndScrollView();
			}

			// Capture after all controls have been rendered. Drawing happens outside the
			// GUI.Window so the tooltip can use the full screen bounds.
			tooltip.Capture();

			// right click close the window
			if (Event.current.type == EventType.MouseDown
			 && Event.current.button == 1)
			{
				Close();
			}

			// enable dragging
			GUI.DragWindow(drag_rect);
		}

		public bool Contains(Vector2 pos)
		{
			return win_rect.Contains(pos);
		}

		public void Position(uint x, uint y)
		{
			win_rect.Set((float)x, (float)y, win_rect.width, win_rect.height);
		}

		public void ResetScroll()
		{
			management?.ResetScroll();
			scroll_pos = Vector2.zero;
		}

		public uint Left()
		{
			return (uint)win_rect.xMin;
		}

		public uint Top()
		{
			return (uint)win_rect.yMin;
		}

		public Panel.PanelType PanelType
		{
			get
			{
				if (panel == null)
					return Panel.PanelType.unknown;
				else
					return panel.paneltype;
			}
		}

		// store window id
		private readonly int win_id;

		// store window geometry
		private Rect win_rect;

		// store dragbox geometry
		private Rect drag_rect;

		// used by scroll window mechanics
		private Vector2 scroll_pos;
		private bool content_overflows;

		// tooltip utility
		private Tooltip tooltip;

		// panel
		private Panel panel;
		private ManagementPanelWindow management;

		// refresh function
		private Action<Panel> refresh;
	}


} // KERBALISM
