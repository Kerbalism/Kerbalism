using System;
using System.Collections.Generic;
using System.Linq;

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
				foreach (Device device in group.OrderBy(d => d.DisplayName).ThenBy(d => d.PartName))
					DrawDevice(vd, device, script);
			}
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
			bool expanded = expandedDevices.Contains(id);
			string info = device.Tooltip;
			string status = device.Status;
			if (script != null)
				status = script.states.TryGetValue(id, out bool on) ? (on ? Local.Generic_ON : Local.Generic_OFF) : Local.UI_dontcare;
			table.Line();
			table.Cell(device.DisplayName, tip: info, click: () =>
			{
				if (!expandedDevices.Remove(id)) expandedDevices.Add(id);
			}, icon: ManagementIcons.Foldout(expanded), iconSize: 11);
			ScriptType displayedTrigger = trigger;
			table.Cell(status, 105, DevManager.Description(trigger), () => WithDevice(vd, id, current =>
			{
				if (displayedTrigger == 0) current.Toggle();
				else vd.computer.Get(displayedTrigger).Cycle(current);
			}));
			Device.DeviceIcon icon = device.Icon;
			if (icon != null)
				table.Cell(null, 25, icon.tooltip, () => WithDevice(vd, id, current => current.Icon?.onClick?.Invoke()), icon.texture);
			if (!expanded) return;
			foreach (string line in (info ?? string.Empty).Split('\n'))
			{
				if (string.IsNullOrWhiteSpace(line)) continue;
				table.Line();
				table.Cell(line);
			}
			ProcessController controller = device.Controller;
			if (controller == null) return;
			foreach (Process process in Profile.processes)
			{
				if (process.modifiers.Contains(controller.resource)) DrawProcess(vd, device, process, script == null);
			}
		}

		private void WithDevice(VesselData vd, uint id, Action<Device> action)
		{
			if (Resolve() != vd || !vd.Evaluated || (!HasConnection(vd) && !Lib.IsControlUnit(vd.Vessel))) return;
			Device device = Computer.GetModuleDevices(vd.Vessel).Find(d => d.Id == id);
			if (device != null && device.IsVisible) action(device);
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
				table.Line();
				table.Cell(Local.ProcessController_Dump, 142);
				table.Cell(valve.ValveTitle, click: manual ? (Action)(() => WithDevice(vd, device.Id, NextValve)) : null);
			}
			table.Line();
			table.Cell(Local.Module_Resources);
			table.Cell(Local.Management_Nominal, 72);
			table.Cell(Local.Management_Actual, 72);
			table.Cell(Local.ProcessController_Dump, 64);
			void Rate(KeyValuePair<string, double> resource, bool output)
			{
				var def = Lib.GetDefinition(resource.Key);
				if (def == null) return;
				table.Line();
				table.Cell((output ? "+ " : "- ") + def.displayName);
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
