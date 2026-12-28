using System;
using System.Collections.Generic;


namespace KERBALISM
{


	public class UIData
	{
		public UIData()
		{
			win_left = 280u;
			win_top = 100u;
			map_viewed = false;
		}

		public UIData(ConfigNode node) : this()
		{
			if (node == null) return;
			win_left = Lib.ConfigValue(node, "win_left", 280u);
			win_top = Lib.ConfigValue(node, "win_top", 100u);
			map_viewed = Lib.ConfigValue(node, "map_viewed", false);
			classicUI = Lib.ConfigValue(node, "classicUI", false);
			managementHeight = Math.Min(1600, Math.Max(140, Lib.ConfigValue(node, "managementHeight", 540)));
			followActive = Lib.ConfigValue(node, "followActive", false);
			foreach (ConfigNode view in node.GetNodes("managementWindow"))
			{
				if (!Enum.TryParse(view.GetValue("scene"), out GameScenes scene)) continue;
				var state = new WindowPlacement
				{
					left = Lib.ConfigValue(view, "left", 24f),
					top = Lib.ConfigValue(view, "top", 64f),
					reopen = Lib.ConfigValue(view, "reopen", false),
					followActive = Lib.ConfigValue(view, "followActive", false)
				};
				Enum.TryParse(view.GetValue("page"), out state.page);
				Guid.TryParse(view.GetValue("vessel"), out state.vessel);
				managementWindows[scene] = state;
			}
		}

		public void Save(ConfigNode node)
		{
			node.AddValue("win_left", win_left);
			node.AddValue("win_top", win_top);
			node.AddValue("map_viewed", map_viewed);
			node.AddValue("classicUI", classicUI);
			node.AddValue("managementHeight", managementHeight);
			node.AddValue("followActive", followActive);
			foreach (var entry in managementWindows)
			{
				var state = entry.Value;
				ConfigNode view = node.AddNode("managementWindow");
				view.AddValue("scene", entry.Key);
				view.AddValue("left", state.left);
				view.AddValue("top", state.top);
				view.AddValue("reopen", state.reopen);
				view.AddValue("followActive", state.followActive);
				view.AddValue("page", state.page);
				view.AddValue("vessel", state.vessel);
			}
		}

		public uint win_left;       // popout window position left
		public uint win_top;        // popout window position top
		public bool map_viewed;     // has the user entered map-view/tracking-station
		internal bool classicUI;
		internal int managementHeight = 540;
		internal bool followActive;
		internal readonly Dictionary<GameScenes, WindowPlacement> managementWindows = new Dictionary<GameScenes, WindowPlacement>();

		internal sealed class WindowPlacement
		{
			internal float left = 24f, top = 64f;
			internal bool reopen, followActive;
			internal ManagementWindow.Page page;
			internal Guid vessel;
		}
	}


} // KERBALISM
