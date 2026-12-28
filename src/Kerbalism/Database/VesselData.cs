using System;
using System.Collections.Generic;
using UnityEngine;


namespace KERBALISM
{
	public class VesselData
	{
		// references
		public Guid VesselId { get; private set; }
		public Vessel Vessel { get; private set; }

		// validity
		/// <summary> True if the vessel exists in FlightGlobals. will be false in the editor</summary>
		public bool ExistsInFlight { get; private set; }
		public bool is_vessel;              // true if this is a valid vessel
		public bool is_rescue;              // true if this is a rescue mission vessel
		public bool is_eva_dead;

		/// <summary>False in the following cases : asteroid, debris, flag, deployed ground part, dead eva, rescue</summary>
		public bool IsSimulated { get; set; }

		/// <summary>False if the vessel partmodules OnStart()/OnStartFinished() haven't been called yet. Always true on unloaded vessels.</summary>
		public bool PartsStarted => Vessel.loaded ? Vessel.rootPart.started : true;

		/// <summary>Set to true after evaluation has finished. Used to avoid triggering of events from an uninitialized status</summary>
		public bool Evaluated { get; private set; }

		// time since last update
		private double secSinceLastEval;

		/// <summary>
		/// Comms handler for this vessel, evaluate and expose data about the vessel antennas and comm link
		/// </summary>
		public CommHandler CommHandler { get; private set; }

		public Drive TransmitBufferDrive { get; private set; }

		#region non-evaluated non-persisted fields
		// there are probably a lot of candidates for this in the current codebase

		/// <summary>name of last file being transmitted, or empty if nothing is being transmitted</summary>
		public List<File> filesTransmitted;
		internal double ScienceElapsedSeconds { get; set; }
		internal double TransmitRate { get; set; }
		internal double TransmitPower { get; set; }

		#endregion

		#region non-evaluated persisted fields
		// user defined persisted fields
		public bool cfg_ec;           // enable/disable message: ec level
		public bool cfg_supply;       // enable/disable message: supplies level
		public bool cfg_signal;       // enable/disable message: link status
		public bool cfg_malfunction;  // enable/disable message: malfunctions
		public bool cfg_storm;        // enable/disable message: storms
		public bool cfg_script;       // enable/disable message: scripts
		public bool cfg_highlights;   // show/hide malfunction highlights
		public bool cfg_showlink;     // show/hide link line
		public bool cfg_show;         // show/hide vessel in monitor
		internal bool IsPinned { get; set; }
		public Computer computer;     // store scripts
		public bool deviceTransmit;   // vessel wide automation : enable/disable data transmission

		// other persisted fields
		private List<ResourceUpdateDelegate> resourceUpdateDelegates = null; // all part modules that have a ResourceUpdate method
		private Dictionary<uint, PartData> parts; // all parts by flightID
		public Dictionary<uint, PartData>.ValueCollection PartDatas => parts.Values;
		public PartData GetPartData(uint flightID)
		{
			PartData pd;
			// in some cases (KIS added parts), we might try to get partdata before it is added by part-adding events
			// so we implement a fallback here
			if (!parts.TryGetValue(flightID, out pd))
			{
				foreach (Part p in Vessel.parts)
				{
					if (p.flightID == flightID)
					{
						pd = new PartData(p);
						parts.Add(flightID, pd);
						Lib.LogDebug("VesselData : newly created part '{0}' added to vessel '{1}'", Lib.LogLevel.Message, p.partInfo.title, Vessel.vesselName);
					}
				}
			}
			return pd;
		}

		public bool msg_signal;       // message flag: link status
		public bool msg_belt;         // message flag: crossing radiation belt
		/// <summary>Legacy primary storm slot (mirrored from stormDataByStar for save compat).</summary>
		public StormData stormData;
		/// <summary>Per-source-star CME state for vessels in a star SOI (multi-star packs).</summary>
		public Dictionary<string, StormData> stormDataByStar;
		private Dictionary<string, SupplyData> supplies; // supplies data
		public List<uint> scansat_id; // used to remember scansat sensors that were disabled
		public double scienceTransmitted;
		internal double DataTransmitted { get; set; } // MB actually sent since this counter was introduced

		public Dictionary<Process, DumpSpecs.ActiveValve> dumpValves;
		internal readonly Dictionary<Process, Process.Telemetry> ProcessStates = new Dictionary<Process, Process.Telemetry>();

		internal Process.Telemetry ObserveProcess(Process process)
		{
			if (!ProcessStates.TryGetValue(process, out Process.Telemetry state))
				ProcessStates.Add(process, state = new Process.Telemetry());
			return state;
		}

		/// <summary>
		/// SystemHeat background thermal calibration, by loop id. Captured on the first background step after
		/// the vessel unloads, cleared when it loads again (SystemHeat owns the loops while loaded).
		/// </summary>
		public Dictionary<int, SystemHeatLoopCalibration> systemHeatLoops;

		// persist that so we don't have to do an expensive check every time
		public bool IsSerenityGroundController => isSerenityGroundController; bool isSerenityGroundController;

		/// <summary>
		/// Last readable loaded/unpacked spin sample. Kept across packing/unloading so background
		/// comfort evaluation can reuse qualifying seat capacity / rpm without reconstructing vessel physics.
		/// </summary>
		public bool EnvSpinSnapshotValid => spinSnapshotValid; bool spinSnapshotValid;
		public int EnvSpinQualifyingCapacity => spinQualifyingCapacity; int spinQualifyingCapacity;
		private float spinSampleMinArtificialG;
		public double EnvSpinRpm => spinRpm; double spinRpm;
		internal double SpinSeatGravity => spinSnapshotValid ? spinSeatMeanGee : double.NaN;
		private double spinSeatMeanGee = double.NaN;

		// Loaded-only spin stability tracking. Never persisted: a vessel must demonstrate
		// stable rotation again after being unpacked before a new snapshot is accepted.
		private bool spinStabilityInitialized;
		private Vector3 spinPreviousAxis;
		private double spinPreviousRpm;
		private double spinStableSeconds;
		#endregion

		#region evaluated environment properties
		// Things like vessel situation, sunlight, temperature, radiation, 

		/// <summary>
		/// [environment] true when the evaluation step is long compared to the vessel orbital period, or to the solar day
		/// length when landed (see GetAnalyticThreshold). When true, some fields are updated more frequently
		/// and their evaluation is changed to an analytic, timestep-independant and vessel-position-independant mode.
		/// </summary>
		public bool EnvIsAnalytic => isAnalytic; bool isAnalytic;

		/// <summary> [environment] true if inside ocean</summary>
		public bool EnvUnderwater => underwater; bool underwater;

		/// <summary> [environment] true if inside breathable atmosphere</summary>
		public bool EnvBreathable => breathable; bool breathable;

		/// <summary> [environment] true if on the surface of a body</summary>
		public bool EnvLanded => landed; bool landed;

		/// <summary> Is the vessel inside an atmosphere ?</summary>
		public bool EnvInAtmosphere => inAtmosphere; bool inAtmosphere;

		/// <summary> [environment] true if in zero g</summary>
		public bool EnvZeroG => zeroG; bool zeroG;

		/// <summary> [environment] solar flux reflected from the nearest body</summary>
		public double EnvAlbedoFlux => albedoFlux; double albedoFlux;

		/// <summary> [environment] infrared radiative flux from the nearest body</summary>
		public double EnvBodyFlux => bodyFlux; double bodyFlux;

		/// <summary> [environment] total flux at vessel position</summary>
		public double EnvTotalFlux => totalFlux; double totalFlux;

		/// <summary> [environment] temperature at vessel position</summary>
		public double EnvTemperature => envTemperature; double envTemperature;

		/// <summary>
		/// [environment] difference between environment temperature and survival temperature
		/// Use VesselSurvivalTempDiff instead when possible since it accounts for vessel geometry and is more accurate.
		/// </summary>//
		public double EnvTempDiff => envSurvivalTempDiff; double envSurvivalTempDiff;

		/// <summary> [environment] radiation at vessel position</summary>
		public double EnvRadiation => radiation; double radiation;
		internal Radiation.Sources RadiationSources;

		/// <summary> [environment] radiation effective for habitats/EVAs</summary>
		public double EnvHabitatRadiation => shieldedRadiation; double shieldedRadiation;

		/// <summary> [environment] true if vessel is inside a magnetopause (except the heliosphere)</summary>
		public bool EnvMagnetosphere => magnetosphere; bool magnetosphere;

		/// <summary> [environment] true if vessel is inside a radiation belt</summary>
		public bool EnvInnerBelt => innerBelt; bool innerBelt;

		/// <summary> [environment] true if vessel is inside a radiation belt</summary>
		public bool EnvOuterBelt => outerBelt; bool outerBelt;

		/// <summary> [environment] true if vessel is outside sun magnetopause</summary>
		public bool EnvInterstellar => interstellar; bool interstellar;

		/// <summary> [environment] true if the vessel is inside a magnetopause (except the sun) and under storm</summary>
		public bool EnvBlackout => blackout; bool blackout;

		/// <summary> [environment] true if vessel is inside thermosphere</summary>
		public bool EnvThermosphere => thermosphere; bool thermosphere;

