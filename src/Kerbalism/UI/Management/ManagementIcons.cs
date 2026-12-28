using System.Collections.Generic;
using UnityEngine;

namespace KERBALISM
{
	internal static class ManagementIcons
	{
		private static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

		internal static Texture2D Foldout(bool expanded) =>
			expanded ? Textures.KsmGuiTexHeaderArrowsDown : Textures.KsmGuiTexHeaderArrowsRight;

		internal static Texture2D Situation(Vessel.Situations situation)
		{
			switch (situation)
			{
				case Vessel.Situations.LANDED:
				case Vessel.Situations.PRELAUNCH:
				case Vessel.Situations.SPLASHED: return Get("landed-48");
				case Vessel.Situations.FLYING: return Get("flying-48");
				case Vessel.Situations.SUB_ORBITAL: return Get("suborbit-48");
				case Vessel.Situations.ESCAPING: return Get("escape-48");
				default: return Get("orbit-48");
			}
		}

		internal static Texture2D Resource(string name)
		{
			switch (name)
			{
				case "ElectricCharge": return Get("icons8-electricCharge-48");
				case "Food": return Get("icons8-food-48");
				case "Water": return Get("icons8-water-48");
				case "Oxygen": return Get("icons8-oxygen-48");
				case "Nitrogen": return Get("icons8-nitrogen-48");
				case "CarbonDioxide": case "WasteAtmosphere": return Get("icons8-co2-48");
				case "Atmosphere": return Get("icons8-pressure-48");
				default: return null;
			}
		}

		internal static Texture2D CrewRule(Rule rule)
		{
			switch (rule.name)
			{
				case "radiation": return Get("icons8-radiation-48");
				case "stress": return Get("icons8-stress-48");
				case "fitness": return Get("icons8-fitness-48");
				case "homesickness": return Get("icons8-homesickness-48");
				case "health": case "climatization": return Get("icons8-health-48");
				case "co2 poisoning": return Get("icons8-co2-48");
				case "pressure": return Get("icons8-pressure-48");
				default: return Resource(rule.input);
			}
		}

		internal static Texture2D Get(string name)
		{
			if (!icons.TryGetValue(name, out Texture2D texture))
			{
				texture = Lib.GetTexture("management/" + name);
				icons.Add(name, texture);
			}
			return texture;
		}

		internal static Texture2D VesselIcon(VesselType type)
		{
			string name;
			switch (type)
			{
				case VesselType.Ship: name = "Ship"; break;
				case VesselType.Station: name = "Station"; break;
				case VesselType.Relay: name = "CommsRelay"; break;
				case VesselType.Probe: name = "Probe"; break;
				case VesselType.Lander: name = "Lander"; break;
				case VesselType.Rover: name = "Rover"; break;
				case VesselType.Base: name = "Base"; break;
				case VesselType.Plane: name = "Aircraft"; break;
				case VesselType.EVA: name = "EVA"; break;
				case VesselType.Flag:
				case VesselType.Debris:
				case VesselType.DroppedPart: name = "Debris"; break;
				case VesselType.DeployedGroundPart:
				case VesselType.DeployedSciencePart:
				case VesselType.DeployedScienceController: name = "DeployScience"; break;
				default: name = "SpaceObj"; break;
			}
			return Get("vesselType" + name + "-48");
		}
	}
}
