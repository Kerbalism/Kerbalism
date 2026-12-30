using KSP.Localization;
using System;
using System.Collections.Generic;

namespace KERBALISM
{
	public class ResourceBroker
	{
		public enum BrokerCategory
		{
			Unknown,
			Generator,
			Converter,
			SolarPanel,
			Harvester,
			RTG,
			FuelCell,
			ECLSS,
			VesselSystem,
			Kerbal,
			Comms,
			Science
		}

		private static Dictionary<string, ResourceBroker> brokersDict = new Dictionary<string, ResourceBroker>();
		private static List<ResourceBroker> brokersList = new List<ResourceBroker>();

		public static ResourceBroker Generic = GetOrCreate("Others", BrokerCategory.Unknown, Local.Brokers_Others);
		public static ResourceBroker SolarPanel = GetOrCreate("SolarPanel", BrokerCategory.SolarPanel, Local.Brokers_SolarPanel);
		public static ResourceBroker WindTurbine = GetOrCreate("WindTurbine", BrokerCategory.Generator, Local.Brokers_WindTurbine);
		public static ResourceBroker KSPIEGenerator = GetOrCreate("KSPIEGenerator", BrokerCategory.Generator, Local.Brokers_KSPIEGenerator);
		public static ResourceBroker FissionReactor = GetOrCreate("FissionReactor", BrokerCategory.Converter, Local.Brokers_FissionReactor);
		public static ResourceBroker RTG = GetOrCreate("RTG", BrokerCategory.RTG, Local.Brokers_RTG);
		public static ResourceBroker ScienceLab = GetOrCreate("ScienceLab", BrokerCategory.Science, Local.Brokers_ScienceLab);
		public static ResourceBroker Light = GetOrCreate("Light", BrokerCategory.VesselSystem, Local.Brokers_Light);
		public static ResourceBroker Boiloff = GetOrCreate("Boiloff", BrokerCategory.VesselSystem, Local.Brokers_Boiloff);
		public static ResourceBroker Cryotank = GetOrCreate("Cryotank", BrokerCategory.VesselSystem, Local.Brokers_Cryotank);
		public static ResourceBroker Greenhouse = GetOrCreate("Greenhouse", BrokerCategory.VesselSystem, Local.Brokers_Greenhouse);
		public static ResourceBroker Deploy = GetOrCreate("Deploy", BrokerCategory.VesselSystem, Local.Brokers_Deploy);
		public static ResourceBroker Experiment = GetOrCreate("Experiment", BrokerCategory.Science, Local.Brokers_Experiment);
		public static ResourceBroker Command = GetOrCreate("Command", BrokerCategory.VesselSystem, Local.Brokers_Command);
		public static ResourceBroker GravityRing = GetOrCreate("GravityRing", BrokerCategory.RTG, Local.Brokers_GravityRing);
		public static ResourceBroker Scanner = GetOrCreate("Scanner", BrokerCategory.VesselSystem, Local.Brokers_Scanner);
		public static ResourceBroker Laboratory = GetOrCreate("Laboratory", BrokerCategory.Science, Local.Brokers_Laboratory);
		public static ResourceBroker CommsIdle = GetOrCreate("CommsIdle", BrokerCategory.Comms, Local.Brokers_CommsIdle);
		public static ResourceBroker CommsXmit = GetOrCreate("CommsXmit", BrokerCategory.Comms, Local.Brokers_CommsXmit);
		public static ResourceBroker StockConverter = GetOrCreate("StockConverter", BrokerCategory.Converter, Local.Brokers_StockConverter);
		public static ResourceBroker StockDrill = GetOrCreate("Converter", BrokerCategory.Harvester, Local.Brokers_StockDrill);
		public static ResourceBroker Harvester = GetOrCreate("Harvester", BrokerCategory.Harvester, Local.Brokers_Harvester);

		public string Id { get; private set; }
		public BrokerCategory Category { get; private set; }
		public string Title { get; private set; }
		public string[] BrokerInfo { get; private set; }

		public override int GetHashCode() => hashcode;
		private int hashcode;

		private ResourceBroker(string id, BrokerCategory category = BrokerCategory.Unknown, string title = null)
		{
			Id = id;
			Category = category;

			if (string.IsNullOrEmpty(title))
				Title = id;
			else
				Title = title;

			BrokerInfo = new string[] { Category.ToString(), Id, Title};

			hashcode = id.GetHashCode();

			brokersDict.Add(id, this);
			brokersList.Add(this);
		}

		public static IEnumerator<ResourceBroker> List()
		{
			return brokersList.GetEnumerator();
		}

		public static ResourceBroker GetOrCreate(string id)
		{
			ResourceBroker rb;
			if (brokersDict.TryGetValue(id, out rb))
				return rb;

			return new ResourceBroker(id, BrokerCategory.Unknown, id);
		}

		public static ResourceBroker GetOrCreate(string id, BrokerCategory type, string title)
		{
			ResourceBroker rb;
			if (brokersDict.TryGetValue(id, out rb))
				return rb;

			return new ResourceBroker(id, type, title);
		}

		public static string GetTitle(string id)
		{
			ResourceBroker rb;
			if (brokersDict.TryGetValue(id, out rb))
				return rb.Title;
			return null;
		}
	}

	/// <summary>Global cache for storing and accessing VesselResources (and ResourceInfo) handlers in all vessels, with shortcut for common methods</summary>
	public static class ResourceCache
	{
		// resource cache
		static Dictionary<Guid, VesselResources> entries;

		/// <summary> pseudo-ctor </summary>
		public static void Init()
		{
			entries = new Dictionary<Guid, VesselResources>();
		}