		/// <summary> [environment] true if vessel is inside exosphere</summary>
		public bool EnvExosphere => exosphere; bool exosphere;

		/// <summary> [environment] true if vessel is inside exosphere</summary>
		public bool EnvStorm => inStorm; bool inStorm;

		/// <summary> [environment] true if vessel currently experienced a solar storm</summary>
		public double EnvStormRadiation => stormRadiation; public double stormRadiation;

		/// <summary> [environment] proportion of ionizing radiation not blocked by atmosphere</summary>
		public double EnvGammaTransparency => gammaTransparency; double gammaTransparency;

		/// <summary> [environment] gravitation gauge particles detected (joke)</summary>
		public double EnvGravioli => gravioli; double gravioli;

		/// <summary> [environment] Bodies whose apparent diameter from the vessel POV is greater than ~10 arcmin (~0.003 radians)</summary>
		// real apparent diameters at earth : sun/moon =~ 30 arcmin, Venus =~ 1 arcmin
		public List<CelestialBody> EnvVisibleBodies => visibleBodies; List<CelestialBody> visibleBodies;

		/// <summary> [environment] Sun that send the highest nominal solar flux (in W/m²) at vessel position</summary>
		public SunInfo EnvMainSun => mainSun; SunInfo mainSun;

		/// <summary> [environment] Angle of the main sun on the surface at vessel position</summary>
		public double EnvSunBodyAngle => sunBodyAngle; double sunBodyAngle;

		/// <summary>
		///  [environment] total solar flux from all stars at vessel position in W/m², include atmospheric absorption if inside an atmosphere (atmo_factor)
		/// <para/> zero when the vessel is in shadow while evaluation is non-analytic (low timewarp rates)
		/// <para/> in analytic evaluation, this include fractional sunlight factor
		/// </summary>
		public double EnvSolarFluxTotal => solarFluxTotal; double solarFluxTotal;

		/// <summary> similar to solar flux total but doesn't account for atmo absorbtion nor occlusion</summary>
		private double rawSolarFluxTotal;

		/// <summary> [environment] Average time spend in sunlight, including sunlight from all suns/stars. Each sun/star influence is pondered by its flux intensity</summary>
		public double EnvSunlightFactor => sunlightFactor; double sunlightFactor;

		/// <summary> [environment] true if the vessel is currently in sunlight, or at least half the time when in analytic mode</summary>
		public bool EnvInSunlight => sunlightFactor > 0.49;

		/// <summary> [environment] true if the vessel is currently in shadow, or least 90% of the time when in analytic mode</summary>
		// this threshold is also used to ignore light coming from distant/weak stars 
		public bool EnvInFullShadow => sunlightFactor < 0.1;

		/// <summary> List of all habitats and their relevant sun shielding parts </summary>
		public VesselHabitatInfo EnvHabitatInfo => habitatInfo; VesselHabitatInfo habitatInfo;

		/// <summary> [environment] List of all stars/suns and the related data/calculations for the current vessel</summary>
		public List<SunInfo> EnvSunsInfo => sunsInfo; List<SunInfo> sunsInfo;

		public VesselSituations VesselSituations => vesselSituations; VesselSituations vesselSituations;

		public class SunInfo
		{
			/// <summary> reference to the sun/star</summary>
			public Sim.SunData SunData => sunData; Sim.SunData sunData;

			/// <summary> normalized vector from vessel to sun</summary>
			public Vector3d Direction => direction; Vector3d direction;

			/// <summary> distance from vessel to sun surface</summary>
			public double Distance => distance; double distance;

			/// <summary>
			/// return 1.0 when the vessel is in direct sunlight, 0.0 when in shadow
			/// <para/> in analytic evaluation, this is a scalar of representing the fraction of time spent in sunlight
			/// </summary>
			// current limitations :
			// - the result is dependant on the vessel altitude at the time of evaluation, 
			//   consequently it gives inconsistent behavior with highly eccentric orbits
			// - this totally ignore the orbit inclinaison, polar orbits will be treated as equatorial orbits
			public double SunlightFactor => sunlightFactor; double sunlightFactor;

			/// <summary>
			/// solar flux at vessel position in W/m², include atmospheric absorption if inside an atmosphere (atmo_factor)
			/// <para/> zero when the vessel is in shadow while evaluation is non-analytic (low timewarp rates)
			/// <para/> in analytic evaluation, this include fractional sunlight / atmo absorbtion
			/// </summary>
			public double SolarFlux => solarFlux; double solarFlux;

			/// <summary>
			/// scalar for solar flux absorbtion by atmosphere at vessel position, not meant to be used directly (use solar_flux instead)
			/// <para/> if integrated over orbit (analytic evaluation), average atmospheric absorption factor over the daylight period (not the whole day)
			/// </summary>
			public double AtmoFactor => atmoFactor; double atmoFactor;

			/// <summary> proportion of this sun flux in the total flux at the vessel position (ignoring atmoshere and occlusion) </summary>
			public double FluxProportion => fluxProportion; double fluxProportion;

			/// <summary> similar to solar flux but doesn't account for atmo absorbtion nor occlusion</summary>
			private double rawSolarFlux;

			public SunInfo(Sim.SunData sunData)
			{
				this.sunData = sunData;
			}

			/// <summary>
			/// Update the 'sunsInfo' list and the 'mainSun', 'solarFluxTotal' variables.
			/// Uses discrete or analytic (for high timewarp speeds) evaluation methods based on the isAnalytic bool.
			/// Require the 'visibleBodies' variable to be set.
			/// </summary>
			// at the two highest timewarp speed, the number of sun visibility samples drop to the point that
			// the quantization error first became noticeable, and then exceed 100%, to solve this:
			// - we switch to an analytical estimation of the sunlight/shadow period
			// - atmo_factor become an average atmospheric absorption factor over the daylight period (not the whole day)
			public static void UpdateSunsInfo(VesselData vd, Vector3d vesselPosition, double elapsedSeconds)
			{
				Vessel v = vd.Vessel;
				double lastSolarFlux = 0.0;

				vd.sunsInfo = new List<SunInfo>(Sim.suns.Count);
				vd.solarFluxTotal = 0.0;
				vd.rawSolarFluxTotal = 0.0;

				foreach (Sim.SunData sunData in Sim.suns)
				{
					SunInfo sunInfo = new SunInfo(sunData);

					if (vd.isAnalytic)
					{
						// get sun direction and distance
						Lib.DirectionAndDistance(vesselPosition, sunInfo.sunData.body, out sunInfo.direction, out sunInfo.distance);

						if (Settings.UseSamplingSunFactor)
							// sampling estimation of the portion of orbit that is in sunlight
							// until we will calculate again
							sunInfo.sunlightFactor = Sim.SampleSunFactor(v, elapsedSeconds, sunData.body);

						else
							// analytical estimation of the portion of orbit that was in sunlight.
							// it has some limitations, see the comments on Sim.EclipseFraction
							sunInfo.sunlightFactor = 1.0 - Sim.EclipseFraction(v, sunData.body, sunInfo.direction);


						// get atmospheric absorbtion
						// for atmospheric bodies whose rotation period is less than 120 hours,
						// determine analytic atmospheric absorption over a single body revolution instead
						// of using a discrete value that would be unreliable at large timesteps :
						if (vd.inAtmosphere)
							sunInfo.atmoFactor = Sim.AtmosphereFactorAnalytic(v.mainBody, vesselPosition, sunInfo.direction);
						else
							sunInfo.atmoFactor = 1.0;
					}
					else
					{
						// determine if in sunlight, calculate sun direction and distance
						sunInfo.sunlightFactor = Sim.IsBodyVisible(v, vesselPosition, sunData.body, vd.visibleBodies, out sunInfo.direction, out sunInfo.distance) ? 1.0 : 0.0;
						// get atmospheric absorbtion
						sunInfo.atmoFactor = Sim.AtmosphereFactor(v.mainBody, vesselPosition, sunInfo.direction);
					}

					// get resulting solar flux in W/m²
					sunInfo.rawSolarFlux = sunInfo.sunData.SolarFlux(sunInfo.distance);
					sunInfo.solarFlux = sunInfo.rawSolarFlux * sunInfo.sunlightFactor * sunInfo.atmoFactor;
					// increment total flux from all stars
					vd.rawSolarFluxTotal += sunInfo.rawSolarFlux;
					vd.solarFluxTotal += sunInfo.solarFlux;
					// add the star to the list
					vd.sunsInfo.Add(sunInfo);
					// the most powerful star will be our "default" sun. Uses raw flux before atmo / sunlight factor
					if (sunInfo.rawSolarFlux > lastSolarFlux)
					{
						lastSolarFlux = sunInfo.rawSolarFlux;
						vd.mainSun = sunInfo;
					}
				}

				vd.sunlightFactor = 0.0;
				foreach (SunInfo sunInfo in vd.sunsInfo)
				{
					sunInfo.fluxProportion = sunInfo.rawSolarFlux / vd.rawSolarFluxTotal;
					vd.sunlightFactor += sunInfo.SunlightFactor * sunInfo.fluxProportion;
				}
				// avoid rounding errors
				if (vd.sunlightFactor > 0.99) vd.sunlightFactor = 1.0;
			}
		}
		#endregion

