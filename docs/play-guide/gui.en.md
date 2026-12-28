## Vessel management

Click the Kerbalism vessel button in flight, at the Space Center or in the Tracking Station. Click a vessel name in the list to open its details. Click the same name again or the **×** in the details header to return to the list. In a detached window, **×** closes the entire window.

- **Filters** lets you search, sort, show hidden vessels and reset the type filters. Click a type icon to toggle that type.
- Click the icon beside a vessel's name to pin it or see available actions. In the Tracking Station, tracking and termination use the stock controls and confirmation dialogs.
- **Summary** shows the link, environment, crew and resources. Hover over a resource for its capacity and the sources of its rate. Select the signal reading for the connection path or a storage reading for the data manager.
- **Control** groups repeated process controllers in manual mode. Expand a group to switch individual parts. The process limit and dump setting apply to the whole vessel. Use the arrows beside the device heading to edit scripts for individual devices.
- **Data** shows the storage installed on the vessel. You can also open it from the science review action on a drive. Click a file or sample icon to select it, then click the highlighted import icon on a destination drive. A partial transfer leaves the remainder selected. Samples require crew or permission to transfer samples without crew. Dedicated drives do not participate in these transfers.
- **More** opens telemetry, the radio link, failures, notification settings and the message log. Available pages depend on your profile and game settings.

The title menu lets you detach a window, follow the active vessel in flight or switch to **Classic UI**. To return, click **Vessel management** at the top of the classic window. The save remembers this choice. A detached window can also remember its position and reopen in the same scene.

## Body info
When in the tracking station or map view, press **B** to open the *body info window*. Here some information is shown about the body atmosphere and radiation environment, also the rendering of the radiation fields can be controlled here.

![](../assets/gui/body-info.png)

## Planner
A planner is provided in the editors to help design around the mechanics introduced in Kerbalism.

The calculations are done relative to a target body and situation, whether a star is visible or occluded and considering the number of crew currently assigned to the vessel (keep ALT pressed to consider the whole vessel crew capacity instead).

Open **Parameters** to adjust the target body, situation, altitude and sunlight. **Details** places the relevant analyses in a single scrollable view. Probes without seats skip stress, habitat and crew life expectancy estimates. Left-click the orbital altitude there to raise it or right-click to lower it.

In the classic planner, use the icons in the title bar.

Hover the mouse over an entry to show related tooltips with explanations and additional information.

![](../assets/gui/planner.png)

## Monitor
The sections below describe the classic interface. The same telemetry, science, device and configuration tools are available from vessel management.

The *vessel monitor* is available in the space center, the tracking station and in flight. It shows the state of your vessels and the Kerbals inside them.

![](../assets/gui/monitor.png)

The monitor will show a list of vessels, and a summary of its state represented with indicator icons.

From left to right:

- vessel name
- body name
- problem icons
- battery level
- supplies level
- reliability status
- signal status

Clicking on a vessel in the list will select it. The monitor will then show a panel about the vessel. Right-clicking anywhere in the monitor will de-select the vessel and return back to the vessel list view.

In the vessel details view, select what panel to display by left-clicking on the bottom menu entries. Middle-click on the menu entries instead to popout the panel as a window.

**Groups and Filtering**

The last bottom menu button in *vessel details* allows you to see and change the *group* a vessel is assigned to. When at least one of the vessels is assigned to a group, the *filter bar* will appear at the bottom of the monitor. Click on it and type a group to hide all vessels except the members of that group.

![](../assets/gui/monitor-filter.gif)

**Problem icons**

|  | sun-black |  | Vessel is not in direct sunlight |
| --- | --- | --- | --- |
|  | storm-yellow |  | Solar storm inbound |
|  | storm-red |  | Solar storm in progress |
|  | radiation-yellow |  | Exposed to intense radiation |
|  | radiation-red |  | Exposed to extreme radiation |
|  | health-yellow |  | Kerbal doesn't feel well |
|  | health-red |  | Kerbal is about to die |
|  | brain-yellow |  | Kerbal is stressed |
|  | brain-red |  | Kerbal is breaking down |
|  | recycle-yellow |  | CO2 level is above warning level |
|  | recycle-red |  | CO2 level is above danger level |
|  | plant-yellow |  | Greenhouse is not growing |

**Battery icon**

|  | battery-white |  | *ElectricCharge* above warning threshold |
| --- | --- | --- | --- |
|  | battery-yellow |  | *ElectricCharge* below warning threshold |
|  | battery-red |  | *ElectricCharge* is depleted |

**Supply icon**

|  | box-white |  | *Supply resources* above warning threshold |
| --- | --- | --- | --- |
|  | box-yellow |  | *Supply resources* below warning threshold |
|  | box-red |  | *Supply resources* are depleted |

**Reliability icon**

|  | wrench-white |  | No failures |
| --- | --- | --- | --- |
|  | wrench-yellow |  | One or more *malfunctions* |
|  | wrench-red |  | One or more *critical failures* |

**Signal icon**

|  | signal-white |  | Linked, telemetry only (rate above 5Kbps) |
| --- | --- | --- | --- |
|  | signal-cyan |  | Transmitting science |
|  | signal-yellow |  | Transmission rate below 5Kbps |
|  | signal-red |  | No signal / Blackout |

## Telemetry
This panel shows readings from the vessel, including crew vitals, resource supply levels, habitat and environmental information. 

![](../assets/gui/telemetry.png)

## File manager
This panel allows you to visualize files stored in the vessels hard drive, flag them for transmission or analysis, or delete them. Hovering over a file will display a tooltip with additional information.

![](../assets/gui/file-manager.png)

## Device manager
This panel will show the control status of all components in a vessel, it is also used as the editor for the automation scripts.

![](../assets/gui/dev-manager.png)

## Configuration manager
This panel allows you to set what messages will be shown for the vessel.

![](../assets/gui/config-man.png)
