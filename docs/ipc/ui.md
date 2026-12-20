# ENCY CAM IPC API — UI Domain

This document covers the out-of-process UI interfaces for controlling the ENCY main window, 3D viewport, view cube, and the Prime multi-instance shell.

The meaning of the members is the same as in the in-process API — read [`../api/ui.md`](../api/ui.md) for it. This document lists what differs over IPC. Automation of the interface (`GetUiAutomation` of the main form and of the Prime view model) has its own page: [ui-automation.md](ui-automation.md).

Most IPC UI methods take a `TExecuteContext` parameter in place of the CAMAPI `out TResultStatus` (see [`connection.md`](connection.md#texecutecontext)); CAMAPI properties become `GetXxx(ctx)` / `SetXxx(value, ctx)` functions. Some members have no context — the tables below show them without `ctx`: `BeginFreeze`, `EndFreeze`, the file, dialog and cloud/PLM actions of the main form, the getters of `ICamIpcMainFormUiInfo`, the members of `ICamIpcGeometryPickResult`, a few members of the Prime view model and the list-editing members of `ICamIpcListPrimeViewModel`. The `CAMIPC.DotnetHelper` extension methods create the context and throw on `rsError`; members without a helper are called raw:

```csharp
var ctx = new TExecuteContext();
mainFormCom.Invoke(f => f.OpenProject(projectFile, ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception(ctx.ResultStatus.Description);
```

A main form helper that returns an object (`GetVisibilityManager()`, `GetHotkeyManager()`, `GetMainViewPort()`
and the like) throws on `rsError` instead of returning a null wrapper.

None of the interfaces in this document except `ICamIpcGeometryPickResult` has `GetInstanceId()`.

---

## Table of Contents

1. [ICamIpcApplicationMainForm — remote main window](#icamipcapplicationmainform)
2. [Managers of the main form](#managers-of-the-main-form)
3. [ICamIpcMainFormUiInfo — UI state snapshot](#icamipcmainformuiinfo--ui-state-snapshot)
4. [ICamIpcViewPort — remote 3D viewport](#icamipcviewport)
5. [ICamIpcViewCube — remote view cube](#icamipcviewcube)
6. [ICamIpcPrimeView — not implemented](#icamipcprimeview)
7. [ICamIpcPrimeViewModel — Prime shell lifecycle and instance management](#icamipcprimeviewmodel)
8. [ICamIpcListPrimeViewModel — Prime instance list](#icamipclistprimeviewmodel)
9. [ICamIpcTechnologyForm and ICamIpcGeometryModelForm](#icamipctechnologyform-and-icamipcgeometrymodelform)

---

## ICamIpcApplicationMainForm

The IPC proxy for the ENCY main application window. Obtained via `ICamIpcApplication.MainForm` or `ICamIpcApplication.GetMainFormTimeOut(timeout)` — helpers `applicationCom.MainForm()` and `applicationCom.GetMainFormTimeOut(timeout)`. `ICamIpcApplication.IsMainFormReady` tells whether the main form can be taken right now (see [`application.md`](application.md)).

Not over IPC (CAMAPI only): `GetTechnologyForm`, `Close`, `ProcessMessages`. Over IPC only (no CAMAPI counterpart): `ShowPhonePairing` — see [Application actions](#application-actions).

### Event registration

```
RegisterHandler(handlerIdent, handler, listener, ctx)
UnregisterHandler(handlerIdent, ctx)
```

Helpers: `mainFormCom.RegisterHandler(handlerIdent, handler, listener)`, `mainFormCom.UnregisterHandler(handlerIdent)`.

Handler interfaces for the main form (IPC versions mirror the in-process set):

| Interface | Method | Fires when |
|---|---|---|
| `ICamIpcHandlerApplicationMainFormIsVisibleChanged` | `ApplicationMainFormIsVisibleChanged(handlerIdent, visible)` | Comes when `GetVisible` changes, `visible` is its new value: the main window is shown or closed, or the tab of this application instance becomes current or goes to the background |
| `ICamIpcHandlerApplicationMainFormMinimizeChanged` | `ApplicationMainFormMinimizeChanged(handlerIdent, minimized)` | Window minimized or restored |
| `ICamIpcHandlerApplicationMainFormUiInfoChanged` | `ApplicationMainFormUiInfoChanged(handlerIdent, uiInfo)` | Any UI state change |
| `ICamIpcHandlerApplicationMainFormActiveMainTabChanged` | `ApplicationMainFormActiveMainTabChanged(handlerIdent, tabId)` | The active main tab changed — see [Main tabs](#main-tabs) |
| `ICamIpcHandlerApplicationMainFormSaveInCloudClicked` | `ApplicationMainFormSaveInCloudClicked(handlerIdent)` | Cloud save button clicked |
| `ICamIpcHandlerApplicationMainFormShareClicked` | `ApplicationMainFormShareClicked(handlerIdent)` | Share button clicked |
| `ICamIpcHandlerApplicationMainFormCloudChatClicked` | `ApplicationMainFormCloudChatClicked(handlerIdent)` | Cloud chat icon clicked |
| `ICamIpcHandlerApplicationMainFormReloadCloudProjectClicked` | `ApplicationMainFormReloadCloudProjectClicked(handlerIdent)` | Reload cloud project clicked |

> **Tabs of the main window.** Each tab of the main window is a separate application process
> with its own project and its own extension instances. An extension learns about tab switching
> from `ApplicationMainFormIsVisibleChanged`. The event comes after the tab has switched.
> [`ApplicationActiveProjectChanged`](application.md#applicationactiveprojectchanged) does not
> come on a tab switch.

`ApplicationMainFormIsVisibleChanged` is sent to the handlers of both
`ICamIpcApplicationMainForm.RegisterHandler` and `ICamIpcApplication.RegisterHandler`; a handler
registered through both gets every change twice. The first `true` means the main window of the
instance is on the screen; after it `true` and `false` take turns. Subscribe through the
application first and only then read `ICamIpcApplication.IsMainFormReady`: while it is false the
first `true` is still to come, otherwise the current value is `GetVisible`.

### State methods

| Method | Description |
|---|---|
| `GetVisible(ctx) → boolean` | Whether the main window is visible: `false` before it is shown, after it is closed and while the tab of this instance is in the background. Helper `GetVisible()` |
| `GetUiInfo(ctx) → ICamIpcMainFormUiInfo*` | Current UI state snapshot. Helper `GetUiInfo()` |
| `GetActiveClientRect(ctx) → TCamApiRect` | Area occupied by the 3D view, in client pixels of the main window |
| `ClientToScreen(rect, ctx)` / `ScreenToClient(rect, ctx) → TCamApiRect` | Translate a rectangle between client coordinates of the main window and screen coordinates |

### Main tabs

| Method | Description |
|---|---|
| `GetActiveMainTabId(ctx) → string` | `"model"`, `"machining"` or `"simulation"` for the built-in tabs, the extension id for the tab of a `main_tab` extension, empty when the application has no main tabs or has not shown one yet. Does not wait for the main thread. Helper `GetActiveMainTabId()` |
| `SetActiveMainTab(tabId, ctx)` | Make the tab active the way the user does. Runs on the main thread; the event is sent before it returns; no event if the tab is already active. `rsError` (the active tab stays) when there is no such tab, the main tabs are locked (a project is being opened, the toolpath is calculated, a modal window is open, the tab is being switched) or the tab did not become active. Helper `SetActiveMainTab(tabId)` |

A **synchronous** `ActiveMainTabChanged` handler runs while the main thread of ENCY waits for it,
so it must not call methods that run on the main thread — `SetActiveMainTab` among them: such a
call waits until the handler times out, and with `GetTimeOut` 0 ENCY and the handler wait for
each other for good. The handler of the client whose own call switched the tab cannot call ENCY
at all — that call holds the only connection of the client.

### Project management

| Method | Description |
|---|---|
| `OpenProject(fileName, ctx)` | **Deprecated** — use [`ICamIpcApplication.OpenProjectFile`](application.md#remote-application-methods-require-texecutecontext): its Cancel of the user is no error. Opens a project file in place of the current project. When the current project has unsaved changes, ENCY asks whether to save them, as when the user opens a project: **Cancel** leaves the current project open, and the call ends with `rsError`; in a `/JOB_MODE` run the current project closes without saving. `rsError` also names the other reasons the file is not opened: the file is missing or not a project, opening a project is not available now. ENCY adds it to the recent projects as when the user opens it, but not in a `/JOB_MODE` run; to decide that per call, use `ICamIpcApplication.OpenProject` |
| `OpenProjectSnap(fileName, snapName, ctx)` | **Deprecated** — use `ICamIpcApplication.OpenProjectFile` with `snapName`. Opens a project snapshot, closing the current project as `OpenProject` does |
| `SaveCurrentProject(ctx)` | Presses the Save button |
| `SaveCurrentProjectAs(ctx)` | Presses the Save As button |
| `SaveProjectAs(fileName)` | Saves to a specified path |
| `SaveProject()` | Saves the current project |
| `ExportCurrentProject(ctx)` | Presses the Export project button |
| `ExportProjectWithHistory(fileName)` | Saves with full snapshot history |
| `ExportDrillPoints(fileName)` | Exports selected drill operation points |
| `CreateNewProject(ctx)` | Replaces the current project with a new one |
| `SaveAsMachineSetup(fileName)` | Saves as a machine setup file |
| `ImportMachineSetup(fileName)` | Imports a machine setup |
| `ExportSimulationResults(fileName)` | Exports simulation results |

### Application actions

| Method | Description |
|---|---|
| `BeginFreeze(freezeType)` | Prevents user interaction (`TFreezeInterfaceType`: `afiiGeneral`, `afiiGraphicWindow`, `afiiAllowChangeSelection`) |
| `EndFreeze()` | Restores user interaction |
| `RunAppSetup(out settingsChanged)` | Opens the application settings dialog |
| `RunUtilitiesSetup(anchorRect)` | Opens the utilities configuration popup. `anchorRect` (`TCamApiRect`) is the **screen** rectangle of the button that triggered it, so the popup opens directly underneath; pass an empty rect (all zeroes) to center instead |
| `OpenAiAssistant()` | Opens the AI assistant |
| `ShowHelpContents()` | Shows the help documentation |
| `SupportRequest()` | Opens the support request dialog |
| `ShowTutorialWnd()` | Shows the tutorial window |
| `ShowSnapshotManager(projectPath)` | Shows the snapshot manager |
| `CrashReport()` | Opens the crash report dialog |
| `OpenDotnetInterpreterInVSCode(fileName)` | Opens a .NET script in VS Code |
| `SetCurrentInPrime(value)` | Notifies the form that it is the current one in Prime |
| `ShowToolWindow(toolId, ctx)` | Shows the window with the machining tools of the project and selects the tool; empty `toolId` just opens the window. Use it after importing a tool. Helper `ShowToolWindow(toolId = "")` |
| `RefreshGeomModelView(ctx)` | Refreshes how the geometry model is shown, as ENCY does after its own import: scene bounds, geometry tree, zoom to fit. Call it after importing geometry through the API, otherwise the new geometry may stay off screen. Helper `RefreshGeomModelView()` |
| `ShowExportGlbDialog(ctx)` | Shows the GLB export panel in the 3D view, as the "Export GLB..." menu item does; returns at once. `rsError` when GLB export is not available or the 3D view is not ready. Helper `ShowExportGlbDialog()` |
| `ShowPhonePairing(ctx)` | Shows the window that pairs a phone with this ENCY instance: a QR code to scan in the app on the phone and the list of paired phones. Returns at once; the window opens on the main thread of ENCY. `rsError` in an application without the ENCY interface. No helper — call it raw |
| `GetUiAutomation(ctx) → ICamIpcUiAutomation*` | Automation of the interface of this instance, as `ICamApiApplicationMainForm.UiAutomation` — see [ui-automation.md](ui-automation.md). Helper `GetUiAutomation()` |

### PLM and cloud

| Method | Description |
|---|---|
| `LoadProjectFromPLM(connectionId)` | Imports from PLM (`connectionId` is `int64`) |
| `ExportProjectToPLM(connectionId)` | Exports to PLM |
| `ConnectPLMConnection(connectionId)` | Connects a PLM connection |
| `DisconnectPLMConnection(connectionId)` | Disconnects a PLM connection |
| `CloudsCollabShare()` | Shares in cloud collaboration |
| `CloudsCollabDownload()` | Downloads the latest cloud version |
| `CloudsCollabOpenChat()` | Opens cloud collaboration chat |

### Viewport and machine evaluator

```
GetMainViewPort(ctx) → ICamIpcViewPort*
GetGlobalMachineEvaluator(ctx) → ICamIpcMachineEvaluator*
```

Helpers `GetMainViewPort()`, `GetGlobalMachineEvaluator()`. The global evaluator is the machine
as it is shown in the main window: its axes stand where the machine is drawn right now and move
with the simulation. `GetCurrentWorkpieceCSWorldMatrix` of it places a point of the scene (the
geometry model) in the machine. It is shared with the application: read from it, do not move
its axes. Fails when the project has no machine to show.

### Main window handle

Returns the OS window handle (`HWND`, 64-bit value) of the ENCY main window. Use it as the parent window for modal dialogs opened by out-of-process tooling.

```
GetMainWindowHandle(ctx) → int64
```

Helper `GetMainWindowHandle()` → `long`; throws on `rsError`.

---

## Managers of the main form

### Plugin hotkeys — ICamIpcHotkeyManager

```
GetHotkeyManager(ctx) → ICamIpcHotkeyManager*
```

IPC mirror of the CAMAPI hotkey manager ([`../api/application.md`](../api/application.md#plugin-hotkeys)). Over IPC the manager keeps the binding table only — a hotkey is added by shortcut **and caption** in one call; the command-fire callback is **not** part of this manager (fire notifications go through the application event-listener mechanism, not a per-hotkey `OnExecute`).

- `ICamIpcHotkeyManager` — `AddShortcut(shortcut, caption, ctx)` (fails if taken), `RemoveShortcut(shortcut, ctx)` (fails for reserved), `FindByShortcut(shortcut, ctx)` (nil if free), `GetCount(ctx)`, `GetHotkey(index, ctx)`. CAMAPI has `CreateHotkey` + `AddShortcut(hotkey)` and the `Count` / `Hotkey[i]` properties instead.
- `ICamIpcHotkey` — `GetShortcut(ctx)`, `GetCaption(ctx)`/`SetCaption(caption, ctx)`, `GetEnabled(ctx)`/`SetEnabled(enabled, ctx)`, `GetIsReserved(ctx)`. The `Shortcut` is fixed at creation; it is a key chord in text form, for example `"Ctrl+Shift+K"`.

Native application shortcuts are pre-registered as reserved entries, so `FindByShortcut` reports conflicts against them.

Helpers: `GetHotkeyManager()`; `HotkeyManagerHelper` — `AddShortcut(shortcut, caption)`, `RemoveShortcut(shortcut)`, `FindByShortcut(shortcut)`, `GetCount()`, `GetHotkey(index)`, `EnumerateShortcuts()`; `HotkeyHelper` — `GetShortcut()`, `GetCaption()`, `SetCaption(caption)`, `GetEnabled()`, `SetEnabled(enabled)`, `IsReserved()`. All of them throw on `rsError` — `GetHotkeyManager()` instead of returning a null wrapper, `AddShortcut` when the shortcut is taken, `RemoveShortcut` for a reserved shortcut; `FindByShortcut` returns a wrapper that `IsNull` when the shortcut is free.

### Status-bar progress — ICamIpcProgressIndicator

```
CreateProcessIndicator(caption, ctx) → ICamIpcProgressIndicator*
```

Drives ENCY's own status-bar progress indicator, so an out-of-process tool can report
progress in the host UI instead of its own window. IPC mirror of
[`ICamApiProgressIndicator`](../api/ui.md#icamapiprogressindicator). Every method takes `ctx`;
the table shows the helpers (`ProgressIndicatorHelper`, which throw on `rsError`):

| Helper | Description |
|---|---|
| `mainFormCom.CreateProcessIndicator(caption)` | Creates the controller |
| `Show()` | Occupies the status bar and shows the indicator. **Fails if another process already holds it** |
| `Hide()` | Hides the indicator and releases the status bar |
| `SetPercent(value)` | Completion 0..100. Fails unless this indicator currently holds the status bar |
| `SetCaption(value)` | Text shown next to the indicator. Same precondition |
| `GetPercent()` / `GetCaption()` | Current values |
| `RegisterHandler(ident, handler, listener)` | Subscribe an `ICamIpcHandlerProgressIndicator` to Show/Hide/Break/Progress |
| `UnregisterHandler(ident)` | Remove the subscription |

The handler receives `ProgressIndicatorEvent(handlerIdent, eventType)` where `eventType` is
`TProgressIndicatorEventType`: `pietShow` (0), `pietHide` (1), `pietBreak` (2),
`pietProgress` (3). **`pietBreak` is the user pressing Break** — that is how a cancel request
reaches your loop.

> The status bar is a single shared resource. Always `Hide()` when done (or on failure),
> otherwise it stays occupied for every other client.

### Verify compare — ICamIpcVerifyCompareManager

```
GetVerifyCompareManager(ctx) → ICamIpcVerifyCompareManager*
```

Controls the "Verify compare" mode — machining result against the part, coloured by
deviation. IPC mirror of
[`ICamApiVerifyCompareManager`](../api/ui.md#icamapiverifycomparemanager). Helper
`mainFormCom.GetVerifyCompareManager()` throws on `rsError` instead of returning a null wrapper. Every
method takes `ctx`; the helpers (`VerifyCompareManagerHelper`) have the same names without it and throw
on `rsError`:

| Method | Description |
|---|---|
| `GetEnabled()` / `SetEnabled(value)` | Whether compare mode is active |
| `GetTolerance()` / `SetTolerance(value)` | Half-width of the green "in tolerance" band, mm |
| `GetScale()` / `SetScale(scale)` | Deviation scale as `TCamApiVerifyCompareCompareScale` (`Stock`, `PosInner`, `PosOuter`, `NegInner`, `NegOuter`) |
| `GetMeasureEnabled()` / `SetMeasureEnabled(value)` | Whether clicking a point reports its local deviation |

> `GetScale` returns only the edge levels per side and `SetScale` takes `abs()` and sorts what
> you pass — see the [CAMAPI note](../api/ui.md#icamapiverifycomparemanager) before doing a
> read-modify-write.

### Scene visibility — ICamIpcVisibilityManager

```
GetVisibilityManager(ctx) → ICamIpcVisibilityManager*
```

IPC mirror of `ICamApiVisibilityManager` ([`../api/ui.md`](../api/ui.md#icamapivisibilitymanager)); the CAMAPI properties become `Get…`/`Set…` functions with `ctx`:

| Method | Description |
|---|---|
| `GetObjectVisibility(mode, objectType, ctx)` / `SetObjectVisibility(mode, objectType, isVisible, ctx)` | Visibility of a scene object (`TWorkObject`) in a work mode (`TMainWorkMode`). When `mode` is the active tab the scene is repainted at once; otherwise the change takes effect on the next tab switch. Unlike CAMAPI (`false`, no change), a mode or object outside its enumeration is `rsError`, and `SetObjectVisibility` then changes nothing |
| `GetMachineCSHidden(ctx)` / `SetMachineCSHidden(value, ctx)` | Hide the active coordinate systems the machine shows, whatever the display settings. Not saved: set it back to false when done |
| `GetModelItemEditingMode(ctx)` / `SetModelItemEditingMode(value, ctx)` | The mode of editing model items the built-in item properties window turns on. Not saved: set it back to false when done |
| `GetActiveCSVisible(ctx)` / `SetActiveCSVisible(value, ctx)` | Axes of the active coordinate system in the 3D view — a global, saved display setting: restore the value read before when done |
| `GetGroundPlaneVisible(ctx)` / `SetGroundPlaneVisible(value, ctx)` | Ground plane in the 3D view — a global, saved display setting: restore the value read before when done |
| `GetObjectColored(mode, objectType, ctx)` / `SetObjectColored(mode, objectType, isColored, ctx)` | The items of a scene object are drawn in the work mode each in its own color (`true`) or all in the one color of the display settings of the object (`false`); the single color option of the display settings is the reverse of this value. Only `awoGeomModel`, `awoMachiningResult`, `awoTool` and `awoToolPath` have it: `rsError` for another object, and for a mode or object outside its enumeration too; on `rsError` `SetObjectColored` changes nothing. A global display setting for all projects, saved with the settings: restore the value read before when done |

Helper `mainFormCom.GetVisibilityManager()` throws on `rsError` instead of returning a null wrapper. Helpers
(`VisibilityManagerHelper`) keep the names without `ctx` and throw on `rsError`; `GetObjectColored` / `SetObjectColored` also come
as `TryGetObjectColored(mode, objectType, out status)` / `TrySetObjectColored(mode, objectType, isColored, out status)`,
which do not throw.

### Selection filters — ICamIpcFiltersManager

```
GetFiltersManager(ctx) → ICamIpcFiltersManager*
```

`GetFilterEnabled(filterType, ctx)` / `SetFilterEnabled(filterType, isEnabled, ctx)` for a
`TWorkFilterType`; the change is applied to the 3D viewport at once. Unlike CAMAPI (`false`, no
change), a filter type outside its enumeration is `rsError`, and `SetFilterEnabled` then changes nothing.
Helpers `mainFormCom.GetFiltersManager()`, `GetFilterEnabled(filterType)`,
`SetFilterEnabled(filterType, isEnabled)` throw on `rsError` (`GetFiltersManager()` instead of returning a
null wrapper).

### Script editor — ICamIpcScriptEditor

```
OpenScriptEditor(ctx) → ICamIpcScriptEditor*
```

Opens ENCY's script editor (Script IDE) and returns its handle. The only method is
`Load(scriptPath, ctx)`, which loads a `.spr` script project/file and shows it for editing.
Helpers: `mainFormCom.OpenScriptEditor()` (throws on `rsError` instead of returning a null wrapper),
`editorCom.Load(scriptPath)` (throws on `rsError`).

### Instance tag — ICamIpcInstanceTag

```
GetInstanceTag(ctx) → ICamIpcInstanceTag*
```

A badge with the tag of this ENCY instance, shown in the header of the main window and in the
header of Prime while the tab of the instance is current. One tag per process, not per project:
it stays when the project changes and is not saved with it.

| Method | Description |
|---|---|
| `GetText(ctx)` / `SetText(value, ctx)` | Text set through the API; empty returns the badge to the session tag the process was started with |
| `GetColor(ctx)` / `SetColor(value, ctx)` | Background color, `$00BBGGRR`; `SetColor` resets `AutoColor` to false |
| `GetAutoColor(ctx)` / `SetAutoColor(value, ctx)` | Take the color automatically: the color of the session tag, or one picked from the text |
| `GetOwnerProcessId(ctx)` / `SetOwnerProcessId(processId, ctx)` | Bind the tag to a process: once it exits, the tag is cleared; 0 unbinds. Pass a process that lives as long as its work, not a client that exits after the call. Fails when the process is not running or cannot be watched — then do not set the text |
| `Clear(ctx)` | Clear the text and owner set through the API and return to `AutoColor`; clears the tag whoever set it |

Helpers (`InstanceTagHelper`): the same names without `ctx`, plus
`TrySetOwnerProcessId(processId, out status)`.

### Interface texts — ICamIpcInterfaceTextList

```
GetInterfaceTextListAtCursor(ctx) → ICamIpcInterfaceTextList*
```

Texts of the interface under the mouse cursor that have keys in the dictionaries of the
interface language. The window frame and the start page are processes of their own and are asked
over IPC: `rsError` when they do not answer within a few seconds, so give the call a timeout of
several seconds.

- `ICamIpcInterfaceTextList` — `GetCount(ctx)`, `GetItem(index, ctx)` (nearest to the cursor first).
- `ICamIpcInterfaceText` — `GetText(ctx)`, `GetKeys(ctx)` → `IListString` (the most likely key
  first), `SetText(key, value, ctx)`: gives the key a new value until the application is closed
  and re-reads the interface. The value must be non-empty with the same format specifiers and
  line breaks as the one it replaces.

Helpers: `mainFormCom.GetInterfaceTextListAtCursor()`, `listCom.EnumerateTexts()`,
`textCom.GetText()`, `GetKeys()`, `SetText(key, value)` (returns the description of a partial
success), `TrySetText(key, value, out status)`.

### Icons — ICamIpcIconManager

```
GetIconManager(ctx) → ICamIpcIconManager*
```

`SaveInspectorIcon(imageFile, sizePx, fileName, ctx)` writes to a PNG file the icon the operation
parameter inspector draws for an image file in the current theme (`sizePx` 1..64, `fileName` a
full path on the computer of the application, which writes the file). `GetIconManager` is `rsError` in an
application without the ENCY interface. Helpers `GetIconManager()`, `SaveInspectorIcon(imageFile, sizePx, fileName)`.

---

## ICamIpcMainFormUiInfo — UI state snapshot

Returned by `GetUiInfo(ctx)` and passed to `ApplicationMainFormUiInfoChanged`. Equivalent to the
in-process `ICamApiMainFormUiInfo` with one addition, `GetAppProcessId()`. No method takes a
context:

| Method | Returns | Description |
|---|---|---|
| `GetAppProcessId()` | `integer` | Process ID of the ENCY instance this info belongs to |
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
| `GetUiPLMInfo()` | `ICamIpcMainFormUiPLMInfo*` | PLM connection states: `GetCount()`, `GetUiPLMInfoItem(index)` → `ICamIpcMainFormUiPLMInfoItem` (`GetCaption()`, `GetConnected()`, `GetSupportPrj()`, `GetConnectionId()` → `int64`) |
| `GetFirstImportedFileName()` | `string` | First imported file name |
| `GetInstanceTagText()` | `string` | Text of the instance tag set through the API; empty when none is set |
| `GetInstanceTagColor()` | `int` | Background color of the instance tag; undefined when the text is empty |
| `GetUiHelpMenuItems()` | `ICamIpcMainFormUiHelpMenuItems*` | Items of the enabled `help_menu_item` extensions in the help menu: `GetCount()`, `GetItem(index)` → `ICamIpcMainFormUiHelpMenuItem` (`GetId()`, `GetCaption()`, `GetHintText()`, `GetIconFile()`), as in [CAMAPI](../api/ui.md#icamapimainformuiinfo--ui-state-snapshot). Helper `GetHelpMenuItems()` → `IReadOnlyList<HelpMenuItemInfo>`; `ICamIpcApplicationMainForm.RunHelpMenuItem(extensionId, ctx)` (helper `RunHelpMenuItem(extensionId)`) clicks an item the way the user does and returns when its `Run` returns |

While ENCY is parked in Prime, `ApplicationMainFormUiInfoChanged` comes after a change of the
instance tag (including when it clears itself after its owner exits; changes close together come as
one event with the last state); outside Prime it does not —
read `ICamIpcInstanceTag.GetText`. Helpers: `GetInstanceTagText()`, `GetInstanceTagColor()`.

### Usage example

```csharp
// Get the main form proxy (wait up to 5 seconds):
using var mainFormCom = applicationCom.GetMainFormTimeOut(5_000);
var ctx = new TExecuteContext();

// Open a project:
mainFormCom.Invoke(f => f.OpenProject(projectFile, ref ctx));

// Get UI state:
using var uiInfoCom = mainFormCom.GetUiInfo();
bool modified = uiInfoCom.Invoke(i => i.GetProjectIsModified());
string caption = uiInfoCom.Invoke(i => i.GetCaption());

// Freeze during a batch operation:
mainFormCom.Invoke(f => f.BeginFreeze(TFreezeInterfaceType.afiiGeneral));
try { /* ... */ }
finally { mainFormCom.Invoke(f => f.EndFreeze()); }

// Access viewport:
using var viewPortCom = mainFormCom.GetMainViewPort();
viewPortCom.Invoke(vp => vp.ZoomAll(true, ref ctx));
```

---

## ICamIpcViewPort

IPC proxy for the 3D viewport. The CAMAPI properties become functions with `ctx`.

### Methods

| Method | Description |
|---|---|
| `GetScaleFactor(ctx) → double` | View port scale factor |
| `GetViewMode(ctx) → TViewPortViewMode` | Current rendering mode |
| `ZoomAll(fluently, ctx)` | Fits all geometry into view |
| `GetMatrix(ctx) → TST3DMatrix` | Reads the view transformation matrix |
| `SetMatrix(value, ctx)` | Applies a view transformation matrix immediately |
| `SetMatrixFluently(matrix, ctx)` | Applies a matrix with animation |
| `GetViewBox(ctx) → TST2DBox` | Reads the view bounding box |
| `SetViewBox(value, ctx)` | Applies a view bounding box immediately |
| `SetViewBoxFluently(box, ctx)` | Applies a view bounding box with animation |
| `GetCube(ctx) → ICamIpcViewCube*` | Returns the view cube proxy |
| `GetCurrentViewVector(ctx) → TST3DPoint` | Unit vector from the scene towards the viewer in the global coordinate system; in a perspective view, the ray through the current mouse position |
| `ScreenToWorld(screenPoint, useSnap, out worldPoint, ctx) → boolean` | Point of the scene under a point of the viewport (client device pixels), in global coordinates; false when nothing is drawn there, `worldPoint` is then a point on the ray. `useSnap` works only for the current mouse position. Fails when the viewport is not on screen |
| `ShowValueEditor(point, initialValue, handlerIdent, handler, listener, ctx)` | Opens the value field the user types sizes into, at a point of the scene. `handler` implements `ICamIpcEventHandler` and `ICamIpcHandlerValueEditor` (`OnValueChanged(handlerIdent, value)`, `OnEditEnded(handlerIdent)`); nil `listener` means the default one. The callbacks come on a thread of the event listener, in the order `ICamApiValueEditorHandler` describes, and get `handlerIdent` with the viewport and field numbers added to it |
| `PickGeometryNodes(points, pointCount, ctx) → ICamIpcGeometryPickResult*` | Nodes of the geometry model under many points (`TST2IPoint`, client device pixels) in one call. The result has `Count`, `GetFullName(index)` and `GetInstanceId()` (an id of the local object, made of the viewport it was picked in); the names come whole in that call, reading them does not go to the application |
| `ZoomToBox(box, marginPercent, fluently, ctx)` | Fits the view to a box in global coordinates |
| `SaveFaceMap(fileName, matrix, viewBox, width, height, ctx)` | Writes the face map drawn off screen with the given camera, with the normal and depth of every pixel. The file is written by the application: `fileName` is a path on its computer. `matrix` and `viewBox` reach the application exactly, and the file keeps them bit for bit |

**TViewPortViewMode values** — see [api/ui.md](../api/ui.md#tviewportviewmode-enum).

Helpers (`ViewPortHelper`): `GetCurrentViewVector()`, `ScreenToWorld(x, y, useSnap = false)` →
`(Hit, Point)`, `ShowValueEditor(point, initialValue, handlerIdent, handler, listener = null)` /
`TryShowValueEditor(…, out status)`, `PickGeometryNodes(points)` / `TryPickGeometryNodes(points, out status)`
(`ReadOnlySpan<TST2IPoint>`; `GeometryPickResultHelper.NodeFullNames()` reads the result),
`ZoomToBox(box, marginPercent, fluently)` / `TryZoomToBox(…)`,
`SaveFaceMap(fileName, matrix, viewBox, width, height)` / `TrySaveFaceMap(…)` (read the file with
`FaceMapFile.Read(path)`). The other methods have no helper — call them raw.

Not over IPC (CAMAPI only): `ViewManager` and custom 3D rendering, `SaveImage`,
`AddMouseHandler` / `RemoveMouseHandler`.

### Usage example

```csharp
using var vpCom = mainFormCom.GetMainViewPort();
var ctx = new TExecuteContext();

// Zoom fit:
vpCom.Invoke(vp => vp.ZoomAll(true, ref ctx));

// Read the current matrix:
TST3DMatrix m = vpCom.Invoke(vp => vp.GetMatrix(ref ctx));

// Apply a new matrix:
vpCom.Invoke(vp => vp.SetMatrix(m, ref ctx));

// Snap the view cube to top:
using var cubeCom = vpCom.InvokeAndWrap(vp => vp.GetCube(ref ctx));
cubeCom.Invoke(cube => cube.Rotate(TViewCubeRotateMode.vcrmFaceTop, ref ctx));
```

---

## ICamIpcViewCube

IPC proxy for the orientation cube widget.

```
Rotate(mode: TViewCubeRotateMode, ctx)
GetVisible(ctx) → boolean
SetVisible(value, ctx)
```

`GetVisible` / `SetVisible` replace the CAMAPI `Visible` property. There is no helper for
`ICamIpcViewCube` (nor for `ICamIpcViewPort.GetCube`): call the members raw, as below.

`TViewCubeRotateMode` has the same 26 values as in the in-process API — all **Faces** (6), **Edges** (12), and **Corners** (8). See [api/ui.md](../api/ui.md#tviewcuberotatemode-enum--all-values) for the complete list.

```csharp
cubeCom.Invoke(cube => cube.Rotate(TViewCubeRotateMode.vcrmFaceFront, ref ctx));
cubeCom.Invoke(cube => cube.Rotate(TViewCubeRotateMode.vcrmEdgeTopFront, ref ctx));
cubeCom.Invoke(cube => cube.Rotate(TViewCubeRotateMode.vcrmCornerTopFrontRight, ref ctx));
```

---

## ICamIpcPrimeView

**Deprecated, not implemented.** `IIpcHelper.GetPrimeView` returns no object, so
`PressCreateNewApplication()` cannot be called. To start an ENCY instance in Prime use
[`ICamIpcPrimeViewModel.CreateApplication`](#icamipcprimeviewmodel).

---

## ICamIpcPrimeViewModel

The view-model of a Prime shell instance. Manages the lifecycle of all ENCY application instances embedded in that Prime window.

Obtained from `IIpcHelper` (see [`connection.md`](connection.md)): `CreatePrime(args, ctx)`
starts a new Prime, `GetPrime(processId, ctx)` returns a running one, `GetPrimes(ctx)` lists the
running Primes started from the same installation, and `KillPrime(processId, ctx)` kills one.
Helpers: `helperCom.GetPrimes()`, `helperCom.TryGetPrimes(out primesCom, out description)`,
`helperCom.GetPrime(processId)` (`IsNull` when no running Prime has this id).

Inside ENCY, an extension gets the Prime that holds the tab of its own instance through
`ICamApiApplication.GetPrime` — the same `ICamIpcPrimeViewModel` object; .NET helpers
`appCom.GetPrime()` (throws when the instance runs without Prime) and `appCom.TryGetPrime(out status)`
(null and `rsError` instead) of `CamApiApplicationHelper` in `CAMIPC.DotnetHelper`. Its
`ShowApplication(Environment.ProcessId)` shows the tab of this instance. See
[`../api/application.md` → GetPrime](../api/application.md#getprime).

### Properties

| Property | Type | Description |
|---|---|---|
| `ProcessId` | `integer` | OS process ID of the Prime process. Helper `ProcessId()` |

### Instance management

| Method | Description |
|---|---|
| `CreateApplication(args, ctx) → integer` | Launches a new ENCY instance inside this Prime window; returns its process ID. Helper `CreateApplication(args)` |
| `GetApplicationsList(ctx) → IListInteger*` | Lists the process IDs of all ENCY instances managed by this Prime |
| `CloseApplication(processId, ctx)` | Closes a managed ENCY instance. Helper `CloseApplication(processId)` |
| `KillApplication(processId, ctx)` | Kills the process of a managed ENCY instance |
| `ApplicationBelongs(processId, ctx) → boolean` | Returns true if the given process is inside this Prime and managed by it. Helper `ApplicationBelongs(processId)` |
| `ShowApplication(processId, ctx)` | Makes the tab of that instance current, as a click on the tab does — for example, the tab of an application started by `CreateApplication` stays in the background while Prime shows its start page. `rsError` when the application has no tab in this Prime or Prime waits for another application's answer to a user request. Helper `ShowApplication(processId)` |
| `Close(ctx)` | Closes the entire Prime shell. Helper `Close()` |

### Project and start-page integration

| Method | Description |
|---|---|
| `ParkStartPageMainWindow(startPageAppId, mainWindowId, ctx)` | Parks the start-page main window in the Prime shell (both ids are `Int64`) |
| `StartPageOpenProject(projectFile, ctx)` | Opens the project selected in the start page |
| `StartPageOpenComponentWindow(contentType, ctx) → boolean` | Switches to the project tab the start page is shown over and opens the window where components of `contentType` are chosen: `MACHINE_SCHEMA` (machine parameters) or `POST_PROCESSOR` (NC program generation), exactly in upper case. True means the request is accepted — the window opens later and may not open when ENCY is busy; false when no project is open, Prime shows a modal window or the content type has no such window |
| `GetRecentProjects() → string` | Returns the recent projects (reopen list) as JSON |

### Modal and blocking state

Requests and notifications of an embedded ENCY instance; `appId` is `Int64`, no context:

| Method | Description |
|---|---|
| `EnterModalState(appId)` | The instance requests to enter a modal state |
| `LeaveModalState(appId)` | The instance leaves the modal state |
| `EnterBlockPrjChange(appId)` | The instance requests to start blocking a change of project |
| `LeaveBlockPrjChange(appId)` | The instance requests to stop blocking a change of project |

### Interface texts and automated tests

| Method | Description |
|---|---|
| `GetInterfaceTextsAt(x, y, ctx) → string` | Texts of the Prime window or its start page under a screen point, with the keys of their strings, nearest first: JSON `[{"text", "keys", "app"}]` |
| `ApplyInterfaceTranslation(app, key, translation, ctx) → string` | Gives the key a new value in the dictionary of `app` (as `GetInterfaceTextsAt` names it) until Prime is closed. Fails when the key is not a string of the application or the value is empty or has other format specifiers or line breaks. Returns `""`, or why the window shows the new value only when opened again |
| `PressSaveMenuItem(caption, ctx)` | Presses the item with this caption in the menu of the Prime Save button for the current tab, as the user does, without showing the menu. Meant for automated tests. `rsError` when there is no current tab, the Save button is disabled (the ENCY instance of the tab is busy or in a modal state), or the menu has no enabled item with this caption. Helper `PressSaveMenuItem(caption)` |
| `GetUiStateJson(ctx) → string` | State of the Prime window for automated tests: JSON `{"currentAppId": int, "modalState": int, "headerEnabled": bool, "projectButtonsEnabled": bool, "saveEnabled": bool, "showingApp": bool, "themeIndex": int}`. `modalState` counts the modal states the ENCY instance of the current tab entered and did not leave yet; while it is above zero the header is disabled. `themeIndex` is the theme Prime is painted in, as `ICamIpcTheme.GetIndex` gives it. Helper `GetUiStateJson()` |

### Automation, start page and language

These members fail (`rsError`) while the main window of Prime does not exist — Prime is starting or closing.

| Method | Description |
|---|---|
| `GetUiAutomation(ctx) → ICamIpcUiAutomation*` | Automation of the interface of this Prime itself, without the ENCY and start page windows parked in it — see [ui-automation.md](ui-automation.md). Helpers `GetUiAutomation()` (throws) and `TryGetUiAutomation(out description, timeoutMs)` (null and the error text instead of throwing; `timeoutMs` 0 — no limit) |
| `GetUnlinkedAppIds(ctx) → IListInteger*` | Process ids of the ENCY instances this Prime holds without a link: loading, closing, or removed from the tabs while the process still runs; a torn-off tab is not here. Helpers `GetUnlinkedAppIds()` → `IReadOnlyList<int>` and `TryGetUnlinkedAppIds(out description, timeoutMs)` |
| `SetStartPageProvider(processId, providerId, contractVersion, ctx) → boolean` | Tells Prime the interface automation provider of its start page: Prime gives `providerId` and `contractVersion` in the link of the start page until the start page window is parked again. `false`, and nothing changes, when `processId` does not own the parked start page window. Helper `SetStartPageProvider(processId, providerId, contractVersion)` |
| `GetUiLocalization(ctx) → integer` | LCID of the interface language of Prime, as it gives it to its start page; 0 — no language. Helpers `GetUiLocalization()` and `TryGetUiLocalization(out description, timeoutMs)` → `int?` |

### Usage example

```csharp
// helperCom is the ComWrapper<IIpcHelper> of the connection (see connection.md)
using var primesCom = helperCom.GetPrimes();
using var primeCom  = primesCom.Get(0);

// Create a new ENCY instance in the Prime window and bring its tab to the front:
int newPid = primeCom.CreateApplication("");
primeCom.ShowApplication(newPid);

// List all managed instances:
var ctx = new TExecuteContext();
using var pidsCom = primeCom.InvokeAndWrap(p => p.GetApplicationsList(ref ctx));
for (int i = 0; i < pidsCom.Invoke(l => l.Count()); i++)
    Console.WriteLine($"Instance: {pidsCom.Invoke(l => l.Get(i))}");

// Close one instance:
primeCom.CloseApplication(newPid);
```

---

## ICamIpcListPrimeViewModel

A collection of `ICamIpcPrimeViewModel` instances, returned by `IIpcHelper.GetPrimes`.

```
Count: integer
Get(index, ctx) → ICamIpcPrimeViewModel*
GetByProcessId(processId, ctx) → ICamIpcPrimeViewModel*
Add(item)
RemoveByProcessId(processId)
RemoveAt(index)
Clear()
```

Helpers (`PrimeViewModelListHelper`): `Count()`, `Get(index)`, `GetByProcessId(processId)`,
`EnumerateList()` (the caller disposes each item).

### Relationship between Prime and application instances

```
IIpcHelper
  ├── GetPrimes() → ICamIpcListPrimeViewModel   — all Prime shells
  │     └── ICamIpcPrimeViewModel                — one Prime shell (one process)
  │           └── GetApplicationsList() → IListInteger — process IDs of its ENCY instances
  └── GetRunningCamApp(processId) → ICamIpcApplication — one ENCY instance
        └── ICamIpcApplicationMainForm
              └── ICamIpcViewPort
                    └── ICamIpcViewCube
```

In non-Prime deployments (ENCY launched standalone), each `ICamIpcApplication` is obtained directly from `IIpcHelper` (`GetRunningCamApp`, `GetRunningCamAppList`, `RunNewConsoleApp`) without going through a Prime view model.

---

## ICamIpcTechnologyForm and ICamIpcGeometryModelForm

Both interfaces exist in CAMIPC but have no members, and no CAMIPC member returns them. The
CAMAPI `ICamApiApplicationMainForm.GetTechnologyForm` has no IPC counterpart.
