using System;
using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using ModuleWheels;
using UnityEngine;

namespace KERBALISM.Planner
{

	///<summary> Planners simulator for resources contained, produced and consumed within the vessel </summary>
	public class ResourceSimulator
	{
		private class PlannerDelegate
		{
			internal MethodInfo methodInfo = null;
			internal IKerbalismModule module = null;

			public PlannerDelegate(IKerbalismModule module)
			{
				this.module = module;
			}

			public PlannerDelegate(MethodInfo methodInfo)
			{
				this.methodInfo = methodInfo;
			}

			internal string Invoke(PartModule m, List<KeyValuePair<string, double>> resourcesList, CelestialBody body, Dictionary<string, double> environment)
			{
				IKerbalismModule km = m as IKerbalismModule;
				if(km != null)
				{
					return km.PlannerUpdate(resourcesList, body, environment);
				}

				var result = methodInfo.Invoke(m, new object[] { resourcesList, body, environment });
				if (result != null) return result.ToString();
				return Local.Statu_unknown;
			}
		}

		private static readonly Dictionary<string, PlannerDelegate> apiDelegates = new Dictionary<string, PlannerDelegate>();
		private static readonly List<string> unsupportedModules = new List<string>();

		private static Type[] plannerMethodSignature = { typeof(List<KeyValuePair<string, double>>), typeof(CelestialBody), typeof(Dictionary<string, double>) };

		/// <summary>
		/// run simulator to get statistics a fraction of a second after the vessel would spawn
		/// in the configured environment (celestial body, orbit height and presence of sunlight)
		/// </summary>
		public void Analyze(List<Part> parts, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			// reach steady state, so all initial resources like WasteAtmosphere are produced
			// it is assumed that one cycle is needed to produce things that don't need inputs
			// another cycle is needed for processes to pick that up
			// another cycle may be needed for results of those processes to be picked up
			// two additional cycles are for having some margin
			for (int i = 0; i < 5; i++)
			{
				RunSimulator(parts, env, va);
			}

			// Do the actual run people will see from the simulator UI
			foreach (SimulatedResource r in resources.Values)
			{
				r.ResetSimulatorDisplayValues();
			}
			RunSimulator(parts, env, va);
		}

