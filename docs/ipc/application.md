# ENCY CAM IPC API — Application Domain

This document covers the out-of-process (IPC) Application interfaces used when controlling a ENCY CAM instance from an external process (e.g., a standalone executable, a Prime shell, or another tool).

IPC interfaces mirror the in-process `CAMAPI` interfaces but add `TExecuteContext` parameters to the calls that cross the process boundary. How to connect, `TExecuteContext`, asynchronous calls and event listeners are covered in [connection.md](connection.md); the shared semantics of the application objects are in [../api/application.md](../api/application.md). This page lists what the IPC side has and how it differs.

The helpers named below are extension methods of `CAMIPC.DotnetHelper` (`ApplicationHelper`, `ExtensionManagerHelper`, `MacroManagerHelper`, ...). They pass a fresh context and throw on `rsError`.

---

## Table of Contents

1. [ICamIpcApplication — remote application instance](#icamipcapplication)
2. [ICamIpcListApplication — managing multiple instances](#icamipclistapplication)
3. [IPC application event handlers](#ipc-application-event-handlers)
4. [Themes, notifications, account, license, materials](#themes-notifications-account-license-materials)
5. [Recent projects — the projects the Open menu lists](#recent-projects)
6. [ICamIpcPaths — system path properties](#icamipcpaths)
7. [IIpcExtensionManager — managing extensions over IPC](#iipcextensionmanager)
8. [ICamIpcMacroManager — macros over IPC](#icamipcmacromanager)
9. [ICamIpcUtilityManager / ICamIpcUtilityInfo](#icamipcutilitymanager--icamipcutilityinfo)
10. [IIpcLogger — logger of the IPC interaction](#iipclogger)
11. [ICamIpcXmlPropPointer / ICamIpcXmlPropArray — XML property tree](#icamipcxmlproppointer--icamipcxmlproparray) (and [ICamIpcXmlPropDescriptor](#icamipcxmlpropdescriptor) — types of the properties)

---

## ICamIpcApplication

The remote proxy for a single running ENCY CAM process. Methods that read from or write to the remote application take a `TExecuteContext` so the IPC layer can route the call and track the result; the members that manage the connection itself take `out TResultStatus`, and properties take neither.

### Properties

| Property | Type | Helper | Description |
|---|---|---|---|
| `ProcessId` | `integer` | `ProcessId()` | OS process ID of the ENCY instance. Kept on the client side, so it is returned even when the instance is gone |
| `IsAlive` | `boolean` | `IsAlive()` | Whether the instance runs and can answer IPC requests. A reference may outlive the instance (closing the project in a windowed instance ends the instance while the prime stays) — check it before working through a stored reference |
| `IsBusy` | `boolean` | `IsBusy()` | Whether the instance is answering an IPC request; counts the asynchronous work it has taken on and not finished |
| `IsWindowed` | `boolean` | `IsWindowed()` | Whether the instance is windowed; a console instance does its work unseen by the user |
| `IsMainFormReady` | `boolean` | `IsMainFormReady()` | Whether reading `MainForm` succeeds right now — see [connection.md](connection.md#waiting-for-the-instance) |
| `IsAsyncWorkStarted` | `boolean` | `IsAsyncWorkStarted()` | Whether `StartAsyncWork` is in effect — see [connection.md](connection.md#asynchronous-calls-and-iasyncresult) |
| `ExecutablePath` | `string` | `ExecutablePath()` | Path to the ENCY executable |
| `LastActionIdleSeconds` | `double` | `LastActionIdleSeconds()` | Seconds since the last user input (mouse/keyboard) in the session that runs the instance |
| `MainForm` | `ICamIpcApplicationMainForm*` | `MainForm()` | Main window ([ui.md](ui.md)). Not available before `IsMainFormReady` is true, never for a console instance |
| `MachinesLibrary` | `ICamIpcMachinesLibrary*` | `MachinesLibrary()` | Machine library manager ([tools-machine.md](tools-machine.md)) |
| `MacroManager` | `ICamIpcMacroManager*` | `MacroManager()` | Macro system manager ([below](#icamipcmacromanager)) |
| `Paths` | `ICamIpcPaths*` | `Paths()` | System path information ([below](#icamipcpaths)) |
| `UserTechOperationList` | `ICamIpcUserTechOperationList*` | `UserTechOperationList()` | User operations available in the current technologist ([project.md](project.md)) |
| `ComponentsFramework` | `ICamIpcComponentsFramework*` | `ComponentsFramework()` (in `ToolAssembliesHelper`) | Component libraries and tool assemblies; mirrors `ICamApiApplication.ComponentsFramework` |

### Connection lifecycle methods

| Method | Helper | Description |
|---|---|---|
| `WaitForLoadingStarted(timeout, out ResultStatus)` | `WaitForLoadingStarted(timeout)` | Blocks until the instance has passed the license check and started loading; `RegisterHandler` works from then on, so the start progress can be followed while ENCY loads — the first stages may be reported before a handler registered right after this wait gets them. The main form does not exist yet: wait for `WaitForStarted` before working with a project. `0` checks without waiting |
| `WaitForStarted(timeout, out ResultStatus)` | `WaitForStarted(timeout)` | Blocks until the ENCY instance is ready or the timeout (ms) elapses |
| `Close(asyncMode, out ResultStatus) → IListString*` | `Close(asyncMode)` | Sends a close request; returns any error strings |
| `StartAsyncWork(out ResultStatus)` | `StartAsyncWork()` | Starts the local IPC server to receive the answers of asynchronous commands. A success may come without a listener: check `IsAsyncWorkStarted` — without it the results of calls sent with `ExecuteSettings.Timeout = -1` are lost |
| `StopAsyncWork(out ResultStatus)` | `StopAsyncWork()` | Stops the local IPC server; waits for a `StartAsyncWork` or `StopAsyncWork` of this application running on another thread |
| `WaitForAsyncWork(timeout, out ResultStatus)` | `WaitForAsyncWork(timeoutMs)` | Waits for the asynchronous command this thread sent last and reports how it ended; requires `StartAsyncWork` |
| `GetPort(out ResultStatus) → integer` | `GetPort()` | Returns the listening port of the IPC server |
| `RegisterWorkingThread(threadHandle, out ResultStatus)` | `RegisterWorkingThread(threadHandle)` | Registers a thread to process async IPC commands (`0` = main) |
| `UnregisterWorkingThread(threadHandle, out ResultStatus)` | `UnregisterWorkingThread(threadHandle)` | Unregisters a working thread |
| `GetMainFormTimeOut(timeout) → ICamIpcApplicationMainForm*` | `GetMainFormTimeOut(timeout)` | Returns the main form proxy, waiting up to `timeout` ms |

### Remote application methods (require TExecuteContext)

| Method | Helper | Description |
|---|---|---|
| `GetLogFilePath(ctx) → string` | `GetLogFilePath()` | Path to the log file of the ENCY process, as the instance has published it for its IPC clients (`IIpcInteraction.SetApplicationLogFilePath`, see [connection.md](connection.md#overview)) |
| `GetActiveProject(ctx) → ICamIpcProject*` | `Project()` | Returns the active project proxy; null when there is none (the helper throws `InvalidOperationException` then) |
| `GetExtensionManager(ctx) → IIpcExtensionManager*` | `ExtensionManager()` | Returns the extension manager proxy ([below](#iipcextensionmanager)) |
| `GetUtilityManager(ctx) → ICamIpcUtilityManager*` | `UtilityManager()` | Returns the utility manager proxy ([below](#icamipcutilitymanager--icamipcutilityinfo)) |
| `GetMachiningToolsManager(ctx) → ICamIpcMachiningToolsManager*` | `MachiningToolsManager()` | Returns the tools manager proxy ([tools-machine.md](tools-machine.md)) |
| `GetPLMManager(ctx) → IIpcPLMManager*` | `PLMManager()` | Returns the PLM manager proxy ([extra.md](extra.md#camipcextensionplm--plm-connection-management)) |
| `GetMachineKitManager(ctx) → ICamIpcMachineKitManager*` | `GetMachineKitManager()` | Standalone `.mKit` file sessions ([machine-kit.md](machine-kit.md)) |
| `OpenProjectFile(fileName, snapName, addToReOpen, ctx) → TCamApiOpenProjectResult` | `OpenProjectFile(fileName, snapName, addToReOpen)` | Opens the file, or its snapshot (empty `snapName` opens the project itself), in place of the current project; mirrors `ICamApiApplication.OpenProjectFile` — see [../api/application.md](../api/application.md#opening-a-project). **Cancel** of the user in the question whether to save the current project is no error: the current project stays open, and the result is `oprCancelledByUser` ([`TCamApiOpenProjectResult`](../api/application.md#tcamapiopenprojectresult-enum), from `CAMAPI.Application`). `rsError` (the helper throws) when the project is not opened for another reason. `addToReOpen` decides whether the file goes to the recent-projects list, in any session. The call runs on the thread of ENCY the context names: the main one by default |
| `OpenProject(fileName, addToReOpen, ctx)` | `OpenProject(fileName, addToReOpen)` (`[Obsolete]`) | **Deprecated** — use `OpenProjectFile`. Opens the file in place of the current project. When the current project has unsaved changes, ENCY asks whether to save them, as when the user opens a project: **Cancel** leaves the current project open, and the call ends with `rsError` (the helper throws). Without the main window, and in a `/JOB_MODE` run, the current project closes without saving. `addToReOpen` decides whether the file goes to the recent-projects list, in any session (also `/JOB_MODE` and console runs). To open a file as a template, call `DetachFromFile` of the project after it ([project.md](project.md)) |
| `SaveCurrentProject(fileName, ctx)` | `SaveCurrentProject(fileName)` | Saves the current project; an empty `fileName` rewrites the current file, otherwise a copy is saved |
| `ExportCurrentProject(targetFileName, overwrite, ctx)` | `ExportCurrentProject(targetFileName, overwrite)` | Exports the project with all snapshots |
| `CreateNewProject(ctx)` | `CreateNewProject()` | Replaces the current project with a new empty one; unsaved changes are lost without asking. Works for a console instance too, unlike `ICamIpcApplicationMainForm.CreateNewProject` |
| `CreateNewProjectInToolsMode(advancedTools, ctx)` | `CreateNewProjectInToolsMode(advancedTools)` (in `ToolAssembliesHelper`) | Closes the current project and creates a new one in the advanced (tool assemblies) or classic tools mode; `rsError` when the advanced mode is asked and the machine of the new project has no kit (the new project stays classic) |
| `GetMainWorkMode(ctx) → TMainWorkMode` | `GetMainWorkMode()` | Returns the current work mode ([`TMainWorkMode`](../api/application.md#tmainworkmode-enum), from `CAMAPI.ApplicationMainForm`). While the tab of a `main_tab` extension is active, it is the mode of the last built-in tab |
| `SetMainWorkMode(workMode, ctx)` | `SetMainWorkMode(workMode)` | Sets the work mode. While the tab of a `main_tab` extension is active, it makes the built-in tab of the mode active |
| `SetActiveProjectMachine(machineInfo, ctx)` | `SetActiveProjectMachine(machineInfo)` (takes the raw `ICamIpcMachineInfo`, not a wrapper) | Assigns a machine to the current project |
| `OpenProjectFromPLM(plmItemId, connectionId, ctx)` | `OpenProjectFromPLM(plmItemId, connectionId)` | Opens a PLM project |
| `ImportToolsFromPLM(extensionTypeId, itemIds, connectionId, operationId, ctx) → IListString*` | `ImportToolsFromPLM(extensionTypeId, itemIds, connectionId = "", operationID = "") → IReadOnlyList<string>` | Imports tools from a PLM system into the active project in one session; a tool from an origin already in the project replaces that tool. Empty `connectionId` = the only connection of the extension type (several are an error). `operationId` sets the tool of that operation — a single item only. Returns the ids of the imported tools |
| `ImportToolsFromFile(fileNames, operationId, ctx) → IListString*` | `ImportToolsFromFile(fileNames, operationID = "") → IReadOnlyList<string>` | Imports tools from `.sc12tool` exchange files, same rules |
| `AskCamAgent(message, interruptOnError, timeoutMs, ctx) → string` | — | Sends a free-text instruction to the CAM Agent of this instance and blocks until it finishes; when no agent runs for the instance, a windowless one is started, as `StartCamAgent` does. Returns the answer of the agent (empty on failure or when the answer is empty). With `interruptOnError` true a failed or unreachable agent gives `rsError`, otherwise the failure is swallowed. `timeoutMs` (`0` = server default, 10 min) is independent of `ExecuteSettings.Timeout`. See [../api/application.md](../api/application.md#askcamagent) |
| `StartCamAgent(ctx) → integer` | `StartCamAgent()` | Makes sure the CAM Agent of this instance runs and returns the process ID of the agent; mirrors `ICamApiApplication.StartCamAgent` ([../api/application.md](../api/application.md#startcamagent)). A phone paired with ENCY calls it when it finds no agent of this instance on ports 8901–8999, then looks for the agent there again. `rsError` when the CAM Agent is not installed, is older than its IPC server, or did not start it |
| `GetRunningWorkManager(ctx) → ICamIpcRunningWorkManager*` | `GetRunningWorkManager()` | Long works of the instance: toolpath calculations, simulations, project saves, NC generations; mirrors `ICamApiApplication.GetRunningWorkManager` — see [running-works.md](running-works.md) |
| `GetScadUi(ctx) → IScadIpcUi*` | — | SCAD UI services. Each call resolves the active project; drawing ids must be reacquired after a reload |
| `GetNewProjectUnits(ctx) → TSTSystemUnits` | `GetNewProjectUnits()` | System of units new projects are created in |
| `SetNewProjectUnits(units, ctx)` | `SetNewProjectUnits(units)` | Chooses the units of new projects the way the settings do and saves the choice. The open project switches along only while it is new and unchanged; a saved or changed project keeps its units — ENCY does not convert an open project. `rsError` only when the settings file could not be written (the units are switched for this run) — see [../api/application.md](../api/application.md#units-of-new-projects) |
| `GetIsFirstRun(ctx) → boolean` | `IsFirstRun()` | First start in this user profile. Of several instances started together only the first gets true; false under `/JOB_MODE` and in a console instance |
| `GetPreviousVersion(ctx) → string` | `PreviousVersion()` | Version of the previous start in this profile, in the form of `GetVersion`; empty when unknown. A different value does not mean an update — compare it with `GetVersion` |
| `GetVersion(ctx) → string` | `Version()` | Full version of the installation, such as `3.4.1-dev.47`; a build without the manifest of the installation gives only the major version |
| `GetRecentProjectManager(ctx) → ICamIpcRecentProjectManager*` | `GetRecentProjectManager()` | Recent projects as the Open menu lists them; mirrors `ICamApiApplication.GetRecentProjectManager` — see [below](#recent-projects) |
| `GetTheme`, `GetThemes`, `SetTheme`, `GetNotificationManager`, `GetUserAccount`, `GetLicenseInfo`, `GetMaterialRegistry` | see [below](#themes-notifications-account-license-materials) | |

### Differences from ICamApiApplication

- Properties of `ICamApiApplication` that return objects or values from ENCY become `Get…(ctx)` methods: `LogFilePath` → `GetLogFilePath`, `PLMManager` → `GetPLMManager`, `UtilityManager` → `GetUtilityManager`, `MachiningToolsManager` → `GetMachiningToolsManager`, `MainWorkMode` → `GetMainWorkMode` / `SetMainWorkMode`, `Theme` → `GetTheme`, `UserAccount` → `GetUserAccount`, `MaterialRegistry` → `GetMaterialRegistry`, `LicenseInfo` → `GetLicenseInfo`, `IsFirstRun` / `PreviousVersion` / `Version` → `GetIsFirstRun` / `GetPreviousVersion` / `GetVersion`.
- IPC only: the connection members (`ProcessId`, `IsAlive`, `IsBusy`, `IsWindowed`, `IsMainFormReady`, `WaitForLoadingStarted`, `WaitForStarted`, `Close`, `GetMainFormTimeOut`) and the asynchronous-work members (`StartAsyncWork`, `StopAsyncWork`, `WaitForAsyncWork`, `IsAsyncWorkStarted`, `GetPort`, `RegisterWorkingThread`, `UnregisterWorkingThread`).
- Not over IPC: `LanguageCode`, `LanguageName`, `AttributesManager`, `Constants`, `SmartHintManager`, `GetMouseNavigationPresetManager`, `Started` (use `WaitForStarted` / `IsAlive`) and `GetPrime` (primes come from `IIpcHelper`, see [connection.md](connection.md#primes)). `HotkeyManager` is reached through the main form: `ICamIpcApplicationMainForm.GetHotkeyManager` ([ui.md](ui.md#plugin-hotkeys--icamipchotkeymanager)).
- `RegisterHandler` takes a listener instead of the list of event interfaces (below).

### Event handling over IPC

IPC events require a `listener` object in addition to the handler:

```
CreateListener(ctx) → ICamIpcEventListener*
GetDefaultListener() → ICamIpcEventListener*
RegisterHandler(handlerIdent, handler, listener, ctx)
UnregisterHandler(handlerIdent, ctx)
```

Helpers: `appCom.CreateListener()`, `appCom.GetDefaultListener()`, `appCom.RegisterHandler(handlerIdent, handler, listener)`, `appCom.UnregisterHandler(handlerIdent)`.

A listener encapsulates the transport channel that delivers events from ENCY back to the external process. Typically you use `GetDefaultListener()` for the default channel and `CreateListener(ctx)` when you need an isolated channel per module. The full pattern, `GetTimeOut` and the rules for synchronous handlers are in [connection.md](connection.md#icamipceventlistener--subscribing-to-ency-events).

The two interfaces of `CAMIPC.EventHandler`:

| Interface | Member | Description |
|---|---|---|
| `ICamIpcEventHandler` | `GetTimeOut(InterfaceUid) → integer` | Implemented by the handler object instead of `ICamApiEventHandler.GetAsyncMode`: milliseconds ENCY waits for the handler of that interface; `-1` asynchronous (the default), `0` without a limit |
| `ICamIpcEventListener` | `ListenerIdent` (R, `string`) | Unique identifier of the listener |
| | `Port` (R, `integer`) | Port the listener's IPC server listens on |

`RegisterHandler` of the CAM application (not of the Tuner) also takes `ICamIpcHandlerApplicationMainFormIsVisibleChanged` ([ui.md](ui.md#event-registration)): it comes for the whole life of the application, even to a handler registered before the main window exists.

### Usage pattern

```csharp
// appCom: ComWrapper<ICamIpcApplication>, see connection.md
appCom.WaitForStarted(10_000);                         // throws on rsError

// Open a project; oprCancelledByUser when the user cancels the save question of the current project:
var openResult = appCom.OpenProjectFile(@"C:\projects\part.stcp", "", addToReOpen: false);

// Read the work mode:
var mode = appCom.GetMainWorkMode();

// Get active project (throws when there is none):
using var projectCom = appCom.Project();
```

---

## ICamIpcListApplication

A collection of `ICamIpcApplication` instances, returned by `IIpcHelper.GetRunningCamAppList` to enumerate the running ENCY processes (see [connection.md](connection.md#step-2-enumerate-running-instances)).

```
Count: integer
Get(index, ctx) → ICamIpcApplication*
GetByProcessId(processId, ctx) → ICamIpcApplication*
Add(item)
RemoveByProcessId(processId)
RemoveAt(index)
Clear()
```

Helpers (`ApplicationListHelper`): `Count()`, `GetApplication(index)`, `GetByProcessId(processId)`, `EnumerateList()` (each yielded wrapper is disposed when the iterator advances).

---

## IPC Application Event Handlers

These are the IPC equivalents of the in-process application event handlers. They are registered via `ICamIpcApplication.RegisterHandler`; the handler object also implements `ICamIpcEventHandler` ([connection.md](connection.md#icamipceventlistener--subscribing-to-ency-events)).

| Interface | Method | Fires when |
|---|---|---|
| `ICamIpcHandlerApplicationAfterLoad` | `ApplicationAfterLoad(handlerIdent, application)` | ENCY has finished loading |
| `ICamIpcHandlerApplicationBeforeClose` | `ApplicationBeforeClose(handlerIdent, application)` | ENCY is about to close — see [below](#applicationbeforeclose) |
| `ICamIpcHandlerApplicationAfterClose` | `ApplicationAfterClose(handlerIdent)` | ENCY has closed |
| `ICamIpcHandlerApplicationNewProject` | `ApplicationNewProject(handlerIdent)` | A new empty project is being created |
| `ICamIpcHandlerApplicationActiveProjectChanged` | `ApplicationActiveProjectChanged(handlerIdent, newProject)` | The project of this application instance is replaced: opened, created or closed — see [below](#applicationactiveprojectchanged) |
| `ICamIpcHandlerApplicationBeforeLoadProject` | `ApplicationBeforeLoadProject(handlerIdent, project)` | A project is about to be loaded |
| `ICamIpcHandlerApplicationAfterLoadProject` | `ApplicationAfterLoadProject(handlerIdent, project)` | A project has finished loading |
| `ICamIpcHandlerApplicationBeforeSaveProject` | `ApplicationBeforeSaveProject(handlerIdent, project)` | The current project is about to be saved |
| `ICamIpcHandlerApplicationAfterSaveProject` | `ApplicationAfterSaveProject(handlerIdent, project)` | Any project has been saved |
| `ICamIpcHandlerApplicationUpdateStartProgress` | `ApplicationUpdateStartProgress(handlerIdent, caption, percent)` | Startup progress updated |
| `ICamIpcHandlerApplicationUpdateProcessState` | `ApplicationUpdateProcessState(handlerIdent, caption, percent)` | Running process progress updated |
| `ICamIpcHandlerApplicationMainWorkModeChanged` | `ApplicationMainWorkModeChanged(handlerIdent, mode)` | The work mode (`TMainWorkMode`) has changed |
| `ICamIpcHandlerApplicationThemeChanged` | `ApplicationThemeChanged(handlerIdent, themeIndex)` | The theme has changed: in the settings, by `SetTheme`, or by another instance of the same prime. The windows are already repainted and `GetTheme` gives the new palette |
| `ICamIpcHandlerApplicationNotificationAdded` | `ApplicationNotificationAdded(handlerIdent, key)` | A notification came to the list under the bell; a repeated one comes again with its new key. By then the user may have cleared it — use `TryGetByKey` ([below](#themes-notifications-account-license-materials)) |

### ApplicationBeforeClose

The active project and the main scene are alive while ENCY waits for the handler. ENCY waits only
when `ICamIpcEventHandler.GetTimeOut` returns `0` or more — up to that many milliseconds, `0`
without a limit. With a negative value (`-1`, the default) it does not wait and goes on closing,
freeing them. A handler that is not done in time does not hold up the closing: ENCY goes on
without its answer and does not send the event again. While ENCY waits, its main thread is busy,
so a call of the handler that ENCY runs on its main thread waits until the handler returns or the
time is over.

### ApplicationActiveProjectChanged

Comes when the project of this application instance changes: a project file is opened, a new
project is created, or the application closes.

- When another project is opened or created in place of an open one, the event comes twice.
  First with `newProject` = `null`: the old project is released right after this call, so
  release everything you hold from it here. Then with the new project.
- When the application closes, the event comes once, with `null`.
- With a new project, the event comes when that project is already active (`GetActiveProject`
  returns it), but the application has not finished preparing it yet. For a project from a file,
  `ApplicationAfterLoadProject` comes after it. The order when a project file is opened:
  1. `ApplicationActiveProjectChanged(null)`
  2. `ApplicationBeforeLoadProject`
  3. `ApplicationActiveProjectChanged(project)`
  4. `ApplicationAfterLoadProject`
- It does not come on switching tabs of the main window: each tab has its own process and its
  own project. Use [`ApplicationMainFormIsVisibleChanged`](ui.md#event-registration) for that.

The event comes to the client's listener. The application waits for the client only if the
handler returned a value ≥ 0 from `ICamIpcEventHandler.GetTimeOut`
(see [connection.md](connection.md)); with a negative value it does not wait.

---

## Themes, notifications, account, license, materials

IPC views of the CAMAPI objects of the same name (`ICamApiTheme`, `ICamApiNotificationManager`, `ICamApiUserAccount`, `ICamApiLicenseInfo`, `ICamApiMaterialRegistry`); see the CAMAPI pages on [themes](../api/application.md#themes), [notifications](../api/application.md#icamapinotificationmanager) and [account and license](../api/application.md#icamapiuseraccount--icamapilicenseinfo) for what they mean. Every read is a method with `TExecuteContext` instead of a property, and every object has `GetInstanceId()` except `ICamIpcTheme`.

| `ICamIpcApplication` method | Helper | Returns / does |
|---|---|---|
| `GetTheme(ctx) → ICamIpcTheme*` | `Theme()` | Snapshot of the active theme: `GetName`, `GetKind` (`TCamApiThemeKind`), `GetIsDark`, `GetColor(colorKind)` (`TCamApiColorKind` → BGR `TColor` integer), `GetIndex`. `GetName` gives `"Unknown"` for a theme this SDK does not map |
| `GetThemes(ctx) → ICamIpcThemeList*` | `GetThemes()` | Themes the user can choose, in index order: `GetCount`, `GetItem(index)` → `ICamIpcThemeInfo` (`GetIndex`, `GetName`, `GetCaption`, `GetIsDark`). Helper: `EnumerateThemes()` |
| `SetTheme(themeIndex, ctx)` | `SetTheme(themeIndex)` | Switches the theme the way the settings do and keeps it for the next start; the prime, the start page and the other instances repaint too. `ICamIpcHandlerApplicationThemeChanged` comes after the windows of this instance are repainted. The active theme is left as it is, without the event. `rsError`, and nothing changes, when there is no theme with this index or the application has no main window |
| `GetNotificationManager(ctx) → ICamIpcNotificationManager*` | `GetNotificationManager()` | `GetList(ctx)` (a new snapshot each call; `GetCount`, `GetItem(index)`), `GetByKey(key, ctx)`, `Add(eventType, header, body, centered, ctx) → key`, `GetPopupsEnabled(ctx)` / `SetPopupsEnabled(value, ctx)`. Helpers: `GetList()`, `GetByKey(key)`, `TryGetByKey(key, out status)`, `Add(eventType, header, body, centered = false)`, `GetPopupsEnabled()` / `SetPopupsEnabled(value)`; on the list `GetCount()`, `GetItem(index)`, `TryGetItem(index, out status)`, `EnumerateNotifications()`; on a notification the getters of the same names (`GetKey()`, `GetHeaderText()`, ...) |
| `GetUserAccount(ctx) → ICamIpcUserAccount*` | `UserAccount()` | `GetLogin`, `GetServerUrl`, `GetAccessToken(renew, ctx)`. Helpers: `Login()`, `ServerUrl()`, `GetAccessToken(renew = false)`, `TryGetAccessToken(renew, out status)`, `DisplayName()` |
| `GetLicenseInfo(ctx) → ICamIpcLicenseInfo*` | `LicenseInfo()` | `GetEdition`, `GetIsTrial`, `GetExpirationDate` (`"YYYY-MM-DD"`, empty for a perpetual license), `GetDaysLeft` (`-1` without a time limit, or while the term of an account license has not come from the server yet), `GetCompanyId` (`0` without a license and when the license does not carry the id), `GetLicenseNumber` (the License ID of the version window, `0` without a license), `GetConnectionType` ([`TCamApiLicenseConnection`](../api/application.md#tcamapilicenseconnection)), `GetMaintenanceEndDate` (`"YYYY-MM-DD"`, empty without a license and when the license has no maintenance), `GetHasValidMaintenance`. Helpers: `Edition()`, `IsTrial()`, `ExpirationDate()`, `DaysLeft()`, `CompanyId()`, `LicenseNumber()`, `ConnectionType()`, `MaintenanceEndDate()`, `HasValidMaintenance()` |
| `GetMaterialRegistry(ctx) → ICamIpcMaterialRegistry*` | `MaterialRegistry()` | Rendering materials: `GetCount`, `GetItem(index)`, `Find(assetId)` → `ICamIpcMaterialAsset` (`GetAssetID`, `GetCaption`). Helpers: `Count()`, `GetItem(index)`, `Find(assetId)`, `AssetID()`, `Caption()` |

IPC-specific notes from the IDL:

- `ICamIpcNotification` (`GetKey`, `GetEventType`, `GetHeader`, `GetBody`, `GetHeaderText`, `GetBodyText`, `GetCount`, `GetCentered`) — every notification, a repeated one too, gets a key greater than the keys before it. `GetByKey` gives `rsError` and nil when the key is unknown, the user has cleared the notification, or it came again with a new key.
- `ICamIpcNotificationManager.Add` mirrors `ICamApiNotificationManager.Add`: `rsError`, and nothing is shown, when `eventType` is outside `TLogEventType` or both the header and the body are empty; `rsError` also when the application does not keep notifications (the log gets it, the list does not). `leDebug` and `leVerbose` are shown as debug notifications.
- `GetPopupsEnabled` / `SetPopupsEnabled` mirror `ICamApiNotificationManager.PopupsEnabled` ([Turning popups off](../api/application.md#turning-popups-off)): `false` keeps every new notification only in the list under the bell, and the notifications that wait to pop up do not pop up later; a card already shown stays. `true` by default, not kept between starts. One flag for the whole instance, without a counter: whoever sets it last wins, a CAMAPI extension or an IPC client.
- `ICamIpcUserAccount.GetAccessToken` waits for the server up to 15 seconds, so `ExecuteSettings.Timeout` has to be longer than that. It cannot be sent asynchronously: with `Timeout = -1` it answers `rsError` at once. A token received less than 10 seconds ago is given again without asking the server. `GetLogin` is empty when the instance is not signed in to an account.
- `ICamIpcMaterialRegistry.Find` returns null for a material that is not installed — check an id before assigning it, because assigning an id that is not installed still succeeds and the object is drawn with default shading. `GetCount` counts the installed materials only (placeholders for missing packs are not counted); `GetItem` returns null for an index out of range. `ICamIpcMaterialAsset.GetAssetID` is always vendor-qualified, such as `core/gunmetal` (the built-in set uses the vendor `core`).
- `ICamIpcLicenseInfo.GetEdition` is for display only: it may be localized, so do not branch on it. It is empty without a license.
- The values of `ICamIpcLicenseInfo` do not tell whether the license still works: when it expires while the instance runs, they stay. `TCamApiLicenseConnection` is the CAMAPI enum: it comes from the `CAMAPI.Application` namespace.

---

## Recent projects

IPC views of `ICamApiRecentProjectManager`, `ICamApiRecentProjectList` and `ICamApiRecentProjectInfo` — the recent projects as the Open menu of ENCY lists them, the latest first; see the CAMAPI page on [recent projects](../api/application.md#recent-projects) for what they mean. The manager comes from `ICamIpcApplication.GetRecentProjectManager(ctx)` (helper `appCom.GetRecentProjectManager()`). Every read is a method with `TExecuteContext` instead of a property, and every object has `GetInstanceId()`.

| Interface | Method | Helper | Description |
|---|---|---|---|
| `ICamIpcRecentProjectManager` | `GetProjects(ctx) → ICamIpcRecentProjectList*` | `GetProjects()` | Recent projects as the Open menu lists them, the latest first: projects whose file is gone and projects of PLM are left out. Every call takes a new snapshot. `ICamIpcApplication.OpenProjectFile` with `addToReOpen` puts the project it opens on top |
| `ICamIpcRecentProjectList` | `GetCount(ctx) → integer` | `GetCount()` | Number of projects |
| | `GetItem(index, ctx) → ICamIpcRecentProjectInfo*` | `GetItem(index)` | Project by its index from 0, the latest first; nil (an `IsNull` wrapper) for an index outside the list. Stands for the indexed property `Item[Index]` of CAMAPI |
| | — | `EnumerateProjects()` | Iterates the projects, the latest first; each item is disposed by the enumerator after the loop body — do not dispose it yourself |
| `ICamIpcRecentProjectInfo` | `GetFileName(ctx) → string` | `GetFileName()` | File the Open menu opens for the project, the value `ICamIpcApplication.OpenProjectFile` takes. For a project of an external source it is its copy in the temporary folder, or the file on the source when the copy is gone |
| | `GetProjectId(ctx) → string` | `GetProjectId()` | Identifier of the project, the same as `ICamIpcProject.GetId` ([project.md](project.md#icamipcproject)); empty when the list does not keep it |
| | `GetLocation(ctx) → TCamApiRecentProjectLocation` | `GetLocation()` | Where the project lies: `rplLocal`, `rplExternalSource` or `rplCloud` — see [`TCamApiRecentProjectLocation`](../api/application.md#tcamapirecentprojectlocation) |
| | `GetSourceFileName(ctx) → string` | `GetSourceFileName()` | File the project comes from, as the Open menu shows it, the same as `ICamIpcProject.GetFilePath` of the opened project: the file on the external source for `rplExternalSource`, the same as `GetFileName` otherwise |

How it differs from CAMAPI:

- **The list and its projects are released when the active project changes**; the manager lives as long as the application. Take a new list with `GetProjects` after `OpenProjectFile`.
- The helpers of the list and of a project carry `Get` in their names (`GetCount()`, `GetItem(index)`, `GetFileName()`, ...), unlike the CAMAPI helpers (`Count()`, `Item(index)`, `FileName()`, ...). They throw on `rsError`; the string getters give `""` for nil.
- `TCamApiRecentProjectLocation` is the CAMAPI enum: it comes from the `CAMAPI.Application` namespace.
- `ICamIpcPrimeViewModel.GetRecentProjects` ([ui.md](ui.md#icamipcprimeviewmodel)) is a different call of the prime: it returns the reopen list as JSON.

```csharp
using CAMAPI.Application;   // TCamApiRecentProjectLocation
using CAMAPI.DotnetHelper;
using CAMIPC.DotnetHelper;

// appCom: ComWrapper<ICamIpcApplication>, see connection.md
using var recentCom = appCom.GetRecentProjectManager();   // lives as long as the application
string fileToOpen = "";
using (var projectsCom = recentCom.GetProjects())          // a new snapshot each call, the latest first
{
    foreach (var projectCom in projectsCom.EnumerateProjects())
    {
        if (projectCom.GetLocation() == TCamApiRecentProjectLocation.rplLocal)
        {
            fileToOpen = projectCom.GetFileName();          // the value OpenProjectFile takes
            break;
        }
    }
}

if (fileToOpen != "")
    appCom.OpenProjectFile(fileToOpen, "", addToReOpen: true);   // releases the lists taken before: take a new one after it
```

---

## ICamIpcPaths

Exposed directly on `ICamIpcApplication.Paths` (helper `appCom.Paths()`). Contains the same path properties as the in-process `ICamApiPaths`, plus the IPC identifier of the object. The members take no `TExecuteContext`; `PathsHelper` has a method of the same name for each (`GetInstanceId()`, `MainProgramFolder()`, `TryReducePath(fullPath)`, ...).

### Methods and properties

| Member | Description |
|---|---|
| `GetInstanceId() → string` | Unique identifier of this object, used in IPC messages |
| `MainProgramFolder` | Root installation folder |
| `InterpretersFolder` | NC interpreter files |
| `ModelsFolder` | Default models folder |
| `NCProgramsFolder` | Default NC programs folder |
| `ExamplesFolder` | Example projects |
| `PostprocessorsFolder` | Postprocessor files |
| `OperationsFolder` | XML files with additional operation info |
| `MachinesFolder` | Machine definition files |
| `LibrariesFolder` | Help library files |
| `ConfigFolder` | Configuration files |
| `UserExtensionsFolder` | User-installed extensions |
| `TryReducePath(fullPath) → string` | Converts an absolute path to a portable CAM-variable form |
| `TryUnfoldPath(reducedPath) → string` | Expands a portable CAM-variable path to an absolute path |

---

## IIpcExtensionManager

The IPC proxy for the ENCY extension manager (`IExtensionManager` in CAMAPI, see [../api/entry-points.md](../api/entry-points.md)). All methods take a `TExecuteContext` except `GetInstanceId`, `GetLibrariesInfo` and `GetPendingDeletionLibraries`.

**Helpers.** `ExtensionManagerHelper` wraps every method under the same name, without the context, throwing on `rsError` — except `GetPendingDeletionLibraries` (use `EnumeratePendingDeletionLibraries()`) and `GetSingletonExtension`, which is on `ApplicationHelper`: `appCom.GetSingletonExtension(extensionTypeId)` and `appCom.GetSingletonExtension<T>(extensionTypeId)` (narrowed with `AsInstanceOf`, throws when the extension does not expose `T`). Enumerators: `EnumerateTypeGroups()`, `EnumerateExtensionTypeInfos(group)`, `EnumerateLibraries()`, `EnumeratePendingDeletionLibraries()`, `EnumerateTypeInfosFromLibrary(libraryPath)` — each yielded wrapper is disposed when the iterator advances.

### Library and storage management

| Method | Description |
|---|---|
| `RegisterLibrary(storageType, descFilePath, ctx) → IIpcExtensionLibraryInfo*` | Registers an extension library from a JSON description file |
| `UnRegisterLibrary(libraryPath, ctx)` | Removes a library registration |
| `RegisterLibraryFromFolder(storageType, folderPath, out needReload, ctx) → IIpcExtensionLibraryInfo*` | Finds the `settings.json` in `folderPath`, **copies the library into ENCY's own folder**, then registers it. `needReload` reports that a restart is required to pick it up. The settings file may name the target folder in the optional `install_folder` field (with `%NAME%` variables of the current user); the manager then writes only the files of the library there and refuses folders of the system, of `PATH` and of startup. The rules are those of `IExtensionManager.RegisterLibraryFromFolder` ([CAMAPI](../api/entry-points.md#registerlibraryfromfolder)) |
| `GetPendingDeletionLibraries() → IIpcListExtensionLibraryInfo*` | Libraries whose unregistration could not complete because the DLL was locked (a `_del_` cleanup artifact is still on disk). Stale entries are dropped automatically, so a non-empty result means a real leftover. **No `ctx` parameter** |
| `ReloadStorage(storageType, ctx)` | Re-reads a storage layer |
| `GetLibraryStorages(libraryPath, ctx) → IListInteger*` | Storage layers where the library has non-inherited values |
| `GetLibrariesInfo() → IIpcListExtensionLibraryInfo*` | Lists all registered libraries. **No `ctx` parameter** |
| `GetLibraryInfo(extensionTypeId, ctx) → IIpcExtensionLibraryInfo*` | Gets library info by extension type ID |
| `FreeLibrary(libraryPath, ctx)` | Unloads all extensions from a library |

### Extension enable/disable

| Method | Description |
|---|---|
| `GetLibraryDisabled(storageType, libraryPath, ctx) → boolean` | Whether the library is disabled for a storage layer |
| `GetExtensionDisabled(storageType, extensionIdent, ctx) → boolean` | Whether a specific extension is disabled |
| `SetLibraryDisabled(storageType, libraryPath, disabled, ctx)` | Enables or disables a library for a storage layer |
| `SetExtensionDisabled(storageType, extensionTypeId, disabled, ctx)` | Enables or disables an extension |
| `AddExtension(storageType, libraryPath, extensionTypeId, ctx)` | Adds the extension to a storage layer, so its enabled state can be changed there |
| `RemoveExtension(storageType, libraryPath, extensionTypeId, ctx)` | Removes the extension from a storage layer |
| `GetFieldInherited(storageType, entityIdent, field, ctx) → boolean` | Checks if a field value (`TStorageField`: `sfAll`, `sfLibraryDisabled`, `sfExtensionDisabled`, `sfExtensionPriority`) is inherited |
| `SetFieldInherited(storageType, entityIdent, field, ctx)` | Resets a field to use the inherited value |
| `GetLibraryLoaded(libraryPath, ctx) → boolean` | Whether a library is currently loaded |

### Extension discovery and instantiation

| Method | Description |
|---|---|
| `GetExtensionTypeGroups(ctx) → IListString*` | Lists all available extension type group names |
| `GetExtensionTypeGroup(extensionTypeGroupId, ctx) → IIpcExtensionTypeGroup*` | One group: `GetId`, `GetCaption`, `GetIsSystem`, `GetDescription`, `GetTypeInfoIID` (IID of the IPC mirror of the group's description, empty when it has no fields of its own), `GetExtensionIID` (CAMAPI interface the extensions of the group implement; empty when ENCY calls nothing on them). Helper `ExtensionTypeGroupHelper`: `GetId()`, `GetCaption()`, `IsSystem()`, `GetDescription()`, `GetTypeInfoIID()`, `GetExtensionIID()` (the IIDs as `Guid`) |
| `GetExtensionTypeInfo(extensionTypeId, ctx) → IIpcExtensionTypeInfo*` | Gets type metadata for one extension |
| `GetExtensionTypeInfos(extensionTypeGroup, ctx) → IIpcListExtensionTypeInfo*` | Lists all extension types in a group |
| `GetExtensionTypeInfosFromLibrary(libraryPath, ctx) → IIpcListExtensionTypeInfo*` | Lists all extensions declared in a library DLL |
| `CreateExtension(extensionTypeId, ctx) → IIpcExtension*` | Creates (loads) a new extension instance |
| `CreateExtensions(extensionTypeIds, ctx) → IIpcListExtension*` | Creates multiple extensions (semicolon-separated IDs) |
| `GetExtension(extensionInstanceId, ctx) → IIpcExtension*` | Returns an existing extension instance by its instance ID (`hyper`, `long` in .NET — `IIpcExtensionInstanceInfo.GetId`) |
| `GetSingletonExtension(extensionTypeId, ctx) → IIpcExtension*` | Returns the single shared instance of a singleton extension by its type id; narrow to a concrete interface with `AsInstanceOf` on the client |
| `FreeExtension(extensionInstanceId, ctx)` | Unloads an extension instance (instance ID is `hyper`) |

The objects these return (each has `GetInstanceId()`, except the lists):

- `IIpcExtensionLibraryInfo` — `GetName`, `GetDescription`, `GetModulePath`, `GetLoadEvents` → `IListString*`, `GetUnloadMode` → `TExtensionUnloadMode`, read-only `Version`, `Id`, `Author`, `IconPath`, `Tags`, `GetAvailableVersions` ([below](#store-versions)). Helper `ExtensionLibraryInfoHelper`: `GetName()`, `GetDescription()`, `GetModulePath()`, `GetVersion()`, `GetId()`, `GetAuthor()`, `GetIconPath()`, `GetTags()`, `GetAvailableVersions()`.
- `IIpcExtensionTypeInfo` — `GetId`/`SetId`, `GetName`/`SetName`, `GetGroup`/`SetGroup`, `GetVersion`/`SetVersion`, `GetMinApiVersion`/`SetMinApiVersion`, `GetMaxApiVersion`/`SetMaxApiVersion`, `Update(source)`, `EmptyValues()`, `Copy(source)`. The fields of a group are on a mirror the description is cast to: `ICamIpcExtensionTypeInfoUtility`, `ICamIpcExtensionTypeInfoUtilityRunner`, `ICamIpcExtensionTypeInfoGeomCLDataConverter`, `ICamIpcExtensionTypeInfoModelFormerItems`, `ICamIpcExtensionTypeInfoMainTab`. Helper `ExtensionTypeInfoHelper`: the getters/setters above plus `AsUtility()`, `AsUtilityRunner()`, `AsGeomCLDataConverter()`, `AsModelFormerItems()`, `AsMainTab()` — a null wrapper when the description is of another group.
- `IIpcExtension` — `GetInfo` → `IIpcExtensionInfo` (`GetTypeInfo` / `SetTypeInfo`, `GetInstanceInfo` / `SetInstanceInfo` → `IIpcExtensionInstanceInfo.GetId` / `SetId`), `SetInfo`.
- Lists `IIpcListExtensionTypeInfo`, `IIpcListExtension`, `IIpcListExtensionLibraryInfo`, `IIpcListExtensionTypeGroup` — `Count()`, `Get(index)`, `Add`, `Remove`, `RemoveAt`, no context.

The group mirrors carry the fields of their group, each as `Get…` / `Set…` with a `TExecuteContext`; the helpers of the same name (`ExtensionTypeInfoUtilityHelper`, ...) have a method of the same name for each, without the context:

| Mirror | Fields |
|---|---|
| `ICamIpcExtensionTypeInfoUtility` | `Caption` (text on the utility button), `HintText`, `IconPath` (icon shown in the drop-down menu), `LoaderExtensionIdent` (utility runner that executes the utility), `AutoRun` (the utility runs when ENCY starts, unless the library or the utility is disabled), `Arguments` (command line the utility of an executable library starts the executable with; as in `IExtensionTypeInfoUtility.Arguments`, `${camLauncherPath}` stands for the launcher of the ENCY that starts it, `${camPid}` for the process id of that ENCY, `${extensionJsonFolder}` for the folder of the settings file of the library) |
| `ICamIpcExtensionTypeInfoUtilityRunner` | `FilterTypes` (filter of the file selection window), `VisibleInEditor` (the runner can be chosen in the utility editor) |
| `ICamIpcExtensionTypeInfoGeomCLDataConverter` | `FilterType` (`"all"` or `"exact"` operation types), `OperationTypes` (`IListString*`) |
| `ICamIpcExtensionTypeInfoModelFormerItems` | `FilterType` (`"all"` — every operation, `"exact"` — only `OperationTypes`), `OperationTypes` (`IListString*`), `ModelFormerTypes` (`IListString*` of the tabs of the model panel: `"job_assignment"`, `"part"`, `"restrictions"`, `"workpiece"`) |
| `ICamIpcExtensionTypeInfoMainTab` | `Caption`, `HintText`, `IconPath` (relative to the folder of the library; empty — no icon), `Order` (place among the main tabs, as `IExtensionTypeInfoMainTab.Order`) |

`IIpcExtensionManager` has no counterpart of these `IExtensionManager` members: `Logger`, `UpdateStamp`, `InstallFolderSupported`, `GetLibraryDisabledFinal`, `GetExtensionDisabledFinal`, `GetExtensionPriority`, `GetExtensionPriorityFinal`, `SetExtensionPriority`, `CreateExtensionsByGroups` (over IPC `CreateExtensions` takes extension type ids), `GetExtensionsByTypeId`, `FreeExtensionsByTypeId` and `FinalizeExtensions`. `ApiVersion` and `ApiDependencies` become `GetApiVersion(ctx)` and `GetApiDependencies(ctx)` ([below](#macro-build-support)).

### Extension settings

Named key/value settings owned by an extension type and stored by the extension manager, for
deployment-provided configuration (server URL, license key, shared folder). Resolution is a
cascade, independent of the disabled/inherited machinery above:

```
stCurrentUser → stAllUsers → stDealer → stSystem → manifest default
```

| Method | Description |
|---|---|
| `GetExtensionSetting(extensionTypeId, key, out found, ctx) → string` | Effective value after the whole cascade; `found` is `false` when nothing defines the key |
| `GetExtensionSettingSourceLevel(extensionTypeId, key, out found, out fromDefault, ctx) → TStorageType` | Where the effective value came from. When `fromDefault` is `true` the value is the manifest default and the returned tier is meaningless |
| `GetExtensionSettingKeys(extensionTypeId, ctx) → IListString*` | Union of all keys defined across every tier and the defaults |
| `SetExtensionSetting(storageType, extensionTypeId, key, value, ctx)` | Write a value into one tier and persist it |
| `RemoveExtensionSetting(storageType, extensionTypeId, key, ctx)` | Drop the key from one tier so the next tier down (or the default) becomes effective again |

`ExtensionManagerHelper` wraps all five and throws on `rsError`, so no `TExecuteContext` is
passed by the caller. `GetExtensionSetting` folds the `found` flag into the return value —
it returns **`null`** when nothing defines the key:

```csharp
using var emCom = appCom.ExtensionManager();
const string extensionTypeId = "My.Company.MyExtension";

var url = emCom.GetExtensionSetting(extensionTypeId, "serverUrl");
if (url == null)
    throw new Exception("The 'serverUrl' setting is not configured for this installation");

var level = emCom.GetExtensionSettingSourceLevel(
    extensionTypeId, "serverUrl", out var found, out var fromDefault);

if (found && !fromDefault && level == TStorageType.stAllUsers)
{
    // machine-wide value — override it for this user only
    emCom.SetExtensionSetting(TStorageType.stCurrentUser, extensionTypeId, "serverUrl", url);
}

// back to the inherited value
emCom.RemoveExtensionSetting(TStorageType.stCurrentUser, extensionTypeId, "serverUrl");

// enumerate everything this extension is configured with
using var keysCom = emCom.GetExtensionSettingKeys(extensionTypeId);
```

Writing to a tier that has no storage in this installation (`stDebugMode` outside a debug
session) fails instead of silently doing nothing. A key marked secret is **kept in memory for
the session only and never written to disk** — the calls look identical, but the value is gone
after a restart.

Settings are keyed by extension type id alone, so they can be written and read for an id that
is not registered — handy for provisioning an extension before it is installed. `TStorageType`
comes from the `CAMAPI.Extensions` namespace even in IPC clients.

The in-process equivalents live on `IExtensionManager` and have no helper wrappers — see
[../api/entry-points.md](../api/entry-points.md#extension-settings).

### Storage type enum — TStorageType

The configuration tier a library, flag, or setting belongs to. Tiers are merged in priority
order — the highest-priority tier carrying a value wins.

| Value | Priority | Scope | Writable |
|---|---|---|---|
| `stSystem` | Lowest | Machine-wide, shipped with the installation | No |
| `stDealer` | 2 | Current user (per the IDL), provisioned by the distributor | No |
| `stAllUsers` | 3 | Machine-wide | Yes |
| `stCurrentUser` | 4 | Current user | Yes |
| `stDebugMode` | 5 | Current user, only while a debug session provides the folder | Yes |
| `stTestMode` | Highest | Automated test runs | Yes |

### Macro build support

| Method | Description |
|---|---|
| `GetApiVersion(ctx) → string` | Current CAM Open API version — use as the macro .NET SDK version |
| `GetApiDependencies(ctx) → IListString*` | Reference assemblies a built macro must compile against — use as the macro .NET References |

Helper (`ExtensionManagerHelper`): `emCom.GetApiVersion()`, `emCom.GetApiDependencies()`. These feed the macro builder's `.NET` language settings (see `ICamIpcMacroManager` below) — without them the generated macro project cannot resolve CAMAPI types.

### Library settings files

`CreateLibrarySettings(ctx)` → `ICamIpcExtensionLibrarySettings` is the content of the `*.settings.json` of an extension library, to fill and write without hand-editing JSON (CAMAPI: [settings files of a library](../api/entry-points.md#settings-files-of-a-library)):

| Member | Description |
|---|---|
| `GetName` / `SetName`, `GetDescription` / `SetDescription` | Mandatory name and description of the library |
| `GetModulePath` / `SetModulePath` | Mandatory path to the module; `${extensionJsonFolder}` stands for the folder of the settings file |
| `GetUnloadMode` / `SetUnloadMode` | When ENCY unloads the library: [`TExtensionUnloadMode`](../api/entry-points.md#textensionunloadmode) (`umJustAfterExecution`, `umBeforeProgramFinalization`, `umManuallyFromUI`) |
| `GetExtensions` → `IIpcListExtensionTypeInfo*` | Copy of the list; its items are the descriptions of the library — change an item to change the extension |
| `AddExtension(extensionTypeInfo)` | Adds a copy of a description (made by `CreateExtensionTypeInfo`, read from a file or taken from the extensions of ENCY). Fails when the library already has an extension with the same Id, or when the description's Group is not the group it was created for |
| `RemoveExtension(extensionTypeId)` | Removes a description by Id; fails when there is none |
| `LoadFromFile(filePath)` | Replaces the content with the file; fails when the file cannot be read, has an extension of an unknown group or two extensions with the same Id |
| `SaveToFile(filePath)` | Writes the file; fails when a mandatory field is empty, or an extension has an empty Id or the Id of another one |

`CreateExtensionTypeInfo(extensionTypeGroupId, ctx)` → an empty `IIpcExtensionTypeInfo` of the group; cast it to the group's mirror (`GetTypeInfoIID`, or the `As…()` helpers) to set the group's fields. Both objects live until the project is closed: fill and save the file without changing the project in between. Helper `ExtensionLibrarySettingsHelper` has a method of the same name for each member.

### Store versions

The extension store keeps a list of the versions of a library with the extension manager (CAMAPI: [versions in the extension store](../api/entry-points.md#versions-in-the-extension-store)):

| Member | Description |
|---|---|
| `IIpcExtensionManager.CreateExtensionVersionList(ctx)` / `CreateExtensionVersion(ctx)` | Empty `ICamIpcExtensionVersionList` / `ICamIpcExtensionVersion`; they live until the project is closed |
| `IIpcExtensionManager.SetAvailableVersions(libraryId, versions, ctx)` | Keeps a copy of the versions and saves it for the current user; nil removes what was kept. Put the versions newest first: those the user can install, prereleases only when the user receives them in the store, and the installed version. Removed also when the library is unregistered. Fails when no library has the id or the file cannot be written |
| `IIpcExtensionLibraryInfo.GetAvailableVersions(ctx)` | Copy of the kept versions, newest first; nil when the store has written none for the library, an empty list when the store has none. The installed version is the one whose `GetVersion` equals the library `Version` ignoring case |
| `ICamIpcExtensionVersionList` | `GetCount`, `GetItem(index)`, `Add(version)` (fails on an empty or repeated Version, compared ignoring case), `GetStoreLink` / `SetStoreLink` — link that opens the card of the extension in the store of the start page |
| `ICamIpcExtensionVersion` | `Version`, `Prerelease`, `PublishedAt` (OLE date in UTC; the helper uses `DateTime`), `RequiresRestart`, `MinCamVersion`, `Compatible`, `Withdrawn`, `ReleaseNotes` — each as `Get…` / `Set…` |

Helpers: `ExtensionVersionListHelper` (`Count()`, `GetItem(index)`, `Add(versionCom)`, `GetStoreLink()`, `SetStoreLink(value)`), `ExtensionVersionHelper` (`Get…` / `Set…` for every field), `emCom.SetAvailableVersions(libraryId, versionsCom)`.

### Library builders

Extensions of the `library_builder` group build an extension library from its source project (CAMAPI: [Building an extension library](../api/entry-points.md#iextensionlibrarybuilder--building-an-extension-library)). Over IPC the entry point is `IIpcExtensionLibraryBuilder`, obtained with `GetSingletonExtension(id)` and a cast:

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMIPC.DotnetHelper;

// appCom: ComWrapper<ICamIpcApplication>
var builderIds = appCom.GetLibraryBuilderIds();                 // ids of the library_builder group
using var builderExtensionCom = appCom.GetCSharpLibraryBuilder(); // "Extension.LibraryBuilder.CSharp"
using var builderCom = builderExtensionCom.CreateBuilder();       // throws when the build environment is not usable
builderCom.SetProjectPath(@"C:\src\MyExtension");                 // folder of the project or its project file
// builderCom.SetOutputFolder(...)                                // empty = the bin subfolder of the project

using var buildCom = builderCom.Run();                            // returns at once
while (!buildCom.WaitFor(1000))
{
    // the build goes on; buildCom.Cancel() stops it
}
if (buildCom.GetState() != TExtensionLibraryBuildState.elbsSucceeded)
{
    using var diagnosticsCom = buildCom.GetDiagnostics();
    throw new Exception(diagnosticsCom.GetText());
}
var settingsPath = buildCom.GetSettingsPath();                   // *.settings.json next to the library
```

`ICamIpcExtensionLibraryBuild`: `GetState` (`elbsRunning`, `elbsSucceeded`, `elbsFailed`, `elbsCancelled`), `WaitFor(timeout)` (negative = no limit; polls the state, so no ENCY thread is held), `Cancel` (does nothing once the build has ended or started writing its files), `GetDiagnostics` → `ICamIpcExtensionLibraryBuildDiagnosticList` (`GetCount`, `GetItem`, `GetText` — all messages, one per line; empty while running), `GetLibraryPath`, `GetSettingsPath` (both empty unless the build succeeded; `GetSettingsPath` also when the project has no `*.settings.json`). Each diagnostic: `GetSeverity` (`TExtensionLibraryBuildDiagnosticSeverity`: `elbdsError` — the message prevents the library from being built, `elbdsWarning` — the library is built, the message only warns), `GetCode` (a compiler code such as `CS0246`, or a code of the builder itself), `GetFilePath` (empty when the message is not bound to a file), `GetLine`, `GetColumn` (one-based; `0` when the message is not bound to a line), `GetDescription`. `GetText` gives every message on its own line: `full path(line,col): error CS0246: text` for a message bound to a file, `error ELB0001: text` for any other. The helpers `ExtensionLibraryBuildHelper`, `ExtensionLibraryBuildDiagnosticListHelper` (`Count()`, `GetItem(index)`, `GetText()`) and `ExtensionLibraryBuildDiagnosticHelper` have a method for each member. `Run` fails while the previous build of the same builder is running; two builds must not write into one output folder at once. A relative `SetOutputFolder` is taken from the folder of the project. Another builder of the group is taken with `appCom.GetLibraryBuilder(extensionId)` (`LibraryBuilderExtensionHelper`, as `GetLibraryBuilderIds` and `GetCSharpLibraryBuilder`).

---

## ICamIpcMacroManager

IPC mirror of `ICamApiMacroManager` — list and run existing macros, and create new ones. See [docs/api/application.md](../api/application.md#icamapimacromanager) for the full conceptual model; this section gives the IPC helper surface, and [macros.md](macros.md) walks through recording and its guard cases. (Writing the body of a macro itself is covered in [docs/macros](../macros/README.md).)

```csharp
using var macroMgrCom = appCom.MacroManager();   // ComWrapper<ICamIpcMacroManager>
```

### Listing and running

```csharp
int count = macroMgrCom.Count();
using var info = macroMgrCom.GetMacroById("MyMacro");   // or macroMgrCom.GetMacro(index)
macroMgrCom.Execute("MyMacro", paramsJson);             // paramsJson "" = recorded defaults
```

`paramsJson` is a per-step override dictionary: `{"stepIndex": {"key": "value"}}`.

**Helpers (`MacroManagerHelper`):**

| Helper | Description |
|---|---|
| `Count()` | Number of macros |
| `GetMacro(i)` / `GetMacroById(id)` → `ComWrapper<ICamIpcMacroInfo>` | Macro metadata |
| `Execute(id, paramsJson = "")` | Run a macro |
| `CreateMacroInstance()` / `AddMacro(info)` / `RemoveMacro(id, deleteSources)` | Manage macros |
| `GetMacroBuilder()` → `ComWrapper<ICamIpcMacroBuilder>` | Build macros (below) |
| `NotifyMacroStep(i)` / `OpenInEditor(info)` | Step notify / open source |
| `ExportMacro(id, targetPath)` / `ImportMacro(sourcePath)` → `ComWrapper<ICamIpcMacroInfo>` | Export to / import from a self-contained `.dmcr` archive; `ImportMacro` overwrites a macro with the same id |

### ICamIpcMacroInfo

`MacroInfoHelper`: getters `Id()`, `Caption()`, `Description()`, `MacroPath()`, `ExecutablePath()`, `LanguageId()`, `ExecuteExtensionId()`, `StepCount()`, `GetStep(i)`; setters `SetId(v)` … `SetExecuteExtensionId(v)` (for the `CreateMacroInstance` → fill → `AddMacro` flow). The macro variables of `ICamApiMacroInfo` (`VariableCount`, `Variable[index]`) are not exposed over IPC.

### Discovering overridable step parameters

`MacroStepInfoHelper`: `DisplayText()`, `ParamCount()`, `GetParam(i)`, `GroupCaption()`.
`MacroStepParamHelper`: `Key()`, `LabelText()`, `ParamType()` (`TMacroCommandParamType`; the raw `GetParamType` returns its integer ordinal), `Required()`, `DefaultValue()`, `ValuesString()`.

Not over IPC: the presentation flags of `ICamApiMacroStepInfo` (`IsComposite`, `IsModelItem`, `SupportsUseCurrent`, `IsUseCurrent`, `OpType`, `PropPath`, `CommandType`) and `Caption` / `VariableName` of `ICamApiMacroStepParam`.

### Creating a macro programmatically

```csharp
using var builderCom = macroMgrCom.GetMacroBuilder();
using var cmdsCom    = builderCom.GetCommandsManager();

cmdsCom.Start();
using (var cd = cmdsCom.CreateCommandData(TMacroCommandType.mctCreateOperation))
{
    // OperationType is required; the other keys come from the schema (below)
    cd.SetStr("OperationType", "HoleMachiningOp");
    cmdsCom.RegisterCommand(cd);
}
cmdsCom.Stop();

using var main = builderCom.CreateMainSettings();
main.SetId("MyMacro");
main.SetCaption("My macro");
main.SetCreateOperations(true);
main.SetOutputFolder(outputFolder);
// main.SetExecuteExtensionId(...)   // id of the extension that runs the macro

using var lang = builderCom.CreateLanguageSettings("dotnet");
lang.SetTargetFramework("net8.0-windows");
// CRITICAL: SDKVersion + References — without them the generated .csproj cannot resolve
// CAMAPI types (CS0246). Source both from the extension manager.
using var emCom = appCom.ExtensionManager();
lang.SetSDKVersion(emCom.GetApiVersion());
lang.SetReferences(emCom.GetApiDependencies());

string sourcePath = builderCom.CreateMacro(main, lang);
string builtPath  = builderCom.Save();
```

**Which operation a step works on.** A step without `OperationGuid` works on the operation that is current at that step when the macro runs. An `mctCreateOperation` step makes the operation it creates current, so the parameter steps registered after it change the created operation, not the one that was current before. If you give an `mctCreateOperation` step an `OperationGuid`, give the same `OperationGuid` to the steps that should work on that operation.

**Alternative — capture the current project** instead of authoring commands:

```csharp
cmdsCom.AddStrategyState();   // or AddMachineState() / AddWorkpieceState() / AddRecognizeFeature()
```

`AddOperationsState(operationIds)` of `ICamApiMacroCommandsManager` has no IPC counterpart.

**Environment.** `builderCom.CheckEnvironment(lang)` reports (throws, through the helper) when the environment to build a macro of that language is not ready; `builderCom.SetupEnvironment(lang)` tries to fix it. `builderCom.Update(macroInfoCom)` updates a macro from the fields of the given `ICamIpcMacroInfo`.

### Command field-key schema (authoritative, at runtime)

Get the schema provider (`ICamIpcMacroCommandSchema`) from the commands manager; `GetFlatCommand` returns an `ICamIpcMacroCommandFieldList` (indexed list of field descriptors). The `Fields()` helper reads it in one pass:

```csharp
using var schemaCom = cmdsCom.GetCommandSchema();
using var fieldsCom = schemaCom.GetFlatCommand(TMacroCommandType.mctCreateOperation);
foreach (var f in fieldsCom.Fields())
{
    // f.Key (string), f.FieldType (TMacroCommandParamType), f.Required (bool)
}
```

`mctSetOperationParam`, `mctSetOperationParams`, `mctSetOperationUserParam` and `mctDeleteOperationUserParam` list `OperationGuid` as an optional key (`f.Required` is `false`): the operation the step works on — see *Which operation a step works on* above.

**Variant (model-item) commands** — some commands accept different key sets depending on a *discriminator* field (e.g. `mctSetWorkpiecePrimitive`, whose keys depend on the item class). `GetFlatCommand` returns the common keys including the discriminator; pass a discriminator value to `GetClassItemCommand` for the variant keys:

```csharp
using var boxCom = schemaCom.GetClassItemCommand(
    TMacroCommandType.mctSetWorkpiecePrimitive, "TBoxLinkItem");
// the discriminator selects the variant: "TBoxLinkItem" gives the keys of a box workpiece
```

An empty list (`GetCount() == 0`) means the command type / discriminator has no documented schema yet.

### Command bag and helpers

- `MacroCommandSchemaHelper`: `GetFlatCommand(type)`, `GetClassItemCommand(type, discriminator)` → `ComWrapper<ICamIpcMacroCommandFieldList>` (on the provider from `GetCommandSchema`).
- `MacroCommandFieldListHelper`: `GetCount()`, `GetKey(i)`, `GetFieldType(i)` (`TMacroCommandParamType`; the raw call returns the integer ordinal), `GetRequired(i)`, and `Fields()` to read the whole list at once (`MacroCommandField` records: `Key`, `FieldType`, `Required`).
- `MacroCommandDataHelper`: `CommandType()`, `GetStr/GetInt/GetFloat/GetBool(key)`, `SetStr/SetInt/SetFloat/SetBool(key, value)` (setters work only on a bag from `CreateCommandData`; on a read-only view they do nothing). Unlike CAMAPI, there is no separate builder interface: `ICamIpcMacroCommandData` carries the setters itself, and its raw `GetCommandType` returns the integer ordinal of `TMacroCommandType`.
- `MacroCommandsManagerHelper`: `Start()`, `Stop()`, `CreateCommandData(type)`, `RegisterCommand(data)`, `GetCommandSchema()`, `IsStarted()` (raw `GetIsStarted`), `AddMachineState()`, `AddWorkpieceState()`, `AddStrategyState()`, `AddRecognizeFeature()`.
- `MacroBuilderHelper`: `CheckEnvironment(lang)`, `SetupEnvironment(lang)`, `CreateMainSettings()`, `CreateLanguageSettings(languageId)`, `CreateMacro(main, lang)`, `Save()`, `Update(macroInfo)`, `GetCommandsManager()`.
- `MacroBuilderSettingsHelper`: `Id`/`SetId`, `Caption`/`SetCaption`, `Description`/`SetDescription`, `OutputFolder`/`SetOutputFolder`, `ExecuteExtensionId`/`SetExecuteExtensionId`, `CreateOperations`/`SetCreateOperations`.
- Language `"dotnet"` → .NET macro (`TargetFramework`/`SDKVersion`/`References` via `MacroBuilderLanguageSettingsHelper`); `"spr"` → script macro (the .NET getters return empty, the setters do nothing). Any other id fails with `rsError`. `ICamIpcMacroBuilderLanguageSettings` folds the properties of `ICamApiMacroBuilderDotNetSettings` into one interface; the references travel by value as a comma-separated list.

---

## ICamIpcUtilityManager / ICamIpcUtilityInfo

IPC mirror of `ICamApiUtilityManager` ([../api/application.md](../api/application.md#icamapiutilitymanager)). The only helper is the accessor `appCom.UtilityManager()`; the members are called raw.

### ICamIpcUtilityManager

```
GetListInfo(ctx) → ICamIpcListUtilityInfo*
Execute(uid, ctx)
Reload()
GetUtilsUiInfoJson(ctx) → string   // JSON with the UI-related info about the utilities
```

### ICamIpcUtilityInfo — read-only utility descriptor

```
GetUid(ctx) → string
GetUiVisible(ctx) → boolean
GetName(ctx) → string
GetHint(ctx) → string
GetIconPath(ctx) → string
```

`ICamIpcListUtilityInfo`: `Count()`, `Get(index)`, `Add`, `Remove`, `RemoveAt` — no context.

### Usage example

```csharp
using CAMAPI.DotnetHelper;
using CAMIPC.DotnetHelper;
using CAMIPC.ExecuteContext;

using var utilMgrCom = appCom.UtilityManager();
using var listCom = utilMgrCom.InvokeAndWrap(m =>
{
    var ctx = new TExecuteContext();
    return (m.GetListInfo(ref ctx), ctx.ResultStatus);
});

var count = listCom.Invoke(l => l.Count());
for (var i = 0; i < count; i++)
{
    using var infoCom = listCom.InvokeAndWrap(l => l.Get(i));
    var uid = infoCom.Invoke(info =>
    {
        var ctx = new TExecuteContext();
        return (info.GetUid(ref ctx), ctx.ResultStatus);
    });
    var name = infoCom.Invoke(info =>
    {
        var ctx = new TExecuteContext();
        return (info.GetName(ref ctx), ctx.ResultStatus);
    });
    Console.WriteLine($"{uid}: {name}");
}

// Execute by UID:
utilMgrCom.Invoke(m =>
{
    var ctx = new TExecuteContext();
    m.Execute("MyUtility.UID", ref ctx);
    return ctx.ResultStatus;
});
```

---

## IIpcLogger

The logger used for logging the IPC interaction (`CAMIPC.IpcInteraction`; `TLogEventType` and `LogItem` come from `CAMAPI.Logger`). The client reaches it through the read/write property `IIpcHelper.Logger` ([connection.md](connection.md)). There is no `.NET` helper for it.

### Methods

| Method | Description |
|---|---|
| `log(event: LogItem)` | Writes a fully-populated log entry |
| `debug(message)` | Writes a `leDebug` entry |
| `verbose(message)` | Writes a `leVerbose` entry |
| `info(message)` | Writes a `leInfo` entry |
| `head(message)` | Writes a `leHead` entry |
| `warning(message)` | Writes a `leWarning` entry |
| `error(message)` | Writes a `leError` entry |
| `IsEventTypeActive(eventType) → boolean` | Whether entries of that severity are currently being recorded |
| `Notify(eventType, message, title)` | Shows a **user-visible notification** in the host application, in addition to logging |

Use `IsEventTypeActive` to skip building an expensive message that would be discarded:

```csharp
if (logger.IsEventTypeActive(TLogEventType.leDebug))
    logger.debug(BuildExpensiveDump());
```

`Notify` is not just a log write — it surfaces a toast/message to the user, so reserve it for
things they must actually see.

`LogItem` is the same struct used in the in-process API — see [api/application.md](../api/application.md#tlogeventtype--logitem).

> **Moved and retyped.** `IIpcLogger` now lives in `CAMIPC.IpcInteraction` (it was in
> `CAMIPC.Helper`), and `IIpcInteraction.Logger` is now typed `IIpcLogger*` instead of
> `IExtensionLogger*`. Client code that assigned an `IExtensionLogger` to that property, or
> imported the interface from `CAMIPC.Helper`, must be updated.

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.Logger;
using CAMIPC.Helper;
using CAMIPC.IpcInteraction;

// helperCom: ComWrapper<IIpcHelper>, see connection.md
using var loggerCom = helperCom.InvokeAndWrap(h => h.Logger);
if (!loggerCom.IsNull)
{
    loggerCom.Invoke(logger =>
    {
        logger.info("IPC session started");
        logger.warning("Connection latency is high");
        logger.error("Failed to load project");

        logger.log(new LogItem {
            EventType = TLogEventType.leInfo,
            message   = "structured entry",
            srcModule = "MyTool"
        });
    });
}
```

---

## ICamIpcXmlPropPointer / ICamIpcXmlPropArray

IPC proxies for navigating the ENCY XML-property tree (the internal data model). These are the IPC equivalents of `IST_XMLPropPointer` / `IST_XMLPropArray`; the type of a property is described by `ICamIpcXmlPropDescriptor` ([below](#icamipcxmlpropdescriptor)), the IPC equivalent of `IST_XMLPropDescriptor`. A root comes from, for example, `ICamIpcTechOperation.XMLProp` or `SaveToXmlProp(ctx)`, `ICamIpcMachine.XMLProp` (helper `machineCom.XMLProp()`), `ICamIpcUserTechOperationInfo.XMLProp` and `ICamIpcMachiningToolInfo.ToolProperties`.

### ICamIpcXmlPropPointer

A child value can be read and written two ways:

- **Indexed properties** — `Flt[name]`, `Int[name]`, `Bol[name]`, `Str[name]` (read/write), `Ptr[name]`, `Arr[name]`, `CStr[name]` (read-only). No `TExecuteContext`.
- **Methods with `TExecuteContext`** — `GetFloat`/`SetFloat`, `GetInteger`/`SetInteger`, `GetBoolean`/`SetBoolean`, `GetString`/`SetString`, `GetCalculatedString`, `GetPointer`, `GetArray`: a missing property gives an error in the context. The helpers use these.

| Member | Helper (`XmlPropPointerHelper`) | Description |
|---|---|---|
| `GetInstanceId() → string` | `InstanceId()` | IPC instance identifier |
| `Flt[name]`, `GetFloat(name, ctx)`, `SetFloat(name, value, ctx)` | `Flt(name)`, `SetFlt(name, value)` | Float child value |
| `Int[name]`, `GetInteger(name, ctx)`, `SetInteger(name, value, ctx)` | `Int(name)`, `SetInt(name, value)` | Integer child value |
| `Bol[name]`, `GetBoolean(name, ctx)`, `SetBoolean(name, value, ctx)` | `Bol(name)`, `SetBol(name, value)` | Boolean child value |
| `Str[name]`, `GetString(name, ctx)`, `SetString(name, value, ctx)` | `Str(name)`, `SetStr(name, value)` | String child value |
| `CStr[name]`, `GetCalculatedString(name, ctx)` | `CStr(name)` | Calculated (formula-expanded) string value |
| `Ptr[name]`, `GetPointer(name, ctx)` → `ICamIpcXmlPropPointer*` | `Ptr(name)` | Navigate to a child pointer property |
| `Arr[name]`, `GetArray(name, ctx)` → `ICamIpcXmlPropArray*` | `Arr(name)` | Navigate to a child array property |
| `PropExists[name]` → `boolean` | `PropExists(name)` | Whether the property exists. Unlike the typed getters, checking a missing key this way does not raise a "Property access error" notification in ENCY |
| `Parent`, `Sibling`, `Child` | `Parent()`, `Sibling()`, `Child()`, `Children()` | Tree navigation: nil (`IsNull` wrapper) for the root, the last sibling, no children. `Children()` returns the direct children — dispose every item |
| `Name` | `Name()` | Property name — the one to pass to the getters of the parent |
| `Caption` | `Caption()` | Caption as shown in ENCY |
| `DefaultValue` | `DefaultValue()` | Default value as text |
| `SimpleType` | `SimpleType()` | `TSTSimplePropType`: which getter reads the property, or whether it is a group or an array |
| `ParamType` | `ParamType()` | Property type name |
| `IsEnabled` | `IsEnabled()` | Enabled state of the property: ENCY does not use a disabled property and does not show it |
| `IsReadOnly` | `IsReadOnly()` | Whether the property is read-only |
| `Descriptor` → `ICamIpcXmlPropDescriptor*` | `Descriptor()` | Descriptor of the type of the property: its attributes, the values of an enumeration — see [below](#icamipcxmlpropdescriptor) |
| `GetAttributeAsBoolean(name, defValue, ctx) → boolean` | `AttributeAsBoolean(name, defValue)`, `IsVisible()` | Value of a boolean attribute of the property, its expression evaluated for the property: `Visible` says whether ENCY shows the property now (`IsVisible()` reads it with the default `true`). `defValue` when the property has no such attribute |
| `GetExpressionValueAsString(expr, defValue, ctx) → string` | `ExpressionValueAsString(expr, defValue)` | Text of an expression evaluated for the property, as ENCY evaluates the captions of its descriptors: the caption of a value of an enumeration, evaluated for the parent of the enumeration, reads as ENCY shows it. `defValue` when the expression cannot be evaluated |

Each typed helper (`Flt`, `SetFlt`, ..., `Ptr`, `Arr`, `CStr`) also has an overload with a trailing `ignoreMissing` flag: with `true` a missing property gives `0` / `false` / `""` / an `IsNull` wrapper, or the write is skipped, instead of an exception.

```csharp
using CAMAPI.DotnetHelper;
using CAMIPC.DotnetHelper;
using CAMIPC.XmlProp;

static void DumpProperty(ComWrapper<ICamIpcXmlPropPointer> propCom, string propertyName)
{
    // Check the key first: no "Property access error" notification for a missing one
    if (propCom.PropExists(propertyName))
        Console.WriteLine($"{propertyName} = {propCom.Str(propertyName)}");

    // Walk the direct children
    foreach (var childCom in propCom.Children())
    {
        using (childCom)
            Console.WriteLine($"{childCom.Name()} ({childCom.Caption()}): {childCom.ParamType()}");
    }
}

// operationCom: ComWrapper<ICamIpcTechOperation>
using var propCom = operationCom.InvokeAndWrap(op => op.XMLProp);
```

### ICamIpcXmlPropArray

No member takes a `TExecuteContext`.

| Member / Method | Helper (`XmlPropArrayHelper`) | Description |
|---|---|---|
| `GetInstanceId() → string` | `InstanceId()` | IPC instance identifier |
| `TopItem` | `TopItem()`, `SetTopItem(value)` | RW — index of the last item (count − 1) |
| `Itm[index]` | `Itm(index)` | R — get item by index. It is the default indexed property: `array[index]` in C# |
| `AddItem(item) → integer` | `AddItem(itemCom)` | Appends an item; returns the new index |
| `Insert(item, index)` | `Insert(itemCom, index)` | Inserts at `index`, shifting the following items |
| `Delete(index)` | `Delete(index)` | Removes item at `index` |
| `ExtractItem(index) → ICamIpcXmlPropPointer*` | `ExtractItem(index)` | Removes and returns item at `index` |
| `Clear()` | `Clear()` | Removes all items |
| `IndexOf(item) → integer` | `IndexOf(itemCom)` | Returns the index of an item, or −1 |
| `CreateNewItem(id) → ICamIpcXmlPropPointer*` | `CreateNewItem(id)` | Creates a new item of the type `id`, if items of this type are allowed in the array |

```csharp
// Iterate over an array property:
static void ListItems(ComWrapper<ICamIpcXmlPropPointer> propCom, string arrayName)
{
    using var arrCom = propCom.Arr(arrayName);
    var top = arrCom.TopItem();
    for (var i = 0; i <= top; i++)
    {
        using var itemCom = arrCom.Itm(i);
        Console.WriteLine(itemCom.Name());
    }
}
```

### ICamIpcXmlPropDescriptor

The descriptor of an XML type (an element of the type tree), from `ICamIpcXmlPropPointer.Descriptor`. The children
of the descriptor of an enumeration are its values. No member takes a `TExecuteContext`.

| Member | Helper (`XmlPropDescriptorHelper`) | Description |
|---|---|---|
| `GetInstanceId() → string` | `InstanceId()` | IPC instance identifier |
| `Owner`, `Sibling`, `Child` | `Owner()`, `Sibling()`, `Child()`, `Children()` | Tree navigation: nil (`IsNull` wrapper) for the root, the last element, no children. `Children()` returns the direct children (the values of an enumeration) — dispose every item |
| `Name` | `Name()` | Element name: for a value of an enumeration, the value the property takes |
| `Caption` | `Caption()` | Element caption as shown in ENCY |
| `DefaultValue` | `DefaultValue()` | Default value as text |
| `SimpleType` | `SimpleType()` | `TSTSimplePropType` of the element |
| `ParamType` | `ParamType()` | Type name of the element |
| `Attribute[name]` | `Attribute(name)` | Attribute of the element as written in its XML type; empty when it has no such attribute |
| `AttributeExists[name]` | `AttributeExists(name)` | Whether the element has the attribute |

```csharp
// List the values of an enumerated property
static void ListEnumValues(ComWrapper<ICamIpcXmlPropPointer> propCom)
{
    using var descriptorCom = propCom.Descriptor();
    foreach (var valueCom in descriptorCom.Children())
    {
        using (valueCom)
            Console.WriteLine($"{valueCom.Name()}: {valueCom.Caption()}");
    }
}
```