		/// <summary> clear all resource information for all vessels </summary>
		public static void Clear()
		{
			entries.Clear();
		}

		/// <summary> Reset the whole resource simulation for the vessel </summary>
		public static void Purge(Vessel v)
		{
			entries.Remove(v.id);
		}

		/// <summary> Reset the whole resource simulation for the vessel </summary>
		public static void Purge(ProtoVessel pv)
		{
			entries.Remove(pv.vesselID);
		}

		/// <summary> Return the VesselResources handler for this vessel </summary>
		public static VesselResources Get(Vessel v)
		{
			// try to get existing entry if any
			VesselResources entry;
			if (entries.TryGetValue(v.id, out entry)) return entry;

			// create new entry
			entry = new VesselResources();

			// remember new entry
			entries.Add(v.id, entry);

			// return new entry
			return entry;
		}

		/// <summary> return a resource handler (shortcut) </summary>
		public static ResourceInfo GetResource(Vessel v, string resource_name)
		{
			return Get(v).GetResource(v, resource_name);
		}

		/// <summary> record deferred production of a resource (shortcut) </summary>
		/// <param name="brokerName">short ui-friendly name for the producer</param>
		public static void Produce(Vessel v, string resource_name, double quantity, ResourceBroker broker)
		{
			GetResource(v, resource_name).Produce(quantity, broker);
		}

		/// <summary> record deferred consumption of a resource (shortcut) </summary>
		/// <param name="brokerName">short ui-friendly name for the consumer</param>
		public static void Consume(Vessel v, string resource_name, double quantity, ResourceBroker broker)
		{
			GetResource(v, resource_name).Consume(quantity, broker);
		}

		/// <summary> register a recipe for deferred execution, to be filled by the caller (shortcut) </summary>
		public static ResourceRecipe AddRecipe(Vessel v, ResourceBroker broker)
		{
			return Get(v).AddRecipe(broker);
		}
	}

	/// <summary>
	/// Handler for the vessel resources simulator.
	/// Allow access to the resource handler (ResourceInfo) for all resources on the vessel
	/// and also stores of all recorded recipes (ResourceRecipe)
	/// </summary>
	public sealed class VesselResources
	{
		private Dictionary<int, ResourceInfo> resources = new Dictionary<int, ResourceInfo>(32);
		private ResourceInfo GetResInfo(string resName) { resources.TryGetValue(resName.GetHashCode(), out var ri); return ri; }
		private readonly List<ResourceRecipe> recipes = new List<ResourceRecipe>(4);
		/// <summary> how many entries of <see cref="recipes"/> are in use for the current step.
		/// The ones past it are spent recipes, kept around for reuse. </summary>
		private int activeRecipes;
		private readonly List<string> _allResourceNames = new List<string>();
		private readonly List<ResourceInfo> _allResources = new List<ResourceInfo>();

		/// <summary> return a VesselResources handler </summary>
		public ResourceInfo GetResource(Vessel v, string resource_name)
		{
			// try to get existing entry if any
			ResourceInfo res = GetResInfo(resource_name);
			if (res != null) return res;

			// create new entry
			res = new ResourceInfo(v, resource_name);

			// remember new entry
			resources.Add(resource_name.GetHashCode(), res);

			// return new entry
			return res;
		}

		
		/// <summary>
		/// Main vessel resource simulation update method.
		/// Execute all recipes to get final deferred amounts, then for each resource apply deferred requests, 
		/// synchronize the new amount in all parts and update ResourceInfo information properties (rates, brokers...)
		/// </summary>
		public void Sync(Vessel v, VesselData vd, double elapsed_s)
		{
			// execute all recorded recipes
			Profiler.BeginSample("ExecuteRecipes");
			ResourceRecipe.ExecuteRecipes(v, this, recipes, activeRecipes);
			Profiler.EndSample();

			// release the recipes back to the pool
			activeRecipes = 0;

			// apply all deferred requests and synchronize to vessel
			// PartResourceList is slow and VERY garbagey to iterate over (because it's a dictionary disguised as a list),
			// so acquiring a full list of all resources in a single loop is faster and less ram consuming than a
			// "n ResourceInfo" * "n parts" * "n PartResource" loop (can easily result in 1000+ calls to p.Resources.dict.Values)
			// It's also faster for unloaded vessels in the case of the ProtoPartResourceSnapshot lists
			// Note: there is a static setup cost since the PR and PPRS wrappers (and the tanksets) have to be instantiated
			// the first time they're used, but all created objects are stored and reused each execution
			// so there shouldn't be much garbage creation at all (indeed there will only be new garbage when the cache
			// is insufficient).
			Profiler.BeginSample("SyncAll");

			// Create sync sets for each resource, based on whether the vessel is loaded (wrappers for PartResource)
			// or unloaded (wrappers for ProtoPartResourceSnapshot). Store priority as well for resources that use a
			// priority-aware flow mode (and when the setting is enabled).
			if (v.loaded)
			{
				foreach (Part p in v.Parts)
				{
					int partPri = Settings.UseResourcePriority ? p.GetResourcePriority() : 1;
					foreach (PartResource r in p.Resources.dict.Values)
					{
						if (r.flowState && resources.TryGetValue(r.info.id, out var resInfo))
						{
							int pri = r.info.resourceFlowMode == ResourceFlowMode.ALL_VESSEL_BALANCE || r.info.resourceFlowMode == ResourceFlowMode.ALL_VESSEL ? 1 : partPri;
							resInfo.AddToSyncSet(r, pri);
						}
					}
				}
			}
			else
			{
				foreach (ProtoPartSnapshot p in v.protoVessel.protoPartSnapshots)
				{
					int partPri = Settings.UseResourcePriority
						? ((p.partInfo.partPrefab.resourcePriorityUseParentInverseStage ? p.parent.inverseStageIndex : p.inverseStageIndex) * 10 + p.resourcePriorityOffset)
						: 1;
					foreach (ProtoPartResourceSnapshot r in p.resources)
					{
						if (r.flowState && resources.TryGetValue(r.definition.id, out var resInfo))
						{
							int pri = r.definition.resourceFlowMode == ResourceFlowMode.ALL_VESSEL_BALANCE || r.definition.resourceFlowMode == ResourceFlowMode.ALL_VESSEL ? 1 : partPri;
							resInfo.AddToSyncSet(r, pri);
						}
					}
				}
			}

			// Now sync each resource
			foreach (ResourceInfo resInfo in resources.Values)
			{
				resInfo.Sync(v, vd, elapsed_s);
				resInfo.ClearSyncSet();
			}

			ResourceInfo.ResetSyncCaches();

			Profiler.EndSample();
		}