		/// <summary>run a single timestamp of the simulator</summary>
		private void RunSimulator(List<Part> parts, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			// clear previous resource state
			resources.Clear();

			// get amount and capacity from parts
			foreach (Part p in parts)
			{
				for (int i = 0; i < p.Resources.Count; ++i)
				{
					Process_part(p, p.Resources[i].resourceName);
#if DEBUG_RESOURCES
					p.Resources[i].isVisible = true;
					p.Resources[i].isTweakable = true;
#endif
				}
			}

			// process all rules
			foreach (Rule r in Profile.rules)
			{
				if (r.input.Length > 0 && r.rate > 0.0)
				{
					Process_rule(parts, r, env, va);
				}
			}

			// process all processes
			foreach (Process p in Profile.processes)
			{
				Process_process(parts, p, env, va);
			}

			// process all modules
			foreach (Part p in parts)
			{
				// get planner controller in the part
				PlannerController ctrl = p.FindModuleImplementingFast<PlannerController>();

				// ignore all modules in the part if specified in controller
				if (ctrl != null && !ctrl.considered)
					continue;

				// for each module
				foreach (PartModule m in p.Modules)
				{
					// skip disabled modules
					// rationale: the Selector disable non-selected modules in this way
					if (!m.isEnabled)
						continue;

					if (IsModuleKerbalismAware(m))
					{
						Process_apiModule(m, env, va);
					}
					else
					{
						switch (m.moduleName)
						{
							case "Greenhouse":
								Process_greenhouse(m as Greenhouse, env, va);
								break;
							case "GravityRing":
								Process_ring(m as GravityRing);
								break;
							case "Harvester":
								Process_harvester(m as Harvester, va);
								break;
							case "Laboratory":
								Process_laboratory(m as Laboratory);
								break;
							case "Experiment":
								Process_experiment(m as Experiment);
								break;
							case "ModuleCommand":
								Process_command(m as ModuleCommand);
								break;
							case "ModuleGenerator":
								Process_generator(m as ModuleGenerator, p);
								break;
							case "ModuleResourceConverter":
								Process_converter(m as ModuleResourceConverter, va);
								break;
							case "ModuleKPBSConverter":
								Process_converter(m as ModuleResourceConverter, va);
								break;
							case "ModuleResourceHarvester":
								Process_stockharvester(m as ModuleResourceHarvester, va);
								break;
							case "ModuleScienceConverter":
								Process_stocklab(m as ModuleScienceConverter);
								break;
							case "ModuleActiveRadiator":
								Process_radiator(m as ModuleActiveRadiator);
								break;
							case "USRadiatorSwitch":
								// SystemHeatRadiatorKerbalism owns resource accounting when present.
								if (!p.HasModuleImplementingFast<SystemHeatRadiatorKerbalism>())
									Process_usRadiatorSwitch(m);
								break;
							case "ModuleWheelMotor":
								Process_wheel_motor(m as ModuleWheelMotor);
								break;
							case "ModuleWheelMotorSteering":
								Process_wheel_steering(m as ModuleWheelMotorSteering);
								break;
							case "ModuleLight":
							case "ModuleColoredLensLight":
							case "ModuleMultiPointSurfaceLight":
								Process_light(m as ModuleLight);
								Process_light(m as ModuleLight);
								Process_light(m as ModuleLight);
								break;
							case "KerbalismScansat":
								Process_scanner(m as KerbalismScansat);
								break;
							case "FissionGenerator":
								Process_fission_generator(p, m);
								break;
							case "ModuleRadioisotopeGenerator":
								Process_radioisotope_generator(p, m);
								break;
							case "ModuleCryoTank":
								// CryoTankKerbalismUpdater owns planner rates when present (per-fuel CoolingCost).
								if (!p.HasModuleImplementingFast<CryoTankKerbalismUpdater>())
									Process_cryotank(p, m);
								break;
							case "ModuleRTAntennaPassive":
								Process_rtantenna(m);
								break;
							//case "ModuleRTAntenna":
							case "AntennaDataTransmitterRemoteTech":
								Process_rtantenna_transmitter(m as AntennaDataTransmitterRemoteTech);
								break;
							case "ModuleDataTransmitter":
							case "ModuleDataTransmitterFeedeable": // NearFutureExploration derivative
								Process_datatransmitter(m as ModuleDataTransmitter);
								break;
							case "ModuleEngines":
								Process_engines(m as ModuleEngines);
								break;
							case "ModuleEnginesFX":
								Process_enginesfx(m as ModuleEnginesFX);
								break;
							case "ModuleRCS":
								Process_rcs(m as ModuleRCS);
								break;
							case "ModuleRCSFX":
								Process_rcsfx(m as ModuleRCSFX);
								break;
							case "SolarPanelFixer":
								Process_solarPanel(m as SolarPanelFixer, env);
								break;
						}
					}
				}
			}

			// execute all possible recipes
			bool executing = true;
			while (executing)
			{
				executing = false;
				for (int i = 0; i < recipes.Count; ++i)
				{
					SimulatedRecipe recipe = recipes[i];
					if (recipe.left > double.Epsilon)
					{
						executing |= recipe.Execute(this);
					}
				}
			}
			recipes.Clear();

			// clamp all resources
			foreach (KeyValuePair<string, SimulatedResource> pair in resources)
				pair.Value.Clamp();
		}

		private void Process_apiModule(PartModule m, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			List<KeyValuePair<string, double>> resourcesList = new List<KeyValuePair<string, double>>();

			Dictionary<string, double> environment = new Dictionary<string, double>();
			environment["altitude"] = env.altitude;
			environment["orbital_period"] = env.orbital_period;
			environment["shadow_period"] = env.shadow_period;
			environment["shadow_time"] = env.shadow_time;
			environment["albedo_flux"] = env.albedo_flux;
			environment["solar_flux"] = env.solar_flux;
			environment["sun_dist"] = env.sun_dist;
			environment["temperature"] = env.temperature;
			environment["total_flux"] = env.total_flux;
			environment["temperature"] = env.temperature;
			environment["sunlight"] = Planner.Sunlight == Planner.SunlightState.Shadow ? 0 : 1;

			Lib.LogDebug("resource count before call " + resourcesList.Count);
			string title;
			IKerbalismModule km = m as IKerbalismModule;
			if (km != null)
				title = km.PlannerUpdate(resourcesList, env.body, environment);
			else
				title = apiDelegates[m.moduleName].Invoke(m, resourcesList, env.body, environment);
			Lib.LogDebug("resource count after call " + resourcesList.Count);

			foreach (var p in resourcesList)
			{
				var res = Resource(p.Key);
				if (p.Value >= 0)
					res.Produce(p.Value, title);
				else
					res.Consume(-p.Value, title);
			}
		}

