using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using KERBALISM.KsmGui;

namespace KERBALISM
{
	internal sealed partial class ManagementWindow
	{
		private void DrawSummary(VesselData vd)
		{
			Vessel v = vd.Vessel;
			var link = vd.Connection;
			// Keep each group together even when a vessel has no drive, no sample slots or no radiation model.
			table.Section(Features.Science ? Local.Management_CommsScience : Local.Signal, () => Navigate(Page.Connection), Local.ConnManager_title);
			string linkTip = link.control_path == null ? link.target_name : string.Join("\n",
				link.control_path.Where(hop => hop != null).Select(hop => string.Join("  ", hop)));
			string signal = link.linked ? Lib.Color(link.strength.ToString("P1"), link.strength < 0.2 ? Lib.Kolor.Red :
				link.strength < 0.5 ? Lib.Kolor.Yellow : Lib.Kolor.Green, true) : Local.TimeoutMsg2;
			Action connection = () => Navigate(Page.Connection);
			if (Features.Science)
			{
				var uploadTip = new StringBuilder(Local.Management_MeasuredRate).Append("  ")
					.Append(DataRate(vd.TransmitRate)).Append(" / ").Append(DataRate(link.rate));
				foreach (File file in vd.filesTransmitted)
					uploadTip.AppendLine().Append(file.subjectData.FullTitle).Append("  ").Append(DataRate(file.transmitRate));
				OverviewRow(Local.Signal, signal, linkTip, Local.Management_Upload, UploadStatus(vd), uploadTip.ToString(),
					connection, secondClick: () => ToggleUpload(vd));
				var storage = new StorageSummary(Drive.GetDrives(vd, true));
				Action data = () => Navigate(Page.Data);
				OverviewRow(storage.HasFiles ? Local.Monitor_DATA.ToLowerInvariant() : null, storage.Data, storage.DataTip,
					storage.HasSamples ? Local.Management_Samples : null, storage.Samples, storage.SampleTip, data, secondClick: data);
			}
			else
			{
				OverviewRow(Local.Signal, signal, linkTip, string.IsNullOrEmpty(link.target_name) ? null : Local.TELEMETRY_target,
					link.target_name, linkTip, connection, rightLabelWidth: 50, secondClick: connection);
			}

			table.Section(Local.TELEMETRY_ENVIRONMENT, () => Navigate(Page.Telemetry), Local.Monitor_INFO_desc);
			string body = Lib.BodyDisplayName(v.mainBody);
			if (!string.IsNullOrEmpty(vd.VesselSituations.BiomeTitle)) body += " (" + vd.VesselSituations.BiomeTitle + ")";
			var situations = vd.VesselSituations.SituationsTitle.Concat(vd.VesselSituations.virtualBiomes.Select(b => b.Title())).ToList();
			string situation = situations.Count == 0 ? v.situation.displayDescription() : situations[0];
			if (situations.Count > 1) situation += " (+" + (situations.Count - 1) + ")";
			OverviewRow(Local.Planner_body, body, body, Local.Management_Situation, situation, string.Join("\n", situations));
			OverviewRow(Local.Planner_temperature, Lib.HumanReadableTemp(vd.EnvTemperature), Sensor.Telemetry_tooltip(v, vd, "temperature"),
				Features.Radiation ? Local.TELEMETRY_radiation : null, RadiationValue(vd.EnvRadiation),
				Features.Radiation ? RadiationTooltip(vd) : null, leftLabelWidth: 85);
			if (vd.SolarPanelsAverageExposure >= 0)
				table.Field(Lib.UppercaseFirst(Local.TELEMETRY_SolarPanelsAverageExposure), vd.SolarPanelsAverageExposure.ToString("P1"),
					Local.TELEMETRY_SolarPanelsAverageExposure_desc, labelWidth: 216);
			DrawCrew(vd);
			if (Features.Habitat && !v.isEVA && vd.Volume > 0) DrawHabitat(vd);
			bool first = true;
			foreach (ResourceInfo res in VisibleResources(v))
			{
				if (first) { ResourceHeader(); first = false; }
				var def = PartResourceLibrary.Instance.GetDefinition(res.ResourceID);
				var flows = vd.Supply(res.ResourceName).ResourceBrokers;
				string brokers = string.Join("\n", flows.Select(b =>
					b.broker.Title + "  " + SignedRate(b.rate, res.ResourceID)));
				ResourceRow(def, res.Amount, res.Capacity, res.AverageRate, res.DepletionTime(), brokers, flows.Any(b => Math.Abs(b.rate) >= 1e-10));
			}
			if (vd.Greenhouses.Count > 0)
			{
				details.AddGreenhouses(vd);
				details.DrawInto(table);
			}
		}

