using System;
using System.Collections.Generic;
using System.Linq;
using KERBALISM.KsmGui;

namespace KERBALISM
{
	internal sealed partial class ManagementWindow
	{
		private readonly HashSet<string> closedDeviceGroups = new HashSet<string>();
		private readonly HashSet<uint> expandedDevices = new HashSet<uint>();
		private ScriptType trigger;

		private void DrawControl(VesselData vd)
		{
			table.Line(18, true);
			table.Cell(null, 28, Local.Scripts, () => CycleTrigger(-1), Textures.KsmGuiTexHeaderArrowsLeft);
			table.Cell(DevManager.Name(trigger), tip: DevManager.Description(trigger), center: true);
			table.Cell(null, 28, Local.Scripts, () => CycleTrigger(1), Textures.KsmGuiTexHeaderArrowsRight);
			Script script = trigger == 0 ? null : vd.computer.Get(trigger);
			var devices = Computer.GetModuleDevices(vd.Vessel);
			foreach (Device device in devices) device.OnUpdate();
			var groups = devices.Where(d => d.IsVisible).GroupBy(DeviceGroup).OrderBy(g => g.Key).ToList();
			if (groups.Count == 0) table.Section(Local.DevManager_nodevices);
			foreach (var group in groups)
			{
				string name = group.Key;
				bool closed = closedDeviceGroups.Contains(name);
				table.Section(name + "  (" + group.Count() + ")", () =>
				{
					if (!closedDeviceGroups.Remove(name)) closedDeviceGroups.Add(name);
				}, icon: ManagementIcons.Foldout(!closed));
				if (closed) continue;
				var ordered = group.OrderBy(d => d.DisplayName).ThenBy(d => d.PartName).ThenBy(d => d.PartId).ToList();
				// In manual mode one process can have many parts but only one limit and valve.
				// Scripts and SystemHeat retain their individual actions and device identities.
				var controllers = script == null ? ordered.Where(IsStandardController).ToLookup(d => d.Controller.resource) : null;
				foreach (Device device in ordered)
				{
					if (controllers != null && IsStandardController(device))
					{
						var members = controllers[device.Controller.resource];
						if (members.First() != device) continue;
						if (members.Count() > 1)
						{
							DrawControllerGroup(vd, device, members);
							continue;
						}
					}
					DrawDevice(vd, device, script);
				}
			}
		}

		private static bool IsStandardController(Device device) => device is ProcessDevice || device is ProtoProcessDevice;

		private void ToggleExpanded(uint id)
		{
			if (!expandedDevices.Remove(id)) expandedDevices.Add(id);
		}

		private void DrawControllerGroup(VesselData vd, Device first, IEnumerable<Device> members)
		{
			bool expanded = expandedDevices.Contains(first.Id);
			int running = members.Count(d => d.ControllerEnabled);
			Action toggle = () => ToggleExpanded(first.Id);
			table.Line(18, background: expanded ? KsmGuiStyle.selectedBoxColor : KsmGuiStyle.boxColor);
			table.Cell(first.DisplayName, click: toggle, icon: ManagementIcons.Foldout(expanded), iconSize: 11);
			table.Cell(running + " / " + members.Count() + " " + Local.Generic_RUNNING, 105, click: toggle);
			if (!expanded) return;

			double capacity = 0, enabled = 0;
			table.Line(18, background: KsmGuiStyle.selectedBoxColor);
			table.Cell(Local.DevManager_MODULEDEVICES, wrap: true, reservedWidth: 181);
			table.Cell(Local.HardDrive_Capacity, 76, wrap: true);
			table.Cell(Lib.UppercaseFirst(Local.Generic_ENABLED), 105, wrap: true);
			foreach (Device member in members)
			{
				double installed = member.ControllerCapacity;
				capacity += installed;
				if (member.ControllerEnabled) enabled += installed;
				Action hover = () => Highlighter.Set(member.PartId, UnityEngine.Color.cyan);
				table.Line(18, background: KsmGuiStyle.boxColor);
				table.Cell(member.PartName, tip: member.Tooltip, hover: hover, wrap: true, reservedWidth: 181);
				table.Cell(installed.ToString("G4"), 76, hover: hover);
				table.Cell(member.Status, 105, DevManager.Description(0), () => WithDevice(vd, member.Id, current => current.Toggle()), hover: hover);
			}
			table.Field(Local.HardDrive_Capacity, enabled.ToString("G4") + " / " + capacity.ToString("G4"),
				Local.Generic_ENABLED + " / " + Local.Planner_total);
			DrawProcesses(vd, first, true);
		}