		internal List<ResourceInfo> GetAllResources(Vessel v)
		{
			_allResourceNames.Clear();
			_allResources.Clear();

			if (v.loaded)
			{
				foreach (Part p in v.Parts)
				{
					for (int i = 0; i < p.Resources.Count; i++)
					{
						PartResource r = p.Resources[i];
						if (_allResourceNames.Contains(r.resourceName)) continue;
						_allResourceNames.Add(r.resourceName);
						_allResources.Add(GetResource(v, r.resourceName));
					}
				}
			}
			else
			{
				foreach (ProtoPartSnapshot p in v.protoVessel.protoPartSnapshots)
				{
					foreach (ProtoPartResourceSnapshot r in p.resources)
					{
						if (_allResourceNames.Contains(r.resourceName)) continue;
						_allResourceNames.Add(r.resourceName);
						_allResources.Add(GetResource(v, r.resourceName));
					}
				}
			}

			return _allResources;
		}

		/// <summary> record deferred production of a resource (shortcut) </summary>
		/// <param name="brokerName">short ui-friendly name for the producer</param>
		public void Produce(Vessel v, string resource_name, double quantity, ResourceBroker broker)
		{
			GetResource(v, resource_name).Produce(quantity, broker);
		}

		/// <summary> record deferred consumption of a resource (shortcut) </summary>
		/// <param name="tag">short ui-friendly name for the consumer</param>
		public void Consume(Vessel v, string resource_name, double quantity, ResourceBroker broker)
		{
			GetResource(v, resource_name).Consume(quantity, broker);
		}

		/// <summary>
		/// Register a recipe for deferred execution and return it, cleared, for the caller to fill.
		/// </summary>
		/// <remarks>
		/// Recipes are pooled: the ones registered in the previous step are kept and handed out
		/// again instead of being allocated anew.
		/// Only valid until the next Sync(). Don't hold on to the returned instance.
		/// </remarks>
		public ResourceRecipe AddRecipe(ResourceBroker broker)
		{
			ResourceRecipe recipe;
			if (activeRecipes < recipes.Count)
			{
				recipe = recipes[activeRecipes];
			}
			else
			{
				recipe = new ResourceRecipe();
				recipes.Add(recipe);
			}

			++activeRecipes;
			recipe.Reset(broker);
			return recipe;
		}
	}

	/// <summary>
	/// Handler for a single resource on a vessel. Expose vessel-wide information about amounts, rates and brokers (consumers/producers).
	/// Responsible for synchronization between the resource simulator and the actual resources present on each part. 
	/// </summary>
	public sealed class ResourceInfo
	{
		#region Sync Set classes etc

		/// <summary>
		/// This lets us use CachedObject<T> to
		/// avoid retyping the caching code
		/// </summary>
		public interface IResettable
		{
			void Reset();
		}


		/// <summary>
		/// A simple object cache, will support any class
		/// with a parameterless constructor that implements IResettable
		/// </summary>
		/// <typeparam name="T"></typeparam>
		public class CachedObject<T> where T : class, IResettable, new()
		{
			private List<T> objects = new List<T>();
			private int active = 0;

			/// <summary>
			/// Returns a new T from the cache or, if there aren't
			/// any free, creates a new one and adds it to the cache
			/// </summary>
			/// <returns></returns>
			public T Next()
			{
				if (active < objects.Count)
					return objects[active++];

				var next = new T();
				++active;
				objects.Add(next);
				return next;
			}

			/// <summary>
			/// Frees an object, resetting it and returning
			/// it to the cache, compacting the active set
			/// </summary>
			/// <param name="obj"></param>
			public void Free(T obj)
			{
				for (int i = active; i-- > 0;)
				{
					var o = objects[i];
					if (o == obj)
					{
						--active;
						objects[i] = objects[active];
						objects[active] = obj;
						obj.Reset();
						break;
					}
				}
			}

			/// <summary>
			/// Resets all objects in the cache and
			/// makes them all available
			/// </summary>
			public void Reset()
			{
				for (int i = active; i-- > 0;)
					objects[i].Reset();

				active = 0;
			}

			/// <summary>
			/// Fully clears the cache. This will expose the objects to GC!
			/// </summary>
			public void Clear()
			{
				objects.Clear();
				active = 0;
			}
		}

		/// <summary>
		/// Since stock has two separate resource classes (PartResource
		/// and ProtoPartResourceSnapshot), but they share the same attributes,
		/// we create a baseclass wrapper for them
		/// </summary>
		public abstract class Wrap : IResettable
		{
			public abstract double amount { get; set; }
			public abstract double maxAmount { get; set; }

			public abstract void Reset();
		}

		public class WrapPR : Wrap
		{
			private PartResource res;

