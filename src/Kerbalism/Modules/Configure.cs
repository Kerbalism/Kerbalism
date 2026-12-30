using System;
using System.Collections.Generic;
using UnityEngine;
using KSP.Localization;


namespace KERBALISM
{


	/// <summary>
	/// Modules can implement this interface in case they need to do something
	/// when enabled/disabled by Configure. This is the case, for example, for
	/// all those modules that add resources dynamically (like Process or Habitat).
	/// </summary>
	public interface IConfigurable
	{
		// configure the module
		void Configure(bool enable, int multiplier);

		// called only if the module is part of a configure setup, and only on the prefab
		// see Kerbalism.
		void ModuleIsConfigured();
	}


	public class Configure : PartModule, IPartCostModifier, IPartMassModifier, IModuleInfo, ISpecifics, IConfigurable
	{
		const string COLOR_SAME_MODULE = "#ff5555";
		const string COLOR_SAME_VESSEL = "#ffcc55";

		// config
		[KSPField] public string title = string.Empty;           // short description (may be a #loc key; display via Localizer.Format)
		[KSPField] public string configureId = string.Empty;     // stable MM-safe id (no #); use HAS[#configureId[...]] instead of HAS[#title[#loc]]
		[KSPField] public string data = string.Empty;            // store setups as serialized data
		[KSPField] public uint slots = 1;                        // how many setups can be selected
		[KSPField] public string reconfigure = string.Empty;     // true if it can be reconfigured in flight
		[KSPField] public bool symmetric = false;                // true if all setups in the same symmetry group should be the same

		// persistence
		[KSPField(isPersistant = true)] public string cfg;        // selected setups names
		[KSPField(isPersistant = true)] public string prev_cfg;   // previously selected setups names

		// data
		// - selected and prev_selected are public so that the auto-magical
		//   part copy/symmetry serialization can see them
		List<ConfigureSetup> setups;                              // all setups
		List<ConfigureSetup> unlocked;                            // unlocked setups
		public List<string> selected;                             // selected setups names
		public List<string> prev_selected;                        // previously selected setups names
		double extra_cost;                                        // extra cost for selected setups, including resources
		double extra_mass;                                        // extra mass for selected setups, excluding resources
		bool initialized;                                         // keep track of first configuration
		CrewSpecs reconfigure_cs;                                 // in-flight reconfiguration crew specs
		Dictionary<int, int> changes;                             // store 'deferred' changes to avoid problems with unity gui
		HashSet<int> expanded_slots;                              // per-slot dropdown expansion state
		bool filters_open;                                        // dropdown filter: section expanded
		HashSet<object>[] option_filters = NewFilters();          // dropdown filter: ids of the active tags, per group
		Dictionary<ConfigureSetup, SetupTags> setup_tags = new Dictionary<ConfigureSetup, SetupTags>(); // dropdown filter: tags of each setup
		List<FilterTag>[] filter_tags;                            // dropdown filter: tags to show, per group
		List<ConfigureSetup> filter_tags_source;                  // dropdown filter: unlocked setups that filter_tags was built from
		HashSet<string> vessel_experiment_ids;                    // experiment ids selected by other Configure modules

		// used to avoid infinite recursion when dealing with symmetry group
		static bool avoid_inf_recursion;


		public override void OnStart(StartState state)
		{
			// don't break tutorial scenarios
			if (Lib.DisableScenario(this)) return;

			// parse all setups from string data
			var archive = new ReadArchive(data);
			int count;
			archive.Load(out count);
			setups = new List<ConfigureSetup>(count);
			while (count-- > 0) setups.Add(new ConfigureSetup(archive));

			// parse configuration from string data
			// - we avoid corner case when cfg was never set up (because craft was never in VAB)
			selected = new List<string>();
			if (!string.IsNullOrEmpty(cfg))
			{
				archive = new ReadArchive(cfg);
				archive.Load(out count);
				while (count-- > 0) { string s; archive.Load(out s); selected.Add(s); }
			}

			// parse previous configuration from string data
			// - we avoid corner case when prev_cfg was never set up (because craft was never in VAB)
			prev_selected = new List<string>();
			if (!string.IsNullOrEmpty(prev_cfg))
			{
				archive = new ReadArchive(prev_cfg);
				archive.Load(out count);
				while (count-- > 0) { string s; archive.Load(out s); prev_selected.Add(s); }
			}

			// default title to part name
			if (title.Length == 0) title = Lib.PartName(part);

			// parse crew specs
			reconfigure_cs = new CrewSpecs(reconfigure);

			// set toggle window button label
			Events["ToggleWindow"].guiName = Lib.BuildString(Local.Module_Configure, " <b>", Localizer.Format(title), "</b>");//"Configure"

			// only show toggle in flight if this is reconfigurable
			Events["ToggleWindow"].active = Lib.IsEditor() || reconfigure_cs;

			// store configuration changes
			changes = new Dictionary<int, int>();
			expanded_slots = new HashSet<int>();
			vessel_experiment_ids = new HashSet<string>();
		}


		public override void OnLoad(ConfigNode node)
		{
			// setups data from structured config node is only available at part compilation
			// for this reason, we parse it and then re-serialize it as a string
			if (HighLogic.LoadedScene == GameScenes.LOADING)
			{
				// ----------------------------------------------
				// - YES ITS UGLY BUT DON'T TOUCH OR IT GO BOOM -
				// ----------------------------------------------

				// parse all setups from config node and generate details
				setups = new List<ConfigureSetup>();
				foreach (var setup_node in node.GetNodes("SETUP"))
				{
					setups.Add(new ConfigureSetup(setup_node, this));
				}

				// serialize the setups to string data
				var archive = new WriteArchive();
				archive.Save(setups.Count);
				foreach (var setup in setups) setup.Save(archive);
				data = archive.Serialize();

				// serialize empty configuration to string data
				archive = new WriteArchive();
				archive.Save(0);
				cfg = archive.Serialize();

				// serialize empty previous configuration to string data
				archive = new WriteArchive();
				archive.Save(0);
				prev_cfg = archive.Serialize();
			}
		}

		void IConfigurable.Configure(bool enable, int multiplier)
		{
			enabled = enable;
			isEnabled = enable;
			// note that we ignore the multiplier here.
			// this mean configure modules themselves configured by a configure module
			// can't handle multiple slots having the same setup. Supporting this would
			// require a complete refactor of how things are handled.
			DoConfigure();
		}

		void IConfigurable.ModuleIsConfigured() { }