		// A single measurement uses both columns. On narrow screens, stack the pairs.
		private void OverviewRow(string label, string value, string tip, string secondLabel, string secondValue,
			string secondTip = null, Action click = null, int leftLabelWidth = 62, int rightLabelWidth = 76, Action secondClick = null)
		{
			if (label != null) label = Lib.UppercaseFirst(label);
			if (secondLabel != null) secondLabel = Lib.UppercaseFirst(secondLabel);
			if (label == null || secondLabel == null || table.ColumnScale < 0.88f)
			{
				if (label != null) table.Field(label, value, tip, click);
				if (secondLabel != null) table.Field(secondLabel, secondValue, secondTip, secondClick);
				return;
			}
			table.Line(17);
			table.Cell(label, leftLabelWidth, tip, click, fill: KsmGuiStyle.boxColor, wrap: true);
			table.Cell(value, 175 - leftLabelWidth, tip, click, fill: KsmGuiStyle.boxColor, wrap: true);
			table.Cell(null, 8);
			table.Cell(secondLabel, rightLabelWidth, secondTip, secondClick, fill: KsmGuiStyle.boxColor, wrap: true);
			table.Cell(secondValue, tip: secondTip ?? secondValue, click: secondClick, fill: KsmGuiStyle.boxColor,
				wrap: true, reservedWidth: 183 + rightLabelWidth);
		}

		private static string DataSize(double value) => value < Lib.MBPerBitTenth ? "0 B" : Lib.HumanReadableDataSize(value);
		private static string DataRate(double value) => value < Lib.MBPerBitTenth ? "0 B/s" : Lib.HumanReadableDataRate(value);

		private static string ScienceValue(double value) => Lib.HumanReadableScience(value) + " " + Lib.InlineSpriteScience;

		private static string SampleCapacity(int used, int capacity) => used + " / " + (capacity < 0
			? Local.HardDrive_Capacityunlimited : capacity + " " + (capacity == 1 ? Local.Generic_SLOT : Local.Generic_SLOTS));

		private static string RadiationValue(double rate) => Lib.Color(Lib.HumanReadableRadiation(rate, false),
			rate > 1.0 / 3600.0 ? Lib.Kolor.Red : rate > 0.0195 / 3600.0 ? Lib.Kolor.Yellow : Lib.Kolor.Green);