			public override double amount { get => res.amount; set => res.amount = value; }
			public override double maxAmount { get => res.maxAmount; set => res.maxAmount = value; }

			public void Link(PartResource r) { res = r; }

			public override void Reset() { res = null; }
		}

		public class WrapPPRS : Wrap
		{
			private ProtoPartResourceSnapshot res;

			public override double amount { get => res.amount; set => res.amount = value; }
			public override double maxAmount { get => res.maxAmount; set => res.maxAmount = value; }

			public void Link(ProtoPartResourceSnapshot r) { res = r; }

			public override void Reset() { res = null; }
		}

		/// <summary>
		/// A holder for a series of tanksets, stored in priority order.
		/// The tanksets contain resource wrappers rather than resources directly.
		/// The total amount and maxAmount for all tanks is stored.
		/// </summary>
		public class PriorityTankSets : IResettable
		{
			private List<TankSet> sets = new List<TankSet>(5);
			public double amount;
			public double maxAmount;

			public void Add(Wrap rw, int pri)
			{
				amount += rw.amount;
				maxAmount += rw.maxAmount;

				int low = 0;
				int high = sets.Count - 1;
				TankSet ts;
				while (low <= high)
				{
					int mid = low + (high - low) / 2;
					ts = sets[mid];
					if (ts.priority == pri)
					{
						ts.Add(rw);
						return;
					}

					if (ts.priority < pri)
						low = mid + 1;
					else
						high = mid - 1;
				}
				ts = cachedTS.Next();
				ts.priority = pri;
				ts.Add(rw);
				sets.Insert(low, ts);
			}

			/// <summary>
			/// Applies a resource delta, in priority order.
			/// Note we pull from highest-priority tanks first,
			/// and push to lowest-priority tanks first.
			/// NOTE: This delta will already have been clamped to
			/// [-amount, maxAmount]
			/// </summary>
			/// <param name="delta"></param>
			public void ApplyDelta(double delta)
			{
				// pulling
				if (delta < 0)
				{
					// remaining delta is made positive for easy
					// comparison
					double remD = -delta;
					// start at the back (highest priority first)
					for (int i = sets.Count; i-- > 0;)
					{
						var ts = sets[i];

						// If the set has nothing for us, skip
						if (ts.amount == 0)
							continue;

						// If the set has less resource than we want,
						// empty it and continue
						if (ts.amount < remD)
						{
							remD -= ts.amount;
							ts.Empty();
							continue;
						}

						// If we get here, we know we have
						// enough resource to cover the delta.
						// No need to update remD.
						ts.ApplyDelta(-remD);
						break;
					}
				}
				else
				{
					double remD = delta;
					// start at the front (lowest priority first)
					for (int i = 0, iC = sets.Count; i < iC; ++i)
					{
						var ts = sets[i];
						double free = ts.maxAmount - ts.amount;

						// if the set has no free space, skip
						if (free == 0)
							continue;

						// if the set has less headroom than we need,
						// fill it completely and continue
						if (free < remD)
						{
							remD -= free;
							ts.Fill();
							continue;
						}

						// if we get here, we know we have the headroom
						// to cover the delta
						ts.ApplyDelta(remD);
						break;
					}
				}

				amount += delta;
			}

			public void Reset()
			{
				amount = 0;
				maxAmount = 0;
				sets.Clear();
			}
		}

		public class TankSet : IResettable
		{
			public int priority;
			private List<Wrap> tanks = new List<Wrap>(20);
			public double amount = 0;
			public double maxAmount = 0;

			public void Reset()
			{
				amount = 0;
				maxAmount = 0;
				tanks.Clear();
			}

			public void Add(Wrap r)
			{
				amount += r.amount;
				maxAmount += r.maxAmount;
				tanks.Add(r);
			}

			public void Fill()
			{
				amount = maxAmount;
				for (int i = tanks.Count; i-- > 0;)
				{
					var t = tanks[i];
					t.amount = t.maxAmount;
				}
			}

			public void Empty()
			{
				amount = 0;
				for (int i = tanks.Count; i-- > 0;)
					tanks[i].amount = 0;
			}

			public void ApplyDelta(double delta)
			{
				// If we're pulling, then the ratio per tank is
				// its amount / [total amount of all tanks].
				// If we're pushing, then the ratio is
				// [maxAmount - amount] / [total maxAmount - total amount of all tanks]
				// Also, because the tank wrappers have properties, cache the values.
				if (delta > 0)
				{
					double recip = maxAmount - amount;
					if (recip > 0)
						recip = 1d / recip;

					for (int i = tanks.Count; i-- > 0;)
					{
						var t = tanks[i];
						double a = t.amount;
						double m = t.maxAmount;
						t.amount = a + delta * (m - a) * recip;
					}
				}
				else
				{
					double recip = amount > 0 ? 1d / amount : 0;

					for (int i = tanks.Count; i-- > 0;)
					{
						var t = tanks[i];
						double a = t.amount;
						t.amount = a + delta * a * recip;
					}
				}
				amount += delta;
			}
		}

		private PriorityTankSets pts = new PriorityTankSets();
		private static CachedObject<TankSet> cachedTS = new CachedObject<TankSet>();
		private static CachedObject<WrapPR> cachedPR = new CachedObject<WrapPR>();
		private static CachedObject<WrapPPRS> cachedPPRS = new CachedObject<WrapPPRS>();

		public void AddToSyncSet(PartResource r, int pri)
		{
			var wrap = cachedPR.Next();
			wrap.Link(r);
			pts.Add(wrap, pri);
		}

		public void AddToSyncSet(ProtoPartResourceSnapshot r, int pri)
		{
			var wrap = cachedPPRS.Next();
			wrap.Link(r);
			pts.Add(wrap, pri);
		}

