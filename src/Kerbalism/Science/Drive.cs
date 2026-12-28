using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using KSP.Localization;

namespace KERBALISM
{

	public sealed class Drive
	{
		public Drive(string name, double dataCapacity, int sampleCapacity, bool is_private = false)
		{
			this.files = new Dictionary<SubjectData, File>();
			this.samples = new Dictionary<SubjectData, Sample>();
			this.fileSendFlags = new Dictionary<string, bool>();
			this.dataCapacity = dataCapacity;
			this.sampleCapacity = sampleCapacity;
			this.name = name;
			this.is_private = is_private;
		}

		public Drive(ConfigNode node)
		{
			// parse science  files
			files = new Dictionary<SubjectData, File>();
			if (node.HasNode("files"))
			{
				foreach (var file_node in node.GetNode("files").GetNodes())
				{
					string subject_id = DB.From_safe_key(file_node.name);
					File file = File.Load(subject_id, file_node);
					if (file != null)
					{
						if(files.ContainsKey(file.subjectData))
						{
							Lib.Log("discarding duplicate subject " + file.subjectData, Lib.LogLevel.Warning);
						}
						else
						{
							files.Add(file.subjectData, file);
							file.subjectData.AddDataCollectedInFlight(file.size);
						}
					}
				}
			}

			// parse science samples
			samples = new Dictionary<SubjectData, Sample>();
			if (node.HasNode("samples"))
			{
				foreach (var sample_node in node.GetNode("samples").GetNodes())
				{
					string subject_id = DB.From_safe_key(sample_node.name);
					Sample sample = Sample.Load(subject_id, sample_node);
					if (sample != null)
					{
						samples.Add(sample.subjectData, sample);
						sample.subjectData.AddDataCollectedInFlight(sample.size);
					}
				}
			}

			name = Lib.ConfigValue(node, "name", "DRIVE");
			is_private = Lib.ConfigValue(node, "is_private", false);

			// parse capacities. be generous with default values for backwards
			// compatibility (drives had unlimited storage before this)
			dataCapacity = Lib.ConfigValue(node, "dataCapacity", 100000.0);
			sampleCapacity = Lib.ConfigValue(node, "sampleCapacity", 1000);

			fileSendFlags = new Dictionary<string, bool>();
			string fileNames = Lib.ConfigValue(node, "sendFileNames", string.Empty);
			foreach (string fileName in Lib.Tokenize(fileNames, ','))
			{
				Send(fileName, true);
			}
			foreach (string fileName in Lib.Tokenize(Lib.ConfigValue(node, "holdFileNames", string.Empty), ','))
				Send(fileName, false);
		}

		public void Save(ConfigNode node)
		{
			// save science files
			var files_node = node.AddNode("files");
			foreach (File file in files.Values)
			{
				file.Save(files_node.AddNode(DB.To_safe_key(file.subjectData.Id)));
			}

			// save science samples
			var samples_node = node.AddNode("samples");
			foreach (Sample	sample in samples.Values)
			{
				sample.Save(samples_node.AddNode(DB.To_safe_key(sample.subjectData.Id)));
			}

			node.AddValue("name", name);
			node.AddValue("is_private", is_private);
			node.AddValue("dataCapacity", dataCapacity);
			node.AddValue("sampleCapacity", sampleCapacity);

			node.AddValue("sendFileNames", string.Join(",", fileSendFlags.Where(pair => pair.Value).Select(pair => pair.Key)));
			node.AddValue("holdFileNames", string.Join(",", fileSendFlags.Where(pair => !pair.Value).Select(pair => pair.Key)));
		}



		public static double StoreFile(Vessel vessel, SubjectData subjectData, double size, bool include_private = false)
		{
			if (size < double.Epsilon)
				return 0;

			// store what we can

			var drives = GetDrives(vessel, include_private);
			drives.Insert(0, vessel.KerbalismData().TransmitBufferDrive);

			foreach (var d in drives)
			{
				var available = d.FileCapacityAvailable();
				var chunk = Math.Min(size, available);
				if (!d.Record_file(subjectData, chunk, true))
					break;
				size -= chunk;

				if (size < double.Epsilon)
					break;
			}

			return size;
		}