		private readonly struct StorageSummary
		{
			internal readonly string Data, Samples, DataTip, SampleTip;
			internal readonly int FileCount, SampleCount;
			internal readonly double FileScience, SampleScience;
			internal readonly bool HasFiles, HasSamples;

			internal StorageSummary(List<Drive> drives) : this()
			{
				double used = 0, capacity = 0, sampleMass = 0;
				int usedSlots = 0, slots = 0;
				bool unlimited = false, unlimitedSlots = false;
				var fileSizes = new Dictionary<SubjectData, double>();
				var sampleSizes = new Dictionary<SubjectData, double>();
				foreach (Drive drive in drives)
				{
					HasFiles |= drive.dataCapacity != 0 || drive.files.Count != 0;
					HasSamples |= drive.sampleCapacity != 0 || drive.samples.Count != 0;
					FileCount += drive.files.Count;
					SampleCount += drive.samples.Count;
					foreach (File file in drive.files.Values) Add(fileSizes, file.subjectData, file.size);
					foreach (Sample sample in drive.samples.Values)
					{
						Add(sampleSizes, sample.subjectData, sample.size);
						sampleMass += sample.mass;
					}
					if (drive.is_private) continue;
					used += drive.FilesSize();
					capacity += drive.dataCapacity;
					unlimited |= drive.dataCapacity < 0;
					usedSlots += drive.SamplesSize();
					slots += drive.sampleCapacity;
					unlimitedSlots |= drive.sampleCapacity < 0;
				}
				Data = !unlimited && capacity <= 0 ? Local.Management_Dedicated : DataSize(used) + " / " + (unlimited ? Local.HardDrive_Capacityunlimited : DataSize(capacity));
				Samples = !unlimitedSlots && slots <= 0 ? Local.Management_Dedicated : SampleCapacity(usedSlots, unlimitedSlots ? -1 : slots);
				FileScience = fileSizes.Sum(s => s.Key.ScienceValue(s.Value, true));
				SampleScience = sampleSizes.Sum(s => s.Key.ScienceValue(s.Value, true));
				DataTip = Local.Management_PublicStorage + "\n" + ScienceValue(FileScience);
				SampleTip = Local.Management_PublicStorage + "\n" + Lib.HumanReadableMass(sampleMass) + " · " + ScienceValue(SampleScience);
			}

			// Count each subject once when the same experiment is split over several drives.
			private static void Add(Dictionary<SubjectData, double> totals, SubjectData subject, double size)
			{
				totals.TryGetValue(subject, out double previous);
				totals[subject] = previous + size;
			}
		}

		private void ToggleUpload(VesselData vd)
		{
			if (CanAccess(vd)) vd.deviceTransmit = !vd.deviceTransmit;
		}

		private static string UploadStatus(VesselData vd)
		{
			if (!vd.deviceTransmit) return Lib.Color(Local.Generic_DISABLED, Lib.Kolor.Orange);
			if (vd.Connection.rate <= 0) return Lib.Color(Local.Management_NoDataLink, Lib.Kolor.Yellow);
			if (vd.TransmitRate > 0) return Lib.Color(DataRate(vd.TransmitRate), Lib.Kolor.Science);
			return Lib.Color(Local.Generic_ENABLED, Lib.Kolor.Green);
		}

		private static bool HasConnection(VesselData vd) => vd.Connection.linked || vd.CrewCount > 0 || vd.Vessel.isEVA;
		private bool CanAccess(VesselData vd) => vd != null && Resolve() == vd && vd.Evaluated &&
			(HasConnection(vd) || Lib.IsControlUnit(vd.Vessel));

		private static string RadiationTooltip(VesselData vd)
		{
			var sources = vd.RadiationSources;
			var text = new StringBuilder();
			void Source(string name, double rate)
			{
				if (rate == 0.0) return;
				if (text.Length > 0) text.AppendLine();
				text.Append(name).Append("  ");
				if (rate < 0) text.Append('-');
				text.Append(Lib.HumanReadableRadiation(Math.Abs(rate), false));
			}
			Source(Local.Planner_innerbelt, sources.innerBelt);
			Source(Local.Planner_outerbelt, sources.outerBelt);
			Source(Local.Planner_magnetopause, sources.magnetopause);
			Source(Local.Planner_solar, sources.stars);
			Source(Local.Planner_body, sources.bodies);
			Source(Local.Planner_background, sources.background);
			Source(Local.Monitor_Solarstorminprogress, sources.storm);
			Source(Local.Management_Emitters, sources.emitters);
			text.AppendLine().Append(Local.Management_Atmosphere).Append("  ").Append((1.0 - vd.EnvGammaTransparency).ToString("P1"));
			return text.ToString();
		}

		private int crewPage;
		private const int CrewColumns = 5;