		#region evaluated vessel state information properties
		// things like
		// TODO : change all those fields to { get; private set; } properties
		/// <summary>number of crew on the vessel</summary>
		public int CrewCount => crewCount; int crewCount;

		/// <summary>crew capacity of the vessel</summary>
		public int CrewCapacity => crewCapacity; int crewCapacity;

		/// <summary>true if at least a component has malfunctioned or had a critical failure</summary>
		public bool Malfunction => malfunction; bool malfunction;

		/// <summary>true if at least a component had a critical failure</summary>
		public bool Critical => critical; bool critical;

		/// <summary>connection info</summary>
		public ConnectionInfo Connection => connection; ConnectionInfo connection;

		/// <summary>enabled volume in m^3</summary>
		public double Volume => habitatInfo.HabTotalVolume;

		/// <summary>enabled surface in m^2</summary> 
		public double Surface => habitatInfo.HabTotalSurface;

		/// <summary>normalized pressure</summary>
		public double Pressure => habitatInfo.HabNormalizedPressure;

		/// <summary>number of EVA's using available Nitrogen</summary>
		public uint Evas => evas; uint evas;

		/// <summary>waste atmosphere amount versus total atmosphere amount</summary>
		public double Poisoning => habitatInfo.HabPoisoning;

		/// <summary>shielding level</summary>
		public double Shielding => habitatInfo.HabShieldingFactor;

		/// <summary>living space factor</summary>
		public double LivingSpace => habitatInfo.HabLivingSpace;

		/// <summary>Available volume per crew</summary>
		public double VolumePerCrew => habitatInfo.HabVolumePerCrew;

		/// <summary>comfort info</summary>
		public Comforts Comforts => comforts; Comforts comforts;

		/// <summary>some data about greenhouses</summary>
		public List<Greenhouse.Data> Greenhouses => greenhouses; List<Greenhouse.Data> greenhouses;

		/// <summary>true if vessel is powered</summary>
		public bool Powered => powered; bool powered;

		/// <summary>
		/// True while Kerbalism has forced stock CommNet canComm off due to no EC.
		/// Cleared when power returns; also used to restore canComm and force an
		/// unloaded CommNet refresh so the vessel can rejoin without being focused.
		/// </summary>
		public bool CommNetPowerDisabled;

		/// <summary>free data storage available data capacity of all public drives</summary>
		public double DrivesFreeSpace => drivesFreeSpace; double drivesFreeSpace = 0.0;

		/// <summary>data capacity of all public drives</summary>
		public double DrivesCapacity => drivesCapacity; double drivesCapacity = 0.0;

		/// <summary>
		/// Flux- and nominal-rate-weighted captured solar power versus the sum of every
		/// star's unobscured ideal panel response. Loaded realtime and unloaded low-speed
		/// modes report the current value; high-warp analytic reports a full-period average.
		/// </summary>
		public double SolarPanelsAverageExposure
		{
			get
			{
				if (!EnvIsAnalytic)
					return Vessel.loaded ? solarPanelsAverageLiveExposure : solarPanelsAverageBackgroundExposure;
				return solarPanelsAverageHighWarpExposure;
			}
		}
		private double solarPanelsAverageLiveExposure = -1.0;
		private double solarPanelsAverageBackgroundExposure = -1.0;
		private double solarPanelsAverageHighWarpExposure = -1.0;
		private double solarPanelsBackgroundActualPower;
		private double solarPanelsBackgroundMaxPower;
		private int solarPanelsBackgroundReportCount;
		private double solarPanelsHighWarpActualPower;
		private double solarPanelsHighWarpMaxPower;
		private int solarPanelsHighWarpReportCount;
		private double solarPanelsLiveActualPower;
		private double solarPanelsLiveMaxPower;
		private int solarPanelsLiveReportCount;

		/// <summary>
		/// Called by SolarPanelFixer for unloaded panels and loaded high-warp analytic panels.
		/// Low-speed background and high-warp averages are accumulated separately because
		/// they represent instantaneous and full-period exposure respectively.
		/// </summary>
		public void SaveSolarPanelBackgroundExposure(double actualPowerFactor, double theoreticalMaxPowerFactor, double nominalRate, bool highWarpAnalytic)
		{
			if (nominalRate <= 0.0) return;
			if (highWarpAnalytic)
			{
				solarPanelsHighWarpActualPower += actualPowerFactor * nominalRate;
				solarPanelsHighWarpMaxPower += theoreticalMaxPowerFactor * nominalRate;
				solarPanelsHighWarpReportCount++;
			}
			else
			{
				solarPanelsBackgroundActualPower += actualPowerFactor * nominalRate;
				solarPanelsBackgroundMaxPower += theoreticalMaxPowerFactor * nominalRate;
				solarPanelsBackgroundReportCount++;
			}
		}

		/// <summary>Called by SolarPanelFixer after a completed realtime multi-star power update.</summary>
		public void SaveSolarPanelLiveExposure(double actualPowerFactor, double theoreticalMaxPowerFactor, double nominalRate)
		{
			if (nominalRate <= 0.0) return;
			solarPanelsLiveActualPower += actualPowerFactor * nominalRate;
			solarPanelsLiveMaxPower += theoreticalMaxPowerFactor * nominalRate;
			solarPanelsLiveReportCount++;
		}

		/// <summary>
		/// Vessel equilibrium temperature calculated with actual vessel geometry (surface area,
		/// solar cross-section, emissivity) cached from the last time the vessel was loaded.
		/// Falls back to EnvTemperature if no geometry data is available yet.
		/// </summary>
		public double VesselTemperature => vesselTemperature; double vesselTemperature;

		/// <summary> Difference between vessel temperature and survival temperature</summary>
		public double VesselSurvivalTempDiff => vesselSurvivalTempDiff; double vesselSurvivalTempDiff;

		/// <summary> Solar power absorbed by the vessel hull in W. Zero if geometry data not yet cached.</summary>
		public double AbsorbedSolarFlux => absorbedSolarFlux; double absorbedSolarFlux;

		/// <summary> Albedo power absorbed by the vessel hull in W. Zero if geometry data not yet cached.</summary>
		public double AbsorbedAlbedoFlux => absorbedAlbedoFlux; double absorbedAlbedoFlux;

		/// <summary> Body IR power absorbed by the vessel hull in W. Zero if geometry data not yet cached.</summary>
		public double AbsorbedBodyFlux => absorbedBodyFlux; double absorbedBodyFlux;

		/// <summary> Total radiative power absorbed by the vessel hull in W. Zero if geometry data not yet cached.</summary>
		public double AbsorbedTotalFlux => absorbedTotalFlux; double absorbedTotalFlux;

		/// <summary>
		/// Total skin surface area of the vessel in m², cached from last time loaded.
		/// -1 if not yet measured.
		/// </summary>
		public double VesselSurfaceArea => vesselSurfaceArea; double vesselSurfaceArea = -1.0;

		/// <summary>
		/// Effective absorbing cross-section toward the sun in m², cached from last time loaded.
		/// Encodes vessel orientation relative to sun and per-part absorptivity.
		/// -1 if not yet measured.
		/// </summary>
		public double VesselSolarCrossSection => vesselSolarCrossSection; double vesselSolarCrossSection = -1.0;

		/// <summary>
		/// Effective absorbing cross-section toward the body/nadir in m², cached from last time loaded.
		/// Used for albedo and body IR flux, which both arrive from below the vessel.
		/// -1 if not yet measured.
		/// </summary>
		public double VesselBodyCrossSection => vesselBodyCrossSection; double vesselBodyCrossSection = -1.0;

		/// <summary>
		/// Orbit-averaged body cross-section: analytical average of <see cref="VesselBodyCrossSection"/>
		/// over a full circular orbit, computed from the orbital plane normal when the vessel is loaded.
		/// Used in place of the instantaneous value for unloaded vessels. -1 if not yet measured.
		/// </summary>
		public double VesselBodyCrossSectionOrbitAvg => vesselBodyCrossSectionOrbitAvg; double vesselBodyCrossSectionOrbitAvg = -1.0;

		/// <summary>
		/// Flux-weighted average emissivity of the vessel skin, cached from last time loaded.
		/// </summary>
		public double VesselEmissivity => vesselEmissivity; double vesselEmissivity = 0.9;

		private List<ReliabilityInfo> reliabilityStatus;
		public List<ReliabilityInfo> ReliabilityStatus()
		{
			if (reliabilityStatus != null) return reliabilityStatus;
			reliabilityStatus = ReliabilityInfo.BuildList(Vessel);
			return reliabilityStatus;
		}

		public void ResetReliabilityStatus()
		{
			reliabilityStatus = null;
		}

		#endregion

		#region core update handling

		/// <summary> Garanteed to be called for every VesselData in DB before any other method (FixedUpdate/Evaluate) is called </summary>
		public void EarlyUpdate()
		{
			ExistsInFlight = false;
		}