		// add science data, creating new file or incrementing existing one
		public bool Record_file(SubjectData subjectData, double amount, bool allowImmediateTransmission = true, bool useStockCrediting = false)
		{
			if (dataCapacity >= 0 && FilesSize() + amount > dataCapacity)
				return false;

			// create new data or get existing one
			File file;
			if (!files.TryGetValue(subjectData, out file))
			{
				file = new File(subjectData, 0.0, useStockCrediting);
				files.Add(subjectData, file);

				if (!allowImmediateTransmission) Send(subjectData.Id, false);
			}

			// increase amount of data stored in the file
			file.size += amount;

			// keep track of data collected
			subjectData.AddDataCollectedInFlight(amount);

			return true;
		}

		public void Send(string subjectId, bool send)
		{
			if (!fileSendFlags.ContainsKey(subjectId)) fileSendFlags.Add(subjectId, send);
			else fileSendFlags[subjectId] = send;
		}

		public bool GetFileSend(string subjectId)
		{
			if (!fileSendFlags.ContainsKey(subjectId)) return PreferencesScience.Instance.transmitScience;
			return fileSendFlags[subjectId];
		}

		// Move only the selected subject. Its in-flight science total is already accounted for.
		internal double MoveFile(File file, Drive destination)
		{
			if (file == null || destination == null || destination == this || destination.is_private || is_private
				|| !files.TryGetValue(file.subjectData, out File source) || source != file)
				return 0.0;

			double amount = destination.TransferableAmount(file);
			if (!(amount > 0.0)) return 0.0;
			if (!destination.files.TryGetValue(file.subjectData, out File target))
			{
				target = new File(file);
				destination.files.Add(file.subjectData, target);
				string subjectId = file.subjectData.Id;
				if (fileSendFlags.TryGetValue(subjectId, out bool send)) destination.Send(subjectId, send);
				else destination.fileSendFlags.Remove(subjectId);
			}
			target.size += amount;
			file.size -= amount;
			if (file.size == 0.0)
				files.Remove(file.subjectData);
			return amount;
		}

		// The import controls and the actual transfer must agree on free space and recovery
		// crediting. A drive can store only one crediting mode for each subject.
		internal double TransferableAmount(File file)
		{
			if (files.TryGetValue(file.subjectData, out File target)
				&& (target == file || target.useStockCrediting != file.useStockCrediting)) return 0.0;
			return Math.Min(file.size, FileCapacityAvailable());
		}

		internal double TransferableAmount(Sample sample)
		{
			if (samples.TryGetValue(sample.subjectData, out Sample target)
				&& (target == sample || target.useStockCrediting != sample.useStockCrediting)) return 0.0;
			return Math.Min(sample.size, SampleCapacityAvailable(sample.subjectData));
		}

		/// <summary>Move an existing sample between public drives without collecting its science a second time.</summary>
		internal double MoveSample(Sample sample, Drive destination)
		{
			if (sample == null || destination == null || destination == this || is_private || destination.is_private
				|| !samples.TryGetValue(sample.subjectData, out Sample source) || source != sample)
				return 0.0;

			double amount = MoveSampleContents(sample, destination);
			if (amount > 0.0 && sample.size == 0.0) samples.Remove(sample.subjectData);
			return amount;
		}

		// Caller removes exhausted entries after enumeration. A partial transfer must conserve
		// both sample mass and size, including spare space in an already occupied sample slot.
		private static double MoveSampleContents(Sample sample, Drive destination)
		{
			double amount = destination.TransferableAmount(sample);
			if (!(amount > 0.0)) return 0.0;
			if (!destination.samples.TryGetValue(sample.subjectData, out Sample target))
			{
				target = new Sample(sample);
				destination.samples.Add(sample.subjectData, target);
			}
			double mass = sample.mass * (amount / sample.size);
			target.size += amount;
			target.mass += mass;
			sample.size -= amount;
			sample.mass -= mass;
			return amount;
		}