		private void DrawCrew(VesselData vd)
		{
			if (vd.CrewCount == 0) return;
			var crew = Lib.CrewList(vd.Vessel);
			// Keep chronic conditions visible first. Custom profiles retain every rule, in configured order within each group.
			var rules = Profile.rules.OrderByDescending(r => r.lifetime || r.breakdown).ToList();
			int pages = Math.Max(1, (rules.Count + CrewColumns - 1) / CrewColumns);
			crewPage = Math.Min(crewPage, pages - 1);
			if (pages == 1) table.Section(Local.Management_Crew);
			else
			{
				table.Line(4);
				table.Line(17, true);
				string tip = Local.Management_Crew + "  " + (crewPage + 1) + " / " + pages;
				table.Cell(null, 18, tip, () => crewPage = (crewPage + pages - 1) % pages, Textures.KsmGuiTexHeaderArrowsLeft, iconSize: 12);
				table.Cell(Local.Management_Crew.ToUpperInvariant(), tip: tip, center: true);
				table.Cell(null, 18, tip, () => crewPage = (crewPage + 1) % pages, Textures.KsmGuiTexHeaderArrowsRight, iconSize: 12);
			}
			var visible = rules.Skip(crewPage * CrewColumns).Take(CrewColumns).ToList();
			if (visible.Count != 0)
			{
				table.Line(25, background: KsmGuiStyle.boxColor);
				table.Cell(null, 102);
				foreach (Rule rule in visible)
				{
					var icon = ManagementIcons.CrewRule(rule);
					table.Cell(icon == null ? rule.title : null, tip: rule.title, icon: icon,
						tint: new Color(0.78f, 0.78f, 0.78f), center: true, iconSize: 22);
				}
			}
			foreach (var member in crew)
			{
				var kd = DB.Kerbal(member.name);
				string role = kd.disabled ? Local.TELEMETRY_HYBERNATED
					: member.GetLocalizedTrait() + " · " + Local.Monitor_level + " " + member.experienceLevel;
				if (visible.Count == 0)
				{
					table.Field(member.displayName, role);
					continue;
				}
				table.Line(18, background: KsmGuiStyle.boxColor);
				table.Cell(member.displayName, 102, member.displayName + "\n" + role);
				foreach (var rule in visible)
				{
					if (kd.disabled || kd.rescue || rule.fatal_threshold <= 0) { table.Cell("-", tip: rule.title, center: true); continue; }
					var rd = kd.Rule(rule.name);
					if (double.IsNaN(rd.problem) || double.IsInfinity(rd.problem)) { table.Cell("—", tip: rule.title, center: true); continue; }
					var color = rd.problem >= rule.danger_threshold ? Lib.Kolor.Red : rd.problem >= rule.warning_threshold ? Lib.Kolor.Yellow : Lib.Kolor.None;
					string status = Lib.Color((rd.problem / rule.fatal_threshold).ToString("0.0%"), color);
					if (!double.IsNaN(rd.ChangePerSecond))
						status += rd.ChangePerSecond > 0 ? Lib.Color(" (+)", Lib.Kolor.Yellow) : rd.ChangePerSecond < 0 ? Lib.Color(" (-)", Lib.Kolor.Green) : "";
					table.Cell(status, center: true, hoverTip: () => CrewRuleTooltip(vd, member, rule, rd));
				}
			}
		}

		private static string CrewRuleTooltip(VesselData vd, ProtoCrewMember member, Rule rule, RuleData rd)
		{
			var tip = new StringBuilder(rule.title);
			if (!double.IsNaN(rd.ChangePerSecond))
			{
				tip.AppendLine().Append(Local.Management_Rate).Append("  ")
					.Append((rd.ChangePerSecond * 3600 / rule.fatal_threshold).ToString("+0.###%;-0.###%;0%")).Append("/h");
				if (rd.ChangePerSecond > 0)
					tip.AppendLine().Append(Local.Management_Threshold).Append("  ")
						.Append(Lib.HumanReadableDuration(Math.Max(0, rule.fatal_threshold - rd.problem) / rd.ChangePerSecond));
			}
			var resources = ResourceCache.Get(vd.Vessel);
			foreach (string mod in rule.modifiers)
				tip.AppendLine().Append(mod).Append("  ×").Append(Modifiers.Apply(vd.Vessel, vd, resources, mod).ToString("G3"));
			if (rule.variance > 0.0)
				tip.AppendLine().Append(Local.Management_KerbalVariance).Append("  ×").Append(rule.Variance(member, rd, rule.variance).ToString("G3"));
			if (rule.breakdown)
				tip.AppendLine().Append(Local.Management_Experience).Append("  ÷").Append(rule.ExperienceResistance(member).ToString("G3"));
			return tip.ToString();
		}

