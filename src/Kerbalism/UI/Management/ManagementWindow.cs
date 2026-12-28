using System;
using System.Linq;
using KERBALISM.KsmGui;
using KSP.UI.Screens;
using UnityEngine;
using UnityEngine.UI;

namespace KERBALISM
{
	internal sealed partial class ManagementWindow
	{
		internal enum Page { Fleet, Summary, Data, Control, Planner, Parameters, Details, Telemetry, Connection, Failures, Config, Log }
		private readonly KsmGuiWindow window;
		private readonly KsmGuiVerticalLayout fleetPane, detailPane;
		private readonly ManagementTable filters, fleet, menu, table;
		private readonly KsmGuiVerticalScrollView fleetScroll, scroll;
		private readonly ScrollRect fleetRect, scrollRect;
		private readonly ManagementPopup popup;
		private readonly Panel details = new Panel();
		private readonly Action openClassic, close;
		private readonly Action<Page, Guid> detach;
		private readonly UIData.WindowPlacement placement;
		private readonly bool editor;
		private Guid vesselId;
		private VesselData displayedVessel;
		private Page page;
		private float nextRefresh;
		private bool resetScroll, rebuildOnShow, restoringSelection;

		internal ManagementWindow(Action openClassic, Action close, Action destroyed,
			Action<Page, Guid> detach, UIData.WindowPlacement placement = null)
		{
			this.openClassic = openClassic;
			popup = new ManagementPopup(Dispatch);
			this.detach = detach;
			this.placement = placement;
			editor = Lib.IsEditor();
			page = editor ? Page.Planner : Page.Fleet;
			bool atTop = ApplicationLauncher.Instance.IsPositionedAtTop;
			TextAnchor anchor = placement != null ? TextAnchor.UpperLeft : atTop ? TextAnchor.UpperRight : TextAnchor.LowerRight;
			window = new KsmGuiWindow(KsmGuiWindow.LayoutGroupType.Vertical, isDraggable: placement != null,
				screenAnchor: anchor, windowPivot: anchor);
			this.close = placement == null ? close : () => { placement.reopen = false; window.Close(); };
			if (placement != null) window.TopTransform.anchoredPosition = new Vector2(placement.left, -placement.top);
			window.SizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
			window.OnClose = () => { popup.Close(); destroyed(); };
			if (!editor)
			{
				fleetPane = new KsmGuiVerticalLayout(window);
				fleetPane.SetLayoutElement(true);
				filters = CreateHeader(fleetPane);
				fleetScroll = new KsmGuiVerticalScrollView(fleetPane, 0, 0, 0, 0, 0);
				fleetRect = fleetScroll.TopObject.GetComponent<ScrollRect>();
				fleetRect.movementType = ScrollRect.MovementType.Clamped;
				fleet = new ManagementTable(fleetScroll, Dispatch);
			}
			detailPane = new KsmGuiVerticalLayout(window);
			detailPane.SetLayoutElement(true);
			menu = CreateHeader(detailPane);
			scroll = new KsmGuiVerticalScrollView(detailPane, 0, 0, 0, 0, 0);
			scroll.TopObject.GetComponent<Image>().color = Color.clear;
			scrollRect = scroll.TopObject.GetComponent<ScrollRect>();
			scrollRect.movementType = ScrollRect.MovementType.Clamped;
			table = new ManagementTable(scroll, Dispatch);
			window.Enabled = false;
		}

		private ManagementTable CreateHeader(KsmGuiVerticalLayout pane)
		{
			// Reserve the header's place above the scroll view before its first rows are populated.
			var header = new KsmGuiVerticalLayout(pane);
			header.SetLayoutElement(true);
			return new ManagementTable(header, Dispatch);
		}

		internal void ShowPage(Page target, Guid vessel)
		{
			BindVessel(editor || target == Page.Fleet ? Guid.Empty : vessel);
			restoringSelection = vesselId != Guid.Empty;
			if (editor) Navigate(target == Page.Parameters || target == Page.Details ? target : Page.Planner);
			else Navigate(vesselId == Guid.Empty ? Page.Fleet : IsVesselPage(target) ? target : Page.Summary);
		}