		// add science sample, creating new sample or incrementing existing one
		public bool Record_sample(SubjectData subjectData, double amount, double mass, bool useStockCrediting = false)
		{
			int currentSampleSlots = SamplesSize();
			if (sampleCapacity >= 0)
			{
				if (!samples.ContainsKey(subjectData) && currentSampleSlots >= sampleCapacity)
				{
					// can't take a new sample if we're already at capacity
					return false;
				}
			}

			Sample sample;
			if (samples.ContainsKey(subjectData) && sampleCapacity >= 0)
			{
				// test if adding the amount to the sample would exceed our capacity
				sample = samples[subjectData];

				int existingSampleSlots = Lib.SampleSizeToSlots(sample.size);
				int newSampleSlots = Lib.SampleSizeToSlots(sample.size + amount);
				if (currentSampleSlots - existingSampleSlots + newSampleSlots > sampleCapacity)
					return false;
			}

			// create new data or get existing one
			if (!samples.TryGetValue(subjectData, out sample))
			{
				sample = new Sample(subjectData, 0.0, useStockCrediting);
				sample.analyze = PreferencesScience.Instance.analyzeSamples;
				samples.Add(subjectData, sample);
			}

			// increase amount of data stored in the sample
			sample.size += amount;
			sample.mass += mass;

			// keep track of data collected
			subjectData.AddDataCollectedInFlight(amount);

			return true;
		}

		// remove science data, deleting the file when it is empty
		public void Delete_file(SubjectData subjectData, double amount = 0.0)
		{
			// get data
			File file;
			if (files.TryGetValue(subjectData, out file))
			{
				// decrease amount of data stored in the file
				if (amount == 0.0)
					amount = file.size;
				else
					amount = Math.Min(amount, file.size);

				file.size -= amount;

				// keep track of data collected
				subjectData.RemoveDataCollectedInFlight(amount);

				// remove file if empty
				if (file.size <= 0.0) files.Remove(subjectData);
			}
		}

		// remove science sample, deleting the sample when it is empty
		public double Delete_sample(SubjectData subjectData, double amount = 0.0)
		{
			// get data
			Sample sample;
			if (samples.TryGetValue(subjectData, out sample))
			{
				// decrease amount of data stored in the sample
				if (amount == 0.0)
					amount = sample.size;
				else
					amount = Math.Min(amount, sample.size);

				double massDelta = sample.mass * amount / sample.size;
				sample.size -= amount;
				sample.mass -= massDelta;

				// keep track of data collected
				subjectData.RemoveDataCollectedInFlight(amount);

				// remove sample if empty
				if (sample.size <= 0.0) samples.Remove(subjectData);

				return massDelta;
			}
			return 0.0;
		}

		// set analyze flag for a sample
		public void Analyze(SubjectData subjectData, bool b)
		{
			Sample sample;
			if (samples.TryGetValue(subjectData, out sample))
			{
				sample.analyze = b;
			}
		}

		// move all data to another drive
		public bool Move(Drive destination, bool moveSamples)
		{
			bool result = true;

			// copy files
			List<SubjectData> filesList = new List<SubjectData>();
			foreach (File file in files.Values)
			{
				double size = Math.Min(file.size, destination.FileCapacityAvailable());
				if (destination.Record_file(file.subjectData, size, true, file.useStockCrediting))
				{
					file.size -= size;
					file.subjectData.RemoveDataCollectedInFlight(size);

					if (file.size < double.Epsilon)
					{
						filesList.Add(file.subjectData);
					}
					else
					{
						result = false;
						break;
					}
				}
				else
				{
					result = false;
					break;
				}
			}
			foreach (SubjectData id in filesList) files.Remove(id);

			if (!moveSamples) return result;

			// move samples
			List<SubjectData> samplesList = new List<SubjectData>();
			foreach (Sample sample in samples.Values)
			{
				if (MoveSampleContents(sample, destination) <= 0.0 || sample.size > 0.0)
				{
					result = false;
					break;
				}
				samplesList.Add(sample.subjectData);
			}
			foreach (var id in samplesList) samples.Remove(id);

			return result; // true if everything was moved, false otherwise
		}