		public List<ConfigureSetup> GetUnlockedSetups()
		{
			List<ConfigureSetup> unlockedSetups = new List<ConfigureSetup>();
			foreach (ConfigureSetup setup in setups)
			{
				// if unlocked
				if (IsUnlocked(setup))
				{
					// unlock
					unlockedSetups.Add(setup);
				}
			}
			return unlockedSetups;
		}

		public static bool IsUnlocked(ConfigureSetup setup)
		{
			return setup.tech.Length == 0 || Lib.HasTech(setup.tech);
		}

		/// <summary>
		/// Checks that no selected setup requires a technology that hasn't been researched yet.
		/// Such selections can come from craft files made in another save.
		/// Called from RP-1 through reflection before a vessel is integrated.
		/// RP-1 looks the method up by name and exact signature, so don't rename it or change its parameters.
		/// </summary>
		/// <param name="validationError">description of the problem, null if validation passed</param>
		/// <param name="canBeResolved">always false, the setups have to be changed by the player</param>
		/// <param name="costToResolve">always 0</param>
		/// <param name="techToResolve">id of a technology required by one of the locked setups</param>
		/// <returns>true if all selected setups are unlocked</returns>
		public bool Validate(out string validationError, out bool canBeResolved, out float costToResolve, out string techToResolve)
		{
			validationError = null;
			canBeResolved = false;
			costToResolve = 0f;
			techToResolve = null;

			if (setups == null || selected == null || !enabled)
				return true;

			List<string> lockedSetupTitles = null;
			foreach (ConfigureSetup setup in setups)
			{
				if (!selected.Contains(setup.name) || IsUnlocked(setup))
					continue;

				if (lockedSetupTitles == null)
					lockedSetupTitles = new List<string>();

				lockedSetupTitles.Add(Lib.BuildString(Localizer.Format(setup.title), " (", TechTitle(setup.tech), ")"));
				if (techToResolve == null)
					techToResolve = setup.tech;
			}

			if (lockedSetupTitles == null)
				return true;

			validationError = Local.Module_Configure_lockedSetups.Format(string.Join(", ", lockedSetupTitles.ToArray()));
			return false;
		}

		/// <summary>
		/// Get the display name of a technology.
		/// Non-stock technologies may return empty titles, in which case the tech id is used.
		/// </summary>
		public static string TechTitle(string tech_id)
		{
			// this works in KSP 1.6
			string tech_title = Localizer.Format(ResearchAndDevelopment.GetTechnologyTitle(tech_id));
			tech_title = !string.IsNullOrEmpty(tech_title) ? tech_title : tech_id;

			// this seems to have worked for KSP < 1.6
			if (tech_title.StartsWith("#", StringComparison.Ordinal))
				tech_title = Localizer.Format(ResearchAndDevelopment.GetTechnologyTitle(tech_id.ToLower()));

			// safeguard agains having #autoloc_1234 texts in the UI
			if (tech_title.StartsWith("#", StringComparison.Ordinal)) tech_title = tech_id;

			return tech_title;
		}

		public List<IConfigurable> GetIConfigurableModules()
		{
			List<IConfigurable> modules = new List<IConfigurable>();
			foreach (ConfigureSetup setup in setups)
			{
				foreach (ConfigureModule cm in setup.modules)
				{
					// try to find the module
					PartModule m = Find_module(cm);

					if (m != null && m is IConfigurable configurable_module)
						modules.Add(configurable_module);
				}
			}
			return modules;
		}

		public void DoConfigure()
		{
			// shortcut to resource library
			var reslib = PartResourceLibrary.Instance.resourceDefinitions;

			// reset extra cost and mass
			extra_cost = 0.0;
			extra_mass = 0.0;

			// find modules unlocked by tech
			unlocked = GetUnlockedSetups();

			// make sure configuration include all available slots
			// this also create default configuration
			// - we do it only in the editor
			// - we avoid corner case when cfg was never set up (because craft was never in VAB)
			if (Lib.IsEditor() || selected.Count == 0)
			{
				while (selected.Count < Math.Min(slots, (uint)unlocked.Count))
				{
					selected.Add(unlocked.Find(k => selected.IndexOf(k.name) == -1).name);
				}
			}

			// for each setup
			foreach (ConfigureSetup setup in setups)
			{
				// detect if the setup is selected in multiple slots
				int count = (selected.FindAll(x => x == setup.name)).Count;

				// detect if the setup is selected
				bool active = count > 0;
				active &= enabled;

				// fix issue #949 : re-detect if setup is allowed due to tech restrictions
				active &= IsUnlocked(setup);

				// detect if the setup was previously selected in multiple slots
				int prev_count = (prev_selected.FindAll(x => x == setup.name)).Count;

				// detect if the setup was previously selected
				bool prev_active = prev_count > 0;

				// for each module specification in the setup
				foreach (ConfigureModule cm in setup.modules)
				{
					// try to find the module
					PartModule m = Find_module(cm);

					// if the module exist
					if (m != null)
					{
						// enable/disable the module
						m.isEnabled = active;
						m.enabled = active;

						// call configure/deconfigure functions on module if available
						if (m is IConfigurable configurable_module)
							configurable_module.Configure(active, count);
					}
				}

				// for each resource specification in the setup
				foreach (ConfigureResource cr in setup.resources)
				{
					// ignore non-existing resources
					if (!reslib.Contains(cr.name)) continue;

					// get resource unit cost
					double unit_cost = reslib[cr.name].unitCost;

					// parse resource amount and capacity
					double amount = Lib.Parse.ToDouble(cr.amount);
					double capacity = Lib.Parse.ToDouble(cr.maxAmount);

					// add/remove resource
					if ((prev_active != (active && capacity > 0.0)) || (reconfigure_cs && initialized) || (count != prev_count))
					{
						// if previously selected
						if (prev_active)
						{
							// if this is a visible+tweakeable resource and symmetric = false, clear the symmetry setup
							RemoveSymmetryOnVisibleResourceSwitch(cr.name);

							// remove the resources
							prev_count = prev_count == 0 ? 1 : prev_count;
							Lib.RemoveResource(part, cr.name, 0.0, capacity * prev_count);
						}

						// if selected
						if (active && capacity > 0.0)
						{
							// if this is a visible+tweakeable resource and symmetric = false, clear the symmetry setup
							RemoveSymmetryOnVisibleResourceSwitch(cr.name);

							// add the resources
							// - in flight, do not add amount
							Lib.AddResource(part, cr.name, Lib.IsFlight() ? 0.0 : amount * count, capacity * count, true);
						}
					}

					// add resource cost
					if (active) extra_cost += amount * unit_cost * count;
				}

				// add setup extra cost and mass
				if (active)
				{
					extra_cost += setup.cost * count;
					extra_mass += setup.mass * count;
				}
			}

			// remember previously selected setups
			prev_selected.Clear();
			foreach (string s in selected) prev_selected.Add(s);

			// save configuration
			WriteArchive archive = new WriteArchive();
			archive.Save(selected.Count);
			foreach (string s in selected) archive.Save(s);
			cfg = archive.Serialize();

			// save previous configuration
			archive = new WriteArchive();
			archive.Save(prev_selected.Count);
			foreach (string s in prev_selected) archive.Save(s);
			prev_cfg = archive.Serialize();

			// in the editor
			if (Lib.IsEditor())
			{
				// for each part in the symmetry group (avoid infinite recursion)
				if (!avoid_inf_recursion && symmetric)
				{
					avoid_inf_recursion = true;
					foreach (Part p in part.symmetryCounterparts)
					{
						// get the Configure module
						Configure c = null;
						foreach (Configure k in p.FindModulesImplementingReadOnly<Configure>())
						{
							if (k.title == title)
							{
								c = k;
								break;
							}
						}

						// both modules will share configuration
						c.selected = selected;

						// re-configure the other module
						c.DoConfigure();
					}
					avoid_inf_recursion = false;
				}
			}

			// refresh this part ui
			MonoUtilities.RefreshContextWindows(part);

			// refresh VAB ui
			if (Lib.IsEditor()) GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);