		private bool IsModuleKerbalismAware(PartModule m)
		{
			if (m is IKerbalismModule) return true;

			if (apiDelegates.ContainsKey(m.moduleName)) return true;
			if (unsupportedModules.Contains(m.moduleName)) return false;

			MethodInfo methodInfo = m.GetType().GetMethod("PlannerUpdate", plannerMethodSignature);
			if (methodInfo == null)
			{
				unsupportedModules.Add(m.moduleName);
				return false;
			}

			apiDelegates[m.moduleName] = new PlannerDelegate(methodInfo);
			return true;
		}

		/// <summary>obtain information on resource metrics for any resource contained within simulated vessel</summary>
		public SimulatedResource Resource(string name)
		{
			SimulatedResource res;
			if (!resources.TryGetValue(name, out res))
			{
				res = new SimulatedResource(name);
				resources.Add(name, res);
			}
			return res;
		}

		/// <summary>transfer per-part resources to the simulator</summary>
		void Process_part(Part p, string res_name)
		{
			SimulatedResourceView res = Resource(res_name).GetSimulatedResourceView(p);
			res.AddPartResources(p);
		}

		/// <summary>process a rule and add/remove the resources from the simulator</summary>
		private void Process_rule_inner_body(double k, Part p, Rule r, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			// deduce rate per-second
			double rate = va.crew_count * (r.interval > 0.0 ? r.rate / r.interval : r.rate);

			// prepare recipe
			if (r.output.Length == 0)
			{
				// Use localized title, not internal rule name
				Resource(r.input).Consume(rate * k, r.title);
			}
			else if (rate > double.Epsilon)
			{
				// - rules always dump excess overboard (because it is waste)
				SimulatedRecipe recipe = new SimulatedRecipe(p, r.title);
				recipe.Input(r.input, rate * k);
				recipe.Output(r.output, rate * k * r.ratio, true);
				recipes.Add(recipe);
			}
		}

		/// <summary>determine if the resources involved are restricted to a part, and then process a rule</summary>
		public void Process_rule(List<Part> parts, Rule r, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			// evaluate modifiers
			double k = Modifiers.Evaluate(env, va, this, r.modifiers);
			Process_rule_inner_body(k, null, r, env, va);
		}

		/// <summary>process the process and add/remove the resources from the simulator</summary>
		private void Process_process_inner_body(double k, Part p, Process pr, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			// prepare recipe
			SimulatedRecipe recipe = new SimulatedRecipe(p, pr.title);
			foreach (KeyValuePair<string, double> input in pr.inputs)
			{
				recipe.Input(input.Key, input.Value * k);
			}
			foreach (KeyValuePair<string, double> output in pr.outputs)
			{
				recipe.Output(output.Key, output.Value * k, pr.defaultDumpValve.Check(output.Key));
			}
			recipes.Add(recipe);
		}

		/// <summary>process the process and add/remove the resources from the simulator for the entire vessel at once</summary>
		private void Process_process_vessel_wide(Process pr, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			// evaluate modifiers
			double k = Modifiers.Evaluate(env, va, this, pr.modifiers);
			if (pr.specialist_bonus)
				k *= Process.SpecialistEfficiencyBonus(va.crew);
			Process_process_inner_body(k, null, pr, env, va);
		}

		/// <summary>
		/// determine if the resources involved are restricted to a part, and then process
		/// the process and add/remove the resources from the simulator
		/// </summary>
		/// <remarks>while rules are usually input or output only, processes transform input to output</remarks>
		public void Process_process(List<Part> parts, Process pr, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			Process_process_vessel_wide(pr, env, va);
		}