		public void ClearSyncSet()
		{
			pts.Reset();
		}

		public static void ResetSyncCaches()
		{
			cachedTS.Reset();
			cachedPR.Reset();
			cachedPPRS.Reset();
		}

		#endregion

		private string resourceName;
		/// <summary> Associated resource name</summary>
		public string ResourceName
		{
			get { return resourceName; }
			set
			{
				resourceName = value;
				resourceID = value.GetHashCode();
			}
		}

		private int resourceID;
		public int ResourceID => resourceID;

		/// <summary> Rate of change in amount per-second, this is purely for visualization</summary>
		public double Rate { get; private set; }

		/// <summary> Rate of change in amount per-second, including average rate for interval-based rules</summary>
		public double AverageRate { get; private set; }

		/// <summary> Amount vs capacity, or 0 if there is no capacity</summary>
		public double Level { get; private set; }

		/// <summary> True if an interval-based rule consumption/production was processed in the last simulation step</summary>
		public bool IntervalRuleHappened { get; private set; }

		/// <summary>Net change reserved for this step, including consumption already applied to specific parts.</summary>
		public double Deferred { get; private set; }

		// Amount already removed from flow-enabled tanks during this step.
		private double consumedFromParts;

		/// <summary> Amount of resource</summary>
		public double Amount { get; private set; }

		/// <summary> Storage capacity of resource</summary>
		public double Capacity { get; private set; }

		/// <summary> Simulated average rate of interval-based rules in amount per-second. This is for information only, the resource is not consumed</summary>
		private double intervalRulesRate;

		/// <summary> Amount consumed/produced by interval-based rules in this simulation step</summary>
		private double intervalRuleAmount;

		/// <summary>Dictionary of all consumers and producers (key) and how much amount they did add/remove (value).</summary>
		private Dictionary<ResourceBroker, double> brokersResourceAmounts;

		/// <summary>Dictionary of all interval-based rules (key) and their simulated average rate (value). This is for information only, the resource is not consumed</summary>
		private Dictionary<ResourceBroker, double> intervalRuleBrokersRates;

		/// <summary>Ctor</summary>
		public ResourceInfo(Vessel v, string res_name)
		{
			// remember resource name
			ResourceName = res_name;

			Deferred = 0;
			Amount = 0;
			Capacity = 0;

			brokersResourceAmounts = new Dictionary<ResourceBroker, double>();
			intervalRuleBrokersRates = new Dictionary<ResourceBroker, double>();

			// get amount & capacity
			if (v.loaded)
			{
				foreach (Part p in v.Parts)
				{
					foreach (PartResource r in p.Resources.dict.Values)
					{
						if (r.info.id == resourceID)
						{
							if (r.flowState) // has the user chosen to make a flowable resource flow
							{
								Amount += r.amount;
								Capacity += r.maxAmount;
							}
						}
#if DEBUG_RESOURCES
						// Force view all resource in Debug Mode
						r.isVisible = true;
#endif
					}
				}
			}
			else
			{
				foreach (ProtoPartSnapshot p in v.protoVessel.protoPartSnapshots)
				{
					foreach (ProtoPartResourceSnapshot r in p.resources)
					{
						if (r.flowState && r.definition.id == resourceID)
						{
							if (r.flowState) // has the user chosen to make a flowable resource flow
							{
								Amount += r.amount;
								Capacity += r.maxAmount;
							}
						}
					}
				}
			}

			// calculate level
			Level = Capacity > double.Epsilon ? Amount / Capacity : 0.0;
		}

		/// <summary>Record a production, it will be stored in "Deferred" and later synchronized to the vessel in Sync()</summary>
		/// <param name="brokerName">origin of the production, will be available in the UI</param>
		public void Produce(double quantity, ResourceBroker broker)
		{
			Deferred += quantity;

			// keep track of every producer contribution for UI/debug purposes
			if (Math.Abs(quantity) < 1e-10) return;

			if (brokersResourceAmounts.ContainsKey(broker))
				brokersResourceAmounts[broker] += quantity;
			else
				brokersResourceAmounts.Add(broker, quantity);
		}

		/// <summary>Record a consumption, it will be stored in "Deferred" and later synchronized to the vessel in Sync()</summary>
		/// <param name="brokerName">origin of the consumption, will be available in the UI</param>
		public void Consume(double quantity, ResourceBroker broker)
		{
			Deferred -= quantity;

			// keep track of every consumer contribution for UI/debug purposes
			if (Math.Abs(quantity) < 1e-10) return;

			if (brokersResourceAmounts.ContainsKey(broker))
				brokersResourceAmounts[broker] -= quantity;
			else
				brokersResourceAmounts.Add(broker, -quantity);
		}

		internal void ConsumeFromPart(PartResource tank, double quantity, ResourceBroker broker)
			=> ConsumeFromPart(ref tank.amount, tank.flowState, quantity, broker);

		internal void ConsumeFromPart(ProtoPartResourceSnapshot tank, double quantity, ResourceBroker broker)
			=> ConsumeFromPart(ref tank.amount, tank.flowState, quantity, broker);

		/// <summary>Withdraw from the specified tank. Only flow-enabled tanks contribute to the vessel supply.</summary>
		private void ConsumeFromPart(ref double amount, bool flowState, double quantity, ResourceBroker broker)
		{
			double consumed = Math.Min(amount, quantity);
			if (!(consumed > 0.0)) return;

			amount -= consumed;
			if (!flowState) return;

			// Recipes read Amount + Deferred before Sync reads the updated tank.
			Consume(consumed, broker);
			consumedFromParts += consumed;
		}