		/// <summary>Called every FixedUpdate for all existing flightglobal vessels </summary>
		public void Update(Vessel v)
		{
			bool isInit = Vessel == null; // debug

			Vessel = v;
			ExistsInFlight = true;

			if (!ExistsInFlight || !CheckIfSimulated())
			{
				IsSimulated = false;
			}
			else
			{
				// if vessel wasn't simulated previously : update everything immediately.
				if (!IsSimulated)
				{
					Lib.LogDebug("VesselData : id '" + VesselId + "' (" + Vessel.vesselName + ") is now simulated (wasn't previously)");
					IsSimulated = true;
					Evaluate(true, Lib.RandomDouble());
				}
			}

			if (isInit)
			{
				Lib.LogDebug("Init complete : IsSimulated={3}, is_vessel={0}, is_rescue={1}, is_eva_dead={2} ({4})", Lib.LogLevel.Message, is_vessel, is_rescue, is_eva_dead, IsSimulated, Vessel.vesselName);
			}
		}

		public bool CheckIfSimulated()
		{
			// determine if this is a valid vessel
			is_vessel = Lib.IsVessel(Vessel);

			// determine if this is a rescue mission vessel
			is_rescue = Misc.IsRescueMission(Vessel);

			// dead EVA are not valid vessels
			is_eva_dead = Lib.IsDeadEVA(Vessel);

			return is_vessel && !is_rescue && !is_eva_dead;
		}

		/// <summary>
		/// Evaluate Status and Conditions. Called from Kerbalism.FixedUpdate :
		/// <para/> - for loaded vessels : every gametime second 
		/// <para/> - for unloaded vessels : at the beginning of every background update
		/// </summary>
		public void Evaluate(bool forced, double elapsedSeconds)
		{
			if (!IsSimulated) return;

			secSinceLastEval += elapsedSeconds;

			// update loaded vessels every 0.1s, unloaded vessels every 1s of game time
			double stepDuration = Vessel.loaded ? 0.1 : 1.0;
			if (!forced && secSinceLastEval < stepDuration)
			{
				UpdateTransmitBufferDrive(elapsedSeconds);
				return;
			}
			
			EvaluateEnvironment(secSinceLastEval);
			EvaluateStatus(secSinceLastEval);
			UpdateTransmitBufferDrive(elapsedSeconds);
			secSinceLastEval = 0.0;

			if (!Evaluated && PartsStarted && habitatInfo.Ready)
				Evaluated = true;
		}

		private void UpdateTransmitBufferDrive(double elapsedSec)
		{
			TransmitBufferDrive.dataCapacity = deviceTransmit ? connection.rate * elapsedSec : 0.0;
		}

		// ResourceUpdate's arguments, reused every physics step (not persisted)
		private readonly Dictionary<string, double> resourceUpdateAvailable = new Dictionary<string, double>();
		private readonly List<KeyValuePair<string, double>> resourceUpdateRequests = new List<KeyValuePair<string, double>>();

		/// <summary>
		/// Call ResourceUpdate on all part modules that have that method
		/// </summary>
		public void ResourceUpdate(VesselResources resources, double elapsed_s)
		{
			// only do this for loaded vessels. unloaded vessels will be handled in Background.cs
			if (!Vessel.loaded) return;

			if(resourceUpdateDelegates == null)
			{
				resourceUpdateDelegates = new List<ResourceUpdateDelegate>();
				foreach(var part in Vessel.parts)
				{
					foreach(var module in part.Modules)
					{
						if (!module.isEnabled) continue;
						var resourceUpdateDelegate = ResourceUpdateDelegate.Instance(module);
						if (resourceUpdateDelegate != null) resourceUpdateDelegates.Add(resourceUpdateDelegate);
					}
				}
			}

			if (resourceUpdateDelegates.Count == 0) return;

			List<ResourceInfo> allResources = resources.GetAllResources(Vessel); // there might be some performance to be gained by caching the list of all resource

			Dictionary<string, double> availableResources = resourceUpdateAvailable;
			availableResources.Clear();
			foreach (var ri in allResources)
				availableResources[ri.ResourceName] = ri.Amount;
			List<KeyValuePair<string, double>> resourceChangeRequests = resourceUpdateRequests;

			foreach(var resourceUpdateDelegate in resourceUpdateDelegates)
			{
				resourceChangeRequests.Clear();
				string title = resourceUpdateDelegate.invoke(availableResources, resourceChangeRequests);
				ResourceBroker broker = ResourceBroker.GetOrCreate(title);
				foreach (var rc in resourceChangeRequests)
				{
					if (rc.Value > 0) resources.Produce(Vessel, rc.Key, rc.Value * elapsed_s, broker);
					if (rc.Value < 0) resources.Consume(Vessel, rc.Key, -rc.Value * elapsed_s, broker);
				}
			}
		}

		#endregion

		#region events handling

		public void UpdateOnVesselModified()
		{
			// Only update stuff on simulated vessels
			// IsSimulated might not have been set yet, so check the underlying conditions instead
			if (!ExistsInFlight || !CheckIfSimulated())
				return;

			resourceUpdateDelegates = null;
			ResetReliabilityStatus();
			habitatInfo.Reset();
			EvaluateStatus(0.0);
			CommHandler.ResetPartTransmitters();

			Lib.LogDebugStack("VesselData updated on vessel modified event ({0})", Lib.LogLevel.Message, Vessel.vesselName);
		}

		/// <summary> Called by GameEvents.onVesselsUndocking, just after 2 vessels have undocked </summary>
		internal static void OnDecoupleOrUndock(Vessel oldVessel, Vessel newVessel)
		{
			Lib.LogDebug("Decoupling vessel '{0}' from vessel '{1}'", Lib.LogLevel.Message, newVessel.vesselName, oldVessel.vesselName);

			VesselData oldVD = oldVessel.KerbalismData();
			VesselData newVD = newVessel.KerbalismData();

			// remove all partdata on the new vessel
			newVD.parts.Clear();

			foreach (Part part in newVessel.Parts)
			{
				PartData pd;
				// for all parts in the new vessel, move the corresponding partdata from the old vessel to the new vessel
				if (oldVD.parts.TryGetValue(part.flightID, out pd))
				{
					newVD.parts.Add(part.flightID, pd);
					oldVD.parts.Remove(part.flightID);
				}
			}

			newVD.UpdateOnVesselModified();
			oldVD.UpdateOnVesselModified();

			Lib.LogDebug("Decoupling complete for new vessel, vd.partcount={1}, v.partcount={2} ({0})", Lib.LogLevel.Message, newVessel.vesselName, newVD.parts.Count, newVessel.parts.Count);
			Lib.LogDebug("Decoupling complete for old vessel, vd.partcount={1}, v.partcount={2} ({0})", Lib.LogLevel.Message, oldVessel.vesselName, oldVD.parts.Count, oldVessel.parts.Count);
		}

		// This is for mods (KIS), won't be used in a stock game (the docking is handled in the OnDock method
		internal static void OnPartAboutToCouple(Part fromPart, Part toPart)
		{
			Lib.LogDebug("Coupling part '{0}' from vessel '{1}' to vessel '{2}'", Lib.LogLevel.Message, fromPart.partInfo.title, fromPart.vessel.vesselName, toPart.vessel.vesselName);

			Vessel fromVessel = fromPart.vessel;
			Vessel toVessel = toPart.vessel;

			VesselData fromVD = fromVessel.KerbalismData();
			VesselData toVD = toVessel.KerbalismData();

			// GameEvents.onPartCouple may be fired by stock EVA construction or mods (KIS) that add new parts to an existing vessel
			// In the case of KIS, the part vessel is already set to the destination vessel when the event is fired
			// so we just add the part.
			if (fromVD == toVD)
			{
				if (!toVD.parts.ContainsKey(fromPart.flightID))
				{
					toVD.parts.Add(fromPart.flightID, new PartData(fromPart));
                    OnPartCoupleComplete(fromPart, toPart);
                    Lib.LogDebug("VesselData : newly created part '{0}' added to vessel '{1}'", Lib.LogLevel.Message, fromPart.partInfo.title, toPart.vessel.vesselName);
				}
				return;
			}

			// add all partdata of the docking vessel to the docked to vessel
			foreach (PartData partData in fromVD.parts.Values)
			{
				toVD.parts.Add(partData.FlightId, partData);
			}
			// remove all partdata from the docking vessel
			fromVD.parts.Clear();

			// reset a few things on the docked to vessel
			toVD.supplies.Clear();
			toVD.scansat_id.Clear();
			toVD.systemHeatLoops.Clear();

			Lib.LogDebug("Coupling complete to   vessel, vd.partcount={1}, v.partcount={2} ({0})", Lib.LogLevel.Message, toVessel.vesselName, toVD.parts.Count, toVessel.parts.Count);
			Lib.LogDebug("Coupling complete from vessel, vd.partcount={1}, v.partcount={2} ({0})", Lib.LogLevel.Message, fromVessel.vesselName, fromVD.parts.Count, fromVessel.parts.Count);
		}

		internal static void OnPartCoupleComplete(Part fromPart, Part toPart)
		{
            toPart.vessel.KerbalismData().UpdateOnVesselModified();
		}

