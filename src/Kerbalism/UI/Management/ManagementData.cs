using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using KERBALISM.KsmGui;

namespace KERBALISM
{
	internal sealed partial class ManagementWindow
	{
		private readonly HashSet<File> selectedFiles = new HashSet<File>();
		private readonly Dictionary<File, FileRate> fileRates = new Dictionary<File, FileRate>();
		private readonly HashSet<Drive> closedDrives = new HashSet<Drive>();
		private string moveMessage;

		private struct FileRate
		{
			internal double time, size, rate;
		}

		private void DrawData(VesselData vd)
		{
			var drives = Drive.GetDrives(vd, true);
			var storage = new StorageSummary(drives);
			table.Section(Local.Management_ScienceData);
			table.Line(18);
			table.Cell(Lib.Bold(Local.Management_Drives), 60, storage.DataTip);
			table.Cell(storage.FileCount + " " + (storage.FileCount == 1 ? Local.Management_File : Local.Management_Files) + " - " + storage.Data + " - " + ScienceValue(storage.FileScience), tip: storage.DataTip);
			if (storage.SampleCount > 0)
			{
				table.Line(18);
				table.Cell(Lib.Bold(Local.Management_Samples), 60, storage.SampleTip);
				table.Cell(storage.Samples + " - " + ScienceValue(storage.SampleScience), tip: storage.SampleTip);
			}
			if (vd.filesTransmitted.Count > 0) table.Section(Local.TELEMETRY_TRANSMISSION);
			else table.Line(13);
			string uploadTip = Local.Management_Upload + "  " + (vd.deviceTransmit ? Local.Generic_ENABLED : Local.Generic_DISABLED)
				+ "\n" + Local.Management_MeasuredRate;
			table.Line(16, background: KsmGuiStyle.boxColor);
			table.Cell(Local.Module_Experiment_Specifics_info2, 120, uploadTip, () => ToggleUpload(vd), center: true);
			table.Cell(Local.Management_Power, 100, center: true);
			table.Cell(Local.Management_TotalSent, tip: Local.Management_TotalSentTip, center: true);
			table.Line(16, background: KsmGuiStyle.boxColor);
			table.Cell(DataRate(vd.TransmitRate) + " / " + DataRate(vd.Connection.rate), 120, uploadTip, () => ToggleUpload(vd), center: true);
			table.Cell(Lib.HumanOrSIRate(vd.TransmitPower, Lib.ECResID), 100, center: true);
			table.Cell(DataSize(vd.DataTransmitted) + " / " + ScienceValue(vd.scienceTransmitted), tip: Local.Management_TotalSentTip, center: true);
			foreach (File file in vd.filesTransmitted)
			{
				if (file.StreamedRate > 0) Transmission(file, file.StreamedRate, Local.Management_Streamed);
				double fromDisk = file.transmitRate - file.StreamedRate;
				if (fromDisk > 0) Transmission(file, fromDisk, Lib.HumanReadableCountdown(file.size / fromDisk));
			}

			var liveFiles = new HashSet<File>(drives.SelectMany(d => d.files.Values));
			selectedFiles.IntersectWith(liveFiles);
			foreach (File old in fileRates.Keys.Where(f => !liveFiles.Contains(f)).ToList()) fileRates.Remove(old);
			closedDrives.RemoveWhere(d => !drives.Contains(d));
			table.Section(Local.Management_Drives);
			if (!string.IsNullOrEmpty(moveMessage)) { table.Line(); table.Cell(moveMessage); }
			foreach (Drive drive in drives)
			{
				if (drive.dataCapacity == 0 && drive.files.Count == 0) continue;
				bool collapsed = closedDrives.Contains(drive);
				table.Line(18, background: Color.black);
				string name = drive.name + (drive.is_private ? " · " + Local.Management_Dedicated : string.Empty);
				Action toggle = null;
				if (drive.files.Count != 0)
					toggle = () => { if (!closedDrives.Remove(drive)) closedDrives.Add(drive); };
				table.Cell(name, tip: name, click: toggle, icon: toggle == null ? null : ManagementIcons.Foldout(!collapsed), iconSize: 12);
				string capacity = drive.dataCapacity < 0 ? "∞" : DataSize(drive.dataCapacity);
				string contents = drive.files.Count == 0 ? Local.HardDrive_Dataempty + ", " + Local.HardDrive_Capacity + "  " + capacity
					: DataSize(drive.FilesSize()) + " / " + capacity;
				table.Cell(contents, 150, contents);
				if (!drive.is_private)
					table.Cell(null, 18, Local.Management_MoveHere, selectedFiles.Count == 0 ? null : (Action)(() => MoveSelected(vd, drive)),
						ManagementIcons.Get("import-32"), iconSize: 16);
				if (collapsed) continue;
				foreach (File file in drive.files.Values.OrderBy(f => f.subjectData.FullTitle))
					DrawFile(vd, drive, file);
			}
			table.Section(Local.Management_Samples, tip: storage.SampleTip);
			Sample active = null;
			double eta = double.NaN;
			bool analyzing = storage.SampleCount > 0 && Laboratory.TryGetAnalysisETA(vd.Vessel, out active, out eta);
			foreach (Drive drive in drives)
			{
				if (drive.samples.Count == 0) continue;
				table.Section(drive.name);
				foreach (Sample sample in drive.samples.Values.OrderBy(s => s.subjectData.FullTitle))
				{
					var subject = sample.subjectData;
					string tip = subject.FullTitle + "\n" + Lib.HumanReadableScience(subject.ScienceValue(sample.size, true)) + "\n" + sample.resultText;
					if (analyzing && sample == active) tip += "\n" + Local.FILEMANAGER_AnalysisETA.Format(Lib.HumanReadableCountdown(eta));
					table.Line(30);
					table.Cell(subject.ExperimentTitle + "\n<size=10>" + subject.SituationTitle + "</size>", tip: tip, icon: ManagementIcons.Get("sample-32"));
					table.Cell(Lib.HumanReadableMass(sample.mass), 70, tip);
					table.Cell(analyzing && sample == active ? Lib.HumanReadableCountdown(eta) : Lib.HumanReadableSampleSize(sample.size), 80, tip);
					table.Cell(null, 21, Local.FILEMANAGER_analysis, () =>
					{
						if (Owns(vd, drive) && drive.samples.TryGetValue(subject, out Sample current) && current == sample)
							drive.Analyze(subject, !sample.analyze);
					}, ManagementIcons.Get("lab-32"), sample.analyze ? Color.cyan : Color.gray);
					table.Cell(null, 21, Local.FILEMANAGER_Dumpsample, () => ConfirmDelete(subject, true, () =>
					{
						if (Owns(vd, drive) && drive.samples.TryGetValue(subject, out Sample current) && current == sample)
							drive.Delete_sample(subject);
					}), ManagementIcons.Get("delete-32"), Color.red);
				}
			}
		}