		private void DrawHabitat(VesselData vd)
		{
			table.Section(Local.Management_Vessel);
			string living = vd.CrewCount > 0 ? Lib.HumanReadableVolume(vd.VolumePerCrew) + " / " + Local.Management_Crew : Local.Generic_notapplicable;
			var comforts = vd.Comforts;
			bool comfort = Features.Comfort && comforts != null;
			string comfortTip = comfort ? comforts.Tooltip() : null;
			OverviewRow(Features.Radiation ? Local.TELEMETRY_habitatradiation : null,
				Features.Radiation ? RadiationValue(Sensor.HabitatRadiation(vd)) : null,
				Features.Radiation ? Local.TELEMETRY_shielding + "  " + Lib.HumanReadableShieldingLevel(vd.Shielding) + "\n" + RadiationTooltip(vd) : null,
				Features.LivingSpace ? Local.TELEMETRY_livingspace : null, living,
				Local.Habitat_Volume + "  " + Lib.HumanReadableVolume(vd.Volume) + "\n" + Local.Management_Crew + "  " + vd.CrewCount,
				leftLabelWidth: 89, rightLabelWidth: 82);
			bool hasSunShielding = Features.Radiation && vd.EnvHabitatInfo.habitatShieldings.Count > 0;
			string blocked = hasSunShielding ? (1.0 - vd.EnvHabitatInfo.AverageHabitatRadiation(1.0)).ToString("P1") : null;
			// Only unpacked physics measures felt acceleration. The surface and free-fall cases are also defined in analytic flight.
			Vessel v = vd.Vessel;
			double flightG = vd.EnvLanded ? v.mainBody.gravParameter / Math.Pow(v.mainBody.Radius + v.altitude, 2) / SpinComfort.StandardGravity
				: v.loaded && !v.packed ? v.geeForce : vd.EnvZeroG ? 0 : double.NaN;
			double spinG = vd.SpinSeatGravity;
			double gravity = double.IsNaN(spinG) ? flightG : double.IsNaN(flightG) ? spinG : Math.Max(flightG, spinG);
			string gravityTip = Local.Management_Gravity + "  " + FormatGravity(flightG) + "\n" + Local.Management_SpinGravity + "  " + FormatGravity(spinG);
			OverviewRow(hasSunShielding ? Local.Management_SunShielding : null, blocked, null,
				double.IsNaN(gravity) ? null : Local.Management_Gravity, FormatGravity(gravity), gravityTip, leftLabelWidth: 89, rightLabelWidth: 82);
			OverviewRow(Features.Pressure ? Local.TELEMETRY_pressure : null, vd.Pressure.ToString("P1"), Lib.HumanReadableNormalizedPressure(vd.Pressure),
				comfort ? Local.Comfort_exercise : null, comfort ? (comforts.exercise ? Local.Generic_YES : Local.Generic_NO) : null,
				comfortTip, leftLabelWidth: 89, rightLabelWidth: 82);
			OverviewRow(Features.Poisoning ? Local.TELEMETRY_co2level : null, vd.Poisoning.ToString("P2"), null,
				comfort ? Local.TELEMETRY_comfort : null, comfort ? comforts.factor.ToString("P1") : null, comfortTip, leftLabelWidth: 89, rightLabelWidth: 82);
			bool showEva = vd.CrewCount > 0 && Features.Pressure && Settings.LifeSupportAtmoLoss > 0;
			OverviewRow(Features.Shielding ? Local.TELEMETRY_shielding : null, Lib.HumanReadableShieldingLevel(vd.Shielding), null,
				showEva ? Local.TELEMETRY_EVAStatus : null, vd.Evas > 1 ? Local.TELEMETRY_EVAStatus1 : Local.TELEMETRY_EVAStatus2,
				leftLabelWidth: 89, rightLabelWidth: 82);
		}

		private static string FormatGravity(double g) => double.IsNaN(g) ? "-" : g.ToString("F2") + " g";

		private int resourceIndex;
		private const int AmountWidth = 60, LevelWidth = 53, RateWidth = 67, DepletionWidth = 72;
		private const int ResourceValueWidth = AmountWidth + LevelWidth + RateWidth + DepletionWidth;