		private static bool IsVesselPage(Page target)
		{
			switch (target)
			{
				case Page.Summary:
				case Page.Telemetry:
				case Page.Connection:
				case Page.Config: return true;
				case Page.Control: return Features.Automation;
				case Page.Data: return Features.Science;
				case Page.Failures: return Features.Reliability;
				case Page.Log: return !PreferencesMessages.Instance.stockMessages;
				default: return false;
			}
		}

		private bool FollowActive
		{
			get => placement == null ? DB.ui.followActive : placement.followActive;
			set { if (placement == null) DB.ui.followActive = value; else placement.followActive = value; }
		}

		internal void CloseWindow() => window.Close();

		internal bool IsHovered => window.TopObject != null && window.TopObject.activeInHierarchy
			&& (popup.Hovered || RectTransformUtility.RectangleContainsScreenPoint(window.TopTransform, Input.mousePosition,
				KsmGuiMasterController.Instance.Canvas.worldCamera));

		internal void Display(bool visible)
		{
			if (window.Enabled != visible)
			{
				if (!visible) popup.Close();
				window.Enabled = visible;
				rebuildOnShow = visible;
				fileRates.Clear();
				nextRefresh = 0f;
			}
			if (!visible) return;
			if (!window.TopObject.activeInHierarchy) { popup.Close(); rebuildOnShow = true; return; }
			popup.Update();
			if (editor) Planner.Planner.Update();
			if (IsHovered) GameSettings.AXIS_MOUSEWHEEL.primary.scale = 0f;
			if (Time.unscaledTime >= nextRefresh) Refresh();
			if (detailPane.Enabled && !popup.Hovered) table.UpdateHover();
		}

		private void Dispatch(Action action)
		{
			if (action == null || !window.TopObject.activeInHierarchy) return;
			if (page != Page.Fleet && !editor && Resolve() != displayedVessel) { Refresh(); return; }
			action();
			nextRefresh = 0f;
		}

		private VesselData Resolve()
		{
			if (vesselId == Guid.Empty) return null;
			Vessel vessel = FlightGlobals.FindVessel(vesselId);
			return vessel != null && vessel.TryGetVesselData(out VesselData vd) && vd.IsSimulated ? vd : null;
		}

		private void Navigate(Page target)
		{
			if (page != target) fileRates.Clear();
			page = target;
			resetScroll = true;
			nextRefresh = 0f;
		}

		private void SelectVessel(VesselData vd)
		{
			if (vesselId == vd.VesselId && page != Page.Fleet) { Deselect(); return; }
			if (Lib.IsFlight() && FollowActive && !vd.Vessel.isActiveVessel) FollowActive = false;
			BindVessel(vd.VesselId);
			Navigate(page == Page.Fleet ? Page.Summary : page);
		}

		private void Deselect()
		{
			if (Lib.IsFlight()) FollowActive = false;
			BindVessel(Guid.Empty);
			Navigate(Page.Fleet);
		}

		private void BindVessel(Guid id)
		{
			popup.Close();
			details.Clear();
			restoringSelection = false;
			vesselId = id;
			crewPage = 0;
			selectedFiles.Clear();
			selectedSamples.Clear();
			fileRates.Clear();
			expandedDevices.Clear();
			closedDrives.Clear();
			closedSampleDrives.Clear();
			moveMessage = null;
			resetScroll = true;
		}