		private void CycleTrigger(int direction)
		{
			int count = (int)ScriptType.last;
			trigger = (ScriptType)(((int)trigger + direction + count) % count);
		}

		private static string DeviceGroup(Device device)
		{
			if (device is VesselDevice) return Local.DevManager_VESSELDEVICES;
			if (device.Controller != null)
			{
				switch (device.Controller.resource)
				{
					case "_Scrubber": case "_NonRegenScrubber": case "_PressureControl": case "_AirPump":
					case "_WaterRecycler": case "_WasteProcessor": case "_WasteCompressor":
						return Local.Management_LifeSupport;
					case "_ECGen": case "_RTG": case "_FuelCell": case "_MonopropFuelCell":
						return Local.Management_Generators;
					default: return Local.Group_Processes;
				}
			}
			switch (device.ModuleType)
			{
				case "Experiment": case "Laboratory": case "KerbalismSentinel":
				case "KerbalismScansat": case "SCANsat": case "ModuleSCANresourceScanner":
					return Local.Group_Science;
				case "ModuleDataTransmitter": case "ModuleDataTransmitterFeedeable":
				case "ModuleRTAntenna": case "ModuleRTAntennaPassive":
					return Local.Management_Antennas;
				case "SolarPanelFixer": return Local.Management_Panels;
				case "PETTurbineFixer": case "ModuleGenerator": case "FissionReactor":
					return Local.Management_Generators;
				case "Harvester": case "HarvesterSystemHeat": case "ModuleResourceHarvester":
				case "ModuleResourceConverter": case "ModuleKPBSConverter":
					return Local.Management_Extraction;
				case "Sickbay": case "Greenhouse": case "Habitat": case "GravityRing":
					return Local.Management_LifeSupport;
				case "Emitter": return Local.Group_Radiation;
				default: return Local.DevManager_MODULEDEVICES;
			}
		}

		private void DrawDevice(VesselData vd, Device device, Script script)
		{
			uint id = device.Id;
			Action highlight = device.PartId == 0 ? null : (Action)(() => Highlighter.Set(device.PartId, UnityEngine.Color.cyan));
			bool expanded = expandedDevices.Contains(id);
			string info = device.Tooltip;
			string status = device.Status;
			if (script != null)
				status = script.states.TryGetValue(id, out bool on) ? (on ? Local.Generic_ON : Local.Generic_OFF) : Local.UI_dontcare;
			table.Line();
			table.Cell(device.DisplayName, tip: info, click: () => ToggleExpanded(id),
				icon: ManagementIcons.Foldout(expanded), iconSize: 11, hover: highlight);
			ScriptType displayedTrigger = trigger;
			table.Cell(status, 105, DevManager.Description(trigger), () => WithDevice(vd, id, current =>
			{
				if (displayedTrigger == 0) current.Toggle();
				else vd.computer.Get(displayedTrigger).Cycle(current);
			}), hover: highlight);
			Device.DeviceIcon icon = device.Icon;
			if (icon != null)
				table.Cell(null, 25, icon.tooltip, () => WithDevice(vd, id, current => current.Icon?.onClick?.Invoke()), icon.texture);
			if (!expanded) return;
			foreach (string line in (info ?? string.Empty).Split('\n'))
			{
				if (string.IsNullOrWhiteSpace(line)) continue;
				table.Paragraph(line);
			}
			DrawProcesses(vd, device, script == null);
		}