		private void ResourceHeader()
		{
			resourceIndex = 0;
			table.Section(Local.TELEMETRY_SUPPLIES);
			table.Line(18, background: KsmGuiStyle.boxColor);
			table.Cell(Lib.Bold(Lib.UppercaseFirst(Local.Harvester_info2)), wrap: true, reservedWidth: ResourceValueWidth);
			table.Cell(Lib.Bold(Local.Management_Amount), AmountWidth, wrap: true);
			table.Cell(Lib.Bold(Local.Management_Level), LevelWidth, wrap: true);
			table.Cell(Lib.Bold(Local.Management_Rate), RateWidth, wrap: true);
			table.Cell(Lib.Bold(Local.Management_Depletion), DepletionWidth, wrap: true);
		}

		private static IEnumerable<ResourceInfo> VisibleResources(Vessel v) => ResourceCache.Get(v).GetAllResources(v)
			.Where(r => r.Capacity > 0 && PartResourceLibrary.Instance.GetDefinition(r.ResourceID)?.isVisible == true)
			.OrderBy(r => ResourceOrder(r.ResourceName)).ThenBy(r => r.ResourceName, StringComparer.Ordinal);

		private static int ResourceOrder(string name)
		{
			if (name == "ElectricCharge") return -1;
			int index = Profile.supplies.FindIndex(s => s.resource == name);
			return index >= 0 ? index : int.MaxValue;
		}

		private void ResourceRow(PartResourceDefinition definition, double amount, double capacity, double rate, double lifetime, string tooltip, bool active)
		{
			table.Line(18, background: resourceIndex++ % 2 == 0 ? KsmGuiStyle.selectedBoxColor : KsmGuiStyle.boxColor);
			string details = definition.displayName + "  " + Lib.HumanOrSIAmount(amount, definition.id)
				+ " / " + Lib.HumanOrSIAmount(capacity, definition.id);
			if (!string.IsNullOrEmpty(tooltip)) details += "\n" + tooltip;
			table.Cell(definition.displayName, tip: details, icon: ManagementIcons.Resource(definition.name), iconSize: 14,
				wrap: true, reservedWidth: ResourceValueWidth);
			string amountText = Settings.UseSIUnits && amount != 0 ? Lib.HumanOrSIAmount(amount, definition.id) : CompactAmount(amount);
			table.Cell(amountText, AmountWidth, details, wrap: true);
			double level = amount / capacity;
			table.Cell(level.ToString("P1"), LevelWidth, details, wrap: true);
			string change = Math.Abs(rate) < 1e-10 ? (active ? Lib.Color(Local.Management_Stable, Lib.Kolor.Green) : Local.Generic_NONE)
				: SignedRate(rate, definition.id, Math.Abs(rate) >= 100 ? "F0" : Math.Abs(rate) >= 10 ? "F1" : "F3");
			table.Cell(change, RateWidth, details, wrap: true);
			var supply = Profile.supplies.Find(s => s.resource == definition.name);
			var color = Lib.Kolor.Green;
			if (lifetime <= 0) color = Lib.Kolor.Orange;
			else if (lifetime > 0 && supply != null && level <= supply.low_threshold)
				color = level <= 0.005 ? Lib.Kolor.Red : Lib.Kolor.Yellow;
			table.Cell(Lib.Color(Depletion(lifetime), color), DepletionWidth, wrap: true);
		}

		private static string CompactAmount(double amount)
		{
			if (amount >= 1e6) return (amount / 1e6).ToString("F2") + " M";
			if (amount >= 1e3) return (amount / 1e3).ToString("F2") + " k";
			return amount.ToString("F1");
		}

		private static string Depletion(double lifetime) => double.IsNaN(lifetime) || double.IsInfinity(lifetime)
			? Local.Generic_PERPETUAL : lifetime <= 0 ? Local.Monitor_depleted : Lib.HumanReadableDuration(lifetime);

		private static string SignedRate(double rate, int id, string precision = "F3") => Math.Abs(rate) < 1e-10 ? Local.TELEMETRY_nochange
			: (rate > 0 ? "+" : "-") + Lib.HumanOrSIRate(Math.Abs(rate), id, precision: precision);
	}
}
