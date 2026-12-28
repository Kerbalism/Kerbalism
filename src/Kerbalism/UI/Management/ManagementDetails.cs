using KERBALISM.KsmGui;

namespace KERBALISM
{
	internal sealed partial class ManagementWindow
	{
		private static readonly Page[] toolPages = { Page.Telemetry, Page.Connection, Page.Failures, Page.Config, Page.Log };

		private static string ToolTitle(Page target)
		{
			switch (target)
			{
				case Page.Telemetry: return Local.TELEMETRY_title;
				case Page.Connection: return Local.Signal;
				case Page.Failures: return Local.Monitor_FAILURES;
				case Page.Config: return Local.Monitor_CFG;
				case Page.Log: return Local.Monitor_LOG;
				default: return Local.Management_More;
			}
		}

		private void OpenDetailTools()
		{
			popup.Open(menu.ClickedCell, item =>
			{
				foreach (Page target in toolPages)
					if (IsVesselPage(target)) item(ToolTitle(target), () => Navigate(target));
			});
		}

		/// <summary>Use the K3 data and feature gates for both toolbar and detached views.</summary>
		private void DrawPage()
		{
			if (editor)
			{
				if (page == Page.Parameters) DrawParameters();
				else if (page == Page.Details) DrawPlannerDetails();
				else DrawPlanner();
				return;
			}

			VesselData vd = displayedVessel;
			if (vd == null) { table.Section(Local.TimeoutMsg1); return; }
			details.Clear();
			// Preferences and notification history are local. The failures panel handles
			// unavailable reliability data itself, as it does in the classic monitor.
			bool local = page == Page.Config || page == Page.Log || page == Page.Failures;
			if (!local)
			{
				if (!vd.Evaluated) { table.Section(Local.TimeoutMsg1); return; }
				if (page == Page.Connection) { DrawConnection(vd); return; }
				bool controllable = page == Page.Control || page == Page.Data;
				if (!HasConnection(vd) && !(controllable && Lib.IsControlUnit(vd.Vessel))) { table.Section(Local.TimeoutMsg2); return; }
			}

			switch (page)
			{
				case Page.Summary: DrawSummary(vd); return;
				case Page.Data: DrawData(vd); return;
				case Page.Control: DrawControl(vd); return;
				case Page.Log: DrawLog(); return;
				case Page.Config: details.Config(vd.Vessel); break;
				case Page.Failures: details.Failman(vd.Vessel); break;
				case Page.Telemetry: details.TelemetryPanel(vd.Vessel); break;
			}
			details.DrawInto(table);
		}

		private void DrawConnection(VesselData vd)
		{
			var link = vd.Connection;
			if (!link.linked)
			{
				table.Section(Local.ConnManager_CONTROLPATH);
				table.Paragraph(Local.ConnManager_noconnection);
				return;
			}
			table.Field(Local.Signal, link.strength.ToString("P1"));
			if (!string.IsNullOrEmpty(link.target_name)) table.Field(Local.TELEMETRY_target, link.target_name);
			if (Features.Science)
				table.Field(Local.TELEMETRY_maxtransmissionrate, link.rate > 0 ? DataRate(link.rate) : Local.Management_NoDataLink);
			if (link.control_path == null || link.control_path.Count == 0) return;
			details.ConnMan(vd.Vessel);
			details.DrawInto(table);
		}

		private void DrawLog()
		{
			table.Section(Local.LogMan_ALLLOGS);
			if (Message.all_logs == null || Message.all_logs.Count == 0)
			{
				table.Paragraph(Local.LogMan_nologs);
				return;
			}
			for (int i = Message.all_logs.Count - 1; i >= 0; --i)
			{
				var entry = Message.all_logs[i];
				if (i != Message.all_logs.Count - 1) table.Line(4);
				string title = string.IsNullOrWhiteSpace(entry.title) ? Lib.Color(Local.LogMan_ALERT, Lib.Kolor.Yellow) : entry.title.TrimEnd();
				table.Paragraph(title, KsmGuiStyle.selectedBoxColor);
				if (!string.IsNullOrEmpty(entry.msg)) table.Paragraph(entry.msg, KsmGuiStyle.boxColor);
			}
		}
	}
}
