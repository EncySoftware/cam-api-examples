# ENCY CAM API — Application Domain

This document covers the in-process (same-DLL) Application API used by extensions that run inside the ENCY CAM process.

> Over IPC (a separate process that talks to ENCY) the mirrors of these objects are described in
> [../ipc/application.md](../ipc/application.md).

---

## Table of Contents

1. [ICamApiApplication](#icamapiapplication)
2. [Application event handlers](#application-event-handlers)
3. [ICamApiApplicationSingleton — getting the app from a Global extension](#icamapiapplicationsingleton)
4. [Plugin hotkeys — global keyboard shortcuts](#plugin-hotkeys)
5. [Themes — the palette, the theme list, switching the theme](#themes)
6. [Mouse navigation presets — the buttons that rotate, move and zoom the view](#mouse-navigation-presets)
7. [Recent projects — the projects the Open menu lists](#recent-projects)
8. [ICamApiNotificationManager — notifications](#icamapinotificationmanager)
9. [ICamApiUserAccount / ICamApiLicenseInfo — account and license](#icamapiuseraccount--icamapilicenseinfo)
10. [ICamApiSmartHintManager — hints for the parameters of an extension](#icamapismarthintmanager)
11. [ICamApiPaths / ICamApiConstants — system paths and constants](#icamapipaths--icamapiconstants)
12. [ICamApiUtilityManager — utilities](#icamapiutilitymanager)
13. [TResultStatus / TResultStatusCode — error handling](#tresultstatus--tresultstatuscode)
14. [ICamApiEventHandler — event registration pattern](#icamapieventhandler)
15. [IListString, IListInteger, IDictionaryStringString — collections](#iliststring-ilistinteger-idictionarystringstring)
16. [ICAMAPIFilesInStreamStorage — file-in-stream storage](#icamapifilesinstreamstorage)
17. [TLogEventType / LogItem — logging](#tlogeventtype--logitem)
18. [ICamApiMacroManager](#icamapimacromanager)
19. [IExtensionManager — getting the extension manager](#iextensionmanager)
20. [Complete example: Utility entry point](#complete-example-utility-entry-point)

---

## ICamApiApplication

`ICamApiApplication` is the central object representing a running ENCY CAM instance. An extension receives it through the `CamApplication` property of the context of its entry point (`IExtensionUtilityContext` in `IExtensionUtility.Run`; the contexts of the other entry points are in [entry-points.md](entry-points.md) and [Extension Entry Points](../general/extension-entry-points.md)), or retrieves it from [`ICamApiApplicationSingleton`](#icamapiapplicationsingleton).

`CAMAPI.Application` also declares the role interfaces of several extension kinds — `IExtensionUtility`,
`IExtensionUtilityRunner`, `IExtensionMacroBuilder`, `IExtensionModelFormerItems`, `IExtensionMainTab` and their
contexts; they are described in [entry-points.md](entry-points.md#entry-points).

### Properties

| Property | Type | Access | Description |
|---|---|---|---|
| `MainForm` | `ICamApiApplicationMainForm*` | R | Main application window — see [ui.md](ui.md#icamapiapplicationmainform) |
| `ExecutablePath` | `string` | R | Path to the CAM executable |
| `LogFilePath` | `string` | R | Path to the current log file |
| `LanguageCode` | `integer` | R | Windows LCID of the selected UI language |
| `LanguageName` | `string` | R | Name of the selected UI language |
| `MainWorkMode` | `TMainWorkMode` | RW | Current work mode (Model / Machining / Simulating) — see [below](#tmainworkmode-enum) |
| `MachiningToolsManager` | `ICamApiMachiningToolsManager*` | R | Tool library manager |
| `MachinesLibrary` | `ICamApiMachinesLibrary*` | R | Machine library manager |
| `UtilityManager` | `ICamApiUtilityManager*` | R | Manager for registered utilities — see [below](#icamapiutilitymanager) |
| `MacroManager` | `ICamApiMacroManager*` | R | Macro system manager — see [below](#icamapimacromanager) |
| `PLMManager` | `IPLMManager*` | R | PLM integration manager |
| `AttributesManager` | `ICamApiCustomAttributesManager*` | R | Custom attributes manager |
| `UserTechOperationList` | `ICamApiUserTechOperationList*` | R | User operations available in the current technologist — see [project.md](project.md#icamapiusertechoperationinfo--icamapiusertechoperationlist) |
| `Started` | `boolean` | R | `true` once the instance is ready to work; `false` while opening a project or shutting down |
| `Theme` | `ICamApiTheme*` | R | Snapshot of the active UI theme/palette — see [Themes](#themes) |
| `HotkeyManager` | `ICamApiHotkeyManager*` | R | Manager for plugin-registered global keyboard shortcuts — see [Plugin hotkeys](#plugin-hotkeys). Available at application level so a global extension can register hotkeys during startup, before the main form exists |
| `Paths` | `ICamApiPaths*` | R | Standard folders used by ENCY — see [below](#icamapipaths--icamapiconstants) |
| `Constants` | `ICamApiConstants*` | R | Application constants — see [below](#icamapipaths--icamapiconstants) |
| `LastActionIdleSeconds` | `double` | R | Seconds since the last raw user input (mouse click / key / wheel) in ENCY's windows; `0` if there has been no input yet (e.g. a headless run). Native modal dialogs — message boxes, file pickers — are **not** tracked, so this keeps growing while one is open |
| `SmartHintManager` | `ICamApiSmartHintManager*` | R | Hints for the parameters of the extension's own operations. Available before the main window is created — see [below](#icamapismarthintmanager) |
| `MaterialRegistry` | `ICamApiMaterialRegistry*` | R | Catalogue of rendering materials that objects can be assigned by asset id |
| `UserAccount` | `ICamApiUserAccount*` | R | Account ENCY is signed in with — see [below](#icamapiuseraccount--icamapilicenseinfo) |
| `ComponentsFramework` | `ICamApiComponentsFramework*` | R | Component libraries and tool assemblies (advanced tools mode) |
| `IsFirstRun` | `boolean` | R | `true` when ENCY starts in the profile of the user for the first time. A new major version starts with a profile of its own, and resetting the settings empties the profile. Of several instances started together only the first one gets `true`. Under `/JOB_MODE` and in the console application the profile stays as it is, and the value is `false` |
| `PreviousVersion` | `string` | R | Version of the previous start of ENCY in the profile of the user, in the form of `Version`; empty when the profile does not know it. A different value does not mean an update: several versions may run in one profile in turn, so compare it with `Version` |
| `Version` | `string` | R | Full version of the installation ENCY runs from. A build without the manifest of the installation gives only the major version, as `ICamApiConstants.ExeVersion` does |
| `LicenseInfo` | `ICamApiLicenseInfo*` | R | License ENCY runs under — see [below](#icamapiuseraccount--icamapilicenseinfo) |

### Methods

| Method | Description |
|---|---|
| `GetActiveProject(out TResultStatus) → ICamApiProject*` | Returns the active project, or `null` if none is open |
| `GetExtensionManager(out TResultStatus) → IExtensionManager*` | Returns the extension manager — see [below](#iextensionmanager) |
| `OpenProjectFile(FileName, SnapName, AddToReOpen, out ResultStatus) → TCamApiOpenProjectResult` | Opens the file, or its snapshot, in place of the current project, as the user does; **Cancel** of the user is no error — see [Opening a project](#opening-a-project) |
| `OpenProject(FileName, AddToReOpen, out TResultStatus)` | **Deprecated** — use `OpenProjectFile`. Opens the file the same way, but **Cancel** of the user ends it with `rsError` |
| `SaveCurrentProject(FileName, out TResultStatus)` | Saves the active project; an empty string overwrites the current file, a path saves a copy |
| `ExportCurrentProject(TargetFileName, Overwrite, out TResultStatus)` | Exports the active project with all snapshots |
| `CreateNewProject(out TResultStatus)` | Closes the current project and creates a new empty one, in the tools mode of the current project |
| `CreateNewProjectInToolsMode(AdvancedTools, out TResultStatus)` | Same, in the given tools mode: `true` — advanced (tool assemblies), `false` — classic. `rsError` when the advanced mode is asked and the machine of the new project has no kit: the new project stays in the classic mode |
| `SetActiveProjectMachine(MachineInfo, out TResultStatus)` | Sets the machine of the active project |
| `OpenProjectFromPLM(PLMItemId, ConnectionId, out TResultStatus)` | Closes the current project without saving and opens one from a PLM system |
| `ImportToolsFromPLM(ExtensionTypeId, ItemIds, ConnectionId, OperationID, out ResultStatus) → IListString*` | Imports tools from a PLM system into the active project — see [Importing tools](#importing-tools) |
| `ImportToolsFromFile(FileNames, OperationID, out ResultStatus) → IListString*` | Imports tools from `.sc12tool` exchange files into the active project — see [Importing tools](#importing-tools) |
| `RegisterHandler(HandlerIdent, Handler, Events, out TResultStatus)` | Registers an event handler — see [Application event handlers](#application-event-handlers) |
| `UnregisterHandler(HandlerIdent, out TResultStatus)` | Removes an event handler |
| `AskCamAgent(message, interruptOnError, timeoutMs, out ret) → string` | Sends a free-text instruction to the CAM Agent of this application and **blocks** until it finishes, returning the agent's answer — see [below](#askcamagent) |
| `StartCamAgent(out ResultStatus) → integer` | Makes sure the CAM Agent of this application runs and returns the process ID of the agent — see [below](#startcamagent) |
| `GetThemes(out ResultStatus) → ICamApiThemeList*` | Themes the user can choose in the settings — see [Themes](#themes) |
| `SetTheme(ThemeIndex, out ResultStatus)` | Switches the theme the way the settings do — see [Themes](#themes) |
| `GetNotificationManager(out ResultStatus) → ICamApiNotificationManager*` | Notifications under the bell and the way to show one — see [below](#icamapinotificationmanager). One object for the application. `rsError` and `null` when ENCY fails to give the manager |
| `GetNewProjectUnits(out ResultStatus) → TSTSystemUnits` | System of units new projects are created in, the one the settings show |
| `SetNewProjectUnits(Units, out ResultStatus)` | Chooses the units of new projects the way the settings do — see [Units of new projects](#units-of-new-projects) |
| `GetMachineKitManager(out ResultStatus) → ICamApiMachineKitManager*` | Opens and creates standalone `.mKit` file sessions without changing the registered libraries or the project — see [machine-kit.md](machine-kit.md). Call the manager and its file sessions on the application thread. `rsError` and `null` when ENCY fails to give the manager |
| `GetMouseNavigationPresetManager(out ResultStatus) → ICamApiMouseNavigationPresetManager*` | Mouse navigation presets of the view and the active one — see [Mouse navigation presets](#mouse-navigation-presets). `rsError` and `null` when the application has no main window |
| `GetRecentProjectManager(out ResultStatus) → ICamApiRecentProjectManager*` | Recent projects as the Open menu lists them — see [Recent projects](#recent-projects). One object for the application. `rsError` and `null` when ENCY fails to give the manager |
| `GetRunningWorkManager(out ResultStatus) → ICamApiRunningWorkManager*` | Long works of ENCY: toolpath calculations, simulations, project saves, NC generations — see [running-works.md](running-works.md). One object for the application, the same as the singleton extension `"Extension.Helper.RunningWorks"` gives. `rsError` and `null` when ENCY fails to give the manager |
| `GetPrime(out ResultStatus) → IUnknown*` | The prime window that holds the tab of this application — see [GetPrime](#getprime) |
| `GetScadUi(out ResultStatus) → IScadApiUi*` | SCAD UI services for the application. Each call resolves the active project; drawing IDs must be reacquired after reload. Call synchronously on the application main thread |

### AskCamAgent

Sends a free-text instruction to the CAM Agent of this application and blocks until the
agent finishes. When no agent runs for the application, a windowless one is started, as
[`StartCamAgent`](#startcamagent) does. Generated macro code calls this for the
`mctAskCamAgent` step, but any plugin may use it.

| Parameter | Meaning |
|---|---|
| `message` | The instruction text |
| `interruptOnError` | `true` → a failed or unreachable agent sets `ret.Code = rsError`; `false` → the failure is swallowed and `ret.Code` stays `rsSuccess` |
| `timeoutMs` | Overall wait budget; `0` keeps the client default (10 minutes) |

Returns the agent's answer, or an empty string on failure (or when the answer itself is empty).

```csharp
// Helper: throws when ENCY reports rsError, i.e. only when interruptOnError is true
string answer = appCom.AskCamAgent("Create a roughing operation for the top face", interruptOnError: true);
```

> **This blocks the calling thread for as long as the agent works** — up to the 10-minute
> default. Do not call it on the UI thread without freezing the window
> ([`BeginFreeze`](ui.md#icamapiapplicationmainform)) or moving the call off-thread.

> With `interruptOnError: false` an unreachable agent is indistinguishable from an agent that
> answered with an empty string. Pass `true` when you need to tell those apart.

### StartCamAgent

`StartCamAgent(out ResultStatus) → integer` makes sure the CAM Agent of this application runs and
returns the process ID of the agent: the agent window paired with this application, otherwise a
windowless agent that ENCY starts and that keeps running until it exits. The agent answers over its
own IPC server on ports 8901–8999.

`rsError` and `0` when the CAM Agent is not installed, is older than its IPC server, or did not
start it.

```csharp
int agentProcessId = appCom.StartCamAgent();   // helper, throws on rsError
```

### Importing tools

`ImportToolsFromPLM` and `ImportToolsFromFile` put tools into the **active project** and return the
identifiers of the imported tools, in the order of the requested items. A tool that comes from an
origin already present in the project replaces that tool instead of being added next to it.

| Parameter | Meaning |
|---|---|
| `ExtensionTypeId` | (PLM) Identifier of the PLM extension that defines the PLM system. Required |
| `ItemIds` | (PLM) Identifiers of the tool assembly items in the PLM system; at least one. Repeated identifiers are imported once and reported in the log. The batch is downloaded in one session; the place of a replaced tool in the machine (identifier, number, magazine) is kept |
| `ConnectionId` | (PLM) Optional. A specific PLM connection, as returned by `IPLMManager.FindFirstConnectionByExtensionType` or `IPLMManager.GetConnectionsByExtensionType`. Empty — the only connection of the extension type; when several connections of that type are configured, an empty value results in an error listing them |
| `FileNames` | (File) Paths to the `.sc12tool` exchange files; at least one |
| `OperationID` | Optional. Operation the imported tool has to be set as the tool of; allowed for a single item / file only, as an operation has exactly one tool. (PLM) When the operation cannot use the tool, it still stays in the project tools and the reason goes to the log |

`rsError` when at least one item has not been imported; `Description` then holds a summary line and
a line per failed item. Items imported before the failure stay in the project.

```csharp
// Helpers throw on rsError and return the identifiers as IReadOnlyList<string>
IReadOnlyList<string> fromFiles = appCom.ImportToolsFromFile(new[] { @"C:\Tools\EndMill10.sc12tool" });
IReadOnlyList<string> fromPlm = appCom.ImportToolsFromPLM(plmExtensionTypeId, new[] { "item-1", "item-2" });
```

An identifier can be passed to `ICamApiApplicationMainForm.ShowToolWindow` to show the tool.

### Units of new projects

`SetNewProjectUnits` chooses the system of units for new projects the way the settings do: the
number of decimal digits takes the default of the system, and ENCY saves the choice for the next
start at once. The open project switches along only while it is a new project nobody has saved or
changed: its machine is reloaded in the new units, and the project stays new and unchanged, as if
created in them. A saved or changed project keeps its units, as with the settings: ENCY does not
convert an open project.

`rsError` only when the settings file could not be written: the units are switched for this run.

Helpers: `appCom.GetNewProjectUnits()` and `appCom.SetNewProjectUnits(units)` (`TSTSystemUnits` of
`STTypes`); both throw on `rsError`.

### Opening a project

`OpenProjectFile(FileName, SnapName, AddToReOpen, out ResultStatus) → TCamApiOpenProjectResult` opens
the file, or its snapshot, the way the user does. When the current project has unsaved changes, ENCY
asks whether to save them: **Yes** saves it and opens the file, **No** drops the changes and opens the
file, **Cancel** leaves the current project open. Cancel is no error: `ResultStatus` stays `rsSuccess`,
and the result is `oprCancelledByUser` — the user has not lost the work, and the extension must not go
on as if the file were open. In the console application, and in a `/JOB_MODE` run, nobody is asked: the
current project closes without saving.

| Parameter | Meaning |
|---|---|
| `FileName` | Path to the project file. The main window opens the other files of its Open command as well |
| `SnapName` | Snapshot of the project to open; empty opens the project itself |
| `AddToReOpen` | `true` adds the project to the list of recent projects, `false` leaves the list unchanged — in any session, also in a `/JOB_MODE` or console run |

`rsError`, with the reason in `Description`, when the project is not opened for another reason than
Cancel of the user: the file is not found or is not a project, a calculation runs, the main window of
the application is not ready yet, the project fails to load.

The helper `appCom.OpenProjectFile(fileName, snapName, addToReOpen)` returns the result and throws only
on `rsError`, so a `catch` gets the failures and never the Cancel of the user.

`OpenProject(FileName, AddToReOpen, out TResultStatus)` is deprecated: it opens the file the same way,
but Cancel ends it with `rsError`, told from a failure only by the text. Its helper
`appCom.OpenProject(fileName, addToReOpen)` is marked `[Obsolete]`.

To open a file as a template — a new project with the content of the file, which **Save** does not
write over the file — open it and call [`ICamApiProject.DetachFromFile`](project.md#icamapiproject):
the project forgets its file, `FilePath` becomes empty, and **Save** asks for a path in the projects
folder.

```csharp
using CAMAPI.Application;   // TCamApiOpenProjectResult

TCamApiOpenProjectResult result;
try
{
    result = appCom.OpenProjectFile(templateFile, "", addToReOpen: false);
}
catch (Exception e)
{
    // e.Message: why ENCY did not open the file
    return;
}
if (result == TCamApiOpenProjectResult.oprCancelledByUser)
    return;                       // the user kept the current project: nothing to report
using var projectCom = appCom.GetActiveProject();
projectCom.DetachFromFile();      // Save asks for a path now; the template file stays as it is
```

> See: [`Project/ExtensionOpenProjectAsTemplateNet`](../../Project/ExtensionOpenProjectAsTemplateNet/project/main/README.md) — a utility that opens a project as a template.

### TCamApiOpenProjectResult enum

How `OpenProjectFile` ended when its `ResultStatus` is `rsSuccess`:

```
oprOpened          = 0   // The project is open in place of the current project
oprCancelledByUser = 1   // The user pressed Cancel when ENCY asked whether to save the current project: the current project stays open
```

### GetPrime

The prime is the window of ENCY that holds the tab of this application next to the tabs of other
applications and the start page. The object `GetPrime` returns is `ICamIpcPrimeViewModel` of
`CAMIPC.PrimeViewModel` — see [../ipc/ui.md](../ipc/ui.md#icamipcprimeviewmodel) — one for the
application and its extensions. Its `ShowApplication` with the process id of this application shows
the tab of the application in place of the start page or of another tab;
`ICamApiHandlerApplicationMainFormIsVisibleChanged` and `ICamApiApplicationMainForm.GetVisible` tell
whether the tab is shown. The calls of the object wait for the answer of prime and are allowed on
any thread, the main thread of the application included.

`rsError` and `null` when the application runs without prime: started unparked, by a test runner, or
as a console application.

.NET extensions take it typed through `CamApiApplicationHelper` of **`CAMIPC.DotnetHelper`**:

```csharp
using CAMIPC.DotnetHelper;

using var primeCom = appCom.TryGetPrime(out var status);   // null, and rsError in status, without prime
if (primeCom != null)
    primeCom.ShowApplication(Environment.ProcessId);
// appCom.GetPrime() is the same, but throws without prime
```

### TMainWorkMode enum

```
mwmModel      = 0   // Working on the model
mwmMachining  = 1   // Calculating toolpaths. Geometry of the parts of other setups is hidden
mwmSimulating = 2   // Simulating. The geometry model is not shown, only the part
```

> The `TMainWorkMode` enum is declared in `CAMAPI.ApplicationMainForm` (it is also used by
> `ICamApiVisibilityManager` — see [ui.md](ui.md#icamapivisibilitymanager)).

- While the tab of an extension of the `main_tab` group is active, `MainWorkMode` is the mode of the
  last built-in tab, whose 3D view stays shown, and setting it makes the built-in tab of the mode
  active.
- Setting it fails while the main tab is being switched, for example from a synchronous handler of
  `ICamApiHandlerApplicationMainFormActiveMainTabChanged` or `ICamApiHandlerApplicationMainWorkModeChanged`.

### .NET helper usage

The `ApplicationHelper` static class (namespace `CAMAPI.DotnetHelper`) provides extension methods on `ComWrapper<ICamApiApplication>`. Every helper that wraps a call with a `TResultStatus` throws on `rsError`.

| Helper | Wraps |
|---|---|
| `MainForm()`, `ExecutablePath()`, `LogFilePath()`, `LanguageCode()`, `LanguageName()` | the properties of the same names |
| `MainWorkMode()` / `SetMainWorkMode(value)` | `MainWorkMode` |
| `MachiningToolsManager()`, `MachinesLibrary()`, `PLMManager()`, `AttributesManager()`, `MacroManager()`, `UserTechOperationList()`, `Paths()`, `Constants()`, `MaterialRegistry()`, `UserAccount()`, `LicenseInfo()` | the properties of the same names |
| `Theme()`, `HotkeyManager()` | `Theme`, `HotkeyManager`; return `null` in headless / kernel-only builds |
| `LastActionIdleSeconds()`, `IsFirstRun()`, `PreviousVersion()`, `Version()` | the properties of the same names |
| `GetActiveProject()`, `GetExtensionManager()`, `GetThemes()`, `GetNotificationManager()`, `GetMachineKitManager()`, `GetMouseNavigationPresetManager()`, `GetRecentProjectManager()`, `GetRunningWorkManager()` | the methods of the same names |
| `OpenProjectFile(fileName, snapName, addToReOpen)` | `OpenProjectFile`; returns `TCamApiOpenProjectResult`, `oprCancelledByUser` without throwing |
| `OpenProject(fileName, addToReOpen)` (`[Obsolete]`), `SaveCurrentProject(fileName)`, `ExportCurrentProject(targetFileName, overwrite)`, `CreateNewProject()`, `OpenProjectFromPLM(plmItemId, connectionId)`, `SetActiveProjectMachine(machineInfoCom)` | the methods of the same names |
| `ImportToolsFromPLM(extensionTypeId, itemIds, connectionId = "", operationID = "")`, `ImportToolsFromFile(fileNames, operationID = "")` | return `IReadOnlyList<string>` |
| `SetTheme(themeIndex)`, `GetNewProjectUnits()`, `SetNewProjectUnits(units)`, `AskCamAgent(message, interruptOnError, timeoutMs = 0)`, `StartCamAgent()` | the methods of the same names |
| `RegisterMainWorkModeChangedHandler`, `RegisterThemeChangedHandler`, `RegisterNotificationAddedHandler`, `UnregisterHandler(handlerIdent)` | see [Subscribing through helpers](#subscribing-through-helpers) |
| `ComponentsFramework()`, `CreateNewProjectInToolsMode(advancedTools)` | in `ToolAssembliesHelper` |
| `GetPrime()`, `TryGetPrime(out status)` | in `CamApiApplicationHelper` of `CAMIPC.DotnetHelper` |

`UtilityManager`, `SmartHintManager`, `Started` and `GetScadUi` have no helper — use `Invoke` / `InvokeAndWrap`.

```csharp
// Inside IExtensionUtility.Run:
using var appCom = ComWrapper.Create(context.CamApplication);

// Get active project (the wrapper IsNull when no project is open)
using var projectCom = appCom.GetActiveProject();

// Open a project; oprCancelledByUser when the user cancels the save question of the current project
var openResult = appCom.OpenProjectFile(@"C:\projects\part.encam", "", addToReOpen: false);

// Save in-place
appCom.SaveCurrentProject(string.Empty);

// Change work mode
appCom.SetMainWorkMode(TMainWorkMode.mwmMachining);

// Access sub-managers without a helper
using var utilMgrCom = appCom.InvokeAndWrap(app => app.UtilityManager);
bool started = appCom.Invoke(app => app.Started);

// Read the active UI theme (null in headless builds)
using var themeCom = appCom.Theme();
if (themeCom != null)
{
    bool dark = themeCom.IsDark();
}
```

---

## Application Event Handlers

Application handlers are registered via `ICamApiApplication.RegisterHandler`. Pass an empty `IListString` as `events`: the handler gets every event whose handler interface your object implements. The registration helpers of `ApplicationHelper` (see [below](#subscribing-through-helpers)) pass an empty list too. A list that is not empty keeps only the events whose names it lists; a GUID or an interface name matches no event, and the handler gets nothing.

Your handler class must also implement `ICamApiEventHandler` (which exposes `GetAsyncMode`). When `GetAsyncMode` returns `true` (default), the CAM application fires the event asynchronously and does not wait for your handler to finish.

### Handler interfaces

| Interface | Method | Fires when |
|---|---|---|
| `ICamApiHandlerApplicationAfterLoad` | `ApplicationAfterLoad(handlerIdent, application)` | The CAM application has finished loading |
| `ICamApiHandlerApplicationBeforeClose` | `ApplicationBeforeClose(handlerIdent, application)` | The CAM application is about to close — see [below](#applicationbeforeclose) |
| `ICamApiHandlerApplicationAfterClose` | `ApplicationAfterClose(handlerIdent)` | The CAM application has closed |
| `ICamApiHandlerApplicationNewProject` | `ApplicationNewProject(handlerIdent)` | A new (empty) project is about to be created |
| `ICamApiHandlerApplicationActiveProjectChanged` | `ApplicationActiveProjectChanged(handlerIdent, newProject)` | The project of this application instance is replaced: opened, created or closed — see [below](#applicationactiveprojectchanged) |
| `ICamApiHandlerApplicationBeforeLoadProject` | `ApplicationBeforeLoadProject(handlerIdent, project)` | A project file is about to be loaded |
| `ICamApiHandlerApplicationAfterLoadProject` | `ApplicationAfterLoadProject(handlerIdent, project)` | A project file has finished loading |
| `ICamApiHandlerApplicationBeforeSaveProject` | `ApplicationBeforeSaveProject(handlerIdent, project)` | The current project is about to be saved |
| `ICamApiHandlerApplicationAfterSaveProject` | `ApplicationAfterSaveProject(handlerIdent, project)` | Any project has been saved |
| `ICamApiHandlerApplicationUpdateStartProgress` | `ApplicationUpdateStartProgress(handlerIdent, progressStageCaption, progressStagePercent)` | Application startup progress has changed |
| `ICamApiHandlerApplicationUpdateProcessState` | `ApplicationUpdateProcessState(handlerIdent, processStageCaption, processStagePercent)` | A running process has updated its progress |
| `ICamApiHandlerApplicationMainWorkModeChanged` | `ApplicationMainWorkModeChanged(handlerIdent, mode)` | Right after `MainWorkMode` changed: the user switched the main tab or `MainWorkMode` was set. When the main tab is switched, it comes in the middle of the switch, so setting `MainWorkMode` from a synchronous handler fails |
| `ICamApiHandlerApplicationThemeChanged` | `ApplicationThemeChanged(handlerIdent, themeIndex)` | The theme changed — see [Themes](#setting-the-theme) |
| `ICamApiHandlerApplicationNotificationAdded` | `ApplicationNotificationAdded(handlerIdent, key)` | A notification came to the list under the bell — see [Notifications](#icamapinotificationmanager) |
| `ICamApiHandlerApplicationMainFormIsVisibleChanged` | `ApplicationMainFormIsVisibleChanged(handlerIdent, visible)` | `ICamApiApplicationMainForm.GetVisible` changed: the main window is shown or closed, or the tab of the instance in prime becomes current or goes to the background — see [ui.md](ui.md#main-form-event-handlers). `ICamApiApplication.RegisterHandler` takes it too: there it comes for the whole life of the application, even to a handler registered before the main window exists. A handler registered through both the application and the main form gets every change twice |

Handlers of other objects have the same shape but are registered through the `RegisterHandler` of
the object that raises them:

| Interface | Method | Register on | Fires when |
|---|---|---|---|
| `ICamApiHandlerProjectBeforeSave` | `ProjectBeforeSave(handlerIdent, project)` | `ICamApiProject` | That project is about to be saved |
| `ICamApiHandlerProjectAfterSave` | `ProjectAfterSave(handlerIdent, project)` | `ICamApiProject` | That project has been saved |
| `ICamApiHandlerProjectGeometryImported` | `ProjectGeometryImported(handlerIdent, project, files)` | `ICamApiProject` | Geometry files were imported into the project model, from the UI or through GeomImporter |
| `ICamApiHandlerProjectNCProgramGenerated` | `ProjectNCProgramGenerated(handlerIdent, project, results)` | `ICamApiProject` | An NC program of the project was generated |
| `ICamApiHandlerFeatureFinderUpdated` | `FeatureFinderUpdated(handlerIdent)` — see [feature-finder.md](feature-finder.md) | `ICamApiProject`, event key `"FeatureFinderUpdated"` | Recognition finished and the feature list was updated |
| `ICamApiHandlerTechOperationInitModelFormers` | `InitModelFormers(modelFormer)` | `ICamApiTechOperation` | An operation initialises the models of its job assignment |
| `ICamApiHandlerTechOperationLoadFromXmlProp` | `LoadFromXmlProp(xmlProp)` | `ICamApiTechOperation` | Operation properties were read from XML |
| `ICamApiHandlerTechOperationSaveToXmlProp` | `SaveToXmlProp(xmlProp)` | `ICamApiTechOperation` | Operation properties are being written to XML |
| `ICamApiHandlerTechOperationToolChanged` | `ToolChanged(handlerIdent, tool)` | `ICamApiTechOperation` | The operation's tool was replaced |
| `ICamApiHandlerTechOperationToolpathCalculated` | `ToolpathCalculated(handlerIdent, operation)` | `ICamApiTechOperation` | The operation's **body** toolpath was just (re)computed |
| `ICamApiHandlerApplicationMainForm…` | see [ui.md](ui.md#main-form-event-handlers) | `ICamApiApplicationMainForm` | Main-window events (visibility, minimize, cloud buttons, UI info, active main tab) |
| `ICamApiHandlerProgressIndicator` | see [ui.md](ui.md#icamapiprogressindicator) | `ICamApiProgressIndicator` | Progress indicator shown/hidden/advanced/broken |

The technologist, the machines library, the simulator, the geometry model and the simulation scene
have their own `RegisterHandler` as well; their handlers are described in the domain pages.

> `ToolpathCalculated` fires only on a real body recompute. It does **not** fire for
> link/approach recomputes, nor when the toolpath reset lock
> ([`ICamApiTechnologist.ResetToolpathLocked`](project.md#icamapitechnologist), application-wide)
> keeps a frozen toolpath.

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
  own project. Use [`ApplicationMainFormIsVisibleChanged`](ui.md#main-form-event-handlers) for that.

#### Calling thread

- A handler whose `ICamApiEventHandler.GetAsyncMode` returns `false` for this interface is called
  synchronously on the thread that changes the project; when the user does it, that is the main
  thread. The application waits for the handler.
- If `GetAsyncMode` returns `true` (the default), the handler is called in a background task, and
  the application does not wait for it. By the time it is called, the old project may already be
  released, and the active project may already be a different one again. So do not rely on the
  project object passed to such a call.

### ApplicationBeforeClose

- Comes once. When the main window closes, it comes before the window frees anything: the active
  project, the main viewport and the visual objects in its scene are still alive, so release them
  here.
- Not raised when the closing is cancelled.
- Without the main window closing (the console application, an exit before the window is shown) it
  comes when the application ends, and there may be no main viewport.
- Handle it synchronously (`GetAsyncMode` returns `false`): an asynchronous handler runs on another
  thread while the window goes on closing.

### Registration example

```csharp
// Handler class must implement ICamApiEventHandler and one or more handler interfaces:
public class MyHandler : ICamApiEventHandler, ICamApiHandlerApplicationAfterLoadProject
{
    private volatile bool _stopped;

    public void Stop() => _stopped = true;

    // ICamApiEventHandler
    public bool GetAsyncMode(string interfaceUid) => false; // synchronous

    // ICamApiHandlerApplicationAfterLoadProject
    public void ApplicationAfterLoadProject(string handlerIdent, ICamApiProject project)
    {
        if (_stopped)
            return;

        using var projectCom = ComWrapper.Create(project);
        // react to project load through projectCom
    }
}

// Registration (e.g. inside IExtensionGlobal.OnSCInitializing).
// Keep the handler object referenced (e.g. in a field) while it is registered.
using var appCom = SystemExtensionFactory.GetApplication();
_handler = new MyHandler();
var events = new ListString();   // empty: every event MyHandler implements
appCom.Invoke(app =>
{
    app.RegisterHandler("my-handler-id", _handler, events, out var status);
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
});

// Later — in ApplicationBeforeClose or OnSCFinalizing:
_handler.Stop();
using var closingAppCom = SystemExtensionFactory.GetApplication();
closingAppCom.UnregisterHandler("my-handler-id");   // helper, throws on rsError
```

> **Unregister before the application closes.** `ApplicationBeforeClose` does **not** remove your
> handler — further events can still arrive after it, and by then the host may already be
> destroying the objects they carry. Call `UnregisterHandler` there and gate every handler method
> on a "stopped" flag. The arguments themselves follow the ordinary rule: wrap them, `using` them
> for the duration of the call, never keep one in a field. See
> [com-lifetime.md — Event-Handler Arguments](../general/com-lifetime.md#event-handler-arguments).

### Subscribing through helpers

For three application events `ApplicationHelper` builds the handler object for you from a delegate.
Each method returns that handler object — keep a reference to it while subscribed — and throws on
`rsError`; `UnregisterHandler(handlerIdent)` removes it.

| Helper on `ComWrapper<ICamApiApplication>` | Event | By default (`async = false`) |
|---|---|---|
| `RegisterMainWorkModeChangedHandler(handlerIdent, Action<TMainWorkMode> onChanged, async = false)` | `ICamApiHandlerApplicationMainWorkModeChanged` | Runs synchronously on the thread that changed the mode, so the modes come in the order they were set. With `async = true` it runs on a background thread, where two quick changes may come in the opposite order |
| `RegisterThemeChangedHandler(handlerIdent, Action<int> onChanged, async = false)` | `ICamApiHandlerApplicationThemeChanged` | Runs synchronously on the main thread of ENCY; the callback gets the index of the new theme |
| `RegisterNotificationAddedHandler(handlerIdent, Action<int> onAdded, async = false)` | `ICamApiHandlerApplicationNotificationAdded` | Runs on the main thread of ENCY when it is free; the callback gets the key of the notification |

```csharp
_modeHandler = appCom.RegisterMainWorkModeChangedHandler("my-mode-watch", mode =>
{
    // do not set MainWorkMode from here: the switch is still in progress
});
// ...
appCom.UnregisterHandler("my-mode-watch");
```

---

## ICamApiApplicationSingleton

Used to obtain the `ICamApiApplication` instance from within a **Global extension** (`IExtensionGlobal`), which does not receive the application via context.

```
ICamApiApplicationSingleton
  GetApplication(out TResultStatus) → ICamApiApplication*
  GetCurrentOperation(out TResultStatus) → ICamApiTechOperation*    // current active operation
```

The singleton is the singleton extension `Extension.Global.Singletons.Application`; take it through the extension manager with `SystemExtensionFactory.GetSingletonExtension<T>`:

```csharp
// In a Global extension entry point:
public TResultStatus OnSCInitializing()
{
    TResultStatus resultStatus = default;
    try
    {
        using var singletonCom = SystemExtensionFactory.GetSingletonExtension<ICamApiApplicationSingleton>(
            "Extension.Global.Singletons.Application");
        using var operationCom = singletonCom.InvokeAndWrap(s => (s.GetCurrentOperation(out var status), status));
        // ...
    }
    catch (Exception e)
    {
        resultStatus.Code = TResultStatusCode.rsError;
        resultStatus.Description = e.Message;
    }
    return resultStatus;
}
```

> See: [`ExtensionGlobal\ExtensionGlobalNet\project\main\ExtensionGlobal.cs`](../../ExtensionGlobal/ExtensionGlobalNet/project/main/ExtensionGlobal.cs)

**Shortcut helper:** `SystemExtensionFactory.GetApplication()` wraps the singleton lookup — call it from `OnSCInitializing` (where no context is provided) to reach the application in one line:

```csharp
using var appCom = SystemExtensionFactory.GetApplication();   // throws on error
```

---

## Plugin hotkeys

Plugins can register **global keyboard shortcuts** through `ICamApiHotkeyManager`, reached from `application.HotkeyManager` (or `mainForm.HotkeyManager`). Because it lives at the application level, a **Global extension** can register hotkeys during startup — before the main form exists.

Plugin hotkeys are dispatched after the viewport but before classic menu/action shortcuts, and only while the main window is active and focus is not in a text editor. The host's own native shortcuts are pre-registered as **reserved** entries, so `FindByShortcut` reports a conflict against them (they cannot be removed).

### Interfaces

| Interface | Purpose |
|---|---|
| `ICamApiHotkeyManager` | `CreateHotkey(Shortcut)`, `AddShortcut(Hotkey, out ResultStatus)`, `RemoveShortcut(Shortcut, out ResultStatus)`, `FindByShortcut(Shortcut)`, `Count` (plugin plus reserved native), `Hotkey[Index]` |
| `ICamApiHotkey` | One shortcut binding — `Shortcut` (R, identity, Delphi text form such as `"Ctrl+Shift+K"`), `Caption` (RW), `Enabled` (RW; `false` keeps the binding but does not dispatch it), `OnExecute` (RW), `IsReserved` (R) |
| `ICamApiHotkeyOnExecute` | `Execute(Application)` — callback fired on the UI thread when the shortcut is pressed; `Application` is the CAM application, QueryInterface it to `ICamApiApplication` |

The `Shortcut` is fixed at creation (it identifies the binding); to re-bind, create a new hotkey carrying the same handler and replace the old one.

### .NET helpers

`HotkeyManagerHelper` — `CreateHotkey`, `AddShortcut` (throws if the shortcut is taken), `RemoveShortcut` (throws for a reserved one), `FindByShortcut` (the wrapper `IsNull` when the shortcut is free), `Count`, `GetHotkey`, `EnumerateShortcuts`.
`HotkeyHelper` — `Shortcut`, `GetCaption`/`SetCaption`, `GetEnabled`/`SetEnabled`, `SetOnExecute`, `IsReserved`.

Instead of implementing `ICamApiHotkeyOnExecute` by hand, wrap a delegate with the `HotkeyOnExecute` adapter — it casts the raw application pointer to `ICamApiApplication` for you.

```csharp
using var appCom = SystemExtensionFactory.GetApplication();
using var managerCom = appCom.HotkeyManager();   // null in headless / kernel-only builds
if (managerCom == null)
    return;

// Refuse to clobber an existing (plugin or reserved native) binding
using (var existing = managerCom.FindByShortcut("Ctrl+Shift+K"))
{
    if (!existing.IsNull)
        return;
}

var handler = new HotkeyOnExecute(app =>
{
    // fires on the UI thread; 'app' is a ComWrapper<ICamApiApplication>
    using var projectCom = app.GetActiveProject();
    // ... do work
});

using var hotkeyCom = managerCom.CreateHotkey("Ctrl+Shift+K");
hotkeyCom.SetCaption("My plugin action");
hotkeyCom.SetOnExecute(handler);
managerCom.AddShortcut(hotkeyCom);
```

> `HotkeyManager()` returns `ComWrapper<ICamApiHotkeyManager>?` — it is `null` in headless / kernel-only builds where no GUI hotkey registry exists. Always null-check.

---

## Themes

`ICamApiApplication.Theme` is a read-only snapshot of the **active** theme; `GetThemes` lists the
themes the user can choose in the settings, and `SetTheme` switches the theme the way the settings
do. How to apply the palette to your own window is in
[Theming plugin windows](../general/theming-plugin-windows.md); [ui.md](ui.md#icamapitheme) shows
reading it.

### ICamApiTheme

Obtained via `appCom.Theme()` — `ComWrapper<ICamApiTheme>?`, `null` in headless / kernel-only builds
where the theme factory was not registered. Helpers: `ThemeHelper`.

| Member | Helper | Description |
|---|---|---|
| `Name` | `Name()` | Theme variant name (e.g. `"White"`, `"Outer_Space"`); `"Unknown"` if the host has a theme index this SDK version does not know |
| `Kind` | `Kind()` | UI engine family — `TCamApiThemeKind` |
| `IsDark` | `IsDark()` | `true` for a dark background palette. Cannot be derived from `Kind` alone: one kind may have both dark and light variants |
| `GetColor(ColorKind)` | `GetColor(colorKind)` | Palette colour as a Delphi `TColor` integer, `$00BBGGRR` (**BGR**, low byte = red) |
| `Index` | `Index()` | Index of the theme in the list `GetThemes` gives, the value `SetTheme` takes |

### ICamApiThemeList / ICamApiThemeInfo

`appCom.GetThemes()` returns the themes in the order of their indexes.

| Interface | Member | Helper | Description |
|---|---|---|---|
| `ICamApiThemeList` | `Count` | `Count()` | Number of themes |
| | `Item[Index]` → `ICamApiThemeInfo*` | `Item(index)` | Theme by its index from 0, the same as `ICamApiThemeInfo.Index` |
| | — | `EnumerateThemes()` | Iterates all themes; each item is disposed by the enumerator after the loop body — do not dispose it yourself |
| `ICamApiThemeInfo` | `Index` | `Index()` | The value `SetTheme` takes and `ICamApiTheme.Index` gives |
| | `Name` | `Name()` | The name `ICamApiTheme.Name` gives while the theme is active (e.g. `"Outer_Space"`, `"Studio_White"`) |
| | `Caption` | `Caption()` | Name of the theme in the language of the application, as the settings show it |
| | `IsDark` | `IsDark()` | `true` if the theme uses a dark background palette |

### Setting the theme

`SetTheme(ThemeIndex, out ResultStatus)` switches the theme the way the settings do: ENCY repaints
its windows at once and keeps the theme for the next start; prime repaints its window, the start
page and the other ENCY applications. Setting the active theme leaves it as it is, without the
event. `rsError`, and nothing changes, when `GetThemes` has no theme with this index or the
application has no main window.

`ICamApiHandlerApplicationThemeChanged.ApplicationThemeChanged(HandlerIdent, ThemeIndex)` comes when
the user chose another theme in the settings, an extension called `SetTheme`, or another ENCY
application of the same prime changed it. It comes after the windows of this application are
repainted, so `Theme` already gives the palette of the new theme.

```csharp
using var themesCom = appCom.GetThemes();
foreach (var themeInfoCom in themesCom.EnumerateThemes())
{
    if (themeInfoCom.IsDark())
    {
        appCom.SetTheme(themeInfoCom.Index());   // throws on rsError
        break;
    }
}

// Re-read the palette whenever the theme changes; keep the returned handler object referenced.
// The callback outlives appCom, so it takes the application anew.
_themeHandler = appCom.RegisterThemeChangedHandler("my-theme-watch", themeIndex =>
{
    using var currentAppCom = SystemExtensionFactory.GetApplication();
    using var themeCom = currentAppCom.Theme();
    // ... apply themeCom.GetColor(...) to your window
});
```

> See: [`UI/ExtensionMainTabNet`](../../UI/ExtensionMainTabNet/project/main/README.md) — a main tab page that follows the theme through `RegisterThemeChangedHandler`.

### TCamApiThemeKind

The identifiers are opaque; the meaning is in the description and is orthogonal to brightness (see `IsDark`).

| Value | Description |
|---|---|
| `tkTheme1` (0) | Classic look |
| `tkTheme2` (1) | Quarter look |
| `tkTheme3` (2) | Modern look |

### TCamApiColorKind

Every slot is a 32-bit `$00BBGGRR` value (Delphi `TColor`).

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
| `ckColorToggleOn` (25) | Track of a switched on toggle |
| `ckColorToggleOff` (26) | Track of a switched off toggle |
| `ckColorToggleThumbOff` (27) | Knob of a switched off toggle |
| `ckColorToggleThumbOn` (28) | Knob of a switched on toggle |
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

---

## Mouse navigation presets

The presets of mouse navigation the settings offer — which mouse buttons and keys select, rotate, move
and zoom the 3D view — and the active one. The manager comes from
`appCom.GetMouseNavigationPresetManager()`, which throws (`rsError` from the raw call) when the
application has no main window. Helpers: `MouseNavigationPresetManagerHelper`,
`MouseNavigationPresetListHelper`, `MouseNavigationPresetInfoHelper`,
`MouseNavigationBindingListHelper`, `MouseNavigationBindingHelper`. There is no IPC mirror.

### ICamApiMouseNavigationPresetManager

| Method | Helper | Description |
|---|---|---|
| `GetPresets(out ResultStatus) → ICamApiMouseNavigationPresetList*` | `GetPresets()` | Presets the user can choose in the settings, in the order of their indexes |
| `GetActivePreset(out ResultStatus) → integer` | `GetActivePreset()` | Index of the preset whose buttons the view takes, as the settings show it: the one chosen with OK of the settings or by `SetActivePreset` while the view has its buttons, otherwise the first preset with the buttons of the view (after Apply of the settings without OK). When no preset has the buttons of the view (Custom is being edited in the settings), Custom, though its bindings then differ from the view |
| `SetActivePreset(Index, out ResultStatus)` | `SetActivePreset(index)` (throws) / `TrySetActivePreset(index, out status)` | Chooses the preset the way OK of the settings does: the view takes its buttons at once, and ENCY keeps the choice for the next start. `rsError`, and nothing changes, when `GetPresets` has no preset with this index |

### ICamApiMouseNavigationPresetList / ICamApiMouseNavigationPresetInfo

| Interface | Member | Helper | Description |
|---|---|---|---|
| `ICamApiMouseNavigationPresetList` | `Count` | `Count()` | Number of presets |
| | `Item[Index]` → `ICamApiMouseNavigationPresetInfo*` | `Item(index)` | Preset by its index from 0, the same as `ICamApiMouseNavigationPresetInfo.Index` |
| | — | `EnumeratePresets()` | Iterates all presets; each item is disposed by the enumerator after the loop body — do not dispose it yourself |
| `ICamApiMouseNavigationPresetInfo` | `Index` | `Index()` | The value `SetActivePreset` takes |
| | `Name` | `Name()` | Name that does not depend on the language: `"Default"`, `"Alibre"`, `"Rhinoceros"`, `"SolidWorks"`, `"SpaceClaim"`, `"WorkNC"`, `"Custom"`, `"Fusion"`, `"NX"`, `"Mastercam"`, `"Inventor"` |
| | `Caption` | `Caption()` | Name of the preset in the language of the application, as the settings show it |
| | `InvertedMouseWheel` | `InvertedMouseWheel()` | The preset turns the direction of the mouse wheel zoom |
| | `Bindings` → `ICamApiMouseNavigationBindingList*` | `Bindings()` | Mouse buttons and keys of the preset. Custom has the ones the user set in the settings |

### ICamApiMouseNavigationBindingList / ICamApiMouseNavigationBinding

A binding is the mouse buttons and keys that start one action on the view. A binding without a mouse
button takes any of them. The mouse wheel always zooms and is not listed.

| Interface | Member | Helper | Description |
|---|---|---|---|
| `ICamApiMouseNavigationBindingList` | `Count` | `Count()` | Number of bindings |
| | `Item[Index]` → `ICamApiMouseNavigationBinding*` | `Item(index)` | Binding by its index from 0 |
| | — | `EnumerateBindings()` | Iterates all bindings; each item is disposed by the enumerator after the loop body — do not dispose it yourself |
| `ICamApiMouseNavigationBinding` | `Action` | `Action()` | `TCamApiMouseNavigationAction` the binding starts |
| | `LeftButton` / `MiddleButton` / `RightButton` | `LeftButton()` / `MiddleButton()` / `RightButton()` | The button is held; `MiddleButton` is the middle button or the wheel |
| | `Shift` / `Ctrl` / `Alt` | `Shift()` / `Ctrl()` / `Alt()` | The key is held |
| | `Key` | `Key()` | Letter key that is held, such as `"X"`; empty when the binding takes no letter key |
| | `WhileRotating` | `WhileRotating()` | The binding works only while the view is being rotated: holding the key turns the rotation around an axis |

### TCamApiMouseNavigationAction

| Value | Action on the view |
|---|---|
| `mnaSelect` (0) | Select objects |
| `mnaRotate` (1) | Rotate the view freely |
| `mnaRotateAroundX` (2) | Rotate the view around the X axis of the model |
| `mnaRotateAroundY` (3) | Rotate the view around the Y axis of the model |
| `mnaRotateAroundZ` (4) | Rotate the view around the Z axis of the model |
| `mnaRotateAroundScreenX` (5) | Rotate the view around the horizontal axis of the screen |
| `mnaRotateAroundScreenY` (6) | Rotate the view around the vertical axis of the screen |
| `mnaRotateAroundScreenZ` (7) | Rotate the view around the axis looking out of the screen |
| `mnaPan` (8) | Move the view |
| `mnaZoom` (9) | Zoom the view by dragging the mouse |
| `mnaZoomWindow` (10) | Zoom to the rectangle drawn by the mouse |

```csharp
using var navigationCom = appCom.GetMouseNavigationPresetManager();   // throws without a main window
int activeIndex = navigationCom.GetActivePreset();

using var presetsCom = navigationCom.GetPresets();
foreach (var presetCom in presetsCom.EnumeratePresets())
{
    if (presetCom.Name() != "SolidWorks")
        continue;

    using var bindingsCom = presetCom.Bindings();
    foreach (var bindingCom in bindingsCom.EnumerateBindings())
        Console.WriteLine($"{bindingCom.Action()}: right button {bindingCom.RightButton()}, key '{bindingCom.Key()}'");

    if (presetCom.Index() != activeIndex)
        navigationCom.SetActivePreset(presetCom.Index());   // throws on rsError
    break;
}
```

---

## Recent projects

The recent projects as the Open menu of ENCY lists them, the latest first. The manager is one object
for the application: `appCom.GetRecentProjectManager()`, which throws (`rsError` from the raw call)
when ENCY fails to give the manager. Helpers: `RecentProjectManagerHelper`,
`RecentProjectListHelper`, `RecentProjectInfoHelper`. Over IPC the mirrors are described in
[../ipc/application.md](../ipc/application.md#recent-projects).

### ICamApiRecentProjectManager

| Method | Helper | Description |
|---|---|---|
| `GetProjects(out ResultStatus) → ICamApiRecentProjectList*` | `GetProjects()` | Recent projects as the Open menu lists them, the latest first: projects whose file is gone and projects of PLM are left out. Every call takes a new snapshot. `ICamApiApplication.OpenProjectFile` with `AddToReOpen` puts the project it opens on top |

### ICamApiRecentProjectList / ICamApiRecentProjectInfo

| Interface | Member | Helper | Description |
|---|---|---|---|
| `ICamApiRecentProjectList` | `Count` | `Count()` | Number of projects |
| | `Item[Index]` → `ICamApiRecentProjectInfo*` | `Item(index)` | Project by its index from 0, the latest first; `null` (an `IsNull` wrapper) for an index outside the list |
| | — | `EnumerateProjects()` | Iterates the projects, the latest first; each item is disposed by the enumerator after the loop body — do not dispose it yourself |
| `ICamApiRecentProjectInfo` | `FileName` | `FileName()` | File the Open menu opens for the project, the value `ICamApiApplication.OpenProjectFile` takes. For a project of an external source it is its copy in the temporary folder, or the file on the source when the copy is gone |
| | `ProjectId` | `ProjectId()` | Identifier of the project, the same as `ICamApiProject.Id` ([project.md](project.md#icamapiproject)); empty when the list does not keep it |
| | `Location` | `Location()` | Where the project lies — `TCamApiRecentProjectLocation` |
| | `SourceFileName` | `SourceFileName()` | File the project comes from, as the Open menu shows it, the same as `ICamApiProject.FilePath` of the opened project: the file on the external source for `rplExternalSource`, the same as `FileName` otherwise |

### TCamApiRecentProjectLocation

| Value | Where the project lies |
|---|---|
| `rplLocal` (0) | A file on a disk of the computer |
| `rplExternalSource` (1) | A file on an external source (network path, removable drive, cloud folder such as OneDrive or Dropbox): ENCY works with its copy in the temporary folder and saves it back to the source |
| `rplCloud` (2) | A project of the cloud storage of ENCY: ENCY works with its copy in the temporary folder |

```csharp
using var recentCom = appCom.GetRecentProjectManager();   // throws on rsError
string latestFile = "";
using (var projectsCom = recentCom.GetProjects())          // a new snapshot each call, the latest first
{
    foreach (var projectCom in projectsCom.EnumerateProjects())
        Console.WriteLine($"{projectCom.SourceFileName()} ({projectCom.Location()})");

    using var latestCom = projectsCom.Item(0);             // IsNull when the list is empty
    if (!latestCom.IsNull)
        latestFile = latestCom.FileName();                 // FileName, not SourceFileName, is what OpenProjectFile takes
}

if (latestFile != "")
    appCom.OpenProjectFile(latestFile, "", addToReOpen: true);   // puts the project on top of the list
```

---

## ICamApiNotificationManager

The notifications of ENCY as the list under the bell shows them: everything that came through the
log as a notification since the start, except the notifications the user has cleared. The console
application keeps its notifications too. One object for the application:
`appCom.GetNotificationManager()`. Helpers: `NotificationManagerHelper`, `NotificationListHelper`,
`NotificationHelper`.

| Method | Helper | Description |
|---|---|---|
| `GetList(out ResultStatus) → ICamApiNotificationList*` | `GetList()` | The notifications at the moment of the call, in the order of their keys. Every call takes a new snapshot. `rsError` and `null` when the snapshot could not be made |
| `GetByKey(Key, out ResultStatus) → ICamApiNotification*` | `GetByKey(key)` (throws) / `TryGetByKey(key, out status)` (returns `null`) | The notification with the key, as it is now. `rsError` when there is no such notification: the key is unknown, the user has cleared it, or it came again and has a new key |
| `Add(EventType, Header, Body, Centered, out ResultStatus) → integer` | `Add(eventType, header, body, centered = false)` | Shows a notification and returns its key — see below |
| `PopupsEnabled` (property, read and write) | `PopupsEnabled()` / `SetPopupsEnabled(value)` | New notifications pop up — see [Turning popups off](#turning-popups-off) |

**`Add`** shows a notification to the user as ENCY shows its own: a card in the corner of the 3D view
(`Centered = false`) or in the middle of it until the user presses a mouse button
(`Centered = true`), unless [`PopupsEnabled`](#turning-popups-off) is `false`, and an item of the list
under the bell; the log gets it too.

- A notification with the same header and body as one in the list adds no item: it raises its
  `Count` and gets a new key.
- Header and body take the markup of the notifications: `<b>`, `<i>`, `<size=12>`, `<size=+2>`,
  `<color=#FF8000>` or `<color=red>`; a line feed starts a paragraph.
- `leDebug` and `leVerbose` are shown as debug notifications.
- `rsError`, and nothing is shown, when `EventType` is outside `TLogEventType` or both the header
  and the body are empty. `rsError` also when ENCY does not keep notifications: the log gets the
  notification, the list does not.

| Interface | Member | Helper | Description |
|---|---|---|---|
| `ICamApiNotificationList` | `Count` | `Count()` | Number of notifications |
| | `GetItem(Index, out ResultStatus)` → `ICamApiNotification*` | `GetItem(index)` (throws) / `TryGetItem(index, out status)` | Notification by its index from 0, in the order of keys |
| | — | `EnumerateNotifications()` | Iterates all notifications; each item is disposed by the enumerator — do not dispose it yourself |
| `ICamApiNotification` | `Key` | `Key()` | Every notification gets a key greater than the keys before it, a repeated one too: the notifications that came after an action have keys greater than the greatest key before it |
| | `EventType` | `EventType()` | Kind of the notification — `TLogEventType` |
| | `Header` / `Body` | `Header()` / `Body()` | As given, with the markup |
| | `HeaderText` / `BodyText` | `HeaderText()` / `BodyText()` | Without markup, paragraphs separated by a line feed |
| | `Count` | `Count()` | How many times the notification with the same header and body has come |
| | `Centered` | `Centered()` | Shown in the middle of the 3D view, not as a card |

`ICamApiHandlerApplicationNotificationAdded` tells about every new notification — from ENCY itself,
from `IExtensionLogger.Notify` or from `Add`; a notification that came again comes again, with its new
key. It comes on the main thread of ENCY when it is free, never in the middle of the code that showed
the notification: an extension that calls `Add` on the main thread gets it after its own code returns,
or while it processes messages. By then the user may have cleared the notification, or it may have
come again with another key.

```csharp
using var notificationsCom = appCom.GetNotificationManager();
int key = notificationsCom.Add(TLogEventType.leSuccess, "<b>Export finished</b>", "12 files written");

using var listCom = notificationsCom.GetList();
foreach (var notificationCom in listCom.EnumerateNotifications())
    Console.WriteLine($"{notificationCom.Key()}: {notificationCom.HeaderText()} x{notificationCom.Count()}");

// Keep the returned handler object referenced while subscribed.
// The callback outlives the wrappers above, so it takes the manager anew.
_notificationHandler = appCom.RegisterNotificationAddedHandler("my-bell-watch", newKey =>
{
    using var currentAppCom = SystemExtensionFactory.GetApplication();
    using var managerCom = currentAppCom.GetNotificationManager();
    using var addedCom = managerCom.TryGetByKey(newKey, out var status);
    // null when the user has cleared it or it came again with another key
});
```

### Turning popups off

`PopupsEnabled` decides whether new notifications pop up — as a card in the corner of the 3D view or in
the middle of it. It is `true` by default, and ENCY does not keep it between starts. While it is `false`:

- every new notification — ENCY's own, from `IExtensionLogger.Notify` or from `Add`, a card or a centered
  one — goes only to the list under the bell: the user finds it there, and the bell counts it;
- the notifications that were waiting to pop up when it became `false` (for example during a
  calculation) do not pop up later, also after it becomes `true` again;
- a card already on the screen stays.

The flag is one for the whole ENCY, without a counter: whoever sets it last wins. An extension that
turns popups off for the time of its own window — a tour, a lesson — turns them on again when the window
closes, also when it fails; a change another extension makes meanwhile is overwritten.

```csharp
using var managerCom = appCom.GetNotificationManager();
managerCom.SetPopupsEnabled(false);
try
{
    // ... the window of the tour is open ...
}
finally
{
    managerCom.SetPopupsEnabled(true);
}
```

> See: [`UI/ExtensionUtilityNotifyNet`](../../UI/ExtensionUtilityNotifyNet/project/main/README.md) — a utility whose window has the check box **New notifications pop up**.

---

## ICamApiUserAccount / ICamApiLicenseInfo

### ICamApiUserAccount

The account ENCY is signed in with: `appCom.UserAccount()`. Helpers: `UserAccountHelper`.

| Member | Helper | Description |
|---|---|---|
| `Login` | `Login()` | Login of the account. Empty when ENCY is not signed in to an account — a hardware key, a network license or a license file do not mean that there is no sign-in — and while the server has not confirmed the sign-in, for example offline. Reading it waits for the account up to 15 seconds, on the main thread too, and raises an error when the account does not answer. ENCY gives the same login for 10 seconds without asking the account again |
| `ServerUrl` | `ServerUrl()` | Address of the server the account belongs to |
| `GetAccessToken(Renew, out ResultStatus) → string` | `GetAccessToken(renew = false)` (throws) / `TryGetAccessToken(renew, out status)` | Access token of the account, the one ENCY sends with its own requests; it carries all the rights of the account. See below |
| — | `DisplayName()` | Helper only: the `name` claim of the access token, to greet the user. Empty when not signed in, the token carries no name, or the token could not be fetched. Gets the token first, so it may block for up to 15 seconds |

`GetAccessToken`:

- ENCY gives the token it already has until a few minutes before it expires.
- The call waits for the server up to 15 seconds: made on the main thread, it holds the interface of
  ENCY that long. A failed call is answered with the same error for 10 seconds without asking the
  server again.
- `Renew = true` asks the server for a new token, for example after the server refused the previous
  one. A token received less than 10 seconds ago is given again without asking the server. When the
  server does not give a new token, ENCY keeps the previous one.
- `rsError` when ENCY is not signed in to an account, the server refused the sign-in or did not
  answer within 15 seconds.

### ICamApiLicenseInfo

The license ENCY runs under, as extensions see it — for example to show its edition and term or to
check whose license it is: `appCom.LicenseInfo()`. It does not give the license file, the hardware
key or the account. Every property reads the current license when it is asked, so a value is fresh
even after the server has answered — there is no need to get `LicenseInfo` anew. Helpers:
`LicenseInfoHelper` (same names).

**The values do not tell whether the license still works.** When it expires while ENCY runs, they
stay, and ENCY lets the user only save the project and close it.

| Property | Type | Description |
|---|---|---|
| `Edition` | `string` | Name of the edition to show the user, for example `"5X"`, `"Lathe"` or `"Robot"`. For a Practik distribution it is the base edition, not the "Practik" name the version window shows. For display only: it may be localized, so do not branch on it. Empty without a license |
| `IsTrial` | `boolean` | The license is a trial one, with a term after which it stops working |
| `ExpirationDate` | `string` | Day the license stops being valid, as `"YYYY-MM-DD"`; empty when the license is perpetual. It is the day in the license file ENCY has; for an account license the server may have moved it, and the new day is seen after ENCY has fetched the license anew |
| `DaysLeft` | `integer` | Days left before the license stops working, as the version window shows; `-1` when the license has no time limit, or while ENCY has not yet got the term from the server for an account license |
| `CompanyId` | `integer` | Id of the company the license is issued to, the same in all its licenses. `0` without a license and when the license does not carry the id: an older license, or one ENCY has fetched again, may not have it |
| `LicenseNumber` | `integer` | Number of the license, the License ID of the version window. `0` without a license |
| `ConnectionType` | `TCamApiLicenseConnection` | How ENCY gets the license — see [below](#tcamapilicenseconnection) |
| `MaintenanceEndDate` | `string` | Last day of the maintenance of the license, as `"YYYY-MM-DD"`. Empty without a license and when the license has no maintenance |
| `HasValidMaintenance` | `boolean` | The license has a maintenance and today is within its term, the first and the last day included |

```csharp
using var accountCom = appCom.UserAccount();
string name = accountCom.DisplayName();     // may block for up to 15 s — not on a thread that must stay responsive

using var licenseCom = appCom.LicenseInfo();
string edition = licenseCom.Edition();
int daysLeft = licenseCom.DaysLeft();       // -1: no time limit, or the term is not known yet
```

Whose license it is and whether its maintenance is valid:

```csharp
const int customerCompanyId = 12345;        // the company the extension is made for

using var licenseCom = appCom.LicenseInfo();
int companyId = licenseCom.CompanyId();
if (companyId == 0)
{
    // No license, or it does not carry the id: the company is unknown, not a wrong one
}
else if (companyId != customerCompanyId)
{
    // The license of another company
}
else if (!licenseCom.HasValidMaintenance())
{
    // The license of the customer, but its maintenance is not valid today
    string endDate = licenseCom.MaintenanceEndDate();   // empty: the license has no maintenance
}
```

> See: [`ExtensionUtility/ExtensionLicenseInfoNet`](../../ExtensionUtility/ExtensionLicenseInfoNet/project/main/README.md) — a utility that greets the user by the account name and shows every property of the license.

### TCamApiLicenseConnection

| Value | How ENCY gets the license |
|---|---|
| `lcnNone` (0) | There is no license, or ENCY gets it in a way not listed here |
| `lcnHardwareKey` (1) | Hardware key plugged into the computer |
| `lcnNetwork` (2) | Network license server |
| `lcnLicenseFile` (3) | License file on the computer |
| `lcnAccount` (4) | Account the user is signed in with |
| `lcnFree` (5) | Free license |

---

## ICamApiSmartHintManager

Smart hints are the context help shown for the parameters of an operation in the inspector.
`ICamApiApplication.SmartHintManager` lets an extension supply hints for the parameters of its own
operations, keeping them inside the folder of the extension — no file of ENCY has to be edited. The
manager is available before the main window is created, so the hints can be loaded while the
extension is starting up. There is no .NET helper; call it through `Invoke`.

### LoadSmartHints

`LoadSmartHints(HintsFile, ImagesFolder, TranslationsFolder, out ResultStatus)` loads the hints of an
extension and shows them along with the hints of ENCY.

- A hint is addressed by the genealogy of a property, starting with the name of the operation type
  (`"MyOperation.MyParameter"`). The genealogy is walked from the most specific identifier to the most
  general one, so a hint written for the parameter of the extension beats a hint of ENCY written for a
  prototype of that parameter; when the very same identifier exists in both, the hint of ENCY is shown.
- Loading the same file again does nothing, so the call can be repeated freely.

| Parameter | Meaning |
|---|---|
| `HintsFile` | Path to the `.smarthint` file with the hints in their original language, which does not have to be English. Required. The language is read from the `$Language=` tag in the header of the file, not from its name. Pictures of the hints are declared in this file |
| `ImagesFolder` | Folder the image paths written in the hints file are relative to. Empty when the hints have no images |
| `TranslationsFolder` | Folder with the translations, one `.smarthint` file per language. The file matching the language of the application is chosen by its `$Language=` tag and is read again when the user switches the language. A translation carries text only: the picture of a hint always comes from the file of the original language. Empty when there are no translations — the original language is then shown to everyone |
| `ResultStatus` | `rsError` when the hints have not been loaded: the file is missing, declares no language in its header or cannot be parsed; `Description` holds the reason. Hints loaded by earlier calls are kept |

```csharp
// e.g. in IExtensionGlobal.OnSCInitializing
using var appCom = SystemExtensionFactory.GetApplication();
using var hintsCom = appCom.InvokeAndWrap(app => app.SmartHintManager);
string folder = Path.Combine(Path.GetDirectoryName(typeof(MyGlobalExtension).Assembly.Location)!, "hints");
hintsCom.Invoke(manager =>
{
    manager.LoadSmartHints(Path.Combine(folder, "MyOperation.smarthint"), Path.Combine(folder, "images"),
        Path.Combine(folder, "translations"), out var status);
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
});
```

### Writing the hints file — ICamApiSmartHintBuilder

The builder is a tool for the time the extension is being written, not for every run of it. It
writes the `.smarthint` file, so that neither the format of the file nor the identifiers of the
hints have to be known: ENCY builds the identifier from the property the hint is written for. One
builder writes one language plus its translations; every call writes the file at once.

`CreateHintBuilder(HintsFile, ImagesFolder, TranslationsFolder, LanguageId, Mode, out ResultStatus) → ICamApiSmartHintBuilder*`
takes the same three paths `LoadSmartHints` is given afterwards:

| Parameter | Meaning |
|---|---|
| `HintsFile` | File of the original language. Required; its folder has to exist. The name is free |
| `ImagesFolder` | Folder with the pictures; the paths written into the file are relative to it. Has to exist when given. Empty when the hints have no pictures — passing a picture to `AddHint` is then an error |
| `TranslationsFolder` | Folder the translations are written into, one file per language. Has to exist when given. The names of these files play no role: `LoadSmartHints` scans the folder for `.smarthint` files and takes the one whose `$Language=` header matches the language of the application. Empty when the extension ships one language only — `AddTranslation` is then an error |
| `LanguageId` | LCID of the original language, the value `ICamApiApplication.LanguageCode` returns. Required: a file that declares no language is not loaded by `LoadSmartHints` |
| `Mode` | `TCamApiSmartHintBuildMode` — what to do with the hints the file already holds |
| `ResultStatus` | `rsError` when a path is empty or missing, `LanguageId` is 0, or the existing file cannot be parsed or declares another language |

**`TCamApiSmartHintBuildMode`**

| Value | Meaning |
|---|---|
| `hbmRewrite` (0) | The file is built from scratch: whatever it held before is lost |
| `hbmAppend` (1) | Hints already in the file are kept untouched, only missing ones are added. Use it once the file is edited by hand, so that the wording survives the next run |

| Method | Description |
|---|---|
| `AddHint(Prop, PropValue, Image, Text, out ResultStatus)` | Adds the hint of one parameter to the file of the original language. `Prop` (required) is the `IST_XMLPropPointer` the extension reads the value of the parameter from (`ICamApiTechOperation.XMLProp`, then `Ptr` or `FindProperty`); the hint describes exactly this property. `PropValue` — empty for the hint of the parameter itself, or one value the hint describes: `"True"` / `"False"` for a boolean, the ID of the item as declared in the XML of the operation for an enumeration (shown on the item of the opened drop-down list, while the hint of the property is shown on the inspector row; for a boolean both live on one row and the hint of the current value wins). `Image` — a name relative to the images folder or a full path; empty for no picture; animated `.gif` is supported. `Text` (required) — line breaks allowed. `rsError` when `Prop` is missing or unsupported, `PropValue` does not belong to the property, `Text` is empty or holds a line consisting of `#`, the picture is not found, or the file cannot be written. In `hbmAppend` mode an identifier the file already holds is left as it is, reported as success with an explanation in `Description` |
| `AddTranslation(LanguageId, Prop, PropValue, Text, out ResultStatus)` | Adds the text of one hint in another language into the translations folder. Pictures are never written into a translation. `LanguageId` has to differ from the original language. `Prop` and `PropValue` are the ones passed to `AddHint`. `rsError` when the builder has no translations folder, `LanguageId` is 0 or equals the original language, the hint of this property is missing in the original file, or the file cannot be written |

```csharp
using var builderCom = hintsCom.InvokeAndWrap(manager =>
    (manager.CreateHintBuilder(hintsFile, imagesFolder, translationsFolder, 1033,
        TCamApiSmartHintBuildMode.hbmAppend, out var status), status));

using var xmlPropCom = operationCom.XMLProp();          // operationCom: ComWrapper<ICamApiTechOperation>
using var paramCom = xmlPropCom.Ptr("MyParameter");     // XMLPropPointerHelper
builderCom.Invoke(builder =>
{
    builder.AddHint(paramCom.It, "", "", "What the parameter does", out var status);
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
    builder.AddTranslation(1031, paramCom.It, "", "Was der Parameter bewirkt", out status);
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
});
```

---

## ICamApiPaths / ICamApiConstants

Both are available:

- from the application: `appCom.Paths()`, `appCom.Constants()`;
- in `IExtensionFactory.OnLibraryRegistered` / `OnLibraryUnRegistered`, through `IExtensionFactoryContext.Paths` and `IExtensionFactoryContext.Constants`;
- `ICamApiPaths` also as the singleton extension `Extension.Global.Singletons.Paths`: `SystemExtensionFactory.GetPathsHelper()`.

Over IPC the mirror of `ICamApiPaths` is `ICamIpcPaths` on the IPC application object.

### ICamApiPaths

Provides read-only paths to the standard folders of the installed ENCY application.

| Property | Description |
|---|---|
| `MainProgramFolder` | Folder ENCY is installed in (no platform subfolder) |
| `InterpretersFolder` | NC interpreter files |
| `ModelsFolder` | Models |
| `NCProgramsFolder` | NC programs |
| `ExamplesFolder` | Example projects |
| `PostprocessorsFolder` | Postprocessor files |
| `OperationsFolder` | XML files with additional operation info |
| `MachinesFolder` | Machine definition files |
| `LibrariesFolder` | Help library files |
| `ConfigFolder` | All configuration files |
| `UserExtensionsFolder` | User-installed extensions |

Path substitution methods:

| Method | Description |
|---|---|
| `TryReducePath(FullPath) → string` | Replaces parts of the path with ENCY's path variables |
| `TryUnfoldPath(ReducedPath) → string` | Replaces ENCY's path variables with the real folders |

A path ENCY keeps — for example `IUtilButtonContext.ModulePath` — may come in the reduced form;
unfold it before using it as a file path:

```csharp
using var pathsCom = SystemExtensionFactory.GetPathsHelper();
string fullPath = pathsCom.TryUnfoldPath(modulePath);
string portable = pathsCom.TryReducePath(fullPath);
```

> See: [`Project/ExtensionUtilityExportInformationNet` — `Helpers/ViewerLauncher.cs`](../../Project/ExtensionUtilityExportInformationNet/project/main/Helpers/ViewerLauncher.cs) — finds the folder of an extension through the utility manager and `TryUnfoldPath`.

The `PathsHelper` extension class (`CAMAPI.DotnetHelper`) exposes all properties and both methods as methods of the same names on `ComWrapper<ICamApiPaths>`.

### ICamApiConstants

| Property | Helper (`ConstantsHelper`) | Description |
|---|---|---|
| `Version` | `Version()` | CAM API version string |
| `ExeName` | `ExeName()` | Executable file name |
| `ExeVersion` | `ExeVersion()` | Application version string |
| `Language` | `Language()` | Selected UI language |
| `OrgName` | — | Name of the head organization |

```csharp
using var constantsCom = appCom.Constants();
string apiVer = constantsCom.Version();
string appVer = constantsCom.ExeVersion();
string orgName = constantsCom.Invoke(c => c.OrgName);   // no helper
```

### ICamApiFactoryGeometryFile

Creates objects that write a file with geometry which can be imported into ENCY — the singleton
extension `Extension.Global.Singletons.GeomFile`.

| Member | Helper | Description |
|---|---|---|
| `CreateObject() → ISTGeomFiler*` | `CreateObject()` | Creates an object to manage a geometry file — better one per file |

```csharp
using var factoryCom = FactoryGeometryFileHelper.GetSingleton();
using var geomFileCom = factoryCom.CreateObject();          // ComWrapper<ISTGeomFiler>
// or in one call:
using var geomFile2Com = SystemExtensionFactory.GetGeomFile();
```

> See: [`Geometry/ExtensionUtilityGeomCustomImportNet`](../../Geometry/ExtensionUtilityGeomCustomImportNet/project/main/ExtensionImportMesh.cs) — writes a mesh through `ISTGeomFiler` and imports it.

---

## ICamApiUtilityManager

Manages the registered utility buttons visible in the ENCY toolbar. Obtained via
`appCom.InvokeAndWrap(app => app.UtilityManager)` (no application helper). Helpers:
`UtilityManagerHelper`.

| Method | Helper | Description |
|---|---|---|
| `GetListInfo(out ResultStatus) → ICamApiListUtilityInfo*` | `GetListInfo()` | The utilities of `UserUtils` — see below |
| `Execute(Uid, out ResultStatus)` | `Execute(uid)` | Executes the utility by its UID |
| `Reload()` | `Reload()` | Reloads the utilities |
| `GetUtilsUiInfoJson() → string` | — | JSON string with UI related info about the utilities |

### The three sources of utilities

Utilities come from three places, exposed as separate read-only lists plus a combined one:

| Property | Type | Contents |
|---|---|---|
| `EmbeddedSystemUtils` | `ICamApiUtilitiesList*` | Utilities built into the CAM core (hardcoded) |
| `ExtensionUtils` | `ICamApiUtilitiesList*` | Utilities implemented as extensions (read from the extension manager) |
| `UserUtils` | `ICamApiListUtilityInfo*` | Utilities added by the user — the only **editable** list |
| `SummaryUtilsList` | `ICamApiUtilitiesList*` | All three combined |

> **`GetListInfo` returns only `UserUtils`**, not everything. For the full set — including
> built-in and extension-provided utilities — walk `SummaryUtilsList`.

`ICamApiUtilitiesList` is a plain read-only list of `IUtilButtonContext` (no helper):

| Method | Description |
|---|---|
| `Count()` → `integer` | Number of utilities |
| `Get(index)` → `IUtilButtonContext*` | Utility at index |
| `GetByUid(uid)` → `IUtilButtonContext*` | Utility by its UID |
| `GetIndex(uid)` → `integer` | Index of a utility by UID |

`ICamApiListUtilityInfo` is the editable list. Its members — `Get(index)`, `GetByUid(uid)`,
`GetIndex(uid)`, `Add(utility)`, `Remove(utility)`, `RemoveAt(index)`, `Swap(index1, index2)`,
`Count()`, `Clear()` — all have helpers of the same names in `ListUtilityInfoHelper` (`Add` and
`Remove` take a `ComWrapper<IUtilButtonContext>`).

### IUtilButtonContext

Each item describes a single utility. Helpers: `UtilButtonContextHelper` — a getter of the property
name and a `Set…` setter for every RW property listed with a helper.

| Property | Access | Helper | Description |
|---|---|---|---|
| `Uid` | RW | `Uid()` / `SetUid` | Unique identifier |
| `Name` | RW | `Name()` / `SetName` | Display name |
| `Description` | RW | `Description()` / `SetDescription` | Short description |
| `ModulePath` | RW | `ModulePath()` / `SetModulePath` | Path to the executable module; may come with ENCY's path variables — see [TryUnfoldPath](#icamapipaths) |
| `LoadInfo` | RW | `LoadInfo()` / `SetLoadInfo` | Additional information about loading the utility module |
| `LoaderExtensionIdent` | RW | `LoaderExtensionIdent()` / `SetLoaderExtensionIdent` | Identifier of the extension used to load and execute the utility |
| `Enabled` | RW | `Enabled()` / `SetEnabled` | Visibility of the utility button |
| `Hint`, `HintTitle`, `HintText` | RW | `Hint()`, `HintTitle()`, `HintText()` / `SetHint`, `SetHintTitle`, `SetHintText` | Tooltip content |
| `IconPath` / `IconId` | RW | `IconPath()` / `SetIconPath`, `IconId()` / `SetIconId` | Icon file path, or the icon identifier of an internal utility |
| `VisibleOnlyInExpertMode` | RW | — | The utility is available only when expert mode is enabled in the settings |
| `UiVisible` | R | — | Whether the utility appears in the UI |
| `Visible` | R | `Visible()` | Whether the button is visible (currently mirrors `Enabled`) |

> `VisibleOnlyInExpertMode` and `UiVisible` have no helper wrappers — read them via
> `Invoke`. `Enabled` and `VisibleOnlyInExpertMode` are declared as `bool` (not `boolean`) in the
> IDL; the `Enabled()` helper reads the raw value as an integer (`== 1`).

### .NET helper usage

```csharp
using var managerCom = appCom.InvokeAndWrap(app => app.UtilityManager);
using var listCom = managerCom.GetListInfo();          // UserUtils only
int count = listCom.Count();
for (int i = 0; i < count; i++)
{
    using var itemCom = listCom.Get(i);
    Console.WriteLine(itemCom.Uid() + ": " + itemCom.Name());
}

// Execute by UID:
managerCom.Execute("MyUtility.UID");

// Every utility, not just the user-defined ones:
using var allCom = managerCom.InvokeAndWrap(m => m.SummaryUtilsList);
int total = allCom.Invoke(l => l.Count());
using var oneCom = allCom.InvokeAndWrap(l => l.GetByUid("MyUtility.UID"));
bool expertOnly = !oneCom.IsNull && oneCom.Invoke(u => u.VisibleOnlyInExpertMode == 1);
```

---

## TResultStatus / TResultStatusCode

Every procedure in the ENCY API that can fail returns a `TResultStatus` as an `out` parameter (or as a function return value in some cases).

```csharp
// IDL definition:
struct TResultStatus {
    TResultStatusCode Code;   // rsSuccess = 0, rsError = 1
    string Description;       // human-readable message when Code == rsError
}
```

The .NET helpers all follow this pattern and convert errors into exceptions automatically:

```csharp
// Raw COM call:
appCom.Invoke(app =>
{
    app.SaveCurrentProject(fileName, out TResultStatus status);
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
});

// Helper call (equivalent, exception thrown automatically):
appCom.SaveCurrentProject(fileName);
```

When writing your own `IExtensionUtility.Run` or `IExtensionGlobal.OnSCInitializing`, set the `out TResultStatus` to communicate failure back to the host:

```csharp
public void Run(IExtensionUtilityContext context, out TResultStatus resultStatus)
{
    resultStatus = default; // Code = rsSuccess by default
    try
    {
        // your code
    }
    catch (Exception e)
    {
        resultStatus.Code = TResultStatusCode.rsError;
        resultStatus.Description = e.Message;
    }
}
```

More on the no-exceptions rule: [error-handling.md](../general/error-handling.md).

### Other declarations of CAMAPI.ResultStatus

| Declaration | Description |
|---|---|
| `TCAMAPIGeomParamType` | Type of a geometry node parameter value: `aptInteger` (0), `aptReal` (1), `aptString` (2), `aptBoolean` (3) — used by the parameters of geometry nodes, see [geometry.md](geometry.md) |
| `ICamApiObject` | Abstract object of ENCY, to be cast to the exact non-abstract interface. No members |
| `ICamApiClassFactory` | `CreateObjectOfClass(NameOfClass) → ICamApiObject*` — creates an object of any kind, then cast it to the exact interface |
| `IWrappingObject` | Wrapping object used in an IPC server. No members |
| `IWrapperBase2` | Wrapper over an instance provided in the API, told who sent the request it serves: `Id` (R), `WrappingObject` (RW, `IWrappingObject*`), `ExecuteFromSender(MethodName, JsonParams, SenderIdent, out JsonResult, out JsonError)`. `SenderIdent` is who sent the request, as it came in the command envelope (`sender_<pid of the calling process>_<exe>_<server ident>`); empty for an in-process call |
| `IWrapperBase` | **Obsolete** — use `IWrapperBase2`. Same members, with `Execute(MethodName, JsonParams, out JsonResult, out JsonError)` that learns no sender. Kept working for existing wrappers |

---

## ICamApiEventHandler

`ICamApiEventHandler` is the base interface that all handler objects must implement alongside the specific handler interfaces they handle.

```
GetAsyncMode(InterfaceUid: string) → boolean
```

- Return `true` (default) — ENCY fires the event and does not wait for your handler. Use this for lightweight notifications.
- Return `false` — ENCY blocks until your handler method returns. Use this when you need to modify shared state before the application proceeds.

The `interfaceUid` parameter is the GUID string of the specific handler interface being queried.

---

## IListString, IListInteger, IDictionaryStringString

These are ENCY's minimal collection interfaces for cross-boundary data exchange.

| Member | `IListString` | `IListInteger` | `IDictionaryStringString` |
|---|---|---|---|
| `Add` | `Add(element)` | `Add(element)` | `Add(key, value)` |
| `Remove` | `Remove(element)` — no-op if not found | `Remove(element)` — no-op if not found | `Remove(key)` — no-op if not found |
| `Get` | `Get(index) → string` | `Get(index) → integer` | `Get(key) → string` |
| `Count` | `Count() → integer` | `Count() → integer` | `Count() → integer` |
| `Clear` | `Clear()` | `Clear()` | `Clear()` |
| `Contains` | `Contains(element) → boolean` | `Contains(element) → boolean` | `Contains(key) → boolean` |
| `Read` | `Read(elements, delimiter)` — clears, then adds the elements of one delimited string | `Read(elements, delimiter)` — same | — |
| `GetText` | `GetText(delimiter) → string` — joins the list | — | — |
| `GetKeys` / `GetValues` | — | — | `GetKeys() → IListString`, `GetValues() → IListString` |

### IListString

```csharp
// Built-in .NET implementation provided by DotnetHelper:
var list = new ListString("a;b;c", ';');   // or new ListString() and Add(...)
list.Add("d");
int count = list.Count();          // 4
string item = list.Get(0);         // "a"
bool has = list.Contains("b");     // true
list.Remove("b");
string text = list.GetText(";");   // "a;c;d"
list.Read("x,y,z", ",");           // clears and repopulates: x, y, z
```

When you receive one of these as a COM object (rather than constructing it yourself), the
helpers convert it to a normal .NET collection in one call:

```csharp
foreach (string s in listStringCom.AsEnumerable()) { /* ... */ }   // ListStringHelper
Dictionary<string, string> map = dictCom.ToDictionary();         // DictionaryStringStringHelper
```

### IListInteger

`ListIntegerHelper` wraps the members as extension methods on
`ComWrapper<IListInteger>`: `Count()`, `Get(index)`, `Add(v)`, `Remove(v)`, `Clear()`,
`Contains(v)`. `Read` has no helper.

### IDictionaryStringString

The helpers have no .NET implementation of `IDictionaryStringString`; a dictionary you receive is
read with `ToDictionary()` or through `Invoke`:

```csharp
string val = dictCom.Invoke(d => d.Get("key"));
bool exists = dictCom.Invoke(d => d.Contains("key"));
using var keysCom = dictCom.InvokeAndWrap(d => d.GetKeys());
```

---

## ICAMAPIFilesInStreamStorage

A binary container that packs files and folders into a single stream file. No .NET helper wraps
these interfaces; call them through `Invoke`.

### ICAMAPIFilesInStreamStorageLib — root object of FilesInStream.dll

```
CreateNewStorage() → ICAMAPIFilesInStreamStorage*
ExtractStorage(StorageFile, DestinationPath, Overwrite, MakeMetadataFile)
PackStorage(Path, Mask, StorageFile, Deep, CompressionType)    // pack external files into the storage
```

### ICAMAPIFilesInStreamStorage — one storage

```
OpenMode → TFISStorageOpenMode                // R, the way the storage is open
StorageFileName → string                      // R, file the storage is linked to
Open(StorageFileName, OpenMode) → TResultStatus
Close(Squash: boolean)                        // Squash fills empty blocks in the middle with data from the end
ItemCount: integer                            // total items (folders + files + blocks)
ItemType[Index] → TFISStorageItemType
ItemParentIndex[Index] → integer
ItemChildIndex[Index] → integer
ItemSiblingIndex[Index] → integer
ItemName[Index] → string
ItemFullName[Index] → string                  // full name with parents, slash-separated
ItemUnCompressedSize[Index] → UInt64
IndexOfFullName(FullName, AParent) → integer
ExtractFile(AFile, DestinationPath, Overwrite)
GetFileReadStream(AFileIndex) → IStream*
ReadAllTextOfFile(AFileIndex, EncodingName, out resStr) → TResultStatus
OpenFileReadStream(FilePath, out Stream) → TResultStatus
OpenFileWriteStream(FilePath, CreateIfNotExists, CompressionType, Overwrite, out Stream) → TResultStatus
IsFileExists(FilePath, out Exists) → TResultStatus
GetFileSize(FilePath, out Size) → TResultStatus
GetLastWriteTime(FilePath, out Time) → TResultStatus
```

The path-based methods address a file by its path inside the opened storage; folders and nested
storages are divided by a slash.

- `OpenFileReadStream` — `Stream` is `null` when there is no such file. The stream keeps the nested
  storages until it is released.
- `OpenFileWriteStream` — needs the storage opened for writing. `Stream` is `null` when there is no
  such file and `CreateIfNotExists` is `false`; `Overwrite` recreates an existing file. The written
  data and the nested storages are saved when the stream is released.
- `GetFileSize` — uncompressed size, `0` when there is no such file.
- `GetLastWriteTime` — OLE date in local time, `0` when there is no such file.

**TFISStorageItemType**: `fsitNone` (removed item), `fsitBlock` (block of data inside the stream, can be chained using `ItemSiblingIndex`), `fsitFile` (a file; its children are blocks), `fsitFolder` (a folder; its children are files and folders)

**TFISStorageOpenMode**: `fsomClosed` (not opened), `fsomRead`, `fsomReadWrite`, `fsomWrite` (write only)

**TFISStorageCompressionType**: `fsctNone`, `fsctFastest`, `fsctNormal`, `fsctMax`

---

## TLogEventType / LogItem

### TLogEventType enum

| Value | Numeric | Description |
|---|---|---|
| `leDebug` | 0 | Most detailed message |
| `leVerbose` | 1 | Verbose message |
| `leInfo` | 2 | Message that can be useful for a common user when something does not work |
| `leHead` | 3 | Head information to show in common use |
| `leWarning` | 4 | Warning |
| `leError` | 5 | Error |
| `leSuccess` | 6 | A successfully finished action |
| `leCritical` | 7 | An error after which the work cannot go on |
| `leException` | 8 | An exception |

### LogItem record

```
LogItem {
    EventType:  TLogEventType
    message:    string
    eventDate:  FileTime
    threadID:   WORD
    srcModule:  string     // module where the event happened
    subModule:  string
}
```

### IExtensionLogger (via DotnetHelper)

The logger of the running ENCY is obtained via `LoggerHelper.GetInstance()`, `ExtensionManagerHelper.Logger()` (static) or `managerCom.Logger()` on the extension manager. The `ExtensionLoggerHelper` methods have the names of the interface members:

| Member | Description |
|---|---|
| `IsEventTypeActive(EventType) → boolean` | Whether events of this type are processed — check before building expensive strings |
| `Log(Event: LogItem)` | Adds an event with all its fields |
| `Debug` / `Verbose` / `Info` / `Head` / `Warning` / `Error` `(message)` | Saves the message with the matching `TLogEventType` |
| `Notify(eventType, message, Title)` | Sends a notification to the user in the main application. **Obsolete:** `ICamApiNotificationManager.Add` shows the same notification and gives its key and status — see [Notifications](#icamapinotificationmanager) |

```csharp
using var loggerCom = LoggerHelper.GetInstance();

// Convenience methods:
loggerCom.Debug("trace message");
loggerCom.Verbose("verbose message");
loggerCom.Info("informational message");
loggerCom.Head("=== Section heading ===");
loggerCom.Warning("something unexpected");
loggerCom.Error("something failed");

// Check level before building expensive strings:
if (loggerCom.IsEventTypeActive(TLogEventType.leDebug))
    loggerCom.Debug($"Detail: {expensiveString}");

// Structured log item:
loggerCom.Log(new LogItem {
    EventType = TLogEventType.leInfo,
    message   = "custom log entry",
    srcModule = "MyExtension"
});
```

---

## ICamApiMacroManager

`ICamApiMacroManager` is the entry point for the macro system: list and run existing macros, and create new ones. Access it through the application helper:

```csharp
using var macroMgrCom = appCom.MacroManager();
```

> **Writing the body of a macro** (the generated `.cs` that runs inside ENCY — `ICamApiMacro.Run`, `MacroParams`, `NotifyMacroStep`) is a separate topic: see [docs/macros](../macros/README.md) — [the macro body](../macros/writing-macro.md), [overridable parameters](../macros/macro-params.md), [reporting progress](../macros/notify-step.md). This section covers managing and building macros from a host plugin. Over IPC see [../ipc/macros.md](../ipc/macros.md).

### Listing and running macros

Helper (`MacroManagerHelper`):

```csharp
macroMgrCom.Execute(id, paramsJson);   // run a macro by id; paramsJson "" = recorded defaults
```

`paramsJson` is a JSON dictionary of per-step value overrides: `{"stepIndex": {"key": "value"}}`, plus the values of the macro variables under `"vars"`: `{"name": "value"}`. Pass `""` to run with the values recorded into the macro. A variable missing from `"vars"` takes its default value; a required variable without a value fails the run.

```csharp
macroMgrCom.Execute("MyMacro", "{\"2\": {\"value\": \"10\"}, \"vars\": {\"Depth\": \"5\"}}");
```

**Members (full list):**

| Member | Description |
|---|---|
| `Application` (RW) → `IUnknown*` | The main application object, which implements `ICamApiApplication` |
| `Count` (R) | Number of macros registered in the system |
| `Macro[index]` (R) → `ICamApiMacroInfo*` | Macro metadata by index (0-based) |
| `GetMacroById(Id)` → `ICamApiMacroInfo*` | Macro metadata by unique id |
| `Execute(Id, Params, out ret)` | Run a macro; `Params` = overrides JSON (may be empty) |
| `CreateMacroInstance()` → `ICamApiMacroInfo*` | New empty macro metadata (fill its fields, then `AddMacro`) |
| `AddMacro(macro, out ret)` | Register a prebuilt macro in the system |
| `RemoveMacro(Id, DeleteSources, out ret)` | Remove a macro (optionally delete its source files) |
| `MacroBuilder` (R) → `ICamApiMacroBuilder*` | The builder singleton — create macros programmatically (see below) |
| `NotifyMacroStep(stepIndex, out ret)` | Report that playback reached a step; called from **inside** a running macro for UI step highlighting (see [docs/macros](../macros/notify-step.md)) |
| `OpenInEditor(macro, out ret)` | Open the macro source in an editor for its language; dispatched to the `IExtensionMacroBuilder` of `macro.LanguageId` |
| `ExportMacro(Id, TargetPath, out ret)` | Export the macro into a single self-contained **`.dmcr`** archive (a ZIP of the macro folder including its `manifest.json`). Works for any macro language |
| `ImportMacro(SourcePath, out ret)` → `ICamApiMacroInfo*` | Import a macro from a `.dmcr` archive and register it, returning the registered macro |

```csharp
macroMgrCom.ExportMacro("MyMacro", @"C:\share\MyMacro.dmcr");
using var importedCom = macroMgrCom.ImportMacro(@"C:\share\OtherMacro.dmcr");
```

> **`ImportMacro` overwrites**: a macro with the same id is replaced, including its previous
> folder. Check `GetMacroById` first if that matters.

> **Direct call (no helper):** `Execute`, `NotifyMacroStep`, `ExportMacro` and `ImportMacro` have helper wrappers (all four throw on `rsError` instead of returning a status); for the rest use `macroMgrCom.Invoke(m => m.Count)` / `macroMgrCom.InvokeAndWrap(m => m.GetMacroById(id))`.

### ICamApiMacroInfo — macro metadata

`propertyRW`: `Id`, `Caption`, `Description`, `MacroPath` (source code, not executable), `ExecutablePath` (built, executable inside ENCY), `LanguageId`, `ExecuteExtensionId` (extension that executes the macro).
`propertyR`: `StepCount`, `Step[index]` → `ICamApiMacroStepInfo*`, `VariableCount`, `Variable[index]` → `ICamApiMacroVariable*`.

### ICamApiMacroStepInfo / ICamApiMacroStepParam — discover overridable parameters

To learn which keys a macro's step accepts in `Execute`'s `params` JSON, walk the steps:

- `ICamApiMacroStepInfo`: `DisplayText` (may contain `{N}` placeholders for editable params), `ParamCount`, `Param[index]` → `ICamApiMacroStepParam*`, `GroupCaption` (consecutive steps with the same non-empty caption fold into one collapsible row; empty for ungrouped steps), `CommandType` (`TMacroCommandType` of the step).
- `ICamApiMacroStepParam` (read-only): `Key` (the JSON key), `LabelText`, `ParamType` (`TMacroCommandParamType`), `Required`, `DefaultValue`, `ValuesString` (semicolon-separated allowed values, empty = free-form), `Caption` (locale-aware sub-row caption for composite rows; empty falls back to `Key`/`LabelText`), `VariableName` (see below).

`Required` means `default_value` was JSON `null` (or absent) at record time — a playback UI must refuse to run until the user supplies a value.

Loops and conditions are the `mctForEachOperation` / `mctIf` / `mctElse` / `mctEndBlock` steps around the steps they hold, so the nesting follows from the step order.

**Presentation flags on `ICamApiMacroStepInfo`** — only relevant if you render your own macro
step UI; they describe how ENCY draws the row:

| Property | Meaning |
|---|---|
| `IsComposite` | The step renders as a collapsible row (header + a sub-panel of editable params) |
| `IsModelItem` | A `selectModelItem` step — its single param is a read-only label with clear + geometry-pickup, not a free-form edit |
| `SupportsUseCurrent` | The row exposes the "use current item" (star) toggle |
| `IsUseCurrent` | Current value of that toggle |
| `OpType` | Operation type for `setOperationParam` rows (drives caption/enum resolution); empty otherwise |
| `PropPath` | Property path for `setOperationParam` rows; empty otherwise |

### ICamApiMacroVariable — macro variables

A named value of a macro. Step parameters bound to the variable take its value at playback, so one
value set before the run — by the user, or passed in `Execute`'s params under `"vars"` — reaches every
bound step. `ICamApiMacroStepParam.VariableName` names the variable a parameter is bound to; empty when
the parameter keeps its own value. An explicit run-time override of the step parameter still wins over
the variable.

| Property | Description |
|---|---|
| `Name` | Name of the variable, unique within the macro |
| `ParamType` | `TMacroCommandParamType` of the value |
| `DefaultValue` | Value used when the run does not pass one |
| `Required` | `true` if the variable has no default value: the run must pass one, the playback UI asks for it |

**`TMacroCommandParamType`** — the first four are plain value fields; the rest are fields the
UI renders as a clickable pill that opens a dedicated editor:

| Value | Meaning |
|---|---|
| `mptStr` (0) | String or enumerated value |
| `mptBol` (1) | Boolean |
| `mptInt` (2) | Integer |
| `mptFlt` (3) | Float (double) |
| `mptOffsetEditor` (4) | **Not value-bearing** — a glyph button opening a detached offset editor (workpiece CS / base-setup offset). The override travels in the step's own param keys, not this param |
| `mptCoordSystemEditor` (5) | Read-only display string; opens the 6-value coordinate-system editor (translation + rotation). The transform travels via the step's own data |
| `mptColorEditor` (6) | Colour swatch pill; opens the colour picker. The colour travels via the step's own data |
| `mptGeomPicker` (7) | Geometry reference; clicking arms viewport geometry pickup (Esc cancels) |
| `mptPointEditor` (8) | Read-only `"x; y; z"` string; opens the 3-value point editor (e.g. a fixture node's Origin). Distinct from `mptCoordSystemEditor`, which is a 6-value LCS |

> For the pill types the string you read is **display only** — the real value is carried by
> the step's own param keys. Do not try to write geometry or a transform through it.

### Creating a macro programmatically — ICamApiMacroBuilder + ICamApiMacroCommandsManager

A macro is built from a sequence of recorded commands, then compiled. This mirrors exactly what the UI recorder does. The commands manager is obtained by QI from the builder.

```csharp
using var macroMgrCom = appCom.MacroManager();
using var builderCom  = macroMgrCom.InvokeAndWrap(m => m.MacroBuilder);

// 1. Record commands.
builderCom.Invoke(b =>
{
    var cmds = (ICamApiMacroCommandsManager)b;     // same object, QI
    cmds.Start(out _);

    // Imitate a "create operation" hook: build a command payload and register it.
    var cd = cmds.CreateCommandData(TMacroCommandType.mctCreateOperation);
    cd.SetStr("OperationType", "HoleMachiningOp");
    cd.SetStr("TypeCaption",   "Hole machining");
    cd.SetStr("Name",          "Op1");
    cmds.RegisterCommand(cd);

    cmds.Stop(out _);
});

// 2. Configure build settings and build.
// CRITICAL: without SDKVersion + References the generated .csproj cannot resolve
// CAMAPI types (CS0246 at macro build). Source both from the extension manager.
using var emCom = appCom.GetExtensionManager();
string sdkVersion = emCom.ApiVersion();
using var referencesCom = emCom.ApiDependencies();

string sourcePath = builderCom.Invoke(b =>
{
    var main = b.CreateMainSettings(out _);
    main.Id = "MyMacro";
    main.Caption = "My macro";
    main.CreateOperations = true;
    main.OutputFolder = outputFolder;
    // main.ExecuteExtensionId = ...;   // id of the extension that runs the macro

    var lang = b.CreateLanguageSettings("dotnet", out _);
    if (lang is ICamApiMacroBuilderDotNetSettings dn)
    {
        dn.TargetFramework = "net8.0-windows";
        dn.SDKVersion  = sdkVersion;
        dn.References  = referencesCom.It;
    }
    return b.CreateMacro(main, lang, out _);        // generates the source project
});

builderCom.Invoke(b => b.Save(out _));              // compiles the runnable macro
```

**Which operation a step works on.** A step without `OperationGuid` works on the operation that is current at that step when the macro runs. An `mctCreateOperation` step makes the operation it creates current, so the parameter steps registered after it change the created operation, not the one that was current before. If you give an `mctCreateOperation` step an `OperationGuid`, give the same `OperationGuid` to the steps that should work on that operation.

**Alternative content source — capture the current project** instead of authoring commands by hand:

```csharp
cmds.AddStrategyState(out _);   // or AddMachineState(out _) / AddWorkpieceState(out _) / AddRecognizeFeature(out _)
cmds.AddOperationsState(operationIds, out _);   // operation ids separated by line breaks
```

#### ICamApiMacroCommandsManager

| Member | Description |
|---|---|
| `Start(out ret)` / `Stop(out ret)` | Start / stop recording commands |
| `IsStarted` (R) | `true` while a recording session is active — see [Recording state](#recording-state) |
| `CreateCommandData(CommandType)` → `ICamApiMacroCommandDataBuilder*` | Empty writable payload for a `TMacroCommandType`; fill it and pass it to `RegisterCommand`. Wrong or missing keys give an incomplete macro (e.g. omitting `OperationType` of a create-operation command → "Operation is not registered") |
| `RegisterCommand(data)` | Record a single command |
| `GetCommandSchema()` → `ICamApiMacroCommandSchema*` | The field keys each command type expects — see below |
| `AddMachineState(out ret)` | Capture the current machine selection as command(s); captured commands are indistinguishable from user-recorded ones |
| `AddWorkpieceState(out ret)` | Capture the current workpiece primitive |
| `AddStrategyState(out ret)` | Capture the strategy of the current operation |
| `AddRecognizeFeature(out ret)` | Append a blank "recognize feature by type" step; the feature type and the target item are chosen later in the macro row |
| `AddOperationsState(OperationIds, out ret)` | Capture the operations `OperationIds` (ids separated by line breaks) with their strategy, as `AddStrategyState` does for the selected operation |

#### Command field-key schema (authoritative, at runtime)

The keys (and their types/required flags) a command of a given `TMacroCommandType` expects are discoverable at runtime — do not hard-code them. Get the schema provider (`ICamApiMacroCommandSchema`) from the commands manager, then `GetFlatCommand` returns an `ICamApiMacroCommandFieldList` (indexed list of field descriptors):

```csharp
var schema = cmds.GetCommandSchema();
var fields = schema.GetFlatCommand(TMacroCommandType.mctCreateOperation);
for (int i = 0; i < fields.GetCount(); i++)
{
    string key      = fields.GetKey(i);
    var    type     = fields.GetFieldType(i);   // TMacroCommandParamType: mptStr/mptBol/mptInt/mptFlt
    bool   required = fields.GetRequired(i);
}
```

`mctSetOperationParam`, `mctSetOperationParams`, `mctSetOperationUserParam` and `mctDeleteOperationUserParam` list `OperationGuid` as an optional key (`GetRequired` is `false`): the operation the step works on — see *Which operation a step works on* above.

**Variant (model-item) commands** — some commands accept different key sets depending on a *discriminator* field (e.g. `mctSetWorkpiecePrimitive`, whose keys depend on the item class). `GetFlatCommand` returns the common keys (including the discriminator key itself); pass a discriminator value to `GetClassItemCommand` for the variant-specific keys:

```csharp
var boxFields = schema.GetClassItemCommand(
    TMacroCommandType.mctSetWorkpiecePrimitive, "TBoxLinkItem");
// the discriminator is the class name of the item, e.g. "TBoxLinkItem", "TStockLinkItem", "TAutoLinkItem"
```

The documented set is filled incrementally; command types / discriminators without a documented schema return an empty list (`GetCount() == 0`).

#### ICamApiMacroCommandData / ICamApiMacroCommandDataBuilder

- `ICamApiMacroCommandData` (read-only view): `CommandType` + `GetStr/GetInt/GetFloat/GetBool(key)`. Field keys are stable per command type; requesting a key not defined for the `CommandType` raises an error. Helpers (`CamApiMacroCommandDataHelper`): `CommandType()`, `GetStr(key)` (an empty string that comes as `null` is returned as `""`), `GetInt(key)`, `GetFloat(key)`, `GetBool(key)`.
- `ICamApiMacroCommandDataBuilder` (returned by `CreateCommandData`, inherits the read interface): adds `SetStr/SetInt/SetFloat/SetBool(key, value)`. Fill it, then pass to `RegisterCommand`.

#### ICamApiMacroBuilder

| Method | Description |
|---|---|
| `CheckEnvironment(languageSettings, out ret)` | `rsSuccess` — the environment is ready to build a macro for the language; `rsError` with a non-empty `Description` — it is broken (the text is shown in the UI, and a click on it triggers `SetupEnvironment`) |
| `SetupEnvironment(languageSettings, out ret)` | Try to fix the environment so that `CheckEnvironment` succeeds; the actions are language-specific (e.g. install the SDK). `rsError` when the attempt failed |
| `CreateMainSettings(out ret)` → `ICamApiMacroBuilderSettings*` | Settings common for all languages |
| `CreateLanguageSettings(LanguageId, out ret)` → `ICamApiMacroBuilderLanguageSettings*` | Settings of one language (see below) |
| `CreateMacro(mainSettings, languageSettings, out ret)` → `string` | Generate the macro source from the commands added before; returns the path to the source. Creates a new file each call and clears the list of commands |
| `Save(out ret)` | Build the macro from the files `CreateMacro` created; returns the path to the built macro, which ENCY can execute |
| `Update(macro, out ret)` | Update a macro from the input `ICamApiMacroInfo`; all parameters are read from it |

#### Builder settings interfaces

- `ICamApiMacroBuilderSettings` (from `CreateMainSettings`): `Id`, `Caption`, `Description`, `OutputFolder`, `ExecuteExtensionId`, `CreateOperations`.
- `ICamApiMacroBuilderLanguageSettings` (from `CreateLanguageSettings(languageId)`): base; QI to the concrete type:
  - `"dotnet"` → `ICamApiMacroBuilderDotNetSettings` — `TargetFramework`, `SDKVersion` (put into the `.csproj`), `References` (`IListString*` of references put into the `.csproj` instead of the SDK version) (builds a .NET macro DLL).
  - `"spr"` → `ICamApiMacroBuilderSprSettings` (builds a script macro; carries no extra properties).

  Any other language id makes `CreateLanguageSettings` fail with `rsError`.

#### Recording state

`ICamApiMacroCommandsManager.IsStarted` (read-only) is `true` while a recording session is
active — i.e. between `Start` and `Stop`. Query it instead of tracking the state yourself,
which matters when the user may also be recording through the UI.

#### ICamApiMacroObject — letting a model object record itself

Model objects (e.g. job-assignment model items) may implement `ICamApiMacroObject`. The
capture side does a `QueryInterface` for it, takes the JSON and feeds it into the recording
pipeline — so there is no per-type dispatch in the macro manager.

| Method | Description |
|---|---|
| `GetRecordInfo()` → `string` | JSON array of the command bags needed to recreate this object on replay |

Each element is a flat object where `"type"` is the **`TMacroCommandType` ordinal** and the
remaining keys are the fields read back via `GetStr`/`GetInt`/`GetFloat`/`GetBool`:

```json
[
  {"type": 3, "FullName": ""},
  {"type": 3, "FullName": "Group1\\Face1"},
  {"type": 1, "ItemType": 0},
  {"type": 20, "ItemCaption": "Group1\\Face1", "Stock": 0.1}
]
```

#### Environment

Before building a .NET macro the builder may need its toolchain checked/prepared: `CheckEnvironment(languageSettings, out ret)` and `SetupEnvironment(languageSettings, out ret)`.

### Running a compiled macro — ICamApiMacro / ICamApiMacroRunner

| Interface | Members | Role |
|---|---|---|
| `ICamApiMacro` | `Run(Context, out ret)` | The main interface a compiled macro implements to be executed by ENCY — see [docs/macros](../macros/README.md) |
| `ICamApiMacroRunContext` | `CamApplication` (R, `IUnknown*`), `Params` (R, `string`) | Context given to `ICamApiMacro.Run`. `Params` is the overrides JSON `{"stepIndex": {"key": "value"}}`; empty — no overrides, all `MacroParams.GetXxx` calls return their defaults. Values of the macro variables are already put into the parameters bound to them |
| `ICamApiMacroRunner` | `Run(Context, out ret)` | Extension that loads the macro DLL named in `Context.MacroPath` and executes it |
| `ICamApiMacroRunnerContext` | `MacroPath` (R), `MacroRunContext` (R, `ICamApiMacroRunContext*`) | Context of `ICamApiMacroRunner.Run`: the compiled macro DLL and the context to forward to the macro |

### Macro enumerations

**`TMacroCommandType`** — command type of one recorded step. Stable and append-only; the ordinal is
the `"type"` of a command bag in `ICamApiMacroObject.GetRecordInfo`.

| Value | Value | Value |
|---|---|---|
| `mctCreateOperation` (0) | `mctJobAssignment` (1) | `mctSelectModelItem` (2) |
| `mctSetWorkpieceCS` (3) | `mctSetOperationParam` (4) | `mctSetWorkpiecePrimitive` (5) |
| `mctSetMachineFlipEnabled` (6) | `mctSetMachineAxisValue` (7) | `mctSetMachineRobot6thAxisControl` (8) |
| `mctSelectMachine` (9) | `mctSetWorkpieceConnector` (10) | `mctSetMachineAxisLimits` (11) |
| `mctSetWorkpieceSetup` (12) | `mctSetMachineRobotRailMoveEnabled` (13) | `mctSetMachineRobotTableMoveEnabled` (14) |
| `mctAddHolesWithParams` (15) | `mctAddCurves2DWithParams` (16) | `mctReserved_17` (17) |
| `mctSetFaceItemStock` (18) | `mctSetFixtureItemStock` (19) | `mctSetJobZoneProperties` (20) |
| `mctSetRestrictedZoneProperties` (21) | `mctSetCurve5DItemProperties` (22) | `mctSolidItem` (23) |
| `mctSetPocketItemProperties` (24) | `mctSetDriveFaceItemProperties` (25) | `mctAddFixture` (26) |
| `mctSetFixtureItemColor` (27) | `mctSetFixtureItemCaption` (28) | `mctSetCurve2DItemProperties` (29) |
| `mctSetPnPPickItemProperties` (30) | `mctSetPnPMoveItemProperties` (31) | `mctSetPnPPlaceItemProperties` (32) |
| `mctSetPnPEndItemProperties` (33) | `mctPnPAddMoveItemAfterPick` (34) | `mctPnPClearMovePointItems` (35) |
| `mctPnPAddMoveItemBeforePlace` (36) | `mctPnPDeleteMoveItem` (37) | `mctSetPnPItemFlip` (38) |
| `mctCreateNewHole` (39) | `mctSetAreaItemProperties` (40) | `mctEditHoleProps` (41) |
| `mctAddFixtureWithCaption` (42) | `mctSetGeom25DItemProperties` (43) | `mctAddGeom25DWithParams` (44) |
| `mctAddWorkpiecePrism` (45) | `mctAddReferenceToPart` (46) | `mctSetProjectCurveItemProperties` (47) |
| `mctAddSupportedItem` (48) | | |

| Value | What the step does |
|---|---|
| `mctSetLatheItemActiveCycle` (49) | Switch the active cycle of a lathe contouring model item: `ItemCaption` identifies the item, `CycleType` is the enum value name as a string |
| `mctSetWorkpieceItemProperties` (50) | Edit an existing workpiece primitive item (box / cylinder / tube / casting) found by `ItemCaption`; `ItemClassName` selects the field subset |
| `mctGenerateNCProgram` (51) | Generate the NC program. The post type is detected by the extension of `PostprocessorPath` (`.dll` — .NET post, else sppx); `OutputFolder` + `NcFileName` apply to sppx; `SettingsXml` carries the settings of a .NET post inline |
| `mctRecognizeFeature` (52) | Add hole(s) from a recognized feature, addressed by base entity RefIDs; re-recognizes on replay |
| `mctSetOperationUserParam` (53) | Set a user-defined operation parameter (name / value / comment); upserts by `Name` on replay |
| `mctDeleteOperationUserParam` (54) | Delete a user-defined operation parameter by its name; no-op if there is none |
| `mctRecognizeFeatureByType` (55) | Same data and replay as `mctRecognizeFeature`; the row picks the feature type first, then the instance |
| `mctAskCamAgent` (56) | Send a free-text instruction to the CAM Agent during playback; params: the text and an "interrupt on error" flag |
| `mctAddFixtureFaces` (57) | Add the selected faces to the fixtures tree; no payload — the faces come from separately recorded select steps |
| `mctAddFixtureTurn` (58) | Add a solid of revolution from the selected generatrix curves to the fixtures tree; no payload |
| `mctAddFixtureExtrude` (59) | Extrude the selected 2D contour into a fixture prism; carries `Top`, `Bottom`, `Stock`, `ThroughHoles`, `AxisIndex` |
| `mctDeleteFixture` (60) | Delete a fixture item by its `Caption` |
| `mctSetFixtureItemPlacement` (61) | Placement of a fixture item: `Caption` plus the matrix axis vectors `vX`/`vY`/`vZ`/`vT` |
| `mctSetFixtureItemProperties` (62) | Composite edit of a fixture item: whichever of Caption / Color / Stock / SetupLCS / ClampID changed |
| `mctSetFixtureNodeProperties` (63) | Composite edit of a fixture node: whichever of Caption / Color / Stock / SetupLCS / Visible changed |
| `mctCopyOperation` (64) | Copy an operation with its sub-tree; source and target operation each as a GUID plus its ordinal in the tree |
| `mctRenameOperation` (65) | Rename an operation; carries the new name |
| `mctSaveProject` (66) | Save the project the way the Save button does; no fields |
| `mctCalculateOperation` (67) | Calculate the toolpath of an operation (with-links flag); with `AllOperations` every operation of the project is calculated |
| `mctImportGeomFile` (68) | Import a geometry file; the source folder and file name separately, plus the path of the tree folder |
| `mctLoadNCProgramFile` (69) | Load an NC program file into a G-code based operation; the source folder and file name separately |
| `mctSetMachineParam` (70) | Set a property of the machine itself: XML property path and value |
| `mctMoveModelNode` (71) | Move a model tree node into another folder: full name before the move and the target folder |
| `mctImportFixtureFromFile` (72) | Load a fixture component from a file; the source folder and file name separately |
| `mctClearFixtureNodeFaces` (73) | Remove all faces of a fixture node; the node stays |
| `mctDuplicateFixture` (74) | Duplicate a fixture component |
| `mctClearFixtures` (75) | Remove every fixture |
| `mctSetFixturesFromPrevSetup` (76) | Take or drop the fixtures of the previous setup; carries `Enabled` |
| `mctSetFixtureInstanceUnique` (77) | Unique switch of a component taken from the machine or the previous setup |
| `mctSaveFixtureToLibrary` (78) | Save a fixture component to the fixtures library |
| `mctForEachOperation` (79) | Opens a loop: the steps up to the matching `mctEndBlock` run once for every operation (groups are skipped) whose name contains `NameContains`; empty takes every operation. Added by hand, never recorded |
| `mctIf` (80) | Opens a condition on the addressed operation (the loop's operation inside a loop): `Subject` is `"Name"` or the XML property path of a parameter, `Comparison` one of `=`, `<>`, `>`, `<`, `>=`, `<=`, `contains`, `Value` the compared value (numerically when both sides are numbers). Added by hand, never recorded |
| `mctElse` (81) | Starts the steps of the open `mctIf` that run when its check fails; no fields |
| `mctEndBlock` (82) | Closes the innermost open `mctForEachOperation` or `mctIf`; no fields |
| `mctCreateNewProject` (83) | Create a new empty project; no fields |
| `mctImportDxfAsDrawing` (84) | Import a DXF file as a new SCAD drawing |
| `mctScadAddLine` (85) | A line drawn in the SCAD drawing editor |
| `mctScadAddCircle` (86) | A circle drawn in the SCAD drawing editor |
| `mctScadAddObject` (87) | An object of another kind built in the SCAD drawing editor; `Kind` is the `TScadApiObjectKind` ordinal, the fields of the kind are the keys `GetClassItemCommand` lists for the name of the kind; list items are set as `List[Index].Field` |
| `mctScadDeleteObject` (88) | An object of a SCAD drawing deleted |
| `mctScadEditObject` (89) | An object the SCAD drawing had before the recording changed |
| `mctScadLink` (90) | A user link of a SCAD drawing put or taken off |
| `mctScadLoadBlock` (91) | A block type loaded into a SCAD drawing from the block library; carries `TypeGuid` |
| `mctSetOperationParams` (92) | Several operation properties set at once by a pick in a list of the inspector |

**`TMacroModelItemType`** — type of model item that can be added to the job assignment in a macro;
each value corresponds to one "Add … to job assignment" button. Stable, append-only:
`mmitAddFacesSelected` (0), `mmitAddJobZoneSelected` (1), `mmitAddRestrictedZoneSelected` (2),
`mmitAddCurves5DSelected` (3), `mmitAddCurves2DSelected` (4), `mmitAddHolesSelected` (5),
`mmitAddDriveFacesSelected` (6), `mmitAddTurnSelected` (7), `mmitAddPocketSelected` (8),
`mmitAddTopLevelSelected` (9), `mmitAddBottomLevelSelected` (10), `mmitAddAreasSelected` (11),
`mmitAddReferenceToPrevious` (12), `mmitSubAreasSelected` (13), `mmitXorAreasSelected` (14),
`mmitAddProjectCurvesSelected` (15), `mmitAddCurveAreasSelected` (16), `mmitSubCurveAreasSelected` (17),
`mmitXorCurveAreasSelected` (18), `mmitAddInnerCover25D` (19), `mmitAddInnerContour25D` (20),
`mmitAddSharpEdgeSelected` (21), `mmitAddChamferFacesSelected` (22).

**`TMacroBuilderMode`** — working mode of creating a macro: `ebmResult` (0) — all commands are
accumulated and the macro is created by a call; `ebmStep` (1) — commands are executed immediately and
the code is updated after each one. No member of this API takes it.

---

## IExtensionManager

The manager of extension libraries, their storages and extension instances.

```csharp
using var managerCom = ExtensionManagerHelper.GetInstance();   // the manager of the running ENCY
// or from the application:
using var managerFromAppCom = appCom.GetExtensionManager();
```

`ExtensionManagerHelper` wraps its members as methods of the same names on
`ComWrapper<IExtensionManager>` (throwing on `rsError`); `Logger()`, `ApiVersion()`, `UpdateStamp()`,
`ApiDependencies()`, `GetExtension(instanceId)` and `GetSingletonExtension(extensionTypeId)` also
exist as static methods that need no manager wrapper. `SystemExtensionFactory.CreateExtension<T>(id)`
and `SystemExtensionFactory.GetSingletonExtension<T>(id)` create the extension and cast it to `T`,
releasing everything else; they throw when the extension is not found, not created, or not a `T`.

The full reference — registration and `install_folder`, enabled state, priorities, extension
settings, metadata, settings files, extension store versions, creation and lifecycle, storages,
enumerations and the library builder — is in [entry-points.md](entry-points.md#iextensionmanager).

---

## Complete example: Utility entry point

> See: [`ExtensionGlobal/ExtensionGlobalNet/project/main/ExtensionGlobal.cs`](../../ExtensionGlobal/ExtensionGlobalNet/project/main/ExtensionGlobal.cs)
> See: [`UI/ExtensionUtilityMessageBoxNet/project/main/ExtensionUtilityMessageBox.cs`](../../UI/ExtensionUtilityMessageBoxNet/project/main/ExtensionUtilityMessageBox.cs)

```csharp
// ExtensionFactory.cs
// The factory class must be in the CAMAPI namespace with the name ExtensionFactory.
namespace CAMAPI;

using Extensions;
using ResultStatus;

public class ExtensionFactory : IExtensionFactory
{
    public void OnLibraryRegistered(IExtensionFactoryContext context, out TResultStatus ret)
        => ret = default;

    public void OnLibraryUnRegistered(IExtensionFactoryContext context, out TResultStatus ret)
        => ret = default;

    public IExtension? Create(string extensionIdent, out TResultStatus ret)
    {
        ret = default;
        if (extensionIdent == "My.Extension.Id")
            return new MyExtension.MyUtility();

        // A thrown exception does not report the error: return it in ret
        ret.Code = TResultStatusCode.rsError;
        ret.Description = "Unknown extension: " + extensionIdent;
        return null;
    }
}
```

```csharp
// MyUtility.cs
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.ResultStatus;

namespace MyExtension;

public class MyUtility : IExtension, IExtensionUtility
{
    public IExtensionInfo? Info { get; set; }

    public void Run(IExtensionUtilityContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            using var appCom = ComWrapper.Create(context.CamApplication);
            string logPath = appCom.LogFilePath();
            using var loggerCom = LoggerHelper.GetInstance();
            loggerCom.Info($"Log file is at: {logPath}");
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }
}
```