			Callbacks.onConfigure.Fire(part, this);

			// this was configured at least once
			initialized = true;
		}

		/// <summary>if this is a visible+tweakeable resource and symmetric = false, clear the symmetry setup</summary>
		// This is needed because stock expect the same resources on symmetry counterparts, to synchronize the amounts when it's PAW-tweaked
		// TODO : Remove the whole symmetric thing when we drop support for KSP versions lower than 1.7
		// Since 1.7.2, there is an advanced PAW option to remove symmetry from parts. Once we drop support for older versions, the player will
		// always have the option to break symmetry if it doesn't want the same setup in symmetric parts.
		// See https://github.com/Kerbalism/Kerbalism/issues/457
		private void RemoveSymmetryOnVisibleResourceSwitch(string resName)
		{
			// only :
			// - in the editor
		    // - if we don't propagate the configure setup to symmetry counterparts
			// - if there are symmetry counterparts
			if (!Lib.IsEditor() || symmetric || part.symmetryCounterparts.Count == 0) return;

			// only if the resource is visible/tweakeable
			PartResourceDefinition res = PartResourceLibrary.Instance.GetDefinition(resName);
			if (!res.isVisible && !res.isTweakable) return;

			Lib.EditorClearSymmetry(part);
			Message.Post(Local.RemoveSymmetry_msg.Format(part.partInfo.title, res.displayName));//Lib.BuildString("Symmetry on <<1>>\nhas been removed because of switching the <<2>> capacity.")
		}

		void OnGUI()
		{
			// if never configured
			if (!initialized)
			{
				// configure the first time
				// note: done here, instead of OnStart, so that we are guaranteed to configure()
				// after the eventual configure(true) that some modules may call in their OnStart
				DoConfigure();
			}

			// if this is the last gui event
			if (Event.current.type == EventType.Repaint)
			{
				// apply changes
				foreach (var p in changes)
				{
					// change setup
					selected[p.Key] = unlocked[p.Value].name;

					// reconfigure
					DoConfigure();
				}
				changes.Clear();
			}
		}

		[KSPEvent(guiActive = true, guiActiveUnfocused = true, guiActiveEditor = true, guiName = "_", active = false, groupName = "Configuration", groupDisplayName = "#KERBALISM_Group_Configuration")]//Configuration
		public void ToggleWindow()
		{
			// in flight
			if (Lib.IsFlight())
			{
				Vessel v = FlightGlobals.ActiveVessel;
				if (v == null) return;

				// check trait
				if (!reconfigure_cs.Check(v))
				{
					Message.Post(Local.Configure_noconfigure, reconfigure_cs.Warning());
					return;
				}

				// warn the user about potential resource loss
				if (Resource_loss())
				{
					Message.Post(Severity.warning, Local.Configure_dumpexcess);
				}
			}

			// toggle the window
			if (UI.window.IsCurrentRefreshTarget(Window_body))
				UI.window.Close();
			else
			{
				filters_open = false;
				ClearFilters();
				UI.Open(Window_body);
			}
		}


		bool Resource_loss()
		{
			// detect if any of the setup deal with resources
			// - we are ignoring resources that configured modules may generate on-the-fly
			//   this is okay for our current IConfigurable modules (habitat, process controller, harvester)
			//   however this will not be okay for something like a Container module, for example
			//   if the need arise, add a function bool change_resources() to the IConfigurable interface
			foreach (ConfigureSetup setup in setups)
			{
				foreach (ConfigureResource res in setup.resources)
				{
					if (Lib.Amount(part, res.name, true) > double.Epsilon) return true;
				}
			}
			return false;
		}


		// part tooltip
		public override string GetInfo()
		{
			return Specs().Info();
		}


		// specifics support
		public Specifics Specs()
		{
			Specifics specs = new Specifics();
			specs.Add(Local.Module_Configure_Slots, slots.ToString());//"Slots"
			specs.Add(Local.Module_Configure_Reconfigure, new CrewSpecs(reconfigure).Info());//"Reconfigure"
			specs.Add(string.Empty);
			specs.Add(Local.Module_Configure_Setups);//"Setups:"

			// organize setups by tech required, and add the ones without tech
			Dictionary<string, List<string>> org = new Dictionary<string, List<string>>();
			foreach (ConfigureSetup setup in setups)
			{
				if (setup.tech.Length > 0)
				{
					if (!org.ContainsKey(setup.tech)) org.Add(setup.tech, new List<string>());
					org[setup.tech].Add(Localizer.Format(setup.title));
				}
				else
				{
					specs.Add(Lib.BuildString("• <b>", Localizer.Format(setup.title), "</b>"));
				}
			}

			// add setups grouped by tech
			foreach (var pair in org)
			{
				// shortcuts
				string tech_id = pair.Key;
				List<string> setup_titles = pair.Value;

				string tech_title = TechTitle(tech_id);

				// add tech name
				//specs.Add(string.Empty);
				//specs.Add(Lib.BuildString("<color=#00ffff>", tech_title, ":</color>"));

				// add setup titles
				// Keep title and tech as separate entries: Specs() is also reused as
				// nested Configure details, which Panel renders as fixed-height rows.
				foreach (string setup_title in setup_titles)
				{
					specs.Add(Lib.BuildString("• <b>", setup_title, "</b>"));
					specs.Add(Lib.BuildString("   ", Local.Module_Configure_techAt.Format(Lib.Color(tech_title, Lib.Kolor.Science))));
				}
			}

			return specs;
		}


