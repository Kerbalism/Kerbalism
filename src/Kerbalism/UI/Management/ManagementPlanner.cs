using System.Linq;
using Plan = KERBALISM.Planner.Planner;

namespace KERBALISM
{
	internal sealed partial class ManagementWindow
	{
		private bool HasPlan()
		{
			if (EditorLogic.RootPart != null && Lib.EditorShipManifest != null && Plan.Environment.body != null) return true;
			table.Paragraph(Local.Management_NoShip);
			return false;
		}

		private void DrawPlannerDetails()
		{
			if (!HasPlan()) return;
			details.Clear();
			Plan.Details(details);
			details.DrawInto(table, showSelectors: false);
		}

		private void DrawParameters()
		{
			if (!HasPlan()) return;
			var env = Plan.Environment;
			Parameter(Local.Planner_Targetbody, Lib.BodyDisplayName(env.body), Plan.CycleBody);
			Parameter(Local.Planner_Targetsituation, Plan.CurrentSituation, Plan.CycleSituation);
			if (!env.body.isStar)
				Parameter(Local.Planner_vesselorbitalt, Lib.HumanReadableDistance(env.altitude), Plan.StepOrbitalAltitude, Local.Planner_vesselorbitalt_desc);
			string sunlight = Plan.Sunlight == Plan.SunlightState.Shadow ? Local.Planner_Shadow
				: Plan.Sunlight == Plan.SunlightState.SunlightNominal ? Local.Planner_SunlightNominal : Local.Planner_SunlightSimulated;
			string mode = Plan.Sunlight == Plan.SunlightState.Shadow ? Local.Planner_Shadow
				: Plan.Sunlight == Plan.SunlightState.SunlightNominal ? Local.Generic_NOMINAL : Local.SolarPanelFixer_simulated;
			Parameter(Local.ExperimentReq_Sunlight, mode, Plan.CycleSunlight, sunlight);
			table.Line(4);
			table.Paragraph(sunlight);
		}

		private void DrawPlanner()
		{
			if (!HasPlan()) return;
			var env = Plan.Environment;
			var ship = Plan.Ship;
			table.Section(Lib.BodyDisplayName(env.body) + "  ·  " + Plan.CurrentSituation, () => Navigate(Page.Parameters));
			table.Section(Local.TELEMETRY_ENVIRONMENT);
			OverviewRow(Local.Planner_temperature, Lib.HumanReadableTemp(env.temperature), null,
				Local.Planner_shadowtime, Lib.HumanReadableDuration(env.shadow_period), Local.Planner_shadowtime_desc, leftLabelWidth: 88);
			if (Features.Radiation)
				OverviewRow(Local.TELEMETRY_radiation, RadiationValue(env.landed ? env.surface_rad : env.magnetopause_rad), null,
					Radiation.Info(env.body).model.has_inner ? Local.Planner_innerbelt : null, RadiationValue(env.inner_rad), leftLabelWidth: 88);
			if (Features.Habitat && ship.crew_capacity > 0)
			{
				table.Section(Local.Management_Vessel);
				var comforts = ship.comforts;
				bool hasComfort = Features.Comfort && comforts != null;
				string tip = hasComfort ? comforts.Tooltip(false) : null;
				string living = ship.crew_count == 0 ? Local.Generic_notapplicable : Lib.HumanReadableVolume(ship.volume / ship.crew_count) + " / " + Local.Management_Crew;
				OverviewRow(Local.Management_Crew, ship.crew_count + " / " + ship.crew_capacity, null,
					Features.LivingSpace && ship.volume > 0 ? Local.TELEMETRY_livingspace : null, living, Lib.HumanReadableVolume(ship.volume), leftLabelWidth: 88);
				OverviewRow(Features.Pressure ? Local.Planner_pressurized : null, ship.pressurized ? Local.Generic_YES : Local.Generic_NO, null,
					hasComfort ? Local.TELEMETRY_comfort : null, hasComfort ? comforts.factor.ToString("P1") : null, tip, leftLabelWidth: 88);
				OverviewRow(Features.Shielding ? Local.TELEMETRY_shielding : null, Lib.HumanReadableShieldingLevel(ship.shielding), null,
					hasComfort ? Local.Comfort_exercise : null, hasComfort && comforts.exercise ? Local.Generic_YES : Local.Generic_NO, tip, leftLabelWidth: 88);
				if (hasComfort && PreferencesComfort.Instance.spinFirmGround && ship.spinEstimate.available)
				{
					string spin = ship.spinEstimate.geeAtMaxRpm.ToString("F2") + " g  ·  " +
						ship.spinEstimate.qualifyingCapacity + " / " + ship.spinEstimate.seatsNeeded;
					table.Field(Local.Comfort_spin, spin, tip);
				}
			}
			bool first = true;
			foreach (var res in Plan.Resources.OrderBy(r => ResourceOrder(r.resource_name)).ThenBy(r => r.resource_name, System.StringComparer.Ordinal))
			{
				var definition = PartResourceLibrary.Instance.GetDefinition(res.resource_name);
				if (res.capacity <= 0 || definition == null || !definition.isVisible) continue;
				if (first) { ResourceHeader(); first = false; }
				ResourceRow(definition, res.storage, res.capacity, res.produced - res.consumed, res.Lifetime(), res.Tooltip(), res.produced > 0 || res.consumed > 0);
			}
		}

	}
}