		void Process_greenhouse(Greenhouse g, EnvironmentAnalyzer env, VesselAnalyzer va)
		{
			// skip disabled greenhouses
			if (!g.active)
				return;

			// Natural lighting, plus artificial only when lamps exist (ec_rate > 0).
			double natural = env.solar_flux;
			double lamp_ec_rate = g.ec_rate * g.ec_rate_mult;
			double artificial = lamp_ec_rate > double.Epsilon
				? Math.Max(g.light_tolerance - natural, 0.0)
				: 0.0;
			bool lighting = natural + artificial >= g.light_tolerance;
			bool pressure = va.pressurized || g.pressure_tolerance <= double.Epsilon;
			bool radiation = g.radiation_tolerance <= double.Epsilon
				|| (env.landed ? env.surface_rad : env.magnetopause_rad) * (1.0 - va.shielding) < g.radiation_tolerance;

			// Runtime pauses the whole process when an environmental constraint fails.
			if (!lighting || !pressure || !radiation)
				return;

			// shortcut to resources
			SimulatedResource ec = Resource("ElectricCharge");
			SimulatedResource res = Resource(g.crop_resource);

			// if lamps are on and artificial lighting is required
			if (artificial > double.Epsilon)
			{
				// consume ec for the lamps
				ec.Consume(lamp_ec_rate * (artificial / g.light_tolerance), Local.Planner_source_greenhouse);
			}

			// execute recipe
			SimulatedRecipe recipe = new SimulatedRecipe(g.part, Local.Planner_source_greenhouse);
			foreach (ModuleResource input in g.resHandler.inputResources)
			{
				double rate = input.rate * g.input_rate_mult;
				// WasteAtmosphere is primary combined input
				if (g.WACO2 && input.name == Habitat.WasteAtmoResName)
					recipe.Input(input.name, env.breathable ? 0.0 : rate, "CarbonDioxide");
				// CarbonDioxide is secondary combined input
				else if (g.WACO2 && input.name == "CarbonDioxide")
					recipe.Input(input.name, env.breathable ? 0.0 : rate, "");
				// if atmosphere is breathable disable WasteAtmosphere / CO2
				else if (!g.WACO2 && (input.name == "CarbonDioxide" || input.name == Habitat.WasteAtmoResName))
					recipe.Input(input.name, env.breathable ? 0.0 : rate, "");
				else
					recipe.Input(input.name, rate);
			}
			foreach (ModuleResource output in g.resHandler.outputResources)
			{
				// if atmosphere is breathable disable Oxygen
				if (output.name == "Oxygen")
					recipe.Output(output.name, env.breathable ? 0.0 : output.rate, true);
				else
					recipe.Output(output.name, output.rate, true);
			}
			recipes.Add(recipe);

			// note: we are assuming the inputs are satisfied, we can't really do otherwise here
			res.Produce(g.FoodRate, Local.Planner_source_greenhouse);
		}


		void Process_ring(GravityRing ring)
		{
			if (ring.deployed)
				Resource("ElectricCharge").Consume(ring.ec_rate, Local.Planner_source_gravityring);
		}

		void Process_harvester(Harvester harvester, VesselAnalyzer va)
		{
			if (harvester.running && harvester.simulated_abundance > harvester.min_abundance)
			{
				SimulatedRecipe recipe = new SimulatedRecipe(harvester.part, Local.Planner_source_harvester);
				if (harvester.ec_rate > double.Epsilon) recipe.Input("ElectricCharge", harvester.ec_rate);
				recipe.Output(
					harvester.resource,
					Harvester.AdjustedRate(harvester, new CrewSpecs("Engineer@0"), va.crew, harvester.simulated_abundance),
					dump: false);
				recipes.Add(recipe);
			}
		}

		void Process_laboratory(Laboratory lab)
		{
			// note: we are not checking if there is a scientist in the part
			if (lab.running)
			{
				Resource("ElectricCharge").Consume(lab.ec_rate, Local.Planner_source_laboratory);
			}
		}


		void Process_experiment(Experiment exp)
		{
			try
			{
				if (exp.Running)
				{
					Resource("ElectricCharge").Consume(exp.ec_rate, exp.ExpInfo.SampleMass == 0.0 ? Local.Planner_source_sensor : Local.Planner_source_experiment);
				}
			}
			catch
			{
				//silences weird/broken experiments from logspamming.
			}
		}