		public PartModule Find_module(ConfigureModule cm)
		{
			// for each module in the part
			int index = 0;
			foreach (PartModule m in part.Modules)
			{
				// if the module type match
				if (m.moduleName == cm.type)
				{
					// if the module field is not specified
					if (cm.id_field.Length == 0)
					{
						// search it by index
						if (index == cm.id_index) return m;
					}
					// if the module field match
					else
					{
						// get identifier
						string id = Lib.ReflectionValue<string>(m, cm.id_field);

						// if the identifier match
						if (id == cm.id_value)
						{
							// found it
							return m;
						}
					}
					++index;
				}
			}

			// not found
			return null;
		}

		// to be called as window refresh function
		void Window_body(Panel p)
		{
			// outside the editor
			if (!Lib.IsEditor())
			{
				// if part doesn't exist anymore
				if (part.flightID == 0 || FlightGlobals.FindPartByID(part.flightID) == null) return;
			}
			// inside the editor
			else
			{
				// if the part doesn't exist anymore (eg: removed, user hit undo)
				if (GetInstanceID() == 0) return;
			}

			vessel_experiment_ids = CollectVesselExperimentIds();

			int expandedSlot = -1;
			foreach (int slot in expanded_slots)
			{
				expandedSlot = slot;
				break;
			}

			// for each selected setup
			for (int selected_i = 0; selected_i < selected.Count; ++selected_i)
			{
				// While choosing an option, temporarily hide every other slot. Mixing
				// collapsed slot details into the same scroll view makes the dropdown
				// ambiguous and can leave its pinned title detached from its entries.
				if (expandedSlot >= 0 && selected_i != expandedSlot) continue;

				// find index in unlocked setups
				int setup_i = unlocked.FindIndex(k => k.name == selected[selected_i]);
				if (setup_i >= 0)
				{
					Render_panel(p, unlocked[setup_i], selected_i, setup_i);
					continue;
				}

				// a setup that requires unresearched tech can be selected when loading a craft made in another save,
				// render it too so that it can be swapped for an unlocked one
				ConfigureSetup lockedSetup = setups.Find(k => k.name == selected[selected_i]);
				if (lockedSetup != null)
					Render_panel(p, lockedSetup, selected_i, -1);
			}

			// only while choosing a setup
			if (expandedSlot >= 0)
				Render_filters(p);

			// set metadata
			p.Title(Lib.BuildString(Local.Module_Configure , " " , "<color=#cccccc>", Lib.Ellipsis(Localizer.Format(title), Styles.ScaleStringLength(40)), "</color>"));//Configure
			p.Width(Styles.ScaleWidthFloat(300.0f));
			// Grow to show every configure option (including "None") when possible;
			// only use a vertical scrollbar if the full panel exceeds screen height.
			p.ScrollOnlyOnOverflow();
		}

		/// <param name="setup_i">index of the setup in the unlocked setups, -1 if the setup is locked</param>
		void Render_panel(Panel p, ConfigureSetup setup, int selected_i, int setup_i)
		{
			// generate details, just once
			// note: details were once elegantly serialized among all the other setup data,
			//       see comment inside generate_details() to understand why this was necessary instead
			setup.Generate_details(this);

			bool isLocked = setup_i < 0;
			// a locked setup can always be swapped for any unlocked one
			bool canReconfigure = isLocked ? unlocked.Count > 0 : unlocked.Count > selected.Count;
			bool isExpanded = canReconfigure && expanded_slots.Contains(selected_i);
			string setupTitle = Localizer.Format(setup.title);
			string setupDesc = isLocked
				? Lib.Color(Local.Module_Configure_requires.Format(TechTitle(setup.tech)), Lib.Kolor.Orange)
				: Localizer.Format(setup.desc);
			string titleColor = isLocked ? Lib.KolorToHex(Lib.Kolor.Orange) : SetupHighlightColor(setup, selected_i);
			string titleText = Lib.Ellipsis(setupTitle, Styles.ScaleStringLength(70));
			if (titleColor != null)
			{
				titleText = Lib.BuildString("<color=", titleColor, ">", titleText, "</color>");
			}
			if (canReconfigure)
			{
				titleText = Lib.BuildString(titleText, isExpanded ? "  ▲" : "  ▼");
			}

			int capturedSlot = selected_i;
			// Keep the same non-pinned flow as the collapsed details view so Height()
			// agrees with layout (avoids bottom-row flicker while dragging).
			p.AddSection(
				titleText,
				isExpanded ? string.Empty : setupDesc,
				click: canReconfigure ? (Action)(() => Toggle_expansion(capturedSlot)) : null);

			if (isExpanded)
			{
				int canonicalNoneIndex = unlocked.FindIndex(k => k.name == "None");
				if (canonicalNoneIndex < 0)
					canonicalNoneIndex = unlocked.FindIndex(k => IsNoneName(k.name));

				for (int i = 0; i < unlocked.Count; ++i)
				{
					ConfigureSetup option = unlocked[i];
					bool isCurrent = i == setup_i;
					if (!isCurrent && IsNoneName(option.name) && i != canonicalNoneIndex) continue;
					if (!isCurrent && !IsNoneName(option.name) && !MatchesFilters(option, option_filters)) continue;

					int capturedIndex = i;
					string optionTitle = Lib.Ellipsis(Localizer.Format(option.title), Styles.ScaleStringLength(60));
					string optionColor = isCurrent ? null : SetupHighlightColor(option, capturedSlot);
					if (optionColor != null)
						optionTitle = Lib.BuildString("<color=", optionColor, ">", optionTitle, "</color>");
					if (isCurrent)
						optionTitle = Lib.BuildString("<b>", optionTitle, "</b>");

					p.AddSelectableContent(
						optionTitle,
						isCurrent ? "✓" : string.Empty,
						Localizer.Format(option.desc),
						() => Select_setup(capturedSlot, capturedIndex));
				}
			}
			else
			{
				foreach (var det in setup.details)
				p.AddContent(det.label, det.value);
			}
		}

		#region dropdown filters

