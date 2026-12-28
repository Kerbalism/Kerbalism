using System;
using System.Collections.Generic;
using UnityEngine;
using KSP.Localization;


namespace KERBALISM
{
	public sealed class ProcessDevice : LoadedDevice<ProcessController>
	{
		public ProcessDevice(ProcessController module) : base(module) { }

		public override bool IsVisible => module.toggle;

		// Configure can install more than one unit on a part. Use its configured resource,
		// not the capacity of a single unit on the prefab.
		internal override double ControllerCapacity => module.part.Resources[module.resource]?.maxAmount ?? 0.0;
		internal override bool ControllerEnabled => module.IsRunning();

		public override string DisplayName => module.title;

		public override string Tooltip => Lib.BuildString(base.Tooltip, "\n", Lib.Bold(Local.Process_capacity), "\n", module.ModuleInfo);

		public override string Status => module.broken ? Lib.Color(Local.ProcessController_broken, Lib.Kolor.Red)
			: Lib.Color(ControllerEnabled, Local.Generic_RUNNING, Lib.Kolor.Green, Local.Generic_STOPPED, Lib.Kolor.Yellow);

		public override void Ctrl(bool value)
		{
			module.SetRunning(value);
		}

		public override void Toggle()
		{
			Ctrl(!module.IsRunning());
		}
	}

	public sealed class ProtoProcessDevice : ProtoDevice<ProcessController>
	{
		public ProtoProcessDevice(ProcessController prefab, ProtoPartSnapshot protoPart, ProtoPartModuleSnapshot protoModule)
			: base(prefab, protoPart, protoModule) { }

		public override bool IsVisible => prefab.toggle;

		internal override double ControllerCapacity => protoPart.resources.Find(r => r.resourceName == prefab.resource)?.maxAmount ?? 0.0;
		private bool Broken => Lib.Proto.GetBool(protoModule, nameof(ProcessController.broken));
		internal override bool ControllerEnabled => !Broken && Lib.Proto.GetBool(protoModule, nameof(ProcessController.running));

		public override string DisplayName => prefab.title;

		public override string Tooltip => Lib.BuildString(base.Tooltip, "\n", Lib.Bold(Local.Process_capacity), "\n", prefab.ModuleInfo);

		public override string Status => Broken ? Lib.Color(Local.ProcessController_broken, Lib.Kolor.Red)
			: Lib.Color(ControllerEnabled, Local.Generic_RUNNING, Lib.Kolor.Green, Local.Generic_STOPPED, Lib.Kolor.Yellow);

		public override void Ctrl(bool value)
		{
			if (Broken) return;

			Lib.Proto.Set(protoModule, nameof(ProcessController.running), value);
			var res = protoPart.resources.Find(k => k.resourceName == prefab.resource);
			if (res != null) res.flowState = value;
		}

		public override void Toggle()
		{
			Ctrl(!Lib.Proto.GetBool(protoModule, nameof(ProcessController.running)));
		}
	}


} // KERBALISM