		private void DrawProcesses(VesselData vd, Device device, bool manual)
		{
			ProcessController controller = device.Controller;
			if (controller == null) return;
			foreach (Process process in Profile.processes)
			{
				if (process.modifiers.Contains(controller.resource)) DrawProcess(vd, device, process, manual);
			}
		}

		private void WithDevice(VesselData vd, uint id, Action<Device> action)
		{
			if (!CanAccess(vd)) return;
			Device device = Computer.GetModuleDevices(vd.Vessel).Find(d => d.Id == id);
			if (device == null) return;
			device.OnUpdate();
			if (device.IsVisible) action(device);
		}

		private void DrawProcess(VesselData vd, Device device, Process process, bool manual)
		{
			Process.Telemetry state = vd.ObserveProcess(process);
			table.Section(Local.Management_VesselProcess + "  ·  " + process.title);
			// SystemHeat owns its reactor/converter setpoints. Only expose this flight limit on standard controllers.
			if (device.ModuleType == nameof(ProcessController))
			{
				string value = state.LimitPercent + "%";
				if (manual)
					Parameter(Local.Management_ProcessLimit, value, direction => WithDevice(vd, device.Id, d =>
						state.LimitPercent = Math.Max(0, Math.Min(100, state.LimitPercent + 10 * direction))), Local.Management_ProcessLimitTip);
				else
					table.Field(Local.Management_ProcessLimit, value, Local.Management_ProcessLimitTip);
			}
			if (!vd.dumpValves.TryGetValue(process, out DumpSpecs.ActiveValve valve))
				valve = new DumpSpecs.ActiveValve(process.dump) { ValveIndex = process.defaultDumpValveIndex };
			if (valve.CanSwitchValves)
			{
				void NextValve(Device currentDevice)
				{
					if (!vd.dumpValves.TryGetValue(process, out DumpSpecs.ActiveValve current))
						vd.dumpValves.Add(process, current = valve);
					current.NextValve();
				}
				// Keep the underlying valve identifier intact for third-party profiles.
				string title = valve.ValveIndex == 0 ? Local.Generic_NONE : string.Join(", ",
					Lib.Tokenize(valve.ValveTitle, ',').Select(name => Lib.GetDefinition(name)?.displayName ?? name));
				Action change = manual ? (Action)(() => WithDevice(vd, device.Id, NextValve)) : null;
				table.Line();
				table.Cell(Local.ProcessController_Dump, 142, click: change);
				table.Cell(title, click: change, wrap: true, reservedWidth: manual ? 164 : 142);
				if (manual) table.Cell(null, 22, Local.ProcessController_Dump, change, Textures.KsmGuiTexHeaderArrowsRight);
			}
			table.Line();
			table.Cell(Local.Module_Resources, wrap: true, reservedWidth: 208);
			table.Cell(Local.Management_Nominal, 72, wrap: true);
			table.Cell(Local.Management_Actual, 72, wrap: true);
			table.Cell(Local.ProcessController_Dump, 64, wrap: true);
			void Rate(KeyValuePair<string, double> resource, bool output)
			{
				var def = Lib.GetDefinition(resource.Key);
				if (def == null) return;
				table.Line();
				table.Cell((output ? "+ " : "- ") + def.displayName, wrap: true, reservedWidth: 208);
				bool ready = !double.IsNaN(state.NominalFactor);
				table.Cell(ready ? Lib.HumanOrSIRate(resource.Value * state.NominalFactor, def.id) : "—", 72);
				table.Cell(ready ? Lib.HumanOrSIRate(resource.Value * state.ExecutedFactor, def.id) : "—", 72);
				table.Cell(output ? (valve.Check(resource.Key) ? Local.Generic_YES : Local.Generic_NO) : "—", 64);
			}
			foreach (var input in process.inputs) Rate(input, false);
			foreach (var output in process.outputs) Rate(output, true);
		}
	}
}