		void Process_command(ModuleCommand command)
		{
			foreach (ModuleResource res in command.resHandler.inputResources)
			{
				Resource(res.name).Consume(res.rate, Local.Planner_source_command);
			}
		}


		void Process_generator(ModuleGenerator generator, Part p)
		{
			// skip launch clamps, that include a generator
			if (Lib.PartName(p) == "launchClamp1")
				return;

			SimulatedRecipe recipe = new SimulatedRecipe(p, Local.Planner_source_generator);
			foreach (ModuleResource res in generator.resHandler.inputResources)
			{
				recipe.Input(res.name, res.rate);
			}
			foreach (ModuleResource res in generator.resHandler.outputResources)
			{
				recipe.Output(res.name, res.rate, true);
			}
			recipes.Add(recipe);
		}


		void Process_converter(ModuleResourceConverter converter, VesselAnalyzer va)
		{
			// calculate experience bonus
			float exp_bonus = converter.UseSpecialistBonus
			  ? converter.EfficiencyBonus * (converter.SpecialistBonusBase + (converter.SpecialistEfficiencyFactor * (va.crew_engineer_maxlevel + 1)))
			  : 1.0f;

			// use part name as recipe name
			// - include crew bonus in the recipe name
			string recipe_name = Lib.BuildString(converter.part.partInfo.title, " (efficiency: ", Lib.HumanReadablePerc(exp_bonus), ")");

			// generate recipe
			SimulatedRecipe recipe = new SimulatedRecipe(converter.part, recipe_name);
			foreach (ResourceRatio res in converter.inputList)
			{
				recipe.Input(res.ResourceName, res.Ratio * exp_bonus);
			}
			foreach (ResourceRatio res in converter.outputList)
			{
				recipe.Output(res.ResourceName, res.Ratio * exp_bonus, res.DumpExcess);
			}
			recipes.Add(recipe);
		}


		void Process_stockharvester(ModuleResourceHarvester harvester, VesselAnalyzer va)
		{
			// calculate experience bonus
			float exp_bonus = harvester.UseSpecialistBonus
			  ? harvester.EfficiencyBonus * (harvester.SpecialistBonusBase + (harvester.SpecialistEfficiencyFactor * (va.crew_engineer_maxlevel + 1)))
			  : 1.0f;

			// use part name as recipe name
			// - include crew bonus in the recipe name
			string recipe_name = Lib.BuildString(harvester.part.partInfo.title, " (efficiency: ", Lib.HumanReadablePerc(exp_bonus), ")");

			// generate recipe
			SimulatedRecipe recipe = new SimulatedRecipe(harvester.part, recipe_name);
			foreach (ResourceRatio res in harvester.inputList)
			{
				recipe.Input(res.ResourceName, res.Ratio);
			}
			recipe.Output(harvester.ResourceName, harvester.Efficiency * exp_bonus, true);
			recipes.Add(recipe);
		}


		void Process_stocklab(ModuleScienceConverter lab)
		{
			Resource("ElectricCharge").Consume(lab.powerRequirement, Local.Planner_source_lab);
		}


		void Process_radiator(ModuleActiveRadiator radiator)
		{
			// note: IsCooling is not valid in the editor, for deployable radiators,
			// we will have to check if the related deploy module is deployed
			// we use PlannerController instead
			foreach (ModuleResource res in radiator.resHandler.inputResources)
			{
				Resource(res.name).Consume(res.rate, Local.Planner_source_radiator);
			}
		}

		/// <summary>
		/// Universal Storage 2 mesh-switch radiator. EC rate follows RadiatorEnergy[CurrentSelection]
		/// (structural variants are 0). Falls back to ModuleActiveRadiator / resHandler.
		/// </summary>
		void Process_usRadiatorSwitch(PartModule module)
		{
			try
			{
				int selection = Lib.ReflectionValue<int>(module, "CurrentSelection");
				string energyStr = Lib.ReflectionValue<string>(module, "RadiatorEnergy");
				if (!string.IsNullOrEmpty(energyStr))
				{
					string[] energies = energyStr.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
					if (selection >= 0 && selection < energies.Length
						&& double.TryParse(energies[selection].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double rate)
						&& !double.IsNaN(rate) && !double.IsInfinity(rate))
					{
						if (rate > 0.0)
							Resource("ElectricCharge").Consume(rate, Local.Planner_source_radiator);
						return;
					}
				}
			}
			catch (Exception)
			{
				// fall through to resHandler
			}

			ModuleActiveRadiator stock = module as ModuleActiveRadiator;
			if (stock != null)
			{
				Process_radiator(stock);
				return;
			}

			if (module.resHandler != null)
			{
				foreach (ModuleResource res in module.resHandler.inputResources)
				{
					Resource(res.name).Consume(res.rate, Local.Planner_source_radiator);
				}
			}
		}