		// filter groups. Tags are OR'ed inside a group, groups are AND'ed together.
		const int FILTER_CREW = 0;
		const int FILTER_SITUATION = 1;
		const int FILTER_BIOME = 2;
		const int FILTER_BODY = 3;
		const int FILTER_REQUIRE = 4;
		const int FILTER_COUNT = 5;

		// Tags are matched by typed id, never by label : different tags can share the same localized label.
		// - crew      : CrewTag
		// - situation : ScienceSituation or VirtualBiome
		// - biome     : BiomeTag
		// - body      : AnyBodyTag or ExperimentInfo.BodyConditions.BodyCondition
		// - require   : ExperimentRequirements.Require
		enum CrewTag { Required, NotRequired }
		enum BiomeTag { Specific, Global }
		enum AnyBodyTag { AnyBody }

		/// <summary>a tag of the filter bar</summary>
		sealed class FilterTag
		{
			public object id;
			public string label;
			public int order;
		}

		/// <summary>what the filters need to know about a setup</summary>
		sealed class SetupTags
		{
			public object crew; // null if the setup has no experiment
			public readonly HashSet<object> requires = new HashSet<object>();
			public readonly List<ExperimentTags> experiments = new List<ExperimentTags>();
		}

		/// <summary>a situation of an experiment, and the bodies where the experiment can be done in that situation</summary>
		sealed class SituationTags
		{
			public readonly object situation;
			public readonly object biome; // null for a biome specific situation on bodies that don't have biomes
			readonly List<CelestialBody> bodies;
			readonly bool anyBody;
			readonly Dictionary<object, bool> bodyMatches = new Dictionary<object, bool>();

			public SituationTags(object situation, object biome, List<CelestialBody> bodies, bool anyBody)
			{
				this.situation = situation;
				this.biome = biome;
				this.bodies = bodies;
				this.anyBody = anyBody;
			}

			public bool Matches(HashSet<object>[] filters)
			{
				if (filters[FILTER_SITUATION].Count > 0 && !filters[FILTER_SITUATION].Contains(situation))
					return false;
				if (filters[FILTER_BIOME].Count > 0 && !filters[FILTER_BIOME].Contains(biome))
					return false;
				if (filters[FILTER_BODY].Count == 0)
					return true;

				foreach (object tag in filters[FILTER_BODY])
					if (MatchesBody(tag))
						return true;

				return false;
			}

			// cached, the bodies don't change
			bool MatchesBody(object tag)
			{
				if (!bodyMatches.TryGetValue(tag, out bool match))
				{
					match = tag is ExperimentInfo.BodyConditions.BodyCondition condition
						? bodies.Exists(condition.TestCondition)
						: anyBody;
					bodyMatches[tag] = match;
				}
				return match;
			}
		}

		/// <summary>
		/// Situations, biomes and bodies of an experiment. They only make sense together, so they are matched together.
		/// The possible combinations are the ones for which ScienceDB creates subjects.
		/// </summary>
		sealed class ExperimentTags
		{
			readonly ExperimentInfo info;

			public readonly List<SituationTags> situations = new List<SituationTags>();

			public bool HasBodyRestrictions => !info.IgnoreBodyRestrictions && info.ExpBodyConditions.HasConditions;

			public IEnumerable<ExperimentInfo.BodyConditions.BodyCondition> AllowedConditions => info.ExpBodyConditions.AllowedConditions;

			public ExperimentTags(ExperimentInfo info)
			{
				this.info = info;
				foreach (ScienceSituation situation in ScienceSituationUtils.BitMaskToSituations(info.SituationMask))
				{
					List<CelestialBody> bodies = FlightGlobals.Bodies.FindAll(body => info.IgnoreBodyRestrictions
						|| (info.ExpBodyConditions.IsBodyAllowed(body) && situation.IsAvailableOnBody(body)));

					// virtual biomes have priority over the body biomes
					if (situation.IsVirtualBiomesRelevantForExperiment(info))
					{
						AddSituation(situation, BiomeTag.Global, bodies.FindAll(body => info.VirtualBiomes.Exists(biome => biome.IsAvailableOnBody(body))));

						// NoBiome is the situation itself, not a place
						foreach (VirtualBiome virtualBiome in info.VirtualBiomes)
							if (virtualBiome != VirtualBiome.NoBiome)
								AddSituation(virtualBiome, BiomeTag.Global, bodies.FindAll(body => virtualBiome.IsAvailableOnBody(body)));
					}
					else if (situation.IsBodyBiomesRelevantForExperiment(info))
					{
						AddSituation(situation, BiomeTag.Specific, bodies.FindAll(HasBiomes));
						AddSituation(situation, null, bodies.FindAll(body => !HasBiomes(body)));
					}
					else
					{
						AddSituation(situation, BiomeTag.Global, bodies);
					}
				}
			}

			void AddSituation(object situation, object biome, List<CelestialBody> bodies)
			{
				if (bodies.Count > 0)
					situations.Add(new SituationTags(situation, biome, bodies, !HasBodyRestrictions));
			}

			static bool HasBiomes(CelestialBody body) => body.BiomeMap != null && body.BiomeMap.Attributes.Length > 1;

			public bool Matches(HashSet<object>[] filters)
			{
				// a single situation has to satisfy all the filters
				foreach (SituationTags situation in situations)
					if (situation.Matches(filters))
						return true;

				return false;
			}
		}

		static HashSet<object>[] NewFilters()
		{
			HashSet<object>[] filters = new HashSet<object>[FILTER_COUNT];
			for (int g = 0; g < FILTER_COUNT; g++) filters[g] = new HashSet<object>();
			return filters;
		}

		static string FilterGroupTitle(int group)
		{
			switch (group)
			{
				case FILTER_CREW: return Local.Configure_filter_crew;//"crew"
				case FILTER_SITUATION: return Local.Configure_filter_situation;//"situation"
				case FILTER_BIOME: return Local.Configure_filter_biomes;//"biomes"
				case FILTER_BODY: return Local.Configure_filter_bodies;//"bodies"
				default: return Local.Configure_filter_requires;//"requires"
			}
		}

		void ClearFilters()
		{
			foreach (HashSet<object> filter in option_filters) filter.Clear();
		}

		int ActiveFilterCount()
		{
			int count = 0;
			foreach (HashSet<object> filter in option_filters)
				count += filter.Count;
			return count;
		}

