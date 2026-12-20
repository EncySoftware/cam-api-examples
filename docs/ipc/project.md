# ENCY CAM IPC — Project / Technologist Domain

This document covers the **CAMIPC** variants of the Project / Technologist interfaces.
CAMIPC is used when an extension communicates with the ENCY CAM process across a
process boundary (inter-process communication).

For a full description of each interface's purpose, properties, and usage patterns,
see the CAMAPI reference: [`../api/project.md`](../api/project.md).
This document focuses exclusively on **what differs** in the IPC layer.

---

## Key difference: TExecuteContext

Most IPC methods that cross the process boundary take a `[in, out] struct TExecuteContext*`
parameter where the CAMAPI method has an `out TResultStatus` (or nothing). The context carries
`ExecuteSettings` (`ThreadHandle`, `Timeout`) going in and `ResultStatus` (`Code`,
`Description`) coming back — see [`connection.md`](connection.md#texecutecontext).

Raw call: create a context, pass it by `ref`, check `ResultStatus` afterwards:

```csharp
var ctx = new TExecuteContext();
string id = projectCom.Invoke(p => p.GetId(ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception(ctx.ResultStatus.Description);
```

`ComWrapper.Invoke` / `InvokeAndWrap` do **not** create the context. The extension methods of
`CAMIPC.DotnetHelper` (`ProjectHelper`, `TechnologistHelper`, `TechOperationHelper`, …) do:
they build a fresh `TExecuteContext`, pass it, and throw on `rsError`, so the call site looks
like CAMAPI — `projectCom.Id()`. The `Try…` helpers (`TrySetMachineStateAtLength`,
`TrySetMachineStateAtMapPoint`) return the status in an `out TResultStatus` instead of throwing;
`VolumeRemovalGraphHelper.TryCalculate` returns it as its result.
Members without a helper are called raw as above.

The `AsEnumerable()` walks of the operation and MCD node iterators (`TechOperationIteratorHelper`,
`McdNodeIteratorHelper`) do the same on every step: each move and each `Current` takes a fresh
context, and an error throws in the middle of the `foreach`.

---

## Interface mapping

| CAMAPI interface | CAMIPC counterpart |
|---|---|
| `ICamApiProject` | `ICamIpcProject` |
| `ICamApiTechnologist` | `ICamIpcTechnologist` |
| `ICamApiTechOperation` | `ICamIpcTechOperation` |
| `ICamApiTechOperationIterator` | `ICamIpcTechOperationIterator` |
| `ICamApiTechOperationType` | `ICamIpcTechOperationType` |
| `ICamApiTechOperationTypeIterator` | `ICamIpcTechOperationTypeIterator` |
| `ICamApiTechOperationWithGCode` | `ICamIpcTechOperationWithGCode` |
| `ICamApiOperationCatalogList` / `ICamApiOperationCatalog` | `ICamIpcOperationCatalogList` / `ICamIpcOperationCatalog` |
| `ICamApiOperationCatalogItem` / `ICamApiOperationCatalogItemIterator` | `ICamIpcOperationCatalogItem` / `ICamIpcOperationCatalogItemIterator` |
| `ICamApiOperationCatalogGroup` / `ICamApiOperationCatalogOperation` | `ICamIpcOperationCatalogGroup` / `ICamIpcOperationCatalogOperation` |
| `ICamApiApproachReturnRule` / `ICamApiApproachReturnCommand` | `ICamIpcApproachReturnRule` / `ICamIpcApproachReturnCommand` |
| `ICamApiMcdTree` / `ICamApiMcdNode` / `ICamApiMcdNodeIterator` | `ICamIpcMcdTree` / `ICamIpcMcdNode` / `ICamIpcMcdNodeIterator` |
| `ICamApiUserParametersList` / `ICamApiUserParameter` | `ICamIpcUserParametersList` / `ICamIpcUserParameter` |
| `ICamApiRedundantAxesOptimizer` | `ICamIpcRedundantAxesOptimizer` |
| `ICamApiGeomCLData` | `ICamIpcGeomCLData` |
| `ICamApiRedundantAxisGraph` | `ICamIpcRedundantAxisGraph` |
| `ICamApiVolumeRemovalGraph` | `ICamIpcVolumeRemovalGraph` |
| `IStream` of `ICamApiVolumeRemovalGraph.OpenData` | `ICamIpcVolumeRemovalData` |
| `ICamApiToolpathCalculationWork` | `ICamIpcToolpathCalculationWork` |
| `ICamApiPart` | `ICamIpcPart` |
| `ICamApiSetupStage` | `ICamIpcSetupStage` |
| `ICamApiPartStage` | `ICamIpcPartStage` |
| `ICamApiPartAndStageList` | `ICamIpcPartAndStageList` |
| `ICamApiSnapshot` | `ICamIpcSnapshot` |
| `IListCamApiSnapshot` | `IListCamIpcSnapshot` |
| `ICamApiUserTechOperationInfo` | `ICamIpcUserTechOperationInfo` |
| `ICamApiUserTechOperationList` | `ICamIpcUserTechOperationList` |

No IPC counterpart: `ICamApiTechOperationIteratorFilter`, `ICamApiTechOperationOwner`, the
operation solver interfaces (`ICamApiTechOperationSolver` and its context/progress handler) and
`ICamApiSimulationTolerances`.

---

## ICamIpcProject

Obtained with `applicationCom.Project()` (`ApplicationHelper`; raw
`ICamIpcApplication.GetActiveProject(ctx)`). The helper throws `InvalidOperationException` when
there is no active project.

### Differences from ICamApiProject

1. **Data-returning members are functions, not properties.**  In CAMAPI, `Id`,
   `FilePath`, `Technologist` and the rest are COM properties.  In CAMIPC they are explicit
   `GetXxx` functions, each taking `TExecuteContext*`.

   | CAMAPI property | CAMIPC function | Helper |
   |---|---|---|
   | `Id` | `GetId(ctx)` | `Id()` |
   | `FilePath` | `GetFilePath(ctx)` | `FilePath()` |
   | `Technologist` | `GetTechnologist(ctx)` | `Technologist()` |
   | `Snapshots` | `GetSnapshots(ctx)` | `Snapshots()` |
   | `NCMaker` | `GetNCMaker(ctx)` | `NCMaker()` |
   | `GeomImporter` | `GetGeomImporter(ctx)` | `GeomImporter()` |
   | `IsModified` | `GetIsModified(ctx)` | `IsModified()` |
   | `PLMItemId` | `GetPLMItemId(ctx)` | `PLMItemId()` |
   | `PLMConnectionId` | `GetPLMConnectionId(ctx)` → `GUID` | `PLMConnectionId()` |

   `GetIsModified` is a live check of the same condition that triggers the save prompt on
   close. `GetFilePath` is the file the user opened: a project on an external source (network
   path, removable drive, cloud folder) is worked on in a temp copy, but the path reported stays
   the source one. `GetPLMItemId` is empty and `GetPLMConnectionId` is an empty GUID when the
   project did not come from PLM.

2. **`ToolsList`, `CoordinateSystems`, `MachineInformation`, `Machine`, `Simulator`,
   `GeomModel`, `FeatureFinder`, `MachineTools`** remain read-only properties (no `ctx`) on
   `ICamIpcProject` — they return IPC-variant types (`ICamIpcMachiningToolsList`,
   `ICamIpcListCoordinateSystem`, `ICamIpcMachineInfo`, `ICamIpcMachine`, `ICamIpcSimulator`,
   `ICamIpcGeometryModel`, `ICamIpcFeatureFinder`, `ICamIpcMachineTools`). The geometry model
   property is `GeomModel` over IPC and `CAMAPIGeomModel` in CAMAPI. `MachineTools` is nil in the
   classic tools mode. Helpers exist for `Machine()`, `Simulator()`, `GeomModel()`,
   `FeatureFinder()` (`ProjectHelper`) and `MachineTools()` (`ToolAssembliesHelper`, a null wrapper
   in the classic tools mode); for the others use `projectCom.InvokeAndWrap(p => p.ToolsList)`.
   `FeatureFinder` is the feature-recognition axis — see [`feature-finder.md`](feature-finder.md);
   `MachineTools` holds the tools installed in the machine magazines — see
   [`tools-machine.md`](tools-machine.md#tool-assemblies--camipctoolassemblies).
   The simulation scene of the project is not a property but a cast of the project:
   `projectCom.AsSimulationScene()` (`SimulationSceneHelper`, a null wrapper when the project has no
   scene) — see [`simulation-scene.md`](simulation-scene.md).

3. **Mutating methods take `ctx`:**
   - `SetMachine(guid, filePath, typeName, ctx)` assigns a machine to the project (helper
     `SetMachine(guid, filePath, typeName)`).
   - `SetOperationTool(operationId, toolId, ctx)` sets the tool of an operation.
   - `DetachFromFile(ctx)` (helper `DetachFromFile()`, throws on `rsError`) mirrors
     `ICamApiProject.DetachFromFile`: the project becomes a new project with the content of its file,
     `GetFilePath` becomes empty, and Save asks for a path in the projects folder and does not write over
     the file by itself. While the project is being saved the call ends with `rsError`. Use it after
     `ICamIpcApplication.OpenProjectFile` to open a file as a template — see
     [`../api/project.md`](../api/project.md#detaching-the-project-from-its-file).
   - `LoadMachineFromXmlProp(ctx)` (helper `LoadMachineFromXmlProp()`) rebuilds the machine from
     its current XML properties — the apply step after editing `Machine.XMLProp`, for example
     flipping an `ActiveNode` selector to add or remove a turn table or a tail stock. **Until it is
     called, the XML and the machine in memory disagree.** Unlike `Machine.LoadFromOperationXml`,
     which reloads the machine object alone, it also rebuilds everything derived from the machine:
     the initial machine state, the operation enability, the toolpath and the simulation. See
     [`../api/tools-machine.md`](../api/tools-machine.md#icamapimachine) for the walkthrough.

4. **`SaveClData(fileName, iterator, ctx)`** and **`SaveCLDataInfo(fileName, iterator, ctx)`**
   take `ICamIpcTechOperationIterator*` (the IPC variant); nil means all operations enabled for
   postprocessing, and the file must have the `inpcld` extension. Only `SaveCLDataInfo` returns
   an `ICamIpcNCMakerCLDataInfo` that can be passed to `NCMaker.GenerateNC` — helper
   `SaveCLDataInfo(fileName, iteratorCom = null)`. `ProjectHelper.GenerateNCProgram(postProcessorFilePath,
   outputFolder, ncFileName, settingsXml)` does the whole postprocessing the way the postprocessing
   window does; see [`nc-simulation.md`](nc-simulation.md).

5. **`RegisterHandler(ident, handler, listener, ctx)` / `UnregisterHandler(ident, ctx)`** accept
   `ICamIpcEventHandler*` and `ICamIpcEventListener*` (rather than `ICamApiEventHandler*` and an
   `IListString*` event filter). Helpers: `RegisterHandler(ident, handler, listener)`,
   `UnregisterHandler(ident)`.

6. **`GetInstanceId()`** — most IPC objects expose `GetInstanceId()` (no ctx), which returns
   the IPC object identifier used for message routing. CAMAPI objects have no equivalent.
   `ICamIpcSnapshot` and `IListCamIpcSnapshot` do not have it.

7. **Not over IPC:** `SimulationTolerances`.

### IPC event handlers

Register them through `ICamIpcProject.RegisterHandler`; they mirror the CAMAPI handlers:

| Handler interface | Method |
|---|---|
| `ICamIpcHandlerProjectBeforeSave` | `ProjectBeforeSave(handlerIdent, project)` |
| `ICamIpcHandlerProjectAfterSave` | `ProjectAfterSave(handlerIdent, project)` |
| `ICamIpcHandlerProjectGeometryImported` | `ProjectGeometryImported(handlerIdent, project, files)` — `files` (`IListString`) are the imported file paths |
| `ICamIpcHandlerProjectNCProgramGenerated` | `ProjectNCProgramGenerated(handlerIdent, project, results)` — `results` (`ICamIpcNCGenerationResults`) hold the NC files |

---

## ICamIpcTechnologist

Obtained with `projectCom.Technologist()`.

### Differences from ICamApiTechnologist

1. **All mutating and querying methods take `TExecuteContext*`.**

   | CAMAPI | CAMIPC |
   |---|---|
   | `GetActiveReorderingModeOfTechnology(out status)` | `GetActiveReorderingModeOfTechnology(ctx)` |
   | `GetActiveReorderingModeOfSimulation(out status)` | `GetActiveReorderingModeOfSimulation(ctx)` |
   | `GetOperations(mode, out status)` | `GetOperations(mode, ctx)` |
   | `CalculateToolpath(links, out status)` | `CalculateToolpath(links, ctx)` |
   | `CalculateAllOperationsToolpath(links, out status)` | `CalculateAllOperationsToolpath(links, ctx)` |
   | `ResetToolpath()` | `ResetToolpath(ctx)` |
   | `ResetAllOperationsToolpath()` | `ResetAllOperationsToolpath(ctx)` |
   | `SwitchOperationEnability()` | `SwitchOperationEnability(ctx)` |
   | `GetAvailableOperationTypeIds(out status)` | `GetAvailableOperationTypeIds(ctx)` |
   | `CreateOperation(typeId, afterId, protoId, out status)` | `CreateOperation(typeId, afterId, protoId, ctx)` |
   | `CreatePart(externalId, out status)` | `CreatePart(externalId, ctx)` |
   | `CreateSetupStage(out status)` | `CreateSetupStage(ctx)` |
   | `DeleteOperation(id, out status)` | `DeleteOperation(id, ctx)` |
   | `DeletePart(partIdx, out status)` | `DeletePart(partIdx, ctx)` |
   | `DeletePartStage(partIdx, stageIdx, incl, out status)` | `DeletePartStage(partIdx, stageIdx, incl, ctx)` |
   | `DeleteSetupStage(stageIdx, out status)` | `DeleteSetupStage(stageIdx, ctx)` |
   | `CreateOperationFromUserTemplate(userOpId, afterId, out status)` | `CreateOperationFromUserTemplate(userOpId, afterId, ctx)` |
   | `GetOperationById(opId, out status)` | `GetOperationById(opId, ctx)` |
   | `MoveOperation(opId, afterId, out status)` | `MoveOperation(opId, afterId, ctx)` |
   | `ExportOperation(opId, filePath, out status)` | `ExportOperation(opId, filePath, ctx)` |
   | `ImportOperation(filePath, afterId, out status)` | `ImportOperation(filePath, afterId, ctx)` → `IListString` |
   | `CopyOperation(sourceId, afterId, out status)` | `CopyOperation(sourceId, afterId, ctx)` |

2. **`CurrentOperation` is read-only** in CAMIPC (`propertyR`).  To change the
   current operation use the separate procedure:
   ```
   SetCurrentOperation(operation, ctx)
   ```
   In CAMAPI, `CurrentOperation` is `propertyRW` so it can be set directly.

3. **`GetPartAndStageList`** is a function with `ctx` in CAMIPC:
   ```
   GetPartAndStageList(ctx) → ICamIpcPartAndStageList*
   ```
   In CAMAPI it is a read-only property `PartAndStageList`.

4. **`RootOperation`, `OperationTypes`** (`ICamIpcTechOperationTypeIterator*`) and
   **`OperationCatalogList`** (`ICamIpcOperationCatalogList*`, the IPC mirror of the
   "New operation" window catalogs, see below) remain read-only properties (no ctx).

5. **`RegisterHandler(ident, handler, listener, ctx)` / `UnregisterHandler(ident, ctx)`** take the
   IPC handler and listener, as on `ICamIpcProject` (see [Technology events](#technology-events) below).

6. **Not over IPC:** `ResetToolpathLocked`.

### .NET helper — TechnologistHelper

| Helper | Description |
|---|---|
| `RootOperation()` | Root of the operations tree |
| `GetOperations(mode)` / `EnumerateOperations(mode)` | Iterator / depth-first enumeration of the tree for a `TCamApiReorderingMode` |
| `EnumerateOperationTypes()` | Operation types available in the technologist |
| `GetChannelOperations(channelIndex)` | Operations assigned to a simulator channel (by `GetChannelIndex`) |
| `CreateOperation(typeId, afterId, protoId)` | Create an operation |
| `GetOperationById(id)`, `MoveOperation(id, afterId)` | Find / move an operation. Pass the root operation id as `afterId` to make it the first one; the id of the last operation inside a group to place it into that group |
| `ExportOperation(id, filePath)` | Save the operation with its sub-tree to an `.eop` file |
| `ImportOperation(filePath, afterId = "")` | Insert the operations of an `.eop` file; empty `afterId` appends them to the end; returns the ids of the inserted operations |
| `CopyOperation(sourceId, afterId = "")` | Copy-paste an operation with its sub-tree; empty `afterId` inserts the copy right after the source, the root id makes it the first one |
| `ResetAllOperationsToolpath()` | Drop the toolpath of every operation |
| `CalculateAllOperationsToolpath(calcLinks)` / `…Async(calcLinks)` / `…Sync(appCom, calcLinks, timeoutMs, pollMs)` | See [Calculating toolpaths over IPC](#calculating-toolpaths-over-ipc) |
| `OperationCatalogList()` | Operation catalogs |
| `RegisterHandler(ident, handler, listener)` / `UnregisterHandler(ident)` | Technology events |

There is no helper for `CurrentOperation` / `SetCurrentOperation`, `GetPartAndStageList`,
`CreatePart`, `CreateSetupStage`, the `Delete…` methods, `CreateOperationFromUserTemplate`,
`GetAvailableOperationTypeIds`, the `GetActiveReorderingModeOf…` pair, `CalculateToolpath`,
`ResetToolpath` or `SwitchOperationEnability` — call them raw.

### Calculating toolpaths over IPC

- `CalculateAllOperationsToolpath(calcLinks)` blocks until the calculation is over. The helper
  sets `ExecuteSettings.ThreadHandle = 1`, so the calculation runs in a worker thread of ENCY,
  not in its main one.
- A blocking call holds the IPC connection of the application. An operation that makes machine
  CLData waits inside the calculation for frames the application has yet to send, and an
  application that reads operations in a synchronous `ToolpathCalculated` handler calls ENCY
  while ENCY waits for it. Both need the asynchronous form:
  - `CalculateAllOperationsToolpathAsync(calcLinks)` sends the call with
    `ExecuteSettings.Timeout = -1`: ENCY queues the command and answers at once. How it ended
    comes separately, through `ApplicationHelper.WaitForAsyncWork` (after `StartAsyncWork`).
  - `CalculateAllOperationsToolpathSync(appCom, calcLinks, timeoutMs = 600000, pollMs = 200)`
    does the whole round: starts the asynchronous work listener if it is not started, sends the
    call asynchronously, polls `ApplicationHelper.IsBusy` and reads the verdict; throws
    `TimeoutException` when ENCY is still busy after `timeoutMs`.
- A calculation that **crashed** throws. An operation that simply did not compute — no geometry,
  no tool, out of limits — is marked as failed inside the project and the calculation as a whole
  ends normally: a call that returned means "did not crash", not "the toolpath is there". Read
  `opCom.Calculated()` of each operation.
- `CalculateToolpath` and `CalculateAllOperationsToolpath` fail while a toolpath calculation runs.
  The calculation is a work of the kind `"ToolpathCalculation"` of `ICamIpcRunningWorkManager`: with
  `ExecuteSettings.Timeout = -1` the call returns once ENCY queues the calculation; then follow its
  work there and cancel it with its token — see [`running-works.md`](running-works.md). A work of that
  kind answers `ICamIpcToolpathCalculationWork`: `GetOperationIds(ctx)` → `IListString` (helpers
  `workCom.AsToolpathCalculationWork()` of `RunningWorkHelper`, then `GetOperationIds()` of
  `ToolpathCalculationWorkHelper`), plus `GetInstanceId()`. Semantics:
  [`../api/project.md`](../api/project.md#toolpath-calculation-as-a-running-work).

### Operation catalogs — ICamIpcOperationCatalogList

IPC mirror of the CAMAPI operation catalog tree ([`../api/project.md`](../api/project.md#icamapioperationcatalog--new-operation-window-catalogs)). The tree-walking and mutation methods take `ctx`; scalar properties do not:

- `ICamIpcOperationCatalogList` — `Count`, `Catalog[i]`; `BeginUpdate(ctx)`/`EndUpdate(ctx)` batch, `CreateCatalog(name, ctx)` (a copy of the active catalog), `DeleteCatalog(catalog, ctx)`, `Import(zip, ctx)`, `Export(catalog, zip, ctx)`. In CAMAPI `BeginUpdate` takes nothing.
- `ICamIpcOperationCatalog` — `Id`, `Name` (RW), `IsActive` (RW, set true to activate); `GetItems(ctx)`, `FindOperation(typeId, ctx)`, `AddGroup(parent, index, caption, ctx)`, `MoveItem(item, newParent, index, ctx)`, `DeleteItem(item, ctx)`.
- `ICamIpcOperationCatalogItem` — `Id`, `Kind` (`TCamApiOperationCatalogItemKind`), `Caption` (RW), `Visible` (RW), `Parent`, `Order`; cast to `ICamIpcOperationCatalogGroup` (`IconFile`, RW) or `ICamIpcOperationCatalogOperation` (`TypeId`, `IsUserOperation`) by `Kind` via `AsInstanceOf`.
- `ICamIpcOperationCatalogItemIterator` — `Next`, `Current`, `Reset`.

All add `GetInstanceId()`.

Helpers: `OperationCatalogListHelper` (`Count()`, `Catalog(i)`, `EnumerateCatalogs()`,
`BeginUpdate()`, `EndUpdate()`, `CreateCatalog(name)`, `DeleteCatalog(catalogCom)`,
`Import(filePath)`, `Export(catalogCom, filePath)`), `OperationCatalogHelper` (`Id()`, `Name()`,
`SetName(value)`, `IsActive()`, `Activate()`, `EnumerateItems()`, `FindOperation(typeId)`,
`AddGroup(…)`, `MoveItem(…)`, `DeleteItem(itemCom)`), `OperationCatalogItemHelper` (`Id()`,
`Kind()`, `Caption()`/`SetCaption()`, `Visible()`/`SetVisible()`, `Parent()`, `Order()`,
`AsGroup()`, `AsOperation()`, `IconFile()`/`SetIconFile()`, `TypeId()`, `IsUserOperation()`).

### Technology events

Register them through `ICamIpcTechnologist.RegisterHandler`:

| Handler interface | Method |
|---|---|
| `ICamIpcHandlerTechnologistOperationAdded` | `OperationAdded(handlerIdent, operation: ICamIpcTechOperation*)` — right after a new operation is added |
| `ICamIpcHandlerTechnologistToolpathCalculated` | `ToolpathCalculated(handlerIdent, operation: ICamIpcTechOperation*)` — right after the body toolpath of any operation of the technology is (re)computed |

The CAMAPI equivalents are `ICamApiHandlerTechnologistOperationAdded` and
`ICamApiHandlerTechnologistToolpathCalculated`.

`ToolpathCalculated` takes **only a synchronous handler**: `ICamIpcEventHandler.GetTimeOut` of its
interface must return 0 or more (-1 means asynchronous, the default; 0 means wait without a
limit), otherwise the registration fails. Calls of a synchronous handler to ENCY wait while the
application waits for a blocking call of its own, so an application that reads the operation in
the handler calculates asynchronously — `CalculateAllOperationsToolpathSync`.

---

## ICamIpcTechOperation

### Differences from ICamApiTechOperation

1. **Status-flag accessors are functions with `ctx`** (rather than properties):

   | CAMAPI property | CAMIPC function |
   |---|---|
   | `Id` | `GetId(ctx)` |
   | `Name` (RW) | `GetName(ctx)` / `SetName(name, ctx)` |
   | `Enabled` | `GetEnabled(ctx)` |
   | `Calculated` | `GetCalculated(ctx)` |
   | `Simulated` | `GetSimulated(ctx)` |
   | `IsRapidError` | `GetIsRapidError(ctx)` |
   | `IsHolderError` | `GetIsHolderError(ctx)` |
   | `IsCompensationError` | `GetIsCompensationError(ctx)` |
   | `IsPlungeError` | `GetIsPlungeError(ctx)` |
   | `IsTravelError` | `GetIsTravelError(ctx)` |
   | `IsCollisionError` | `GetIsCollisionError(ctx)` |
   | `IsGougeError` | `GetIsGougeError(ctx)` |
   | `IsToolOverloadError` | `GetIsToolOverloadError(ctx)` |
   | `IsTurnDirectionError` | `GetIsTurnDirectionError(ctx)` |
   | `IsMachiningResultCalculated` | `GetIsMachiningResultCalculated(ctx)` |
   | `IsError` | `GetIsError(ctx)` |
   | `NeedDeleteChips` | `GetNeedDeleteChips(ctx)` |
   | `ChannelIndex` | `GetChannelIndex(ctx)` |

   Helpers exist only for `Id()`, `Calculated()`, `GetNeedDeleteChips()` and `ChannelIndex()`;
   read the others raw: `opCom.Invoke(op => op.GetName(ref ctx))`.

2. **`XMLProp`** returns `ICamIpcXmlPropPointer*` instead of `IST_XMLPropPointer*`. Its indexed
   accessors (`Flt`, `Int`, `Bol`, `Str`, `Ptr`, `Arr`, `CStr`, `PropExists`) mirror the CAMAPI
   ones; it also has ctx-taking `GetFloat`/`SetFloat`, `GetInteger`/`SetInteger`,
   `GetBoolean`/`SetBoolean`, `GetString`/`SetString`, `GetCalculatedString`, `GetPointer`,
   `GetArray` that report a missing property as an error. The helpers `Flt(name)`/`SetFlt(name, v)`,
   `Int`/`SetInt`, `Bol`/`SetBol`, `Str`/`SetStr`, `Ptr`, `Arr`, `CStr` use those and throw;
   their `ignoreMissing` overloads skip a missing property. See
   [`application.md`](application.md#icamipcxmlproppointer--icamipcxmlproparray).

3. **`LoadFromXmlProp` / `SaveToXmlProp`** accept / return `ICamIpcXmlPropPointer*`
   and take `ctx`:
   ```
   LoadFromXmlProp(xmlProp: ICamIpcXmlPropPointer*, ctx)
   SaveToXmlProp(ctx) → ICamIpcXmlPropPointer*
   ```

4. **Properties that remain as properties (no ctx):**
   `XMLProp`, `Machine`, `WorkpieceCoordinateSystem`, `MachineConfiguration`,
   `ApproachRule` (RW), `ReturnRule` (RW), `ModelFormerJobAssignment`,
   `ModelFormerPart`, `ModelFormerWorkpiece`, `ModelFormerRestrictions`,
   `ModelFormerFixtures`, `ModelFormerHoles`, `McdTree`, `RecoveryMcdTree`, `UserParameters`.

5. **Functions with `ctx` that return the value** (CAMAPI returns it through an `out` parameter
   or a property):
   - `GetTimeStatistics(ctx)`, `GetBlocksStatistics(ctx)`, `GetLengthStatistics(ctx)`,
     `GetVolumeStatistics(ctx)` → `TCamApiTechOperation…Statistics` (helpers of the same names).
   - `GetRedundantAxesOptimizer(ctx)` → `ICamIpcRedundantAxesOptimizer*`.
   - `GetVolumeRemovalGraph(ctx)` → `ICamIpcVolumeRemovalGraph*`; fails for a group of operations —
     see [below](#material-removal-graph--icamipcvolumeremovalgraph).
   - `InitMachineEvaluator(evaluator: ICamIpcMachineEvaluator*, ctx)` — set the evaluator to the
     state of this operation (axes, flips, robot mode, setup coordinate system, external axes)
     before solving with `CalcNextPos5D` — otherwise the solver runs with default flips and a
     disabled positioner; helper `InitMachineEvaluator(evalCom)`. The evaluator comes from
     `ICamIpcMachine.CreateEvaluator()` (helper `machineCom.CreateEvaluator()`).
   - The custom approach/return members — see [below](#custom-approachreturn-over-ipc).

6. **Missing in CAMIPC vs CAMAPI:**
   - `OperationType` (type-id string), `IsGroup`, `Notes`, `FullName`, `Units`, `LCS`
   - `PartIndex` / `SetupStageIndex`
   - `Technologist` (back-reference), `ToolEntity`
   - `GetPropIterator`, `OperationTag`
   - `HasToolpath`, `ExportToolpath`, `GetParentOperation` / `GetFirstChildOperation` /
     `GetNextSiblingOperation`
   - Feeds (`GetFeedValue`, `SetFeedValue`, `SetFeedOutputMeasurement`), coolant tubes,
     spindle state and its setters, `GetStocks`
   - `ResetToolpathLocked`, `ApproachCalculated`, `ReturnCalculated`, `GetOperationDefaults`,
     `RevertToCalculatedInputs` and the related revert members, `UsesCSType`
   - `RegisterHandler` / `UnregisterHandler`

   These are available in-process only via `ICamApiTechOperation`.

### Model formers — the workpiece

The `ModelFormer…` properties return `ICamIpcModelFormer*` (CAMAPI: `ICamApiModelFormer*`);
helpers `ModelFormerJobAssignment()`, `ModelFormerPart()`, `ModelFormerWorkpiece()`,
`ModelFormerRestrictions()`, `ModelFormerFixtures()`, `ModelFormerHoles()`.

- **`ModelFormerWorkpiece` is the workpiece** (the stock) of the operation;
  `ModelFormerPart` is the part, `ModelFormerJobAssignment` the job assignment,
  `ModelFormerRestrictions` the restrictions, `ModelFormerFixtures` the fixtures.
- `ModelFormerHoles` holds the plunge points: pre-drilled holes the tool enters the material
  through instead of the plunge strategy of the operation; holes are added through
  `ICamIpcModelFormerWithHoles`. It is nil (a null wrapper) when the operation does not take
  plunge points; the holes of drilling operations are their job assignment.
- **No bounding box over IPC.** `ICamIpcModelFormer` has no counterpart of the CAMAPI
  `ICamApiModelFormer.GetBoundingBox(lcs)`, which gives the workpiece box in-process.

The model former interfaces themselves are described in
[`nc-simulation.md`](nc-simulation.md#icamipcmodelformer-family--geometry-model-assignment-ipc).

### .NET helper — TechOperationHelper

`Id()`, `Calculated()`, `GetNeedDeleteChips()`, `ChannelIndex()`, the six `ModelFormer…()`
helpers, `MachineConfiguration()`, `McdTree()`, `RecoveryMcdTree()`, `GetUserParameters()`,
`GetRedundantAxesOptimizer()`, `GetVolumeRemovalGraph()`, `InitMachineEvaluator(evalCom)`, `GetTimeStatistics()`,
`GetBlocksStatistics()`, `GetLengthStatistics()`, `GetVolumeStatistics()`, `GetApproachRule()`,
`GetReturnRule()`, `GetApproachIsCustom()`, `GetReturnIsCustom()`, `ApplyApproachRuleAsCustom()`,
`ApplyReturnRuleAsCustom()`. `TechOperationWithGCodeHelper.AsWithGCode()` — see below.
`ToolAssembliesHelper.AsWithToolAssembly()` casts the operation to
`ICamIpcTechOperationWithToolAssembly` (a null wrapper when the operation does not support it) —
see [`tools-machine.md`](tools-machine.md#tool-assemblies--camipctoolassemblies).

### IPC event handlers on ICamIpcTechOperation

| Handler interface | Event | Difference from CAMAPI |
|---|---|---|
| `ICamIpcHandlerTechOperationInitModelFormers` | `InitModelFormers(modelFormer)` — model formers initialised | Parameter type is `IUnknown*` instead of `ICamApiModelFormer*` |
| `ICamIpcHandlerTechOperationLoadFromXmlProp` | `LoadFromXmlProp(xmlProp)` — properties loaded from XML | Uses `IST_XMLPropPointer*` (same type as CAMAPI, not `ICamIpcXmlPropPointer*`) |
| `ICamIpcHandlerTechOperationSaveToXmlProp` | `SaveToXmlProp(xmlProp)` — properties saved to XML | Uses `IST_XMLPropPointer*` |
| `ICamIpcHandlerTechOperationToolChanged` | `ToolChanged(tool: ICamIpcMachiningTool*, justPropertyChange: boolean)` — tool changed | No `handlerIdent` parameter; extra `justPropertyChange` |
| `ICamIpcHandlerTechOperationToolpathCalculated` | `ToolpathCalculated(operation)` — body toolpath (re)computed | Receives only `operation` — no `handlerIdent` parameter, unlike the CAMAPI handler |

`justPropertyChange = true` means only a property on the existing tool changed (the tool itself
was not replaced).

`ToolpathCalculated` fires only on a real **body** recompute — not for link/approach
recomputes, and not when a locked operation keeps its frozen toolpath.

`ICamIpcTechOperation` has no `RegisterHandler`. To follow toolpath recomputes from an IPC
client, register `ICamIpcHandlerTechnologistToolpathCalculated` on the
[technologist](#technology-events).

### Custom approach/return over IPC

The same structural editor as CAMAPI ([`../api/project.md`](../api/project.md#custom-approachreturn-as-a-command-list)),
but wired differently — worth reading even if you know the in-process API:

| CAMAPI | CAMIPC |
|---|---|
| `GetApproachRuleIsCustom(out rule)` — one call returns the flag *and* a seeded rule | `GetApproachRule(ctx)` and `GetApproachIsCustom(ctx)` — **two separate calls** |
| `SetApproachRuleIsCustom(rule)` — takes the rule you built | `ApplyApproachRuleAsCustom(ctx)` — **no argument**; persists the live list |

The return side mirrors it: `GetReturnRule(ctx)`, `GetReturnIsCustom(ctx)`,
`ApplyReturnRuleAsCustom(ctx)`.

Over IPC the rule object is **live over the operation**: mutate its commands in place, then
call `ApplyApproachRuleAsCustom` / `ApplyReturnRuleAsCustom` to commit. There is nothing to
pass back, because the rule you edited *is* the operation's list.

The order is `GetReturnRule()` (`GetApproachRule()`) → edit the commands (`Clear`,
`AddCommand`, `SetAxisValue` / `SetAxisAuto` / `SetAxisUnset`) → `ApplyReturnRuleAsCustom()`
(`ApplyApproachRuleAsCustom()`). Call `Apply…AsCustom` **after** the edits: edits without it
show when the commands are read back, but reach neither the rule of the operation nor the
calculation. `Apply…AsCustom` puts the rule into the operation at once, and an operation that is
already calculated rebuilds that transition at once.

A return by PHYSICGOTO to Z = 500, the other axes unset:

```csharp
using (var ruleCom = opCom.GetReturnRule())
{
    ruleCom.Clear();
    using var cmdCom = ruleCom.AddCommand((int)TCamApiApproachReturnPositionType.aprtPhysicGoto);
    for (var i = 0; i < cmdCom.AxisCount(); i++)
    {
        if (cmdCom.GetAxisId(i) == "Z")
            cmdCom.SetAxisValue(i, 500);
        else
            cmdCom.SetAxisUnset(i);
    }
}
opCom.ApplyReturnRuleAsCustom();
```

The same rule as text — `ApproachRule` / `ReturnRule` have no helper over IPC:

```csharp
opCom.Invoke(op => op.ReturnRule = "G53 Z(500)");
```

The accepted values, what happens to text that does not parse as a rule, and how to set a
custom rule in ENCY 3.4.1 are in
[`../api/project.md`](../api/project.md#approach-and-return-rules).

`ICamIpcApproachReturnRule`: `GetCommandCount`, `GetCommand(index)`,
`AddCommand(positionType)`, `DeleteCommand(index)`, `Clear` — all with `ctx`. Helpers:
`CommandCount()`, `GetCommand(index)`, `AddCommand(positionType)`, `DeleteCommand(index)`, `Clear()`.

`ICamIpcApproachReturnCommand`: `GetPositionType` / `SetPositionType`, `GetAxisCount`, and
per-axis `GetAxisId`, `GetAxisKind`, `GetAxisMode`, `GetAxisValue`, `SetAxisValue`,
`SetAxisAuto`, `SetAxisUnset` — all with `ctx`. Helpers keep the names, except `AxisCount()`.

> **Position type, axis mode and axis kind are plain `integer` over IPC**, not enums — pass
> and compare the ordinals of `TCamApiApproachReturnPositionType`,
> `TCamApiApproachReturnAxisMode` and `TCamApiApproachReturnAxisKind`. The value tables are in
> [`../api/project.md`](../api/project.md#custom-approachreturn-as-a-command-list).

> `SetPositionType` rebuilds the command's axis set, so set it before the axis values and
> re-read `GetAxisCount` afterwards.

### MCD tree

`McdTree` / `RecoveryMcdTree` (properties; nil when the operation is not calculated or the
recovery toolpath is not available) return `ICamIpcMcdTree`; helpers `opCom.McdTree()` /
`opCom.RecoveryMcdTree()` give a null wrapper then. Over IPC everything takes `ctx`:
`ICamIpcMcdTree.GetNodes(ctx)` (helper `McdTreeHelper.GetNodes()`, positioned at the root);
`ICamIpcMcdNodeIterator.MoveToChild(ctx)`, `MoveToSibling(ctx)`, `MoveToParent(ctx)`,
`Current(ctx)`, `Reset(ctx)` (`McdNodeIteratorHelper`: the same names without `ctx`, plus
`AsEnumerable()` for a depth-first walk). The node members that are properties in CAMAPI are
functions:

| CAMAPI property (`ICamApiMcdNode`) | CAMIPC function (`ICamIpcMcdNode`) | Helper (`McdNodeHelper`) |
|---|---|---|
| `Caption` | `GetCaption(ctx)` | `Caption()` |
| `Info` | `GetInfo(ctx)` | `Info()` |
| `IsError` | `GetIsError(ctx)` | `IsError()` |
| `CommandCode` | `GetCommandCode(ctx)` → `TCLDataCommandCode` | `CommandCode()` |
| `Simulated` | `GetSimulated(ctx)` | `Simulated()` |
| `RemovedMaterial` | `GetRemovedMaterial(ctx)` | `RemovedMaterial()` |

- `GetCommandCode` is the CLData command of the node: `cmdGoTo` for a linear move, `cmdCircle` for
  an arc, `cmdMultiGoto` and `cmdMultiArc` for their multi-axis forms; `cmdNone` for a node that is
  not a CLData command. Whether a move is rapid is told by the feed mode of the channel
  (`ICamIpcMachineEvaluator.GetChannelFeed`, helper `ChannelFeed(channelIndex)`).
- `GetSimulated` — the stock simulation, fast or smooth, has processed the node. A reset of the
  simulation statuses clears it; after `ICamIpcSimulator.ResetSimulationResults` it may stay.
- `GetRemovedMaterial` — the stock simulation found that the tool removed material on this move or
  drilling cycle (a touch of the holder counts too); false before the node is simulated.

Semantics: [`../api/project.md`](../api/project.md#mcd-tree-machine-side-cldata).

### User parameters

`UserParameters` is a property over IPC (CAMAPI: `GetUserParameters(out status)`), returning
`ICamIpcUserParametersList`: `GetCount(ctx)`, `GetItem(index, ctx)`, `FindByName(name, ctx)`
(nil if absent), `IndexOf(name, ctx)` (-1 if absent), `Add(name, value, comment, ctx)` (updates
an existing name), `Delete(name, ctx)` (false if absent). `ICamIpcUserParameter`:
`GetName(ctx)`, `GetValue(ctx)`/`SetValue(value, ctx)`, `GetComment(ctx)`/`SetComment(value, ctx)`.
Helpers: `opCom.GetUserParameters()`; list `Count()`, `GetItem(i)`, `FindByName(name)` (a null
wrapper if absent), `IndexOf(name)`, `Add(name, value, comment = "")`, `Delete(name)`; parameter
`Name()`, `Value()`, `SetValue(v)`, `Comment()`, `SetComment(v)`. All of them throw on an error; a
missing name is not one.

### Redundant axes optimizer — ICamIpcRedundantAxesOptimizer

Same members as `ICamApiRedundantAxesOptimizer`
([`../api/project.md`](../api/project.md#redundant-axes-optimizer--icamapiredundantaxesoptimizer)),
obtained with `opCom.GetRedundantAxesOptimizer()` (throws when the operation has no redundant axes
data): the settings (`Resolution`, `Step`, `StepFromToolDiameter`, `CheckCollisions`,
`CheckWorkpiece`, `CheckPart`, `CheckJointLinks`, `SafeDistanceX`, `SafeDistanceY`) and
`AxisCount`, `CurrentAxis`, `HasMap`, `GraphPointCount` are properties without `ctx`;
`GetAxisName(i, ctx)`, `SelectAxis(i, ctx)`, `BuildMap(ctx)`, `BuildGraph(ctx)`,
`UpdateToolpath(ctx)`, `GetMapInfo(ctx)`, `GetMapRow(row, ctx)`, `GetMapZone(row, zone, ctx)`,
`GetGraphPoint(i, ctx)`, `GetAxisGraph(i, ctx)`, `GetGeomCLData(ctx)`,
`SetMachineStateAtLength(evaluator, L, ctx)`,
`SetMachineStateAtMapPoint(evaluator, L, axisValue, turns, ctx)` and
`GetMapRange(out axisMin, out axisMax, ctx)` take `ctx` where CAMAPI has `out ResultStatus`, and
return the value directly (`GetMapRange` in its two `out` parameters). The records and enums are the
CAMAPI ones from `CAMAPI.TechOperation`: `TCamApiRedundantAxesMapInfo`,
`TCamApiRedundantAxesMapRow`, `TCamApiRedundantAxesMapZone`, `TCamApiRedundantAxesGraphPoint`,
`TCamApiRedundantAxesZoneKind` and `TCamApiRedundantAxesTurns` — where `SetMachineStateAtMapPoint`
takes the turns of the robot joints from:

| `TCamApiRedundantAxesTurns` | Meaning |
|---|---|
| `ratToolpath` (0) | As on the toolpath along the graph at the same length |
| `ratEvaluator` (1) | Nearest to the axes the evaluator holds before the call |

The settings start as the operation keeps them for the current axis and are written into it by
`BuildMap` and `BuildGraph`.

What differs over IPC:

- `GetMapRow` brings the zones of the row with it in one request; `GetMapZone` of that row reads
  them as of the last `GetMapRow` of that row, without another request.
- After the project has changed the object no longer works: its methods fail and its properties
  throw — take it from the operation again. `CurrentAxis` is -1 when the operation is deleted.
- `GetGeomCLData` returns `ICamIpcGeomCLData` and `GetAxisGraph` returns
  `ICamIpcRedundantAxisGraph` (both below) instead of their `ICamApi…` counterparts, and the
  evaluator of `SetMachineStateAt…` is an `ICamIpcMachineEvaluator`.
- `SetMachineStateAtLength` and `SetMachineStateAtMapPoint` return the state and report a failure
  in `ctx` at the same time. They fail when the operation has no toolpath or `L` is out of
  `0..FullLength` (beyond it by 1e-6 mm or less is taken at the nearest end);
  `SetMachineStateAtMapPoint` also when the axis has no map, and with an axis value out of
  `GetMapRange` it fails **and** returns `rzkOutOfLimits`. The `Try…` helpers keep both results;
  the other helpers throw on the error.

| Helper (`RedundantAxesOptimizerHelper`) | Description |
|---|---|
| `GetAxisCount()`, `GetAxisName(index)` | Axes of the optimizer — the axis tabs of the window; `GetAxisName` throws when the index is out of range |
| `GetCurrentAxis()`, `SelectAxis(index)` | Current axis; selecting one reloads the settings from the operation for it |
| `GetResolution()` / `SetResolution(v)`, `GetStep()` / `SetStep(v)`, `GetStepFromToolDiameter()` / `SetStepFromToolDiameter(v)` | Map resolution and step |
| `GetCheckCollisions()` / `SetCheckCollisions(v)`, `GetCheckWorkpiece()` / `SetCheckWorkpiece(v)`, `GetCheckPart()` / `SetCheckPart(v)`, `GetCheckJointLinks()` / `SetCheckJointLinks(v)` | Checks made when building the map |
| `GetSafeDistanceX()` / `SetSafeDistanceX(v)`, `GetSafeDistanceY()` / `SetSafeDistanceY(v)` | Safe distance of the graph: X in mm along the toolpath, Y in percent of the axis range of the map, up to 33.3 |
| `BuildMap()`, `HasMap()`, `BuildGraph()`, `UpdateToolpath()` | The window buttons and the map check |
| `GetMapInfo()`, `GetMapRow(row)`, `GetMapZone(row, zone)` | The map of the current axis; throw when the axis has no map, an index is out of range or the row is not built |
| `GetMapRange()` → `(double AxisMin, double AxisMax)` | Full range of the map axis; the rows of a cyclic map repeat every 360 degrees within it. Throws when the axis has no map |
| `GetGraphPointCount()`, `GetGraphPoint(index)` | The graph of the current axis; the count is 0 when it has no graph or the operation is deleted |
| `GetAxisGraph(index)` → `ComWrapper<ICamIpcRedundantAxisGraph>` | The graph of the axis at `0..AxisCount-1`, read without making the axis current; throws when the index is out of range, the operation is deleted or the project has changed. See [below](#graph-of-any-axis--icamipcredundantaxisgraph) |
| `GetGeomCLData()` → `ComWrapper<ICamIpcGeomCLData>` | Geometric CLData the map is built on; throws when the operation has no toolpath |
| `SetMachineStateAtLength(evaluatorCom, length)` → `TCamApiRedundantAxesZoneKind` | Machine pose at the length along the graphs; throws on an error |
| `TrySetMachineStateAtLength(evaluatorCom, length, out TResultStatus status)` | The same; the error goes to `status` |
| `SetMachineStateAtMapPoint(evaluatorCom, length, axisValue, turns)` → `TCamApiRedundantAxesZoneKind` | Machine pose at a point of the map of the current axis: `axisValue` is the full value of the axis with its turn, as in `GetGraphPoint`; throws on an error |
| `TrySetMachineStateAtMapPoint(evaluatorCom, length, axisValue, turns, out TResultStatus status)` | The same; the error goes to `status` — an axis value out of the map range gives the error and `rzkOutOfLimits` |

#### Machine pose along the map — ICamIpcGeomCLData and the evaluator

`ICamIpcGeomCLData` is the geometric CLData the map is built on: the toolpath of the operation
before it is turned into machine moves. Lengths run in mm from the start of the toolpath, poses are
in the global coordinate system. It is a snapshot taken at the call: after the operation is
recalculated, get it again. Its members take no `ctx`, as in `ICamApiGeomCLData`, plus
`GetInstanceId()`:

| Member | Helper (`GeomCLDataHelper`) | Description |
|---|---|---|
| `FullLength` (R) | `GetFullLength()` | Length of the toolpath, mm |
| `GetPose(L)` → `TST3DMatrix` | `GetPose(length)` | Tool pose at the length: the origin is the tool tip, Z is the tool axis, X is the lead direction of a 6-axis toolpath or the tangent otherwise. A length out of `0..FullLength` is taken at the nearest end |
| `FindNearestLength(Point, Direction, out Distance)` → `double` | `FindNearestLength(point, direction)` → `(double Length, double Distance)` | Length of the toolpath point nearest to `Point` and the distance to it, mm. When the toolpath passes the point more than once, the pass whose direction of motion is closest to `Direction` is taken; with a zero `Direction`, the first pass |

`SetMachineStateAt…` put the caller's own evaluator into the full machine pose — the tool pose of
the geometric CLData and the axes of the graphs, as the map window shows the machine under the
cursor. Make it with `projectCom.Machine().CreateEvaluator()` and seed it with
`opCom.InitMachineEvaluator(evaluatorCom)`
([`tools-machine.md`](tools-machine.md#icamipcmachineevaluator)); axis values written into it with
`SetAxisValue` are overwritten, read the axes with `AxisValue(index)` (raw `GetAxisValue`).
Collisions and the normal deviation are not checked: `rzkNone` does not mean the map has no zone
there. What each returned state means for the axes and how `ratToolpath` / `ratEvaluator` choose
the turns of the robot joints is on the
[CAMAPI page](../api/project.md#machine-pose-at-a-length-or-a-map-point).

```csharp
using CAMAPI.ResultStatus;     // TResultStatus, TResultStatusCode
using CAMAPI.TechOperation;    // TCamApiRedundantAxesZoneKind, TCamApiRedundantAxesTurns
using STTypes;                 // TST3DMatrix

using var optimizerCom = opCom.GetRedundantAxesOptimizer();
using var geomCLDataCom = optimizerCom.GetGeomCLData();
double fullLength = geomCLDataCom.GetFullLength();

using var machineCom = projectCom.Machine();
using var evaluatorCom = machineCom.CreateEvaluator();
opCom.InitMachineEvaluator(evaluatorCom);

double length = fullLength / 2;
TST3DMatrix toolPose = geomCLDataCom.GetPose(length);        // tool tip and tool axis at the length

// The pose along the graphs; throws when the length is out of 0..FullLength
TCamApiRedundantAxesZoneKind state = optimizerCom.SetMachineStateAtLength(evaluatorCom, length);
if (state != TCamApiRedundantAxesZoneKind.rzkOutOfReach)    // otherwise the axes are not set
    Console.WriteLine($"{state}: axis 0 = {evaluatorCom.AxisValue(0)}");

// A point of the map of the current axis
if (optimizerCom.HasMap())
{
    var (axisMin, axisMax) = optimizerCom.GetMapRange();
    var kind = optimizerCom.TrySetMachineStateAtMapPoint(evaluatorCom, length, (axisMin + axisMax) / 2,
        TCamApiRedundantAxesTurns.ratToolpath, out TResultStatus status);
    if (status.Code == TResultStatusCode.rsError)
        Console.WriteLine($"{status.Description} ({kind})");  // out of the map range: rzkOutOfLimits
}
```

#### Graph of any axis — ICamIpcRedundantAxisGraph

`optimizerCom.GetAxisGraph(index)` (raw `GetAxisGraph(Index, ctx)`) gives the graph of one axis of
the optimizer — the axis value along the toolpath — for any axis at `0..AxisCount-1`. Reading it
does not change `CurrentAxis`. It reads the graph the operation has at each call, so after
`BuildGraph` it gives the new points. The properties take no `ctx`, `GetPoint` does; plus
`GetInstanceId()`. Semantics:
[CAMAPI page](../api/project.md#icamapiredundantaxisgraph--the-graph-of-any-axis).

| Member | Helper (`RedundantAxisGraphHelper`) | Description |
|---|---|---|
| `AxisName` (R) | `GetAxisName()` | Name of the axis, as on its tab; empty when the operation is deleted |
| `PointCount` (R) | `GetPointCount()` | Number of points of the graph; 0 when the axis has no graph or the operation is deleted |
| `GetPoint(Index, ctx)` → `TCamApiRedundantAxesGraphPoint` | `GetPoint(index)` | Point at `0..PointCount-1`: `Length` along the toolpath, mm, and `AxisValue` there. Fails (the helper throws) when the index is out of range, the operation is deleted or the project has changed |

```csharp
// The graphs of all axes; the current axis stays as it is
for (int a = 0; a < optimizerCom.GetAxisCount(); a++)
{
    using var graphCom = optimizerCom.GetAxisGraph(a);
    string axisName = graphCom.GetAxisName();
    for (int i = 0; i < graphCom.GetPointCount(); i++)
    {
        TCamApiRedundantAxesGraphPoint point = graphCom.GetPoint(i);
        Console.WriteLine($"{axisName}: {point.Length} mm -> {point.AxisValue}");
    }
}
```

### Material removal graph — ICamIpcVolumeRemovalGraph

The removal of an operation along its time, as `ICamApiVolumeRemovalGraph` — what `Calculate`,
`Revision`, `UntimedVolume` and `NoInitialWorkpiece` mean, the data format and the
`VolumeRemovalData` / `VolumeRemovalInterval` members are on the
[CAMAPI page](../api/project.md#material-removal-graph--icamapivolumeremovalgraph). Obtained with
`opCom.GetVolumeRemovalGraph()` (raw `GetVolumeRemovalGraph(ctx)`), which fails (the helper throws)
for a group of operations. Both IPC interfaces add `GetInstanceId()`.

What differs over IPC:

- **`Calculate(ctx)` holds the connection.** It returns when the calculation is over: give the
  context a timeout long enough. The IPC connection of the application is held all the while. The
  helpers `Calculate(timeoutMs)` / `TryCalculate(timeoutMs)` put `timeoutMs` into
  `ExecuteSettings.Timeout`: by default `VolumeRemovalGraphHelper.DefaultCalculateTimeoutMs`
  (30 minutes), `0` means no limit, a negative value throws `ArgumentOutOfRangeException`.
- **Cancel from another connection.** The calculation is a running work of the kind
  `"VolumeRemovalCalculation"`, which another connection can cancel with its cancellation token —
  see [`running-works.md`](running-works.md). `Calculate` then fails.
- **`OpenData(ctx)` returns `ICamIpcVolumeRemovalData*`**, not an `IStream`: the same file, read in
  parts. It stays readable while it is held, even when the graph is calculated again. Fails when the
  graph is not calculated.
- **`UntimedVolume`, `Revision`, `NoInitialWorkpiece`** are properties without `ctx`.

| `ICamIpcVolumeRemovalGraph` | Helper (`VolumeRemovalGraphHelper`, `CAMIPC.DotnetHelper`) |
|---|---|
| `Calculate(ctx)` | `Calculate(timeoutMs = DefaultCalculateTimeoutMs)` (throws), `TryCalculate(timeoutMs = DefaultCalculateTimeoutMs)` → `TResultStatus` |
| `Revision` (R, `int64`) | `Revision()` → `long` |
| `UntimedVolume` (R, cm³) | `UntimedVolume()` → `double` |
| `NoInitialWorkpiece` (R) | `NoInitialWorkpiece()` → `bool` |
| `OpenData(ctx)` → `ICamIpcVolumeRemovalData*` | `OpenData()` → `ComWrapper<ICamIpcVolumeRemovalData>` (throws when the graph is not calculated) |
| — | `ReadData()` → `VolumeRemovalData`: `OpenData`, `ReadAllBytes` and `VolumeRemovalData.Parse` in one call |

| `ICamIpcVolumeRemovalData` | Helper (`VolumeRemovalGraphHelper`) | Description |
|---|---|---|
| `GetSize(ctx)` → `int64` | `GetSize()` → `long` | Size of the data, bytes |
| `Read(Offset, Count, ctx)` → `string` | `Read(offset, count)` → `byte[]` | **Base64** of at most `Count` bytes of the data from `Offset` on; fewer at the end of the data, empty after it. `Count` is cut to 4 MB per call. The helper decodes the Base64 |
| — | `ReadAllBytes()` → `byte[]` | All bytes of the data, read in parts of 1 MB; throws `InvalidDataException` when the data end before their size |

The bytes are parsed by the CAMAPI .NET helper class `VolumeRemovalData` (namespace
`CAMAPI.DotnetHelper`): `VolumeRemovalData.Parse(bytes)`.

The interval times are counted from the start of the operation; `ICamIpcSimulator.GetOperationStartTime(operation, ctx)`
(helper `simulatorCom.GetOperationStartTime(opCom)`) gives that start on the scale of
`SimulationCurrentTime`, in the simulation work mode only — see
[`nc-simulation.md`](nc-simulation.md#icamipcsimulator--machining-simulation-ipc).

```csharp
using CAMAPI.DotnetHelper;    // VolumeRemovalData
using CAMIPC.DotnetHelper;    // TechOperationHelper, VolumeRemovalGraphHelper, SimulatorHelper

using var graphCom = opCom.GetVolumeRemovalGraph();   // throws for a group of operations
graphCom.Calculate();                                  // holds the IPC connection until the calculation is over

using var dataCom = graphCom.OpenData();
byte[] bytes = dataCom.ReadAllBytes();                 // GetSize() bytes, read in parts
VolumeRemovalData data = VolumeRemovalData.Parse(bytes);
// or in one call: VolumeRemovalData data = graphCom.ReadData();

// The intervals on the simulation time; GetOperationStartTime throws outside the simulation work mode
using var simulatorCom = projectCom.Simulator();
double operationStart = simulatorCom.GetOperationStartTime(opCom);
foreach (var interval in data.Intervals)
    Console.WriteLine($"{operationStart + interval.StartTime:F3} min: {interval.VolumeCm3} cm3, " +
        $"F{interval.FeedMmPerMin} S{interval.Rpm}");
```

### G-code based operations — ICamIpcTechOperationWithGCode

Implemented only by the G-code based milling and turning operations; query it from
`ICamIpcTechOperation` — `opCom.AsWithGCode()` gives a null wrapper for any other operation.
`LoadNCProgramFile(fileName, ctx)`, `GetInterpreterFilePath(ctx)` (CAMAPI: property
`InterpreterFilePath`), `SetInterpreterFilePath(filePath, ctx)`. Helpers: `LoadNCProgramFile(fileName)`,
`InterpreterFilePath()`, `SetInterpreterFilePath(filePath)`. Semantics:
[`../api/project.md`](../api/project.md#g-code-based-operations--icamapitechoperationwithgcode).

---

## ICamIpcTechOperationIterator

### Differences from ICamApiTechOperationIterator

All navigation functions take `ctx`:

```
MoveToChild(ctx)   → boolean
MoveToSibling(ctx) → boolean
MoveToParent(ctx)  → boolean
Current(ctx)       → ICamIpcTechOperation*
Reset(ctx)
```

There is no `OperationsFilter` property (the custom `ICamApiTechOperationIteratorFilter` is
CAMAPI-only). Instead, `SetNCProgramOperationsFilter(enabled, ctx)` makes the iterator walk only
the operations included in the NC program, as the postprocessing window does; groups are
always iterated to. Pass false to iterate over every operation again.

Helpers: `AsEnumerable()` (depth-first), `SetNCProgramOperationsFilter(enabled)`.

---

## ICamIpcTechOperationType / ICamIpcTechOperationTypeIterator

Same members as CAMAPI — `Id`, `Caption`, `DeclarationXmlFilePath`; iterator `Next`, `Current`,
`Reset` (no ctx) — plus `GetInstanceId()`. Helpers: `technologistCom.EnumerateOperationTypes()`;
on an iterator taken raw (`technologistCom.InvokeAndWrap(t => t.OperationTypes)`),
`TechOperationTypeIteratorHelper.AsEnumerable()`.

---

## ICamIpcSnapshot / IListCamIpcSnapshot

### Differences from ICamApiSnapshot

Both accessors take `ctx` in the IPC variant:

| CAMAPI property | CAMIPC function |
|---|---|
| `CreationTime` | `GetCreationTime(ctx)` → `FileTime` |
| `IsAuto` | `GetIsAuto(ctx)` |

`IListCamIpcSnapshot` has the same shape as `IListCamApiSnapshot` (`Get`, `Count`,
`Add`, `Remove`, `RemoveAt`) but returns `ICamIpcSnapshot*` items. Neither interface has
`GetInstanceId()`. Helper: `projectCom.Snapshots()`.

---

## ICamIpcPart / ICamIpcSetupStage / ICamIpcPartStage / ICamIpcPartAndStageList

### Differences from CAMAPI counterparts

All four add `GetInstanceId()`. The only helper is `PartHelper.WorkpieceMaterialID()`; read the
rest with `Invoke` / `InvokeAndWrap`.

`ICamIpcSetupStage` (`SetupStageIndex`, `Machine`) has one mutating method, which takes `ctx`:
```
SetToolConnector(toolId, connectorId, ctx)
```

`ICamIpcPart` has `PartIndex`, `ExternalID` (RW) and `WorkpieceMaterialID` (R); it does **not**
expose `PrototypePartIndex` or `IsPartCopy` (CAMAPI only). `WorkpieceMaterialID` is the identifier of
the workpiece material of the part in the cutting conditions library — the material the user sets
for the part in the setup or in the cutting conditions calculator; 0 when no material is set. The
name comes from the library by this identifier (`ICamIpcToolCuttingLibLocalServer`, see
[`tools-machine.md`](tools-machine.md#feeds-and-speeds-calculator--camipctoolcutting)). The
identifier is the one stored in the project, and the library may not list it: the library server
lists a material of a user library (identifiers from 1000000) only while ENCY has that library
selected and cannot select it itself, and a material of another installation may be missing.

`ICamIpcPartStage` has `SetupStageIndex`, `PartIndex`, `WorkpieceCoordinateSystem`
(`ICamIpcWorkpieceCoordinateSystem*`), `WorkpieceSetup` (`ICamIpcWorkpieceSetup*`) and `Machine`.

`ICamIpcPartAndStageList` has `SetupStagesCount`, `SetupStage[i]`, `PartsCount`, `Part[i]` and
`GetPartStage(partIndex, setupStageIndex)`, which has no `ctx` parameter.

---

## ICamIpcUserTechOperationInfo / ICamIpcUserTechOperationList

The list is `ICamIpcApplication.UserTechOperationList` — helper `applicationCom.UserTechOperationList()`.

### Differences from CAMAPI counterparts

`ICamIpcUserTechOperationInfo` has `GUID`, `Caption` (RW), `XMLProp` (RW) and
`BaseOperationTypeId`. `XMLProp` is `ICamIpcXmlPropPointer*` instead of `IST_XMLPropPointer*`;
the reference to the base operation XML is in `Arr['RefOperations'][0]`. `BaseOperationTypeId`
(read-only) is the id of the base operation type, the same value as `ICamIpcTechOperationType.Id`.

`ICamIpcUserTechOperationList` keeps `Item[guid]`, `ItemIds` and `CreateInstance()` without
`ctx`; the mutating list operations take `ctx`:

| CAMAPI | CAMIPC |
|---|---|
| `Remove(guid, out status)` | `Remove(guid, ctx)` |
| `AddFromFile(file, out status)` | `AddFromFile(file, ctx)` |
| `AddFromOp(caption, op, out status)` | `AddFromOp(caption, op: ICamIpcTechOperation*, ctx)` |

---

## Synchronous and asynchronous calls

- By default an IPC call returns when ENCY has executed it or the timeout ran out
  (`ExecuteSettings.Timeout` in milliseconds for the whole call; 0 and negatives other than -1 mean
  no limit; a call that timed out may still run in ENCY). `ExecuteSettings.ThreadHandle` selects the
  thread inside ENCY (0 = main).
- `ExecuteSettings.Timeout = -1` sends the call asynchronously: ENCY queues the command and
  answers at once, and the verdict comes through the asynchronous work of the application
  (`ApplicationHelper.StartAsyncWork`, `WaitForAsyncWork`, `IsBusy`). In this domain the helpers
  use it for the toolpath calculation — see
  [Calculating toolpaths over IPC](#calculating-toolpaths-over-ipc).
- `ICamIpcVolumeRemovalGraph.Calculate` is synchronous and holds the IPC connection of the application
  until the removal is calculated: its helper gives the call a long timeout of its own — see
  [Material removal graph](#material-removal-graph--icamipcvolumeremovalgraph).
- Events (`RegisterHandler`) come to the application through its `ICamIpcEventListener`;
  `ICamIpcEventHandler.GetTimeOut` decides whether ENCY waits for the handler (-1 asynchronous,
  the default; 0 without a limit; a positive value in milliseconds). See
  [`connection.md`](connection.md#icamipceventlistener--subscribing-to-ency-events).

---

## Concise usage example

The helpers hide the context; members without a helper are called raw:

```csharp
using var projectCom      = applicationCom.Project();          // ComWrapper<ICamIpcProject>
using var technologistCom = projectCom.Technologist();

// Create an operation right after the root
using var rootCom = technologistCom.RootOperation();
using var opCom   = technologistCom.CreateOperation("HoleMachiningOp", rootCom.Id(), "");

// A member without a helper: raw call with a context
var ctx = new TExecuteContext();
string name = opCom.Invoke(op => op.GetName(ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception(ctx.ResultStatus.Description);

// XML properties: XMLProp is a property (no ctx); the accessor helpers throw on a missing name.
// The indexed form works too: xmlPropCom.Invoke(xp => xp.Str["DrillingType"] = "HolePocketing");
using var xmlPropCom = opCom.InvokeAndWrap(op => op.XMLProp);
xmlPropCom.SetStr("DrillingType", "HolePocketing");

// Calculate everything and check the result per operation
technologistCom.CalculateAllOperationsToolpath(true);
bool calculated = opCom.Calculated();
```

Complete IPC example (a standalone application that builds a project, creates operations,
calculates and postprocesses them):
- [`../../ApplicationNet/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../ApplicationNet/FullWorkflow3DProject/project/main/TechnologyHelper.cs)
- [`../../ApplicationNet/CreateOperations/project/main/MainWindow.xaml.cs`](../../ApplicationNet/CreateOperations/project/main/MainWindow.xaml.cs)

In-process CAMAPI examples with the same structure:
- [`../api/project.md`](../api/project.md) — shared concepts and full examples
- [`../../FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs)
- [`../../Technologist/Operation/CreateUserOperationNet/project/main/ExtensionCreateUserOperation.cs`](../../Technologist/Operation/CreateUserOperationNet/project/main/ExtensionCreateUserOperation.cs)