		public double FileCapacityAvailable()
		{
			if (dataCapacity < 0) return double.MaxValue;
			return Math.Max(dataCapacity - FilesSize(), 0.0); // clamp to 0 due to fp precision in FilesSize()
		}

		public double FilesSize()
		{
			double amount = 0.0;
			foreach (var p in files)
			{
				amount += p.Value.size;
			}
			return amount;
		}

		public double SampleCapacityAvailable(SubjectData subject = null)
		{
			if (sampleCapacity < 0) return double.MaxValue;

			double result = Lib.SlotsToSampleSize(sampleCapacity - SamplesSize());
			if (subject != null && samples.ContainsKey(subject))
			{
				int slotsForMyFile = Lib.SampleSizeToSlots(samples[subject].size);
				double amountLostToSlotting = Lib.SlotsToSampleSize(slotsForMyFile) - samples[subject].size;
				result += amountLostToSlotting;
			}
			return result;
		}

		public int SamplesSize()
		{
			int amount = 0;
			foreach (var p in samples)
			{
				amount += Lib.SampleSizeToSlots(p.Value.size);
			}
			return amount;
		}

		// return size of data stored in Mb (including samples)
		public string Size()
		{
			var f = FilesSize();
			var s = SamplesSize();
			var result = f > double.Epsilon ? Lib.HumanReadableDataSize(f) : "";
			if (result.Length > 0) result += " ";
			if (s > 0) result += Lib.HumanReadableSampleSize(s);
			return result;
		}

		public bool Empty()
		{
			return files.Count + samples.Count == 0;
		}

		// transfer data from a vessel to a drive
		public static bool Transfer(Vessel src, Drive dst, bool samples)
		{
			double dataAmount = 0.0;
			int sampleSlots = 0;
			foreach (var drive in GetDrives(src, true))
			{
				dataAmount += drive.FilesSize();
				sampleSlots += drive.SamplesSize();
			}

			if (dataAmount < double.Epsilon && (sampleSlots == 0 || !samples))
				return true;

			// get drives
			var allSrc = GetDrives(src, true);

			bool allMoved = true;
			foreach (var a in allSrc)
			{
				if (a.Move(dst, samples))
				{
					allMoved = true;
					break;
				}
			}

			return allMoved;
		}

		// transfer data from a drive to a vessel
		public static bool Transfer(Drive drive, Vessel dst, bool samples)
		{
			double dataAmount = drive.FilesSize();
			int sampleSlots = drive.SamplesSize();

			if (dataAmount < double.Epsilon && (sampleSlots == 0 || !samples))
				return true;

			// get drives
			var allDst = GetDrives(dst);

			bool allMoved = true;
			foreach (var b in allDst)
			{
				if (drive.Move(b, samples))
				{
					allMoved = true;
					break;
				}
			}

			return allMoved;
		}

		// transfer data between two vessels
		public static void Transfer(Vessel src, Vessel dst, bool samples)
		{
			double dataAmount = 0.0;
			int sampleSlots = 0;
			foreach (var drive in GetDrives(src, true))
			{
				dataAmount += drive.FilesSize();
				sampleSlots += drive.SamplesSize();
			}

			if (dataAmount < double.Epsilon && (sampleSlots == 0 || !samples))
				return;

			var allSrc = GetDrives(src, true);
			bool allMoved = false;
			foreach (var a in allSrc)
			{
				if (Transfer(a, dst, samples))
				{
					allMoved = true;
					break;
				}
			}

			// inform the user
			if (allMoved)
				Message.Post
				(
					Lib.HumanReadableDataSize(dataAmount) + " " + Local.Science_ofdatatransfer,
				 	Lib.BuildString(Local.Generic_FROM, " <b>", src.vesselName, "</b> ", Local.Generic_TO, " <b>", dst.vesselName, "</b>")
				);
			else
				Message.Post
				(
					Lib.Color(Lib.BuildString(Local.HardDrive_WARNING_title), Lib.Kolor.Red, true), //"WARNING: not everything copied"
					Lib.BuildString(Local.Generic_FROM, " <b>", src.vesselName, "</b> ", Local.Generic_TO, " <b>", dst.vesselName, "</b>")
				);
		}