		/// <summary>synchronize resources from cache to vessel</summary>
		/// <remarks>
		/// this function will also sync from vessel to cache so you can always use the
		/// ResourceInfo interface to get information about resources
		/// </remarks>
		public void Sync(Vessel v, VesselData vd, double elapsed_s)
		{
			Profiler.BeginSample("Sync");
			// # OVERVIEW
			// - consumption/production is accumulated in "Deferred", then this function called
			// - VesselResources.Sync will fill our sync set (and collect current amount/capacity) prior to call
			// - on call, save previous step amount/capacity
			// - if amount has changed, this mean there is non-Kerbalism producers/consumers on the vessel
			// - if non-Kerbalism producers are detected on a loaded vessel, prevent high timewarp rates
			// - clamp "Deferred" to amount/capacity
			// - apply "Deferred" to all parts
			// - apply "Deferred" to amount
			// - calculate change rate per-second
			// - calculate resource level
			// - reset deferred

			// # NOTE
			// It is impossible to guarantee coherency in resource simulation of loaded vessels,
			// if consumers/producers external to the resource cache exist in the vessel (#96).
			// Such is the case for example on loaded vessels with stock solar panels.
			// The effect is that the whole resource simulation become dependent on timestep again.
			// From the user point-of-view, there are two cases:
			// - (A) the timestep-dependent error is smaller than capacity
			// - (B) the timestep-dependent error is bigger than capacity
			// In case [A], there are no consequences except a slightly wrong computed level and rate.
			// In case [B], the simulation became incoherent and from that point anything can happen,
			// like for example insta-death by co2 poisoning or climatization.
			// To avoid the consequences of [B]:
			// - we hacked the solar panels to use the resource cache (SolarPanelFixer)
			// - we detect incoherency on loaded vessels, and forbid the two highest warp speeds

			// remember vessel-wide amount currently known, to calculate rate and detect non-Kerbalism brokers
			double oldAmount = Amount;

			// remember vessel-wide capacity currently known, to detect flow state changes
			double oldCapacity = Capacity;

			// Use detected amount/capacity
			// - this detect production/consumption from stock and third-party mods
			//   that by-pass the resource cache, and flow state changes in general
			Amount = pts.amount;
			Capacity = pts.maxAmount;

			// Part-local consumption is already attributed to its broker.
			double unsupportedBrokersRate = Amount - oldAmount + consumedFromParts;
			// Avoid false detection due to precision errors
			if (Math.Abs(unsupportedBrokersRate) < 1e-05) unsupportedBrokersRate = 0.0;
			// Calculate the resulting rate
			unsupportedBrokersRate /= elapsed_s;

			// Detect flow state changes
			bool flowStateChanged = Capacity - oldCapacity > 1e-05;

			// The tanks already include the part-local withdrawals. Apply only the remaining requests.
			Deferred += consumedFromParts;
			consumedFromParts = 0.0;

			// clamp consumption/production to vessel amount/capacity
			// - if deferred is negative, then amount is guaranteed to be greater than zero
			// - if deferred is positive, then capacity - amount is guaranteed to be greater than zero
			Deferred = Lib.Clamp(Deferred, -Amount, Capacity - Amount);

			// apply deferred consumption/production to all parts
			// If the resource has a flowmode that respects priority, we'll be doing this in
			// order. If it doesn't, there will only be one priority.
			// - avoid very small values in deferred consumption/production
			if (Math.Abs(Deferred) > 1e-10)
				pts.ApplyDelta(Deferred);

			// update amount, to get correct rate and levels at all times
			Amount = pts.amount;

			// reset deferred production/consumption
			Deferred = 0.0;

			// recalculate level
			Level = Capacity > 0.0 ? Amount / Capacity : 0.0;

			// calculate rate of change per-second
			// - don't update rate during warp blending (stock modules have instabilities during warp blending) 
			// - ignore interval-based rules consumption/production
			if (!v.loaded || !Kerbalism.WarpBlending) Rate = (Amount - oldAmount - intervalRuleAmount) / elapsed_s;

			// calculate average rate of change per-second from interval-based rules
			intervalRulesRate = 0.0;
			foreach (var rb in intervalRuleBrokersRates)
			{
				intervalRulesRate += rb.Value;
			}

			// AverageRate is the exposed property that include simulated rate from interval-based rules.
			// For consistency with how "Rate" is calculated, we only add the simulated rate if there is some capacity or amount for it to have an effect
			AverageRate = Rate;
			if ((intervalRulesRate > 0.0 && Level < 1.0) || (intervalRulesRate < 0.0 && Level > 0.0)) AverageRate += intervalRulesRate;

			// For visualization purpose, update the VesselData.supplies brokers list, merging all detected sources :
			// - normal brokers that use Consume() or Produce()
			// - "virtual" brokers from interval-based rules
			// - non-Kerbalism brokers (aggregated rate)
			vd.Supply(ResourceName).UpdateResourceBrokers(brokersResourceAmounts, intervalRuleBrokersRates, unsupportedBrokersRate, elapsed_s);

			//Lib.Log("RESOURCE UPDATE : " + v);
			//foreach (var rb in vd.Supply(ResourceName).ResourceBrokers)
			//	Lib.Log(Lib.BuildString(ResourceName, " : ", rb.rate.ToString("+0.000000;-0.000000;+0.000000"), "/s (", rb.name, ")"));
			//Lib.Log("RESOURCE UPDATE END");

			// reset amount added/removed from interval-based rules
			IntervalRuleHappened = intervalRuleAmount > 0.0;
			intervalRuleAmount = 0.0;

			// if incoherent producers are detected, do not allow high timewarp speed
			// - can be disabled in settings
			// - unloaded vessels can't be incoherent, we are in full control there
			// - ignore incoherent consumers (no negative consequences for player)
			// - ignore flow state changes (avoid issue with process controllers and other things) 
			if (Settings.EnforceCoherency && v.loaded && TimeWarp.CurrentRate > 1000.0 && unsupportedBrokersRate > 0.0 && !flowStateChanged)
			{
				Message.Post
				(
				  Severity.warning,
				  Lib.BuildString
				  (
					!v.isActiveVessel ? Lib.BuildString("On <b>", Lib.VesselDisplayName(v), "</b>\na ") : "A ",
					"producer of <b>", ResourceName, "</b> has\n",
					"incoherent behavior at high warp speed.\n",
					"<i>Unload the vessel before warping</i>"
				  )
				);
				Lib.StopWarp(1000.0);
			}

			// reset brokers
			brokersResourceAmounts.Clear();
			intervalRuleBrokersRates.Clear();

			// reset amount added/removed from interval-based rules
			intervalRuleAmount = 0.0;
			Profiler.EndSample();
		}

