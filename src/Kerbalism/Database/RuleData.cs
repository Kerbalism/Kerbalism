using System;
using System.Collections.Generic;
using UnityEngine;


namespace KERBALISM
{


	public class RuleData
	{
		public RuleData()
		{
			problem = 0.0;
			message = 0;
			time_since = 0.0;
			lifetime = false;
		}

		public RuleData(ConfigNode node)
		{
			problem = Lib.ConfigValue(node, "problem", 0.0);
			message = Lib.ConfigValue(node, "message", 0u);
			time_since = Lib.ConfigValue(node, "time_since", 0.0);
			lifetime = Lib.ConfigValue(node, "lifetime", false);
		}

		public void Save(ConfigNode node)
		{
			node.AddValue("problem", problem);
			node.AddValue("message", message);
			node.AddValue("time_since", time_since);
			node.AddValue("lifetime", lifetime);
		}

		/// <summary>
		/// Reset process value, except lifetime values
		/// </summary>
		public void Reset()
		{
			message = 0;
			time_since = 0;
			if (!lifetime) problem = 0.0;
			RuleRate = double.NaN;
			cureRate = 0.0;
		}

		public double problem;      // accumulator for the rule
		public uint message;        // used to avoid sending messages multiple times
		public double time_since;   // time since last execution, if interval > 0
		public bool lifetime;       // is this a life time value or not
		internal double RuleRate = double.NaN;
		private double cureRate, stepSeconds;
		internal double ChangePerSecond => double.IsNaN(RuleRate) && cureRate > 0.0 ? -cureRate : RuleRate - cureRate;

		internal void BeginStep(double elapsed)
		{
			stepSeconds = elapsed;
			cureRate = 0.0;
		}

		internal void ApplyCure(double amount)
		{
			double previous = problem;
			problem = Math.Max(0.0, problem - amount);
			if (stepSeconds > 0.0) cureRate += (previous - problem) / stepSeconds;
		}

		// None of the fields below are persisted.
		// Cached Rule.BaseVariance() result. NaN means "not computed yet".
		public double variance_base = double.NaN;
		// The 2 fields below are kerbal stats the variance was derived from
		public float variance_courage;
		public float variance_stupidity;
	}


} // KERBALISM