		/// <summary>tags of a setup, from the experiments it enables. Cached, the setup definitions don't change.</summary>
		SetupTags GetSetupTags(ConfigureSetup setup)
		{
			if (setup_tags.TryGetValue(setup, out SetupTags tags))
				return tags;

			tags = new SetupTags();
			bool hasExperiment = false;
			bool needCrew = false;
			foreach (ConfigureModule cm in setup.modules)
			{
				if (cm.type != nameof(Experiment) || !(Find_module(cm) is Experiment experiment))
					continue;

				hasExperiment = true;
				if (new CrewSpecs(experiment.crew_operate).enabled || new CrewSpecs(experiment.crew_prepare).enabled)
					needCrew = true;

				foreach (ExperimentRequirements.RequireDef req in new ExperimentRequirements(experiment.requires).Requires)
				{
					if (req.require == ExperimentRequirements.Require.CrewMin)
						needCrew = true;
					tags.requires.Add(req.require);
				}

				ExperimentInfo expInfo = ScienceDB.GetExperimentInfo(experiment.experiment_id);
				if (expInfo != null)
					tags.experiments.Add(new ExperimentTags(expInfo));
			}

			if (hasExperiment)
				tags.crew = needCrew ? CrewTag.Required : CrewTag.NotRequired;

			setup_tags[setup] = tags;
			return tags;
		}

		/// <summary>true if the setup has one of the tags of every non-empty group. Used for both the results and the tag counts.</summary>
		bool MatchesFilters(ConfigureSetup setup, HashSet<object>[] filters)
		{
			bool filterExperiments = filters[FILTER_SITUATION].Count > 0 || filters[FILTER_BIOME].Count > 0 || filters[FILTER_BODY].Count > 0;
			if (!filterExperiments && filters[FILTER_CREW].Count == 0 && filters[FILTER_REQUIRE].Count == 0)
				return true;

			SetupTags tags = GetSetupTags(setup);
			if (filters[FILTER_CREW].Count > 0 && !filters[FILTER_CREW].Contains(tags.crew))
				return false;
			if (filters[FILTER_REQUIRE].Count > 0 && !filters[FILTER_REQUIRE].Overlaps(tags.requires))
				return false;
			if (!filterExperiments)
				return true;

			foreach (ExperimentTags experiment in tags.experiments)
				if (experiment.Matches(filters))
					return true;

			return false;
		}

		/// <summary>amount of unlocked setups matching the filters</summary>
		int CountMatches(HashSet<object>[] filters)
		{
			int count = 0;
			foreach (ConfigureSetup setup in unlocked)
				if (!IsNoneName(setup.name) && MatchesFilters(setup, filters))
					count++;
			return count;
		}

		/// <summary>build the tags of the unlocked setups. Only the tags that tell setups apart are kept.</summary>
		void UpdateFilterTags()
		{
			// the list is replaced every time the setups are configured
			if (filter_tags_source == unlocked)
				return;
			filter_tags_source = unlocked;

			Dictionary<object, FilterTag>[] found = new Dictionary<object, FilterTag>[FILTER_COUNT];
			for (int g = 0; g < FILTER_COUNT; g++) found[g] = new Dictionary<object, FilterTag>();

			void AddTag(int group, object id, string label, int order)
			{
				if (!string.IsNullOrEmpty(label) && !found[group].ContainsKey(id))
					found[group].Add(id, new FilterTag { id = id, label = label, order = order });
			}

			int options = 0;
			foreach (ConfigureSetup setup in unlocked)
			{
				if (IsNoneName(setup.name))
					continue;

				options++;
				SetupTags tags = GetSetupTags(setup);

				if (tags.crew is CrewTag crew)
					AddTag(FILTER_CREW, crew, crew == CrewTag.Required ? Local.Configure_filter_crewed : Local.Configure_filter_uncrewed, (int)crew);//"crew required" / "no crew"

				foreach (object require in tags.requires)
					AddTag(FILTER_REQUIRE, require, ExperimentRequirements.ReqName((ExperimentRequirements.Require)require).Trim(), 0);

				foreach (ExperimentTags experiment in tags.experiments)
				{
					foreach (SituationTags tag in experiment.situations)
					{
						if (tag.situation is ScienceSituation situation)
							AddTag(FILTER_SITUATION, situation, situation.Title(), Array.IndexOf(ScienceSituationUtils.validSituations, situation));
						else if (tag.situation is VirtualBiome virtualBiome)
							AddTag(FILTER_SITUATION, virtualBiome, virtualBiome.Title(), 100 + Array.IndexOf(ScienceSituationUtils.validVirtualBiomes, virtualBiome));

						if (tag.biome is BiomeTag biome)
							AddTag(FILTER_BIOME, biome, biome == BiomeTag.Specific ? Local.Configure_filter_biomespecific : Local.Configure_filter_global, (int)biome);//"biome specific" / "global"
					}

					if (!experiment.HasBodyRestrictions)
						AddTag(FILTER_BODY, AnyBodyTag.AnyBody, Local.Configure_filter_anybody, 0);//"any body"
					else
						foreach (ExperimentInfo.BodyConditions.BodyCondition condition in experiment.AllowedConditions)
							AddTag(FILTER_BODY, condition, condition.Title, 1);
				}
			}

			filter_tags = new List<FilterTag>[FILTER_COUNT];
			HashSet<object>[] single = NewFilters();
			for (int g = 0; g < FILTER_COUNT; g++)
			{
				List<FilterTag> shown = new List<FilterTag>();
				foreach (FilterTag tag in found[g].Values)
				{
					single[g].Add(tag.id);
					int matches = CountMatches(single);
					single[g].Clear();
					if (matches > 0 && matches < options)
						shown.Add(tag);
				}

				shown.Sort((a, b) => a.order != b.order
					? a.order.CompareTo(b.order)
					: string.Compare(a.label, b.label, StringComparison.CurrentCultureIgnoreCase));
				filter_tags[g] = shown;

				// a filter that isn't shown anymore can't be disabled
				option_filters[g].RemoveWhere(id => !shown.Exists(tag => tag.id.Equals(id)));
			}
		}

		/// <summary>
		/// Add the filter bar for the expanded dropdown, unless no tag tells the available setups apart.
		/// The count of each tag is the amount of setups it would show given the active filters of the other groups.
		/// </summary>
		void Render_filters(Panel p)
		{
			UpdateFilterTags();
			if (Array.TrueForAll(filter_tags, tags => tags.Count == 0))
				return;

			p.SetFilterBar(Local.Configure_filter_title, filters_open, () => filters_open = !filters_open,//"filters"
				ActiveFilterCount(), Local.Configure_filter_clear,//"clear filters"
				() => { ClearFilters(); UI.window.ResetScroll(); });

			if (!filters_open)
				return;

			for (int g = 0; g < FILTER_COUNT; g++)
			{
				if (filter_tags[g].Count == 0)
					continue;

				HashSet<object> active = option_filters[g];
				HashSet<object>[] single = (HashSet<object>[])option_filters.Clone();
				single[g] = new HashSet<object>();

				p.AddFilterGroup(FilterGroupTitle(g));
				foreach (FilterTag tag in filter_tags[g])
				{
					single[g].Add(tag.id);
					int count = CountMatches(single);
					single[g].Clear();

					object id = tag.id;
					bool isOn = active.Contains(id);
					Action click = null;
					if (isOn || count > 0)
					{
						click = () =>
						{
							if (!active.Remove(id))
								active.Add(id);
							UI.window.ResetScroll();
						};
					}
					p.AddFilterTag(tag.label, count, isOn, click);
				}
			}
		}