		internal static void OnPartWillDie(Vessel v, uint partFlightId)
		{
            VesselData vd = v.KerbalismData();
            vd.parts[partFlightId].OnPartWillDie();
            vd.parts.Remove(partFlightId);
            vd.UpdateOnVesselModified();
            Lib.LogDebug($"Removing dying part id={partFlightId} on vessel={v.vesselName}, vd.partcount={vd.parts.Count}, v.partcount={(v.loaded ? v.parts.Count : v.protoVessel.protoPartSnapshots.Count)}", Lib.LogLevel.Message);
        }

		internal static void OnPartWillDie(Part part)
		{
			OnPartWillDie(part.vessel, part.flightID);
        }

		#endregion

		#region ctor / init / persistence

		/// <summary> This ctor is to be used for newly created vessels </summary>
		public VesselData(Vessel vessel)
		{
			Profiler.BeginSample("VesselData.Ctor");

			ExistsInFlight = true;	// vessel exists
			IsSimulated = false;	// will be evaluated in next fixedupdate

			Vessel = vessel;
			VesselId = Vessel.id;
			
			parts = new Dictionary<uint, PartData>();
			if (Vessel.loaded)
				foreach (Part part in Vessel.Parts)
					parts.Add(part.flightID, new PartData(part));
			else
				// vessels can be created unloaded, asteroids for example
				foreach (ProtoPartSnapshot protopart in Vessel.protoVessel.protoPartSnapshots)
					parts.Add(protopart.flightID, new PartData(protopart));

			FieldsDefaultInit(vessel.protoVessel);
			InitializeCommHandler();

			Lib.LogDebug("VesselData ctor (new vessel) : id '" + VesselId + "' (" + Vessel.vesselName + "), part count : " + parts.Count);
			Profiler.EndSample();
		}

		/// <summary>
		/// This ctor is meant to be used in OnLoad only, but can be used as a fallback
		/// with a null ConfigNode to create VesselData from a protovessel. 
		/// The Vessel reference will be acquired in the next fixedupdate
		/// </summary>
		public VesselData(ProtoVessel protoVessel, ConfigNode node)
		{
			Profiler.BeginSample("VesselData.Ctor");
			ExistsInFlight = false;
			IsSimulated = false;

			VesselId = protoVessel.vesselID;

			parts = new Dictionary<uint, PartData>();
			foreach (ProtoPartSnapshot protopart in protoVessel.protoPartSnapshots)
				parts.Add(protopart.flightID, new PartData(protopart));

			if (node == null)
			{
				FieldsDefaultInit(protoVessel);
				Lib.LogDebug("VesselData ctor (created from protovessel) : id '" + VesselId + "' (" + protoVessel.vesselName + "), part count : " + parts.Count);
			}
			else
			{
				Load(node, protoVessel);
				Lib.LogDebug("VesselData ctor (loaded from database) : id '" + VesselId + "' (" + protoVessel.vesselName + "), part count : " + parts.Count);
			}

			InitializeCommHandler();

			Profiler.EndSample();
		}

		// note : this method should work even with a null ProtoVessel
		private void FieldsDefaultInit(ProtoVessel pv)
		{
			msg_signal = false;
			msg_belt = false;
			cfg_ec = PreferencesMessages.Instance.ec;
			cfg_supply = PreferencesMessages.Instance.supply;
			cfg_signal = PreferencesMessages.Instance.signal;
			cfg_malfunction = PreferencesMessages.Instance.malfunction;
			cfg_storm = Features.SpaceWeather && PreferencesMessages.Instance.storm;
			cfg_script = PreferencesMessages.Instance.script;
			cfg_highlights = PreferencesReliability.Instance.highlights;
			cfg_showlink = true;
			cfg_show = true;
			deviceTransmit = true;

			InvalidateSpinComfortSnapshot();

			// note : we check that at vessel creation and persist it, as the vesselType can be changed by the player
			isSerenityGroundController = pv != null && pv.vesselType == VesselType.DeployedScienceController;

			stormDataByStar = new Dictionary<string, StormData>();
			stormData = new StormData(null);
			habitatInfo = new VesselHabitatInfo(null);
			computer = new Computer(null);
			supplies = new Dictionary<string, SupplyData>();
			dumpValves = new Dictionary<Process, DumpSpecs.ActiveValve>();
			scansat_id = new List<uint>();
			systemHeatLoops = new Dictionary<int, SystemHeatLoopCalibration>();
			filesTransmitted = new List<File>();
			vesselSituations = new VesselSituations(this);

		}

		/// <summary>Get or create the CME slot for a source star (interplanetary multi-star storms).</summary>
		public StormData GetStormDataForStar(CelestialBody star)
		{
			if (stormDataByStar == null)
				stormDataByStar = new Dictionary<string, StormData>();

			string key = star != null ? star.bodyName : "Sun";
			if (!stormDataByStar.TryGetValue(key, out StormData bd))
			{
				bd = new StormData(null);
				stormDataByStar[key] = bd;
			}

			// Keep legacy slot pointing at a useful primary entry
			if (stormData == null || stormData.storm_state == 0)
				stormData = bd;

			return bd;
		}

		private void InitializeCommHandler()
		{
			connection = new ConnectionInfo();
			TransmitBufferDrive = new Drive("buffer drive", 0, 0);
			CommHandler = CommHandler.GetHandler(this, isSerenityGroundController);
		}

