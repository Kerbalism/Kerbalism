using System;
using System.Collections.Generic;
using UnityEngine;


namespace KERBALISM
{


	public static class UI
	{
		public static void Init()
		{
			// create subsystems
			message = new Message();
			launcher = new Launcher();
			window = new Window((uint)Styles.ScaleWidthFloat(300), 0, 0);
		}

		public static void Sync()
		{
			window.Position(DB.ui.win_left, DB.ui.win_top);
		}

		public static void Update(bool show_window)
		{
			// Release last frame's wheel lock before uGUI and IMGUI apply their hover locks.
			GameSettings.AXIS_MOUSEWHEEL.primary.scale = 1.0f;
			// if gui should be shown
			if (show_window)
			{
				// as a special case, the first time the user enter
				// map-view/tracking-station we open the body info window
				if (MapView.MapIsEnabled && !DB.ui.map_viewed)
				{
					Open(BodyInfo.Body_info);
					DB.ui.map_viewed = true;
				}

				// update subsystems
				launcher.Update();
				window.Update();

				// remember main window position
				DB.ui.win_left = window.Left();
				DB.ui.win_top = window.Top();
			}

		}

		public static void On_gui(bool show_window)
		{
			// render subsystems
			message.On_gui();
			if (show_window)
			{
				launcher.On_gui();
				window.On_gui();
			}
		}

		public static void Open(Action<Panel> refresh)
		{
			window.Open(refresh);
		}

		static Message message;
		static Launcher launcher;
		public static Window window;
	}


} // KERBALISM