		void Process_wheel_motor(ModuleWheelMotor motor)
		{
			foreach (ModuleResource res in motor.resHandler.inputResources)
			{
				Resource(res.name).Consume(res.rate, Local.Planner_source_wheel);
			}
		}


		void Process_wheel_steering(ModuleWheelMotorSteering steering)
		{
			foreach (ModuleResource res in steering.resHandler.inputResources)
			{
				Resource(res.name).Consume(res.rate, Local.Planner_source_wheel);
			}
		}


		void Process_light(ModuleLight light)
		{
			if (light.useResources && light.isOn)
			{
				Resource("ElectricCharge").Consume(light.resourceAmount, Local.Planner_source_light);
			}
		}


		void Process_scanner(KerbalismScansat m)
		{
			Resource("ElectricCharge").Consume(m.ec_rate, Local.Planner_source_scanner);
		}


		void Process_fission_generator(Part p, PartModule m)
		{
			double max_rate = Lib.ReflectionValue<float>(m, "PowerGeneration");

			// get fission reactor tweakable, will default to 1.0 for other modules
			ModuleResourceConverter reactor = p.FindModuleImplementingFast<ModuleResourceConverter>();
			double tweakable = reactor == null ? 1.0 : Lib.ReflectionValue<float>(reactor, "CurrentPowerPercent") * 0.01f;

			Resource("ElectricCharge").Produce(max_rate * tweakable, Local.Planner_source_fissiongenerator);
		}


		void Process_radioisotope_generator(Part p, PartModule m)
		{
			double max_rate = Lib.ReflectionValue<float>(m, "BasePower");

			Resource("ElectricCharge").Produce(max_rate, Local.Planner_source_radioisotopegenerator);
		}


		void Process_cryotank(Part p, PartModule m)
		{
			// Fallback when CryoTankKerbalismUpdater is absent.
			// CoolingCost may be module-level and/or per BOILOFFCONFIG fuel entry.
			bool available = Lib.ReflectionValue<bool>(m, "CoolingEnabled");
			IList fuels = Lib.ReflectionValue<IList>(m, "fuels");
			if (fuels == null)
				return;

			float module_cooling_cost = Lib.ReflectionValue<float>(m, "CoolingCost");
			float present_fuel_cooling_cost = 0f;
			double total_amount = 0.0;

			foreach (object fuel in fuels)
			{
				string fuel_name = Lib.ReflectionValue<string>(fuel, "fuelName");
				if (fuel_name == null)
					continue;

				double amount = Lib.Amount(p, fuel_name);
				if (amount <= double.Epsilon)
					continue;

				present_fuel_cooling_cost += Lib.ReflectionValue<float>(fuel, "coolingCost");
				total_amount += amount;

				if (!available)
				{
					double boiloff_rate = Lib.ReflectionValue<float>(fuel, "boiloffRate") / 360000.0f;
					Resource(fuel_name).Consume(amount * boiloff_rate, Local.Planner_source_cryotank);
				}
			}

			if (available && total_amount > double.Epsilon)
			{
				double total_cost = (module_cooling_cost + present_fuel_cooling_cost) * total_amount * 0.001;
				if (total_cost > 0.0)
					Resource("ElectricCharge").Consume(total_cost, Local.Planner_source_cryotank);
			}
		}

		void Process_rtantenna(PartModule m)
		{
			Resource("ElectricCharge").Consume(0.0005, Local.Planner_source_comms_control);   // 3km range needs approx 0.5 Watt
		}