		private void Load(ConfigNode node, ProtoVessel protoVessel)
		{
			msg_signal = Lib.ConfigValue(node, "msg_signal", false);
			msg_belt = Lib.ConfigValue(node, "msg_belt", false);
			cfg_ec = Lib.ConfigValue(node, "cfg_ec", PreferencesMessages.Instance.ec);
			cfg_supply = Lib.ConfigValue(node, "cfg_supply", PreferencesMessages.Instance.supply);
			cfg_signal = Lib.ConfigValue(node, "cfg_signal", PreferencesMessages.Instance.signal);
			cfg_malfunction = Lib.ConfigValue(node, "cfg_malfunction", PreferencesMessages.Instance.malfunction);
			cfg_storm = Lib.ConfigValue(node, "cfg_storm", Features.SpaceWeather && PreferencesMessages.Instance.storm);
			cfg_script = Lib.ConfigValue(node, "cfg_script", PreferencesMessages.Instance.script);
			cfg_highlights = Lib.ConfigValue(node, "cfg_highlights", PreferencesReliability.Instance.highlights);
			cfg_showlink = Lib.ConfigValue(node, "cfg_showlink", true);
			cfg_show = Lib.ConfigValue(node, "cfg_show", true);

			isSerenityGroundController = Lib.ConfigValue(node, "isGroundCtrl", false);

			deviceTransmit = Lib.ConfigValue(node, "deviceTransmit", true);
			CommNetPowerDisabled = Lib.ConfigValue(node, "commNetPowerDisabled", false);

			// Keep the existing key for save compatibility. It now specifically stores
			// the high-warp/full-period exposure metric.
			solarPanelsAverageHighWarpExposure = Lib.ConfigValue(node, "solarPanelsAverageAnalyticExposure", -1.0);
			scienceTransmitted = Lib.ConfigValue(node, "scienceTransmitted", 0.0);
			DataTransmitted = Lib.ConfigValue(node, "dataTransmitted", 0.0);
			IsPinned = Lib.ConfigValue(node, "uiPinned", false);

			spinSnapshotValid = Lib.ConfigValue(node, "spinSnapshotValid", false);
			spinQualifyingCapacity = Lib.ConfigValue(node, "spinQualifyingCapacity", -1);
			spinSampleMinArtificialG = Lib.ConfigValue(node, "spinSampleMinArtificialG", 0.0f);
			spinRpm = Lib.ConfigValue(node, "spinRpm", 0.0);
			spinSeatMeanGee = Lib.ConfigValue(node, "spinSeatMeanGee", double.NaN);
			// Legacy whole-crew min-g snapshots are incompatible with capacity coverage.
			if (spinQualifyingCapacity < 0 || node.HasValue("spinMinGee"))
				InvalidateSpinComfortSnapshot();
			ValidateSpinComfortSnapshot();

			vesselSurfaceArea = Lib.ConfigValue(node, "vesselSurfaceArea", -1.0);
			vesselSolarCrossSection = Lib.ConfigValue(node, "vesselSolarCrossSection", -1.0);
			vesselBodyCrossSection = Lib.ConfigValue(node, "vesselBodyCrossSection", -1.0);
			vesselBodyCrossSectionOrbitAvg = Lib.ConfigValue(node, "vesselBodyCrossSectionOrbitAvg", -1.0);
			vesselEmissivity = Lib.ConfigValue(node, "vesselEmissivity", 0.9);

			stormDataByStar = new Dictionary<string, StormData>();
			ConfigNode byStarNode = node.GetNode("StormDataByStar");
			if (byStarNode != null)
			{
				foreach (ConfigNode starNode in byStarNode.nodes)
					stormDataByStar[DB.From_safe_key(starNode.name)] = new StormData(starNode);
			}

			// Migrate legacy single StormData into the per-star map when needed
			ConfigNode legacyStorm = node.GetNode("StormData");
			if (legacyStorm != null)
			{
				stormData = new StormData(legacyStorm);
				if (stormDataByStar.Count == 0)
				{
					string migrateKey = "Sun";
					CelestialBody referenceBody = null;
					if (Vessel != null)
					{
						referenceBody = Vessel.mainBody;
					}
					else if (protoVessel?.orbitSnapShot != null)
					{
						int bodyIndex = protoVessel.orbitSnapShot.ReferenceBodyIndex;
						if (bodyIndex >= 0 && bodyIndex < FlightGlobals.Bodies.Count)
							referenceBody = FlightGlobals.Bodies[bodyIndex];
					}

					CelestialBody sun = Lib.IsSun(referenceBody) ? referenceBody : Lib.GetParentSun(referenceBody);
					if (sun != null)
						migrateKey = sun.bodyName;
					else if (Sim.suns.Count > 0 && Sim.suns[0].body != null)
						migrateKey = Sim.suns[0].body.bodyName;

					stormDataByStar[migrateKey] = stormData;
				}
				else
				{
					// The per-star data is authoritative; keep the legacy field as an alias, not a detached copy.
					foreach (StormData bd in stormDataByStar.Values)
					{
						stormData = bd;
						break;
					}
				}
			}
			else
			{
				stormData = new StormData(null);
				foreach (StormData bd in stormDataByStar.Values)
				{
					stormData = bd;
					break;
				}
			}

			habitatInfo = new VesselHabitatInfo(node.GetNode("SunShielding"));
			computer = new Computer(node.GetNode("computer"));

			supplies = new Dictionary<string, SupplyData>();
			ConfigNode suppliesNode = node.GetNode("supplies");
			if (suppliesNode != null)
			{
				foreach (ConfigNode supply_node in suppliesNode.nodes)
				{
					supplies.Add(DB.From_safe_key(supply_node.name), new SupplyData(supply_node));
				}
			}

			dumpValves = new Dictionary<Process, DumpSpecs.ActiveValve>();
			ConfigNode dumpSpecsNode = node.GetNode("dump_specs");
			ConfigNode limitsNode = node.GetNode("processLimits");
			if (limitsNode != null)
			{
				foreach (ConfigNode.Value limit in limitsNode.values)
				{
					Process process = Profile.processes.Find(p => p.name == limit.name);
					if (process != null && int.TryParse(limit.value, out int percent) && percent >= 0 && percent < 100)
						ObserveProcess(process).LimitPercent = percent;
				}
			}
			if (dumpSpecsNode != null)
			{
				foreach (ConfigNode.Value dumpValue in node.GetNode("dump_specs").values)
				{
					Process process = Profile.processes.Find(p => p.name == dumpValue.name);
					if (process == null || !int.TryParse(dumpValue.value, out int dumpIndex))
						continue;

					DumpSpecs.ActiveValve valve = new DumpSpecs.ActiveValve(process.dump)
					{
						ValveIndex = dumpIndex
					};

					dumpValves.Add(process, valve);
				}
			}

			scansat_id = new List<uint>();
			foreach (string s in node.GetValues("scansat_id"))
			{
				scansat_id.Add(Lib.Parse.ToUInt(s));
			}

			systemHeatLoops = new Dictionary<int, SystemHeatLoopCalibration>();
			ConfigNode systemHeatNode = node.GetNode("SystemHeatLoops");
			if (systemHeatNode != null)
			{
				foreach (ConfigNode.Value loopValue in systemHeatNode.values)
				{
					if (int.TryParse(loopValue.name, out int loopId)
						&& SystemHeatLoopCalibration.TryDeserialize(loopValue.value, out SystemHeatLoopCalibration calibration))
						systemHeatLoops[loopId] = calibration;
				}
			}

			ConfigNode partsNode = new ConfigNode();
			if (node.TryGetNode("parts", ref partsNode))
			{
				foreach (ConfigNode partDataNode in partsNode.nodes)
				{
					PartData partData;
					if (parts.TryGetValue(Lib.Parse.ToUInt(partDataNode.name), out partData))
						partData.Load(partDataNode);
				}
			}

			filesTransmitted = new List<File>();
			vesselSituations = new VesselSituations(this);
		}

		public void Save(ConfigNode node)
		{
			node.AddValue("msg_signal", msg_signal);
			node.AddValue("msg_belt", msg_belt);
			node.AddValue("cfg_ec", cfg_ec);
			node.AddValue("cfg_supply", cfg_supply);
			node.AddValue("cfg_signal", cfg_signal);
			node.AddValue("cfg_malfunction", cfg_malfunction);
			node.AddValue("cfg_storm", cfg_storm);
			node.AddValue("cfg_script", cfg_script);
			node.AddValue("cfg_highlights", cfg_highlights);
			node.AddValue("cfg_showlink", cfg_showlink);
			node.AddValue("cfg_show", cfg_show);

			node.AddValue("isGroundCtrl", isSerenityGroundController);

			node.AddValue("deviceTransmit", deviceTransmit);
			node.AddValue("commNetPowerDisabled", CommNetPowerDisabled);

			node.AddValue("solarPanelsAverageAnalyticExposure", solarPanelsAverageHighWarpExposure);
			node.AddValue("scienceTransmitted", scienceTransmitted);
			node.AddValue("dataTransmitted", DataTransmitted);
			node.AddValue("uiPinned", IsPinned);

			ValidateSpinComfortSnapshot();
			node.AddValue("spinSnapshotValid", spinSnapshotValid);
			node.AddValue("spinQualifyingCapacity", spinQualifyingCapacity);
			node.AddValue("spinSampleMinArtificialG", spinSampleMinArtificialG);
			node.AddValue("spinRpm", spinRpm);
			if (SpinComfort.IsFinite(SpinSeatGravity)) node.AddValue("spinSeatMeanGee", spinSeatMeanGee);

			node.AddValue("vesselSurfaceArea", vesselSurfaceArea);
			node.AddValue("vesselSolarCrossSection", vesselSolarCrossSection);
			node.AddValue("vesselBodyCrossSection", vesselBodyCrossSection);
			TryRefreshVesselBodyCrossSectionAvg();
			node.AddValue("vesselBodyCrossSectionOrbitAvg", vesselBodyCrossSectionOrbitAvg);
			node.AddValue("vesselEmissivity", vesselEmissivity);

			// Legacy single node (primary / first star) for older readers
			if (stormData == null)
				stormData = new StormData(null);
			if (Vessel != null
				&& (Lib.IsSun(Vessel.mainBody) || Lib.IsBarycenter(Vessel.mainBody))
				&& Storm.TryGetPrimaryStorm(Vessel, out StormData primaryStorm, out _))
				stormData = primaryStorm;
			else if (stormDataByStar != null)
			{
				foreach (StormData bd in stormDataByStar.Values)
				{
					stormData = bd;
					break;
				}
			}
			stormData.Save(node.AddNode("StormData"));

			if (stormDataByStar != null && stormDataByStar.Count > 0)
			{
				ConfigNode byStarSave = node.AddNode("StormDataByStar");
				foreach (KeyValuePair<string, StormData> kv in stormDataByStar)
					kv.Value.Save(byStarSave.AddNode(DB.To_safe_key(kv.Key)));
			}

			computer.Save(node.AddNode("computer"));

			var supplies_node = node.AddNode("supplies");
			foreach (var p in supplies)
			{
				p.Value.Save(supplies_node.AddNode(DB.To_safe_key(p.Key)));
			}

			var dump_node = node.AddNode("dump_specs");
			ConfigNode limitsNode = null;
			foreach (var entry in ProcessStates)
			{
				if (entry.Value.LimitPercent == 100) continue;
				if (limitsNode == null) limitsNode = node.AddNode("processLimits");
				limitsNode.AddValue(entry.Key.name, entry.Value.LimitPercent);
			}
			foreach (KeyValuePair<Process, DumpSpecs.ActiveValve> dumpSpec in dumpValves)
			{
				dump_node.AddValue(dumpSpec.Key.name, dumpSpec.Value.ValveIndex);
			}

			foreach (uint id in scansat_id)
			{
				node.AddValue("scansat_id", id.ToString());
			}

			if (systemHeatLoops != null && systemHeatLoops.Count > 0)
			{
				ConfigNode systemHeatNode = node.AddNode("SystemHeatLoops");
				foreach (KeyValuePair<int, SystemHeatLoopCalibration> loop in systemHeatLoops)
					systemHeatNode.AddValue(loop.Key.ToString(), loop.Value.Serialize());
			}

			EnvHabitatInfo.Save(node.AddNode("SunShielding"));

			ConfigNode partsNode = node.AddNode("parts");
			foreach (PartData partData in parts.Values)
			{
				// currently we only use partdata for drives, so optimize it a bit
				if (partData.Drive != null)
				{
					ConfigNode partNode = partsNode.AddNode(partData.FlightId.ToString());
					partData.Save(partNode);
				}
			}

			if (Vessel != null)
				Lib.LogDebug("VesselData saved for vessel " + Vessel.vesselName);
			else
				Lib.LogDebug("VesselData saved for vessel (Vessel is null)");

		}

		#endregion