		/// <summary> delete all files/samples in the drive</summary>
		public void DeleteDriveData()
		{
			foreach (File file in files.Values)
				file.subjectData.RemoveDataCollectedInFlight(file.size);

			foreach (Sample sample in samples.Values)
				sample.subjectData.RemoveDataCollectedInFlight(sample.size);

			files.Clear();
			samples.Clear();
		}

		/// <summary> delete all files/samples in the vessel drives</summary>
		public static void DeleteDrivesData(Vessel vessel)
		{
			foreach (PartData partData in vessel.KerbalismData().PartDatas)
			{
				if (partData.Drive != null)
				{
					partData.Drive.DeleteDriveData();
				}
			}
		}

		public static List<Drive> GetDrives (VesselData vd, bool includePrivate = false)
		{
			Profiler.BeginSample("Drive.GetDrives");
			List<Drive> drives = new List<Drive>();

			foreach (PartData partData in vd.PartDatas)
			{
				if (partData.Drive != null && (includePrivate || !partData.Drive.is_private))
				{
					drives.Add(partData.Drive);
				}
			}

			Profiler.EndSample();
			return drives;
		}

		public static List<Drive> GetDrives(Vessel v, bool includePrivate = false)
		{
			return GetDrives(v.KerbalismData(), includePrivate);
		}

		public static List<Drive> GetDrives(ProtoVessel pv, bool includePrivate = false)
		{
			return GetDrives(pv.KerbalismData(), includePrivate);
		}

		public static void GetCapacity(VesselData vesseldata, out double free_capacity, out double total_capacity)
		{
			free_capacity = 0;
			total_capacity = 0;
			if (Features.Science)
			{
				foreach (var drive in GetDrives(vesseldata))
				{
					if (drive.dataCapacity < 0 || free_capacity < 0)
					{
						free_capacity = -1;
					}
					else
					{
						free_capacity += drive.FileCapacityAvailable();
						total_capacity += drive.dataCapacity;
					}
				}

				if (free_capacity < 0)
				{
					free_capacity = double.MaxValue;
					total_capacity = double.MaxValue;
				}
			}
		}

		/// <summary> Get a drive for storing files. Will return null if there are no drives on the vessel </summary>
		public static Drive FileDrive(VesselData vesselData, double size = 0.0)
		{
			Drive result = null;
			foreach (var drive in GetDrives(vesselData))
			{
				if (result == null)
				{
					result = drive;
					if (size > 0.0 && result.FileCapacityAvailable() >= size)
						return result;
					continue;
				}

				if (size > 0.0 && drive.FileCapacityAvailable() >= size)
				{
					return drive;
				}

				// if we're not looking for a minimum capacity, look for the biggest drive
				if (drive.dataCapacity > result.dataCapacity)
				{
					result = drive;
				}
			}
			return result;
		}

		/// <summary> Get a drive for storing samples. Will return null if there are no drives on the vessel </summary>
		public static Drive SampleDrive(VesselData vesselData, double size = 0, SubjectData subject = null)
		{
			Drive result = null;
			foreach (var drive in GetDrives(vesselData))
			{
				if (result == null)
				{
					result = drive;
					continue;
				}

				double available = drive.SampleCapacityAvailable(subject);
				if (size > double.Epsilon && available < size)
					continue;
				if (drive.samples.ContainsKey(subject)) // Use the first drive that contains a matching subject, if one exists
				{
					result = drive;
					break;
				}
				if (available > result.SampleCapacityAvailable(subject))
					result = drive;
			}
			return result;
		}

		public Dictionary<SubjectData, File> files;      // science files
		public Dictionary<SubjectData, Sample> samples;  // science samples
		public Dictionary<string, bool> fileSendFlags; // file send flags
		public double dataCapacity;
		public int sampleCapacity;
		public string name = String.Empty;
		public bool is_private = false;
	}


} // KERBALISM
