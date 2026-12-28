using System;
using System.Linq;
using Plan = KERBALISM.Planner.Planner;

namespace KERBALISM
{
	internal sealed partial class ManagementWindow
	{
		private void DrawParameters()
		{
			table.Section(Local.Management_Parameters);
			var env = Plan.Environment;
			if (EditorLogic.RootPart == null || Lib.EditorShipManifest == null || env.body == null)
			{
				table.Line();
				table.Cell(Local.Management_NoShip);
				return;
			}
			Parameter(Local.Planner_Targetbody, Lib.BodyDisplayName(env.body), Plan.CycleBody);
			Parameter(Local.Planner_Targetsituation, Plan.CurrentSituation, Plan.CycleSituation);
			if (!env.body.isStar)
				Parameter(Local.Planner_vesselorbitalt, Lib.HumanReadableDistance(env.altitude), Plan.StepOrbitalAltitude);
			string sunlight = Plan.Sunlight == Plan.SunlightState.Shadow ? Local.Planner_Shadow
				: Plan.Sunlight == Plan.SunlightState.SunlightNominal ? Local.Planner_SunlightNominal : Local.Planner_SunlightSimulated;
			table.Line();
			table.Cell(Local.ExperimentReq_Sunlight, 142);
			table.Cell(sunlight.Replace("\n", " "), tip: sunlight, click: Plan.CycleSunlight);
		}

		private void DrawPlanner()
		{
			var env = Plan.Environment;
			if (EditorLogic.RootPart == null || Lib.EditorShipManifest == null || env.body == null)
			{
				table.Section(Local.Management_NoShip);
				return;
			}
			var ship = Plan.Ship;
			table.Section(Lib.BodyDisplayName(env.body) + "  ·  " + Plan.CurrentSituation, () => Navigate(Page.Parameters));
			table.Section(Local.TELEMETRY_ENVIRONMENT);
			OverviewRow(Local.Planner_temperature, Lib.HumanReadableTemp(env.temperature), null,
				Local.Planner_shadowtime, Lib.HumanReadableDuration(env.shadow_period));
			if (Features.Radiation)
				OverviewRow(Local.TELEMETRY_radiation, RadiationValue(env.landed ? env.surface_rad : env.magnetopause_rad), null,
					Local.Planner_innerbelt, RadiationValue(env.inner_rad));
			if (Features.Habitat)
			{
				table.Section(Local.Management_Vessel);
				var comforts = ship.comforts;
				bool hasComfort = Features.Comfort && comforts != null;
				string tip = hasComfort ? comforts.Tooltip() : null;
				string living = ship.crew_count == 0 ? Local.Generic_notapplicable : Lib.HumanReadableVolume(ship.volume / ship.crew_count) + " / " + Local.Management_Crew;
				OverviewRow(Local.Management_Crew, ship.crew_count + " / " + ship.crew_capacity, null,
					Features.LivingSpace ? Local.TELEMETRY_livingspace : null, living, Lib.HumanReadableVolume(ship.volume), leftLabelWidth: 88);
				OverviewRow(Features.Pressure ? Local.Planner_pressurized : null, ship.pressurized ? Local.Generic_YES : Local.Generic_NO, null,
					hasComfort ? Local.TELEMETRY_comfort : null, hasComfort ? comforts.factor.ToString("P1") : null, tip, leftLabelWidth: 88);
				OverviewRow(Features.Shielding ? Local.TELEMETRY_shielding : null, Lib.HumanReadableShieldingLevel(ship.shielding), null,
					hasComfort ? Local.Comfort_exercise : null, hasComfort && comforts.exercise ? Local.Generic_YES : Local.Generic_NO, tip, leftLabelWidth: 88);
				if (hasComfort)
				{
					string spin = ship.spinEstimate.available ? ship.spinEstimate.geeAtMaxRpm.ToString("F2") + " g  ·  " +
						ship.spinEstimate.qualifyingCapacity + " / " + ship.spinEstimate.seatsNeeded : Local.Comfort_spin_na;
					table.Field(Local.Comfort_spin, spin, tip);
				}
				if (Features.Radiation) table.Field(Local.Management_Shelter, string.Empty);
			}
			ResourceHeader();
			foreach (var res in Plan.Resources.OrderBy(r => r.resource_name != "ElectricCharge").ThenBy(r => r.resource_name, StringComparer.Ordinal))
			{
				var definition = PartResourceLibrary.Instance.GetDefinition(res.resource_name);
				if (res.capacity <= 0 || definition == null || !definition.isVisible) continue;
				ResourceRow(definition, res.storage, res.capacity, res.produced - res.consumed, res.Lifetime(), res.Tooltip(), res.produced > 0 || res.consumed > 0);
			}
			table.Line();
			table.Cell(Local.Management_Details, click: () => UI.Open(Plan.Details));
		}

	}
}