		public SupplyData Supply(string name)
		{
			if (!supplies.ContainsKey(name))
			{
				supplies.Add(name, new SupplyData());
			}
			return supplies[name];
		}

		#region vessel state evaluation
		/// <summary>
		/// Refresh the persisted spin sample only when loaded physics is readable.
		/// Packed / unloaded vessels keep the last valid sample for background comfort.
		/// </summary>
		private void UpdateSpinComfortSnapshot(double elapsedSeconds)
		{
			if (Vessel == null)
				return;

			float requiredGee = PreferencesComfort.Instance.spinMinArtificialG;
			if (!SpinComfort.IsFinite(requiredGee) || requiredGee <= 0.0f)
			{
				InvalidateSpinComfortSnapshot();
				ResetSpinStability();
				return;
			}

			// qualifyingCapacity depends on the g threshold used during sampling.
			// An unloaded vessel can't be re-sampled, so discard stale results instead.
			if (spinSnapshotValid
				&& (!SpinComfort.IsFinite(spinSampleMinArtificialG)
					|| Math.Abs(spinSampleMinArtificialG - requiredGee) > 1e-6f))
			{
				InvalidateSpinComfortSnapshot();
				ResetSpinStability();
			}

			if (!Vessel.loaded || Vessel.packed)
			{
				// Keep the last accepted snapshot for background simulation, but require
				// a fresh two-second stability window the next time physics is unpacked.
				ResetSpinStability();
				return;
			}

			SpinComfort.Sample sample = SpinComfort.Evaluate(
				Vessel,
				requiredGee);
			if (!sample.available)
				return;

			if (!sample.coherent
				|| sample.qualifyingCapacity < 0
				|| !SpinComfort.IsFinite(sample.rpm)
				|| !SpinComfort.IsFinite(sample.axisWorld))
			{
				InvalidateSpinComfortSnapshot();
				ResetSpinStability();
				return;
			}

			spinQualifyingCapacity = sample.qualifyingCapacity;
			spinSampleMinArtificialG = requiredGee;
			spinRpm = sample.rpm;
			spinSeatMeanGee = sample.seatMeanGee;

			// A stationary / non-crewable vessel has a valid negative sample and needs no axis check.
			if (!sample.hasCrewableParts || sample.rpm <= double.Epsilon)
			{
				spinSnapshotValid = true;
				ResetSpinStability();
				return;
			}

			double stabilityStep = Lib.Clamp(elapsedSeconds, 0.0, 0.25);
			if (!spinStabilityInitialized)
			{
				spinStabilityInitialized = true;
				spinPreviousAxis = sample.axisWorld;
				spinPreviousRpm = sample.rpm;
				spinStableSeconds = 0.0;
				spinSnapshotValid = false;
				return;
			}

			double axisDelta = Vector3.Angle(spinPreviousAxis, sample.axisWorld);
			double rpmDelta = Math.Abs(sample.rpm - spinPreviousRpm);
			double allowedAxisDelta = SpinComfort.MaxStableAxisRateDegrees * stabilityStep;
			double allowedRpmDelta = Math.Max(
				SpinComfort.MaxStableAbsoluteRpmRate,
				spinPreviousRpm * SpinComfort.MaxStableRelativeRpmRate) * stabilityStep;

			if (axisDelta <= allowedAxisDelta && rpmDelta <= allowedRpmDelta)
				spinStableSeconds += stabilityStep;
			else
				spinStableSeconds = 0.0;

			spinPreviousAxis = sample.axisWorld;
			spinPreviousRpm = sample.rpm;
			spinSnapshotValid = spinStableSeconds >= SpinComfort.RequiredStableSeconds;
		}

		private void ValidateSpinComfortSnapshot()
		{
			if (!SpinComfort.IsFinite(spinSeatMeanGee) || spinSeatMeanGee < 0.0) spinSeatMeanGee = double.NaN;
			if (spinQualifyingCapacity < 0
				|| !SpinComfort.IsFinite(spinRpm)
				|| spinRpm < 0.0
				|| (spinSnapshotValid
					&& (!SpinComfort.IsFinite(spinSampleMinArtificialG)
						|| spinSampleMinArtificialG <= 0.0f)))
			{
				InvalidateSpinComfortSnapshot();
			}
		}

		private void InvalidateSpinComfortSnapshot()
		{
			spinSnapshotValid = false;
			spinQualifyingCapacity = 0;
			spinSampleMinArtificialG = 0.0f;
			spinRpm = 0.0;
			spinSeatMeanGee = double.NaN;
		}

		private void ResetSpinStability()
		{
			spinStabilityInitialized = false;
			spinPreviousAxis = Vector3.zero;
			spinPreviousRpm = 0.0;
			spinStableSeconds = 0.0;
		}

		private void EvaluateStatus(double elapsedSeconds)
		{
			Profiler.BeginSample("EvaluateStatus");
			// determine if there is enough EC for a powered state
			powered = Lib.IsPowered(Vessel);

			// calculate crew info for the vessel
			crewCount = Lib.CrewCount(Vessel);
			crewCapacity = Lib.CrewCapacity(Vessel);

			// malfunction stuff
			if (Features.Reliability)
			{
				Profiler.BeginSample("Reliability");
				Reliability.GetVesselState(Vessel, out malfunction, out critical);
				Profiler.EndSample();
			}
			else
			{
				malfunction = false;
				critical = false;
			}

			// communications info
			CommHandler.UpdateConnection(connection);

			// habitat data
			Profiler.BeginSample("habitatInfo");
			habitatInfo.Update(Vessel, this, elapsedSeconds);
			Profiler.EndSample();
			evas = (uint)(Settings.LifeSupportAtmoLoss > 0 ? (ResourceCache.GetResource(Vessel, "Nitrogen").Amount - 330) / Settings.LifeSupportAtmoLoss : 0);

			Profiler.BeginSample("SpinComfort");
			UpdateSpinComfortSnapshot(elapsedSeconds);
			int spinSeatsNeeded = SpinComfort.SeatsNeeded(
				(int)crewCount,
				PreferencesComfort.Instance.spinCrewCoverage);
			bool spinFirmGround = SpinComfort.Qualifies(
				spinSnapshotValid,
				spinQualifyingCapacity,
				(int)crewCount,
				spinRpm,
				PreferencesComfort.Instance.spinFirmGround,
				PreferencesComfort.Instance.spinCrewCoverage,
				PreferencesComfort.Instance.spinMaxRpm);
			Profiler.EndSample();

			Profiler.BeginSample("Comforts");
			comforts = new Comforts(
				Vessel,
				EnvLanded,
				spinFirmGround,
				spinSnapshotValid,
				spinQualifyingCapacity,
				spinSeatsNeeded,
				spinRpm,
				crewCount > 1,
				connection.linked && connection.rate > double.Epsilon);
			Profiler.EndSample();

			// data about greenhouses
			Profiler.BeginSample("Greenhouses");
			greenhouses = Greenhouse.Greenhouses(Vessel);
			Profiler.EndSample();

			Profiler.BeginSample("Drive.GetCapacity");
			Drive.GetCapacity(this, out drivesFreeSpace, out drivesCapacity);
			Profiler.EndSample();

			// Solar panel telemetry:
			// - loaded realtime: current multi-star actual/ideal power
			// - unloaded low-speed: current-position/current-orientation background result
			// - high-warp analytic: full-period averaged result
			bool hasDeployedPanels = HasDeployedSolarPanels();
			if (!hasDeployedPanels)
			{
				solarPanelsAverageLiveExposure = -1.0;
				solarPanelsAverageBackgroundExposure = -1.0;
				solarPanelsAverageHighWarpExposure = -1.0;
			}
			else
			{
				if (Vessel.loaded && !EnvIsAnalytic && solarPanelsLiveReportCount > 0)
					solarPanelsAverageLiveExposure = solarPanelsLiveMaxPower > double.Epsilon
						? Lib.Clamp(solarPanelsLiveActualPower / solarPanelsLiveMaxPower, 0.0, 1.0)
						: -1.0;
				else if (!(Vessel.loaded && !EnvIsAnalytic))
					solarPanelsAverageLiveExposure = -1.0;

				if (solarPanelsBackgroundReportCount > 0)
				{
					solarPanelsAverageBackgroundExposure = solarPanelsBackgroundMaxPower > double.Epsilon
						? Lib.Clamp(solarPanelsBackgroundActualPower / solarPanelsBackgroundMaxPower, 0.0, 1.0)
						: -1.0;
				}

				if (solarPanelsHighWarpReportCount > 0)
				{
					solarPanelsAverageHighWarpExposure = solarPanelsHighWarpMaxPower > double.Epsilon
						? Lib.Clamp(solarPanelsHighWarpActualPower / solarPanelsHighWarpMaxPower, 0.0, 1.0)
						: -1.0;
				}
			}

			solarPanelsBackgroundActualPower = 0.0;
			solarPanelsBackgroundMaxPower = 0.0;
			solarPanelsBackgroundReportCount = 0;
			solarPanelsHighWarpActualPower = 0.0;
			solarPanelsHighWarpMaxPower = 0.0;
			solarPanelsHighWarpReportCount = 0;
			solarPanelsLiveActualPower = 0.0;
			solarPanelsLiveMaxPower = 0.0;
			solarPanelsLiveReportCount = 0;

            Profiler.EndSample();
        }