		// following the naming conventions that I see here.
		void Process_rtantenna_transmitter(AntennaDataTransmitterRemoteTech adt)
		{
			Resource("ElectricCharge").Consume(adt.energyCost, Local.Planner_source_comms_idle);
			Resource("ElectricCharge").Consume(adt.packetResourceCost * adt.packetSize / adt.packetInterval, Local.Planner_source_comms_transmitting);
		}

		void Process_datatransmitter(ModuleDataTransmitter mdt)
		{
			switch (mdt.antennaType)
			{
				case AntennaType.INTERNAL:
					Resource("ElectricCharge").Consume(mdt.DataResourceCost * mdt.DataRate * Settings.TransmitterPassiveEcFactor, Local.Planner_source_comms_idle);
					break;
				default:
					Resource("ElectricCharge").Consume(mdt.DataResourceCost * mdt.DataRate * Settings.TransmitterActiveEcFactor, Local.Planner_source_comms_transmitting);
					break;
			}
		}

		const double PlannerPropellantGrav = 9.81;

		/// <summary>ModuleEngines editor throttle is 0–100.</summary>
		static float PlannerEngineThrottlePercent(float thrustPercentage)
		{
			return thrustPercentage / 100f;
		}

		/// <summary>ModuleRCS editor throttle is usually 0–1 (default 1); some parts use 0–100.</summary>
		static float PlannerRcsThrottle(ModuleRCS rcs)
		{
			float t = rcs.thrustPercentage;
			if (t > 1.0f)
				t /= 100f;
			return Mathf.Clamp01(t);
		}

		/// <summary>
		/// Mixture-weighted propellant rates (DynamicBatteryStorage ModuleEnginesPowerHandler).
		/// Engines use getMaxFuelFlow for EC so planner matches the part action window.
		/// </summary>
		static void ConsumeElectricPropellants(
			List<Propellant> propellants,
			float throttle,
			double massFlowTotal,
			ModuleEngines engForStockEc,
			string category,
			ResourceSimulator sim)
		{
			if (propellants == null || propellants.Count == 0 || throttle <= 0f || massFlowTotal <= 0.0)
				return;

			double ecRatio = 0.0;
			bool usesCharge = false;
			double massFlowSum = 0.0;
			double ratioSum = 0.0;
			Propellant ecPropellant = null;

			for (int i = 0; i < propellants.Count; i++)
			{
				Propellant prop = propellants[i];
				if (prop.id == PartResourceLibrary.ElectricityHashcode)
				{
					usesCharge = true;
					ecRatio = prop.ratio;
					ecPropellant = prop;
				}
				else
				{
					ratioSum += prop.ratio;
					PartResourceDefinition def = PartResourceLibrary.Instance.GetDefinition(prop.name);
					if (def != null)
						massFlowSum += prop.ratio * def.density;
				}
			}

			if (ratioSum <= double.Epsilon)
				return;

			double mixtureRatio = massFlowSum / ratioSum;
			double totalRate = 0.0;

			for (int i = 0; i < propellants.Count; i++)
			{
				Propellant prop = propellants[i];
				if (prop.id == PartResourceLibrary.ElectricityHashcode)
					continue;

				double rate = (massFlowTotal / mixtureRatio) * prop.ratio / ratioSum;
				totalRate += rate;

				double scaled = rate * throttle;
				ConsumeTrackedPropellant(prop.name, scaled, category, sim);
			}

			if (!usesCharge)
				return;

			// Stock API matches PAW "input power"; DBS formula can differ by ~0.01% (g, float Isp, rounding).
			if (engForStockEc != null && ecPropellant != null)
			{
				float ecFlow = engForStockEc.getMaxFuelFlow(ecPropellant);
				if (ecFlow > 0f)
				{
					sim.Resource("ElectricCharge").Consume(ecFlow * throttle, category);
					return;
				}
			}

			sim.Resource("ElectricCharge").Consume(ecRatio / ratioSum * totalRate * throttle, category);
		}

		static void ConsumeTrackedPropellant(string resourceName, double rate, string category, ResourceSimulator sim)
		{
			switch (resourceName)
			{
				case "ElectricCharge":
					sim.Resource("ElectricCharge").Consume(rate, category);
					break;
				case "LqdHydrogen":
					sim.Resource("LqdHydrogen").Consume(rate, category);
					break;
				case "Lithium":
					sim.Resource("Lithium").Consume(rate, category);
					break;
				case "XenonGas":
					sim.Resource("XenonGas").Consume(rate, category);
					break;
				case "ArgonGas":
					sim.Resource("ArgonGas").Consume(rate, category);
					break;
			}
		}