		/// <summary>estimate time until depletion, including the simulated rate from interval-based rules</summary>
		public double DepletionTime()
		{
			// return depletion
			return Amount <= 1e-10 ? 0.0 : AverageRate >= -1e-10 ? double.NaN : Amount / -AverageRate;
		}

		/// <summary>Inform that meal has happened in this simulation step</summary>
		/// <remarks>A simulation step can cover many physics ticks, especially for unloaded vessels</remarks>
		public void UpdateIntervalRule(double amount, double averageRate, ResourceBroker broker)
		{
			intervalRuleAmount += amount;
			intervalRulesRate += averageRate;

			if (intervalRuleBrokersRates.ContainsKey(broker))
				intervalRuleBrokersRates[broker] += averageRate;
			else
				intervalRuleBrokersRates.Add(broker, averageRate);
		}
	}

	/// <summary>
	/// ResourceRecipe is a mean of converting inputs to outputs.
	/// It does so in relation with the rest of the resource simulation to detect available amounts for inputs and available capacity for outputs.
	/// Outputs can be defined a "dumpeable" to avoid this last limitation.
	/// </summary>

	// TODO : (GOTMACHINE) the "combined" feature (ability for an input to substitute another if not available) added a lot of complexity to the Recipe code,
	// all in the purpose of fixes for the habitat resource-based atmosphere system.
	// If at some point we rewrite habitat and get ride of said resources, "combined" will not be needed anymore,
	// so it would be a good idea to revert the changes made in this commit :
	// https://github.com/Kerbalism/Kerbalism/commit/91a154b0eeda8443d9dd888c2e40ca511c5adfa3#diff-ffbaadfd7e682c9dcb3912d5f8c5cabb

	// TODO : (GOTMACHINE) At some point, we want to use "virtual" resources in recipes.
	// Their purpose would be to give the ability to scale the non-resource output of a pure consumer.
	// Example : to scale antenna data rate by EC availability, define an "antennaOutput" virtual resource and a recipe that convert EC to antennaOutput
	// then check "antennaOutput" availability to scale the amount of data sent
	// This would also allow removing the "Cures" thing.

	public sealed class ResourceRecipe
	{
		public struct Entry
		{
			public Entry(string name, double quantity, bool dump = true, string combined = null)
			{
				this.name = name;
				this.combined = combined;
				this.quantity = quantity;
				this.inv_quantity = 1.0 / quantity;
				this.dump = dump;
			}
			public string name;
			public string combined;    // if entry is the primary to be combined, then the secondary resource is named here. secondary entry has its combined set to "" not null
			public double quantity;
			public double inv_quantity;
			public bool dump;
		}

		public List<Entry> inputs;   // set of input resources
		public List<Entry> outputs;  // set of output resources
		public List<Entry> cures;    // set of cures
		public double left;     // what proportion of the recipe is left to execute
		public Action<double> onExecuted; // invoked with each executed fraction

		private ResourceBroker broker;
		private Func<double, double> executionLimiter;
		private Action<double> executionCallback;

		/// <summary> use VesselResources.AddRecipe() rather than instantiating recipes directly </summary>
		internal ResourceRecipe()
		{
			this.inputs = new List<Entry>();
			this.outputs = new List<Entry>();
			this.cures = new List<Entry>();
		}

		/// <summary>
		/// Clear the recipe so it can be reused for another broker.
		/// </summary>
		public void Reset(ResourceBroker broker)
		{
			inputs.Clear();
			outputs.Clear();
			cures.Clear();
			left = 1.0;
			this.broker = broker;
			onExecuted = null;
			executionLimiter = null;
			executionCallback = null;
		}

		/// <summary>add an input to the recipe</summary>
		public void AddInput(string resource_name, double quantity)
		{
			if (quantity > double.Epsilon) //< avoid division by zero
			{
				inputs.Add(new Entry(resource_name, quantity));
			}
		}

		/// <summary>add a combined input to the recipe</summary>
		public void AddInput(string resource_name, double quantity, string combined)
		{
			if (quantity > double.Epsilon) //< avoid division by zero
			{
				inputs.Add(new Entry(resource_name, quantity, true, combined));
			}
		}

		/// <summary>add an output to the recipe</summary>
		public void AddOutput(string resource_name, double quantity, bool dump)
		{
			if (quantity > double.Epsilon) //< avoid division by zero
			{
				outputs.Add(new Entry(resource_name, quantity, dump));
			}
		}

		/// <summary>add a cure to the recipe</summary>
		public void AddCure(string cure, double quantity, string resource_name)
		{
			if (quantity > double.Epsilon) //< avoid division by zero
			{
				cures.Add(new Entry(cure, quantity, true, resource_name));
			}
		}