		private bool HasDeployedSolarPanels()
		{
			if (Vessel.loaded)
			{
				foreach (SolarPanelFixer panel in PartModuleCache.GetModules<SolarPanelFixer>(Vessel))
				{
					if (panel.isEnabled && panel.nominalRate > 0.0 && SolarPanelFixer.IsDeployedState(panel.state))
						return true;
				}
				return false;
			}

			foreach (ProtoPartModuleSnapshot panel in ProtoPartModuleCache.GetModules(Vessel.protoVessel, "SolarPanelFixer"))
			{
				if (!Lib.Proto.GetBool(panel, "isEnabled") || Lib.Proto.GetDouble(panel, "nominalRate") <= 0.0)
					continue;

				SolarPanelFixer.PanelState state;
				if (Enum.TryParse(Lib.Proto.GetString(panel, "state"), out state) && SolarPanelFixer.IsDeployedState(state))
					return true;
			}
			return false;
		}
		#endregion

		#region environment evaluation
		/// <summary>
		/// Evaluation step length (in seconds) above which the environment is evaluated in analytic mode.
		/// Discrete evaluation stays accurate as long as a step only covers a small part of the
		/// sunlight cycle : the solar day when landed, the orbital period otherwise.
		/// </summary>
		private double GetAnalyticThreshold()
		{
			// minimum threshold, ~ 1/16 of a low Kerbin orbit (~ x6000 timewarp speed for loaded vessels)
			const double minThreshold = 120.0;
			// number of evaluation steps per sunlight cycle below which we switch to analytic mode
			const double minStepsPerCycle = 16.0;

			double cyclePeriod;
			if (Lib.Landed(Vessel))
			{
				// double.MaxValue for bodies tidally locked to their star
				cyclePeriod = Math.Abs(Vessel.mainBody.solarDayLength);
			}
			else
			{
				Orbit orbit = Vessel.orbitDriver?.orbit;
				if (orbit == null)
					return minThreshold;

				// escape trajectories are never in shadow for long
				if (orbit.eccentricity >= 1.0)
					return double.MaxValue;

				cyclePeriod = orbit.period;
			}

			if (double.IsNaN(cyclePeriod) || cyclePeriod <= 0.0)
				return minThreshold;

			return Math.Max(minThreshold, cyclePeriod / minStepsPerCycle);
		}

		private void EvaluateEnvironment(double elapsedSeconds)
		{
			Profiler.BeginSample("EvaluateEnvironment");
			bool newAnalytic = elapsedSeconds > GetAnalyticThreshold();
			if (newAnalytic != isAnalytic)
			{
				// Do not display a value computed with the other mode's semantics while
				// waiting for SolarPanelFixer to report the first result in this mode.
				if (newAnalytic)
					solarPanelsAverageHighWarpExposure = -1.0;
				else
					solarPanelsAverageBackgroundExposure = -1.0;
			}
			isAnalytic = newAnalytic;

			// get vessel position
			Vector3d position = Lib.VesselPosition(Vessel);

			// this should never happen again
			if (Vector3d.Distance(position, Vessel.mainBody.position) < 1.0)
			{
				throw new Exception("Shit hit the fan for vessel " + Vessel.vesselName);
			}

			// situation
			underwater = Sim.Underwater(Vessel);
			breathable = Sim.Breathable(Vessel, EnvUnderwater);
			landed = Lib.Landed(Vessel);
			
			inAtmosphere = Vessel.mainBody.atmosphere && Vessel.altitude < Vessel.mainBody.atmosphereDepth;
			zeroG = !EnvLanded && !inAtmosphere;

			Profiler.BeginSample("GetLargeBodies");
			visibleBodies = Sim.GetLargeBodies(position);
			Profiler.EndSample();

			// get solar info (with multiple stars / Kopernicus support)
			// get the 'visibleBodies' and 'sunsInfo' lists, the 'mainSun', 'solarFluxTotal' variables.
			// require the situation variables to be evaluated first
			Profiler.BeginSample("Sunlight");
			SunInfo.UpdateSunsInfo(this, position, elapsedSeconds);
			Profiler.EndSample();
			sunBodyAngle = Sim.SunBodyAngle(Vessel, position, mainSun.SunData.body);

			// temperature at vessel position
			Profiler.BeginSample("Temperature");
			envTemperature = Sim.Temperature(Vessel, position, solarFluxTotal, out albedoFlux, out bodyFlux, out totalFlux);

			// update thermal geometry cache whenever loaded — occlusion multipliers and drag cube
			// projections are purely geometric and kept current by KSP regardless of sunlight state
			if (Vessel.loaded)
			{
				// nadir direction: vessel → body center
				Vector3d bodyDir = (Vessel.mainBody.position - position).normalized;
				double newArea, newSolarCS, newBodyCS, newEmissivity;
				if (Sim.UpdateVesselThermalCache(Vessel, mainSun.Direction, bodyDir,
					out newArea, out newSolarCS, out newBodyCS, out newEmissivity))
				{
					vesselSurfaceArea = newArea;
					vesselSolarCrossSection = newSolarCS;
					vesselBodyCrossSection = newBodyCS;
					vesselEmissivity = newEmissivity;
				}
			}

			// compute geometry-corrected temperature if we have cached data, otherwise fall back.
			// Use KSP's GetAtmoThermalStats for body/albedo irradiance: instantaneous, position-correct
			// for eccentric orbits, and consistent with what KSP's thermal panel reports.
			double effectiveBodyCS = (Vessel.loaded || vesselBodyCrossSectionOrbitAvg < 0.0 || landed)
				? vesselBodyCrossSection
				: vesselBodyCrossSectionOrbitAvg;
			if (vesselSurfaceArea > 0.0 && vesselSolarCrossSection >= 0.0 && effectiveBodyCS >= 0.0)
			{
				double instBodyFlux, instAlbedoFlux;
				Sim.InstantBodyAlbedoFlux(Vessel.mainBody, mainSun.SunData.body,
					position, mainSun.Direction, Vessel.altitude,
					out instBodyFlux, out instAlbedoFlux);
				vesselTemperature = Sim.TemperatureWithGeometry(
					Vessel, solarFluxTotal, instAlbedoFlux, instBodyFlux,
					vesselSolarCrossSection, effectiveBodyCS, vesselSurfaceArea, vesselEmissivity,
					out absorbedSolarFlux, out absorbedAlbedoFlux, out absorbedBodyFlux, out absorbedTotalFlux);
			}
			else
			{
				vesselTemperature = envTemperature;
				absorbedSolarFlux = absorbedAlbedoFlux = absorbedBodyFlux = absorbedTotalFlux = 0.0;
			}

			envSurvivalTempDiff = Sim.TempDiff(envTemperature, Vessel.mainBody, EnvLanded);
			vesselSurvivalTempDiff = Sim.TempDiff(vesselTemperature, Vessel.mainBody, EnvLanded);
			Profiler.EndSample();

			// radiation
			Profiler.BeginSample("Radiation");
			gammaTransparency = Sim.GammaTransparency(Vessel.mainBody, Vessel.altitude);

			bool new_innerBelt, new_outerBelt, new_magnetosphere;
			radiation = Radiation.Compute(Vessel, position, EnvGammaTransparency, mainSun.SunlightFactor, out blackout,
				out new_magnetosphere, out new_innerBelt, out new_outerBelt, out interstellar, out shieldedRadiation, out RadiationSources);

			if (new_innerBelt != innerBelt || new_outerBelt != outerBelt || new_magnetosphere != magnetosphere)
			{
				innerBelt = new_innerBelt;
				outerBelt = new_outerBelt;
				magnetosphere = new_magnetosphere;
				if(Evaluated) API.OnRadiationFieldChanged.Notify(Vessel, innerBelt, outerBelt, magnetosphere);
			}
			Profiler.EndSample();

			Profiler.BeginSample("StormsNstuff");
			thermosphere = Sim.InsideThermosphere(Vessel);
			exosphere = Sim.InsideExosphere(Vessel);
			inStorm = Storm.InProgress(Vessel);
			stormRadiation = inStorm ? Storm.RadiationStrength(Vessel, this) : 0.0;

			vesselSituations.Update();

			// other stuff
			gravioli = Sim.Graviolis(Vessel);
			Profiler.EndSample();
			Profiler.EndSample();
		}

		private void TryRefreshVesselBodyCrossSectionAvg()
		{
			if (Vessel != null && Vessel.loaded && !Vessel.Landed && !Vessel.Splashed)
			{
				Vector3d pos = Vessel.CoMD;
				Vector3d orbitNormal = Vector3d.Cross(pos - (Vector3d)Vessel.mainBody.position, Vessel.obt_velocity).normalized;
				double orbitAvg = Sim.ComputeOrbitAvgBodyCrossSection(Vessel, orbitNormal);
				if (orbitAvg >= 0.0) vesselBodyCrossSectionOrbitAvg = orbitAvg;
			}
		}

		#endregion
	}
} // KERBALISM
