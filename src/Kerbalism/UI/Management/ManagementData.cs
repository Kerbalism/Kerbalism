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
		private readonly HashSet<Sample> selectedSamples = new HashSet<Sample>();
		private readonly Dictionary<File, FileRate> fileRates = new Dictionary<File, FileRate>();
		private readonly HashSet<Drive> closedDrives = new HashSet<Drive>();
		private readonly HashSet<Drive> closedSampleDrives = new HashSet<Drive>();
		private string moveMessage;

		private struct FileRate
		{
			internal double time, size, rate;
		}

		private static bool CanMoveSamples(VesselData vd) => PreferencesScience.Instance.sampleTransfer || vd.CrewCount > 0;

		private void DrawData(VesselData vd)
		{
			var drives = Drive.GetDrives(vd, true);
			var storage = new StorageSummary(drives);
			table.Section(Local.Management_ScienceData);
			if (storage.HasFiles)
			{
				string files = storage.FileCount + " " + (storage.FileCount == 1 ? Local.Management_File : Local.Management_Files);
				table.Line(18, background: KsmGuiStyle.boxColor);
				table.Cell(files, 92, storage.DataTip);
				table.Cell(storage.Data, tip: storage.DataTip);
				table.Cell(ScienceValue(storage.FileScience), 86, storage.DataTip);
			}
			if (storage.HasSamples)
			{
				table.Line(18, background: KsmGuiStyle.boxColor);
				table.Cell(Local.Management_Samples, 92, storage.SampleTip);
				table.Cell(storage.Samples, tip: storage.SampleTip);
				table.Cell(ScienceValue(storage.SampleScience), 86, storage.SampleTip);
			}
			if (!storage.HasFiles && !storage.HasSamples)
				table.Field(Local.Management_Drives, Local.Generic_NONE);
			DrawTransmission(vd);

			// A docking, transmission or lab completion can invalidate a selection between refreshes.
			var liveFiles = new HashSet<File>(drives.SelectMany(d => d.files.Values));
			selectedFiles.IntersectWith(liveFiles);
			foreach (File old in fileRates.Keys.Where(f => !liveFiles.Contains(f)).ToList()) fileRates.Remove(old);
			closedDrives.RemoveWhere(d => !drives.Contains(d));
			closedSampleDrives.RemoveWhere(d => !drives.Contains(d));
			bool moveFiles = drives.Count(d => !d.is_private && d.dataCapacity != 0) > 1;
			bool moveSamples = CanMoveSamples(vd) && drives.Count(d => !d.is_private && d.sampleCapacity != 0) > 1;
			if (!moveFiles) selectedFiles.Clear();
			if (!moveSamples) selectedSamples.Clear();
			else if (selectedSamples.Count > 0) selectedSamples.IntersectWith(drives.SelectMany(d => d.samples.Values));
			if (!string.IsNullOrEmpty(moveMessage)) table.Paragraph(moveMessage);

			Sample active = null;
			double eta = double.NaN;
			bool analyzing = storage.SampleCount > 0 && Laboratory.TryGetAnalysisETA(vd.Vessel, out active, out eta);
			if (storage.HasFiles) DrawDrives(false, moveFiles);
			if (storage.HasSamples) DrawDrives(true, moveSamples);

			void DrawDrives(bool samples, bool movable)
			{
				table.Section(samples ? Local.Management_Samples : Local.Management_Drives, tip: samples ? storage.SampleTip : storage.DataTip);
				foreach (PartData part in vd.PartDatas)
				{
					Drive drive = part.Drive;
					if (drive == null) continue;
					bool empty = samples ? drive.samples.Count == 0 : drive.files.Count == 0;
					if (empty && (samples ? drive.sampleCapacity == 0 : drive.dataCapacity == 0)) continue;

					Action highlight = () => Highlighter.Set(part.FlightId, Color.cyan);
					bool selectable = movable && !drive.is_private;
					if (!DriveHeading(vd, drive, samples, empty, selectable, highlight)) continue;
					if (samples)
					{
						foreach (Sample sample in drive.samples.Values.OrderBy(s => s.subjectData.FullTitle))
							DrawSample(vd, drive, sample, analyzing && sample == active ? eta : double.NaN, selectable, highlight);
					}
					else
					{
						foreach (File file in drive.files.Values.OrderBy(f => f.subjectData.FullTitle))
							DrawFile(vd, drive, file, selectable, highlight);
					}
				}
			}
		}

		private void DrawTransmission(VesselData vd)
		{
			table.Section(Local.TELEMETRY_TRANSMISSION);
			string upload = vd.deviceTransmit ? Lib.Color(Local.Generic_ENABLED, Lib.Kolor.Green) : Lib.Color(Local.Generic_DISABLED, Lib.Kolor.Orange);
			OverviewRow(Local.Management_Upload, upload, Local.Management_Upload,
				Local.Management_Power, Lib.HumanOrSIRate(vd.TransmitPower, Lib.ECResID), click: () => ToggleUpload(vd));
			table.Field(Local.Management_MeasuredRate, vd.Connection.rate > 0
				? DataRate(vd.TransmitRate) + " / " + DataRate(vd.Connection.rate) : Lib.Color(Local.Management_NoDataLink, Lib.Kolor.Yellow));
			table.Field(Local.Management_TotalSent, DataSize(vd.DataTransmitted) + " · " + ScienceValue(vd.scienceTransmitted),
				Local.Management_TotalSentTip);
			foreach (File file in vd.filesTransmitted)
			{
				if (file.StreamedRate > 0) Transmission(file, file.StreamedRate, Local.Management_Streamed);
				double fromDisk = file.transmitRate - file.StreamedRate;
				if (fromDisk > 0) Transmission(file, fromDisk, Lib.HumanReadableCountdown(file.size / fromDisk));
			}
		}

		private bool DriveHeading(VesselData vd, Drive drive, bool samples, bool empty, bool movable, Action highlight)
		{
			var closed = samples ? closedSampleDrives : closedDrives;
			bool collapsed = closed.Contains(drive);
			string name = drive.name + (drive.is_private ? " · " + Local.Management_Dedicated : string.Empty);
			Action toggle = empty ? null : (Action)(() => { if (!closed.Remove(drive)) closed.Add(drive); });
			table.Line(20, background: KsmGuiStyle.selectedBoxColor);
			table.Cell(name, tip: name, click: toggle, icon: empty ? null : ManagementIcons.Foldout(!collapsed), iconSize: 12,
				hover: highlight, wrap: true, reservedWidth: movable ? 172 : 150);
			string capacity = samples
				? SampleCapacity(drive.SamplesSize(), drive.sampleCapacity)
				: DataSize(drive.FilesSize()) + " / " + (drive.dataCapacity < 0 ? Local.HardDrive_Capacityunlimited : DataSize(drive.dataCapacity));
			table.Cell(capacity, 150, tip: empty ? (samples ? Local.FILEMANAGER_nosamples : Local.FILEMANAGER_nofiles) : capacity,
				click: toggle, hover: highlight);
			if (movable)
			{
				bool canImport = samples ? selectedSamples.Any(s => drive.TransferableAmount(s) > 0)
					: selectedFiles.Any(f => drive.TransferableAmount(f) > 0);
				bool selectedElsewhere = samples ? selectedSamples.Any(s => !drive.samples.ContainsValue(s))
					: selectedFiles.Any(f => !drive.files.ContainsValue(f));
				string tip = canImport ? Local.Management_MoveHere : selectedElsewhere ? Local.Management_MovedPartial : Local.Management_SelectForTransfer;
				table.Cell(null, 22, tip, canImport ? (Action)(() => MoveSelected(vd, drive, samples)) : null,
					ManagementIcons.Get("import-32"), canImport ? Color.cyan : Color.gray, hover: highlight);
			}
			return !empty && !collapsed;
		}

		private void DrawSample(VesselData vd, Drive drive, Sample sample, double eta, bool selectable, Action highlight)
		{
			var subject = sample.subjectData;
			string tip = subject.FullTitle + "\n" + ScienceValue(subject.ScienceValue(sample.size, true)) + "\n" + sample.resultText;
			bool analyzing = !double.IsNaN(eta);
			if (analyzing) tip += "\n" + Local.FILEMANAGER_AnalysisETA.Format(Lib.HumanReadableCountdown(eta));
			table.Line(32);
			table.Cell(null, 21, selectable ? Local.Management_SelectForTransfer : tip, !selectable ? null : (Action)(() =>
			{
				if (!selectedSamples.Remove(sample)) selectedSamples.Add(sample);
				moveMessage = null;
			}), ManagementIcons.Get("sample-32"), selectedSamples.Contains(sample) ? Color.cyan : Color.white, hover: highlight);
			table.Cell(subject.ExperimentTitle + "\n<size=10>" + subject.SituationTitle + "</size>",
				tip: tip, hover: highlight, wrap: true, reservedWidth: 213);
			table.Cell(Lib.HumanReadableMass(sample.mass), 70, tip, hover: highlight);
			table.Cell(analyzing ? Lib.HumanReadableCountdown(eta) : Lib.HumanReadableSampleSize(sample.size), 80, tip, hover: highlight);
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

		private void Transmission(File file, double rate, string state)
		{
			table.Line();
			table.Cell(file.subjectData.FullTitle, icon: ManagementIcons.Get("transmit-32"), wrap: true, reservedWidth: 185);
			table.Cell(Lib.HumanReadableDataRate(rate), 95);
			table.Cell(state, 90);
		}

		private void DrawFile(VesselData vd, Drive drive, File file, bool selectable, Action highlight)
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
			table.Cell(null, 21, selectable ? Local.Management_SelectForTransfer : tip, !selectable ? null : (Action)(() =>
			{
				if (!selectedFiles.Remove(file)) selectedFiles.Add(file);
				moveMessage = null;
			}), ManagementIcons.Get("file-32"), selectedFiles.Contains(file) ? Color.cyan : Color.white, hover: highlight);
			table.Cell(subject.ExperimentTitle + "\n<size=10>" + subject.SituationTitle + "</size>",
				tip: tip, hover: highlight, wrap: true, reservedWidth: 191);
			table.Cell(Lib.HumanReadableDataSize(file.size) + "\n<size=10>" + fraction + "</size>", 66, tip, hover: highlight);
			string change = double.IsNaN(rate) ? "—" : rate == 0 ? Local.TELEMETRY_nochange :
				(rate > 0 ? "+" : "-") + Lib.HumanReadableDataRate(Math.Abs(rate));
			table.Cell(Lib.HumanReadableScience(value) + "\n<size=10>" + change + "</size>", 62, Local.Management_NetRate, hover: highlight);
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

		private void MoveSelected(VesselData vd, Drive destination, bool samples)
		{
			if (!Owns(vd, destination) || destination.is_private || (samples && !CanMoveSamples(vd))) return;
			int attempted = 0;
			bool partial = false;
			double totalMoved = 0, massMoved = 0;
			foreach (Drive source in Drive.GetDrives(vd))
			{
				if (source == destination) continue;
				if (samples)
				{
					foreach (Sample sample in source.samples.Values.Where(selectedSamples.Contains).ToList())
					{
						attempted++;
						double mass = sample.mass;
						totalMoved += source.MoveSample(sample, destination);
						massMoved += mass - sample.mass;
						if (sample.size == 0) selectedSamples.Remove(sample);
						else partial = true;
					}
					continue;
				}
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
			moveMessage = attempted == 0 ? Local.Management_SelectForTransfer
				: Local.Management_Moved + "  " + (samples && massMoved > 0 ? Lib.HumanReadableMass(massMoved) : DataSize(totalMoved));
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
