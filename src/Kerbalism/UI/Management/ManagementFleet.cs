using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using KSP.Localization;
using KSP.UI.Screens;
using TMPro;
using UnityEngine;

namespace KERBALISM
{
	internal sealed partial class ManagementWindow
	{
		private static readonly VesselType[][] filterTypes =
		{
			new[] { VesselType.Ship }, new[] { VesselType.Station }, new[] { VesselType.Probe }, new[] { VesselType.Relay },
			new[] { VesselType.Lander }, new[] { VesselType.Rover }, new[] { VesselType.Base },
			new[] { VesselType.DeployedScienceController, VesselType.DeployedGroundPart, VesselType.DeployedSciencePart },
			new[] { VesselType.Plane }, new[] { VesselType.EVA }, new[] { VesselType.SpaceObject, VesselType.Unknown },
			new[] { VesselType.Debris, VesselType.DroppedPart, VesselType.Flag }
		};
		private static readonly HashSet<VesselType> trackingOnlyTypes = new HashSet<VesselType>
		{
			VesselType.Debris, VesselType.DroppedPart, VesselType.Flag, VesselType.SpaceObject, VesselType.Unknown,
			VesselType.DeployedGroundPart, VesselType.DeployedSciencePart
		};
		private readonly HashSet<VesselType> hiddenTypes = new HashSet<VesselType>(filterTypes[10].Concat(filterTypes[11]));
		private readonly HashSet<CelestialBody> collapsedBodies = new HashSet<CelestialBody>();
		private bool showHidden, collapsePinned, collapseLoaded;
		private bool sortByType = true;
		private string search = string.Empty;

		private void DrawFilters()
		{
			filters.Line(20);
			filters.Cell(Local.Management_Filters, 55, search.Length > 0 ? search : null, () => OpenOptions(filters.ClickedCell),
				sortByType ? null : ManagementIcons.Get("azSorting-48"), iconSize: 13);
			foreach (var types in filterTypes)
			{
				VesselType type = types[0];
				filters.Cell(null, 25, tip: type.displayDescription(), click: () =>
				{
					if (hiddenTypes.Contains(type)) hiddenTypes.ExceptWith(types); else hiddenTypes.UnionWith(types);
				}, icon: ManagementIcons.VesselIcon(type),
					tint: Lib.KolorToColor(hiddenTypes.Contains(type) ? Lib.Kolor.Orange : Lib.Kolor.Yellow), iconSize: 20);
			}
		}

		private void FilterOptions(RectTransform anchor, Action<string, Action> item)
		{
			item(Local.Generic_search + (search.Length > 0 ? "  " + search : ""), EditSearch);
			item(Local.Management_Sort + "  " + (sortByType ? Local.Management_Type : Local.Monitor_name), () => sortByType = !sortByType);
			item(Local.Monitor_Hidden_Vessels + "  " + (showHidden ? Local.Generic_ON : Local.Generic_OFF), () => showHidden = !showHidden);
			item(Local.Management_Reset, () =>
			{
				hiddenTypes.Clear();
				hiddenTypes.UnionWith(filterTypes[10]);
				hiddenTypes.UnionWith(filterTypes[11]);
				search = string.Empty;
				showHidden = false;
			});
			if (displayedVessel != null)
			{
				Guid id = vesselId;
				item(Local.Management_VesselActions, () => OpenDetailTools(anchor, id));
			}
		}

		private void DrawFleet()
		{
			var vessels = DB.VesselDatas.Where(vd => vd.Vessel != null && vd.Vessel.mainBody != null && vd.Vessel.state != Vessel.State.DEAD
				&& (vd.IsSimulated || trackingOnlyTypes.Contains(vd.Vessel.vesselType))
				&& (showHidden || vd.cfg_show) && !hiddenTypes.Contains(vd.Vessel.vesselType)
				&& (search.Length == 0 || vd.Vessel.vesselName.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0
					|| Lib.BodyDisplayName(vd.Vessel.mainBody).IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0))
				.OrderByDescending(vd => vd.Vessel.isActiveVessel).ThenBy(vd => sortByType ? (int)vd.Vessel.vesselType : 0)
				.ThenBy(vd => vd.Vessel.vesselName, StringComparer.CurrentCultureIgnoreCase).ToList();
			if (vessels.Count == 0) { fleet.Section(Local.Monitor_novessels); return; }
			var loaded = vessels.Where(v => v.Vessel.loaded && !v.IsPinned).ToList();
			if (loaded.Count > 0)
			{
				FleetHeading(Local.Management_Loaded, () => collapseLoaded = !collapseLoaded);
				if (!collapseLoaded) foreach (var vd in loaded) FleetRow(vd);
			}
			if (vessels.Any(v => v.IsPinned))
			{
				FleetHeading(Local.Management_Pinned, () => collapsePinned = !collapsePinned, ManagementIcons.Get("pin-48"));
				if (!collapsePinned) foreach (var vd in vessels.Where(v => v.IsPinned)) FleetRow(vd);
			}
			foreach (var group in vessels.Where(v => !v.IsPinned && !v.Vessel.loaded)
				.GroupBy(v => v.Vessel.mainBody).OrderBy(g => g.Key.flightGlobalsIndex))
			{
				CelestialBody body = group.Key;
				FleetHeading(Lib.BodyDisplayName(body), () => { if (!collapsedBodies.Remove(body)) collapsedBodies.Add(body); });
				if (!collapsedBodies.Contains(body)) foreach (var vd in group) FleetRow(vd);
			}
		}