		private void Transmission(File file, double rate, string state)
		{
			table.Line();
			table.Cell(file.subjectData.FullTitle, icon: ManagementIcons.Get("transmit-32"));
			table.Cell(Lib.HumanReadableDataRate(rate), 95);
			table.Cell(state, 90);
		}

		private void DrawFile(VesselData vd, Drive drive, File file)
		{
			SubjectData subject = file.subjectData;
			double time = vd.ScienceElapsedSeconds;
			if (!fileRates.TryGetValue(file, out FileRate reading))
				fileRates[file] = reading = new FileRate { time = time, size = file.size, rate = double.NaN };
			else if (time > reading.time)
			{
				reading.rate = (file.size - reading.size) / (time - reading.time);
				reading.time = time;
				reading.size = file.size;
				fileRates[file] = reading;
			}
			double rate = reading.rate;
			double value = subject.ScienceValue(file.size, true);
			string tip = subject.FullTitle + "\n" + Lib.HumanReadableDataSize(file.size) + " / " + Lib.HumanReadableDataSize(subject.ExpInfo.DataSize)
				+ "\n" + Lib.HumanReadableScience(value) + " / " + Lib.HumanReadableScience(subject.ScienceRemainingToRetrieve)
				+ "\n" + Local.SCIENCEARCHIVE_RnD_desc + "  " + Lib.HumanReadableScience(subject.ScienceRetrievedInKSC) + "\n" + file.resultText;
			string fraction = subject.ExpInfo.DataSize > 0 ? (file.size / subject.ExpInfo.DataSize).ToString("P1") : "—";
			bool send = drive.GetFileSend(subject.Id);
			table.Line(32);
			table.Cell(null, 21, Local.Management_SelectFile, drive.is_private ? null : (Action)(() =>
			{
				if (!selectedFiles.Remove(file)) selectedFiles.Add(file);
				moveMessage = null;
			}), ManagementIcons.Get("file-32"), selectedFiles.Contains(file) ? Color.cyan : Color.white);
			table.Cell(subject.ExperimentTitle + "\n<size=10>" + subject.SituationTitle + "</size>", tip: tip);
			table.Cell(Lib.HumanReadableDataSize(file.size) + "\n<size=10>" + fraction + "</size>", 66, tip);
			string change = double.IsNaN(rate) ? "—" : rate == 0 ? Local.TELEMETRY_nochange :
				(rate > 0 ? "+" : "-") + Lib.HumanReadableDataRate(Math.Abs(rate));
			table.Cell(Lib.HumanReadableScience(value) + "\n<size=10>" + change + "</size>", 62, Local.Management_NetRate);
			table.Cell(null, 21, Local.FILEMANAGER_send, () =>
			{
				if (Owns(vd, drive) && drive.files.TryGetValue(subject, out File current) && current == file)
					drive.Send(subject.Id, !drive.GetFileSend(subject.Id));
			}, ManagementIcons.Get("transmit-32"), send ? Color.cyan : Color.gray);
			table.Cell(null, 21, Local.FILEMANAGER_Delete, () => ConfirmDelete(subject, false, () =>
			{
				if (Owns(vd, drive) && drive.files.TryGetValue(subject, out File current) && current == file)
					drive.Delete_file(subject);
			}), ManagementIcons.Get("delete-32"), Color.red);
		}