		private void Refresh()
		{
			nextRefresh = Time.unscaledTime + 0.35f;
			if (Lib.IsFlight() && FollowActive && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.id != vesselId
				&& FlightGlobals.ActiveVessel.TryGetVesselData(out VesselData active) && active.IsSimulated)
			{
				BindVessel(active.VesselId);
				if (page == Page.Fleet) Navigate(Page.Summary);
			}
			displayedVessel = editor ? null : Resolve();
			if (!editor && page != Page.Fleet && !IsVesselPage(page)) Navigate(Page.Summary);
			if (restoringSelection)
				restoringSelection = displayedVessel == null && DB.VesselDatas.Any(v => v.VesselId == vesselId && v.Vessel == null);
			if (!editor && displayedVessel == null && !restoringSelection && page != Page.Fleet)
			{
				BindVessel(Guid.Empty);
				Navigate(Page.Fleet);
			}

			float scale = Mathf.Max(0.1f, KsmGuiMasterController.Instance.Canvas.scaleFactor);
			bool atTop = ApplicationLauncher.Instance.IsPositionedAtTop;
			float clearance = 40f * GameSettings.UI_SCALE * GameSettings.UI_SCALE_APPS / scale;
			float sideOffset = placement != null ? 0f : atTop ? clearance : editor ? clearance * 1.65f : 0f;
			float width = Mathf.Min(PreferredWidth, Mathf.Max(80f, Screen.width / scale - sideOffset));
			bool dirty = rebuildOnShow || !Mathf.Approximately(window.TopTransform.rect.width, width);
			if (dirty) window.TopTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
			if (placement == null)
			{
				TextAnchor anchor = atTop ? TextAnchor.UpperRight : TextAnchor.LowerRight;
				if (window.TopTransform.pivot.y != (atTop ? 1f : 0f))
					window.TopTransform.SetAnchorsAndPosition(anchor, anchor);
				window.TopTransform.anchoredPosition = new Vector2(-sideOffset, atTop ? 0f : clearance);
			}
			float colScale = (width - 10f) / 360f;
			float available = Mathf.Max(40f, Screen.height / scale - 10f - (placement == null && !atTop ? clearance : 0f));
			bool hasDetails = editor || page != Page.Fleet;
			if (hasDetails != detailPane.Enabled) { detailPane.Enabled = hasDetails; dirty = true; }
			int fleetHeight = 0;
			if (!editor)
			{
				bool listAtTop = atTop || placement != null;
				if ((fleetPane.TopTransform.GetSiblingIndex() == 0) != listAtTop)
				{
					if (listAtTop) fleetPane.MoveAsFirstChild(); else detailPane.MoveAsFirstChild();
					dirty = true;
				}
				filters.ColumnScale = fleet.ColumnScale = colScale;
				filters.Begin();
				DrawFilters();
				filters.Finish();
				fleet.Begin();
				DrawFleet();
				fleet.Finish();
				float listLimit = hasDetails ? Mathf.Min(available * 0.32f, 250f) : available - filters.ContentHeight;
				fleetHeight = Math.Max(18, Math.Min(fleet.ContentHeight, Mathf.FloorToInt(Mathf.Min(DB.ui.managementHeight, listLimit))));
				dirty |= SizeScroll(fleetScroll, fleetRect, fleet.ContentHeight, fleetHeight);
				fleetHeight += filters.ContentHeight;
				dirty |= filters.LayoutChanged || fleet.LayoutChanged;
			}
			int detailHeight = 0;
			if (hasDetails)
			{
				menu.ColumnScale = table.ColumnScale = colScale;
				menu.Begin();
				DrawNavigation();
				menu.Finish();
				table.Begin();
				DrawPage();
				table.Finish();
				int viewport = Mathf.CeilToInt(Mathf.Max(16f, Mathf.Min(table.ContentHeight, DB.ui.managementHeight,
					available - fleetHeight - menu.ContentHeight)));
				dirty |= SizeScroll(scroll, scrollRect, table.ContentHeight, viewport);
				detailHeight = viewport + menu.ContentHeight;
				dirty |= menu.LayoutChanged || table.LayoutChanged;
			}
			if (placement != null)
			{
				Vector2 pos = window.TopTransform.anchoredPosition;
				placement.left = Mathf.Clamp(pos.x, 0f, Mathf.Max(0f, Screen.width / scale - width));
				placement.top = Mathf.Clamp(-pos.y, 0f, Mathf.Max(0f, available - fleetHeight - detailHeight));
				window.TopTransform.anchoredPosition = new Vector2(placement.left, -placement.top);
				placement.page = page;
				placement.vessel = vesselId;
			}
			if (dirty) window.RebuildLayout();
			rebuildOnShow = false;
			if (resetScroll && hasDetails)
			{
				scrollRect.StopMovement();
				scrollRect.verticalNormalizedPosition = 1f;
				scroll.Content.anchoredPosition = Vector2.zero;
			}
			resetScroll = false;
		}

		internal static float PreferredWidth => Mathf.Max(370f, 390f * Settings.UIPanelWidthScale);