		private void FleetHeading(string title, Action toggle, Texture2D icon = null)
		{
			fleet.Line(18, true);
			fleet.Cell(Lib.Color(title, Lib.Kolor.Yellow, true), click: toggle, icon: icon, iconSize: 13);
		}

		private void FleetRow(VesselData vd)
		{
			Vessel v = vd.Vessel;
			Guid id = vd.VesselId;
			fleet.Line(22);
			fleet.Cell(null, 23, Local.Management_VesselActions, () => VesselMenu(fleet.ClickedCell, id), ManagementIcons.VesselIcon(v.vesselType), iconSize: 20);
			fleet.Cell(Lib.Bold(v.vesselName), tip: v.vesselName, click: () =>
			{
				var current = FlightGlobals.FindVessel(id);
				if (current == null || !current.TryGetVesselData(out VesselData live)) return;
				if (live.IsSimulated) SelectVessel(live); else VesselMenu(fleet.ClickedCell, id);
			});
			string body = Lib.BodyDisplayName(v.mainBody);
			fleet.Cell(body, 70, body + "\n" + v.situation.displayDescription(), icon: ManagementIcons.Situation(v.situation), iconSize: 20);
			if (!vd.IsSimulated || !vd.Evaluated)
			{
				fleet.Cell(null, 137);
				return;
			}
			DrawFleetStatus(vd);
		}

		private void DrawFleetStatus(VesselData vd)
		{
			Vessel v = vd.Vessel;
			bool sun = vd.EnvInSunlight;
			string sky = sun ? "sun-48" : "sunStriked-48";
			Lib.Kolor skyColor = sun ? Lib.Kolor.Green : Lib.Kolor.Yellow;
			string skyTip = sun ? Local.ExperimentReq_Sunlight : Local.Monitor_Inshadow;
			if (vd.EnvStorm) { sky = "storm-48"; skyColor = Lib.Kolor.Orange; skyTip += "\n" + Local.Monitor_Solarstorminprogress; }
			else if (vd.EnvInnerBelt || vd.EnvOuterBelt) { sky = "belt-48"; skyColor = Lib.Kolor.Orange; skyTip += "\n" + (vd.EnvInnerBelt ? Local.Planner_innerbelt : Local.Planner_outerbelt); }
			else if (Features.Radiation && vd.EnvHabitatRadiation > 0.0195 / 3600.0)
			{
				sky = "radioactive-48";
				skyColor = vd.EnvHabitatRadiation > 1.0 / 3600.0 ? Lib.Kolor.Red : Lib.Kolor.Yellow;
				skyTip += "\n" + Local.TELEMETRY_habitatradiation + "  " + Lib.HumanReadableRadiation(vd.EnvHabitatRadiation);
			}
			if (vd.Malfunction)
			{
				skyTip += "\n" + (vd.Critical ? Local.Monitor_Criticalfailures : Local.Monitor_Malfunctions);
				if ((int)Time.unscaledTime % 2 == 0) { sky = "reliability-48"; skyColor = vd.Critical ? Lib.Kolor.Red : Lib.Kolor.Yellow; }
			}
			Status(sky, Lib.KolorToColor(skyColor), skyTip);
			ResourceInfo ec = ResourceCache.GetResource(v, "ElectricCharge");
			var ecSupply = Profile.supplies.Find(s => s.resource == "ElectricCharge");
			Status("battery-48", ec.Capacity > 0 ? SeverityColor(SupplySeverity(ec, ecSupply?.low_threshold ?? 0.15)) : Color.gray,
				ec.Capacity > 0 ? Lib.HumanOrSIAmount(ec.Amount, ec.ResourceID) + " / " + Lib.HumanOrSIAmount(ec.Capacity, ec.ResourceID)
					+ "\n" + Local.Management_Level + "  " + ec.Level.ToString("P1") + "\n" + Local.Monitor_duration + "  " + Depletion(ec.DepletionTime()) : Local.Generic_notapplicable);
			int supplies = 0;
			foreach (var supply in Profile.supplies)
			{
				if (supply.resource == "ElectricCharge" || vd.CrewCount == 0) continue;
				var res = ResourceCache.GetResource(v, supply.resource);
				if (res.Capacity > 0) supplies = Math.Max(supplies, SupplySeverity(res, supply.low_threshold));
			}
			Status("box-48", SeverityColor(supplies), hoverTip: () => SuppliesTooltip(v));
			int worst = 0;
			foreach (var member in Lib.CrewList(v))
			{
				var kd = DB.Kerbal(member.name);
				if (kd.disabled || kd.rescue) continue;
				foreach (var rule in Profile.rules)
				{
					double problem = kd.Rule(rule.name).problem;
					worst = Math.Max(worst, problem >= rule.danger_threshold ? 2 : problem >= rule.warning_threshold ? 1 : 0);
				}
			}
			Status("heart-48", vd.CrewCount > 0 ? SeverityColor(worst) : Color.gray, hoverTip: () => CrewTooltip(v));
			DrawSignal(vd);
			fleet.Cell(null, 12);
		}

