using System;
using System.Collections.Generic;
using UnityEngine;


namespace KERBALISM
{

	public class StormData
	{
		private bool suspended;

		private bool HasExpired(double now) => storm_time + storm_duration <= now;

		/// <summary>Return the storm phase at the given UT without advancing the stored state.</summary>
		internal uint StateAt(double now)
		{
			if (HasExpired(now)) return 0;
			return storm_time <= now ? 2u : 1u;
		}

		// An irrelevant source can expire, but must never turn an inbound storm into a hit.
		internal void Suspend(double now)
		{
			if (storm_state == 0) return;
			if (HasExpired(now))
				Reset();
			else
				suspended = true;
		}

		// The first update after expiry may already be back in range.
		internal void Resume(double now)
		{
			if (!suspended) return;
			if (HasExpired(now))
				Reset();
			else
				suspended = false;
		}

		// A suspended storm may have arrived before the first environment query back in range.
		// Leave the stored transition for Update to process its notifications.
		internal uint EffectiveState => suspended ? StateAt(Planetarium.GetUniversalTime()) : storm_state;

		internal bool ExpiredWhileSuspended => suspended && HasExpired(Planetarium.GetUniversalTime());

		public void Reset()
		{
			EndStorm();
			msg_storm = 0;
		}

		/// <summary>Clear the storm but keep the previous state until Update checks for an end notification.</summary>
		internal void EndStorm()
		{
			suspended = false;
			storm_time = 0.0;
			storm_duration = 0.0;
			storm_state = 0;
			displayed_duration = 0;
			display_warning = true;
		}

		public StormData(ConfigNode node)
		{
			if (node == null)
			{
				storm_generation = 0.0;
				Reset();
				return;
			}

			storm_time = Lib.ConfigValue(node, "storm_time", 0.0);
			storm_duration = Lib.ConfigValue(node, "storm_duration", 0.0);
			storm_generation = Lib.ConfigValue(node, "storm_generation", 0.0);
			storm_state = Lib.ConfigValue(node, "storm_state", 0u);
			msg_storm = Lib.ConfigValue(node, "msg_storm", 0u);
			suspended = Lib.ConfigValue(node, "storm_suspended", false);
			displayed_duration = Lib.ConfigValue(node, "displayed_duration", storm_duration);
			display_warning = Lib.ConfigValue(node, "display_warning", true);
		}

		public void Save(ConfigNode node)
		{
			node.AddValue("storm_time", storm_time);
			node.AddValue("storm_duration", storm_duration);
			node.AddValue("storm_generation", storm_generation);
			node.AddValue("storm_state", storm_state);
			node.AddValue("msg_storm", msg_storm);
			if (suspended)
				node.AddValue("storm_suspended", true);
			node.AddValue("displayed_duration", displayed_duration);
			node.AddValue("display_warning", display_warning);
		}

		public double storm_time;        // time of next storm
		public double storm_duration;    // duration of current/next storm
		public double storm_generation;  // time of next storm generation roll
		public uint storm_state;         // 0: none, 1: inbound, 2: inprogress
		public uint msg_storm;           // message flag

		public double displayed_duration;
		public bool display_warning;

	}

} // KERBALISM