		static void ConsumeEnginePropellants(ModuleEngines eng, string category, ResourceSimulator sim)
		{
			if (eng.propellants == null || eng.propellants.Count == 0 || eng.thrustPercentage <= 0.0f)
				return;

			float throttle = PlannerEngineThrottlePercent(eng.thrustPercentage);
			float isp = eng.atmosphereCurve != null ? eng.atmosphereCurve.Evaluate(0f) : 0f;
			if (isp <= float.Epsilon)
				return;

			double massFlowTotal = eng.maxThrust / (PlannerPropellantGrav * isp);
			ConsumeElectricPropellants(eng.propellants, throttle, massFlowTotal, eng, category, sim);
		}

		static void ConsumeRcsPropellants(ModuleRCS rcs, string category, ResourceSimulator sim)
		{
			if (rcs.propellants == null || rcs.propellants.Count == 0 || rcs.thrustPercentage <= 0.0f)
				return;

			// thrusterPower is FX-only on many mod RCS (e.g. 250), not flow scale.
			float throttle = PlannerRcsThrottle(rcs);
			if (throttle <= 0f || rcs.maxFuelFlow <= 0.0)
				return;

			// maxFuelFlow is in t/s and resource densities are t/unit, so use the same
			// mixture-density conversion as engines without an extra kg conversion.
			ConsumeElectricPropellants(rcs.propellants, throttle, rcs.maxFuelFlow, null, category, sim);
		}

		void Process_engines(ModuleEngines me)
		{
			ConsumeEnginePropellants(me, "engines", this);
		}

		void Process_enginesfx(ModuleEnginesFX mefx)
		{
			ConsumeEnginePropellants(mefx, "engines", this);
		}

		void Process_rcs(ModuleRCS mr)
		{
			ConsumeRcsPropellants(mr, "rcs", this);
		}

		void Process_rcsfx(ModuleRCSFX mrfx)
		{
			ConsumeRcsPropellants(mrfx, "rcs", this);
		}

		void Process_solarPanel(SolarPanelFixer spf, EnvironmentAnalyzer env)
		{
			if (spf.part.editorStarted && spf.isInitialized && spf.isEnabled && spf.editorEnabled && spf.SolarPanel != null)
			{
				double editorOutput = 0.0;
				switch (Planner.Sunlight)
				{
					case Planner.SunlightState.SunlightNominal:
						// Apply panel-type peak exposure (CYLINDRICAL = 1/π, SPHERICAL = 0.25, FLAT = 1)
						editorOutput = spf.nominalRate * spf.SolarPanel.GetMaxCosineFactor() * (env.solar_flux / Sim.SolarFluxAtHome);
						if (editorOutput > 0.0) Resource("ElectricCharge").Produce(editorOutput, Local.Planner_source_solarpanel_nominal);
						break;
					case Planner.SunlightState.SunlightSimulated:
						// create a sun direction according to the shadows direction in the VAB / SPH
						Vector3d sunDir = EditorDriver.editorFacility == EditorFacility.VAB ? new Vector3d(1.0, 1.0, 0.0).normalized : new Vector3d(0.0, 1.0, -1.0).normalized;
						string occludingPart = null;
						double effiencyFactor = spf.SolarPanel.GetCosineFactor(sunDir, true) * spf.SolarPanel.GetOccludedFactor(sunDir, out occludingPart, true);
						double distanceFactor = env.solar_flux / Sim.SolarFluxAtHome;
						editorOutput = spf.nominalRate * effiencyFactor * distanceFactor;
						if (editorOutput > 0.0) Resource("ElectricCharge").Produce(editorOutput, Local.Planner_source_solarpanel_estimated);
						break;
				}
			}
		}

		Dictionary<string, SimulatedResource> resources = new Dictionary<string, SimulatedResource>();
		internal IEnumerable<SimulatedResource> Resources => resources.Values;
		List<SimulatedRecipe> recipes = new List<SimulatedRecipe>();
	}


} // KERBALISM