		private bool Owns(VesselData vd, Drive drive) => CanAccess(vd) && vd.PartDatas.Any(p => p.Drive == drive);

		private void MoveSelected(VesselData vd, Drive destination)
		{
			if (!Owns(vd, destination)) return;
			int attempted = 0;
			bool partial = false;
			double totalMoved = 0;
			foreach (Drive source in Drive.GetDrives(vd))
			{
				if (source == destination) continue;
				foreach (File file in source.files.Values.Where(selectedFiles.Contains).ToList())
				{
					attempted++;
					totalMoved += source.MoveFile(file, destination);
					if (file.size == 0) selectedFiles.Remove(file);
					else partial = true;
					fileRates.Remove(file);
					if (destination.files.TryGetValue(file.subjectData, out File target)) fileRates.Remove(target);
				}
			}
			moveMessage = attempted == 0 ? Local.Management_SelectFile
				: Local.Management_Moved + "  " + Lib.HumanReadableDataSize(totalMoved);
			if (partial) moveMessage += " · " + Local.Management_MovedPartial;
		}

		private static void ConfirmDelete(SubjectData subject, bool sample, Action delete)
		{
			Lib.Popup(Local.FILEMANAGER_Warning_title,
				(sample ? Local.FILEMANAGER_DumpConfirm : Local.FILEMANAGER_DeleteConfirm).Format(subject.FullTitle),
				new DialogGUIButton(sample ? Local.FILEMANAGER_DumpConfirm_button1 : Local.FILEMANAGER_DeleteConfirm_button1, () => delete()),
				new DialogGUIButton(sample ? Local.FILEMANAGER_DumpConfirm_button2 : Local.FILEMANAGER_DeleteConfirm_button2, () => { }));
		}
	}
}