		#endregion

		void Toggle_expansion(int slot)
		{
			if (expanded_slots.Contains(slot))
			{
				expanded_slots.Clear();
			}
			else
			{
				expanded_slots.Clear();
				expanded_slots.Add(slot);
			}
			UI.window.ResetScroll();
		}

		static bool IsNonePaddingName(string name)
		{
			if (string.IsNullOrEmpty(name) || !name.StartsWith("None ", StringComparison.Ordinal)) return false;
			return int.TryParse(name.Substring(5).Trim(), out _);
		}

		static bool IsNoneName(string name)
		{
			return name == "None" || IsNonePaddingName(name);
		}

		string SetupHighlightColor(ConfigureSetup setup, int slot)
		{
			if (setup == null || IsNoneName(setup.name)) return null;
			if (SetupConflictsWithOtherSlot(setup, slot)) return COLOR_SAME_MODULE;
			if (SetupOverlapsExperimentIds(setup, vessel_experiment_ids)) return COLOR_SAME_VESSEL;
			return null;
		}

		bool SetupConflictsWithOtherSlot(ConfigureSetup setup, int currentSlot)
		{
			HashSet<string> experimentIds = new HashSet<string>(SetupExperimentIds(setup));
			if (experimentIds.Count == 0) return false;

			for (int i = 0; i < selected.Count; ++i)
			{
				if (i == currentSlot) continue;
				ConfigureSetup other = setups.Find(k => k.name == selected[i]);
				// locked setups are never active, so they don't conflict with anything
				if (other == null || !IsUnlocked(other)) continue;
				if (other.name == setup.name) return true;
				if (experimentIds.Count > 0 && SetupOverlapsExperimentIds(other, experimentIds)) return true;
			}
			return false;
		}

		static IEnumerable<string> SetupExperimentIds(ConfigureSetup setup)
		{
			if (setup?.modules == null) yield break;
			foreach (ConfigureModule module in setup.modules)
			{
				if (module.type == nameof(Experiment)
					&& module.id_field == "experiment_id"
					&& !string.IsNullOrEmpty(module.id_value))
				{
					yield return module.id_value;
				}
			}
		}

		static bool SetupOverlapsExperimentIds(ConfigureSetup setup, HashSet<string> experimentIds)
		{
			if (experimentIds == null || experimentIds.Count == 0) return false;
			foreach (string experimentId in SetupExperimentIds(setup))
				if (experimentIds.Contains(experimentId)) return true;
			return false;
		}

		HashSet<string> CollectVesselExperimentIds()
		{
			HashSet<string> experimentIds = new HashSet<string>();
			List<Part> vesselParts = null;

			if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch?.ship != null)
				vesselParts = EditorLogic.fetch.ship.parts;
			else if (part.vessel != null)
				vesselParts = part.vessel.parts;

			if (vesselParts == null) return experimentIds;

			foreach (Part vesselPart in vesselParts)
			{
				if (vesselPart == null) continue;

				foreach (PartModule partModule in vesselPart.Modules)
				{
					if (!(partModule is Configure other)
						|| ReferenceEquals(other, this)
						|| !other.enabled
						|| other.selected == null)
						continue;

					foreach (string selectedName in other.selected)
					{
						ConfigureSetup selectedSetup = other.setups?.Find(k => k.name == selectedName);
						if (selectedSetup == null || !IsUnlocked(selectedSetup))
							continue;

						foreach (string experimentId in SetupExperimentIds(selectedSetup))
							experimentIds.Add(experimentId);
					}
				}
			}

