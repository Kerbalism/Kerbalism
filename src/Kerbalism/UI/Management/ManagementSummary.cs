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
			table.Line(16);
			table.Cell(Local.Management_CommsScience.ToUpperInvariant(), 175, center: true, fill: Color.black);
			table.Cell(null, 8);
			table.Cell(Local.TELEMETRY_ENVIRONMENT, center: true, fill: Color.black);
			table.Line(3);
			string linkTip = link.control_path == null ? link.target_name : string.Join("\n",
				link.control_path.Where(hop => hop != null).Select(hop => string.Join("  ", hop)));
			string body = Lib.BodyDisplayName(v.mainBody);
			if (!string.IsNullOrEmpty(vd.VesselSituations.BiomeTitle)) body += " (" + vd.VesselSituations.BiomeTitle + ")";
			string signal = link.linked ? Lib.Color(link.strength.ToString("P1"), link.strength < 0.2 ? Lib.Kolor.Red :
				link.strength < 0.5 ? Lib.Kolor.Yellow : Lib.Kolor.Green, true) : Local.TimeoutMsg2;
			OverviewRow(Local.Signal, signal, linkTip, Local.Planner_body, body, body);
			var situations = vd.VesselSituations.SituationsTitle.Concat(vd.VesselSituations.virtualBiomes.Select(b => b.Title())).ToList();
			string situation = situations.Count == 0 ? v.situation.displayDescription() : situations[0];
			if (situations.Count > 1) situation += " (+" + (situations.Count - 1) + ")";
			string upload = vd.deviceTransmit ? Local.Generic_ENABLED : Local.Generic_DISABLED;
			var uploadTip = new StringBuilder(upload).AppendLine().Append(Local.Management_MeasuredRate).Append("  ")
				.Append(DataRate(vd.TransmitRate)).Append(" / ").Append(DataRate(link.rate));
			foreach (File file in vd.filesTransmitted)
				uploadTip.AppendLine().Append(file.subjectData.FullTitle).Append("  ").Append(DataRate(file.transmitRate));
			OverviewRow(Features.Science ? Local.Management_Upload : null, Lib.Color(upload, vd.TransmitRate > 0 ? Lib.Kolor.Science : Lib.Kolor.Orange),
				uploadTip.ToString(), Local.Management_Situation, situation, string.Join("\n", situations),
				click: Features.Science ? (Action)(() => ToggleUpload(vd)) : null);
			var storage = new StorageSummary(Features.Science ? Drive.GetDrives(vd, true) : null);
			OverviewRow(Features.Science ? Local.Monitor_DATA : null, storage.Data, storage.DataTip, Local.Planner_temperature,
				Lib.HumanReadableTemp(vd.EnvTemperature), Sensor.Telemetry_tooltip(v, vd, "temperature"));
			OverviewRow(storage.HasSamples ? Local.Management_Samples : null, storage.Samples, storage.SampleTip,
				Features.Radiation ? Local.TELEMETRY_radiation : null, RadiationValue(vd.EnvRadiation), RadiationTooltip(vd));
			if (vd.SolarPanelsAverageExposure >= 0)
				table.Field(Local.TELEMETRY_SolarPanelsAverageExposure, vd.SolarPanelsAverageExposure.ToString("P1"), Local.TELEMETRY_SolarPanelsAverageExposure_desc);
			DrawCrew(vd);
			if (Features.Habitat && !v.isEVA && vd.Volume > 0) DrawHabitat(vd);
			ResourceHeader();
			foreach (ResourceInfo res in VisibleResources(v))
			{
				var def = PartResourceLibrary.Instance.GetDefinition(res.ResourceID);
				var flows = vd.Supply(res.ResourceName).ResourceBrokers;
				string brokers = string.Join("\n", flows.Select(b =>
					b.broker.Title + "  " + SignedRate(b.rate, res.ResourceID)));
				ResourceRow(def, res.Amount, res.Capacity, res.AverageRate, res.DepletionTime(), brokers, flows.Any(b => Math.Abs(b.rate) >= 1e-10));
			}
			foreach (var greenhouse in vd.Greenhouses)
				table.Field(Local.TELEMETRY_GREENHOUSE, string.IsNullOrEmpty(greenhouse.issue) ? Local.Greenhouse_producing : greenhouse.issue);
		}

		// Two independent 175-unit panels with the same gutter as the section headings.
		private void OverviewRow(string label, string value, string tip, string secondLabel, string secondValue,
			string secondTip = null, Action click = null, int leftLabelWidth = 62, int rightLabelWidth = 76)
		{
			if (label == null && secondLabel == null) return;
			Color left = label == null ? Color.clear : KsmGuiStyle.boxColor;
			Color right = secondLabel == null ? Color.clear : KsmGuiStyle.boxColor;
			table.Line(15);
			table.Cell(label, leftLabelWidth, tip, fill: left);
			table.Cell(label == null ? null : value, 175 - leftLabelWidth, tip, click, fill: left);
			table.Cell(null, 8);
			table.Cell(secondLabel, rightLabelWidth, secondTip, fill: right);
			table.Cell(secondLabel == null ? null : secondValue, tip: secondTip ?? secondValue, fill: right);
		}

		private static string DataSize(double value) => value < Lib.MBPerBitTenth ? "0 B" : Lib.HumanReadableDataSize(value);
		private static string DataRate(double value) => value < Lib.MBPerBitTenth ? "0 B/s" : Lib.HumanReadableDataRate(value);

		private static string ScienceValue(double value) => Lib.HumanReadableScience(value) + " " + Lib.InlineSpriteScience;

		private static string RadiationValue(double rate) => Lib.Color(Lib.HumanReadableRadiation(rate, false),
			rate > 1.0 / 3600.0 ? Lib.Kolor.Red : rate > 0.0195 / 3600.0 ? Lib.Kolor.Yellow : Lib.Kolor.Green);

		private readonly struct StorageSummary
		{
			internal readonly string Data, Samples, DataTip, SampleTip;
			internal readonly int FileCount, SampleCount;
			internal readonly double FileScience, SampleScience;
			internal readonly bool HasSamples;

			internal StorageSummary(List<Drive> drives) : this()
			{
				if (drives == null)
				{
					Data = Samples = Local.Generic_notapplicable;
					return;
				}
				double used = 0, capacity = 0, sampleMass = 0;
				int usedSlots = 0, slots = 0;
				bool unlimited = false, unlimitedSlots = false;
				var fileSizes = new Dictionary<SubjectData, double>();
				var sampleSizes = new Dictionary<SubjectData, double>();
				foreach (Drive drive in drives)
				{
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
				HasSamples = slots > 0 || unlimitedSlots || SampleCount > 0;
				Data = DataSize(used) + " / " + (unlimited ? "∞" : DataSize(capacity));
				Samples = usedSlots + " / " + (unlimitedSlots ? "∞" : slots.ToString()) + " " + Local.Generic_SLOTS;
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

		private static bool HasConnection(VesselData vd) => vd.Connection.linked || vd.CrewCount > 0 || vd.Vessel.isEVA;
		private bool CanAccess(VesselData vd) => vd != null && Resolve() == vd && vd.Evaluated && HasConnection(vd);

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
				table.Line(18, background: KsmGuiStyle.boxColor);
				table.Cell(member.displayName, 102, kd.disabled ? Local.TELEMETRY_HYBERNATED : member.displayName);
				foreach (var rule in visible)
				{
					if (kd.disabled || kd.rescue || rule.fatal_threshold <= 0) { table.Cell("-", tip: rule.title, center: true); continue; }
					var rd = kd.Rule(rule.name);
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
			OverviewRow(Features.Radiation ? Local.TELEMETRY_habitatradiation : null, RadiationValue(Sensor.HabitatRadiation(vd)),
				Local.TELEMETRY_shielding + "  " + Lib.HumanReadableShieldingLevel(vd.Shielding) + "\n" + RadiationTooltip(vd),
				Features.LivingSpace ? Local.TELEMETRY_livingspace : null, living,
				Local.Habitat_Volume + "  " + Lib.HumanReadableVolume(vd.Volume) + "\n" + Local.Management_Crew + "  " + vd.CrewCount,
				leftLabelWidth: 89, rightLabelWidth: 82);
			string blocked = vd.EnvHabitatInfo.habitatShieldings.Count == 0 ? "-" : (1.0 - vd.EnvHabitatInfo.AverageHabitatRadiation(1.0)).ToString("P1");
			// Only unpacked physics measures felt acceleration. The surface and free-fall cases are also defined in analytic flight.
			Vessel v = vd.Vessel;
			double flightG = vd.EnvLanded ? v.mainBody.gravParameter / Math.Pow(v.mainBody.Radius + v.altitude, 2) / SpinComfort.StandardGravity
				: v.loaded && !v.packed ? v.geeForce : vd.EnvZeroG ? 0 : double.NaN;
			double spinG = vd.SpinSeatGravity;
			double gravity = double.IsNaN(spinG) ? flightG : double.IsNaN(flightG) ? spinG : Math.Max(flightG, spinG);
			string gravityTip = Local.Management_Gravity + "  " + FormatGravity(flightG) + "\n" + Local.Management_SpinGravity + "  " + FormatGravity(spinG);
			OverviewRow(Features.Radiation ? Local.Management_SunShielding : null, blocked, null,
				Local.Management_Gravity, FormatGravity(gravity), gravityTip, leftLabelWidth: 89, rightLabelWidth: 82);
			OverviewRow(Features.Pressure ? Local.TELEMETRY_pressure : null, vd.Pressure.ToString("P1"), Lib.HumanReadableNormalizedPressure(vd.Pressure),
				comfort ? Local.Comfort_exercise : null, comfort ? (comforts.exercise ? Local.Generic_YES : Local.Generic_NO) : null,
				comfortTip, leftLabelWidth: 89, rightLabelWidth: 82);
			OverviewRow(Features.Poisoning ? Local.TELEMETRY_co2level : null, vd.Poisoning.ToString("P2"), null,
				comfort ? Local.TELEMETRY_comfort : null, comfort ? comforts.factor.ToString("P1") : null, comfortTip, leftLabelWidth: 89, rightLabelWidth: 82);
			if (Features.Radiation) table.Field(Local.Management_Shelter, string.Empty);
		}

		private static string FormatGravity(double g) => double.IsNaN(g) ? "-" : g.ToString("F2") + " g";

		private int resourceIndex;

		private void ResourceHeader()
		{
			resourceIndex = 0;
			table.Section(Local.TELEMETRY_SUPPLIES);
			table.Line(18, background: KsmGuiStyle.boxColor);
			table.Cell(Lib.Bold(Local.Harvester_info2));
			table.Cell(Lib.Bold(Local.Management_Amount), 60);
			table.Cell(Lib.Bold(Local.Management_Level), 60);
			table.Cell(Lib.Bold(Local.Management_Rate), 60);
			table.Cell(Lib.Bold(Local.Management_Depletion), 80);
		}

		private static IEnumerable<ResourceInfo> VisibleResources(Vessel v) => ResourceCache.Get(v).GetAllResources(v)
			.Where(r => r.Capacity > 0 && PartResourceLibrary.Instance.GetDefinition(r.ResourceID)?.isVisible == true)
			.OrderBy(r =>
			{
				if (r.ResourceID == Lib.ECResID) return -1;
				int index = Profile.supplies.FindIndex(s => s.resource == r.ResourceName);
				return index >= 0 ? index : int.MaxValue;
			});

		private void ResourceRow(PartResourceDefinition definition, double amount, double capacity, double rate, double lifetime, string tooltip, bool active)
		{
			table.Line(18, background: resourceIndex++ % 2 == 0 ? KsmGuiStyle.selectedBoxColor : KsmGuiStyle.boxColor);
			table.Cell(definition.displayName, tip: string.IsNullOrEmpty(tooltip) ? definition.displayName : definition.displayName + "\n" + tooltip,
				icon: ManagementIcons.Resource(definition.name), iconSize: 14);
			string amountText = Settings.UseSIUnits && amount != 0 ? Lib.HumanOrSIAmount(amount, definition.id) : CompactAmount(amount);
			table.Cell(amountText, 60, tooltip);
			double level = amount / capacity;
			table.Cell(level.ToString("P1"), 60);
			string change = Math.Abs(rate) < 1e-10 ? (active ? Lib.Color(Local.Management_Stable, Lib.Kolor.Green) : Local.Generic_NONE) : SignedRate(rate, definition.id);
			table.Cell(change, 60, tooltip);
			var supply = Profile.supplies.Find(s => s.resource == definition.name);
			var color = Lib.Kolor.Green;
			if (lifetime <= 0) color = Lib.Kolor.Orange;
			else if (lifetime > 0 && supply != null && level <= supply.low_threshold)
				color = level <= 0.005 ? Lib.Kolor.Red : Lib.Kolor.Yellow;
			table.Cell(Lib.Color(Depletion(lifetime), color), 80);
		}

		private static string CompactAmount(double amount)
		{
			if (amount >= 1e6) return (amount / 1e6).ToString("F2") + " M";
			if (amount >= 1e3) return (amount / 1e3).ToString("F2") + " k";
			return amount.ToString("F1");
		}

		private static string Depletion(double lifetime) => double.IsNaN(lifetime) || double.IsInfinity(lifetime)
			? Local.Generic_PERPETUAL : lifetime <= 0 ? Local.Monitor_depleted : Lib.HumanReadableDuration(lifetime);

		private static string SignedRate(double rate, int id) => Math.Abs(rate) < 1e-10 ? Local.TELEMETRY_nochange
			: (rate > 0 ? "+" : "-") + Lib.HumanOrSIRate(Math.Abs(rate), id);
	}
}