		private void DrawSignal(VesselData vd)
		{
			var link = vd.Connection;
			if (!link.linked)
			{
				string icon = "signalFull-48";
				if (link.Status == LinkStatus.plasma) icon = "plasma-48";
				else if (link.Status == LinkStatus.storm) icon = "storm-48";
				Status(icon, link.HasActiveAntenna ? SeverityColor(2) : Color.gray, Local.TimeoutMsg2);
				return;
			}

			int severity = link.strength < 0.2 ? 2 : link.strength < 0.5 ? 1 : 0;
			string signal = severity == 2 ? "signalLow-48" : severity == 1 ? "signalMid-48" : "signalFull-48";
			string tip = Local.Signal + "  " + link.strength.ToString("P1") + "\n" + link.target_name + "\n" + DataRate(link.rate);
			Status(signal, SeverityColor(severity), tip);
			Lib.Kolor dataColor = link.rate < 0.01 ? Lib.Kolor.Yellow : Lib.Kolor.Green;
			if (link.rate <= 0) dataColor = Lib.Kolor.Red;
			else if (vd.filesTransmitted.Count > 0) dataColor = Lib.Kolor.Science;
			fleet.SignalOverlays(ManagementIcons.Get(link.Status == LinkStatus.indirect_link ? "signalRelay-48" : "signalDirect-48"),
				ManagementIcons.Get(link.rate > 0 ? "signalData-48" : "signalNoData-48"), Lib.KolorToColor(dataColor));
		}

		private void Status(string name, Color tint, string tip = null, Func<string> hoverTip = null) =>
			fleet.Cell(null, 25, tip, icon: ManagementIcons.Get(name), tint: tint, iconSize: 20, hoverTip: hoverTip);

		private static int SupplySeverity(ResourceInfo resource, double threshold) =>
			resource.Level <= 0.005 ? 2 : resource.Level <= threshold ? 1 : 0;

		private static Color SeverityColor(int severity) =>
			Lib.KolorToColor(severity == 2 ? Lib.Kolor.Red : severity == 1 ? Lib.Kolor.Yellow : Lib.Kolor.Green);

		private static string SuppliesTooltip(Vessel v)
		{
			var text = new StringBuilder("<align=left><b>").Append(Local.Harvester_info2).Append("<pos=100>")
				.Append(Local.Management_Level).Append("<pos=175>").Append(Local.Management_Depletion).Append("</b>");
			int count = 0;
			foreach (ResourceInfo res in VisibleResources(v))
			{
				if (++count > 10) continue;
				var def = PartResourceLibrary.Instance.GetDefinition(res.ResourceID);
				string name = def.displayName;
				if (name.Length > 15 && !string.IsNullOrEmpty(def.abbreviation)) name = def.abbreviation;
				text.AppendLine().Append(name).Append("<pos=100>").Append(res.Level.ToString("P1")).Append("<pos=175>").Append(Depletion(res.DepletionTime()));
			}
			if (count > 10) text.AppendLine().Append("+ ").Append(count - 10);
			return text.ToString();
		}

