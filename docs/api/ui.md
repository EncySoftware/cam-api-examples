# ENCY CAM API — UI Domain

This document covers the in-process UI interfaces: the main application window, the 3D viewport, the view cube, custom 3D rendering, the context-menu extensions, and the dialog helpers.

Automation of the interface (the tree of the windows and elements of ENCY, their snapshots, actions and change events — `ICamApiApplicationMainForm.UiAutomation`) has its own page: [ui-automation.md](ui-automation.md).

---

## Table of Contents

1. [ICamApiApplicationMainForm — main window](#icamapiapplicationmainform)
2. [ICamApiInstanceTag — badge of this instance](#icamapiinstancetag)
3. [ICamApiInterfaceText — interface texts under the cursor](#icamapiinterfacetext)
4. [ICamApiIconManager — inspector icons](#icamapiiconmanager)
5. [ICamApiVisibilityManager — scene object visibility](#icamapivisibilitymanager)
6. [ICamApiFiltersManager — geometry selection filters](#icamapifiltersmanager)
7. [ICamApiTheme — active UI theme and palette](#icamapitheme)
8. [ICamApiProgressIndicator — status-bar progress](#icamapiprogressindicator)
9. [ICamApiVerifyCompareManager — deviation compare mode](#icamapiverifycomparemanager)
10. [ICamApiScriptEditor — Script IDE](#icamapiscripteditor)
11. [ICamApiViewPort — 3D viewport](#icamapiviewport)
12. [ICamApiViewCube — view orientation](#icamapiviewcube)
13. [Custom 3D rendering — visual objects, meshes, gizmos, dimensions](#custom-3d-rendering)
14. [Context-menu extensions](#context-menu-extensions)
15. [ICAMAPI_UIDialogsHelper — dialogs and message boxes](#icamapi_uidialogshelper)
16. [SimplePropIterator — inspector dialog pattern](#simplepropiterator)
17. [CamApiInspectorWindow — the easy dialog pattern](#camapiinspectorwindow)

---

## ICamApiApplicationMainForm

Represents the main ENCY application window. Obtained from `ICamApiApplication.MainForm` (helper `appCom.MainForm()`). Helper class: `ApplicationMainFormHelper`; most methods below have a helper of the same name that throws on `rsError` instead of returning a status.

### Properties

| Property | Type | Access | Description |
|---|---|---|---|
| `MainViewPort` | `ICamApiViewPort*` | R | The main 3D viewport. Helper: `mainFormCom.MainViewPort()` |
| `MainWindowHandle` | `int64` | R | Win32 HWND of the main window, suitable for use as a parent for child windows. Helper: `mainFormCom.MainWindowHandle()` |
| `ActiveClientRect` | `TCamApiRect` | R | The area the 3D view occupies (without side panels, toolbars and title bar), in **client pixels of the main window**. Translate it with `ClientToScreen`, e.g. to position an overlay window over the 3D view. Helper: `mainFormCom.ActiveClientRect()` |
| `VisibilityManager` | `ICamApiVisibilityManager*` | R | Per-work-mode visibility of 3D scene objects — see [below](#icamapivisibilitymanager). Helper: `mainFormCom.GetVisibilityManager()` |
| `FiltersManager` | `ICamApiFiltersManager*` | R | Geometry selection filters — see [below](#icamapifiltersmanager). Helper: `mainFormCom.GetFiltersManager()` |
| `HotkeyManager` | `ICamApiHotkeyManager*` | R | Manager for plugin-registered global keyboard shortcuts — same instance as `application.HotkeyManager`; see [application.md → Plugin hotkeys](application.md#plugin-hotkeys). Helper: `mainFormCom.GetHotkeyManager()` |
| `VerifyCompareManager` | `ICamApiVerifyCompareManager*` | R | Controls the "Verify compare" mode (machining result vs part, colored by deviation). Helper: `mainFormCom.GetVerifyCompareManager()` — see [below](#icamapiverifycomparemanager) |
| `GlobalMachineEvaluator` | `ICamApiMachineEvaluator*` | R | Evaluator of the machine as it is shown in the main window: its axes stand where the machine is drawn right now and move with the simulation. `GetCurrentWorkpieceCSWorldMatrix()` of it places the scene (the geometry model) in the machine. Shared with the application: read from it, do not move its axes. Null when the project has no machine to show. Helper: `mainFormCom.GlobalMachineEvaluator()` — see [tools-machine.md](tools-machine.md#icamapimachineevaluator) |
| `InstanceTag` | `ICamApiInstanceTag*` | R | Badge of this instance in the header of the main window — see [below](#icamapiinstancetag). Helper: `mainFormCom.GetInstanceTag()` |
| `IconManager` | `ICamApiIconManager*` | R | Icons the main window draws — see [below](#icamapiiconmanager). Null in an application without the ENCY interface. Helper: `mainFormCom.GetIconManager()` |
| `ActiveMainTabId` | `string` | R | Id of the active main tab: `"model"`, `"machining"` or `"simulation"` for the built-in tabs (constants `MainTabIds.Model` / `.Machining` / `.Simulation`), the `IExtensionTypeInfo.Id` for the tab of a `main_tab` extension; empty when the application has no main tabs or has not shown a tab yet. While the tab is being switched it may already give the new tab before the event comes. Helper: `mainFormCom.ActiveMainTabId()` |
| `UiAutomation` | `ICamApiUiAutomation*` | R | Automation of the interface of this instance: the tree of its windows and elements, their snapshots, the actions a user does with them and the events of their changes — see [ui-automation.md](ui-automation.md). Helper: `mainFormCom.GetUiAutomation()` (a null wrapper when the application has none) |

### TCamApiRect

Rectangle in integer pixels; the coordinate system depends on the member that produces or takes it.

| Field | Type | Description |
|---|---|---|
| `Left` | `integer` | Distance from the left edge of the reference area |
| `Top` | `integer` | Distance from the top edge of the reference area |
| `Width` | `integer` | Width in pixels |
| `Height` | `integer` | Height in pixels |

### Methods — visibility and state

| Method | Description |
|---|---|
| `GetVisible() → boolean` | Whether the main window is visible: `false` before it is shown, after it is closed and while the tab of this instance is in the background. Changes come to `ICamApiHandlerApplicationMainFormIsVisibleChanged`. Helper: `mainFormCom.GetVisible()` |
| `GetUiInfo() → ICamApiMainFormUiInfo*` | Returns a snapshot of the current UI state (see below). Helper: `mainFormCom.GetUiInfo()` |
| `BeginFreeze(freezeType)` | Freezes the main window: the user cannot interact with it. `TFreezeInterfaceType`: `afiiGeneral` (most of the interface items), `afiiGraphicWindow` (the graphic window), `afiiAllowChangeSelection` (whether selecting/deselecting is allowed). Helper: `mainFormCom.BeginFreeze(freezeType)` |
| `EndFreeze()` | Unfreezes the main window. Helper: `mainFormCom.EndFreeze()` |
| `ClientToScreen(r) → TCamApiRect` | Translates a rectangle from main-window client coordinates to screen (desktop) coordinates. Helper: `mainFormCom.ClientToScreen(r)` |
| `ScreenToClient(r) → TCamApiRect` | Translates a rectangle from screen coordinates to main-window client coordinates. Helper: `mainFormCom.ScreenToClient(r)` |
| `SetActiveMainTab(tabId, out TResultStatus)` | Makes the main tab with that id active, as the user does. `tabId` is `"model"`, `"machining"`, `"simulation"` or the id of a `main_tab` extension. The synchronous handlers of `ICamApiHandlerApplicationMainFormActiveMainTabChanged` are called before the call returns; if the tab is already active, nothing happens and no event comes. `rsError`, and the active tab stays, when there is no such tab, the main tabs are locked now (a project is being opened, the toolpath is being calculated, a modal window is open, the tab is being switched), or the tab has not become active. Helper: `mainFormCom.SetActiveMainTab(tabId)` |
| `GetTechnologyForm(out TResultStatus) → ICamApiTechnologyForm*` | UI of the technology. `ICamApiTechnologyForm` has no members in this API version. Helper: `mainFormCom.GetTechnologyForm()` |
| `RunHelpMenuItem(extensionId, out TResultStatus)` | Clicks the item of a `help_menu_item` extension in the help menu the way the user does: ENCY loads the extension, calls `IExtensionHelpMenuItem.Run` and frees the extension; the call returns when `Run` returns. ENCY shows a failure in its notifications, as after the click; a library refused for want of a license offers its page in the Extension Store. `rsError` when there is no enabled `help_menu_item` extension with the id, the extension is not loaded, or its `Run` fails. The ids are those of [`GetUiHelpMenuItems`](#icamapimainformuiinfo--ui-state-snapshot). Helper: `mainFormCom.RunHelpMenuItem(extensionId)` |
| `RegisterHandler(handlerIdent, handler, events, out TResultStatus)` / `UnregisterHandler(handlerIdent, out TResultStatus)` | Subscribe to / unsubscribe from the main-window events — see [below](#main-form-event-handlers). Helper: `mainFormCom.UnregisterHandler(handlerIdent)` |

### Methods — project management (UI-level)

These methods trigger the same actions as the corresponding toolbar buttons, including confirmation dialogs where applicable.

| Method | Description |
|---|---|
| `OpenProject(fileName, out TResultStatus)` | **Deprecated** — use [`ICamApiApplication.OpenProjectFile`](application.md#opening-a-project): its Cancel of the user is no error. Opens the file in this instance in place of the current project. When the current project has unsaved changes, ENCY asks whether to save them, as when the user opens a project: **Cancel** leaves the current project open, and the call ends with `rsError`; in a `/JOB_MODE` run the current project closes without saving. `rsError` also names the other reasons the file is not opened: the file is missing or not a project, opening a project is not available now. ENCY adds the project to the list of recent projects as when the user opens it, but not in a `/JOB_MODE` run; to decide that per call, use `ICamApiApplication.OpenProject`. Helper: `mainFormCom.OpenProject(fileName)` (throws on `rsError`) |
| `OpenProjectSnap(fileName, snapName, out TResultStatus)` | **Deprecated** — use `ICamApiApplication.OpenProjectFile` with `SnapName`. Same as `OpenProject`, for a specific snapshot of a project. Helper: `mainFormCom.OpenProjectSnap(fileName, snapName)` |
| `SaveCurrentProject(out TResultStatus)` | Saves in-place |
| `SaveCurrentProjectAs(out TResultStatus)` | Shows Save As dialog |
| `SaveProjectAs(fileName)` | Saves to a specified path without dialog |
| `SaveProject()` | Saves without dialog |
| `ExportCurrentProject(out TResultStatus)` | Exports with all snapshots |
| `ExportProjectWithHistory(fileName)` | Saves with full snapshot history |
| `ExportDrillPoints(fileName)` | Exports selected drill operation points |
| `CreateNewProject(out TResultStatus)` | Replaces the current project with a new one |
| `SaveAsMachineSetup(fileName)` | Saves current project as a machine setup file |
| `ImportMachineSetup(fileName)` | Imports a machine setup |
| `ExportSimulationResults(fileName)` | Exports simulation results |
| `ShowExportGlbDialog(out TResultStatus)` | Shows the GLB export panel in the 3D view, as the "Export GLB..." item of the Save button does: the user picks the file and what to include, starts the export and follows its progress. Returns at once, without waiting for the export. `rsError` when GLB export is not available (for example the license does not allow export) or the 3D view is not ready. Helper: `mainFormCom.ShowExportGlbDialog()` |
| `RefreshGeomModelView(out TResultStatus)` | Refreshes how the geometry model is shown, as ENCY does after its own import: scene bounds, geometry tree, zoom to fit the whole scene. Call it after importing geometry through the API, otherwise the new geometry may stay off screen until the user touches the view. Helper: `mainFormCom.RefreshGeomModelView()` |
| `ShowToolWindow(toolID, out TResultStatus)` | Shows the window with the machining tools of the project and selects the tool in it — use it after importing a tool, so the user sees that it appeared. Empty `toolID` just opens the window. The main window is brought to the front. `rsError` when there is no tool with that id; the window is opened anyway. Helper: `mainFormCom.ShowToolWindow(toolID = "")` |

### Methods — application actions

| Method | Description |
|---|---|
| `RunAppSetup(out settingsChanged)` | Opens the application settings dialog. Helper: `bool changed = mainFormCom.RunAppSetup()` |
| `RunUtilitiesSetup(anchorRect)` | Opens the utilities configuration popup. `anchorRect` is the **screen** rectangle of the button that triggered it, so the popup opens directly underneath; pass an empty rect (all zeroes) to center instead. Helper: `mainFormCom.RunUtilitiesSetup()` — the parameter defaults to the empty rect |
| `CreateProcessIndicator(caption) → ICamApiProgressIndicator*` | Creates a controller for the status-bar progress indicator — see [below](#icamapiprogressindicator) |
| `OpenScriptEditor() → ICamApiScriptEditor*` | Opens the Script IDE and returns its handle, so a `.spr` file can be loaded into it. Dispatched on the main UI thread — see [below](#icamapiscripteditor) |
| `GetInterfaceTextListAtCursor(out TResultStatus) → ICamApiInterfaceTextList*` | Texts of the interface under the mouse cursor with their dictionary keys — see [below](#icamapiinterfacetext) |
| `OpenAiAssistant()` | Opens the AI assistant panel |
| `ShowHelpContents()` | Shows the help documentation |
| `SupportRequest()` | Opens the support request dialog |
| `ShowTutorialWnd()` | Shows the tutorial window |
| `ShowSnapshotManager(projectPath)` | Shows the snapshot manager for a project |
| `CrashReport()` | Starts the crash report dialog |
| `OpenDotnetInterpreterInVSCode(fileName)` | Opens a .NET interpreter script in VS Code |
| `SetCurrentInPrime(value)` | Notifies the form that it is the active instance in the Prime shell |
| `ProcessMessages()` | Pumps pending UI messages of the main thread (equivalent to Pascal `Application.ProcessMessages`); call between blocks of work that must let the UI repaint. Helper: `mainFormCom.ProcessMessages()` |
| `Close()` | Sends the signal to close the application, like pressing the close button. Returns at once: the window closes a moment later, when the main thread processes its messages. Until then `GetVisible` stays `true`, and closing the application once more meanwhile closes the window twice. Helper: `mainFormCom.Close()` |

### Methods — PLM and cloud

| Method | Description |
|---|---|
| `LoadProjectFromPLM(connectionId)` | Imports a project from PLM |
| `ExportProjectToPLM(connectionId)` | Exports the current project to PLM |
| `ConnectPLMConnection(connectionId)` | Connects a PLM connection |
| `DisconnectPLMConnection(connectionId)` | Disconnects a PLM connection |
| `CloudsCollabShare()` | Shares the project in cloud collaboration |
| `CloudsCollabDownload()` | Downloads the latest cloud project version |
| `CloudsCollabOpenChat()` | Opens the cloud collaboration chat |

### Main form event handlers

Register these via `ICamApiApplicationMainForm.RegisterHandler` (same pattern as application events: the handler object implements `ICamApiEventHandler` plus the handler interfaces, and `events` is an empty list, so the handler gets every event it implements — see [application.md → Application Event Handlers](application.md#application-event-handlers)). The active-tab event has a helper: `mainFormCom.RegisterActiveMainTabChangedHandler(handlerIdent, onChanged, async = false)` — keep the returned handler object referenced while subscribed, unsubscribe with `mainFormCom.UnregisterHandler(handlerIdent)`.

| Interface | Method | Fires when |
|---|---|---|
| `ICamApiHandlerApplicationMainFormIsVisibleChanged` | `ApplicationMainFormIsVisibleChanged(handlerIdent, visible)` | Comes when `GetVisible` changes, `visible` is its new value: the main window is shown or closed, or the tab of this application instance becomes current or goes to the background |
| `ICamApiHandlerApplicationMainFormActiveMainTabChanged` | `ApplicationMainFormActiveMainTabChanged(handlerIdent, tabId)` | The active main tab changed: the user switched it, an extension called `SetActiveMainTab`, or ENCY switched it itself (for example after a project is opened). Comes when the page of the new tab is already shown; `tabId` as `ActiveMainTabId` gives it |
| `ICamApiHandlerApplicationMainFormMinimizeChanged` | `ApplicationMainFormMinimizeChanged(handlerIdent, minimized)` | Main window minimized or restored |
| `ICamApiHandlerApplicationMainFormUiInfoChanged` | `ApplicationMainFormUiInfoChanged(handlerIdent, uiInfo)` | Any UI state change (title, modification flag, cloud state, etc.) |
| `ICamApiHandlerApplicationMainFormSaveInCloudClicked` | `ApplicationMainFormSaveInCloudClicked(handlerIdent)` | Cloud save button clicked |
| `ICamApiHandlerApplicationMainFormShareClicked` | `ApplicationMainFormShareClicked(handlerIdent)` | Share button clicked |
| `ICamApiHandlerApplicationMainFormCloudChatClicked` | `ApplicationMainFormCloudChatClicked(handlerIdent)` | Cloud chat icon clicked |
| `ICamApiHandlerApplicationMainFormReloadCloudProjectClicked` | `ApplicationMainFormReloadCloudProjectClicked(handlerIdent)` | Reload cloud project clicked |

> **Tabs of the main window.** Each tab of the main window is a separate application process
> with its own project and its own extension instances. An extension learns about tab switching
> from `ApplicationMainFormIsVisibleChanged`. The event comes after the tab has switched.
> [`ApplicationActiveProjectChanged`](application.md#applicationactiveprojectchanged) does not
> come on a tab switch.
>
> The first `true` means the main window of the instance is on the screen; after it `true` and
> `false` take turns. The event comes to handlers registered through
> `ICamApiApplicationMainForm.RegisterHandler` **and** through `ICamApiApplication.RegisterHandler`;
> a handler registered through both gets every change twice. A global extension, which starts
> before the main window exists, subscribes through the application first and then reads
> `ICamApiApplication.MainForm`: while it is null the window is not shown yet and the first `true`
> is still to come, otherwise the current value is `GetVisible()`.

> **Main tabs are locked while the synchronous `ActiveMainTabChanged` handlers run:**
> `SetActiveMainTab` and setting `ICamApiApplication.MainWorkMode` from such a handler fail, and so
> does `SetActiveMainTab` from another thread — for example from an asynchronous handler that starts
> before them. The helper registers a synchronous handler by default (`async = false`), called on
> the main thread.

```csharp
using var mainFormCom = appCom.MainForm();
var tabHandler = mainFormCom.RegisterActiveMainTabChangedHandler("myPlugin.tab", tabId =>
{
    if (tabId == MainTabIds.Simulation)
    {
        // the Simulation page is already shown
    }
});
// keep tabHandler referenced; later: mainFormCom.UnregisterHandler("myPlugin.tab");
```

> See: [`UI/ExtensionMainTabNet/`](../../UI/ExtensionMainTabNet/project/main/) — an extension of the `main_tab`
> group: its own tab next to **Model**, **Machining** and **Simulation**, whose page shows the name of the active
> project in the colours of the current theme and follows theme changes (`ExtensionMainTab.cs`); its button calls
> `SetActiveMainTab(MainTabIds.Model)` from the page thread through `ComWrapper` (`MainTabPage.xaml.cs`). The entry
> point itself is described in [entry-points.md → IExtensionMainTab](entry-points.md#iextensionmaintab).

### ICamApiMainFormUiInfo — UI state snapshot

Returned by `GetUiInfo()`. All members are read-only functions:

| Method | Returns | Description |
|---|---|---|
| `GetCaption()` | `string` | Current window title |
| `GetProjectFile()` | `string` | Path to the open project file |
| `GetDisplayPath()` | `string` | Path as shown in the UI |
| `GetStorageType()` | `string` | Storage type identifier |
| `GetProjectIsModified()` | `bool` | Whether the project has unsaved changes |
| `GetProjectIsNew()` | `bool` | Whether the project has never been saved |
| `GetProcessExists()` | `bool` | Whether a background process is running |
| `GetProcessStage()` | `int` | Background process completion percentage |
| `GetCloudsCollabIsEnabled()` | `bool` | Whether cloud collaboration is available |
| `GetCloudsIsShared()` | `bool` | Whether the project is shared in the cloud |
| `GetCloudsIsOutdated()` | `bool` | Whether a newer cloud version exists |
| `GetCloudsHasNewMessages()` | `bool` | Whether new cloud chat messages exist |
| `GetCloudsLastUpdateTime()` | `string` | Timestamp of the last cloud update |
| `GetUiPLMInfo()` | `ICamApiMainFormUiPLMInfo*` | PLM connection states (see below) |
| `GetFirstImportedFileName()` | `string` | Name of the first imported file |
| `GetInstanceTagText()` | `string` | Text of the [instance tag](#icamapiinstancetag) set through the API, shown in the tab header while the tab of this instance is current; empty when none is set. Helper: `uiInfoCom.GetInstanceTagText()` |
| `GetInstanceTagColor()` | `int` | Background color of the instance tag (`ICamApiInstanceTag.Color`); undefined when `GetInstanceTagText` is empty. Helper: `uiInfoCom.GetInstanceTagColor()` |
| `GetUiHelpMenuItems()` | `ICamApiMainFormUiHelpMenuItems*` | Items of the enabled `help_menu_item` extensions in the help menu, in the order `IExtensionManager.GetExtensionTypeInfos` gives them (see below). Helper: `uiInfoCom.GetHelpMenuItems()` |

While the instance runs as a tab of the main window, `ApplicationMainFormUiInfoChanged` comes after
a change of the instance tag too, including when the tag clears itself after its owner exits;
changes close together come as one event with the last state. Outside the tabbed window the event
is not raised for the tag: read `ICamApiInstanceTag.Text`.

`ICamApiMainFormUiPLMInfo` — `GetCount() → int`, `GetUiPLMInfoItem(index) → ICamApiMainFormUiPLMInfoItem*`.
Each `ICamApiMainFormUiPLMInfoItem` has `GetCaption() → string` (UI caption), `GetConnected() → bool`
(UI connected state), `GetSupportPrj() → bool` (the connection supports projects) and
`GetConnectionId() → int64` (the id the PLM methods above take). No helper — call via `Invoke`.

`ICamApiMainFormUiHelpMenuItems` — `GetCount() → int`, `GetItem(index) → ICamApiMainFormUiHelpMenuItem*`. Each
`ICamApiMainFormUiHelpMenuItem` has `GetId() → string` (the `IExtensionTypeInfo.Id` of the extension, the id
`RunHelpMenuItem` takes), `GetCaption() → string` (`IExtensionTypeInfoHelpMenuItem.Caption`, the id when the caption
is empty), `GetHintText() → string` and `GetIconFile() → string` (full path to the icon; empty — no icon). The helper
`uiInfoCom.GetHelpMenuItems()` reads them all into `IReadOnlyList<HelpMenuItemInfo>` (`Id`, `Caption`, `HintText`,
`IconFile`). While the instance runs as a tab of prime, the help menu of prime shows these items for the tab of this
instance, and `ApplicationMainFormUiInfoChanged` comes after the `help_menu_item` extensions change. The entry point is
described in [entry-points.md → IExtensionHelpMenuItem](entry-points.md#iextensionhelpmenuitem).

```csharp
using var uiInfoCom = mainFormCom.GetUiInfo();
foreach (var item in uiInfoCom.GetHelpMenuItems())
    Console.WriteLine($"{item.Id}: {item.Caption}");
mainFormCom.RunHelpMenuItem("Extension.HelpMenuItem.Net");   // as the user clicks the item; throws when Run fails
```

### TProjectSaveMode and TCloudProjectState

Two more enumerations are declared in `CAMAPI.ApplicationMainForm`; no member of the API takes or returns them.

`TProjectSaveMode` (where a project is saved): `psmLocal` (1, local file) · `psmPlm` (PLM) · `psmCloud`
(project library in the cloud).

`TCloudProjectState` (state of a cloud project): `cpsNotConnected` (the application is not connected to the
cloud) · `cpsNotInCloud` (the project is local and not in the cloud) · `cpsInCloud` (cloud project, up to date) ·
`cpsUploading` (cloud project being uploaded) · `cpsHasNotifications` (cloud project with unread notifications) ·
`cpsNotDeterminedCloud` (the project is in the cloud in various files) · `cpsOutdatedInCloud` (cloud project, a newer
version is on the server).

### .NET helper usage

```csharp
using var appCom = ComWrapper.Create(context.CamApplication);
using var mainFormCom = appCom.MainForm();

// Get the Win32 window handle (use as WPF/WinForms parent):
long hwnd = mainFormCom.MainWindowHandle();

// Access the viewport:
using var viewPortCom = mainFormCom.MainViewPort();

// Freeze UI during a long operation:
mainFormCom.BeginFreeze(TFreezeInterfaceType.afiiGeneral);
try
{
    // ... long work ...
}
finally
{
    mainFormCom.EndFreeze();
}

// Check if project is modified:
using var uiInfo = mainFormCom.GetUiInfo();
bool modified = uiInfo.Invoke(i => i.GetProjectIsModified());
```

> See also: [`UI/ExtensionManageViewNet/project/main/ExtensionManageView.cs`](../../UI/ExtensionManageViewNet/project/main/ExtensionManageView.cs)

---

## ICamApiInstanceTag

Tag of this ENCY instance shown to the operator: a badge in the header of the main window, and in
the tab header while the tab of this instance is current. It lets the operator tell which of several
running instances an external tool is working with. Window titles and the window frame keep the
session tag the process was started with.

**Access:** `mainFormCom.GetInstanceTag()` (helper `InstanceTagHelper`); absent without the main
window. One tag per process, not per project: it stays when the project changes and is not saved
with it.

| Member | Helper | Description |
|---|---|---|
| `Text` (RW) | `GetText()` / `SetText(text)` | Text of the badge set through the API; empty when none is set. While it is empty, the badge in the header shows the session tag the process was started with (`CAM_SESSION_LABEL`, or the start of `CAM_SESSION_ID` without a label) and is hidden when there is none; the tab header shows only this text |
| `Color` (RW) | `GetColor()` / `SetColor(color)` | Background color of the badge, `0x00BBGGRR` (Delphi `TColor`). Setting it resets `AutoColor` to `false` |
| `AutoColor` (RW) | `GetAutoColor()` / `SetAutoColor(value)` | When `true`, `Color` returns the color of the session tag, or the color picked from `Text` once it is set — the same text always gets the same color |
| `OwnerProcessId` (R) | `GetOwnerProcessId()` | Process the tag belongs to; `0` when it has no owner |
| `SetOwnerProcessId(processId, out TResultStatus)` | `SetOwnerProcessId(processId)` (throws) / `TrySetOwnerProcessId(processId, out status) → bool` | Binds the tag to a process: once that process exits, the tag is cleared. Pass the id of the process that lives as long as its work, not of a client that exits after the call. The new owner replaces the previous one; `0` unbinds. `rsError` (reason in `Description`) when the process is not running or cannot be watched; the previous owner then stays |
| `Clear()` | `Clear()` | Clears the text and owner set through the API and returns to `AutoColor`: the badge returns to the session tag. Clears the tag whoever set it — of several clients, the last one to write wins |

> **Bind the owner before setting the text**, and do not set the text when binding fails —
> otherwise the badge outlives the tool that set it.

```csharp
using var tagCom = mainFormCom.GetInstanceTag();
// workerProcess: the process that does the work and lives as long as it
if (tagCom.TrySetOwnerProcessId(workerProcess.Id, out var status))
    tagCom.SetText("Batch export");
```

---

## ICamApiInterfaceText

Texts of the interface under the mouse cursor that have keys in the dictionaries of the interface
language: a window control, a row of the inspector and its buttons, a control of the 3D view with
its children, the buttons and menus of the window frame, the start page. Several texts at one point
are possible (a caption and its hint, an inspector row and its buttons).

**Access:** `mainFormCom.GetInterfaceTextListAtCursor()` → `ICamApiInterfaceTextList`; iterate it
with `listCom.EnumerateTexts()` (nearest to the cursor first; each item is disposed by the
enumerator — do not dispose it yourself). The window frame and the start page are separate
processes: they are asked over IPC, and the call fails (`rsError`, the helper throws) when they do
not answer within a few seconds.

| Member | Helper | Description |
|---|---|---|
| `ICamApiInterfaceTextList.Count` / `Item[index]` | `EnumerateTexts()` | The texts, nearest to the cursor first |
| `ICamApiInterfaceText.Text` | `GetText()` | Text as the interface shows it |
| `ICamApiInterfaceText.Keys` | `GetKeys() → IReadOnlyList<string>` | Keys of the dictionary strings the text may be taken from, the most likely first. ENCY does not always know which one it is: the same translation is used in several places, and an operation parameter takes its caption from its own description or from the one it inherits. A text no string has as it is gets the keys of the format strings it may be made by (`"Tool 5"` → `"Tool %d"`) |
| `ICamApiInterfaceText.SetText(key, value, out TResultStatus)` | `SetText(key, value) → string` | Gives the key a new value in the dictionary until the application is closed, and re-reads the interface. The text under the cursor shows the new value only when it is really taken from this key, so a repeated `GetInterfaceTextListAtCursor` tells whether the key was the right one. Saving the value anywhere else is up to the caller |

`SetText` rules: `key` is one of `Keys`; `value` is not empty and has the same format specifiers
(`%s`, `%d`, `%.2f`…) and the same number of line breaks as the value it replaces. `rsError` (the
helper throws), and nothing changes, when the key is not one of `Keys`, the value does not fit, a
new operation-parameter caption differs from the old one only in letter case, or the window of the
text did not answer in time. `rsSuccess` with a description (the helper returns it) when the window
of the text did not re-read it: it shows the new value when it is opened or built again. Some
windows finish re-reading through the message queue — call `mainFormCom.ProcessMessages()` before
the repeated `GetInterfaceTextListAtCursor`.

```csharp
using var textsCom = mainFormCom.GetInterfaceTextListAtCursor();
foreach (var textCom in textsCom.EnumerateTexts())
{
    var keys = textCom.GetKeys();
    log.Info($"{textCom.GetText()}: {string.Join(", ", keys)}");
}
```

---

## ICamApiIconManager

Icons the main window draws, saved for an extension that shows the same things in its own window.

**Access:** `mainFormCom.GetIconManager()` (helper `IconManagerHelper`); null in an application
without the ENCY interface.

| Method | Helper | Description |
|---|---|---|
| `SaveInspectorIcon(imageFile, sizePx, fileName, out TResultStatus)` | `SaveInspectorIcon(imageFile, sizePx, fileName)` (throws) | Saves into a PNG file the icon the operation-parameter inspector draws in the current theme for an image file of a parameter or of an enumeration value. `imageFile` is the value of the `ImageFile` attribute — `IST_XMLPropPointer.Attribute` gives it computed for the current value of the parameter, `IST_XMLPropDescriptor.Attribute` for a value of an enumeration — with path aliases or full. The icon is square, `sizePx` (1..64) pixels, on a transparent background; `fileName` is a full path, an existing file is overwritten. An image file without a vector icon gives its picture as the enumeration value list draws it. `rsError`, and nothing is written, when `imageFile` is empty or has no icon, `sizePx` is out of range, `fileName` is not a full name, or the file could not be written |

---

## ICamApiVisibilityManager

Controls whether individual 3D scene objects are shown, **per work mode** (the active
application tab), plus a few global display switches. Obtained from
`ICamApiApplicationMainForm.VisibilityManager` (helper `mainFormCom.GetVisibilityManager()`);
helper class `VisibilityManagerHelper`.

| Helper method | Description |
|---|---|
| `GetObjectVisibility(mode, objectType)` | Whether `objectType` is visible in the given work mode; `false` for a mode or object outside its enumeration |
| `SetObjectVisibility(mode, objectType, isVisible)` | Show/hide `objectType` in a work mode. If `mode` is the active tab the scene repaints immediately; otherwise it applies on the next switch to that tab. A mode or object outside its enumeration changes nothing |
| `GetMachineCSHidden()` / `SetMachineCSHidden(value)` | The active coordinate systems the machine shows are hidden whatever the display settings, as the built-in item properties window hides them while it shows the coordinate system of an item. Not saved: set it back to `false` when done. Stays `false` while no machine is shown |
| `GetModelItemEditingMode()` / `SetModelItemEditingMode(value)` | The mode of editing model items that the built-in item properties window turns on while it is open: the selected items of the model formers of the operation are shown even where the display of their former is off, and curves are picked through the model. Not saved: set it back to `false` when done |
| `GetActiveCSVisible()` / `SetActiveCSVisible(value)` | The axes of the active coordinate system are shown in the 3D view. The same setting as the "Active coordinate system" option of the application settings: **global for all work modes and saved with the settings** — set it back to the value read before when done |
| `GetGroundPlaneVisible()` / `SetGroundPlaneVisible(value)` | The ground plane is shown in the 3D view. The same setting as the "Environment" item of the view cube menu: **global and saved with the settings** — set it back to the value read before when done |
| `GetObjectColored(mode, objectType)` / `SetObjectColored(mode, objectType, isColored)` (throw) · `TryGetObjectColored(mode, objectType, out status)` / `TrySetObjectColored(mode, objectType, isColored, out status)` | The items of `objectType` are drawn in the work mode in their own colors: `true` draws each item in its own color, `false` draws all of them in the one color of the display settings of the object. The single color option of the display settings is the reverse of this value. Only `awoGeomModel`, `awoMachiningResult`, `awoTool` and `awoToolPath` have this setting: for another object, or a mode or object outside its enumeration, the call fails (`rsError`) and `SetObjectColored` changes nothing, while `GetObjectVisibility` / `SetObjectVisibility` take any object. Setting it changes the display setting itself: **global for all projects and saved with the settings** — set it back to the value read before when done. Raw: `GetObjectColored(mode, objectType, out TResultStatus) → boolean`, `SetObjectColored(mode, objectType, isColored, out TResultStatus)` |

`ICamApiViewPort.SaveImage` draws the view with `ActiveCSVisible` and `GroundPlaneVisible` as they are.

`TMainWorkMode` (work mode / active tab): `mwmModel` (0, working on the model) · `mwmMachining`
(1, calculating toolpath; geometry of the parts of other setups is hidden) · `mwmSimulating`
(2, simulating; the geometry model is not shown, only the part).

`TWorkObject` (scene object): `awoGeomModel` (geometry model) · `awoPart` · `awoWorkpiece` (stock) ·
`awoJobAssignment` · `awoMachiningResult` · `awoFixtures` · `awoTool` · `awoHolder` · `awoToolPath` · `awoMachine`.

```csharp
using var mainFormCom = appCom.MainForm();
using var visCom = mainFormCom.GetVisibilityManager();

// Hide fixtures while working on the model
visCom.SetObjectVisibility(TMainWorkMode.mwmModel, TWorkObject.awoFixtures, false);
bool toolShown = visCom.GetObjectVisibility(TMainWorkMode.mwmMachining, TWorkObject.awoTool);

// Global display settings: restore what the user had
bool groundWas = visCom.GetGroundPlaneVisible();
bool toolPathColoredWas = visCom.GetObjectColored(TMainWorkMode.mwmMachining, TWorkObject.awoToolPath);
visCom.SetGroundPlaneVisible(false);
visCom.SetObjectColored(TMainWorkMode.mwmMachining, TWorkObject.awoToolPath, false);   // one color
try
{
    // ... e.g. ICamApiViewPort.SaveImage ...
}
finally
{
    visCom.SetObjectColored(TMainWorkMode.mwmMachining, TWorkObject.awoToolPath, toolPathColoredWas);
    visCom.SetGroundPlaneVisible(groundWas);
}

// An object without the setting: the Try variant reports it instead of throwing
visCom.TryGetObjectColored(TMainWorkMode.mwmModel, TWorkObject.awoPart, out var status);
// status.Code is TResultStatusCode.rsError: the part has no such setting
```

---

## ICamApiFiltersManager

Controls the geometry selection filters — which kinds of geometry the user can pick in the 3D view.
Obtained from `ICamApiApplicationMainForm.FiltersManager` (helper `mainFormCom.GetFiltersManager()`);
helper class `FiltersManagerHelper`.

| Helper method | Description |
|---|---|
| `GetFilterEnabled(filterType)` | Whether the filter type is enabled; `false` for a filter type outside its enumeration |
| `SetFilterEnabled(filterType, isEnabled)` | Enables or disables the filter type; the change applies to the 3D view at once. A filter type outside its enumeration changes nothing |

`TWorkFilterType`: `awfGroup` (groups) · `awfPoint` (points) · `awfCurve` (curves) · `awfMesh`
(meshes) · `awfFace` (faces) · `awfEdge` (edges) · `awfVertex` (vertices).

```csharp
using var filtersCom = mainFormCom.GetFiltersManager();
filtersCom.SetFilterEnabled(TWorkFilterType.awfFace, true);
```

---

## ICamApiTheme

A read-only snapshot of the **currently active UI theme** — plugins read it to match their own
windows to ENCY's look. Obtained via `appCom.Theme()` (helper `ThemeHelper`); the helper returns
`null` in headless / kernel-only builds where no theme factory is registered. The snapshot itself
cannot change the theme; switching goes through the application (see below).

| Helper method | Type | Description |
|---|---|---|
| `Name()` | `string` | Theme variant name (e.g. `"White"`, `"Outer_Space"`); `"Unknown"` if the host theme index is newer than this SDK |
| `Kind()` | `TCamApiThemeKind` | UI engine family — `tkTheme1` (0, classic), `tkTheme2` (1, quarter), `tkTheme3` (2, modern) |
| `IsDark()` | `bool` | `true` for a dark palette (orthogonal to `Kind` — a kind may have both light and dark variants) |
| `GetColor(colorKind)` | `int` | Palette color as a `TColor` integer in **BGR** layout (low byte = red) |
| `Index()` | `int` | Index of the theme in the list `appCom.GetThemes()` gives, the value `appCom.SetTheme` takes |

`TCamApiColorKind` palette slots:

| Value | Slot |
|---|---|
| `ckColorWindowBackground` (0) | Main window background |
| `ckColorPanelBackground` (1) | Panel background |
| `ckColorText` (2) | Default text color |
| `ckColorAccent` (3) | Accent / brand color |
| `ckColorTitleBackground` (4) | Title bar background |
| `ckColorTitleForeground` (5) | Title bar foreground / text color |
| `ckColorBtnBackground` (6) | Button background |
| `ckColorBorder` (7) | Border / splitter color |
| `ckColorHotText` (8) | Text of a control under the cursor |
| `ckColorControlBackground` (9) | Background of edits, lists and buttons |
| `ckColorSelectionBackground` (10) | Background of a selected list item |
| `ckColorHoverBackground` (11) | Background of a control under the cursor |
| `ckColorPressedBackground` (12) | Background of a pressed control |
| `ckColorActionAccent` (13) | Accent of an active control: the frame and the text of a button under the cursor |
| `ckColorActionAccentPressed` (14) | Accent of a pressed control |
| `ckColorInspectorAccent` (15) | Accent of the property inspector: the expand sign under the cursor |
| `ckColorTextDisabled` (16) | Text of a disabled item and the marks of the inspector row under the cursor |
| `ckColorInspectorExpandSign` (17) | Expand sign of an inspector group |
| `ckColorInspectorCaption` (18) | Caption of an inspector property |
| `ckColorInspectorGroupCaption` (19) | Caption of an inspector group |
| `ckColorInspectorHoverCaption` (20) | Caption of the inspector row under the cursor |
| `ckColorFieldBackground` (21) | Background of an inspector value box |
| `ckColorFieldHoverBackground` (22) | Background of an inspector value box under the cursor |
| `ckColorFieldHoverBorder` (23) | Frame of an inspector value box under the cursor |
| `ckColorDropDownArrow` (24) | Arrow of a drop-down value |
| `ckColorToggleOn` (25) | Track of a switched-on toggle |
| `ckColorToggleOff` (26) | Track of a switched-off toggle |
| `ckColorToggleThumbOff` (27) | Knob of a switched-off toggle |
| `ckColorToggleThumbOn` (28) | Knob of a switched-on toggle |
| `ckColorEditBackground` (29) | Background of an edit being typed in |
| `ckColorEditFocusedBorder` (30) | Frame of an edit being typed in |
| `ckColorEditText` (31) | Text of an edit being typed in |
| `ckColorDropDownBackground` (32) | Background of a drop-down list |
| `ckColorDropDownHover` (33) | Background of the drop-down list item under the cursor |
| `ckColorDropDownSelected` (34) | Background of the selected drop-down list item |
| `ckColorDropDownBorder` (35) | Frame of a drop-down list |
| `ckColorScrollThumb` (36) | Thumb of a scroll bar |
| `ckColorScrollThumbHover` (37) | Thumb of a scroll bar under the cursor |
| `ckColorInspectorBackground` (38) | Background of a property grid |
| `ckColorInspectorHover` (39) | Row of a property grid under the cursor |
| `ckColorInspectorSelected` (40) | Selected row of a property grid |
| `ckColorScrollTrack` (41) | Track of a scroll bar |

**Theme changes.** `appCom.RegisterThemeChangedHandler(handlerIdent, onChanged, async = false)`
calls back with the index of the new theme when the user chose another theme, an extension called
`SetTheme`, or another instance of the same main window changed it; by then the ENCY windows are
repainted and `appCom.Theme()` gives the new palette. Keep the returned handler object referenced;
unsubscribe with `appCom.UnregisterHandler(handlerIdent)`. `appCom.GetThemes()` lists the themes
the user can choose (`EnumerateThemes()`; each `ICamApiThemeInfo` has `Index()`, `Name()`,
`Caption()`, `IsDark()`), and `appCom.SetTheme(index)` switches the theme the way the settings do
(throws when there is no such index or the application has no main window).

```csharp
using var themeCom = appCom.Theme();   // ComWrapper<ICamApiTheme>? — null in headless builds
if (themeCom != null)
{
    using (themeCom)
    {
        bool dark = themeCom.IsDark();
        int bgrBackground = themeCom.GetColor(TCamApiColorKind.ckColorWindowBackground);
        // convert BGR int → your UI framework's color as needed
    }
}
```

> **Note the BGR layout:** ENCY returns Delphi `TColor` (`0x00BBGGRR`). To build a WPF/WinForms
> color, extract `R = c & 0xFF`, `G = (c >> 8) & 0xFF`, `B = (c >> 16) & 0xFF`.

Reading the palette is only half the job — see
[Theming plugin windows](../general/theming-plugin-windows.md) for applying it to your own window
(WPF resource brushes, WinForms visual-styles pitfalls, scrollbars, title bar).

---

## ICamApiProgressIndicator

The native progress indicator in the status area of the main window — use it to report
progress of long plugin work in ENCY's own status bar instead of showing your own dialog.

**Access:** `mainFormCom.CreateProcessIndicator(caption)` returns a managed
`ProgressIndicator` (class, not a `ComWrapper`) that owns the COM object.

The status bar is a **single shared resource**: `Show()` fails if another process already
occupies it, and `SetPercent`/`SetCaption` fail unless this indicator currently holds it.
The managed wrapper turns those failures into exceptions, and its `Dispose()` hides the
indicator and releases the COM object — so always keep it in a `using`.

| Member | Description |
|---|---|
| `Show()` | Occupies the status bar and shows the indicator. Throws if it is already in use |
| `Hide()` | Hides the indicator and releases the status bar. Throws if not currently occupying the status bar |
| `SetPercent(percent)` | Sets completion (0..100). Throws if not currently occupying the status bar |
| `SetCaption(caption)` | Sets the text shown next to the indicator. Throws if not currently occupying the status bar |
| `Percent` | Current completion percent |
| `Caption` | Current caption |
| `RegisterHandler(ident, onEvent, async = true)` | Subscribes to indicator events (see below) |
| `UnregisterHandler(ident)` | Removes a previously registered handler |
| `Dispose()` | Hides the indicator and releases the COM object |

### TProgressIndicatorEventType

| Value | Fires when |
|---|---|
| `pietShow` (0) | The indicator was shown and took the status bar |
| `pietHide` (1) | The indicator was hidden and released the status bar |
| `pietBreak` (2) | The user clicked the indicator's **Break** button |
| `pietProgress` (3) | Progress changed via `SetPercent` or `SetCaption` |

`pietBreak` is the one that matters for cancellable work — it is how the user asks your
loop to stop.

The raw `ICamApiProgressIndicator` behind the wrapper: `Show` / `Hide` / `SetPercent(value)` /
`SetCaption(value)`, each with `out TResultStatus`; `GetPercent()`, `GetCaption()`;
`RegisterHandler(handlerIdent, handler, events, out TResultStatus)` — the handler implements
`ICamApiEventHandler` and `ICamApiHandlerProgressIndicator.ProgressIndicatorEvent(handlerIdent, eventType)`, an
empty `events` list receives all events; `UnregisterHandler(handlerIdent, out TResultStatus)`.

```csharp
using var mainFormCom = appCom.MainForm();
using var progress = mainFormCom.CreateProcessIndicator("Processing operations");

bool cancelled = false;
progress.RegisterHandler("myPlugin.progress", eventType =>
{
    if (eventType == TProgressIndicatorEventType.pietBreak)
        cancelled = true;
});

progress.Show();
for (int i = 0; i < total && !cancelled; i++)
{
    progress.SetCaption($"Operation {i + 1} of {total}");
    progress.SetPercent(i * 100 / total);
    // ... work ...
}
// Dispose (end of using) hides the indicator
```

> **Callback thread:** by default the handler fires **asynchronously on a background
> thread** — marshal to your UI thread before touching UI, and remember the MTA rule from
> [com-lifetime.md](../general/com-lifetime.md) before touching COM. Pass `async: false`
> to be called synchronously on the thread raising the event; only do that if the handler
> does not call back into COM.

---

## ICamApiVerifyCompareManager

Controls the **"Verify compare"** mode: the machining result is compared against the part
and colored by how far it deviates. A plugin can switch the mode on, set the tolerance
band and the deviation scale, and enable click-to-measure.

**Access:** `mainFormCom.GetVerifyCompareManager()` (helper `VerifyCompareManagerHelper`).

| Helper method | Description |
|---|---|
| `GetEnabled()` / `SetEnabled(value)` | Whether the compare mode is active |
| `GetTolerance()` / `SetTolerance(value)` | Half-width of the green "in tolerance" band, in mm |
| `GetScale()` / `SetScale(scale)` | The deviation scale — see the struct below |
| `GetMeasureEnabled()` / `SetMeasureEnabled(value)` | Whether clicking a point reports its local deviation |

### TCamApiVerifyCompareCompareScale

All values are in internal model units (mm). Positive levels mean **remaining material**
(overcut); negative levels mean **gouge**.

| Field | Description |
|---|---|
| `Stock` | Nominal stock reference the bands are measured from |
| `PosInner` | Inner positive band (remaining material) |
| `PosOuter` | Outer positive band (remaining material) |
| `NegInner` | Inner negative band (gouge) |
| `NegOuter` | Outer negative band (gouge) |

```csharp
using var mainFormCom = appCom.MainForm();
using var compareCom = mainFormCom.GetVerifyCompareManager();

compareCom.SetEnabled(true);
compareCom.SetTolerance(0.05);          // ±0.05 mm reads as "in tolerance"

var scale = compareCom.GetScale();
scale.PosInner = 0.1;
scale.PosOuter = 0.5;
scale.NegInner = 0.1;
scale.NegOuter = 0.5;
compareCom.SetScale(scale);

compareCom.SetMeasureEnabled(true);     // click a point to measure its deviation
```

> **`GetScale` is lossy in both directions.** It returns only the two edge levels per side
> — inner (nearest stock) and outer (farthest); any intermediate levels the engine holds
> are dropped. `SetScale` writes two levels per side, and the engine takes `abs()` and
> sorts them, so the sign and the inner/outer order of what you pass are ignored.
> Read-modify-write of a scale that had intermediate levels will therefore flatten it.

---

## ICamApiScriptEditor

Handle to ENCY's script editor (Script IDE), used to open a script for the user to edit.

**Access:** `mainFormCom.InvokeAndWrap(f => f.OpenScriptEditor())` — no helper wrapper, so wrap
the result yourself. The call is dispatched on the main UI thread.

| Method | Description |
|---|---|
| `Load(scriptPath, out TResultStatus)` | Loads a script project/file (`.spr`) into the editor and shows it for editing; `rsError` with `Description` on failure |

```csharp
using var editorCom = mainFormCom.InvokeAndWrap(f => f.OpenScriptEditor());
editorCom.Invoke(e =>
{
    e.Load(@"C:\scripts\my-macro.spr", out var status);
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
});
```

> The interface currently exposes only `Load`; more methods (goto line, close, …) may be
> appended at the end later.

---

## ICamApiViewPort

A rendering surface hosted in a window. The main 3D viewport is obtained via
`ICamApiApplicationMainForm.MainViewPort` (helper `mainFormCom.MainViewPort()`); a plugin can also
create its own via `ICamApiVisualisationFactory.CreateViewPort` — see
[Custom 3D rendering](#custom-3d-rendering). Helper class: `ViewPortHelper`.

### Properties

| Property | Type | Access | Helper | Description |
|---|---|---|---|---|
| `ScaleFactor` | `double` | R | `GetScaleFactor()` | View port scale factor |
| `ViewMode` | `TViewPortViewMode` | R | `GetViewMode()` | Current rendering mode |
| `Matrix` | `TST3DMatrix` | RW | `GetMatrix()` / `SetMatrix(m)` | View transformation matrix; setting it updates the viewport immediately |
| `ViewBox` | `TST2DBox` | RW | `GetViewBox()` / `SetViewBox(box)` | View bounding box; setting it updates the viewport immediately |
| `Cube` | `ICamApiViewCube*` | R | `GetCube()` | The view cube widget |
| `ViewManager` | `ICamApiViewManager*` | R | `GetViewManager()` | The manager owning this viewport's scene; all viewports of one manager render the same visual objects. `mainFormCom.MainViewPort().GetViewManager()` is **the only way to reach ENCY's main scene** and draw into it — see [Custom 3D rendering](#custom-3d-rendering) |
| `CurrentViewVector` | `TST3DPoint` | R | `GetCurrentViewVector()` | Direction of the view in the global coordinate system: the unit vector from the scene towards the viewer. In a parallel view it is the same for the whole viewport; in a perspective view it is the direction of the ray through the current mouse position |

### Methods

| Method | Helper | Description |
|---|---|---|
| `ZoomAll(fluently)` | `ZoomAll(fluently)` | Fits all geometry into view. Pass `true` for animated transition |
| `SetMatrixFluently(matrix)` | `SetMatrixFluently(matrix)` | Sets the view matrix with animation |
| `SetViewBoxFluently(box)` | `SetViewBoxFluently(box)` | Sets the view box with animation |
| `ZoomToBox(box, marginPercent, fluently, out TResultStatus)` | `ZoomToBox(box, marginPercent, fluently)` (throws) / `TryZoomToBox(..., out status)` | Fits the view to `box` (`TST3DBox`) in the global coordinate system — the box `ICAMAPIGeometryEntity.GetBoundBox` gives with a unit matrix. The view keeps its direction. With `marginPercent` 0 the box is held as `ZoomAll` holds the scene (with its small margin and room for the side panels and bars over the scene); `marginPercent` widens that on each side in percent of its size — 10 makes the view 1.2 times the one of 0, as a double click on a node of the geometry list does. `fluently` animates the move. Fails when the box is empty or not finite, has no size across the view, or `marginPercent` is negative or not finite |
| `SaveImage(filePath, width, height) → boolean` | — (call via `Invoke`) | Renders the current view offscreen to a PNG of the given pixel size. Does **not** require the window to be visible — intended for tests and thumbnails. Returns `false` if the render could not be produced (e.g. the viewport is not an OpenGL surface or offscreen capture failed) |
| `ScreenToWorld(screenPoint, useSnap, out worldPoint, out TResultStatus) → boolean` | `ScreenToWorld(x, y, useSnap = false) → (bool Hit, TST3DPoint Point)` (throws on `rsError`) | Point of the scene under a point of the viewport given in client coordinates in device pixels (`TST2IPoint`, the coordinates the mouse events carry). The result is in the global coordinate system whatever coordinate system is active, on the nearest thing drawn with depth — including objects that cannot be selected, such as the machine. Returns `false` when nothing is drawn there; the point is then on the ray under the screen point, which with `CurrentViewVector` gives that ray. `useSnap` applies the smart snap to key points (vertices, centres) and works only for the current mouse position. Fails when the viewport is not shown on screen. **Call from the GUI thread**, for example from a viewport mouse handler |
| `AddMouseHandler(handler)` / `RemoveMouseHandler(handler)` | same names | Start / stop sending the mouse events of this viewport to an `ICamApiViewPortMouseHandler`. The viewport is shared by every extension, so each adds its own handler; adding the same handler twice has no effect; removing one that was not added is ignored. The viewport holds the handler until `RemoveMouseHandler` or until it is destroyed |
| `ShowValueEditor(point, initialValue, handler, out TResultStatus)` | `ShowValueEditor(point, initialValue, handler)` (throws) / `TryShowValueEditor(..., out status)` | Opens the value field the user types sizes into, at `point` of the scene (global coordinate system). The field shows `initialValue` selected, takes the keyboard input and follows the point when the view turns; what the user types comes to the `ICamApiValueEditorHandler`. Opening closes the field already open in the viewport. Fails when the viewport is not shown on screen or `handler` is null. **Call from the GUI thread** |
| `PickGeometryNodes(points, pointCount, out TResultStatus) → ICamApiGeometryPickResult*` | `PickGeometryNodes(ReadOnlySpan<TST2IPoint> points)` (throws) / `TryPickGeometryNodes(points, out status)` | Nodes of the geometry model under many points of the viewport in one call — see [below](#picking-geometry-under-points) |
| `SaveFaceMap(fileName, matrix, viewBox, width, height, out TResultStatus)` | `SaveFaceMap(fileName, matrix, viewBox, width, height)` (throws) / `TrySaveFaceMap(..., out status)` | Writes the face map of the geometry model drawn off screen with the given camera — see [below](#face-map) |

### Mouse handler and value editor

`ICamApiViewPortMouseHandler` — implemented by the caller. Callbacks run on the viewport's GUI
thread, so the handler may read the scene under the mouse right away (`ScreenToWorld`).

| Callback | Fires when |
|---|---|
| `OnMouseEnter()` | The mouse came over the viewport; right before the first `OnMouseMove` |
| `OnMouseMove(screenPoint)` | The mouse moved over the viewport. `screenPoint` (`TST2IPoint`) is in client coordinates of the viewport in device pixels — the coordinates `ScreenToWorld` takes. Fires after the viewport updated the highlight under the mouse |
| `OnMouseLeave()` | The mouse left the viewport |

`ICamApiValueEditorHandler` — passed to `ShowValueEditor`. Callbacks run on the viewport's GUI
thread in this order: `OnValueChanged` for every number or expression the user types, then
`OnEditEnded` once when the field closes. The field holds the handler until `OnEditEnded`.

| Callback | Fires when |
|---|---|
| `OnValueChanged(value)` | The user typed a number (as typed) or an expression (`2*3`, computed). The field converts no units. An empty field, a lone minus sign or an unfinished expression sends nothing: typing `-20-5` sends -2, -20 and -25 |
| `OnEditEnded()` | The field closed; comes once, after the last `OnValueChanged`. Enter and a click elsewhere in the viewport close it with the last typed value; Esc first sends `OnValueChanged` with the initial value |

```csharp
private sealed class HoverHandler(ComWrapper<ICamApiViewPort> viewPortCom) : ICamApiViewPortMouseHandler
{
    public void OnMouseEnter() { }
    public void OnMouseLeave() { }

    public void OnMouseMove(TST2IPoint screenPoint)
    {
        // GUI thread: the scene can be read right away
        var (hit, point) = viewPortCom.ScreenToWorld(screenPoint.X, screenPoint.Y);
        if (hit)
        {
            // point is in the global coordinate system
        }
    }
}

var hover = new HoverHandler(viewPortCom);   // keep it referenced while added
viewPortCom.AddMouseHandler(hover);
// ... later
viewPortCom.RemoveMouseHandler(hover);
```

### Picking geometry under points

`PickGeometryNodes` gives every point the node the mouse would highlight there if the geometry model
were alone in the scene: the nearest to the viewer within the selection trap around the point, so a
point on the background next to the outline of the model still gets a node. Other objects of the
scene (machine, fixtures, job-assignment items, panels) neither answer nor hide the model. The
selection filter and the selection act as for the mouse: a node the filter leaves out is not found,
nor is anything inside a selected group; with nothing selected and faces let through, a point on a
face gets the face. Nothing gets highlighted or selected.

The points must come from an image of the current view: the same viewport size and the same camera.
The call fails when a point lies outside the client area, the scene has no geometry model, the open
page does not show the model (Simulation) or it is hidden, a command waits for objects picked in the
model, the viewport snaps to points (a sketch is being edited), or the model cannot be picked now
(another object of the view has the focus, a curve is being built). **Call from the GUI thread.**

`ICamApiGeometryPickResult` (helper `GeometryPickResultHelper`): `Count` (`PointCount()`),
`GetFullName(index)` (`NodeFullName(index)`, all at once `NodeFullNames()`) — the `FullName` of the
geometry tree node under each point, the name `ICAMAPIGeometryModel.FindByFullName` takes, or an
empty string where no node is found. The names are found during the call; reading them does not
pick again.

```csharp
TST2IPoint[] points = [new() { X = 120, Y = 80 }, new() { X = 400, Y = 300 }];
using var pickCom = viewPortCom.PickGeometryNodes(points);
string[] names = pickCom.NodeFullNames();   // "" where no node is under the point
```

### Face map

`SaveFaceMap` writes to `fileName` a map drawn off screen with the given camera: in every pixel the
number of the face or mesh of the geometry model seen there (0 where none), the normal and the depth
of the pixel, and the `FullName` of every number. The view, its window and the picture on screen
stay as they are: nothing is repainted, no event is raised, the window may be minimized or hidden,
and the client area of the viewport may be of any size.

- `matrix` is taken as `ICamApiViewPort.Matrix` is, relative to the coordinate system the view
  keeps. `viewBox` gives the edges of the map in screen axes and is used as given — a pixel is
  square only when `viewBox` has the proportions of `width` × `height`. The projection is parallel
  whatever the perspective of the view.
- The map is pure geometry of the geometry model alone, by depth, the same on any page that shows
  the model: nothing else in the scene (machine, fixtures, tool, workpiece, toolpath, part, job
  assignment items) hides the faces. A page that hides faces of the model itself does not hide them
  in the map: the Machining page may show only the current part, the map still has all the faces.
  The section of the model cuts the map; the cut of a turned part on the Machining page does not.
  Faces hidden in the model tree are not in the map. Edges, curves and points get no number.
  Selection, highlight and filters do not change the map.
- Fails when the scene has no geometry model, the open page does not show the model (Simulation)
  or it is hidden, the view cannot be drawn for picking now (no OpenGL 3, the view is being drawn),
  `matrix` or `viewBox` is not finite, `matrix` cannot be inverted, `viewBox` has no width or
  height, `width`/`height` is below 1 or above 16384 or the map exceeds 4096×4096 pixels, the GPU
  cannot allocate the map, or the file cannot be written. **Call from the GUI thread.**

Read the file with `FaceMapFile.Read(path)` — the format (version 3) is described in the
`ICamApiViewPort.SaveFaceMap` IDL comment; the reader exposes it:

| `FaceMapFile` member | Description |
|---|---|
| `Width`, `Height`, `Version` | Map size in pixels; file version (3) |
| `Numbers` / `this[x, y]` | Number of each pixel, rows from the top, each row left to right |
| `FullNames` / `FullNameAt(x, y)` / `Count` | `FullNames[0]` is empty (nothing seen); `FullNames[k]` is the `FullName` of number k; numbers run 1..`Count` without gaps |
| `Normals` / `NormalAt(x, y)` | Flat normal of the triangle seen in the pixel in screen axes (X right, Y up, Z to the viewer); `(0,0,0)` where nothing is seen |
| `Depths` / `DepthAt(x, y)` | Z of the point seen in the pixel in screen axes, mm, greater nearer to the viewer; `NaN` where nothing is seen |
| `ViewMatrix`, `ViewBox`, `Projection`, `ModelView`, `ModelToScreen` | The camera the map was drawn with (16 doubles row by row; `ViewBox` = Min.X, Min.Y, Max.X, Max.Y) |
| `TryProject(x, y, z, out column, out row)` | Pixel position of a point of the geometry model; `false` when it is not in front of the camera |
| `TryCopyToUInt16(destination)` | Copies `Numbers` as 16-bit values; `false` (destination untouched) when a number does not fit |

```csharp
var file = Path.Combine(Path.GetTempPath(), "view.fmap");
viewPortCom.SaveFaceMap(file, viewPortCom.GetMatrix(), viewPortCom.GetViewBox(), 1024, 768);
var map = FaceMapFile.Read(file);
string faceAtCentre = map.FullNameAt(map.Width / 2, map.Height / 2);
```

### TViewPortViewMode enum

| Value | Description |
|---|---|
| `avmWire` | Wireframe mode |
| `avmShade` | Shaded mode |
| `avmHide` | Hidden lines removal mode |
| `avmEdgeShade` | Shaded with edges mode |
| `avmBound` | Bounding box mode |

### .NET helper usage

```csharp
using var viewPortCom = mainFormCom.MainViewPort();

// Zoom to fit:
viewPortCom.ZoomAll(fluently: true);

// Read current render mode:
TViewPortViewMode mode = viewPortCom.GetViewMode();

// Read current matrix:
TST3DMatrix matrix = viewPortCom.GetMatrix();

// Apply a new matrix immediately:
viewPortCom.SetMatrix(matrix);

// Apply with animation:
viewPortCom.SetMatrixFluently(matrix);

// Access the view cube:
using var cubeCom = viewPortCom.GetCube();

// Render the current view to a PNG (works even when the window is hidden):
bool saved = viewPortCom.Invoke(vp => vp.SaveImage(@"C:\temp\view.png", 1920, 1080));
```

---

## ICamApiViewCube

The interactive orientation widget in the viewport corner. Obtained via `ICamApiViewPort.Cube`
(helper `viewPortCom.GetCube()`); helper class `ViewCubeHelper`.

### TViewCubeRotateMode enum — all values

**Faces (6)**
| Value | View |
|---|---|
| `vcrmFaceTop` | Top face |
| `vcrmFaceBottom` | Bottom face |
| `vcrmFaceLeft` | Left face |
| `vcrmFaceRight` | Right face |
| `vcrmFaceFront` | Front face |
| `vcrmFaceBack` | Back face |

**Edges (12)**
| Value | View |
|---|---|
| `vcrmEdgeTopFront` | Top-front edge |
| `vcrmEdgeTopBack` | Top-back edge |
| `vcrmEdgeTopLeft` | Top-left edge |
| `vcrmEdgeTopRight` | Top-right edge |
| `vcrmEdgeBottomFront` | Bottom-front edge |
| `vcrmEdgeBottomBack` | Bottom-back edge |
| `vcrmEdgeBottomLeft` | Bottom-left edge |
| `vcrmEdgeBottomRight` | Bottom-right edge |
| `vcrmEdgeFrontLeft` | Front-left edge |
| `vcrmEdgeFrontRight` | Front-right edge |
| `vcrmEdgeBackLeft` | Back-left edge |
| `vcrmEdgeBackRight` | Back-right edge |

**Corners (8)**
| Value | View |
|---|---|
| `vcrmCornerTopFrontLeft` | Top-front-left corner |
| `vcrmCornerTopFrontRight` | Top-front-right corner |
| `vcrmCornerTopBackLeft` | Top-back-left corner |
| `vcrmCornerTopBackRight` | Top-back-right corner |
| `vcrmCornerBottomFrontLeft` | Bottom-front-left corner |
| `vcrmCornerBottomFrontRight` | Bottom-front-right corner |
| `vcrmCornerBottomBackLeft` | Bottom-back-left corner |
| `vcrmCornerBottomBackRight` | Bottom-back-right corner |

### Members

| Member | Helper | Description |
|---|---|---|
| `Rotate(mode, out TResultStatus)` | `Rotate(mode)` (throws on `rsError`) | Rotates the view to the face, edge or corner of the cube |
| `Visible` (RW) | `GetVisible()` / `SetVisible(value)` | View cube visibility in the view port |

### .NET helper usage

```csharp
using var viewPortCom = mainFormCom.MainViewPort();
using var cubeCom = viewPortCom.GetCube();

// Snap to standard views:
cubeCom.Rotate(TViewCubeRotateMode.vcrmFaceTop);
cubeCom.Rotate(TViewCubeRotateMode.vcrmFaceFront);
cubeCom.Rotate(TViewCubeRotateMode.vcrmCornerTopFrontRight);

// Hide the cube, e.g. for a clean screenshot:
cubeCom.SetVisible(false);
```

---

## Custom 3D rendering

Lets a plugin draw its own geometry — meshes, contours, draggable handles, transform
gizmos — either **into ENCY's own 3D scene** or into a viewport hosted in the plugin's own
window. Objects added this way are transient: they are never persisted into the project and
never appear in the geometry tree, so rebuilding a visualisation is just remove + add.

### The object model

| Concept | Interface | Role |
|---|---|---|
| Factory | `ICamApiVisualisationFactory` | Creates everything below. Resolved as a singleton; works only in the ENCY process (CAMIPC has no counterpart) |
| Scene | `ICamApiViewManager` | Owns a set of visual objects **and** the viewports that render them |
| Viewport | `ICamApiViewPort` | One rendering surface. Several viewports of one manager all draw the same scene |
| Object | `ICamApiVisualObject` | A scene node: placement + visibility |
| Mesh source | `ICamApiMeshBuilder` | Builds a triangle mesh caller-side, handed over in one `AddMesh` call |
| Gizmo | `ICamApiGizmo` | Move/rotate manipulator; also a scene node |
| Dimension | `ICamApiLinearDimension` | Linear dimension with an editable value; also a scene node |

A visual object is deliberately thin — it carries only `Transform` and `Visible` (helpers
`GetTransform()` / `SetTransform(m)` / `SetVisible(v)`; reading `Visible` has no helper —
`objCom.Invoke(o => o.Visible)`). Everything else is a separate **aspect**
fetched by `QueryInterface`, which doubles as feature detection: a gizmo, for example, implements
none of the content aspects. The `As…()` helpers are built on `ComWrapper.AsInstanceOf<T>()`,
which returns `null` (not a wrapper holding null) when the object lacks the aspect — test with
`is null` before calling into it.

Changes of a visual object show in the view once the ENCY main thread handles its queue, in one frame for all the
changes made before it; `ICamApiViewPort.ScreenToWorld` draws that frame itself before reading the point.

| Aspect | Helper | What it adds |
|---|---|---|
| `ICamApiRenderableVO` | `AsRenderable()` | Colour, meshes, polylines, line width, `Clear` |
| `ICamApiInteractiveVO` | `AsInteractive()` | Selectability, draggable hotspots, interaction handler, snapping while dragging |
| `ICamApiMaterialVO` | `AsMaterial()` | `Lit`, built-in shading preset, material id |
| `ICamApiShadedVO` | `AsShaded()` | `SpecularWeight` of lit faces |
| `ICamApiInstancedVO` | `AsInstanced()` | Draw the same mesh at many placements |
| `ICamApiCustomPassVO` | `AsCustomPass()` | `Overlay` (no depth test) and `Transparent` |
| `ICamApiTexturedVO` | `AsTextured()` | Image mapped onto faces via UV |
| `ICamApiTextVO` | `AsText()` | Text labels attached to scene points |
| `ICamApiGizmo` | `AsGizmo()` | Transform manipulator (gizmo objects only) |

> Keep each aspect wrapper in its own `using` and do not use one past the lifetime of the
> `ComWrapper<ICamApiVisualObject>` it came from.

### Getting the factory

The factory is a singleton extension, not reachable from the application object:

```csharp
using var factoryCom = SystemExtensionFactory.GetSingletonExtension<ICamApiVisualisationFactory>(
    "Extension.Global.Singletons.ViewPort");
if (factoryCom.IsNull)
    throw new Exception("The Extension.Global.Singletons.ViewPort singleton is not available");
```

To draw into **ENCY's main scene**, take the manager from the main viewport — this is the
only route to it:

```csharp
using var mainFormCom = appCom.MainForm();
using var viewPortCom = mainFormCom.MainViewPort();
using var managerCom  = viewPortCom.GetViewManager();
```

To render in **your own window** instead, create a private scene and a viewport hosted in
your `HWND`. The kernel owns the viewport (GL context, painting, navigation); releasing the
returned interface destroys it:

```csharp
using var managerCom  = factoryCom.CreateViewManager();
using var viewPortCom = factoryCom.CreateViewPort(managerCom, myHwnd);
managerCom.Invoke(m => m.BackgroundColor = 0x00202020);   // TColor: 0x00BBGGRR
```

### ICamApiVisualisationFactory

| Helper method | Description |
|---|---|
| `CreateViewManager()` | New empty scene (with its own viewports) |
| `CreateViewPort(manager, parentWnd)` | OpenGL viewport rendering that scene, hosted in `parentWnd` |
| `CreateVisualObject(manager, parent = null)` | New renderable object in the scene (alias: `CreatePreview`) |
| `CreateGizmo(manager, parent = null)` | New move/rotate manipulator, returned as `ICamApiGizmo` |
| `CreateLinearDimension(manager, parent = null)` | New linear dimension, returned as `ICamApiLinearDimension` — see [below](#icamapilineardimension) |
| `CreateCoordinateSystemMarker(manager, parent = null)` | Marker of a coordinate system: three axes with arrows of a constant size on screen, drawn on top of the scene, as the built-in item properties window shows the coordinate system of an item. Place it via `SetTransform` of the returned scene node |
| `CreateMeshBuilder()` | New empty mesh builder |
| `RemoveVisualObject(manager, obj)` | Removes and releases one object |
| `EnumerateVisualObjects(manager)` | Depth-first walk over the scene's objects (wraps the raw `GetVisualObjects(manager)` → `ICamApiVisualObjectIterator` with `MoveToChild` / `MoveToSibling` / `MoveToParent` / `Current` / `Reset`) |

> **`parent` is grouping for enumeration only.** It does **not** nest transforms,
> visibility or lifetime: a child keeps its own world-space `Transform`, is shown and hidden
> on its own, and `RemoveVisualObject` does **not** cascade to it — remove children
> explicitly. Every object is added to the scene at top level regardless.

> `EnumerateVisualObjects` follows the usual iterator contract: each yielded wrapper is
> disposed as enumeration advances, so never wrap the loop variable in a `using` — copy out
> what you need inside the loop body. See
> [com-lifetime.md](../general/com-lifetime.md).

### ICamApiViewManager

Helper class `ViewManagerHelper`.

| Member | Helper | Description |
|---|---|---|
| `ViewPortCount` | `GetViewPortCount()` | Number of viewports rendering this scene |
| `GetViewPort(index)` | `GetViewPort(index)` / `EnumerateViewPorts()` | The viewport at `index` (0..`ViewPortCount`-1). `EnumerateViewPorts` disposes each yielded wrapper as it advances |
| `BackgroundColor` (RW) | — (`Invoke`) | Solid background of every viewport of this scene, `0x00BBGGRR` (Delphi `TColor`). Defaults to the host theme window color; setting it repaints immediately |
| `HighlightedObject` | `HighlightedObject()` | The visual object highlighted under the mouse, or a null wrapper when the mouse is over nothing the application highlights (empty space, a control drawn over the scene). Updated on mouse move, before `ICamApiViewPortMouseHandler.OnMouseMove` |

What the highlighted object is shows by the aspects it answers to: the geometry of the project
answers to `ICAMAPIGeometryObjectsVO` (helper `objCom.AsGeometryObjects()`, then
`HighlightedNode()` → the `ICAMAPIGeometryTreeNode` under the mouse, or a null wrapper); an object
created through `ICamApiVisualisationFactory` comes back as that same object. For an object of the
application itself `Transform` and `Visible` are read only — setting them has no effect. The
application may remove such an object at any moment, so do not keep it: after that it reads as
hidden.

```csharp
// e.g. inside ICamApiViewPortMouseHandler.OnMouseMove (GUI thread)
using var hotCom = managerCom.HighlightedObject();
if (!hotCom.IsNull)
{
    using var geomCom = hotCom.AsGeometryObjects();   // null unless it is the project geometry
    if (geomCom is not null)
    {
        using var nodeCom = geomCom.HighlightedNode();
        // nodeCom: geometry tree node under the mouse (may be a null wrapper)
    }
}
```

### ICamApiMeshBuilder

Builds a mesh caller-side, then hands the whole result over in a single `AddMesh` — vertices
are added once and referenced by index from triangles. A mesh without per-vertex colours takes its colour from the
visual object at the moment it is added (`SetColor` before `AddMesh`).

| Helper method | Description |
|---|---|
| `AddVertex(p, normal) → int` | Adds a vertex with its shading normal, returns its index |
| `AddTriangle(i1, i2, i3)` | Adds a triangle referencing vertex indices |
| `AddVertexColored(p, normal, color) → int` | Vertex with a per-vertex `$AARRGGBB` colour, interpolated across the triangle |
| `AddVertexUV(p, normal, u, v) → int` | Vertex with a texture coordinate (0..1, origin at the image's lower-left) |
| `AddVertices(coords, normals = default)` | **Bulk** vertices from flat spans — `X,Y,Z` per vertex; empty normals means a default up-normal. The new vertices are indexed on from `GetVertexCount()` |
| `AddTriangles(indices)` | **Bulk** triangles from a flat index span, 3 per triangle |
| `AddVerticesColored(coords, normals, colors)` | Bulk colored variant — one packed colour per vertex |
| `AddVerticesUV(coords, normals, uvs)` | Bulk UV variant — one `U,V` pair per vertex |
| `BeginFace()` / `EndFace()` | Wraps a **planar** face; the kernel triangulates it |
| `BeginFaceLoop()` / `AddLoopPoint(p)` / `EndFaceLoop()` | One boundary loop of that face |
| `AddFaceLoop(coords)` | Bulk alternative for a whole loop |
| `GetVertexCount()` / `GetTriangleCount()` | Counts added so far |
| `Clear()` | Drops the geometry so the builder can be reused |

Prefer the **bulk** overloads for anything large: they cost one interop call instead of one
per vertex. They take `ReadOnlySpan<double>` / `ReadOnlySpan<int>`, pinned for the duration
of the call — the kernel copies the data, so the spans need not outlive it.

For a **planar** face with holes, add the outer loop first, then each hole, all between
`BeginFace`/`EndFace`; the kernel triangulates them by the even-odd rule. Non-planar surfaces must be supplied as
triangles.

> Per-vertex colours and UVs are **all-or-nothing per builder**: once any vertex carries a
> colour, vertices added without one default to white; the same holds for UVs, defaulting to
> `(0, 0)`.

### Drawing a mesh

```csharp
using var objCom = factoryCom.CreateVisualObject(managerCom);

using (var builderCom = factoryCom.CreateMeshBuilder())
{
    builderCom.AddVertices(coords, normals);   // X,Y,Z per vertex
    builderCom.AddTriangles(indices);          // 3 indices per triangle

    using var renderableCom = objCom.AsRenderable();
    renderableCom.SetColor(255, 160, 0, 255);  // R,G,B,A — each 0..255
    renderableCom.AddMesh(builderCom);
}

// Flat, self-illuminated look — good for overlays and annotations
using (var materialCom = objCom.AsMaterial())
    materialCom.SetLit(false);

// Draw on top of the scene, blended by the colour alpha
using (var passCom = objCom.AsCustomPass())
{
    passCom.SetOverlay(true);
    passCom.SetTransparent(true);
}
```

Contours go through the same renderable aspect — `AddPolyline(coords, closed)` in bulk, or
`BeginPolyline`/`AddPolylinePoint`/`EndPolyline` point by point. Polylines are always drawn
unlit, so `Lit` and the material preset do not affect them. The polylines of a `Transparent` object that has faces
are drawn only while the mouse is over the object; an object of polylines alone draws them always.

`ICamApiCustomPassVO`: `Overlay` (default `false`) turns depth testing off for the faces, so other geometry never
hides them; `Transparent` (default `false`, faces opaque and alpha ignored) blends the faces with what is behind them
by the colour alpha.

`SetColor` channels are `0..255` and are masked to the low 8 bits, so `256` silently reads
as `0` — clamp before passing. An alpha below 255 renders the object as a semi-transparent
overlay. `Clear()` on the renderable aspect drops all primitives, which is how you rebuild an
object's content in place.

`GetLineWidth()` / `SetLineWidth(value)` — width of the object's polylines in screen pixels at
100% display scale, `1.5` by default. It is scaled like the other lines of the view (display
scale and the line scale of the view settings) and stays the same at any zoom. A value below 1 or
not a number is drawn 1 pixel wide; the graphics driver limits the widest line. `Clear` keeps the
width.

### Other content aspects

| Aspect | Helper methods | Description |
|---|---|---|
| `ICamApiMaterialVO` | `SetLit(value)`, `SetPreset(preset)`, `SetMaterialID(id)` / `MaterialID()` | `Lit` (default `true`) shades faces with the scene lights; `false` draws them flat and self-illuminated at full color — useful for overlays, markers and annotations. `Preset` — see `TCamApiMaterialPreset` below. `MaterialID` — a material registry id (`'core/gunmetal'`); empty (default) leaves shading to `Preset`, a non-empty id takes precedence over it. The textured `'core/wood'` and `'core/stone'` need texture coordinates this object does not have, so `Preset` stays in effect for them. An id with no installed material pack is kept as written and drawn with default shading. `MaterialID` is ignored when `Lit` is false and for textured faces; the object colour tints whatever material is used. None of these affect polylines |
| `ICamApiShadedVO` | `SetSpecularWeight(value)` | Specular highlight strength of lit faces: `1.0` default look, `0.0` fully diffuse, higher is stronger. Ignored when `Lit` is false |
| `ICamApiInstancedVO` | `AddInstance(transform)`, `ClearInstances()`, `GetInstanceCount()` | Draws the object's mesh again at each added placement — a transform composed on top of the object's own — reusing the same geometry. With no instances the object draws once at its own transform. Affects faces; polylines are drawn once |
| `ICamApiTexturedVO` | `SetTextureFromFile(filePath)` | Loads a PNG / JPG / BMP / TGA and maps it onto the faces via their UV coordinates (`AddVertexUV` / `AddVerticesUV`); an empty path drops the texture. The file is read and uploaded lazily on the next repaint, so this may be called from any thread. Textured faces are drawn unlit, modulated by the current colour; faces without UVs render as usual |
| `ICamApiTextVO` | `AddLabel(p, text) → ICamApiTextLabel`, `ClearLabels()` | Text labels attached to scene points: a label always faces the screen, keeps its size at any zoom and is drawn on top of the geometry, in the font and colours of the snap hints. Labels are hidden with the object (`Visible`) and are **not** removed by `ICamApiRenderableVO.Clear` |

`ICamApiTextLabel` (returned by `AddLabel`; changing a property redraws the label at once):
`GetText()` / `SetText(text)` — line breaks (CR LF) split it into lines; `GetPosition()` /
`SetPosition(p)` — the point in the coordinate system of the visual object (its `Transform`
applies); `GetOffset()` / `SetOffset(x, y)` — shift of the text right and up from the projected
point, in pixels at 100% display scale (raw `OffsetX` / `OffsetY`, default 0). After `ClearLabels`
a label is detached: it reads as empty and ignores changes.

```csharp
using var textCom = objCom.AsText();
using var labelCom = textCom.AddLabel(new TST3DPoint { X = 0, Y = 0, Z = 10 }, "Datum A");
labelCom.SetOffset(8, 8);
```

### TCamApiMaterialPreset

Shading preset for **lit** faces (`AsMaterial().SetPreset(...)`); ignored when `Lit` is false.

| Value | Look |
|---|---|
| `ampStandard` | Default surface shading |
| `ampShiny` | Glossy — pronounced specular highlights |
| `ampMatte` | Flat, diffuse only, no highlights |
| `ampWood` | Wood-like shading |

### ICamApiMaterialRegistry

Catalogue of the rendering materials available in the application — the ids `SetMaterialID`
takes. Read-only: the built-in set is fixed (vendor `core`), and materials shipped by extensions
are not accepted yet. **Access:** `appCom.MaterialRegistry()` (helper `MaterialRegistryHelper`).

| Helper method | Description |
|---|---|
| `Count()` | Number of installed materials (placeholders for missing packs are not counted) |
| `GetItem(index)` | Installed material by zero-based index → `ICamApiMaterialAsset` |
| `Find(assetId)` | Material by its id; a null wrapper when it is not installed. Use it to check an id before assigning — assigning an id that is not installed still succeeds |
| `AssetID()` (on the asset) | Identifier as written in files, always vendor-qualified: `core/gunmetal` |
| `Caption()` (on the asset) | Human-readable name for lists and dialogs (localized for the built-in set) |

```csharp
using var registryCom = appCom.MaterialRegistry();
using var assetCom = registryCom.Find("core/gunmetal");
if (!assetCom.IsNull)
{
    using var materialCom = objCom.AsMaterial();
    materialCom.SetMaterialID(assetCom.AssetID());
}
```

### Picking and draggable handles

Set `Selectable` to make an object pickable by clicking its geometry, and register an
`ICamApiViewInteractionHandler` to receive events. Callbacks run on the viewport's GUI
thread, and may call back into the object (`Clear`/`AddMesh`) — those are serialized
internally.

| Helper method | Description |
|---|---|
| `SetSelectable(value)` | Object can be picked; hotspots then show only while it is selected (clearing it shows them unconditionally) |
| `AddHotSpot(p) → int` | Draggable handle at a world position, drawn as the default marker |
| `ClearHotSpots()` | Removes all handles |
| `SetInteractionHandler(handler)` | Attaches the callback object (`null` detaches) |
| `GetUseSnapOnDrag()` / `SetUseSnapOnDrag(value)` | When `true`, a dragged handle goes to the scene point under the cursor, snapped to the geometry the same way as the points of the built-in windows, instead of the ground `Z=0` plane. `false` by default |

| Handler callback | Fires when |
|---|---|
| `OnHotSpotDragStart(spotId)` | A drag of that handle began |
| `OnHotSpotDrag(spotId, p, rayOrigin, rayDir)` | Continuously while dragging. `p` is the cursor projected onto the ground `Z=0` plane — or, with `UseSnapOnDrag` set, the snapped scene point under the cursor; `rayOrigin`/`rayDir` give the full pick ray so you can project onto your own constraint instead |
| `OnHotSpotDragEnd(spotId)` | The drag finished |
| `OnSelectedChanged(selected)` | The object was selected or deselected |

```csharp
private sealed class PickHandler(Action<string> onPicked) : ICamApiViewInteractionHandler
{
    public void OnHotSpotDragStart(int spotId) { }
    public void OnHotSpotDrag(int spotId, TST3DPoint p, TST3DPoint rayOrigin, TST3DPoint rayDir) { }
    public void OnHotSpotDragEnd(int spotId) { }

    public void OnSelectedChanged(bool selected)
    {
        if (selected)
            onPicked("object picked");
    }
}

var handler = new PickHandler(msg => log.Info(msg));   // keep it alive while attached
using (var interactiveCom = objCom.AsInteractive())
{
    interactiveCom.SetSelectable(true);
    interactiveCom.SetInteractionHandler(handler);
}
```

> **Keep the handler referenced** for as long as it is attached — it is a managed object
> held by native code, and nothing else roots it.

> **Handle ids are 1-based, assigned in call order, and reused after `ClearHotSpots()`** —
> ids cached across a rebuild must be dropped when the hotspots are cleared, or they will
> refer to different handles.

For richer handles, the raw interface also offers
`AddHotSpotShaped(p, shape, screenScaled, rigid, decorative) → int` and
`UpdateHotSpotShaped(id, p, shape, screenScaled, rigid, decorative)`, where `shape` is an
`ICamApiMeshBuilder`. The shape replaces the default marker: it is built in the handle's local frame (origin at the
handle position), uses the object's current colour, is drawn on top of all geometry, follows the handle while it is
dragged, and is itself the pick target. `screenScaled` keeps a constant on-screen size (coordinates in screen
units) instead of world units; `rigid` keeps the handle in place while dragged, so only the drag callback fires and
the handler drives the edit (a rotation dial that stays centred); `decorative` draws the handle without letting it
be hovered or grabbed. `UpdateHotSpotShaped` replaces the position and shape of a shaped handle and keeps its id, so
handles can be re-placed while another one is dragged. Both are `Invoke`-only — no helper wrapper:

```csharp
using var interactiveCom = objCom.AsInteractive();
using var knobCom = factoryCom.CreateMeshBuilder();
// ... fill knobCom with the knob mesh, in screen units around (0, 0, 0)
var center = new TST3DPoint { X = 0, Y = 0, Z = 0 };
int knobId = interactiveCom.Invoke(o => o.AddHotSpotShaped(center, knobCom.Instance, true, false, false));
```

### ICamApiGizmo

The same move/rotate manipulator ENCY uses to set the work coordinate system.
`CreateGizmo` returns `ICamApiGizmo` directly; the same object also exposes
`ICamApiVisualObject` via `QueryInterface` (`gizmoCom.AsInstanceOf<ICamApiVisualObject>()`), so it
enumerates and is removed like any other visual object. `ICamApiGizmoHandler.OnGizmoChanged`
fires on the viewport's GUI thread.

| Helper method | Description |
|---|---|
| `GetMatrix()` / `SetMatrix(m)` | Placement — reading it returns the current (possibly dragged) transform |
| `SetVisible(v)` | Visibility |
| `SetMoveX/Y/Z(v)`, `SetRotateX/Y/Z(v)` | Show and enable individual handles |
| `SetEnabledHandles(mx, my, mz, rx, ry, rz)` | All six flags in one call |
| `SetHandler(handler)` | Receives `OnGizmoChanged(matrix)` as the user drags |

```csharp
using var gizmoCom = factoryCom.CreateGizmo(managerCom);
gizmoCom.SetEnabledHandles(true, true, true, false, false, true);  // XYZ move + Z rotate
gizmoCom.SetMatrix(placement);
gizmoCom.SetHandler(new MyGizmoHandler());   // ICamApiGizmoHandler
```

### ICamApiLinearDimension

The linear dimension the built-in windows show for sizes: the distance between two points along
a direction, with extension lines, arrows and the value. A click on the value of an editable
dimension opens a field where the user types a new value, which goes to the handler.
`CreateLinearDimension` returns `ICamApiLinearDimension` directly; its scene node comes from
`dimCom.AsVisualObject()` — its `Transform` places the points, `Visible` shows the dimension.
Helper class `LinearDimensionHelper`.

| Member | Helper | Description |
|---|---|---|
| `StartPoint` / `EndPoint` (RW) | `Get/SetStartPoint`, `Get/SetEndPoint` | Points the dimension starts and ends at, in the coordinate system of the scene node's `Transform` |
| `Direction` (RW) | `GetDirection()` / `SetDirection(v)` | Direction the distance is measured along. Zero (default) measures along the line from `StartPoint` to `EndPoint` |
| `PlaneNormal` (RW) | `GetPlaneNormal()` / `SetPlaneNormal(v)` | Normal of the plane the dimension is drawn in; the dimension line is shifted from the points in that plane across `Direction`. Z axis by default |
| `Offset` (RW) | `GetOffset()` / `SetOffset(value)` | Distance from the points to the dimension line, in scene units. Default 0 |
| `Value` (R) | `GetValue()` | Distance shown, with the sign: from `StartPoint` to `EndPoint` along `Direction`, negative when `EndPoint` lies against `Direction`; with zero `Direction` the length between the points |
| `Editable` (RW) | `GetEditable()` / `SetEditable(value)` | The user can click the value and type a new one. `true` by default |
| `Color` (RW) | `GetColor()` / `SetColor(value)` | `0x00BBGGRR` (Delphi `TColor`) |
| `SetHandler(handler)` | `SetHandler(handler)` | Attaches an `ICamApiDimensionHandler` (`null` detaches) |

`ICamApiDimensionHandler.OnValueEntered(value)` fires on the viewport's GUI thread when the user
entered a value: typed and confirmed with Enter, an expression (`2*3`) computed, or a step of the
mouse wheel. Esc after a step sends the value from before editing; a click elsewhere drops what was
typed and not confirmed. The field shows `Value` with its sign, and `value` comes with the sign
typed. **The dimension does not change by itself:** the handler changes what it measures and moves
the points.

```csharp
private sealed class WidthHandler(ComWrapper<ICamApiLinearDimension> dimCom, Action<double> setWidth)
    : ICamApiDimensionHandler
{
    public void OnValueEntered(double value)
    {
        setWidth(value);                                         // change the model
        dimCom.SetEndPoint(new TST3DPoint { X = value, Y = 0, Z = 0 });   // move the dimension
    }
}

var dimCom = factoryCom.CreateLinearDimension(managerCom);   // lives with the scene: dispose on cleanup
dimCom.SetStartPoint(new TST3DPoint { X = 0, Y = 0, Z = 0 });
dimCom.SetEndPoint(new TST3DPoint { X = width, Y = 0, Z = 0 });
dimCom.SetOffset(10);
var dimHandler = new WidthHandler(dimCom, w => width = w);   // keep it referenced while attached
dimCom.SetHandler(dimHandler);
```

### Cleaning up

Objects live in the scene until explicitly removed, so a plugin that draws into ENCY's main
scene **must** remove what it added — on rebuild and on unload:

```csharp
foreach (var objCom in _myObjects)
{
    factoryCom.RemoveVisualObject(managerCom, objCom);
    objCom.Dispose();
}
_myObjects.Clear();
```

`RemoveVisualObject` takes the scene node: for a gizmo pass `gizmoCom.AsInstanceOf<ICamApiVisualObject>()`,
for a dimension `dimCom.AsVisualObject()`.

---

## Context-menu extensions

Extensions that add items to context menus of the main window. Each is an extension entry point —
the class implements `IExtension` plus the interface below and is declared in `*.settings.json`
under the group key shown. None of them has a helper.

### Operation and geometry-node menus

`IExtensionOperationPopup` (group `operation_popup`, `CAMAPI.TechnologyForm`) and
`IExtensionGeomModelNodePopup` (group `geom_model_node_popup`, `CAMAPI.GeometryModelForm`) build the menu on a technology
operation and on a geometry-tree node. ENCY calls `Build(context, out TResultStatus)`; the
context gives the selection, the active project and the menu builder:

| Operation menu | Geometry-node menu | Description |
|---|---|---|
| `IExtensionOperationPopupBuildContext` | `IExtensionGeomModelNodePopupBuildContext` | Passed to `Build` |
| `.SelectedOperation` (`ICamApiTechOperation*`) | `.SelectedNode` (`ICAMAPIGeometryTreeNode*`) | The selected operation / geometry-tree node |
| `.ActiveProject` (`ICamApiProject*`) | `.ActiveProject` | Active project |
| `.OperationPopup` (`ICamApiTechnologyFormOperationPopup*`) | `.NodePopup` (`ICamApiGeomModelNodePopup*`) | The menu to modify |

The menu builders `ICamApiTechnologyFormOperationPopup` / `ICamApiGeomModelNodePopup` share one shape:

| Method | Description |
|---|---|
| `GetItems(out TResultStatus) → IListString*` | Names of the menu items, in their original order |
| `GetItem(name, out TResultStatus) → …PopupItem*` | Item by its unique name; null if not found |
| `AddItem(name, caption, enabled, onClicked, out TResultStatus)` | Adds a visible item (`enabled` = `false` keeps it visible but disabled); an empty `caption` adds a separator |
| `Clear(out TResultStatus)` | Removes all items |

An item (`ICamApiTechnologyFormOperationPopupItem` / `ICamApiGeomModelNodePopupItem`) has `Name`
(unique, for identification), `Caption` (empty for a separator), `Enabled` (it can be disabled but
visible) and `OnClicked` (RW). The click handler — `ICamApiTechnologyFormOperationPopupItemOnClicked`
/ `ICamApiGeomModelNodePopupItemOnClicked` — gets `OnItemClicked(context, out TResultStatus)` with
`IExtensionOperationPopupItemOnClickedContext` / `IExtensionGeomModelNodePopupItemOnClickedContext`:
`SelectedOperation` / `SelectedNode`, `ActiveProject` and `PopupItem` (the clicked item).

```csharp
public class MyOperationPopup : IExtension, IExtensionOperationPopup
{
    public IExtensionInfo? Info { get; set; }

    public void Build(IExtensionOperationPopupBuildContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            var popup = context.OperationPopup;
            popup.AddItem("myPlugin.calcNc", "Calculate NC", true, new MakeNcOnClicked(), out resultStatus);
        }
        catch (Exception ex)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = ex.Message;
        }
    }
}

public class MakeNcOnClicked : ICamApiTechnologyFormOperationPopupItemOnClicked
{
    public void OnItemClicked(IExtensionOperationPopupItemOnClickedContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        var operation = context.SelectedOperation;   // ICamApiTechOperation the menu was opened on
        // ... act on the operation; report a failure in resultStatus
    }
}
```

> See: [`ExtensionOperationPopup/ExtensionOperationPopupNet/project/main/ExtensionOperationPopup.cs`](../../ExtensionOperationPopup/ExtensionOperationPopupNet/project/main/ExtensionOperationPopup.cs);
> geometry-node menu — [geometry.md → IExtensionGeomModelNodePopup](geometry.md#14-iextensiongeommodelnodepopup--context-menu);
> registration and boilerplate — [extension-entry-points.md](../general/extension-entry-points.md).

### Project report, postprocessor and tools-list menus

`IExtensionProjectReportPopup` (group `project_report_popup`), `IExtensionPostprocessorPopup`
(`postprocessor_popup`) and `IExtensionToolsListPopup` (`tools_list_popup`), all in
`CAMAPI.ApplicationMainForm`, add items to the popup menu of the project report, of the
postprocessor and of the tools list. They share one shape — a fixed list of items:

| Member | Description |
|---|---|
| `ItemsCount` (R) | Number of items this extension provides |
| `GetItemCaption(itemIndex) → string` | Caption of the item |
| `ExecuteItem(itemIndex, activeProject, out TResultStatus)` | Runs the item's action on the active project (`ICamApiProject*`) |

> See: [`ProjectToolsList/ExtensionToolsListPopupNet/project/main/ExtensionToolsListPopup.cs`](../../ProjectToolsList/ExtensionToolsListPopupNet/project/main/ExtensionToolsListPopup.cs),
> [`GCodeGeneration/ExtensionPostprocessorPopupNet/project/main/ExtensionPostprocessorPopup.cs`](../../GCodeGeneration/ExtensionPostprocessorPopupNet/project/main/ExtensionPostprocessorPopup.cs),
> [`Technologist/Operation/ExtensionProjectReportNet/project/main/ExtensionProjectReportPopup.cs`](../../Technologist/Operation/ExtensionProjectReportNet/project/main/ExtensionProjectReportPopup.cs).

---

## ICAMAPI_UIDialogsHelper

Provides modal dialogs and file-selection dialogs. Obtained via the `UIDialogs.CreateHelper()` factory method from `CAMAPI.UIDialogs.DotnetHelper` (returns `ComWrapper<ICAMAPI_UIDialogsHelper>`; a singleton extension `Extension.UIDialogs.Core`). The same class also offers `UIDialogs.CreateWindow()` (an inspector window with an empty title), `UIDialogs.CreateEmbeddedWindow(parentHandle)` and `UIDialogs.Notify(type, title, message)` (a notification in the lower-right corner of the main window).

### Methods

| Method | Returns | Description |
|---|---|---|
| `CreateWindow(winCaption) → ICAMAPI_UIDialogWindow*` | `ICAMAPI_UIDialogWindow*` | Creates a custom property-inspector window |
| `CreateEmbeddedWindow(winCaption, parentWnd) → ICAMAPI_UIDialogWindow*` | `ICAMAPI_UIDialogWindow*` | Same, but the inspector is embedded as a **child** of `parentWnd` (HWND) instead of a top-level window — so the native property inspector can sit inside your own form. Fill `PropIterator` and call `Show()`; it stays embedded until released; `Refresh()` shows the values the extension changed itself. Works only on the ENCY main thread — see [Embedding the inspector in your own window](#embedding-the-inspector-in-your-own-window) |
| `MessageBox(msg, dlgType, buttons, defaultButton, title) → TUIButtonType` | `TUIButtonType` | Shows a modal message box |
| `SelectFolderDialog(title, ref folder) → boolean` | `bool` | Opens a folder-picker dialog |
| `SelectFileDialog(title, filter, initialFolder) → string` | `string` | Opens a single-file-picker dialog; returns empty string on cancel |
| `SelectFilesDialog(title, filter, initialFolder) → IListString*` | `IListString*` | Opens a multi-file-picker dialog |
| `SaveFileDialog(title, filter, initialFolder, initialFile) → string` | `string` | Opens a save-file dialog; returns empty string on cancel |
| `ProcessMessages()` | — | Pumps the Windows message queue (use inside long loops) |

No helper wraps these methods — call them via `helperCom.Invoke(h => h.…)`.

### ICAMAPI_UIDialogWindow

The inspector window `CreateWindow` / `CreateEmbeddedWindow` return. Helper class
`UIDialogWindowHelper` (namespace `CAMAPI.UIDialogs.DotnetHelper`); for the modal case prefer
[`CamApiInspectorWindow`](#camapiinspectorwindow).

| Member | Helper | Description |
|---|---|---|
| `PropIterator` (RW, `IST_CustomPropIterator*`) | `GetPropIterator()` / `SetPropIterator(iteratorCom)` | The properties the window shows |
| `PropIteratorGetter` (RW, `IPropIteratorGetter*`) | `GetPropIteratorGetter()` / `SetPropIteratorGetter(getterCom)` | Alternative to `PropIterator`: an object whose `GetValue()` returns the iterator (managed implementation: `PropIteratorGetter`) |
| `WindowCaption` (RW) | — | Title of the window |
| `Buttons` (RW, `SetOfTUIButtonType`) | — | Buttons under the rows, a `TUIButtonTypeFlags` bitmask — build it with `MessageBoxHelper.BuildButtons` |
| `OnClose` (RW, `ICAMAPI_UIDialogWindowOnClose*`) | — | Receives `OnClose(button)` when the window closes (managed implementation: `CamApiInspectorWindowOnClose { OnCloseDelegate = … }`) |
| `Show()` | `Show()` | Shows the window non-modally |
| `ShowModal() → TUIButtonType` | `ShowModal()` | Shows the window modally and returns the button the user pressed |
| `Refresh()` | `Refresh()` | Reads the properties again and shows their current values without recreating the window; the embedded window keeps its scroll position. Call it after the extension changed a value itself; values typed in the window reach the setters without it. Call it on the ENCY main thread |

`ICAMAPI_UIDialogWindowOnClose.OnClose(button)` is the close callback interface. `CAMAPI.UIDialogs` also declares
`IPropIteratorSetter` (`SetValue(iterator)`), which no member of the API takes.

### TMessageDialogType enum

| Value | Icon |
|---|---|
| `mdtWarning` (0) | Warning triangle |
| `mdtError` (1) | Error X |
| `mdtInformation` (2) | Information circle |
| `mdtConfirmation` (3) | Question mark |
| `mdtCustom` (4) | No icon |

### TUIButtonType / TUIButtonTypeFlags

`TUIButtonType` names one button — the value `MessageBox` / `ShowModal` return and the
`defaultButton` you pass: `btOk`, `btCancel`, `btAbort`, `btRetry`, `btIgnore`, `btYes`, `btNo`,
`btClose`, `btHelp`, `btTryAgain`, `btContinue`, `btAll`, `btNoToAll`, `btYesToAll`.

Button **sets** (`Buttons`, the `buttons` argument of `MessageBox`) are a `ushort` bitmask of
`TUIButtonTypeFlags`:

```
btfNone = 0, btfOk = 1, btfCancel = 2, btfAbort = 4, btfRetry = 8, btfIgnore = 16,
btfYes = 32, btfNo = 64, btfClose = 128, btfHelp = 256,
btfTryAgain = 512, btfContinue = 1024, btfAll = 2048,
btfNoToAll = 4096, btfYesToAll = 8192
```

The `MessageBoxHelper.BuildButtons(params TUIButtonType[]) → ushort` helper builds the set:

```csharp
var buttons = MessageBoxHelper.BuildButtons(TUIButtonType.btYes, TUIButtonType.btNo);
```

### Message box example

```csharp
using var helperCom = UIDialogs.CreateHelper();
if (helperCom.IsNull)
    throw new Exception("UIDialogs helper unavailable");

var buttons = MessageBoxHelper.BuildButtons(TUIButtonType.btOk, TUIButtonType.btCancel);
TUIButtonType result = helperCom.Invoke(helper => helper.MessageBox(
    "Do you want to continue?",
    TMessageDialogType.mdtConfirmation,
    buttons,
    TUIButtonType.btOk,
    "My Extension"));

if (result == TUIButtonType.btOk)
{
    // user confirmed
}
```

> See: [`UI/ExtensionUtilityMessageBoxNet/project/main/ExtensionUtilityMessageBox.cs`](../../UI/ExtensionUtilityMessageBoxNet/project/main/ExtensionUtilityMessageBox.cs)

### File dialog example

```csharp
using var pathsCom = appCom.Paths();
var ncFolder = pathsCom.NCProgramsFolder();
string file = helperCom.Invoke(helper => helper.SelectFileDialog(
    "Select NC program",
    "NC files (*.nc)|*.nc|All files (*.*)|*.*",
    ncFolder));

if (!string.IsNullOrEmpty(file))
{
    // use the selected file
}
```

---

## SimplePropIterator

`SimplePropIterator` is a helper class from `CAMAPI.UIDialogs.DotnetHelper` that builds an `IST_CustomPropIterator` — the property bag used by `ICAMAPI_UIDialogWindow`. It lets you define a form by adding typed properties one by one. The inspector reads and writes the values through the getter and setter you pass, while the user edits them.

### Add methods

Each `Add` method returns a `SimplePropIterator` for the added property: properties added through it become its children, and its `With` methods set the property up.

| Method | Description |
|---|---|
| `AddComplexProp(caption)` | A section: its children are shown under it, the section folds |
| `AddStringProp(caption, getter, setter)` | Text field |
| `AddIntegerProp(caption, getter, setter)` | Integer field |
| `AddDoubleProp(caption, getter, setter)` | Number field |
| `AddBooleanProp(caption, getter, setter)` | Switch |
| `AddEnumIndexedProp(caption, getter, setter, params string[] values)` | Drop-down; the value is the 0-based index of the item |
| `AddEnumIndexedProp(caption, getter, setter, fill)` | Same; `fill` receives the `IST_CustomEnumIndexedPropHelper` — call `list.Add(caption, icon)` per item (items with icons) |
| `AddEnumIdProp(caption, getter, setter, params KeyValuePair<string, string>[] values)` | Drop-down; the value is the string id of the item (key — the stored id, value — the caption) |
| `AddEnumIdProp(caption, getter, setter, fill)` | Same; `fill` receives the `IST_CustomEnumWithIDPropHelper` — call `list.Add(id, caption, icon)` per item |

Getters and setters are plain delegates (`OnGetStringValue` / `OnSetStringValue`, `OnGetIntegerValue`
/ `OnSetIntegerValue`, `OnGetDoubleValue` / `OnSetDoubleValue`, `OnGetBooleanValue` /
`OnSetBooleanValue`), so lambdas fit. `UIDialogs.CreateSimplePropIterator()` is the same as
`new SimplePropIterator()`.

### Setting a property up

Call these on the object an `Add` method returned. The `With…` methods return the same object, so
calls chain; `AddButton` returns the button index and ends the chain. Called on the root they throw.

| Method | Description |
|---|---|
| `WithHint(hint)` | Hint shown when the mouse rests on the row |
| `WithUnits(units)` | Units after the value, e.g. `"mm"` |
| `WithIcon(iconFile)` | Icon of the row, a PNG file |
| `WithReadOnly(isReadOnly)` | The value is shown but cannot be edited while `isReadOnly()` returns `true`. Throws for a property that cannot be read-only |
| `AddButton(caption, iconFile, hint, onClick, state = cpbsClickable) → int` | Action button in the row; returns its index. `caption` may be empty when there is an icon; `iconFile` is a PNG path or empty. `onClick` (`OnButtonClickAction`, no arguments) runs on the ENCY main thread, and the inspector reads the properties again after it, so the action may change values and button states |
| `SetButtonState(index, state)` | `TCustomPropButtonState`: `cpbsClickable`, `cpbsDisabled`, or a toggle: `cpbsToggleIsOff` / `cpbsToggleIsOn` |
| `Prop` | The underlying `IST_AbstractPropHelper`, for the rest of its settings; null on the root |

Lower level: `Iterator` (the wrapped `ComWrapper<IST_SimplePropIterator>`), `MoveToRoot()`, and
`AddNewProp(property, parentIndex)` to add an `IST_CustomProp` created outside this class.

```csharp
using var props = new SimplePropIterator();
var stock = props.AddComplexProp("Stock");
stock.AddDoubleProp("Depth", () => values.Depth, v => values.Depth = v)
    .WithUnits("mm")
    .WithHint("Depth of the pocket from the top of the stock")
    .AddButton("Measure", measureIconPng, "Measure the depth on the drawing", MeasureDepth);
```

> See: [`UI/ExtensionUtilityDialogWindowNet/project/main/ExtensionUtilityDialogWindow.cs`](../../UI/ExtensionUtilityDialogWindowNet/project/main/ExtensionUtilityDialogWindow.cs) — hints, a number in mm, a read-only row and a row button.

Dispose the root `SimplePropIterator` after the window that shows it is released: it releases the properties it created.

---

## CamApiInspectorWindow

`CamApiInspectorWindow` is a high-level pattern that combines `ICAMAPI_UIDialogsHelper.CreateWindow` with `SimplePropIterator` into a single class. It wraps the modal dialog lifecycle:

1. Build the property iterator with `Add` calls.
2. Call `Show()` — the ENCY inspector window appears and blocks until the user closes it.
3. Use the values the setters received after the user presses OK.

| Member | Description |
|---|---|
| `new CamApiInspectorWindow()` | Creates the inspector window (through `UIDialogs.CreateHelper().CreateWindow`) |
| `Caption` (get/set) | Title of the window |
| `SetButtons(ushort buttons)` | Buttons under the rows — `MessageBoxHelper.BuildButtons(...)` |
| `SetPropIterator(SimplePropIterator)` | Properties to show |
| `SetPropIterator(IST_CustomPropIterator)` / `SetPropIteratorGetter(IPropIteratorGetter)` | Raw alternatives |
| `Show() → TUIButtonType` | Shows the window **modally** and returns the button the user pressed |
| `Show(OnDialogWindowClose onClose)` | Shows the window **non-modally**; `onClose(button)` is called when it closes |
| `Refresh()` | Shows the current values after the extension changed them itself |
| `Dispose()` | Releases the window |

### Typical pattern

```csharp
var outputPath = @"C:\output";
var count = 1;
var overwrite = false;

using var window = new CamApiInspectorWindow { Caption = "My Settings" };
using var props = new SimplePropIterator();
props.AddStringProp("Output folder", () => outputPath, v => outputPath = v);
props.AddIntegerProp("Number of copies", () => count, v => count = v);
props.AddBooleanProp("Overwrite existing files", () => overwrite, v => overwrite = v);

window.SetPropIterator(props);
window.SetButtons(MessageBoxHelper.BuildButtons(TUIButtonType.btOk, TUIButtonType.btCancel));
if (window.Show() == TUIButtonType.btOk)
{
    // use outputPath, count, overwrite
}
```

### Non-modal usage

For a floating panel that does not block the calling thread, pass a close callback to `Show`: `Show(onClose)` shows the window non-modally and calls `onClose(button)` when it closes. Keep the window and the property iterator alive until then — do not put them in a `using` that ends when `Run` returns:

```csharp
_window = new CamApiInspectorWindow { Caption = "My Settings" };   // fields, not using
_props = new SimplePropIterator();
_props.AddDoubleProp("Depth", () => _depth, v => _depth = v).WithUnits("mm");

_window.SetPropIterator(_props);
_window.SetButtons(MessageBoxHelper.BuildButtons(TUIButtonType.btOk, TUIButtonType.btCancel));
_window.Show(button =>
{
    if (button == TUIButtonType.btOk)
    {
        // use _depth
    }
    // release when done: the window first, then the properties
});
```

On the raw `ICAMAPI_UIDialogWindow` the same is `OnClose` (an `ICAMAPI_UIDialogWindowOnClose`, e.g. `new CamApiInspectorWindowOnClose { OnCloseDelegate = … }`) plus `Show()`; `ShowModal()` is the blocking variant.

### Embedding the inspector in your own window

`CreateEmbeddedWindow` gives the same inspector as a child window, so ENCY's native property editor
sits inside your own WPF window instead of a separate dialog. `CreateWindow` cannot do this: its
window always has its own frame and caption.

It looks like the other inspectors of ENCY: sections that fold, icons, units, hints on the rows,
switches, drop-downs and action buttons in the rows, in the theme and scale of ENCY. OK and Cancel
under the rows come to `OnClose`; set `Buttons` before `Show` to change them. A value the user types
reaches your setter at once, not on OK.

The inspector is a native ENCY window and works only on the **ENCY main thread** — the thread
`IExtensionUtility.Run` is called on. Your WPF window cannot live there (the ENCY main thread is MTA,
WPF needs STA), so the two sit on different threads:

| What | Thread |
|---|---|
| WPF window, its `HwndHost` and the container HWND | the window's STA thread (`WindowHelper.ShowStaWindow`) |
| `CreateEmbeddedWindow`, `PropIterator` / `PropIteratorGetter`, `OnClose`, `Show`, `Refresh`, the final release | ENCY main thread |
| `SimplePropIterator` getters / setters, row button actions, `ICAMAPI_UIDialogWindowOnClose.OnClose` | ENCY main thread (called by the inspector) |

What goes wrong otherwise:

- **`ComWrapper.Invoke` / `InvokeAndWrap` from the WPF thread** do not reach the main thread: on an STA
  thread they run the call on a pool thread, where the inspector is created with no message loop and
  stays blank and dead. Post every call to the main thread instead. On the ENCY main thread, which is
  MTA, they run the call right on it, starting with SDK 3.0.21.
- **Creating the inspector on the WPF thread** puts a VCL window on a foreign thread: it paints, but
  editing breaks.
- **Re-parenting the window from `CreateWindow`** into your window keeps ENCY's caption and frame.

A working pattern, as in the example:

1. In `Run`, create a small main-thread dispatcher — a hidden message window on the ENCY main
   thread; actions posted to it run from the ENCY message loop.
2. Show the WPF window with `WindowHelper.ShowStaWindow`. Its `HwndHost.BuildWindowCore` creates a
   plain container HWND and posts the inspector creation to the main thread with that HWND as `parentWnd`.
3. ENCY sizes the inspector to the parent only once: on every `OnWindowPositionChanged` resize the
   inspector (the container's only child) with `SetWindowPos(..., SWP_ASYNCWINDOWPOS)`, so the WPF
   thread never waits for a busy ENCY.
4. Setters run on the main thread: change your data there and update WPF through `Dispatcher.BeginInvoke`.
5. In `OnClosing`, cancel the first close, release the inspector on the main thread, then close again.
   `OnClose` from the inspector's OK / Cancel bar closes the window through `Dispatcher.BeginInvoke`.

**Refresh.** When the extension changes a value itself — say, a "Measure" button measured the depth on the
drawing — call `Refresh()` on the ENCY main thread: the inspector reads the properties again and keeps its scroll
position. A row button does not need it: the inspector reads the properties again after the button action.
A value typed into a row does not update the other rows: when one of them is computed from it, post `Refresh()`
to the main thread from the setter. Do not call it inside the setter — the inspector is still handling that row.

Older ENCY builds do not commit the row being edited when OK in the inspector bar is pressed: the
value typed without **Enter** never reaches the setter.

```csharp
// On the ENCY main thread (posted from HwndHost.BuildWindowCore)
var properties = BuildProperties();
var inspectorCom = UIDialogs.CreateEmbeddedWindow((long)containerHwnd);
properties.MoveToRoot();
using (var iteratorCom = properties.Iterator.InvokeAndWrap(it => it as IST_CustomPropIterator))
    inspectorCom.SetPropIterator(iteratorCom);
inspectorCom.Invoke(inspector =>
    inspector.OnClose = new CamApiInspectorWindowOnClose { OnCloseDelegate = OnInspectorButton });
inspectorCom.Show();

// later, on the ENCY main thread, after the extension changed a value itself
inspectorCom.Refresh();

// when the window closes, also on the ENCY main thread: the inspector first, then the properties
inspectorCom.Dispose();
properties.Dispose();
```

> See: [`UI/ExtensionEmbeddedInspectorNet/`](../../UI/ExtensionEmbeddedInspectorNet/project/main/) —
> `EncyMainThread.cs` (main-thread dispatcher), `InspectorHost.cs` (`HwndHost`), `StockWindow.xaml.cs`
> (**Reset** that calls `Refresh`).

---

## Complete example: viewport control utility

> See: [`UI/ExtensionManageViewNet/project/main/ExtensionManageView.cs`](../../UI/ExtensionManageViewNet/project/main/ExtensionManageView.cs)

```csharp
public void Run(IExtensionUtilityContext context, out TResultStatus resultStatus)
{
    resultStatus = default;
    try
    {
        using var appCom        = ComWrapper.Create(context.CamApplication);
        using var mainFormCom   = appCom.MainForm();
        long      hwnd          = mainFormCom.MainWindowHandle();
        var       viewPortCom   = mainFormCom.MainViewPort();

        // Snap to top view
        using var cubeCom = viewPortCom.GetCube();
        cubeCom.Rotate(TViewCubeRotateMode.vcrmFaceTop);

        // Zoom to fit with animation
        viewPortCom.ZoomAll(fluently: true);

        // Show a custom window parented to the CAM window
        WindowHelper.ShowStaWindow(hwnd,
            () => new ViewControlWindow(viewPortCom),
            () => { /* on window close */ });
    }
    catch (Exception e)
    {
        resultStatus.Code = TResultStatusCode.rsError;
        resultStatus.Description = e.Message;
    }
}
```
