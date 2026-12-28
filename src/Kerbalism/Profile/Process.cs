using System;
using System.Collections.Generic;


namespace KERBALISM
{


	public sealed class Process
	{
		private static readonly CrewSpecs engineer_cs = new CrewSpecs("Engineer@0");

		// One recipe can run in several passes as other recipes release inputs or storage.
		// Observe actual execution without estimating it from the vessel-wide resource delta.
		internal sealed class Telemetry
		{
			internal int LimitPercent = 100;
			internal double NominalFactor = double.NaN;
			internal double ExecutedFactor;
			internal readonly Action<double> OnExecuted;
			private double requestedFactor;

			internal Telemetry() { OnExecuted = fraction => ExecutedFactor += requestedFactor * fraction; }

			internal double BeginStep(double nominal)
			{
				NominalFactor = nominal;
				ExecutedFactor = 0;
				requestedFactor = nominal * (LimitPercent / 100.0);
				return requestedFactor;
			}
		}

		public Process(ConfigNode node)
		{
			name = Lib.ConfigValue(node, "name", string.Empty);
			title = Lib.ConfigValue(node, "title", name);
			broker = ResourceBroker.GetOrCreate(name, ResourceBroker.BrokerCategory.Converter, title);
			modifiers = Lib.Tokenize(Lib.ConfigValue(node, "modifier", string.Empty), ',');
			isAtmoLeaks = Lib.ConfigValue(node, "isAtmoLeaks", name == "atmo leaks");
			specialist_bonus = Lib.ConfigValue(node, "specialist_bonus", false);

			// check that name is specified
			if (name.Length == 0) throw new Exception("skipping unnamed process");

			// fix for https://github.com/JadeOfMaar/RationalResources/issues/25
			bool skip_resources_validity_check = Lib.ConfigValue(node, "skip_resources_validity_check", false);

			inputs = new Dictionary<string, double>();
			foreach (string input in node.GetValues("input"))
			{
				// get parameters
				List<string> tok = Lib.Tokenize(input, '@');
				if (tok.Count != 2) throw new Exception("malformed input on process " + name);
				string input_res = tok[0];
				double input_rate = Lib.Parse.ToDouble(tok[1]);

				// check that resource is specified
				if (input_res.Length == 0)
					throw new Exception("skipping resource-less process " + name);

				// check that resource exist
				if (skip_resources_validity_check || Lib.GetDefinition(input_res) == null)
					throw new Exception("resource " + input_res + " doesn't exist for process " + name);

				// record input
				inputs[input_res] = input_rate;
			}

			outputs = new Dictionary<string, double>();
			foreach (string output in node.GetValues("output"))
			{
				// get parameters
				List<string> tok = Lib.Tokenize(output, '@');
				if (tok.Count != 2) throw new Exception("malformed output on process " + name);
				string output_res = tok[0];
				double output_rate = Lib.Parse.ToDouble(tok[1]);

				// check that resource is specified
				if (output_res.Length == 0)
					throw new Exception("skipping resource-less process " + name);

				// check that resource exist
				if (skip_resources_validity_check || Lib.GetDefinition(output_res) == null)
					throw new Exception("resource " + output_res + " doesn't exist for process " + name);

				// record output
				outputs[output_res] = output_rate;
			}

			cures = new Dictionary<string, double>();
			foreach (string output in node.GetValues("cures"))
			{
				// get parameters
				List<string> tok = Lib.Tokenize(output, '@');
				if (tok.Count != 2) throw new Exception("malformed cure on process " + name);
				string cure = tok[0];
				double cure_rate = Lib.Parse.ToDouble(tok[1]);

				// check that resource is specified
				if (cure.Length == 0) throw new Exception("skipping resource-less process " + name);

				// record cure
				cures[cure] = cure_rate;
			}

			// parse dump specs
			dump = new DumpSpecs(Lib.ConfigValue(node, "dump", "false"), Lib.ConfigValue(node, "dump_valve", "false"));
			defaultDumpValve = new DumpSpecs.ActiveValve(dump);
		}

		/// <summary>
		/// Engineer efficiency multiplier matching Harvester.AdjustedRate:
		/// any engineer gives a base bump; higher levels scale further, clamped by settings.
		/// </summary>
		public static double SpecialistEfficiencyBonus(List<ProtoCrewMember> crew)
		{
			int bonus = engineer_cs.Bonus(crew, -2);
			double crew_gain = 1.0 + bonus * Settings.ProcessCrewLevelBonus;
			return Lib.Clamp(crew_gain, 1.0, Settings.MaxProcessBonus);
		}

		private void ExecuteRecipe(double k, VesselData vd, VesselResources resources, double elapsed_s)
		{
			if (vd.ProcessStates.TryGetValue(this, out Telemetry state))
				k = state.BeginStep(k);
			// only execute processes if necessary
			if (Math.Abs(k) < double.Epsilon) return;

			ResourceRecipe recipe = resources.AddRecipe(broker);
			if (state != null) recipe.AddExecutionCallback(state.OnExecuted);

			if (!vd.dumpValves.TryGetValue(this, out DumpSpecs.ActiveValve dumpValve))
			{
				dumpValve = defaultDumpValve;
				defaultDumpValve.ValveIndex = defaultDumpValveIndex;
			}

			foreach (var p in inputs)
			{
				recipe.AddInput(p.Key, p.Value * k * elapsed_s);
			}
			foreach (var p in outputs)
			{
				recipe.AddOutput(p.Key, p.Value * k * elapsed_s, dumpValve.Check(p.Key));
			}
			foreach (var p in cures)
			{
				// TODO this assumes that the cure modifies always put the resource first
				// works: modifier = _SickbayRDU,zerog works
				// fails: modifier = zerog,_SickbayRDU
				recipe.AddCure(p.Key, p.Value * k * elapsed_s, modifiers[0]);
			}
		}

		public void Execute(Vessel v, VesselData vd, VesselResources resources, double elapsed_s)
		{
			// evaluate modifiers
			// if a given PartModule has a larger than 1 capacity for a process, then the multiplication happens here
			// remember that when a process is enabled the units of process are stored in the PartModule as a pseudo-resource
			double k = Modifiers.Evaluate(v, vd, resources, modifiers);
			if (specialist_bonus)
				k *= SpecialistEfficiencyBonus(Lib.CrewList(v));

			ExecuteRecipe(k, vd, resources, elapsed_s);
		}

		public string name;                           // unique name for the process
		public string title;                          // UI title
		public List<string> modifiers;                // if specified, rates are influenced by the product of all environment modifiers
		public Dictionary<string, double> inputs;     // input resources and rates
		public Dictionary<string, double> outputs;    // output resources and rates
		public Dictionary<string, double> cures;      // cures and rates
		public DumpSpecs dump;                        // set of output resources that should dump overboard
		public DumpSpecs.ActiveValve defaultDumpValve;
		public int defaultDumpValveIndex;
		public ResourceBroker broker;
		public bool isAtmoLeaks;
		public bool specialist_bonus;                 // if true, engineers on the vessel improve process rate (ISRU-style)
	}



} // KERBALISM