		private static string CrewTooltip(Vessel v)
		{
			var tip = new StringBuilder("<align=left>");
			foreach (var member in Lib.CrewList(v))
			{
				var kd = DB.Kerbal(member.name);
				tip.AppendLine(Lib.Bold(member.displayName));
				if (kd.disabled) { tip.AppendLine(Local.TELEMETRY_HYBERNATED); continue; }
				foreach (var rule in Profile.rules)
					if (rule.fatal_threshold > 0 && !kd.rescue)
						tip.Append(rule.title).Append("<pos=125>").AppendLine((kd.Rule(rule.name).problem / rule.fatal_threshold).ToString("P1"));
			}
			return tip.Length > "<align=left>".Length ? tip.ToString().TrimEnd() : Local.Generic_notapplicable;
		}

		private void VesselMenu(RectTransform anchor, Guid id)
		{
			Vessel v = FlightGlobals.FindVessel(id);
			if (v == null || !v.TryGetVesselData(out var vd)) return;
			popup.Open(anchor, item =>
			{
				void Add(string caption, Action<Vessel> action) => item(caption, () =>
				{
					var current = FlightGlobals.FindVessel(id);
					if (current != null) action(current);
					nextRefresh = 0f;
				});
				Add(vd.IsPinned ? Local.Management_Unpin : Local.Management_Pin, ship =>
				{
					if (ship.TryGetVesselData(out var live)) live.IsPinned = !live.IsPinned;
				});
				if (v.DiscoveryInfo == null || !v.DiscoveryInfo.HaveKnowledgeAbout(DiscoveryLevels.Owned)) return;
				if (!v.isActiveVessel)
				{
					Add(Local.Monitor_GoComfirm_button1, GotoVessel.JumpToVessel);
					if (Lib.IsFlight()) Add(Local.Monitor_GoComfirm_button2, GotoVessel.SetVesselAsTarget);
				}
				Add(Local.Management_Rename, ship => ship.RenameVessel());
				if (CanRecover(v)) Add(Localizer.Format("#autoLOC_481636"), ConfirmRecovery);
			});
		}

		private static bool CanRecover(Vessel v) => v != null && v.IsRecoverable && HighLogic.CurrentGame != null
			&& (HighLogic.LoadedScene == GameScenes.TRACKSTATION || HighLogic.LoadedScene == GameScenes.SPACECENTER
				|| (Lib.IsFlight() && FlightGlobals.ClearToSave() == ClearToSaveStatus.CLEAR && HighLogic.CurrentGame.Parameters.Flight.CanLeaveToSpaceCenter));

		private static void ConfirmRecovery(Vessel v)
		{
			if (!CanRecover(v)) return;
			if (HighLogic.LoadedScene == GameScenes.TRACKSTATION)
			{
				var station = SpaceTracking.Instance;
				if (station == null) return;
				station.SetVessel(v, false);
				if (station.SelectedVessel == v && station.RecoverButton.isActiveAndEnabled && station.RecoverButton.IsInteractable())
					station.RecoverButton.onClick.Invoke(); // stock confirmation dialog
				return;
			}
			Guid id = v.id;
			Lib.Popup(Localizer.Format("#autoLOC_5050049"), v.vesselName + "\n" + Localizer.Format("#autoLOC_481635"),
				new DialogGUIButton(Localizer.Format("#autoLOC_481636"), () =>
				{
					Vessel current = FlightGlobals.FindVessel(id);
					if (CanRecover(current)) GameEvents.OnVesselRecoveryRequested.Fire(current);
				}), new DialogGUIButton(Localizer.Format("#autoLOC_481637"), () => { }));
		}

		private void OpenDetailTools(RectTransform anchor, Guid id)
		{
			popup.Open(anchor, item =>
			{
				void Tool(string label, Action<Panel, Vessel> draw) => item(label, () => UI.Open(p =>
				{
					var v = FlightGlobals.FindVessel(id);
					if (v != null && v.TryGetVesselData(out var vd) && vd.Evaluated && HasConnection(vd)) draw(p, v);
				}));
				Tool(Local.TELEMETRY_title, (p, v) => p.TelemetryPanel(v));
				if (Features.Reliability) Tool(Local.Monitor_FAILURES, (p, v) => p.Failman(v));
				Tool(Local.Monitor_CFG, (p, v) => p.Config(v));
				if (!PreferencesMessages.Instance.stockMessages) Tool(Local.Monitor_LOG, (p, v) => p.Logman(v));
				Tool(Local.Signal, (p, v) => p.ConnMan(v));
			});
		}

		private void EditSearch()
		{
			string pending = search;
			var input = new DialogGUITextInput(pending, false, 100, value => pending = value,
				() => pending, TMP_InputField.ContentType.Standard);
			Lib.Popup(Local.Generic_search, string.Empty, input,
				new DialogGUIButton(Local.Generic_search, () => { search = pending.Trim(); nextRefresh = 0f; }),
				new DialogGUIButton(Local.Management_Reset, () => { search = string.Empty; nextRefresh = 0f; }));
		}
	}
}