			return experimentIds;
		}

		void Select_setup(int slot, int setup_i)
		{
			expanded_slots.Remove(slot);
			UI.window.ResetScroll();
			if (selected[slot] != unlocked[setup_i].name)
				changes[slot] = setup_i;
		}

		// access setups
		public List<ConfigureSetup> Setups()
		{
			return setups;
		}


		// module cost support
		public float GetModuleCost(float defaultCost, ModifierStagingSituation sit) { return (float)extra_cost; }

		// module mass support
		public float GetModuleMass(float defaultMass, ModifierStagingSituation sit) { return (float)extra_mass; }
		public ModifierChangeWhen GetModuleCostChangeWhen() { return ModifierChangeWhen.CONSTANTLY; }
		public ModifierChangeWhen GetModuleMassChangeWhen() { return ModifierChangeWhen.CONSTANTLY; }

		// module info support
		public string GetModuleTitle() { return Lib.BuildString("<size=1><color=#00000000>00</color></size>", Local.Module_Configurable, " ", Localizer.Format(title)); } // attempt to display at the top//Configurable
		public override string GetModuleDisplayName() { return Lib.BuildString("<size=1><color=#00000000>00</color></size>", Local.Module_Configurable, " ", Localizer.Format(title)); } // attempt to display at the top//Configurable
		public string GetPrimaryField() { return string.Empty; }
		public Callback<Rect> GetDrawModulePanelCallback() { return null; }

	}


	public class ConfigureSetup
	{
		public ConfigureSetup(ConfigNode node, Configure cfg)
		{
			// parse basic data
			name = Lib.ConfigValue(node, "name", string.Empty);
			title = Lib.ConfigValue(node, "title", name);
			desc = Lib.ConfigValue(node, "desc", string.Empty);
			tech = Lib.ConfigValue(node, "tech", string.Empty);
			cost = Lib.ConfigValue(node, "cost", 0.0);
			mass = Lib.ConfigValue(node, "mass", 0.0);

			// parse modules
			modules = new List<ConfigureModule>();
			foreach (var module_node in node.GetNodes("MODULE"))
			{
				modules.Add(new ConfigureModule(module_node));
			}

			// parse resources
			resources = new List<ConfigureResource>();
			foreach (var res_node in node.GetNodes("RESOURCE"))
			{
				resources.Add(new ConfigureResource(res_node));
			}
		}

		public ConfigureSetup(ReadArchive archive)
		{
			// load basic data
			archive.Load(out name);
			archive.Load(out title);
			archive.Load(out desc);
			archive.Load(out tech);
			archive.Load(out cost);
			archive.Load(out mass);

			// load modules
			int count;
			archive.Load(out count);
			modules = new List<ConfigureModule>(count);
			while (count-- > 0) modules.Add(new ConfigureModule(archive));

			// load resources
			archive.Load(out count);
			resources = new List<ConfigureResource>(count);
			while (count-- > 0) resources.Add(new ConfigureResource(archive));
		}

		public void Save(WriteArchive archive)
		{
			// save basic data
			archive.Save(name);
			archive.Save(title);
			archive.Save(desc);
			archive.Save(tech);
			archive.Save(cost);
			archive.Save(mass);

			// save modules
			archive.Save(modules.Count);
			foreach (ConfigureModule m in modules) m.Save(archive);

			// save resources
			archive.Save(resources.Count);
			foreach (ConfigureResource r in resources) r.Save(archive);
		}

		public void Generate_details(Configure cfg)
		{
			// If a setup component is defined after the Configure module in the ConfigNode,
			// then it is not present in the part during Configure::OnLoad (at precompilation time)
			// so, find_module() will fail in that situation, resulting in no component details
			// being added to the Configure window. Therefore we are forced to generate the details
			// at first use every time the module is loaded, instead of generating them only once.

			// already generated
			if (details != null) return;

			// generate module details
			details = new List<Detail>();
			foreach (ConfigureModule cm in modules)
			{
				// find module, skip if it doesn't exist
				PartModule m = cfg.Find_module(cm);
				if (m == null) continue;

				// get title
				string title = m is IModuleInfo module_info ? module_info.GetModuleTitle() : cm.type;
				if (title.Length == 0) continue;

				// get specs, skip if not implemented by module
				if (!(m is ISpecifics specifics))
					continue;
				Specifics specs = specifics.Specs();
				if (specs.entries.Count == 0) continue;

				// add title to details
				details.Add(new Detail(Lib.BuildString("<b><color=#00ffff>", title, "</color></b>")));

				// add specs to details
				foreach (Specifics.Entry e in specs.entries)
				{
					Add_detail_rows(details, e.label, e.value);
				}
			}

			// get visible resources subset
			List<ConfigureResource> visible_resources = resources.FindAll(k => Lib.GetDefinition(k.name).isVisible);

			// generate resource details
			if (visible_resources.Count > 0)
			{
				// add resources title
				details.Add(new Detail("<b><color=#00ffff>"+Local.Module_Resources +"</color></b>"));//Resources

				// for each visible resource
				foreach (ConfigureResource cr in visible_resources)
				{
					// add capacity info
					details.Add(new Detail(Lib.GetResourceDisplayName(cr.name), Lib.Parse.ToDouble(cr.maxAmount).ToString("F2")));
				}
			}

			// generate extra details
			if (mass > double.Epsilon || cost > double.Epsilon)
			{
				details.Add(new Detail("<b><color=#00ffff>"+Local.Module_Extra +"</color></b>"));//Extra
				if (mass > double.Epsilon) details.Add(new Detail(Local.Module_mass, Lib.HumanReadableMass(mass)));//"mass"
				if (cost > double.Epsilon) details.Add(new Detail(Local.Module_cost, Lib.HumanReadableCost(cost)));//"cost"
			}
		}

		// Panel rows are fixed-height; split embedded newlines so nested ISpecifics
		// labels cannot draw a second line on top of the following entry.
		// Only split when the newline is outside rich-text tags, otherwise
		// `<color>title\n</color>value` would leak markup as literal text.
		static void Add_detail_rows(List<Detail> details, string label, string value)
		{
			if (string.IsNullOrEmpty(label) || label.IndexOf('\n') < 0)
			{
				details.Add(new Detail(label, value));
				return;
			}

			int tagDepth = 0;
			int start = 0;
			bool first = true;
			for (int i = 0; i < label.Length; ++i)
			{
				char c = label[i];
				if (c == '<')
				{
					bool closing = i + 1 < label.Length && label[i + 1] == '/';
					if (closing)
					{
						if (tagDepth > 0) tagDepth--;
					}
					else
					{
						tagDepth++;
					}
				}
				else if (c == '\n' && tagDepth == 0)
				{
					details.Add(new Detail(label.Substring(start, i - start), first ? value : string.Empty));
					first = false;
					start = i + 1;
				}
			}

			details.Add(new Detail(label.Substring(start), first ? value : string.Empty));
		}

		public class Detail
		{
			public Detail()
			{ }

			public Detail(string label, string value = "")
			{
				this.label = label;
				this.value = value;
			}

			public string label = string.Empty;
			public string value = string.Empty;
		}

		public string name;
		public string title;
		public string desc;
		public string tech;
		public double cost;
		public double mass;
		public List<ConfigureModule> modules;
		public List<ConfigureResource> resources;
		public List<Detail> details;
	}


	public class ConfigureModule
	{
		public ConfigureModule(ConfigNode node)
		{
			type = Lib.ConfigValue(node, "type", string.Empty);
			id_field = Lib.ConfigValue(node, "id_field", string.Empty);
			id_value = Lib.ConfigValue(node, "id_value", string.Empty);
			id_index = Lib.ConfigValue(node, "id_index", 0);
		}

		public ConfigureModule(ReadArchive archive)
		{
			archive.Load(out type);
			archive.Load(out id_field);
			archive.Load(out id_value);
			archive.Load(out id_index);
		}

		public void Save(WriteArchive archive)
		{
			archive.Save(type);
			archive.Save(id_field);
			archive.Save(id_value);
			archive.Save(id_index);
		}

		public string type;
		public string id_field;
		public string id_value;
		public int id_index;
	}


	public class ConfigureResource
	{
		public ConfigureResource(ConfigNode node)
		{
			name = Lib.ConfigValue(node, "name", string.Empty);
			amount = Lib.ConfigValue(node, "amount", string.Empty);
			maxAmount = Lib.ConfigValue(node, "maxAmount", string.Empty);
		}

		public ConfigureResource(ReadArchive archive)
		{
			archive.Load(out name);
			archive.Load(out amount);
			archive.Load(out maxAmount);
		}

		public void Save(WriteArchive archive)
		{
			archive.Save(name);
			archive.Save(amount);
			archive.Save(maxAmount);
		}

		public string name;
		public string amount;
		public string maxAmount;
	}


} // KERBALISM