		internal static bool SizeScroll(KsmGuiVerticalScrollView view, ScrollRect rect, int content, int height)
		{
			// KsmGui's default negative spacing lets the scrollbar overlap the last text column.
			rect.verticalScrollbarSpacing = 0f;
			bool changed = view.LayoutElement == null || view.LayoutElement.preferredHeight != height;
			if (changed) view.SetLayoutElement(true, false, -1, height, -1, height);
			bool overflow = content > height;
			if (rect.vertical != overflow)
			{
				rect.vertical = overflow;
				changed = true;
				if (!overflow) { rect.StopMovement(); view.Content.anchoredPosition = Vector2.zero; }
			}
			return changed;
		}

		private void DrawWindowHeader(ManagementTable strip, string title, Action dismiss)
		{
			string tip = Lib.IsFlight() && FollowActive ? title + "\n" + Local.Management_FollowActiveTip : title;
			strip.Line(22, true);
			strip.Cell(null, 22, Local.Management_Window, () => OpenOptions(strip.ClickedCell), Textures.KsmGuiTexHeaderArrowsDown, iconSize: 13);
			strip.Cell(Lib.Bold(title), tip: tip, click: () => OpenOptions(strip.ClickedCell), center: true);
			strip.Cell(null, 22, Local.SCIENCEARCHIVE_closebutton, dismiss, Textures.KsmGuiTexHeaderClose, iconSize: 15);
			strip.Line(2);
		}

		private void DrawNavigation()
		{
			string title = editor ? Local.Management_Prediction : displayedVessel?.Vessel.vesselName ?? Local.Management_Window;
			DrawWindowHeader(menu, title, editor || placement != null ? close : Deselect);
			menu.Line(21);
			if (editor)
			{
				Tab(Page.Planner, Local.Management_Summary, first: true);
				Tab(Page.Parameters, Local.Management_Parameters);
				Tab(Page.Details, Local.Management_Details);
			}
			else
			{
				Tab(Page.Summary, Local.Management_Summary, first: true);
				if (Features.Automation) Tab(Page.Control, Local.Management_Control);
				if (Features.Science) Tab(Page.Data, Local.Monitor_DATA);
				bool tool = page != Page.Summary && page != Page.Data && page != Page.Control;
				menu.Cell(null, 2);
				menu.Cell(Lib.Bold(ToolTitle(page).ToUpperInvariant()), tip: Local.Management_More,
					click: OpenDetailTools, center: true, icon: Textures.KsmGuiTexHeaderArrowsDown, iconSize: 11,
					fill: tool ? KsmGuiStyle.selectedBoxColor : KsmGuiStyle.boxColor);
			}
			menu.Line(4);
		}

		private void Tab(Page target, string title, bool first = false)
		{
			if (!first) menu.Cell(null, 2);
			menu.Cell(Lib.Bold(title.ToUpperInvariant()), click: () => Navigate(target), center: true,
				fill: page == target ? KsmGuiStyle.selectedBoxColor : KsmGuiStyle.boxColor);
		}

		private void OpenOptions(RectTransform anchor, bool showFilters = false)
		{
			popup.Open(anchor, item =>
			{
				if (showFilters) FilterOptions(item);
				if (!editor && Lib.IsFlight())
					item(Local.Management_FollowActive + "  " + (FollowActive ? Local.Generic_ON : Local.Generic_OFF),
						() => { FollowActive = !FollowActive; nextRefresh = 0f; });
				if (placement == null)
				{
					item(Local.Management_Detach, () => detach(page, vesselId));
					item(Local.Management_Classic, openClassic);
				}
				else item(Local.Management_Sticky + "  " + (placement.reopen ? Local.Generic_ON : Local.Generic_OFF), () => placement.reopen = !placement.reopen);
				item(Local.Management_Height + "  -", () => DB.ui.managementHeight = Math.Max(140, DB.ui.managementHeight - 65));
				item(Local.Management_Height + "  +", () => DB.ui.managementHeight = Math.Min(1600, DB.ui.managementHeight + 65));
				item(Local.SCIENCEARCHIVE_closebutton, close);
			});
		}

		private void Parameter(string label, string value, Action<int> change, string tip = null)
		{
			table.Line();
			table.Cell(label, 142, tip, wrap: true);
			table.Cell(null, 22, tip ?? label, () => change(-1), Textures.KsmGuiTexHeaderArrowsLeft);
			table.Cell(value, tip: tip, center: true, wrap: true, reservedWidth: 186);
			table.Cell(null, 22, tip ?? label, () => change(1), Textures.KsmGuiTexHeaderArrowsRight);
		}
	}
}
