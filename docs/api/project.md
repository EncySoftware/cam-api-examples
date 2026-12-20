# ENCY CAM API — Project / Technologist Domain

This document covers the CAMAPI interfaces that model an open CAM project and its
manufacturing technology tree (IDL libraries `CAMAPI.Project`, `CAMAPI.Technologist`,
`CAMAPI.TechOperation`, `CAMAPI.PartStage`, `CAMAPI.UserTechOperation`, `CAMAPI.Snapshot`,
`CAMAPI.EtalonProject`).  All code snippets use the .NET helper layer
(`CAMAPI.DotnetHelper`).  Raw COM / IDL access is noted as **Direct access** where
relevant.

Covered elsewhere:
- Model formers of an operation (`ModelFormerJobAssignment`, `ModelFormerWorkpiece`, …) —
  [nc-simulation.md](nc-simulation.md#icamapimodelformer-family--geometry-model-assignment).
- Custom operation solvers (`ICamApiTechOperationSolver`, its initialize context and progress
  handler) — [entry-points.md](entry-points.md).
- CLData stream interception (`IExtensionGeomCLDataConverter`) and the toolpath receivers —
  [nc-simulation.md](nc-simulation.md).
- Following and cancelling long works (the toolpath calculation, the material removal calculation) —
  [running-works.md](running-works.md).

---

## Table of contents

1. [ICamApiProject](#icamapiproject)
2. [ICamApiTechnologist](#icamapitechnologist)
3. [ICamApiOperationCatalog — "New operation" window catalogs](#icamapioperationcatalog--new-operation-window-catalogs)
4. [ICamApiTechOperation](#icamapitechoperation)
   - [Approach and return rules](#approach-and-return-rules)
   - [Material removal graph — ICamApiVolumeRemovalGraph](#material-removal-graph--icamapivolumeremovalgraph)
5. [ICamApiTechOperationIterator](#icamapitechoperationiterator)
6. [ICamApiTechOperationType / ICamApiTechOperationTypeIterator](#icamapitechoperationtype--icamapitechoperationtypeiterator)
7. [ICamApiPart](#icamapipart)
8. [ICamApiSetupStage](#icamapisetupstage)
9. [ICamApiPartStage](#icamapipartstage)
10. [ICamApiPartAndStageList](#icamapipartandstagelist)
11. [ICamApiSnapshot / IListCamApiSnapshot](#icamapisnapshot--ilistcamapisnapshot)
12. [ICamApiUserTechOperationInfo / ICamApiUserTechOperationList](#icamapiusertechoperationinfo--icamapiusertechoperationlist)
13. [ICAMAPIProjectEtalon — test etalons](#icamapiprojectetalon--test-etalons)

---

## ICamApiProject

**Purpose.** Represents one open CAM project. It is the root object from which the
technology tree, NC maker, geometry model, tools list, snapshots, and coordinate
systems are all reached.

### How to obtain

`ICamApiProject` is obtained from `ICamApiApplication.GetActiveProject()`.  With the
helper:

```csharp
using var applicationCom = ComWrapper.Create(context.CamApplication);
using var projectCom = applicationCom.GetActiveProject();   // extension method
```

Without the helper (direct access):

```csharp
var project = application.GetActiveProject(out var status);
```

### Key methods — .NET helper syntax

| Helper method | Returns | Description |
|---|---|---|
| `projectCom.Id()` | `string` | Unique identifier of the project. The `ProjectDocumentId` of the project contexts handed to an [`IExtensionToProjectSerializer`](entry-points.md#iextensiontoprojectserializer) matches it; it is restored when the saved project is reopened, and Save As changes it |
| `projectCom.FilePath()` | `string` | Path to the project file — the file the user opened. A project on an external source (network path, removable drive, cloud folder) is copied to a temp folder and saved back to the source, but the path reported here stays the source one. Empty for a new project and after `DetachFromFile` |
| `projectCom.DetachFromFile()` | `void` | Break the link of the project with its file — see [Detaching the project from its file](#detaching-the-project-from-its-file) |
| `projectCom.Technologist()` | `ComWrapper<ICamApiTechnologist>` | Technology tree root |
| `projectCom.NCMaker()` | `ComWrapper<ICamApiNCMaker>` | NC / G-code generator |
| `projectCom.GeomImporter()` | `ComWrapper<ICAMAPIGeometryImporter>` | Geometry file importer |
| `projectCom.CAMAPIGeomModel()` | `ComWrapper<ICAMAPIGeometryModel>` | Geometry model |
| `projectCom.MachineInformation()` | `ComWrapper<ICamApiMachineInfo>` | Project-level machine information |
| `projectCom.ToolsList()` | `ComWrapper<ICamApiMachiningToolsList>` | Tools used in the project |
| `projectCom.Snapshots()` | `ComWrapper<IListCamApiSnapshot>` | Snapshot list |
| `projectCom.CoordinateSystems()` | `ComWrapper<ICamApiListCoordinateSystem>` | Coordinate systems |
| `projectCom.Machine()` | `ComWrapper<ICamApiMachine>` | Machine instance |
| `projectCom.SetMachine(guid, filePath, typeName)` | `void` | Assign a machine to the project by GUID, file path, and type name |
| `projectCom.LoadMachineFromXmlProp()` | `void` | Rebuild the machine from its current XML properties — the apply step after editing `Machine().XMLProp()`, such as switching a machine configuration selector (`ActiveNode` of a `TCaseNode`) to add or remove a turn table or a tailstock; until it is called, the XML and the machine in memory disagree. Unlike `machineCom.LoadFromOperationXml(xmlProp)`, which reloads the machine object alone, it also rebuilds everything derived from the machine: initial machine state, operations enability, toolpath and simulation. Use it for structural changes of the machine |
| `projectCom.Simulator()` | `ComWrapper<ICamApiSimulator>` | Simulation manager |
| `projectCom.SimulationTolerances()` | `ComWrapper<ICamApiSimulationTolerances>` | Simulation tolerance settings of the project |
| `projectCom.FeatureFinder()` | `ComWrapper<ICamApiFeatureFinder>` | Feature-recognition service — see [feature-finder.md](feature-finder.md) |
| `projectCom.SetOperationTool(opId, toolId)` | `void` | Assign a tool to an operation by their string IDs |
| `projectCom.SaveClData(path, iterator?)` | `void` | Create a CLData file (an existing file is overwritten). `path` must have the `.inpcld` extension. `iterator` = the operations to save; `null` means all operations enabled for postprocessing |
| `projectCom.SaveCLDataInfo(path, iterator?)` | `ComWrapper<ICamApiNCMakerCLDataInfo>` | Like `SaveClData`, but also returns the list of operations used to generate the file — pass the result to `NCMaker.GenerateNC` (see [nc-simulation.md](nc-simulation.md)) |
| `projectCom.GenerateNCProgram(postProcessorFilePath, outputFolder, ncFileName, settingsXml)` | `void` | Helper-only one-call postprocessing: saves CLData of the operations included in the NC program (`rmReordered` order filtered by `NCProgramOperationsFilter`, see [below](#filtering-operations--icamapitechoperationiteratorfilter)) and runs `NCMaker.GenerateNC`. The post type is detected from the extension: `.dll` = .NET post (its settings, including its own output folder, come from `settingsXml`, written to a temp file and passed as `SettingsFilePath`), anything else = `.sppx` (uses `outputFolder` + `ncFileName`). Throws with the generation messages when the program is not generated |
| `projectCom.PLMItemId()` | `string` | Unique identifier of the project inside the PLM system, if the project was loaded from PLM |
| `projectCom.PLMConnectionId()` | `Guid` | Unique identifier of the PLM connection, if the project was loaded from PLM |
| `projectCom.IsModified()` | `bool` | `true` if the project has unsaved changes — a live check of the same condition that triggers the save prompt |
| `projectCom.MachineTools()` | `ComWrapper<ICamApiMachineTools>` | Tools installed in the machine magazines of the project; a null wrapper in the classic tools mode. The object follows the current evaluator of the project (a loaded tool set, a changed machine). The helper lives in `ToolAssembliesHelper`; see [tools-machine.md](tools-machine.md#icamapimachinetools) |
| `projectCom.AsSimulationScene()` | `ComWrapper<ICamApiSimulationScene>` | The simulation scene of the project, a `QueryInterface` of the project object (no IDL property); null wrapper when the project has no scene — see [simulation-scene.md](simulation-scene.md) |

### Detaching the project from its file

`DetachFromFile` (IDL `DetachFromFile(out TResultStatus)`; the helper throws on `rsError`) makes the
project a new project with the content of its file:

- `FilePath` becomes empty;
- **Save** asks for a path in the projects folder and offers the name of the file; it does not write over
  the file by itself, and the file stays as it is;
- `IsModified` does not change: the content is the same.

Use it to open a file as a template — a training project, a company template — that the user must not
overwrite by **Save**: open the file with `ICamApiApplication.OpenProjectFile` (see
[application.md → Opening a project](application.md#opening-a-project)) and detach it. It works from an
`ApplicationAfterLoadProject` handler too: the project opens already detached.

While the project is being saved — the `ProjectBeforeSave` and `ProjectAfterSave` handlers and
`ApplicationAfterSaveProject` included — the call ends with `rsError` and the project keeps its file.

```csharp
if (appCom.OpenProjectFile(templateFile, "", addToReOpen: false) == TCamApiOpenProjectResult.oprCancelledByUser)
    return;                                              // the user kept the current project
using var projectCom = appCom.GetActiveProject();
projectCom.DetachFromFile();
// projectCom.FilePath() == ""; Save asks for a path
```

> See: [`Project/ExtensionOpenProjectAsTemplateNet`](../../Project/ExtensionOpenProjectAsTemplateNet/project/main/README.md) — a utility that opens a project as a template.

### Event handlers

`ICamApiProject.RegisterHandler(handlerIdent, handler, events, out status)` subscribes a handler
object; `UnregisterHandler(handlerIdent, out status)` removes every handler registered with that
identifier. The handler object implements `ICamApiEventHandler` (see
[application.md](application.md#icamapieventhandler)) plus one or more of:

| Interface | Method | Fires |
|---|---|---|
| `ICamApiHandlerProjectBeforeSave` | `ProjectBeforeSave(handlerIdent, project)` | Right before the project is saved |
| `ICamApiHandlerProjectAfterSave` | `ProjectAfterSave(handlerIdent, project)` | Right after the project is saved |
| `ICamApiHandlerProjectGeometryImported` | `ProjectGeometryImported(handlerIdent, project, files)` | Right after geometry files are imported into the project model, from the user interface or through `GeomImporter`. `files` (`IListString`) are the imported file paths |
| `ICamApiHandlerProjectNCProgramGenerated` | `ProjectNCProgramGenerated(handlerIdent, project, results)` | Right after an NC program of the project is generated, from the postprocessor window or through `NCMaker`. `results` (`ICamApiNCGenerationResults`) hold the NC files |

Helpers cover the last two and the unsubscription:

| Helper method | Description |
|---|---|
| `projectCom.RegisterGeometryImportedHandler(handlerIdent, onImported, async = true)` | `onImported` receives `IReadOnlyList<string>` of imported paths |
| `projectCom.RegisterNCProgramGeneratedHandler(handlerIdent, onGenerated, async = true)` | `onGenerated` receives `ComWrapper<ICamApiNCGenerationResults>`; the wrapper is disposed right after the callback returns — do not keep it |
| `projectCom.UnregisterHandler(handlerIdent)` | Unsubscribe the project handlers registered with the identifier |

Both `Register…` helpers return the handler object — **keep a reference to it while subscribed**.
By default (`async = true`) the callback fires on a background thread: marshal to the UI thread
before touching UI. Pass `async: false` to receive it on the thread that imported the files /
generated the program.

```csharp
// field: keeps the handler alive while subscribed
_importHandler = projectCom.RegisterGeometryImportedHandler("MyPlugin.Import", files =>
{
    foreach (var file in files)
        Console.WriteLine("Imported: " + file);
});

// later
projectCom.UnregisterHandler("MyPlugin.Import");
```

The save events have no helper — register the handler object directly:

```csharp
_saveWatcher = new SaveWatcher();   // field: keep it alive while subscribed
projectCom.Invoke(p =>
{
    p.RegisterHandler("MyPlugin.Save", _saveWatcher, new ListString(), out var status);
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
});

public sealed class SaveWatcher : ICamApiEventHandler, ICamApiHandlerProjectBeforeSave
{
    public bool GetAsyncMode(string interfaceUid) => false;   // synchronous call

    public void ProjectBeforeSave(string handlerIdent, ICamApiProject project)
    {
        using var projectCom = ComWrapper.Adopt(project);   // wrap the argument, never keep it
        // ...
    }
}
```

See [com-lifetime.md — Event-Handler Arguments](../general/com-lifetime.md#event-handler-arguments)
for the argument lifetime rules.

### Code example — enumerate tools and assign one to an operation

```csharp
using var applicationCom = ComWrapper.Create(context.CamApplication);
using var projectCom = applicationCom.GetActiveProject();

// Read project metadata
Console.WriteLine("Project file: " + projectCom.FilePath());
Console.WriteLine("Project ID  : " + projectCom.Id());

// Iterate tools
using var toolsListCom = projectCom.ToolsList();
int count = toolsListCom.Count();
for (int i = 0; i < count; i++)
{
    using var toolInfoCom = toolsListCom.ToolInfo(i);
    string caption = toolInfoCom.ToolCaption();
    string toolId  = toolInfoCom.ToolID();
    Console.WriteLine($"  [{toolId}] {caption}");
}

// Assign tool "12" to a known operation
projectCom.SetOperationTool(someOperationId, "12");
```

**Reference example:** [`ProjectToolsList/ExtensionToolsListPopupNet/project/main/ExtensionToolsListPopup.cs`](../../ProjectToolsList/ExtensionToolsListPopupNet/project/main/ExtensionToolsListPopup.cs)

### Storing extension data in the project file

`ICamApiProject` has no member for extension data. An extension that keeps its own data with the
project implements `IExtensionToProjectSerializer` — see
[entry-points.md](entry-points.md#iextensiontoprojectserializer): the application calls it when the
project is saved or loaded, when a new empty project is created and right before the project is freed,
and each of its contexts carries `ProjectDocumentId`, equal to `projectCom.Id()` of the same project.
Another extension of the library (a utility, a panel) can match the data it keeps against
`projectCom.Id()` of the active project, as the example below does.

**Reference example:** [`Project/ExtensionProjectSaveLoadNet`](../../Project/ExtensionProjectSaveLoadNet/README.md) —
an "order card" (JSON document plus a binary payload) saved into the project through a manifest file,
compressed with `efcNormal`, unchanged files reused on a later save, Save As handled by the new
`ProjectDocumentId`; the edit utility
([`EditOrderCard.cs`](../../Project/ExtensionProjectSaveLoadNet/project/main/EditOrderCard.cs)) matches
`projectCom.Id()` of the active project against the document id the serializer
([`ProjectSerializer.cs`](../../Project/ExtensionProjectSaveLoadNet/project/main/ProjectSerializer.cs)) received.

---

## ICamApiTechnologist

**Purpose.** Represents the technology (manufacturing plan) of a project.  Provides
access to the operation tree, parts, setup stages, operation types, and toolpath
calculation.

### How to obtain

```csharp
using var technologistCom = projectCom.Technologist();
```

**Direct access:** `project.Technologist` (read-only property).

### Key methods — .NET helper syntax

| Helper method | Returns | Description |
|---|---|---|
| `technologistCom.RootOperation()` | `ComWrapper<ICamApiTechOperation>` | Root node of the operation tree (represents the machine / NC program) |
| `technologistCom.CurrentOperation()` | `ComWrapper<ICamApiTechOperation>` | Currently selected operation in the UI |
| `technologistCom.SetCurrentOperation(opCom)` | `void` | Change the selected operation |
| `technologistCom.GetOperations(mode)` | `ComWrapper<ICamApiTechOperationIterator>` | Iterator over the full tree in the given reordering mode |
| `technologistCom.EnumerateOperations(mode)` | `IEnumerable<ComWrapper<ICamApiTechOperation>>` | Flat depth-first enumeration of the whole tree, root operation first. Each yielded wrapper is disposed when the loop advances — see [ICamApiTechOperationIterator](#icamapitechoperationiterator) |
| `technologistCom.GetChannelOperations(channelIndex)` | `IEnumerable<ComWrapper<ICamApiTechOperation>>` | Operations (designed order) whose `ChannelIndex` equals `channelIndex`; same auto-dispose rule |
| `technologistCom.GetOperationByOrder(order)` | `ComWrapper<ICamApiTechOperation>` | Operation at a flat position of the designed-order tree (root = 0); falls back to the current operation when `order` is out of range |
| `technologistCom.OperationTypes()` | `ComWrapper<ICamApiTechOperationTypeIterator>` | Iterator over the operation types available in the technologist |
| `technologistCom.EnumerateOperationTypes()` | `IEnumerable<ComWrapper<ICamApiTechOperationType>>` | Enumeration of operation types (wrappers auto-disposed as the loop advances) |
| `technologistCom.GetAvailableOperationTypeIds()` | `ComWrapper<IListString>` | IDs of the operation types available to be created in the current technologist |
| `technologistCom.PartAndStageList()` | `ComWrapper<ICamApiPartAndStageList>` | Parts and setup stages; the list can be read and edited through it |
| `technologistCom.CreateOperation(typeId, afterId, protoId)` | `ComWrapper<ICamApiTechOperation>` | Create a new operation of the given type. Pass `""` for `afterId` to append at the end, `""` for `protoId` to use no prototype. All three parameters default to `""` in the helper |
| `technologistCom.CreatePart(externalId)` | `ComWrapper<ICamApiPart>` | Add a new part |
| `technologistCom.CreateSetupStage()` | `ComWrapper<ICamApiSetupStage>` | Add a new setup stage |
| `technologistCom.CreateOperationFromUserTemplate(userOpId, afterId)` | `ComWrapper<ICamApiTechOperation>` | Create an operation from a user operation template |
| `technologistCom.GetOperationById(id)` | `ComWrapper<ICamApiTechOperation>` | Find an operation by its unique identifier (GUID) |
| `technologistCom.DeleteOperation(id)` | `void` | Remove an operation |
| `technologistCom.MoveOperation(id, afterId)` | `void` | Move an operation right after `afterId`. Pass the root operation id to make it the first one, or the id of the last operation inside a group to place it into that group. Throws when the target position is not allowed. |
| `technologistCom.CopyOperation(sourceId, afterId = "")` | `ComWrapper<ICamApiTechOperation>` | Copy the operation with its sub-tree — the same copy-paste the user does in the operations tree. The copy is inserted right after `afterId`; `""` = right after the source operation, the root operation id = make the copy the first one. Returns the copy |
| `technologistCom.ExportOperation(id, filePath)` | `void` | Save the operation with its sub-tree to an `.eop` file, for a later `ImportOperation` |
| `technologistCom.ImportOperation(filePath, afterId = "")` | `ComWrapper<IListString>` | Import operations from an `.eop` file, inserting them right after `afterId` (`""` = append to the end of the tree). Returns the ids of the inserted operations |
| `technologistCom.DeletePart(partIndex)` | `void` | Remove a part from all setup stages |
| `technologistCom.DeletePartStage(partIdx, stageIdx, includingNext)` | `void` | Remove a part from the setup stage; `includingNext = true` also removes it from all stages after that one |
| `technologistCom.DeleteSetupStage(stageIndex)` | `void` | Remove a setup stage — only possible when there are no parts inside |
| `technologistCom.GetPartStageOperation(partIndex, stageIndex)` | `ComWrapper<ICamApiTechOperation>` | The operation-tree node of a part/stage combination (the part-stage object also implements `ICamApiTechOperation`); null wrapper if the combination does not exist |
| `technologistCom.CalculateToolpath(calcLinksBetweenOperations)` | `void` | Calculate toolpath of the current operation. Throws while a toolpath calculation runs, in a `ToolpathCalculated` handler too — see [Toolpath calculation as a running work](#toolpath-calculation-as-a-running-work) |
| `technologistCom.CalculateAllOperationsToolpath(calcLinksBetweenOperations)` | `void` | Calculate toolpaths of all operations of the project. Throws while a toolpath calculation runs, in a `ToolpathCalculated` handler too |
| `technologistCom.ResetToolpath()` | `void` | Reset toolpath of the current operation |
| `technologistCom.ResetAllOperationsToolpath()` | `void` | Reset toolpaths of all operations |
| `technologistCom.ResetToolpathLocked()` / `SetResetToolpathLocked(value)` | `bool` / `void` | Application-wide toolpath reset lock — see [below](#toolpath-reset-lock) |
| `technologistCom.SwitchOperationEnability()` | `void` | Toggle the `Enabled` state of the current operation |
| `technologistCom.GetActiveReorderingModeOfTechnology()` | `TCamApiReorderingMode` | Active mode when designing the technology |
| `technologistCom.GetActiveReorderingModeOfSimulation()` | `TCamApiReorderingMode` | Active mode when simulating the technology |
| `technologistCom.OperationCatalogList()` | `ComWrapper<ICamApiOperationCatalogList>` | Operation catalogs of the "New operation" window (see below) |
| `technologistCom.RegisterToolpathCalculatedHandler(handlerIdent, onCalculated)` / `UnregisterHandler(handlerIdent)` | `object` / `void` | Technologist events — see [below](#technologist-events) |

`TCamApiReorderingMode` values: `rmDesigned` (0) — original design order; `rmReordered` (1) — order reordered for optimisation.

**Direct access:** `CurrentOperation` is a read/write property (`SetCurrentOperation` sets it).

### Toolpath reset lock

`ICamApiTechnologist.ResetToolpathLocked` (helpers `technologistCom.ResetToolpathLocked()` /
`SetResetToolpathLocked(bool)`). While set, an operation's toolpath body and its `Calculated`
flag are held through a reset; links and simulation are still dropped and the body is recomputed
on the next calculation. A structural machine change and an explicit reset command override it.
The lock is **application-wide, not per operation**, and is persisted between sessions.

It supersedes `ICamApiTechOperation.ResetToolpathLocked`, which is obsolete: its getter reports
this same value and its setter does nothing.

### Toolpath calculation as a running work

`CalculateToolpath` and `CalculateAllOperationsToolpath` fail (`rsError`, the helpers throw) while a
toolpath calculation runs — also when called from a
`ToolpathCalculated` handler. The calculation is a work of the kind `"ToolpathCalculation"`
(`RunningWorkKind.ToolpathCalculation`) of `ICamApiRunningWorkManager`: follow it there and cancel it
from another thread with its `CancellationToken` — see [running-works.md](running-works.md).

A work of that kind also answers `ICamApiToolpathCalculationWork` (IDL library `CAMAPI.Technologist`):

| Helper method | Returns | Description |
|---|---|---|
| `workCom.AsToolpathCalculationWork()` (`RunningWorkHelper`) | `ComWrapper<ICamApiToolpathCalculationWork>` | The running work seen as a toolpath calculation |
| `calcWorkCom.GetOperationIds()` (`ToolpathCalculationWorkHelper`) | `ComWrapper<IListString>` | Identifiers of the operations of the calculation: of a top level work, the operations it calculates in their order; of a nested work, its one operation. The operations being calculated now are the running nested works. Whether an operation is calculated, tell `ICamApiTechOperation.Calculated` and `IsError` |

### Technologist events

Register through `ICamApiTechnologist.RegisterHandler(handlerIdent, handler, events, out status)`
/ `UnregisterHandler(handlerIdent, out status)`; the handler object implements
`ICamApiEventHandler` plus:

| Interface | Method | Fires |
|---|---|---|
| `ICamApiHandlerTechnologistOperationAdded` | `OperationAdded(handlerIdent, operation)` | Right after a new operation is added |
| `ICamApiHandlerTechnologistToolpathCalculated` | `ToolpathCalculated(handlerIdent, operation)` | Right after the body toolpath of any operation of the technology is (re)computed — whenever `ICamApiHandlerTechOperationToolpathCalculated` of that operation fires. Only a synchronous handler is accepted (`GetAsyncMode` returns `false`) |

```csharp
// field: keeps the handler alive while subscribed
_toolpathHandler = technologistCom.RegisterToolpathCalculatedHandler("MyPlugin.Toolpath", opCom =>
{
    // runs synchronously on the thread that calculated the toolpath;
    // opCom is disposed right after the callback returns
    Console.WriteLine("Calculated: " + opCom.FullName());
});

// later
technologistCom.UnregisterHandler("MyPlugin.Toolpath");
```

### Code example — create an operation and calculate all toolpaths

```csharp
using var technologistCom = projectCom.Technologist();

// Find the root operation id to place the new operation after it
using var rootCom = technologistCom.RootOperation();
string rootId = rootCom.Id();

// Create a waterline roughing operation after the root
using var newOpCom = technologistCom.CreateOperation("TSTRoughingWaterlineOp", rootId, "");
Console.WriteLine("Created operation: " + newOpCom.Id());

// Assign a tool
projectCom.SetOperationTool(newOpCom.Id(), "11");

// Calculate all toolpaths
technologistCom.ResetAllOperationsToolpath();
technologistCom.CalculateAllOperationsToolpath(calcLinksBetweenOperations: true);
```

### Code example — copy, export and import operations

```csharp
// Copy right after the source operation
using var copyCom = technologistCom.CopyOperation(newOpCom.Id());

// Save the operation (with its sub-tree) and bring it back at the end of the tree
technologistCom.ExportOperation(newOpCom.Id(), @"C:\Temp\roughing.eop");
using var insertedIdsCom = technologistCom.ImportOperation(@"C:\Temp\roughing.eop");
foreach (var id in insertedIdsCom.AsEnumerable())
{
    using var importedCom = technologistCom.GetOperationById(id);
    Console.WriteLine("Imported: " + importedCom.FullName());
}
```

**Reference examples:**
- [`Technologist/Operation/OperationNet/project/main/ExtensionCreateOperation.cs`](../../Technologist/Operation/OperationNet/project/main/ExtensionCreateOperation.cs)
- [`FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs)

---

## ICamApiOperationCatalog — "New operation" window catalogs

The **operation catalog** is the tree shown in the "New operation" window: named *operation configurations*, each a tree of **groups** and **operation** entries. The API lets a plugin read and edit that tree — reorder, rename, hide/show operations, add groups, and manage/import/export whole configurations.

**Access:** `technologistCom.OperationCatalogList()` → `ICamApiOperationCatalogList`.

### Object model

| Interface | Role |
|---|---|
| `ICamApiOperationCatalogList` | The set of named catalogs; the edit-batch entry point |
| `ICamApiOperationCatalog` | One named configuration; its item tree; activation |
| `ICamApiOperationCatalogItem` | A tree node — a group **or** an operation (see `Kind`) |
| `ICamApiOperationCatalogGroup` | Group facet (`Kind = ckGroup`) — has `IconFile` |
| `ICamApiOperationCatalogOperation` | Operation facet (`Kind = ckOperation`) — `TypeId`, `IsUserOperation` |
| `ICamApiOperationCatalogItemIterator` | Depth-first iterator over items |

`TCamApiOperationCatalogItemKind` values: `ckGroup` (0), `ckOperation` (1).

### ICamApiOperationCatalogList members

| Helper method | Description |
|---|---|
| `listCom.Count()` | Number of catalogs |
| `listCom.Catalog(i)` | Catalog by index in `[0, Count)` |
| `listCom.EnumerateCatalogs()` | Enumeration of `Catalog(0..Count-1)`. Unlike the iterator-based enumerations, it does **not** dispose the yielded wrappers — dispose each one yourself |
| `listCom.BeginUpdate()` / `listCom.EndUpdate()` | Batch edits — persist once at the outermost `EndUpdate` (nestable). Outside a pair each edit persists immediately |
| `listCom.CreateCatalog(name)` | New catalog as a copy of the active one |
| `listCom.DeleteCatalog(catalogCom)` | Delete a catalog |
| `listCom.Import(zipPath)` / `listCom.Export(catalogCom, zipPath)` | Import/export configurations as `.zip` |

### ICamApiOperationCatalog members

| Helper method | Description |
|---|---|
| `catalogCom.Id()` / `catalogCom.Name()` / `catalogCom.SetName(v)` | Identity and display name |
| `catalogCom.IsActive()` / `catalogCom.Activate()` | Query / make it the current configuration (**Direct access:** `IsActive` is read/write — set it to `true` to activate) |
| `catalogCom.GetItems()` / `catalogCom.EnumerateItems()` | Iterate items (groups and operations, depth-first); `EnumerateItems` disposes each yielded wrapper when the loop advances |
| `catalogCom.FindOperation(typeId)` | Operation entry for a type id anywhere in the tree (null wrapper if none) |
| `catalogCom.AddGroup(parentCom?, index, caption)` | Add a group under a parent (`null` = top level; out-of-range index = append) |
| `catalogCom.MoveItem(itemCom, newParentCom?, index)` | Reparent / reorder an item |
| `catalogCom.DeleteItem(itemCom)` | Delete a group or a user-operation entry (standard operation entries cannot be deleted) |

### ICamApiOperationCatalogItem members

| Helper method | Description |
|---|---|
| `itemCom.Id()`, `itemCom.Kind()`, `itemCom.Order()` | Identity, group/operation kind, sort key |
| `itemCom.Caption()` / `itemCom.SetCaption(v)` | Localized caption. Settable for groups; for operations it is derived from the type |
| `itemCom.Visible()` / `itemCom.SetVisible(v)` | Visibility in the "New operation" window |
| `itemCom.Parent()` | Parent item (null wrapper for a top-level item) |
| `itemCom.AsGroup()` / `itemCom.AsOperation()` | QI-cast to the facet matching `Kind` (null wrapper otherwise) |
| `groupCom.IconFile()` / `groupCom.SetIconFile(v)` | Group icon (aliased path) |
| `operationCom.TypeId()`, `operationCom.IsUserOperation()` | The referenced operation type id (or the user operation id when `IsUserOperation` is `true`); whether the entry references a user operation |

### Code example — add a group and hide an operation

```csharp
using var technologistCom = projectCom.Technologist();
using var catalogListCom  = technologistCom.OperationCatalogList();
using var catalogCom      = catalogListCom.Catalog(0);   // or find the active one

catalogListCom.BeginUpdate();
try
{
    // Add a new top-level group
    using var groupCom = catalogCom.AddGroup(null, int.MaxValue, "My plugin operations");

    // Hide every operation entry of a given type
    foreach (var itemCom in catalogCom.EnumerateItems())   // itemCom is disposed by the enumerator
    {
        if (itemCom.Kind() == TCamApiOperationCatalogItemKind.ckOperation)
        {
            using var opCom = itemCom.AsOperation();
            if (opCom.TypeId() == "TSTRoughingWaterlineOp")
                itemCom.SetVisible(false);
        }
    }
}
finally
{
    catalogListCom.EndUpdate();   // persists the whole batch at once
}
```

Helpers: `OperationCatalogListHelper`, `OperationCatalogHelper`, `OperationCatalogItemHelper`, `OperationCatalogItemIteratorHelper`.

---

## ICamApiTechOperation

**Purpose.** Represents one node in the technology tree — either a leaf machining
operation or a group.  Provides read/write access to its name, XML properties, tool,
status flags, model formers, approach/retract rules, and more.

### How to obtain

- From `ICamApiTechnologist`: `technologistCom.CurrentOperation()`, `technologistCom.RootOperation()`,
  `technologistCom.GetOperationById(id)`, `technologistCom.CreateOperation(...)`
- From an iterator: `iteratorCom.InvokeAndWrap(it => it.Current())`, or the `AsEnumerable()` /
  `EnumerateOperations(mode)` enumerations

### Key methods — .NET helper syntax

| Helper method | Returns | Description |
|---|---|---|
| `operationCom.Id()` | `string` | Unique identifier of the operation |
| `operationCom.OperationType()` | `string` | Type identifier of the operation, e.g. `"TSTWaterlineOp"` |
| `operationCom.IsGroup()` | `bool` | `true` if the operation is any kind of group and can have child operations |
| `operationCom.UsesCSType(csType)` | `bool` | The operation works in a coordinate system of this `TCamApiOperationCSType` kind. An operation works in one kind; a group works in the kinds of its operations, so an empty group works in none |
| `operationCom.Name()` | `string` | Display name |
| `operationCom.SetName(value)` | `void` | Rename the operation |
| `operationCom.Notes()` / `SetNotes(value)` | `string` | Free-form multi-line user notes |
| `operationCom.ChannelIndex()` | `int` | Zero-based simulator channel the operation is assigned to (always 0 on single-channel machines) |
| `operationCom.FullName()` | `string` | Slash-separated full name including parent groups |
| `operationCom.Units()` | `TSTSystemUnits` | Measurement units of the operation |
| `operationCom.LCS()` | `TST3DMatrix` | Local coordinate system of the operation |
| `operationCom.PartIndex()` | `int` | Index of the part (inside the technologist) the operation relates to |
| `operationCom.SetupStageIndex()` | `int` | Index of the setup stage (inside the technologist) the operation relates to |
| `operationCom.Enabled()` | `bool` | `false` means the operation is blocked from calculation |
| `operationCom.Calculated()` | `bool` | Toolpath has been calculated |
| `operationCom.Simulated()` | `bool` | The operation has been simulated |
| `operationCom.IsError()` | `bool` | Error in calculating the toolpath or in simulation |
| `operationCom.IsRapidError()` | `bool` | "Contact with workpiece on rapid feed" — the tool engages the workpiece at rapid feed |
| `operationCom.IsHolderError()` | `bool` | "Contact workpiece with holder" — the holder, not the cutting edge, touches the workpiece |
| `operationCom.IsCompensationError()` | `bool` | "Radius compensation value is too much" (G41/G42 exceeds the limit) |
| `operationCom.IsPlungeError()` | `bool` | "The ramp angle too high" — plunge steeper than the strategy allows |
| `operationCom.IsTravelError()` | `bool` | "Axis travel over the limits" |
| `operationCom.IsCollisionError()` | `bool` | "Collision of machine nodes" |
| `operationCom.IsGougeError()` | `bool` | "Gouge of the part" — overcut outside the intended toolpath region |
| `operationCom.IsToolOverloadError()` | `bool` | "Tool overload" — cutting load exceeds the configured limit |
| `operationCom.IsTurnDirectionError()` | `bool` | "Inappropriate tool and spindle rotation direction" |
| `operationCom.IsMachiningResultCalculated()` | `bool` | The machining result is calculated for this operation |
| `operationCom.NeedDeleteChips()` | `bool` | `true` if chips need to be deleted before this operation |
| `operationCom.OperationTag()` / `SetOperationTag(value)` | `string` | Invisible text tag, empty by default; free for your own use (ENCY does not use it) |
| `operationCom.HasToolpath()` | `bool` | `true` if the operation has its own calculated toolpath that can be exported (groups return `false`; uncalculated return `false`) |
| `operationCom.ExportToolpath(receiver)` | `void` | Stream the toolpath to an `ICamApiExportToolpathReceiver` implementation |
| `operationCom.GetParentOperation(mode)` | `ComWrapper<ICamApiTechOperation>` | Parent node in the tree for the given `TCamApiReorderingMode` |
| `operationCom.GetFirstChildOperation(mode)` | `ComWrapper<ICamApiTechOperation>` | First child for the given mode (or null) |
| `operationCom.GetNextSiblingOperation(mode)` | `ComWrapper<ICamApiTechOperation>` | Next sibling for the given mode (or null) |
| `operationCom.GetTimeStatistics()` | `TCamApiTechOperationTimeStatistics` | Rapid / idle / work / auxiliary time in seconds — see [Toolpath statistics](#toolpath-statistics) |
| `operationCom.GetBlocksStatistics()` | `TCamApiTechOperationBlocksStatistics` | Count of lines, arcs, multi-gotos, feed blocks, total blocks |
| `operationCom.GetLengthStatistics()` | `TCamApiTechOperationLengthStatistics` | Lengths of work / rapid / return / engage / retract / plunge / … moves |
| `operationCom.GetVolumeStatistics()` | `TCamApiTechOperationVolumeStatistics` | Workpiece and machining-result volumes, volume removal rate |
| `operationCom.GetStocks()` | `TCamApiTechOperationStocks` | Machining allowances: profile, axial, radial |
| `operationCom.GetFeedValue(feedType)` / `SetFeedValue(…)` / `SetFeedOutputMeasurement(…)` | | Feeds — see [Feeds](#feeds) |
| `operationCom.GetCoolantTubesCount()` / `GetCoolantTubeInfo(i)` / `GetCoolantTubeState(i)` / `SetCoolantTubeState(i, on)` | | Coolant — see [Coolant tubes](#coolant-tubes) |
| `operationCom.GetSpindleState()` / `SetSpindle…` | | Spindle — see [Spindle state](#spindle-state) |
| `operationCom.ToolEntity()` | `ComWrapper<ICamApiMachiningTool>` | Machining tool of the operation; cast it to other interfaces depending on the tool type |
| `operationCom.XMLProp()` | `ComWrapper<IST_XMLPropPointer>` | The operation's XML property tree — see [Reading and writing XML properties](#reading-and-writing-xml-properties) |
| `operationCom.SaveToXmlProp()` | `ComWrapper<IST_XMLPropPointer>` | Operation properties saved to an XML structure |
| `operationCom.LoadFromXmlProp(xmlProp)` | `void` | Update the operation properties from XML — its own `XMLProp` or the `XMLProp` of another operation |
| `operationCom.GetPropIterator(pageId)` | `ComWrapper<IST_CustomPropIterator>` | Iterate the typed properties of the operation on a given page |
| `operationCom.ApproachRule()` | `string` | Approach move before the operation start — see [Approach and return rules](#approach-and-return-rules) |
| `operationCom.SetApproachRule(value)` | `void` | Set the approach move rule |
| `operationCom.ReturnRule()` | `string` | Return move after the operation end |
| `operationCom.SetReturnRule(value)` | `void` | Set the return move rule |
| `operationCom.ApproachCalculated()` | `bool` | The approach move has been calculated |
| `operationCom.ReturnCalculated()` | `bool` | The return move has been calculated |
| `GetApproachRuleIsCustom` / `SetApproachRuleIsCustom`, `GetReturnRuleIsCustom` / `SetReturnRuleIsCustom` | | The approach / return transition as an editable command list. No helper — see [Custom approach/return as a command list](#custom-approachreturn-as-a-command-list) |
| `operationCom.Machine()` | `ComWrapper<ICamApiMachine>` | Machine instance |
| `operationCom.MachineConfiguration()` | `ComWrapper<ICamApiMachineConfiguration>` | Machine configuration for the operation — see [tools-machine.md](tools-machine.md#icamapimachineconfiguration) |
| `operationCom.InitMachineEvaluator(evaluatorCom)` | `void` | Initialize a machine evaluator (`ICamApiMachineEvaluator`, see [tools-machine.md](tools-machine.md#icamapimachineevaluator)) to the state of this operation |
| `operationCom.WorkpieceCoordinateSystem()` | `ComWrapper<ICamApiWorkpieceCoordinateSystem>` | Workpiece coordinate system of the operation |
| `operationCom.ModelFormerJobAssignment()` | `ComWrapper<ICamApiModelFormer>` | Model formers of the job assignment (for drilling operations — their holes) |
| `operationCom.ModelFormerPart()` | `ComWrapper<ICamApiModelFormer>` | Model formers of the part |
| `operationCom.ModelFormerWorkpiece()` | `ComWrapper<ICamApiModelFormer>` | Model formers of the operation's **workpiece** (stock). `ModelFormerWorkpiece().GetBoundingBox(lcs)` gives the workpiece box in the given coordinate system |
| `operationCom.ModelFormerRestrictions()` | `ComWrapper<ICamApiModelFormer>` | Model formers of the restrictions |
| `operationCom.ModelFormerFixtures()` | `ComWrapper<ICamApiModelFormer>` | Model formers of the fixtures |
| `operationCom.ModelFormerHoles()` | `ComWrapper<ICamApiModelFormer>` | Plunge points of the operation: pre-drilled holes the tool enters the material through instead of the plunge strategy. Holes are added through `ICamApiModelFormerWithHoles`. Null wrapper when the operation does not take plunge points; the holes of drilling operations are their job assignment (`ModelFormerJobAssignment`) |
| `operationCom.Technologist()` | `ComWrapper<ICamApiTechOperationOwner>` | Owning technologist; cast it to `ICamApiTechnologist` (`ownerCom.AsInstanceOf<ICamApiTechnologist>()`) |
| `operationCom.McdTree()` / `RecoveryMcdTree()` | `ComWrapper<ICamApiMcdTree>` | Machine-side toolpath tree — see [MCD tree](#mcd-tree-machine-side-cldata) |
| `operationCom.GetUserParameters()` | `ComWrapper<ICamApiUserParametersList>` | Header/tail template parameters — see [User parameters](#user-parameters) |
| `operationCom.RevertToCalculatedInputs()` and related | | See [Reverting to the calculated inputs](#reverting-to-the-calculated-inputs) |
| `operationCom.GetRedundantAxesOptimizer()` | `ComWrapper<ICamApiRedundantAxesOptimizer>` | See [Redundant axes optimizer](#redundant-axes-optimizer--icamapiredundantaxesoptimizer) |
| `operationCom.GetVolumeRemovalGraph()` | `ComWrapper<ICamApiVolumeRemovalGraph>` | Material removal along the operation time: removed volume, feed, spindle speed, power and torque. Throws for a group of operations — see [Material removal graph](#material-removal-graph--icamapivolumeremovalgraph) |
| `operationCom.AsWithGCode()` | `ComWrapper<ICamApiTechOperationWithGCode>` | G-code based operations only — see [below](#g-code-based-operations--icamapitechoperationwithgcode) |
| `RegisterHandler(handlerIdent, handler, events, out status)` / `UnregisterHandler(handlerIdent, out status)` | | Operation events; no helpers — see [Operation events](#operation-events) |
| `GetOperationDefaults()` | `string` | JSON path→value map of defaults the operation materialised at creation that diverge from the schema/formula default (empty when none). No helper — `operationCom.Invoke(op => op.GetOperationDefaults())` |
| `ResetToolpathLocked` | `bool` | **Obsolete.** The lock is application-wide: use [`technologistCom.ResetToolpathLocked()` / `SetResetToolpathLocked(value)`](#toolpath-reset-lock). The operation's getter reports the application-wide value, its setter does nothing (the helpers `operationCom.ResetToolpathLocked()` / `SetResetToolpathLocked()` are marked `[Obsolete]`) |

The model formers are detailed in
[nc-simulation.md](nc-simulation.md#icamapimodelformer-family--geometry-model-assignment).

**`TCamApiOperationCSType`:** `ocsMill` (0) — milling coordinate system; `ocsLathe` (1) — turning
coordinate system.

### Approach and return rules

`ApproachRule` / `ReturnRule` (helpers `ApproachRule()` / `SetApproachRule(value)`,
`ReturnRule()` / `SetReturnRule(value)`) take either a reference to a rule or a custom rule as
text.

**A reference to a rule:**

| Value | Approach (`ApproachRule`) | Return (`ReturnRule`) |
|---|---|---|
| `[AUTO]` | Avoid collisions | Avoid collisions |
| `[FromPrev]` | Approach from the previous position | Retract to the root position |
| `[FromRoot]` | Approach from the root position | Retract to the safe position |
| `[SHORT]` | Short approach | Short retract |
| `[Default]` | Default approach | Default retract |

`[Default]` stays `[Default]` in the operation; the actual rule is resolved from the neighbouring
operations when the transition is calculated.

**A custom rule as text** — a CLData line, for example `G53 Z(500)`, or for a robot
`G53 A1(1) A2(28) A3(128) A4(180) A5(112) A6(0)` (PHYSICGOTO by machine axes).

```csharp
opCom.SetApproachRule("[AUTO]");
opCom.SetReturnRule("G53 Z(500)");
opCom.SetApproachRule("G53 A1(1) A2(28) A3(128) A4(180) A5(112) A6(0)");
```

- The new rule goes into the operation at once; an operation that is already calculated
  rebuilds that transition at once.
- Text that does not parse as a rule (an unclosed parenthesis, unknown words) is not set: the
  previous rule stays and the error is written to the CAM log. The setter raises no exception
  and has no status.

> **ENCY 3.4.1.** Neither `ApproachRule` / `ReturnRule` nor the command list below sets a custom
> rule there — write it into the operation's XML properties: `Leads.AppRetGroup.Return.Rule`
> for the return, `Leads.AppRetGroup.Approach.Rule` for the approach (see
> [Reading and writing XML properties](#reading-and-writing-xml-properties)):
>
> ```csharp
> using var xmlPropCom = opCom.XMLProp();
> xmlPropCom.SetStr("Leads.AppRetGroup.Return.Rule", "G53 Z(500)");
> opCom.LoadFromXmlProp(xmlPropCom);
> ```

### Custom approach/return as a command list

Instead of hand-building the CLData string, a custom transition can be edited structurally —
as an ordered list of commands, each a position type plus per-axis values. This is the same
model the operation's Approach/Return UI edits.

There is no helper for these interfaces — use `Invoke`:

```csharp
static void Check(TResultStatus status)
{
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
}

// Seeded from the current approach regardless of whether it is already custom
bool wasCustom = operationCom.Invoke(op =>
{
    var isCustom = op.GetApproachRuleIsCustom(out var rule, out var status);
    Check(status);

    using var ruleCom = ComWrapper.Create(rule);
    using var cmdCom = ruleCom.InvokeAndWrap(r =>
        (r.AddCommand(TCamApiApproachReturnPositionType.aprtGoto, out var s), s));

    cmdCom.Invoke(c =>
    {
        c.SetAxisValue(2, 50.0, out var s1);   // Z = 50
        Check(s1);
        c.SetAxisAuto(0, out var s2);          // X from the operation's final position
        Check(s2);
    });

    op.SetApproachRuleIsCustom(rule, out var setStatus);
    Check(setStatus);
    return isCustom;
});
```

`GetApproachRuleIsCustom` / `GetReturnRuleIsCustom` return **whether** the transition is
currently custom, and always hand back a rule seeded from the current transition — so the
same call works for "edit the existing custom rule" and "start from what Auto produced".

The order is `Get…RuleIsCustom` → edit the commands (`Clear`, `AddCommand`, `SetAxisValue` /
`SetAxisAuto` / `SetAxisUnset`) → `Set…RuleIsCustom`. Call `Set…RuleIsCustom` **after** the
edits: edits without it show when the commands are read back, but reach neither the rule of the
operation nor the calculation. `Set…RuleIsCustom` puts the rule into the operation at once, and
an operation that is already calculated rebuilds that transition at once. It takes only the rule
returned by the same operation for the same transition; any other rule fails through
`ResultStatus`.

**`ICamApiApproachReturnRule`:** `GetCommandCount`, `GetCommand(index)`,
`AddCommand(positionType)` (appends, returns the new command), `DeleteCommand(index)`, `Clear`.

**`ICamApiApproachReturnCommand`:** `GetPositionType` / `SetPositionType`, `GetAxisCount`,
and per-axis `GetAxisId`, `GetAxisKind`, `GetAxisMode`, `GetAxisValue`, `SetAxisValue`,
`SetAxisAuto`, `SetAxisUnset`.

**`TCamApiApproachReturnPositionType`:**

| Value | Meaning |
|---|---|
| `aprtGoto` (0) | Point in geometric axes (X, Y, Z) |
| `aprtMultiGoto` (1) | Point with full orientation in geometric machine axes |
| `aprtPhysicGoto` (2) | Output in physical machine axes (robot joints) — avoids singularities |
| `aprtLcsOn` (3) | Turn the local coordinate system on |
| `aprtStartLcsOn` (4) | Turn the LCS on at the first point |
| `aprtLcsOff` (5) | Turn the LCS off |
| `aprtStop` (6) | Stop (M00) |
| `aprtOptionalStop` (7) | Optional stop (M01) |
| `aprtTcpmOn` (8) | Turn TCPM on — **added automatically only** |
| `aprtTcpmOff` (9) | Turn TCPM off — **added automatically only** |

**`TCamApiApproachReturnAxisMode`:** `aamUnset` (0) — undefined, value taken from the current
machine state; `aamValue` (1) — fixed manual value; `aamAuto` (2) — taken from the
operation's final position.

**`TCamApiApproachReturnAxisKind`:** `akSpatial` (0) — geometric X/Y/Z, GOTO only;
`akLinear` (1) — machine linear axis; `akRotary` (2) — machine rotary axis; `akOther` (3) —
axis outside the current tool-workpiece chain.

> **The axis set depends on the position type**: 3 spatial axes for `aprtGoto`, the machine's
> axes for `aprtMultiGoto`/`aprtPhysicGoto`, and none for the LCS/Stop/TCPM types.
> `SetPositionType` **rebuilds** the command's axis set, so set the type first and only then
> the axis values — and re-read `GetAxisCount` after changing it.

> `aprtTcpmOn`/`aprtTcpmOff` are inserted by the engine; passing them to `AddCommand` is
> rejected through `ResultStatus`.

> These interfaces report every failure through their `out ResultStatus` and never raise
> across the COM boundary — check it rather than relying on an exception.

### Reading and writing XML properties

The `XMLProp` property returns the operation's own `IST_XMLPropPointer` — the values of the
XML file describing the operation. Writes land in that tree; the IDL states that
`LoadFromXmlProp` is the call that **applies** the changes to the operation, so pass the edited
prop back after a batch of edits:

```csharp
using var xmlPropCom = operationCom.XMLProp();

// Read
bool   isRoughing = xmlPropCom.Bol("Roughing");
string strategy   = xmlPropCom.Str("Strategy");
int    stepCount  = xmlPropCom.Int("StepCount");
double stepSize   = xmlPropCom.Flt("RoughingStep");

// Write
xmlPropCom.SetBol("Roughing", true);
xmlPropCom.SetStr("Strategy", "Equidistant");
xmlPropCom.SetInt("StepCount", 8);
xmlPropCom.SetStr("UniteType", "ByLevel");
xmlPropCom.SetFlt("RoughingStep", 10.0);

// Apply the edits to the operation
operationCom.LoadFromXmlProp(xmlPropCom);
```

> **`LoadFromXmlProp` reloads the whole operation from the XML.** Typed edits made through the
> operation's own members after you took `XMLProp` are overwritten by the values in the tree. Either
> make all edits through `XMLProp` and call `LoadFromXmlProp` once, or call `LoadFromXmlProp` first
> and make the typed edits after it.

Helpers on `ComWrapper<IST_XMLPropPointer>` (`XMLPropPointerHelper`):

| Helper | .NET type | Description |
|---|---|---|
| `Bol(name)` / `SetBol(name, value)` | `bool` | Boolean value |
| `Int(name)` / `SetInt(name, value)` | `int` | Integer value |
| `Flt(name)` / `SetFlt(name, value)` | `double` | Floating-point value |
| `Str(name)` / `SetStr(name, value)` | `string` | String value |
| `Arr(name)` | `ComWrapper<IST_XMLPropArray>` | Array property |
| `PropExists(name)` | `bool` | Whether the property exists |

The getters and setters above **throw when the property does not exist**; each has an overload
with a trailing `ignoreMissing` flag (`Bol(name, true)` returns `false`, `SetBol(name, value, true)`
skips, `Arr(name, true)` returns a null wrapper). Inside `xmlPropCom.Invoke(x => …)` the raw
indexers `x.Bol[name]`, `x.Int[name]`, `x.Flt[name]`, `x.Str[name]`, `x.Arr[name]` are available.

To copy properties from one operation to another:

```csharp
// Save from source
using var savedXml = sourceOpCom.SaveToXmlProp();

// Apply to destination
destOpCom.LoadFromXmlProp(savedXml);
```

**Direct access (IDL):** `ICamApiTechOperation.XMLProp` (property), `LoadFromXmlProp(xmlProp, out status)`, `SaveToXmlProp(out xmlProp, out status)`.

### Feeds

Per-operation feed values for each feed type (`TFeedTypeFlag`: `affWorking`, `affRapid`,
`affPlunge`, `affEngage`, `affRetract`, `affReturn`, `affApproach`, … — full list in
[nc-simulation.md](nc-simulation.md#feed-commands)) can be read and written with a
measurement-aware API. `GetFeedValue` returns the value in all units, recalculated by spindle
speed, tool teeth count and working feed; it returns zero values if the feed type is not
applicable.

```csharp
// Read the working feed value
TCamApiFeedInfo info = opCom.GetFeedValue(TFeedTypeFlag.affWorking);
Console.WriteLine($"{info.Measurement}: perMin={info.ValuePerMinute}, perRev={info.ValuePerRevolution}");

// Set working feed to 250 mm/min, letting ENCY recalculate other measurements
opCom.SetFeedValue(TFeedTypeFlag.affWorking, TCamApiFeedMeasurement.cfmPerMinute, 250.0);

// Change the units the feed is output in CLData (no recalculation)
opCom.SetFeedOutputMeasurement(TFeedTypeFlag.affWorking, TCamApiFeedMeasurement.cfmPerRevolution);
```

**`TCamApiFeedMeasurement`:** `cfmPerMinute` (0) — mm/min or inch/min (G94) · `cfmPerRevolution` (1) —
mm/rev or inch/rev (G95) · `cfmPerTooth` (2) — mm/tooth · `cfmPercentage` (3) — percentage of the
working feed · `cfmRapid` (4) — rapid traverse (used when the feed can be rapid).

**`TCamApiFeedInfo` fields:** `Measurement` (units selected for the feed in the operation),
`ValuePerMinute`, `ValuePerRevolution`, `ValuePerTooth`, `ValuePercent`. Unselected units are
recalculated; `0` means the value cannot be calculated.

### Coolant tubes

Coolant configuration is per-machine (the machine declares up to 20 coolant tubes); the operation stores on/off state per tube.

```csharp
int tubeCount = opCom.GetCoolantTubesCount();
for (int i = 0; i < tubeCount; i++)
{
    TCamApiCoolantTubeInfo info = opCom.GetCoolantTubeInfo(i);   // Name, Available
    bool on = opCom.GetCoolantTubeState(i);
    Console.WriteLine($"[{i}] {info.Name} available={info.Available} on={on}");
}

// Turn on tube 0 for the operation
opCom.SetCoolantTubeState(0, true);
```

**`TCamApiCoolantTubeInfo` fields:** `Name` — display name of the tube (from the machine
configuration); `Available` — whether the tube is available on the current machine.

### Spindle state

```csharp
TCamApiSpindleState state = opCom.GetSpindleState();
// state.RotationMode: ssrmOff | ssrmRPM | ssrmCSS
// state.RPMValue, SurfaceSpeedValue, MaxRPMValue
// state.RotationDirection: srdForward | srdReverse
// state.Range (0 = automatic gearbox)

opCom.SetSpindleRotationsToRPM(12000);          // constant RPM (G97)
// or opCom.SetSpindleRotationsToCSS(300);      // constant surface speed (G96)
// or opCom.SetSpindleRotationsToOff();
opCom.SetSpindleRotationDirection(TCamApiSpindleRotationDirection.srdForward);
opCom.SetSpindleMaxRPMValue(15000);             // maximal RPM for the CSS mode
opCom.SetSpindleGearBoxRange(0);                // 0 = automatic
// opCom.SetSpindleRotationByDefault();         // reset spindle rotation to the default value
```

**`TCamApiSpindleState` fields:** `RotationMode` (`TCamApiSpindleSpeedRotationMode`),
`SurfaceSpeedValue` (CSS mode; m/min or ft/min depending on the current units system),
`MaxRPMValue` (maximal RPM for the CSS mode), `RPMValue` (RPM mode), `RotationDirection`
(`TCamApiSpindleRotationDirection`), `Range` (gear box range number, 0 = automatic).

**`TCamApiSpindleSpeedRotationMode`:** `ssrmOff` (0) — spindle off; `ssrmRPM` (1) — constant RPM
(G97); `ssrmCSS` (2) — constant surface speed (G96).

**`TCamApiSpindleRotationDirection`:** `srdForward` (0) — CW, M03; `srdReverse` (1) — CCW, M04.

### Toolpath export and navigation

```csharp
if (opCom.HasToolpath())
    opCom.ExportToolpath(new MyCLDReceiver());   // implements ICamApiExportToolpathReceiver

// Tree navigation without going through the technologist iterator
using var parentCom  = opCom.GetParentOperation(TCamApiReorderingMode.rmDesigned);
using var childCom   = opCom.GetFirstChildOperation(TCamApiReorderingMode.rmDesigned);
using var siblingCom = opCom.GetNextSiblingOperation(TCamApiReorderingMode.rmDesigned);
```

The receiver interfaces are described in
[nc-simulation.md](nc-simulation.md#icamapiexporttoolpathreceiver--consuming-an-exported-toolpath).
**Reference example:** [`Project/ExtensionUtilityExportInformationNet/project/main/Helpers/SaveHelper/ToolpathSaveHelper.cs`](../../Project/ExtensionUtilityExportInformationNet/project/main/Helpers/SaveHelper/ToolpathSaveHelper.cs)

### Toolpath statistics

`GetTimeStatistics`, `GetBlocksStatistics`, `GetLengthStatistics` return zero values if the
toolpath is not calculated. For time statistics, a group or the root operation sums its children,
and the total time is the sum of the four fields.

```csharp
var t = opCom.GetTimeStatistics();   // TCamApiTechOperationTimeStatistics
var b = opCom.GetBlocksStatistics(); // TCamApiTechOperationBlocksStatistics
var l = opCom.GetLengthStatistics(); // TCamApiTechOperationLengthStatistics
double totalSeconds = t.RapidTime + t.IdleWorkTime + t.EffectiveWorkTime + t.AuxiliaryTime;
```

| Record | Fields |
|---|---|
| `TCamApiTechOperationTimeStatistics` | `RapidTime`, `IdleWorkTime`, `EffectiveWorkTime`, `AuxiliaryTime` (seconds) |
| `TCamApiTechOperationBlocksStatistics` | `Lines`, `Arcs`, `MultiGoTo`, `Feeds`, `TotalBlocks` |
| `TCamApiTechOperationLengthStatistics` | `WorkLength`, `RapidLength`, `ReturnLength`, `NextLength`, `FirstLength`, `EngageLength`, `RetractLength`, `PlungeLength`, `FinishLength`, `ApproachLength`, `ApproachFromSafeLength`, `ReturnToSafeLength`, `TransitionOnSafeLength`, `LongNextLength` |

**Reference example:** [`Project/ExtensionUtilityExportInformationNet/project/main/Helpers/SaveHelper/OperationSaveHelper.cs`](../../Project/ExtensionUtilityExportInformationNet/project/main/Helpers/SaveHelper/OperationSaveHelper.cs)

### Volume and stock statistics

```csharp
var v = opCom.GetVolumeStatistics(); // TCamApiTechOperationVolumeStatistics
// v.WorkpieceVolume    — workpiece solid volume
// v.MachResultVolume   — machining-result solid volume
// v.VolumeRemovalRate  — removed material volume per unit of effective work time (VRR)
// all zero if the corresponding ModelFormer has no solids

var s = opCom.GetStocks();           // TCamApiTechOperationStocks
// s.Profile — along-profile / general scalar machining allowance
// s.Axial   — axial stock  (0 if the operation type has no per-axis stocks)
// s.Radial  — radial stock (0 if the operation type has no per-axis stocks)
// zero values for group operations
```

Per-axis stocks exist for operations such as turning and waterline; for turning, `Profile` is the
profile allowance.

`VolumeRemovalRate` is one figure for the whole operation. The removal along the operation time —
interval by interval, with feed, spindle speed, power and torque — is the
[material removal graph](#material-removal-graph--icamapivolumeremovalgraph).

### MCD tree (machine-side CLData)

After an operation is calculated, its toolpath projected onto the machine kinematics is
available as an **MCD tree** — the same tree the user sees in the simulation panel.
`operationCom.McdTree()` is the primary toolpath; `operationCom.RecoveryMcdTree()` is the
toolpath restored from post-processed NC text by reverse interpretation (used when simulating by
G-code). `McdTree()` returns a wrapper around `nil` for groups and uncalculated operations
(`HasToolpath = false`), `RecoveryMcdTree()` when the recovery toolpath is not available — check
`.IsNull`.

Each `ICamApiMcdNode` exposes (helpers of `McdNodeHelper`):

| Helper method | Returns | Description |
|---|---|---|
| `nodeCom.Caption()` | `string` | Caption of the node as shown in the simulation tree |
| `nodeCom.Info()` | `string` | Per-type detail — the last point coordinates of a GOTO, CIRCLE/CYCLE/PPRINT parameters; empty when none. The same text as the simulation tree tooltip |
| `nodeCom.IsError()` | `bool` | Any simulation error on the node: gouge, collision, holder contact, plunge angle, axis travel, rapid contact, compensation, tool overload, turn direction. The operation's `Is…Error` properties aggregate them over all nodes |
| `nodeCom.CommandCode()` | `TCLDataCommandCode` | Code of the CLData command the node stands for: `cmdGoTo` for a linear move, `cmdCircle` for an arc, `cmdMultiGoto` and `cmdMultiArc` for their multi-axis forms, and so on; `cmdNone` for a node that is not a CLData command. Whether a move is rapid is told by the feed mode of the channel (`ICamApiMachineEvaluator.GetChannelFeed`). Values: [nc-simulation.md](nc-simulation.md#tcldatacommandcode) |
| `nodeCom.Simulated()` | `bool` | The stock simulation, fast or smooth, has processed the node. A reset of the simulation statuses clears it — for example a recalculation of the operation, or a fuller check switched on in the simulation settings for the nodes simulated with a weaker one; after `ICamApiSimulator.ResetSimulationResults` it may stay. A structure node with no nodes inside (an empty approach or return) is simulated from the start |
| `nodeCom.RemovedMaterial()` | `bool` | The stock simulation found that the tool removed material on this move or drilling cycle; a touch of the tool holder counts too. `false` for other nodes and before the node is simulated; a cycle that consists of moves tells it on its moves. A rapid move into the material is also a rapid error (`IsError`). Each simulation run adds the moves it finds to those found before, until the simulation statuses are reset (see `Simulated`); fast and smooth simulation may differ on short moves |

The tree is walked with a depth-first iterator whose shape matches the geometry-tree iterator
(helpers `MoveToChild()` / `MoveToSibling()` / `MoveToParent()` / `Current()` / `Reset()`),
plus `AsEnumerable()` for a flat walk. `Current` returns `nil` when the tree is empty or the
iterator was invalidated by a recalculation.

```csharp
using var mcdTreeCom = opCom.McdTree();
if (!mcdTreeCom.IsNull)
{
    using var iterCom = mcdTreeCom.GetNodes();      // positioned at root
    foreach (var nodeCom in iterCom.AsEnumerable()) // node auto-disposed each iteration
    {
        if (nodeCom.IsNull)
            continue;
        if (nodeCom.IsError())
            Console.WriteLine($"[ERR] {nodeCom.Caption()}  {nodeCom.Info()}");
    }
}
```

**Reference example:** [`GCodeGeneration/AptArcsNet/project/main/Service/AptArcsService.cs`](../../GCodeGeneration/AptArcsNet/project/main/Service/AptArcsService.cs)

### User parameters

`operationCom.GetUserParameters()` returns a live, editable `ICamApiUserParametersList` of
name/value/comment string triples used in the operation's header/tail templates. Changes are
written straight into the operation and saved with the project. It returns a
wrapper around `nil` (no error) for operations that have no MCD template — groups, the root
operation, and toolpath-less types — so check `.IsNull`.

| List helper | Description |
|---|---|
| `listCom.Count()` | Number of parameters |
| `listCom.GetItem(i)` | Parameter at index `0..Count-1`; throws when the index is out of range |
| `listCom.FindByName(name)` | Parameter by name, or a wrapper around `nil` (check `.IsNull`) |
| `listCom.IndexOf(name)` | Index of a parameter, or `-1` |
| `listCom.Add(name, value, comment="")` | Add, or update value/comment if the name exists; returns the parameter |
| `listCom.Delete(name)` | Remove by name; `false` if absent |
| `operationCom.UpsertUserParameterValue(name, value)` | Operation-level helper: update the value of an existing parameter (its comment is kept) or create it; does nothing when the operation has no list |

A parameter exposes `Name()` (read-only identity), `Value()`/`SetValue()`, and
`Comment()`/`SetComment()` (empty if none).

```csharp
using var paramsCom = opCom.GetUserParameters();
if (!paramsCom.IsNull)
{
    using var addedCom = paramsCom.Add("BATCH", "42", "parts per run");
    for (int i = 0; i < paramsCom.Count(); i++)
    {
        using var pCom = paramsCom.GetItem(i);
        Console.WriteLine($"{pCom.Name()} = {pCom.Value()}  // {pCom.Comment()}");
    }
}
```

**Reference example:** [`Technologist/Operation/OperationUserParametersNet/project/main/OperationUserParameters.cs`](../../Technologist/Operation/OperationUserParametersNet/project/main/OperationUserParameters.cs)

### Reverting to the calculated inputs

When an operation is calculated, ENCY captures its inputs. If the inputs are edited afterwards
while the toolpath lags behind them, they can be restored so the computed toolpath stays valid
without a recalculation — the Revert button and the per-row Revert command of the UI.

| Helper method | Description |
|---|---|
| `operationCom.RevertToCalculatedInputsAvailable()` | `true` when a calculated-input snapshot exists, the current inputs differ from it, **and** the toolpath lags behind them. With the application-wide [toolpath reset lock](#toolpath-reset-lock) off, an edit resets the toolpath at once, so there is nothing to revert to and this stays `false` |
| `operationCom.RevertToCalculatedInputs()` | Restore all inputs to the captured state. Throws when no calculated state has been captured yet |
| `operationCom.IsInputPathRevertable(path)` | `true` when the input named by `path` differs from the captured state and the toolpath lags behind (same lock precondition) |
| `operationCom.RevertInputPathToCalculatedInputs(path)` | Restore a single input, leaving the other edited inputs alone. `path` is dotted and relative to the operation properties root, e.g. `"Feeds.Working"`. Throws when no calculated state is captured or the path does not name an input of this operation |

```csharp
if (opCom.IsInputPathRevertable("Feeds.Working"))
    opCom.RevertInputPathToCalculatedInputs("Feeds.Working");
```

### G-code based operations — ICamApiTechOperationWithGCode

An operation whose job assignment is an NC program — implemented only by the G-code based milling
(`TNCMillOp`) and turning (`TNCLatheOp`) operations. It is obtained from `ICamApiTechOperation`
by QueryInterface, so an operation that machines geometry simply does not answer it: ask for the
interface (`AsWithGCode()` gives a null wrapper) instead of calling and reading an error back.

| Helper method | Description |
|---|---|
| `operationCom.AsWithGCode()` | The operation seen as a G-code based one; null wrapper otherwise |
| `gcodeOpCom.LoadNCProgramFile(fileName)` | Load an NC program file (G-code, APT, …) — the Open button of its Job assignment tab. The text replaces the current NC program and the toolpath is reset. Throws when the file does not exist or cannot be read |
| `gcodeOpCom.InterpreterFilePath()` | Full path of the interpreter file (`.snci`, `.sncix`) chosen for the operation — the Interpreter file row of its Strategy tab; empty when none is chosen |
| `gcodeOpCom.SetInterpreterFilePath(filePath)` | Choose the interpreter file — the same as picking it in the Strategy tab, so the toolpath is reset. Only this operation changes: the interpreter offered to the next new operation stays as it was. Throws (operation untouched) when the path is empty, the file does not exist or is not an interpreter file |

```csharp
using var gcodeOpCom = opCom.AsWithGCode();
if (!gcodeOpCom.IsNull)
{
    gcodeOpCom.SetInterpreterFilePath(interpreterPath);   // .snci / .sncix
    gcodeOpCom.LoadNCProgramFile(ncFilePath);
}
```

**Reference example:** [`GCodeGeneration/AptArcsNet/project/main/Service/AptArcsService.cs`](../../GCodeGeneration/AptArcsNet/project/main/Service/AptArcsService.cs)

### Redundant axes optimizer — ICamApiRedundantAxesOptimizer

The Redundant axes optimizer window of a robot operation without the window: Build map, Build
graph and Update toolpath of one axis at a time. Obtained with
`operationCom.GetRedundantAxesOptimizer()` (throws when the operation has no redundant axes data);
it works on the machine of the project. The settings start as the operation keeps them for the
current axis — the ones its last map was built with, or the window defaults when the axis has no
map yet — and are written into the operation by `BuildMap` and `BuildGraph`. Beyond the buttons of
the window, it gives the machine pose under a point of the map
([below](#machine-pose-at-a-length-or-a-map-point)), the toolpath the map runs along
([`ICamApiGeomCLData`](#icamapigeomcldata--the-toolpath-the-map-runs-along)) and the graph of any
axis without making it current ([`ICamApiRedundantAxisGraph`](#icamapiredundantaxisgraph--the-graph-of-any-axis)).

| Helper method | Description |
|---|---|
| `GetAxisCount()` | Number of axes the optimizer works on — the axis tabs of the window |
| `GetAxisName(index)` | Name of the axis at `0..AxisCount-1`, as on its tab. Throws when the index is out of range, the operation is deleted or the project has changed |
| `GetCurrentAxis()` | Index of the current axis — `BuildMap`, `BuildGraph` and the settings are about it. `-1` when the operation is deleted or the project has changed (the actions and map reading then fail) |
| `SelectAxis(index)` | Make the axis current, like clicking its tab; the settings are reloaded from the operation for it. Throws when the index is out of range |
| `GetResolution()` / `SetResolution(v)` | Number of divisions of the axis range in the map — the Resolution field |
| `GetStep()` / `SetStep(v)` | Map step along the toolpath, mm — the Step field. Setting it turns `StepFromToolDiameter` off |
| `GetStepFromToolDiameter()` / `SetStepFromToolDiameter(v)` | The map step is the diameter of the operation tool; `Step` is not used |
| `GetCheckCollisions()` / `SetCheckCollisions(v)` | Check machine collisions when building the map — the Collisions check box |
| `GetCheckWorkpiece()` / `SetCheckWorkpiece(v)` | Check collisions with the workpiece; works with `CheckCollisions` only |
| `GetCheckPart()` / `SetCheckPart(v)` | Check collisions with the part; works with `CheckCollisions` only |
| `GetCheckJointLinks()` / `SetCheckJointLinks(v)` | Calculate restriction zones for the links — the Joint links check box; off by default |
| `GetSafeDistanceX()` / `SetSafeDistanceX(v)` | Safe distance of the graph from the restricted zones along the toolpath, mm |
| `GetSafeDistanceY()` / `SetSafeDistanceY(v)` | Safe distance along the axis, percent of the axis range of the map, up to 33.3 |
| `BuildMap()` | Build the map of the current axis — the Build map button; returns when the map is built. Throws when the operation has no toolpath or the axis has no limits |
| `HasMap()` | The current axis has a fully built map (built by `BuildMap` or kept by the operation); a map whose building was stopped is not counted |
| `GetMapInfo()` | `TCamApiRedundantAxesMapInfo` of the current axis; throws when the axis has no map |
| `GetMapRow(row)` | `TCamApiRedundantAxesMapRow` at `0..RowCount-1`: the axis value the row starts at and the number of its restricted zones. Throws when the axis has no map, the index is out of range or the row is not built |
| `GetMapZone(row, zone)` | `TCamApiRedundantAxesMapZone` at `0..ZoneCount-1` of the row. Throws when the axis has no map, an index is out of range or the row is not built |
| `GetMapRange()` | `(double AxisMin, double AxisMax)` — the full range of the map axis; the rows of a cyclic map repeat every 360° within it. Throws when the axis has no map |
| `BuildGraph()` | Build the graph of the current axis on its map — the Build graph button; the operation toolpath is reset. Throws when the axis has no map, its map is still being built, or no graph can be built on it |
| `GetGraphPointCount()` | Number of points of the graph of the current axis; `0` when it has no graph, the operation is deleted or the project has changed |
| `GetGraphPoint(index)` | `TCamApiRedundantAxesGraphPoint` at `0..GraphPointCount-1`. Throws when the index is out of range, the operation is deleted or the project has changed |
| `GetAxisGraph(index)` | `ComWrapper<ICamApiRedundantAxisGraph>` — the graph of the axis at `0..AxisCount-1`, read without making the axis current. Throws when the index is out of range, the operation is deleted or the project has changed. See [below](#icamapiredundantaxisgraph--the-graph-of-any-axis) |
| `UpdateToolpath()` | Recalculate the operation along the built graph — the Update toolpath button |
| `GetGeomCLData()` | `ComWrapper<ICamApiGeomCLData>` — the geometric CLData the map is built on: the lengths of the map, its zones and the graph run along it. Throws when the operation has no toolpath. See [below](#icamapigeomcldata--the-toolpath-the-map-runs-along) |
| `SetMachineStateAtLength(evaluatorCom, length)` | Put the caller's machine evaluator into the full machine pose at a length of the toolpath, the axes on their graphs; returns `TCamApiRedundantAxesZoneKind`. Throws when the operation has no toolpath or the length is out of `0..FullLength`. See [below](#machine-pose-at-a-length-or-a-map-point) |
| `TrySetMachineStateAtLength(evaluatorCom, length, out status)` | The same; the error goes to `status` (`TResultStatus`) instead of an exception |
| `SetMachineStateAtMapPoint(evaluatorCom, length, axisValue, turns)` | The same at a point of the map of the current axis: the current axis at `axisValue`, the other axes on their graphs; `turns` is a `TCamApiRedundantAxesTurns`. Throws when the axis has no map or the point is out of it |
| `TrySetMachineStateAtMapPoint(evaluatorCom, length, axisValue, turns, out status)` | The same; the error goes to `status`. An `axisValue` out of `GetMapRange` gives the error and `rzkOutOfLimits` |

| Record | Fields |
|---|---|
| `TCamApiRedundantAxesMapInfo` | `RowCount` (a row is a strip of axis values, from the lowest one up), `AxisFrom` (value the first row starts at), `AxisTo` (value the last row ends at), `Cyclic` (rows cover one turn of a rotary axis and repeat every 360° within its limits), `ToolpathLength` (mm; the zones of a row lie between 0 and it). For a cyclic map `AxisFrom`..`AxisTo` is that one turn — the full range of the axis is `GetMapRange` |
| `TCamApiRedundantAxesMapRow` | `AxisValue` (where the row starts; it ends where the next row starts), `ZoneCount` (restricted zones of the row along the toolpath) |
| `TCamApiRedundantAxesMapZone` | `Kind` (`TCamApiRedundantAxesZoneKind`), `LengthFrom`, `LengthTo` (mm along the toolpath) |
| `TCamApiRedundantAxesGraphPoint` | `Length` (mm along the toolpath), `AxisValue` (the axis value at that length — the full value with its turn) |

**`TCamApiRedundantAxesZoneKind`** — why a zone is restricted (the colors of the map). The graph
may cross `rzkNone` and `rzkA4A6Limits` zones.

| Value | Meaning |
|---|---|
| `rzkNone` (0) | Not restricted |
| `rzkKinematics` (1) | The machine has no kinematic solution |
| `rzkMachineCollision` (2) | The machine collides with itself or with the fixtures |
| `rzkOutOfReach` (3) | The tool point is out of reach of the robot |
| `rzkOutOfLimits` (4) | An axis of the machine is out of its limits |
| `rzkSingularity1` (5) | Singularity of the robot axis 1 |
| `rzkSingularity3` (6) | Singularity of the robot axis 3 |
| `rzkSingularity5` (7) | Singularity of the robot axis 5 |
| `rzkWorkpieceCollision` (8) | The machine collides with the workpiece or the part |
| `rzkNormalDeviation0` (9) | Deviation from the surface normal, level 0 (smallest) |
| `rzkNormalDeviation1` (10) | Deviation from the surface normal, level 1 |
| `rzkNormalDeviation2` (11) | Deviation from the surface normal, level 2 |
| `rzkNormalDeviation3` (12) | Deviation from the surface normal, level 3 (largest) |
| `rzkA4A6Limits` (13) | The robot axes 4 and 6 reach their turn limits |

```csharp
using var optimizerCom = opCom.GetRedundantAxesOptimizer();
optimizerCom.SelectAxis(0);
optimizerCom.SetCheckCollisions(true);
optimizerCom.BuildMap();

var map = optimizerCom.GetMapInfo();
for (int r = 0; r < map.RowCount; r++)
{
    var row = optimizerCom.GetMapRow(r);
    for (int z = 0; z < row.ZoneCount; z++)
    {
        var zone = optimizerCom.GetMapZone(r, z);
        Console.WriteLine($"{row.AxisValue}: {zone.Kind} {zone.LengthFrom}..{zone.LengthTo}");
    }
}

optimizerCom.BuildGraph();
optimizerCom.UpdateToolpath();
```

#### Machine pose at a length or a map point

The optimizer puts **your own** machine evaluator into the full machine pose the map window shows
under the cursor. Create the evaluator with `ICamApiMachine.CreateEvaluator` and seed it with
`InitMachineEvaluator` of the operation (see
[tools-machine.md](tools-machine.md#icamapimachineevaluator)); axis values you write into it with
`SetAxisValue` are overwritten. Read the axes afterwards with the evaluator's `GetAxisValue`.

**`SetMachineStateAtLength(evaluator, L)`** — the tool pose of the geometric CLData at the length
`L` and the axes of the graphs at `L`. The turns of the robot joints are those of the toolpath along
the graph. Error (the helper throws; `TrySetMachineStateAtLength` returns it in `status`) when the
operation has no toolpath or `L` is out of `0..FullLength`; an `L` beyond it by 1e-6 mm or less is
taken at the nearest end.

**`SetMachineStateAtMapPoint(evaluator, L, axisValue, turns)`** — the same at a point of the map of
the current axis (choose it with `SelectAxis`): the current axis takes `axisValue` instead of its
graph value, the other axes follow their graphs.

- `axisValue` is the full value of the axis with its turn, as in `GetGraphPoint`. Out of
  `GetMapRange` it is an error, and `rzkOutOfLimits` is returned. A row of a cyclic map covers one
  turn (`AxisFrom`..`AxisTo`) and repeats every 360° within `GetMapRange`.
- `turns` tells where the turns of the robot joints come from. It does not apply to the map axis:
  its turn is in `axisValue`. With `ratEvaluator` the joint A1 is taken nearest to A1 of the
  evaluator and then put in its limits by full turns, so a step across the A1 seam keeps A1 on the
  side of the evaluator — walk in small steps to follow the seam as the map does.
- It is also an error when the axis has no map.

**`TCamApiRedundantAxesTurns`** — where `SetMachineStateAtMapPoint` takes the turns of the robot
joints from:

| Value | Meaning |
|---|---|
| `ratToolpath` (0) | As on the toolpath along the graph at the same length |
| `ratEvaluator` (1) | Nearest to the axes the evaluator holds before the call |

**Returned state of the pose** (`TCamApiRedundantAxesZoneKind`):

| Value | Meaning |
|---|---|
| `rzkOutOfReach` | The machine has no solution; the axes are **not** set |
| `rzkSingularity1` / `rzkSingularity3` / `rzkSingularity5` | Singularity of the robot axis 1 / 3 / 5 |
| `rzkOutOfLimits` | An axis is out of its limits; the axes stay as calculated, rotary axes only get full turns |
| `rzkA4A6Limits` | `SetMachineStateAtLength`: a robot axis that can turn over is closer to one of its limits than 0.4 × (its range + 10°) — where the graph looks for overturns. `SetMachineStateAtMapPoint`: as the map shows it — the map counts most of a turn of such an axis as near its limits, so it comes on free points of the map too |
| `rzkNone` | Otherwise |

> Collisions and the normal deviation are **not checked**: `rzkNone` does not mean the map has no
> zone there — read the zones with `GetMapRow` / `GetMapZone`.

```csharp
using var optimizerCom = opCom.GetRedundantAxesOptimizer();
optimizerCom.SelectAxis(0);
if (!optimizerCom.HasMap())
    optimizerCom.BuildMap();

// Your own evaluator, seeded with the state of the operation
using var machineCom = projectCom.Machine();
using var evaluatorCom = machineCom.CreateEvaluator();
opCom.InitMachineEvaluator(evaluatorCom);

using var geomCLDataCom = optimizerCom.GetGeomCLData();
double fullLength = geomCLDataCom.GetFullLength();
double midLength = fullLength / 2;

// Machine pose along the graphs in the middle of the toolpath
TCamApiRedundantAxesZoneKind state = optimizerCom.SetMachineStateAtLength(evaluatorCom, midLength);

// Machine pose at a point of the map: the current axis at 30 (full value with its turn),
// the other axes on their graphs
var (axisMin, axisMax) = optimizerCom.GetMapRange();
double axisValue = Math.Clamp(30.0, axisMin, axisMax);
state = optimizerCom.TrySetMachineStateAtMapPoint(evaluatorCom, midLength, axisValue,
    TCamApiRedundantAxesTurns.ratToolpath, out var status);
if (status.Code == TResultStatusCode.rsError)
    Console.WriteLine(status.Description);
else if (state != TCamApiRedundantAxesZoneKind.rzkOutOfReach)   // rzkOutOfReach: the axes are not set
{
    for (int i = 0; i < evaluatorCom.AxisCount(); i++)
        Console.WriteLine($"{evaluatorCom.GetAxisInfo(i).Name} = {evaluatorCom.GetAxisValue(i)} ({state})");
}

// Walk along the map at a fixed axis value in small steps, keeping the joint turns of the previous pose
for (double length = 0; length <= fullLength; length += 1.0)
{
    state = optimizerCom.SetMachineStateAtMapPoint(evaluatorCom, length, axisValue,
        TCamApiRedundantAxesTurns.ratEvaluator);
    // read the axes of the pose here
}
```

#### ICamApiGeomCLData — the toolpath the map runs along

The geometric CLData of the operation — its toolpath before it is turned into machine moves.
Obtained with `optimizerCom.GetGeomCLData()`. It is a **snapshot taken at the call**: after the
operation is recalculated, get it again. Lengths run in mm from the start of the toolpath; poses are
in the global coordinate system.

| Helper method (`GeomCLDataHelper`) | Returns | Description |
|---|---|---|
| `GetFullLength()` | `double` | Length of the toolpath, mm (IDL property `FullLength`) |
| `GetPose(length)` | `TST3DMatrix` | Tool pose at the length: the origin (`vT`) is the tool tip, Z (`vZ`) is the tool axis, X (`vX`) is the lead direction of a 6-axis toolpath or the tangent otherwise. A length out of `0..FullLength` is taken at the nearest end |
| `FindNearestLength(point, direction)` | `(double Length, double Distance)` | Length of the toolpath point nearest to `point` (`TST3DPoint`), and the distance to it, mm. When the toolpath passes the point more than once, the pass whose direction of motion is closest to `direction` is taken; with a zero `direction`, the first pass. IDL: `FindNearestLength(Point, Direction, out Distance)` returns the length |

```csharp
using var geomCLDataCom = optimizerCom.GetGeomCLData();
TST3DMatrix pose = geomCLDataCom.GetPose(geomCLDataCom.GetFullLength() / 2);   // pose.vT = tool tip

// Length of the toolpath nearest to a point; zero direction = the first pass
var (nearestLength, distance) = geomCLDataCom.FindNearestLength(
    new TST3DPoint { X = 10, Y = 20, Z = 5 }, new TST3DPoint());

// The machine there, with the evaluator from the snippet above
var nearestState = optimizerCom.SetMachineStateAtLength(evaluatorCom, nearestLength);
```

#### ICamApiRedundantAxisGraph — the graph of any axis

The graph of one axis of the optimizer: the axis value along the toolpath. Obtained with
`optimizerCom.GetAxisGraph(index)` for any axis at `0..AxisCount-1`; reading it does not change
`CurrentAxis`, so the graphs of the other axes can be read while one axis is current. The object
reads the graph the operation has at each call, so after `BuildGraph` it gives the new points.

| Helper method (`RedundantAxisGraphHelper`) | Returns | Description |
|---|---|---|
| `GetAxisName()` | `string` | Name of the axis, as on its tab; empty when the operation is deleted or the project has changed (IDL property `AxisName`) |
| `GetPointCount()` | `int` | Number of points of the graph; `0` when the axis has no graph, the operation is deleted or the project has changed (IDL property `PointCount`) |
| `GetPoint(index)` | `TCamApiRedundantAxesGraphPoint` | Point at `0..PointCount-1`: the length along the toolpath, mm, and the axis value there. Throws when the index is out of range, the operation is deleted or the project has changed |

```csharp
// The graphs of all axes; the current axis stays as it is
for (int a = 0; a < optimizerCom.GetAxisCount(); a++)
{
    using var graphCom = optimizerCom.GetAxisGraph(a);
    string axisName = graphCom.GetAxisName();
    for (int i = 0; i < graphCom.GetPointCount(); i++)
    {
        var point = graphCom.GetPoint(i);
        Console.WriteLine($"{axisName}: {point.Length} mm -> {point.AxisValue}");
    }
}
```

### Material removal graph — ICamApiVolumeRemovalGraph

The material removal of an operation along its time: how much stock each stretch of the toolpath
removes, at what feed and spindle speed, and the spindle power and torque — the data of the removal
rate and power graphs of the axes map, without the window. Obtained with
`operationCom.GetVolumeRemovalGraph()` (IDL `GetVolumeRemovalGraph(out ResultStatus)`); a group of
operations has no graph — `ResultStatus` is set to an error, the helper throws. The intervals come as a data file
opened by `OpenData`; the .NET helper class `VolumeRemovalData` reads it.

| Helper method (`VolumeRemovalGraphHelper`) | Returns | Description |
|---|---|---|
| `graphCom.Calculate()` | `void` | Calculate the material removal of the operation along its toolpath, unless the graph of the operation is calculated already — then it returns at once. **Synchronous**: returns when the calculation is over. Throws when the operation is deleted or has no toolpath, a toolpath calculation or a simulation is running, the calculation fails or is cancelled. IDL `Calculate(out ResultStatus)` |
| `graphCom.TryCalculate()` | `TResultStatus` | The same; the error comes in the returned status instead of an exception |
| `graphCom.Revision()` | `long` | Number of the current data of the graph, never repeated in the session; `0` when the graph is not calculated or the project has no initial workpiece. IDL property `Revision` (`int64`) |
| `graphCom.UntimedVolume()` | `double` | Volume removed by moves that take no time on the toolpath, cm³. IDL property `UntimedVolume` |
| `graphCom.NoInitialWorkpiece()` | `bool` | The project has no initial workpiece: `Calculate` succeeds and the data have no intervals. Known after `Calculate`, while the revision stays the same; `false` otherwise. IDL property `NoInitialWorkpiece` |
| `graphCom.OpenData()` | `System.IO.Stream` | The data of the current revision as a read-only stream. It stays readable while it is held (not disposed), even when the graph is calculated again. Throws when the graph is not calculated. IDL `OpenData(out ResultStatus)` → `IStream` |
| `graphCom.ReadData()` | `VolumeRemovalData` | `OpenData` and `VolumeRemovalData.Read` in one call |

**Calculation as a running work.** `Calculate` is a work of the kind `"VolumeRemovalCalculation"`
(`RunningWorkKind.VolumeRemovalCalculation`) of `ICamApiRunningWorkManager`: cancel it from another
thread with its `CancellationToken`, and `Calculate` fails as cancelled. See
[running-works.md](running-works.md).

**Revision.** It changes when the removal is calculated again. `Calculate` also gives a new revision
without calculating the removal again when the times of the toolpath nodes have changed (a wait at a
sync point). Data opened before keep their own revision.

**Untimed volume.** A move that takes no time on the toolpath — a working move with a feed per
revolution and no spindle speed, as in an operation calculated without links — removes volume that is
in no interval. `UntimedVolume` reports it, known after `Calculate` while the revision stays the same,
`0` otherwise; the data carry the same value as `VolumeRemovalData.UntimedVolumeCm3`.

**Data format.** `OpenData` gives a file of the removal graph format, version 5:

- a little-endian header with a table of sections;
- the intervals, bound to the leaf nodes of the toolpath: start and end as a node and a fraction of it,
  duration in minutes, volume in mm³, feed in mm/min, spindle speed;
- the times of those nodes, counted from the operation start;
- the spindles;
- the power in kW and the torque in N·m of every interval, when they are known.

Read it with `VolumeRemovalData` (namespace `CAMAPI.DotnetHelper`; the CAMIPC helper parses its data
with the same class) rather than by hand: it gives the interval times in minutes from the operation
start and the volumes in cm³.

| `VolumeRemovalData` member | Type | Description |
|---|---|---|
| `FormatVersion` | `const uint` (`5`) | Version of the format the reader takes |
| `Read(stream)` | `static VolumeRemovalData` | Read the data from a `Stream` to its end. Throws `InvalidDataException` when the stream is not a file of the format, is of another version or is damaged |
| `Parse(bytes)` | `static VolumeRemovalData` | Read the data from the bytes of the file (`byte[]`); the same `InvalidDataException` |
| `Intervals` | `IReadOnlyList<VolumeRemovalInterval>` | Intervals in the order of the operation time |
| `UntimedVolumeCm3` | `double` | Volume removed by moves that take no time, cm³; it is in no interval |
| `ModelStepMm` | `double` | Step of the stock model the removal was simulated with, mm |
| `HasPower` | `bool` | The intervals carry the spindle power and torque |
| `NoInitialWorkpiece` | `bool` | The project had no initial workpiece: there are no intervals |
| `VolumeCm3` | `double` | Volume of all intervals, cm³ |

| `VolumeRemovalInterval` member (read-only struct) | Type | Description |
|---|---|---|
| `StartTime` | `double` | Start, minutes from the start of the operation |
| `EndTime` | `double` | End, minutes from the start of the operation |
| `Duration` | `double` | Duration, minutes |
| `VolumeCm3` | `double` | Volume removed in the interval, cm³ |
| `FeedMmPerMin` | `double` | Feed, mm/min |
| `Rpm` | `double` | Spindle speed, rpm |
| `Spindle` | `string` | Spindle of the interval |
| `IsCutting` | `bool` | The tool moves at a working feed |
| `IsAir` | `bool` | The interval is an approach or a retract the stock simulation skipped: it removes nothing |
| `PowerKw` | `double?` | Spindle power, kW; `null` when the graph has no power |
| `TorqueNm` | `double?` | Spindle torque, N·m; `null` when the graph has no power |
| `RemovalRate` | `double` | Removal rate, cm³/min: `VolumeCm3 / Duration`, `0` for an interval without duration |

**Time scale.** The interval times are counted from the start of the operation.
`ICamApiSimulator.GetOperationStartTime(operation)` gives that start in minutes on the scale of
`SimulationCurrentTime`, so `start + interval.StartTime` is a point of the simulation; both are
counted in the simulation work mode only — see
[nc-simulation.md](nc-simulation.md#icamapisimulator--machining-simulation).

```csharp
using var graphCom = opCom.GetVolumeRemovalGraph();   // throws for a group of operations
graphCom.Calculate();                                  // synchronous; at once when already calculated
if (graphCom.NoInitialWorkpiece())
    Console.WriteLine("No initial workpiece: the data have no intervals");

VolumeRemovalData data = graphCom.ReadData();
Console.WriteLine($"Revision {graphCom.Revision()}: {data.Intervals.Count} intervals, {data.VolumeCm3} cm3, " +
    $"untimed {data.UntimedVolumeCm3} cm3, model step {data.ModelStepMm} mm");
foreach (var interval in data.Intervals)
{
    if (interval.IsAir)
        continue;
    string load = data.HasPower ? $", {interval.PowerKw} kW, {interval.TorqueNm} N*m" : "";
    Console.WriteLine($"{interval.StartTime:F3}..{interval.EndTime:F3} min: {interval.VolumeCm3} cm3, " +
        $"{interval.RemovalRate} cm3/min, F{interval.FeedMmPerMin} S{interval.Rpm} {interval.Spindle}{load}");
}

// Data held over a recalculation
using var stream = graphCom.OpenData();
// ... the operation is recalculated and graphCom.Calculate() gives a new revision ...
VolumeRemovalData held = VolumeRemovalData.Read(stream);   // still the data opened before

// The intervals on the simulation time; GetOperationStartTime throws outside the simulation work mode
using var simulatorCom = projectCom.Simulator();
double operationStart = simulatorCom.GetOperationStartTime(opCom);
if (data.Intervals.Count > 0)
    simulatorCom.SetSimulationCurrentTime(operationStart + data.Intervals[0].StartTime);   // cursor at the first interval
```

Cancelling a running calculation from another thread (`applicationCom` is the application wrapper):

```csharp
using var managerCom = applicationCom.GetRunningWorkManager();

// on another thread while graphCom.Calculate() runs
using var worksCom = managerCom.GetWorks();
foreach (var workCom in worksCom.EnumerateWorks())   // each work is disposed by the enumerator
{
    if (workCom.Kind() != RunningWorkKind.VolumeRemovalCalculation)
        continue;
    using var tokenCom = workCom.CancellationToken();
    tokenCom.Cancel();                               // Calculate fails; TryCalculate returns rsError
}
```

### Operation events

`ICamApiTechOperation.RegisterHandler(handlerIdent, handler, events, out status)` /
`UnregisterHandler(handlerIdent, out status)` (no helpers); the handler object implements
`ICamApiEventHandler` plus:

| Interface | Method | Fires |
|---|---|---|
| `ICamApiHandlerTechOperationToolChanged` | `ToolChanged(handlerIdent, tool)` | Right after the tool of the operation is changed |
| `ICamApiHandlerTechOperationToolpathCalculated` | `ToolpathCalculated(handlerIdent, operation)` | Right after the operation **body** toolpath is (re)computed. Only on an actual body recompute — not on a link/approach recompute, and not when the [reset lock](#toolpath-reset-lock) keeps a frozen toolpath. For all operations at once use the [technologist event](#technologist-events) |

`CAMAPI.TechOperation` also declares three handler interfaces without a `handlerIdent` parameter:

| Interface | Method | Called |
|---|---|---|
| `ICamApiHandlerTechOperationInitModelFormers` | `InitModelFormers(modelFormer)` | When the models of the job assignment are initialized |
| `ICamApiHandlerTechOperationLoadFromXmlProp` | `LoadFromXmlProp(xmlProp)` | Just after the operation properties are read from the XML describing the operation |
| `ICamApiHandlerTechOperationSaveToXmlProp` | `SaveToXmlProp(xmlProp)` | When the operation properties are saved to the XML describing the operation |

### Code example — create, configure, and check an operation

```csharp
// Create
using var opCom = technologistCom.CreateOperation("TSTWaterlineOp", afterId, "");

// Configure XML properties, then apply them
using var xmlPropCom = opCom.XMLProp();
xmlPropCom.SetBol("Roughing", true);
xmlPropCom.SetStr("Strategy", "Equidistant");
xmlPropCom.SetInt("StepCount", 8);
xmlPropCom.SetFlt("RoughingStep", 10.0);
opCom.LoadFromXmlProp(xmlPropCom);

// Set name
opCom.SetName("Roughing - Waterline");

// Assign tool
projectCom.SetOperationTool(opCom.Id(), "11");

// Set approach/retract
opCom.SetApproachRule("[AUTO]");
opCom.SetReturnRule("[FromRoot]");

// After calculation — check for errors
technologistCom.CalculateAllOperationsToolpath(true);
if (opCom.IsError())
    Console.WriteLine("Errors detected on: " + opCom.FullName());
```

**Reference examples:**
- [`Technologist/Operation/OperationNet/project/main/ExtensionCreateOperation.cs`](../../Technologist/Operation/OperationNet/project/main/ExtensionCreateOperation.cs)
- [`FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs)

---

## ICamApiTechOperationIterator

**Purpose.** Provides tree-navigation over the technology operation tree.  The tree
can be traversed depth-first (child → sibling); parent navigation is also available.

### How to obtain

```csharp
using var iteratorCom = technologistCom.GetOperations(TCamApiReorderingMode.rmDesigned);
```

### Navigation methods

There are no per-method helpers — call them through `Invoke` (`iteratorCom.Invoke(it => it.MoveToChild())`).

| IDL member | Returns | Description |
|---|---|---|
| `MoveToChild()` | `bool` | Descend into the first child; `false` if none |
| `MoveToSibling()` | `bool` | Move to the next sibling; `false` if none |
| `MoveToParent()` | `bool` | Ascend to the parent; `false` if already at root |
| `Current()` | `ICamApiTechOperation*` | Current node |
| `Reset()` | `void` | Reset to the root of the tree |
| `OperationsFilter` | `ICamApiTechOperationIteratorFilter` | Read/write filter of the iterator — see [below](#filtering-operations--icamapitechoperationiteratorfilter) |

The helper `AsEnumerable()` on `ComWrapper<ICamApiTechOperationIterator>` returns a flat
`IEnumerable<ComWrapper<ICamApiTechOperation>>` that resets the iterator and performs a full
depth-first traversal, **root operation first**. `TechnologistHelper.EnumerateOperations()` uses
this internally.

> **Each yielded wrapper is disposed by the enumerator when the loop advances.** Do not keep a
> yielded wrapper (in a list, a field, a LINQ `ToList()`) — keep the operation `Id()` and get the
> operation again with `technologistCom.GetOperationById(id)`. See
> [com-lifetime.md](../general/com-lifetime.md) (IteratorCom helpers).

### Code example — flat enumeration

```csharp
using var iteratorCom = technologistCom.GetOperations(TCamApiReorderingMode.rmDesigned);
foreach (var opCom in iteratorCom.AsEnumerable())   // opCom is disposed by the enumerator
    Console.WriteLine(opCom.FullName());
```

### Code example — manual recursive rename

```csharp
// Move past root into first real child
iteratorCom.Invoke(it => { it.Reset(); it.MoveToChild(); });
RenameRecursive(iteratorCom, "", 0);

void RenameRecursive(ComWrapper<ICamApiTechOperationIterator> it, string prefix, int n)
{
    n++;
    using var opCom = it.InvokeAndWrap(i => i.Current());
    opCom.SetName($"{prefix}{n} {opCom.Name()}");

    if (it.Invoke(i => i.MoveToChild()))
    {
        RenameRecursive(it, $"{prefix}{n}.", 0);
        it.Invoke(i => i.MoveToParent());
    }
    if (it.Invoke(i => i.MoveToSibling()))
        RenameRecursive(it, prefix, n);
}
```

### Filtering operations — ICamApiTechOperationIteratorFilter

Assign an object implementing `ICamApiTechOperationIteratorFilter` to the iterator's
`OperationsFilter`; its `AllowIterateTo(operation)` decides which operations the iterator visits.
The helper library ships one filter, `NCProgramOperationsFilter`: it passes only the operations
included in the NC program, the same way the postprocessing window does — operations excluded
from the NC program are skipped, groups are always passed through, operations without the
"include in NC program" property are included.

```csharp
using var operationsCom = technologistCom.GetOperations(TCamApiReorderingMode.rmReordered);
operationsCom.Invoke(it => { it.OperationsFilter = new NCProgramOperationsFilter(); });
projectCom.SaveClData(@"C:\Temp\program.inpcld", operationsCom);
```

This is what `projectCom.GenerateNCProgram(...)` does before postprocessing.

**Related examples:** [`Technologist/Operation/OperationNet`](../../Technologist/Operation/OperationNet/project/main/ExtensionCreateOperation.cs) — creating operations, parts and setup stages through the technologist.

---

## ICamApiTechOperationType / ICamApiTechOperationTypeIterator

**Purpose.** `ICamApiTechOperationType` describes one operation type available in the
technologist — its unique identifier, localized display name, and the path to its XML
declaration file.  `ICamApiTechOperationTypeIterator` iterates them.

### How to obtain

```csharp
// Iterator
using var typeIterCom = technologistCom.OperationTypes();

// Or flat enumeration (each typeCom is disposed by the enumerator when the loop advances)
foreach (var typeCom in technologistCom.EnumerateOperationTypes())
{
    string id      = typeCom.Id();
    string caption = typeCom.Caption();
    string xmlPath = typeCom.DeclarationXmlFilePath();
}
```

### ICamApiTechOperationType members

| Helper method | Returns | Description |
|---|---|---|
| `typeCom.Id()` | `string` | Unique identifier of the operation type (the IDL calls it a GUID); pass it as `operationTypeId` to `CreateOperation`. `ICamApiUserTechOperationInfo.BaseOperationTypeId` holds the same value |
| `typeCom.Caption()` | `string` | Localized display name shown in the UI |
| `typeCom.DeclarationXmlFilePath()` | `string` | Path to the XML file with the definition of this operation type |

### ICamApiTechOperationTypeIterator members (direct access)

| IDL method | Description |
|---|---|
| `Next()` | Move to the next operation type; returns `false` when exhausted |
| `Current()` | Returns `ICamApiTechOperationType*` for the current item |
| `Reset()` | Reset the iterator to the beginning |

The helper `typeIterCom.AsEnumerable()` wraps this iterator (`EnumerateOperationTypes()` uses it).

**Reference example:** [`Technologist/Operation/OperationNet/project/main/ExtensionCreateOperation.cs`](../../Technologist/Operation/OperationNet/project/main/ExtensionCreateOperation.cs)

---

## ICamApiPart

**Purpose.** Represents a workpiece part entity inside the technologist.  A project
may have multiple parts (e.g. for multi-part machining).

### How to obtain

```csharp
// Create new
using var newPartCom = technologistCom.CreatePart(externalId: 100);

// Access existing via PartAndStageList
using var listCom = technologistCom.PartAndStageList();
using var partCom = listCom.Part(index: 0);
```

### Members

| Helper method | R/W | Description |
|---|---|---|
| `partCom.PartIndex()` | R | Internal auto-generated index; use for other API calls |
| `partCom.ExternalID()` | R | Identifier of the part inside an external system (`int`); the user can edit it |
| `partCom.SetExternalID(value)` | W | Set the external ID |
| `partCom.PrototypePartIndex()` | R | Index of the original part if this is a copy; `-1` otherwise |
| `partCom.IsPartCopy()` | R | Whether this part is a copy of another part |
| `partCom.WorkpieceMaterialID()` | R | Identifier of the workpiece material of the part in the cutting conditions library — the material the user sets for the part in the setup or in the cutting conditions calculator; `0` when no material is set. See the note below |

**`WorkpieceMaterialID`.** Name, hardness and ISO group of the material come from the library of the
feeds and speeds calculator (`"Extension.Helper.ToolCutting"`, see
[tools-machine.md](tools-machine.md#feeds-and-speeds-calculator)) by this identifier. The identifier is
the one stored in the project, and the library may not list it: a material of a user library
(identifiers from 1000000) is listed only while its library is selected
(`ICAMAPI_ToolCuttingLibLocalServer.SelectedLib`), and a material of another installation may be missing.

### Code example

```csharp
// Add a part, then inspect it
using var partCom = technologistCom.CreatePart(externalId: 42);
Console.WriteLine($"Part index: {partCom.PartIndex()}, ExternalID: {partCom.ExternalID()}");
```

**Reference example:** [`Technologist/Operation/OperationNet/project/main/ExtensionCreatePart.cs`](../../Technologist/Operation/OperationNet/project/main/ExtensionCreatePart.cs)

---

## ICamApiSetupStage

**Purpose.** Represents one setup stage (clamping/setup) in the technologist.
Each setup stage has its own machine instance and can have tool connectors
assigned.

### How to obtain

```csharp
// Create new
using var newStageCom = technologistCom.CreateSetupStage();

// Access existing
using var listCom  = technologistCom.PartAndStageList();
using var stageCom = listCom.SetupStage(index: 0);
```

### Members

| Helper method | Returns | Description |
|---|---|---|
| `stageCom.SetupStageIndex()` | `int` | Internal auto-generated index; use for other API calls |
| `stageCom.Machine()` | `ComWrapper<ICamApiMachine>` | Machine instance of this stage |
| `stageCom.SetToolConnector(toolId, connectorId)` | `void` | Specify the tool connector of the machine in this setup stage for the tool |

**Reference example:** [`Technologist/Operation/OperationNet/project/main/ExtensionCreateSetupStage.cs`](../../Technologist/Operation/OperationNet/project/main/ExtensionCreateSetupStage.cs)

---

## ICamApiPartStage

**Purpose.** Represents the combination of a specific part placed in a specific
setup stage.  Provides access to the workpiece coordinate system and workpiece
setup for that particular part/stage combination.

### How to obtain

```csharp
using var listCom      = technologistCom.PartAndStageList();
using var partStageCom = listCom.GetPartStage(partIndex: 0, setupStageIndex: 0);
```

### Members

| Helper method | Returns | Description |
|---|---|---|
| `partStageCom.PartIndex()` | `int` | Part index (as in `listCom.Part(...)`) |
| `partStageCom.SetupStageIndex()` | `int` | Setup stage index (as in `listCom.SetupStage(...)`) |
| `partStageCom.WorkpieceCoordinateSystem()` | `ComWrapper<ICamApiWorkpieceCoordinateSystem>` | Workpiece coordinate system of the part stage — see [tools-machine.md](tools-machine.md#icamapiworkpiececoordinatesystem) |
| `partStageCom.WorkpieceSetup()` | `ComWrapper<ICamApiWorkpieceSetup>` | Workpiece setup (offset, orientation) — see [tools-machine.md](tools-machine.md#icamapiworkpiecesetup) |
| `partStageCom.Machine()` | `ComWrapper<ICamApiMachine>` | Machine instance for this stage |

The part-stage object is also a node of the operation tree: `technologistCom.GetPartStageOperation(partIndex, setupStageIndex)`
returns it as `ICamApiTechOperation` (null wrapper if the combination does not exist).

### Code example — configure workpiece position

```csharp
using var listCom      = technologistCom.PartAndStageList();
using var partStageCom = listCom.GetPartStage(0, 0);

// Set workpiece offset
using var wcsCom = partStageCom.WorkpieceCoordinateSystem();
wcsCom.Invoke(wcs => wcs.Offset = new TST3DPoint { X = -100, Y = -60, Z = 0 });

// Set stock offset
using var wpSetupCom = partStageCom.WorkpieceSetup();
wpSetupCom.Invoke(wps =>
{
    wps.Offset = new TST3DMatrix
    {
        vX = new TST3DPoint { X = 1, Y = 0, Z = 0 },
        vY = new TST3DPoint { X = 0, Y = 1, Z = 0 },
        vZ = new TST3DPoint { X = 0, Y = 0, Z = 1 },
        vT = new TST3DPoint { X = 0, Y = 0, Z = 100 }
    };
});
```

**Reference example:** [`FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs)

---

## ICamApiPartAndStageList

**Purpose.** Container for all parts and setup stages in the technologist.  Use it
to enumerate, access by index, and retrieve part/stage combinations.

### How to obtain

```csharp
using var listCom = technologistCom.PartAndStageList();
```

**Direct access:** `technologist.PartAndStageList` (read-only property).

### Members

| Helper method | Returns | Description |
|---|---|---|
| `listCom.SetupStagesCount()` | `int` | Number of setup stages |
| `listCom.SetupStage(index)` | `ComWrapper<ICamApiSetupStage>` | Setup stage at `index` (0-based) |
| `listCom.PartsCount()` | `int` | Number of parts |
| `listCom.Part(index)` | `ComWrapper<ICamApiPart>` | Part at `index` (0-based) |
| `listCom.GetPartStage(partIndex, stageIndex)` | `ComWrapper<ICamApiPartStage>` | Part/stage combination |

### Code example — enumerate all part/stage combinations

```csharp
using var listCom = technologistCom.PartAndStageList();
int stageCount = listCom.SetupStagesCount();
int partCount  = listCom.PartsCount();

for (int s = 0; s < stageCount; s++)
for (int p = 0; p < partCount; p++)
{
    using var psCom = listCom.GetPartStage(p, s);
    if (psCom.IsNull) continue;
    Console.WriteLine($"Part {p} in Stage {s}");
}
```

---

## ICamApiSnapshot / IListCamApiSnapshot

**Purpose.** A snapshot is a saved state of the project at a point in time.  The
list of snapshots is accessible from `ICamApiProject`.

### How to obtain

```csharp
using var snapshotListCom = projectCom.Snapshots();
```

**Direct access:** `project.Snapshots` (read-only property, returns `IListCamApiSnapshot*`).

### ICamApiSnapshot members

| Helper method | Returns | Description |
|---|---|---|
| `snapshotCom.CreationTime()` | `_FILETIME` | Windows `FILETIME` of creation (the helper returns `FILETIME` when built with the generated COM interop, `USE_GEN_COM_INTEROP`) |
| `snapshotCom.IsAuto()` | `bool` | `true` = created automatically by the system; `false` = manually by user |

### IListCamApiSnapshot members (direct access)

| IDL method | Description |
|---|---|
| `Get(index)` | Return `ICamApiSnapshot*` at `index` |
| `Count()` | Number of snapshots |
| `Add(snapshot)` | Add a snapshot |
| `Remove(snapshot)` | Remove a snapshot |
| `RemoveAt(index)` | Remove by index |

### Code example

```csharp
using var snapshotListCom = projectCom.Snapshots();
int count = snapshotListCom.Invoke(sl => sl.Count());
for (int i = 0; i < count; i++)
{
    using var snapCom = snapshotListCom.InvokeAndWrap(sl => sl.Get(i));
    bool isAuto = snapCom.IsAuto();
    Console.WriteLine($"Snapshot {i}: auto={isAuto}");
}
```

---

## ICamApiUserTechOperationInfo / ICamApiUserTechOperationList

**Purpose.** User tech operations (also called user templates) are reusable operation
configurations saved by the user.  `ICamApiUserTechOperationInfo` describes one
template; `ICamApiUserTechOperationList` manages the collection.

### How to obtain

`ICamApiUserTechOperationList` is accessed through `ICamApiApplication` (not through
`ICamApiProject`):

```csharp
using var applicationCom     = ComWrapper.Create(context.CamApplication);
using var userOperationsCom  = applicationCom.UserTechOperationList();
```

### ICamApiUserTechOperationList members

| Helper method | Returns | Description |
|---|---|---|
| `userOpListCom.Item(guid)` | `ComWrapper<ICamApiUserTechOperationInfo>` | User operation by its GUID string |
| `userOpListCom.ItemIds()` | `ComWrapper<IListString>` | GUIDs of all items in the list |
| `userOpListCom.CreateInstance()` | `ComWrapper<ICamApiUserTechOperationInfo>` | Create a new empty user operation instance |
| `userOpListCom.AddFromOp(caption, opCom)` | `ComWrapper<ICamApiUserTechOperationInfo>` | Add a user operation made from an existing operation of the technology |
| `userOpListCom.AddFromFile(fileName)` | `ComWrapper<ICamApiUserTechOperationInfo>` | Add a user operation from a file |
| `userOpListCom.Remove(guid)` | `void` | Remove a user operation by GUID |

```csharp
using var idsCom = userOperationsCom.ItemIds();
foreach (var guid in idsCom.AsEnumerable())
{
    using var infoCom = userOperationsCom.Item(guid);
    Console.WriteLine($"{infoCom.Caption()} (base type {infoCom.BaseOperationTypeId()})");
}
```

### ICamApiUserTechOperationInfo members

| Helper method | R/W | Description |
|---|---|---|
| `infoCom.GUID()` | R | Unique identifier of the user operation |
| `infoCom.Caption()` | R | Display name |
| `infoCom.SetCaption(value)` | W | Change display name |
| `infoCom.XMLProp()` | R | Information about the user operation as an XML property tree; the reference to the base operation's XML props is stored in `Arr['RefOperations'][0]` |
| `infoCom.SetXMLProp(xmlPropCom)` | W | Replace the XML property tree |
| `infoCom.BaseOperationTypeId()` | R | Id of the base operation type this template is bound to (same value as `ICamApiTechOperationType.Id`) |

### Code example — save current operation as a template, then instantiate it

```csharp
using var applicationCom    = ComWrapper.Create(context.CamApplication);
using var projectCom        = applicationCom.GetActiveProject();
using var technologistCom   = projectCom.Technologist();
using var userOperationsCom = applicationCom.UserTechOperationList();
using var currentOpCom      = technologistCom.CurrentOperation();

string currentOpId = currentOpCom.Id();

// Save as template
using var infoCom = userOperationsCom.AddFromOp(currentOpCom.Name() + " Template", currentOpCom);
string templateGuid = infoCom.GUID();

// Instantiate the template after the current operation
using var newOpCom = technologistCom.CreateOperationFromUserTemplate(templateGuid, currentOpId);
Console.WriteLine("Instantiated: " + newOpCom.Name());
```

**Reference example:** [`Technologist/Operation/CreateUserOperationNet/project/main/ExtensionCreateUserOperation.cs`](../../Technologist/Operation/CreateUserOperationNet/project/main/ExtensionCreateUserOperation.cs)

---

## ICAMAPIProjectEtalon — test etalons

**Purpose.** Interfaces for etalons used in tests (IDL library `CAMAPI.EtalonProject`). An etalon
is a tree of abstract data nodes: objects write themselves into an etalon receiver, the etalon is
saved to a file, and a later run compares a fresh etalon with it. It is not part of the machining
workflow.

### How to obtain

- `ICAMAPIGeomLibrary.CreateProjectEtalonFormer()` → `ICAMAPIProjectEtalonFormer` (helper
  `geomLibCom.CreateProjectEtalonFormer()`; the library is described in
  [geometry.md](geometry.md#2-icamapigeomlibrary--factory)).
- `ICAMAPIGeometryModel.SaveToEtalonReceiver(receiver, out status)` (helper
  `modelCom.SaveToEtalonReceiver(receiverCom)`) writes a geometry model into a receiver.

Apart from these two, there are no helpers — call the members through `Invoke`.

### Members

| Interface | Member | Description |
|---|---|---|
| `ICAMAPIProjectEtalonFormer` | `BeginEtalon()` | Start creating a new etalon in memory |
| | `EndEtalon()` → `ICAMAPIProjectEtalon` | Finish creating the etalon |
| | `CreateEtalonComparer()` → `ICAMAPIProjectEtalonComparer` | Create a new comparer |
| | `SetFlag(flagId, flagValue)` | Set any key/value pair (strings) |
| | `GetFlag(flagId, out flagValue)` → `bool` | Value of the flag and whether it exists |
| `ICAMAPIProjectEtalon` | `Version` (R) | Version of the etalon file format |
| | `FileName` (R) | File name the etalon was loaded from |
| | `LoadFromFile(fileName)` → `bool` | Load the etalon from a file |
| | `SaveToFile(fileName)` → `bool` | Save the etalon to a file |
| `ICAMAPIProjectEtalonReceiver` | `BeginEtalonNode(id, nodeType, value)` | Start an etalon node; `value` is a `Variant` |
| | `EndEtalonNode()` | Close the current node |
| `ICAMAPIEtalizableObject` | `SaveToEtalonReceiver(receiver, out status)` | Implemented by any object that can save itself to an etalon receiver |
| `ICAMAPIProjectEtalonComparer` | `IgnoredNodeTypesList` (RW) | Comma-separated list of node types to ignore during the comparison |
| | `OnAddLogMessage` (RW) | `ICAMAPIEtalonComparerAddLogMessage` receiving the comparison messages |
| | `CompareEtalons(pe1, pe2)` → `bool` | `true` if the two etalons are the same |
| | `DefaultLogMessages` (R) | The log messages, when `OnAddLogMessage` is not assigned |
| `ICAMAPIEtalonComparerAddLogMessage` | `AddLogMessage(msg)` | Implement it to receive the comparison messages |

```csharp
using var formerCom   = geomLibCom.CreateProjectEtalonFormer();
using var comparerCom = formerCom.InvokeAndWrap(f => f.CreateEtalonComparer());
comparerCom.Invoke(c =>
{
    c.IgnoredNodeTypesList = "SomeNodeType,OtherNodeType";
    c.OnAddLogMessage = new EtalonLog();
});

sealed class EtalonLog : ICAMAPIEtalonComparerAddLogMessage
{
    public void AddLogMessage(string msg) => Console.WriteLine(msg);
}
```