		/// <summary>add a callback invoked with the fraction of the recipe actually executed</summary>
		public void AddExecutionCallback(Action<double> callback)
		{
			executionCallback += callback;
		}

		/// <summary>add a limiter invoked with the current executable fraction before resources are changed</summary>
		public void AddExecutionLimiter(Func<double, double> limiter)
		{
			executionLimiter += limiter;
		}

		/// <summary>Execute the first <paramref name="count"/> recipes and record deferred consumption/production for inputs/ouputs</summary>
		public static void ExecuteRecipes(Vessel v, VesselResources resources, List<ResourceRecipe> recipes, int count)
		{
			bool executing = true;
			while (executing)
			{
				executing = false;
				for (int i = 0; i < count; ++i)
				{
					ResourceRecipe recipe = recipes[i];
					if (recipe.left > double.Epsilon)
					{
						executing |= recipe.ExecuteRecipeStep(v, resources);
					}
				}
			}
		}

		/// <summary>
		/// Execute the recipe and record deferred consumption/production for inputs/outputs.
		/// This needs to be called multiple times until left &lt;= 0.0 for complete execution of the recipe.
		/// Returns true if the recipe was executed at least partially, false if no progress is possible.
		/// </summary>
		private bool ExecuteRecipeStep(Vessel v, VesselResources resources)
		{
			// determine worst input ratio
			// - pure input recipes can just underflow
			double worst_input = left;
			if (outputs.Count > 0)
			{
				for (int i = 0; i < inputs.Count; ++i)
				{
					Entry e = inputs[i];
					ResourceInfo res = resources.GetResource(v, e.name);

					// handle combined inputs
					if (e.combined != null)
					{
						// is combined resource the primary
						if (e.combined != "")
						{
							Entry sec_e = inputs.Find(x => x.name.Contains(e.combined));
							ResourceInfo sec = resources.GetResource(v, sec_e.name);
							double pri_worst = Lib.Clamp((res.Amount + res.Deferred) * e.inv_quantity, 0.0, worst_input);
							if (pri_worst > 0.0)
							{
								worst_input = pri_worst;
							}
							else
							{
								worst_input = Lib.Clamp((sec.Amount + sec.Deferred) * sec_e.inv_quantity, 0.0, worst_input);
							}
						}
					}
					else
					{
						worst_input = Lib.Clamp((res.Amount + res.Deferred) * e.inv_quantity, 0.0, worst_input);
					}
				}
			}

			// determine worst output ratio
			// - pure output recipes can just overflow
			double worst_output = left;
			if (inputs.Count > 0)
			{
				for (int i = 0; i < outputs.Count; ++i)
				{
					Entry e = outputs[i];
					if (!e.dump) // ignore outputs that can dump overboard
					{
						ResourceInfo res = resources.GetResource(v, e.name);
						worst_output = Lib.Clamp((res.Capacity - (res.Amount + res.Deferred)) * e.inv_quantity, 0.0, worst_output);
					}
				}
			}

			// determine worst-io
			double worst_io = Math.Min(worst_input, worst_output);
			if (executionLimiter != null && worst_io > double.Epsilon)
			{
				worst_io = Lib.Clamp(executionLimiter(worst_io), 0.0, worst_io);
			}

			// A positive value can still be too small to change left at its current magnitude.
			// Treat that as no progress, otherwise ExecuteRecipes() will loop forever.
			double next_left = left - worst_io;
			if (worst_io > double.Epsilon && !(next_left < left))
				return false;

			// consume inputs
			for (int i = 0; i < inputs.Count; ++i)
			{
				Entry e = inputs[i];
				ResourceInfo res = resources.GetResource(v, e.name);
				// handle combined inputs
				if (e.combined != null)
				{
					// is combined resource the primary
					if (e.combined != "")
					{
						Entry sec_e = inputs.Find(x => x.name.Contains(e.combined));
						ResourceInfo sec = resources.GetResource(v, sec_e.name);
						double need = (e.quantity * worst_io) + (sec_e.quantity * worst_io);
						// do we have enough primary to satisfy needs, if so don't consume secondary
						if (res.Amount + res.Deferred >= need) resources.Consume(v, e.name, need, broker);
						// consume primary if any available and secondary
						else
						{
							need -= res.Amount + res.Deferred;
							res.Consume(res.Amount + res.Deferred, broker);
							sec.Consume(need, broker);
						}
					}
				}
				else 
				{
					res.Consume(e.quantity * worst_io, broker);
				}
			}

			// produce outputs
			for (int i = 0; i < outputs.Count; ++i)
			{
				Entry e = outputs[i];
				ResourceInfo res = resources.GetResource(v, e.name);
				res.Produce(e.quantity * worst_io, broker);
			}

			// produce cures
			for (int i = 0; i < cures.Count; ++i)
			{
				Entry entry = cures[i];
				List<RuleData> curingRules = new List<RuleData>();
				foreach(ProtoCrewMember crew in v.GetVesselCrew()) {
					KerbalData kd = DB.Kerbal(crew.name);
					if(kd.sickbay.IndexOf(entry.combined + ",", StringComparison.Ordinal) >= 0) {
						curingRules.Add(kd.Rule(entry.name));
					}
				}

				foreach(RuleData rd in curingRules)
				{
					rd.problem -= entry.quantity * worst_io / curingRules.Count;
					rd.problem = Math.Max(rd.problem, 0);
				}
			}

			if (executionCallback != null && worst_io > double.Epsilon)
			{
				executionCallback(worst_io);
			}

			// update amount left to execute
			left = next_left;

			if (worst_io > double.Epsilon)
				onExecuted?.Invoke(worst_io);

			// the recipe was executed, at least partially
			return worst_io > double.Epsilon;
		}
	}
}
