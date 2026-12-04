using System;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using KSP.UI.Screens;
using HarmonyLib;


namespace KERBALISM
{

	public static class MM40Injector
	{
		private static List<string> injectors = new List<string>();

		public static void AddInjector(string type, string id)
		{
			injectors.Add(type + id);
		}

		public static IEnumerable<string> ModuleManagerAddToModList()
		{
			return injectors;
		}
	}

	// the name is chosen so that the awake method is called after ModuleManager,
	// this is necessary because MM injects its loader at index 1, so we need to inject
	// our own after it, at index 1 (so that it runs just before MM)
	[KSPAddon(KSPAddon.Startup.Instantly, false)]
	public sealed class Loader : MonoBehaviour
	{
		public static Harmony HarmonyInstance => harmonyInstance;
		private static Harmony harmonyInstance;

		public void Start()
		{
			// log version
			Lib.Log("Version : " + Lib.KerbalismVersion + " - Build : " + Lib.KerbalismDevBuild);

			if (LocalHelpers.GenerateLocs)
				LocalHelpers.RegenerateAllLocs();

			Lib.Log("Forcing KSP to load resources...");
			PartResourceLibrary.Instance.LoadDefinitions();

			// parse settings
			Settings.Parse();
			// parse profile
			Profile.Parse();
			// detect features
			Features.Detect();

			// get configs from DB
			UrlDir.UrlFile root = null;
			foreach (UrlDir.UrlConfig url in GameDatabase.Instance.root.AllConfigs) { root = url.parent; break; }

			// inject MM patches on-the-fly, so that profile/features can be queried with NEEDS[]
			Inject(root, "Profile", Lib.UppercaseFirst(Settings.Profile));
			if (Features.Reliability) Inject(root, "Feature", "Reliability");
			if (Features.Deploy) Inject(root, "Feature", "Deploy");
			if (Features.SpaceWeather) Inject(root, "Feature", "SpaceWeather");
			if (Features.Automation) Inject(root, "Feature", "Automation");
			if (Features.Science) Inject(root, "Feature", "Science");
			if (Features.Radiation) Inject(root, "Feature", "Radiation");
			if (Features.Shielding) Inject(root, "Feature", "Shielding");
			if (Features.LivingSpace) Inject(root, "Feature", "LivingSpace");
			if (Features.Comfort) Inject(root, "Feature", "Comfort");
			if (Features.Poisoning) Inject(root, "Feature", "Poisoning");
			if (Features.Pressure) Inject(root, "Feature", "Pressure");
			if (Features.Habitat) Inject(root, "Feature", "Habitat");
			if (Features.Supplies) Inject(root, "Feature", "Supplies");

			// inject harmony patches
			harmonyInstance = new Harmony("Kerbalism");
			harmonyInstance.PatchAll(Assembly.GetExecutingAssembly());
			KerbalismSentinel.ApplyHarmonyPatches(harmonyInstance);
			IntegrationBootstrap.ApplyHarmonyPatches(harmonyInstance);

			// register loading callbacks
			if (HighLogic.LoadedScene == GameScenes.LOADING)
			{
				GameEvents.OnPartLoaderLoaded.Add(SaveHabitatData);
			}
			
		}

		void OnDestroy()
		{
			GameEvents.OnPartLoaderLoaded.Remove(SaveHabitatData);
		}

		// inject an MM patch on-the-fly, so that NEEDS[TypeId] can be used in MM patches
		static void Inject(UrlDir.UrlFile root, string type, string id)
		{
			Lib.Log(Lib.BuildString("Injecting ", type, id));
			if (ModuleManager.MM_major >= 4)
			{
				MM40Injector.AddInjector(type, id);
			}
			else
			{
				root.configs.Add(new UrlDir.UrlConfig(root, new ConfigNode(Lib.BuildString("@Kerbalism:FOR[", type, id, "]"))));
			}
		}

		public static void ModuleManagerPostLoad()
		{
			// Read the difficulty default after modpacks have patched the active configuration.
			ConfigNode[] configs = Lib.ParseConfigs("Kerbalism");
			Settings.DefaultDisplayDataInBits = configs.Length > 0 && Lib.ConfigValue(configs[0], "DefaultDisplayDataInBits", false);

			Profile.Parse();
			Lib.LoadResourceUnitInfo();
			IntegrationBootstrap.ApplyDeferredHarmonyPatches(harmonyInstance);
		}

		void SaveHabitatData()
		{
			ConfigNode fakeNode = new ConfigNode();

			foreach (KeyValuePair<string, Lib.PartVolumeAndSurfaceInfo> habInfo in Habitat.habitatDatabase)
			{
				ConfigNode node = new ConfigNode(Habitat.habitatDataCacheNodeName);
				node.AddValue("partName", habInfo.Key.Replace('.', '_'));
				habInfo.Value.Save(node);
				fakeNode.AddNode(node);
			}

			fakeNode.Save(Habitat.HabitatDataCachePath);
		}
	}

} // KERBALISM
