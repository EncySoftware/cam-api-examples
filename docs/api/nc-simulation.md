# NC Generation & Simulation — ENCY CAM API

This document covers the interfaces that take a machining operation from geometry assignment through toolpath calculation, CLData output, NC program generation, and simulation.

> **Looking for the size and position of a workpiece?** See
> [Reading a primitive back after the user edited it](#reading-a-primitive-back-after-the-user-edited-it)
> and [Box of the whole workpiece](#box-of-the-whole-workpiece).

---

## High-level flow

```
Geometry model (faces / curves / holes / levels / zones)
        |
   ICamApiModelFormer  (attached to ICamApiTechOperation)
        |
   ICamApiTechOperationSolver.MakeWorkPath()
        |
   ICamApiCLDReceiver  (toolpath command stream)
        |        \
        |    IExtensionGeomCLDataConverter  (optional intercept / transform)
        |    ICamApiMachineCLDReceiver      (machine-side aspect, machine CLData only)
        |
   ICamApiProject.SaveClData() / SaveCLDataInfo()  →  *.inpcld file
        |
   ICamApiNCMaker.Generate() / GenerateNC()   →  NC program file(s)
        |
   ICamApiSimulator             (verify with machining simulation)
```

---

## ICamApiNCMaker — NC program generation

`ICamApiNCMaker` converts a saved CLData file into one or more NC program files using a postprocessor.
Obtained from `ICamApiProject.NCMaker` (helper `projectCom.NCMaker()`).

### Postprocessor types

```csharp
public enum TCamApiNCMakerSettingsType
{
    ncsDotnet = 0,  // .NET postprocessor
    ncsSppx   = 1   // SPPX postprocessor
}
```

### Settings objects

`CreateSettings` returns the base interface `ICamApiMakeCncSettings` (it has no members). Query it
for the interface that matches the type you asked for (`settingsCom.AsInstanceOf<ICamApiMakeCncSppxSettings>()`).

| Interface | Member | Helper | Description |
|---|---|---|---|
| `ICamApiMakeCncDotnetSettings` | `SettingsFilePath` (read/write) | `MakeCncDotnetSettingsHelper`: `SettingsFilePath()` / `SetSettingsFilePath(value)` | Path to the XML settings file of the .NET postprocessor |
| `ICamApiMakeCncSppxSettings` | `OutputFolder` (read/write) | `MakeCncSppxSettingsHelper`: `OutputFolder()` / `SetOutputFolder(value)` | Folder of the result file |
| `ICamApiMakeCncSppxSettings` | `NcFileName` (read/write) | `MakeCncSppxSettingsHelper`: `NcFileName()` / `SetNcFileName(value)` | Name of the result file |

### ICamApiNCMaker methods

| Member (helper form, `NCMakerHelper`) | Description |
|--------|-------------|
| `CreateSettings(type)` | Creates a settings object of the requested type (`ComWrapper<ICamApiMakeCncSettings>`) |
| `Generate(clDataFileName, postProcessorFilePath, settings)` | Runs the postprocessor and returns the list of generated file names (`IListString`) |
| `GenerateNC(clDataInfo, postProcessorFilePath, settings)` | Takes an `ICamApiNCMakerCLDataInfo` (from `ICamApiProject.SaveCLDataInfo`) instead of a bare path and returns an `ICamApiNCGenerationResults` |

The raw interface methods carry an extra `out TResultStatus`; the helpers throw on `rsError`.

### GenerateNC and result objects

`GenerateNC` is the richer counterpart to `Generate`: it consumes the `ICamApiNCMakerCLDataInfo`
returned by `ICamApiProject.SaveCLDataInfo` (which pairs the CLData file with the exact list of
operations that produced it — see [project.md](project.md#icamapiproject)) and returns an
`ICamApiNCGenerationResults` describing the outcome.

`ICamApiNCGenerationResults` (all read-only; helper `NCGenerationResultsHelper`, same names with `()`):

| Member | Description |
|---|---|
| `GeneratedOK` | `true` if generation finished successfully |
| `NCFileNames` | `IListString` of produced NC files |
| `Messages` | `IListString` of postprocessor messages |
| `TranslatedByDotNet` | `true` if a .NET postprocessor was used, `false` for SPPX |
| `PostProcessorFilePath` / `Settings` | The postprocessor and settings that were used (`Settings` has no helper: `resultsCom.InvokeAndWrap(r => r.Settings)`) |
| `CLDataFileName` / `CLDataInfo` | The CLData file and its `ICamApiNCMakerCLDataInfo` |

`ICamApiNCMakerCLDataInfo`: `CLDFileName` (string) + `OperationsList` — an
`ICamApiNCMakerOperationsList` (`Count`, `OperationInfo[index]`, index `0..Count-1`). Each
`TCamApiNCMakerOperationInfo` record carries `OpID`, `ParentOpID` (GUIDs), `Name`, `TypeName`. These two
interfaces have no helpers — read them through `Invoke`.

```csharp
using var clInfoCom = projectCom.SaveCLDataInfo(clDataFile, operationIteratorCom);
using var resultsCom = ncMakerCom.GenerateNC(clInfoCom, ppPath, settingsCom);
if (resultsCom.GeneratedOK())
{
    using var filesCom = resultsCom.NCFileNames();
    // filesCom lists the generated NC programs
}

// operations the CLData was made of
using var opsCom = clInfoCom.InvokeAndWrap(i => i.OperationsList);
for (var i = 0; i < opsCom.Invoke(l => l.Count); i++)
{
    TCamApiNCMakerOperationInfo info = opsCom.Invoke(l => l.OperationInfo[i]);
    Console.WriteLine($"{info.Name} ({info.TypeName})");
}
```

> **NC files exporter.** An extension may implement `IExtensionNCFilesExporter`
> (`TargetsCount`, `GetTargetCaption(i)`, `ExportToTarget(i, ncGenerationResults, out ret)`) to push the
> `ICamApiNCGenerationResults` to external targets (PLM, network folders, machine controllers).
>
> **Reference examples:** [`GCodeGeneration/ExtensionNCFilesExporter/project/main/ExtensionNCFilesExporter.cs`](../../GCodeGeneration/ExtensionNCFilesExporter/project/main/ExtensionNCFilesExporter.cs)
> (demo targets that list the results in Notepad),
> [`GCodeGeneration/ExtensionNCOpenInWebEditorNet/project/main/ExtensionOpenInWebEditor.cs`](../../GCodeGeneration/ExtensionNCOpenInWebEditorNet/project/main/ExtensionOpenInWebEditor.cs) (opens a
> web editor with the program in the link).
>
> **Program in a link.** The web editor example sends all files of one program (`.src` and `.dat`
> for KUKA, `.mod`, `.prg` and `.sys` for ABB) in the fragment of the editor link:
> `https://cnc-technik.de/kuka/#name=PROG1&src=<data>&dat=<data>&z=1`. Each `<data>` is the file
> bytes as written by the postprocessor, compressed with raw deflate (`DeflateStream`) and encoded
> in base64url without padding; the editor detects UTF-8 or Windows-1252 itself. The browser does
> not send the fragment to the server, so the program stays on the user's computer. A link longer
> than about 32 000 characters does not fit `Process.Start`: the example writes a local HTML page
> that calls `location.replace(url)` and opens that page instead.

### Full SaveClData + NCMaker workflow

The two-step pattern: first save CLData to a temporary file, then call `Generate`.

```csharp
using var pathsCom = SystemExtensionFactory.GetPathsHelper();
using var technologistCom = projectCom.Technologist();
using var ncMakerCom = projectCom.NCMaker();
using var operationsCom = technologistCom.GetOperations(TCamApiReorderingMode.rmReordered);

// Step 1 — save CLData of these operations (throws on rsError)
var clDataFile = Path.Combine(Path.GetTempPath(), "output.inpcld");
projectCom.SaveClData(clDataFile, operationsCom);

// Step 2 — create SPPX settings and fill them through the SPPX interface
using var settingsCom = ncMakerCom.CreateSettings(TCamApiNCMakerSettingsType.ncsSppx);
using (var sppxCom = settingsCom.AsInstanceOf<ICamApiMakeCncSppxSettings>()
    ?? throw new Exception("Unexpected settings type"))
{
    sppxCom.SetOutputFolder(Path.GetTempPath());
    sppxCom.SetNcFileName("part.nc");
}

// Step 3 — point to the postprocessor file and generate (throws on rsError)
var ppPath = Path.Combine(pathsCom.PostprocessorsFolder(), "Mill", "Fanuc (30i)_Mill.sppx");
using var filesCom = ncMakerCom.Generate(clDataFile, ppPath, settingsCom);
```

**One call:** `projectCom.GenerateNCProgram(postProcessorFilePath, outputFolder, ncFileName, settingsXml)`
(`ProjectHelper`) does the whole chain. It picks the postprocessor type from the file extension
(`.dll` = .NET, anything else = SPPX); `outputFolder` and `ncFileName` apply to SPPX posts, while a
.NET post takes its settings (including its own output folder) from `settingsXml`, which the helper
writes to a temporary file and passes as `SettingsFilePath`. The CLData covers the operations
included in the NC program. When `GeneratedOK` is `false` it throws with the postprocessor messages.

**Reference examples:** [`GCodeGeneration/ExtensionPostprocessorPopupNet/project/main/ExtensionPostprocessorPopup.cs`](../../GCodeGeneration/ExtensionPostprocessorPopupNet/project/main/ExtensionPostprocessorPopup.cs),
[`ExtensionOperationPopup/ExtensionOperationPopupNet/project/main/MakeNcOnClicked.cs`](../../ExtensionOperationPopup/ExtensionOperationPopupNet/project/main/MakeNcOnClicked.cs)
**Full workflow example:** [`FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs) (`GenerateGCode` method)

---

## ICamApiSimulator — machining simulation

`ICamApiSimulator` drives the built-in material-removal simulation.
Obtained from `ICamApiProject.Simulator` (helper `projectCom.Simulator()`); helper class `SimulatorHelper`.

### Collision / gouge detection flags

| Property | Type | Description |
|----------|------|-------------|
| `CheckGouges` | bool | Detect tool gouging of the part |
| `CheckHolderCollisions` | bool | Detect holder collisions. Setting it to `false` also disables `CheckMachineCollisions` and `CheckHiddenNodesCollisions` |
| `CheckMachineCollisions` | bool | Detect machine collisions. Setting it to `true` also enables `CheckHolderCollisions`; setting it to `false` also disables `CheckHiddenNodesCollisions` |
| `CheckHiddenNodesCollisions` | bool | Detect collisions with hidden machine nodes (deepest level). Setting it to `true` also enables `CheckMachineCollisions` and `CheckHolderCollisions` |

Helpers: `CheckGouges()` / `SetCheckGouges(bool)` and the same getter/setter pairs for the other flags.

### Break conditions

| Property | Type | Description |
|----------|------|-------------|
| `BreakOnStopCommand` | bool | Break on the special STOP command |
| `BreakOnEndOfOperation` | bool | Break at the end of an operation |
| `BreakOnErrors` | bool | Break on errors |

### Simulation speed

| Property | Type | Description |
|----------|------|-------------|
| `SimulationSpeedPercent` | int | Speed of smooth simulation, 0–100. No helper — use `simulatorCom.Invoke(s => s.SimulationSpeedPercent = 50)` |

### Fast (batch) simulation methods

| Method | Description |
|--------|-------------|
| `FastSimulateCurrentOperation()` | Calculate simulation results for the current operation |
| `FastSimulateUpToCurrentOperation()` | Calculate from the first operation up to and including the current one |
| `FastSimulateAllOperations()` | Calculate for every operation in the project |
| `ResetSimulationResults()` | Stop the current simulation and delete its results on the workpiece. The marks the simulation left on the toolpath nodes (`ICamApiMcdNode.Simulated`, `RemovedMaterial`) may stay |

### Smooth (interactive) simulation methods

| Method | Description |
|--------|-------------|
| `SmoothSimulationStart()` | Smoothly simulate from the current operation up to the end |
| `SmoothSimulationStop()` | Stop smooth playback |
| `SmoothSimulationStepForward()` | Execute the next command |
| `SmoothSimulationStepBackward()` | Execute the previous command |

### Additional collision level, navigation, and display state

All members below have `SimulatorHelper` getters/setters (property style) unless noted as a method.

| Member (helper) | Type | Description |
|---|---|---|
| `GoToNextError()` / `GoToPrevError()` | method | Activate the next/previous CLData command or operation that has a simulation error; if there is none, the active node is unchanged |
| `SimulationCurrentTime` | `double` | Current simulation time in minutes from the beginning of the technological process; setting it moves the simulation cursor to the corresponding point on the toolpath. Counted in the simulation work mode only — see [Simulation time and the start of an operation](#simulation-time-and-the-start-of-an-operation) |
| `GetOperationStartTime(operationCom)` | method → `double` | Start of the operation on the scale of `SimulationCurrentTime`, minutes — see [Simulation time and the start of an operation](#simulation-time-and-the-start-of-an-operation) |
| `SmoothSimulationEnabled` | `bool` | Paint toolpath continuously (`true`) vs. advance per block (`false`) |
| `RapidScalePower` | `int` | Rapid-motion scale as a power of two: `0`=×1 … `7`=×128 |
| `SimulationMethod` | `TCamApiSimulationMethod` | Engine that computes and shows the machining result |
| `VideoMode` | `TCamApiVideoMode` | Workpiece visualization mode |
| `ResetWorkpiece()` | method | Clear cuts/chips and restore the original stock. Unlike `ResetSimulationResults`, it affects the workpiece model, not the simulation status of operations |
| `DeleteChips()` | method | Start the asynchronous "delete chips" process (removes detached fragments of the workpiece) |
| `SwapPhysicMulti()` | method | Toggle PhysicGOTO ↔ MultiGOTO toolpath representation |

`TCamApiSimulationMethod`: `csmSolid` (solid B-Rep model), `csmVoxel` (voxel model for 3-axis
machining), `csmVoxel5d` (voxel model for 5-axis machining).

`TCamApiVideoMode`: `cavmModel` (full machined model, default), `cavmRest` (only material left to
remove), `cavmCutIn` (volume already removed by the current operation).

### Viewport display toggles

Simple `bool` show/hide toggles (plus two appearance settings), all via `SimulatorHelper`:

`WorkpieceVisible`, `ToolVisible`, `SourceModelVisible`, `ToolPathVisible`,
`Visualization3DEnabled` (`false` = 2D-only mode), `ChannelsVisible` (multi-channel view in the
simulation tree), `GCodeViewVisible` (NC text + simulation by NC), `CompensationCurveVisible`,
`ColoredWorkpiece` (per-operation colors; `false` = monochrome), `MetallicWorkpiece`; plus
`WorkpieceColor` (`int`, packed `0xRRGGBB`).

### Simulation events

The simulator raises four events through `RegisterHandler(handlerIdent, handler, events, out status)` /
`UnregisterHandler(handlerIdent, out status)`:

| Handler interface | Method | When | Helper |
|---|---|---|---|
| `ICamApiHandlerSimulatorStarted` | `SimulatorStarted(handlerIdent)` | Right after a simulation run of the project starts: smooth, step or fast | `RegisterStartedHandler(handlerIdent, Action)` |
| `ICamApiHandlerSimulatorStopped` | `SimulatorStopped(handlerIdent)` | Right after a run ends: finished, stopped by the user or broken. Comes once after every `SimulatorStarted` | `RegisterStoppedHandler(handlerIdent, Action)` |
| `ICamApiHandlerSimulatorStoppedWithReason` | `SimulatorStoppedWithReason(handlerIdent, reason)` | Right after a run ends, with the reason (`TCamApiSimulationStopReason`). Comes once after every `SimulatorStarted`, right after `SimulatorStopped` | `RegisterStoppedWithReasonHandler(handlerIdent, Action<TCamApiSimulationStopReason>)` |
| `ICamApiHandlerSimulatorCursorMoved` | `SimulatorCursorMoved(handlerIdent)` | The cursor of the simulator moves outside a simulation run: a command or an operation becomes current (in the simulation tree, and in the technology tree in any work mode), a step backward is done, `SimulationCurrentTime` is set. May come more than once for one move. Setting `CurrentMcdNode` or `CurrentOperation` of a channel does not raise it. Read the new position from the channels and `SimulationCurrentTime` | `RegisterCursorMovedHandler(handlerIdent, Action)` |

`TCamApiSimulationStopReason` — why a run ended:

| Value | Meaning |
|---|---|
| `cssrFinished` = 0 | The run reached its end: the end of the technology or of the simulated range, or the step is done |
| `cssrInterrupted` = 1 | Stopped before its end: by the user, by `SmoothSimulationStop`, by another run started during it, or by CAM itself |
| `cssrError` = 2 | Stopped on a simulation error (collision, gouge, travel limit). Only while `BreakOnErrors` is set |
| `cssrStopCommand` = 3 | Stopped on a STOP or OPSTOP command. Only while `BreakOnStopCommand` is set |
| `cssrEndOfOperation` = 4 | Stopped at the end of an operation. Only while `BreakOnEndOfOperation` is set |

Only a synchronous handler is accepted (`GetAsyncMode` returns `false`): it runs on the thread that
runs the simulation, so `SimulatorStopped` never overtakes `SimulatorStarted`. The `SimulatorHelper`
`Register…Handler` methods build such a handler around your delegate (the callback of
`RegisterCursorMovedHandler` runs on the main thread), register it and return the handler object;
`UnregisterHandler(handlerIdent)` removes every handler registered with that identifier. Both throw on
`rsError`.

```csharp
using var simulatorCom = projectCom.Simulator();

// keep the returned objects referenced while subscribed
_startedHandler = simulatorCom.RegisterStartedHandler("MyPlugin.SimStarted", () => OnRunStarted());
_stoppedHandler = simulatorCom.RegisterStoppedWithReasonHandler("MyPlugin.SimStopped",
    reason => OnRunStopped(reason == TCamApiSimulationStopReason.cssrError));
_cursorHandler = simulatorCom.RegisterCursorMovedHandler("MyPlugin.SimCursor", () => OnCursorMoved());

// later
simulatorCom.UnregisterHandler("MyPlugin.SimStarted");
simulatorCom.UnregisterHandler("MyPlugin.SimStopped");
simulatorCom.UnregisterHandler("MyPlugin.SimCursor");
```

### Simulation tolerances

Independent of the simulator, the project carries the tolerance settings the simulation uses.
Obtain them via `ICamApiProject.SimulationTolerances` (helper `projectCom.SimulationTolerances()`,
class `SimulationTolerancesHelper`). They are saved with the project. Changing any tolerance to a
different value resets the workpiece, because the existing simulation result no longer matches.

`ICamApiSimulationTolerances`: `ModelTolerance` / `ToolTolerance` (read-only, each an
`ICamApiSimulationObjectTolerance`; helpers `ModelTolerance()` / `ToolTolerance()`), `UseApproxToolpath`
(implicitly `true` when either tolerance uses the absolute value or `ModelTolerance.Equivalent` is
below 50), `UseOneWorkpieceForAllCopies` (one workpiece model shared by all part copies).
Each `ICamApiSimulationObjectTolerance` has `UseAbsolute` (absolute vs. equivalent),
`Absolute` (`double`, current linear units, active when `UseAbsolute = true`), `Equivalent` (`int`,
relative; for the workpiece model it is trackbar position × 10, for the tool (trackbar position − 1) × 25;
active when `UseAbsolute = false`). The read/write members have getter/setter pairs in
`SimulationTolerancesHelper`: `UseApproxToolpath()` / `SetUseApproxToolpath(value)`,
`UseOneWorkpieceForAllCopies()` / `SetUseOneWorkpieceForAllCopies(value)`, `UseAbsolute()` /
`SetUseAbsolute(value)`, `Absolute()` / `SetAbsolute(value)`, `Equivalent()` / `SetEquivalent(value)`.

```csharp
using var tolCom = projectCom.SimulationTolerances();
using var modelTolCom = tolCom.ModelTolerance();
modelTolCom.SetUseAbsolute(true);
modelTolCom.SetAbsolute(0.01);
```

### Multi-channel simulation

Multi-channel (mill-turn / multi-turret) machines expose per-channel state:

| Member (helper) | Type | Description |
|---|---|---|
| `ChannelCount()` | `int` | Number of execution channels (always ≥ 1; more than 1 only on multi-channel machines) |
| `Channel(index)` | `ComWrapper<ICamApiMcdChannel>` | Channel `0..ChannelCount-1` |
| `MultiChannelMode` / `SetMultiChannelMode(bool)` | `bool` | `true`: channels run in parallel with synchronisation at sync points; `false`: one sequential stream. No effect when `ChannelCount = 1` |

`ICamApiMcdChannel` (helper `McdChannelHelper`) reports where that channel's simulation cursor
currently sits. On a single-channel machine there is exactly one channel (index 0) holding every
operation.

| Member (helper) | Type | Description |
|---|---|---|
| `Index()` | `int` | Zero-based channel index |
| `CurrentOperation()` / `SetCurrentOperation(op)` | `ICamApiTechOperation` | Operation being processed in this channel; setting it activates the operation and redraws the scene. The setter takes the raw `ICamApiTechOperation` |
| `CurrentMcdNode()` / `SetCurrentMcdNode(node)` | `ICamApiMcdNode` | MCD node at the cursor (`Caption()` / `Info()` / `IsError()`); setting it moves the cursor and redraws. The setter takes the raw `ICamApiMcdNode` |
| `MachineEvaluator()` | `ICamApiMachineEvaluator` | Live kinematic state at the cursor — `GetAbsoluteMatrix()` (tool control point in the geometric CS), `GetCurrentWorkpieceCSWorldMatrix()` (WCS) |

Setting `CurrentOperation` or `CurrentMcdNode` does not raise `SimulatorCursorMoved`.

> The evaluator reflects the last simulated frame — read it on a paused or stepped cursor, not while
> simulation is running. Its mutating methods (`SetNextPos`, `CalcNextPos*`, `TCPMEnabled`) act on
> the live simulation machine state.

The full machine-side CLData tree is read per operation via
`ICamApiTechOperation.McdTree()` — see [project.md](project.md#mcd-tree-machine-side-cldata).

```csharp
using var simulatorCom = projectCom.Simulator();
simulatorCom.FastSimulateAllOperations();

for (int c = 0; c < simulatorCom.ChannelCount(); c++)
{
    using var channelCom = simulatorCom.Channel(c);
    using var opCom = channelCom.CurrentOperation();
    using var nodeCom = channelCom.CurrentMcdNode();
    if (!nodeCom.IsNull)
        Console.WriteLine($"ch{channelCom.Index()}: {nodeCom.Caption()} — {nodeCom.Info()}");
}
```

### Simulation time and the start of an operation

`SimulationCurrentTime` (helpers `SimulationCurrentTime()` / `SetSimulationCurrentTime(value)`) is the
position of the simulation cursor on the time scale of the technological process, in minutes from its
beginning. Setting it moves the cursor to the corresponding point on the toolpath (and raises
`SimulatorCursorMoved`, see [Simulation events](#simulation-events)).

`GetOperationStartTime(Operation, out ResultStatus)` returns the start of an operation on the same
scale, in minutes (helper `simulatorCom.GetOperationStartTime(operationCom)`, throws on `rsError`):

- The times of the operation's toolpath nodes and the intervals of its material removal graph
  (`ICamApiVolumeRemovalGraph`, from `ICamApiTechOperation.GetVolumeRemovalGraph`, see
  [project.md](project.md#material-removal-graph--icamapivolumeremovalgraph)) are counted from this start.
- It follows `MultiChannelMode`: in the multi-channel mode it is the start on the channel of the
  operation, otherwise the start in the sequential run of all channels.
- Like `SimulationCurrentTime`, it is counted in the simulation work mode only. `ResultStatus` is an
  error when the main work mode is not simulating (switch it with `appCom.SetMainWorkMode(TMainWorkMode.mwmSimulating)`,
  see [application.md](application.md#tmainworkmode-enum)) and when the operation is not of the current project.

```csharp
appCom.SetMainWorkMode(TMainWorkMode.mwmSimulating);   // both values need the simulation work mode

using var simulatorCom = projectCom.Simulator();
using var technologistCom = projectCom.Technologist();
using var operationCom = technologistCom.GetOperationById(operationId);

double start = simulatorCom.GetOperationStartTime(operationCom);   // minutes
// a time counted from the start of the operation (a node, an interval of the removal graph)
// is start + t on the scale of SimulationCurrentTime
simulatorCom.SetSimulationCurrentTime(start + 0.5);   // the cursor half a minute after the start of the operation
double now = simulatorCom.SimulationCurrentTime();
```

### Saving the machining result

```csharp
// SaveMachiningResultToSTL(partStage, fileName) — partStage is not used now, pass null;
// an existing file is overwritten; throws on rsError
simulatorCom.SaveMachiningResultToSTL(null, outputStlPath);
```

### Complete simulation example

```csharp
using var simulatorCom = projectCom.Simulator();

// checks
simulatorCom.SetCheckGouges(true);
simulatorCom.SetCheckMachineCollisions(true);   // also enables CheckHolderCollisions

// break conditions
simulatorCom.SetBreakOnStopCommand(false);
simulatorCom.SetBreakOnEndOfOperation(false);
simulatorCom.SetBreakOnErrors(false);

// run
simulatorCom.ResetSimulationResults();
simulatorCom.FastSimulateAllOperations();

// export result
var stlPath = Path.Combine(Path.GetTempPath(), "result.stl");
simulatorCom.SaveMachiningResultToSTL(null, stlPath);
```

**Reference example:** [`FullWorkflow/FullWorkflow3DProject/project/main/SimulationHelper.cs`](../../FullWorkflow/FullWorkflow3DProject/project/main/SimulationHelper.cs)

---

## ICamApiCLDReceiver — toolpath command stream

`ICamApiCLDReceiver` is the sink for all toolpath commands emitted by either a `ICamApiTechOperationSolver` (custom operation) or intercepted by an `IExtensionGeomCLDataConverter`. Every method corresponds to one CLData command.

Defined in `CAMAPI.MCDFormerTypes`.  The helper base class `CLDRecevierWrapperDefault` (in `CAMAPI.DotnetHelper`) provides pass-through implementations of every method so that custom subclasses only override what they need.

### Structure commands

| Method | Description |
|--------|-------------|
| `BeginItem(itemType, id, caption)` | Open a CLData structural block (`TCLDItemType`: workpass, engage, retract, transition, …) |
| `EndItem()` | Close the current structural block |
| `AddComment(comment)` | Embed a comment string in the CLData stream |
| `AddPrint(text)` | Add a print text command |
| `AddInsert(insString)` | Insert a literal postprocessor string |
| `AddOpStop()` | Program optional stop |

### Move commands

| Method | Description |
|--------|-------------|
| `CutTo(p)` | 3-axis linear move to point `p` |
| `CutTo5d(p, n)` | 5-axis linear move: position `p`, tool axis `n` |
| `CutTo6d(p)` | 6-axis linear move: full transformation matrix `p` (`TST3DMatrix`) |
| `ArcTo2d(pe, pc, plane, rc, canBeFull)` | 2D arc: end point `pe`, centre `pc`, working plane, radius, full-circle flag |
| `ArcTo3d(pe, pc, nc, rc, canBeFull)` | 3D arc in the plane defined by `nc` (arc-plane normal at the centre) |
| `ArcTo5d(pe, ne, pc, nc, rc, canBeFull)` | 5-axis arc: end position+normal, centre position+normal, radius |
| `ArcTo6d(pe, pc, nc, rc, canBeFull)` | 6-axis arc: full matrix at end, centre point and normal, radius |
| `MultiArcTo6d(pm, pe)` | Multi-axis arc segment with matrices `pm` and `pe` |
| `SetGeomLCS(m)` | Set the current geometry local coordinate system |
| `SetToolContactData(isExists, cn)` | Provide tool contact point data |
| `SetCurrentPlane(plane)` | Set the active working plane |

`TCLDPlaneType`: `aplCustom`, `aplXY`, `aplYZ`, `aplZX`, `aplYX`, `aplZY`, `aplXZ`.

### Feed commands

Feed type is expressed as a flag value from `TFeedTypeFlag`:

| Flag | Value | Meaning |
|------|-------|---------|
| `affWorking` | 0 | Working feed |
| `affRapid` | 1 | Rapid feed |
| `affFirst` | 2 | Feed for the first line |
| `affEngage` | 4 | Feed for small approach |
| `affRetract` | 8 | Feed for small retraction |
| `affPlunge` | 16 | Plunge feed along Z |
| `affFinish` | 32 | Finishing pass feed in roughing operations |
| `affNext` | 64 | Transition to the next line (short transition in Waterline) |
| `affReturn` | 128 | Return to the previous line (pocketing, engraving) |
| `affApproach` | 256 | Distant approach feed |
| `affRapid5D` | 512 | Feed on the safe surface + advanced axis limits control |
| `affTransitionOnSafe` | 1024 | Transition on the safe surface |
| `affApproachFromSafe` | 2048 | Approach from the safe surface |
| `affReturnToSafe` | 4096 | Return to the safe surface |
| `affLongNext` | 8192 | Long transition in Waterline |
| `affThreadPitch` | 16384 | Feed equal to the thread pitch |
| `affChipBreak` | 32768 | Chip-breaking feed |
| `affPolarFastFeed` | 65536 | Fast feed used instead of rapid moves in polar/cylindrical interpolation |
| `affOverload` | `0x40000000` | Adaptive feed, not output to the postprocessor |

| Method | Description |
|--------|-------------|
| `OutStandardFeed(feed)` | Switch to a standard feed type (flag value) |
| `OutPercentFeed(feed, percent)` | Switch to a feed type scaled to `percent` % |
| `OutFeed(feed, value, mpm)` | Switch to a feed type with an explicit value; `mpm` selects per-minute (`true`) or per-revolution (`false`) units |

### Spindle commands

| Method | Description |
|--------|-------------|
| `AddSpindleSpeedOnRPM(rpm, range, direction)` | Spindle speed in RPM, with range and direction |
| `AddSpindleSpeedOnCSS(css, maxRpm, range, direction)` | Constant surface speed with an RPM cap |
| `AddSpindleOff()` | Stop the spindle |
| `AddSpindleOrient(orientationAngle)` | Orient the spindle |

### Compensation and auxiliary commands

| Method | Description |
|--------|-------------|
| `AddRadiusCompensation(mode, corrNumber)` | Radius compensation, `TRadiusCompensationMode`: `arcOff` = 0, `arcLeft` = 1, `arcRight` = 2 |
| `AddLengthCompensation(mode, corrNumber)` | Length compensation, `TLengthCompensationMode`: `alcOff` = 0, `alcOn` = 1, `alcOnNegative` = 2 |
| `AddDelay(value)` | Dwell |
| `AddCoolant(onOff, pipeNumber)` | Coolant on/off for pipe `pipeNumber` |
| `OutPower(power, value)` | Power output `power` with `value` |
| `OutEffector(effectorID, value)` | Set binary effector state |

### Extended cycles

```csharp
// Begin a canned cycle block
receiver.BeginExtCycle(subCommands, subType, comment);
receiver.AddExtCyclePropFlt(propCode, value);
receiver.AddExtCyclePropInt(propCode, value);
receiver.AddExtCyclePropBol(propCode, value);
receiver.AddExtCyclePropStr(propCode, value);
receiver.EndExtCycle();
```

`subCommands` is a bitmask (`TExtendedCycleSubCommandSet`) of `TExtendedCycleSubCommand`:
`aecscCycleOn = 1` (turn on cycle), `aecscCycleOff = 2` (turn off cycle), `aecscCycleCall = 4` (call cycle).

### Toolpath structure items (TCLDItemType)

`BeginItem` / `EndItem` mark sections of the CLData tree:

| Value | Meaning |
|-------|---------|
| `aitCLData` | Top-level CLData block |
| `aitSub` | Sub-program |
| `aitGroup` | Logical group |
| `aitWorkpass` | Cutting pass |
| `aitEngage` | Engage (entry) move |
| `aitRetract` | Retract (exit) move |
| `aitApproach` | Approach from safe position |
| `aitReturn` | Return to safe position |
| `aitTransition` | Inter-pass transition |
| `aitTransitionOnSafe` | Transition via safe surface |
| `aitApproachFromSafe` | Approach from safe surface |
| `aitReturnToSafe` | Return to safe surface |
| `aitLongNext` | Long transition (Waterline) |

### Usage in a custom operation solver

```csharp
public void MakeWorkPath(ICamApiCLDReceiver cldFormer,
    ICamApiTechOperation techOperation,
    out TResultStatus resultStatus)
{
    resultStatus = default;

    // switch to rapid feed and move to start
    cldFormer.OutStandardFeed((int)TFeedTypeFlag.affRapid);
    cldFormer.CutTo(new TST3DPoint { X = 0, Y = 0, Z = 50 });

    // plunge at plunge feed
    cldFormer.OutStandardFeed((int)TFeedTypeFlag.affPlunge);
    cldFormer.CutTo(new TST3DPoint { X = 0, Y = 0, Z = 0 });

    // cut rectangle at working feed
    cldFormer.OutStandardFeed((int)TFeedTypeFlag.affWorking);
    cldFormer.CutTo(new TST3DPoint { X = 100, Y =   0, Z = 0 });
    cldFormer.CutTo(new TST3DPoint { X = 100, Y = 100, Z = 0 });
    cldFormer.CutTo(new TST3DPoint { X =   0, Y = 100, Z = 0 });
    cldFormer.CutTo(new TST3DPoint { X =   0, Y =   0, Z = 0 });

    // add a 2D arc
    var pe = new TST3DPoint { X = 50, Y = 0, Z = 0 };
    var pc = new TST3DPoint { X = 25, Y = 0, Z = 0 };
    cldFormer.ArcTo2d(pe, pc, TCLDPlaneType.aplXY, 25.0, false);

    cldFormer.AddComment("End of pass");
}
```

### CLDRecevierWrapperDefault

`CLDRecevierWrapperDefault(ICamApiCLDReceiver receiver)` implements `ICamApiCLDReceiver` and
`IDisposable`; every method is `virtual` and forwards to the wrapped receiver. The constructor
**takes the receiver over** (`ComWrapper.Adopt`): do not use the passed receiver afterwards, and
dispose the wrapper when done. It adds an overload `AddExtCyclePropStr(propValue)` that forwards
with `propCode = 0`.

**Reference examples:**
- [`Operation/ExtensionOperationSimpleNet/project/main/ExtensionOperationSimpleNet.cs`](../../Operation/ExtensionOperationSimpleNet/project/main/ExtensionOperationSimpleNet.cs)
- [`Operation/ExtensionOperationParamsNet/project/main/ExtensionOperationParams.cs`](../../Operation/ExtensionOperationParamsNet/project/main/ExtensionOperationParams.cs)
- [`CLData/ExtensionGeomCLDataConverterNet/project/main/CLDReceiverWrapperCustom.cs`](../../CLData/ExtensionGeomCLDataConverterNet/project/main/CLDReceiverWrapperCustom.cs)

---

## ICamApiMachineCLDReceiver — machine-side commands

`ICamApiMachineCLDReceiver` is an aspect of the same object a solver receives as
`ICamApiCLDReceiver`, found by QueryInterface. It is present only when the host feeds the solver
into the MCD former (machine CLData); on the geometric CLData path the query returns null.
Feeds, spindle, coolant, delay, compensations, current plane, comments and `BeginItem`/`EndItem`
grouping stay on `ICamApiCLDReceiver` and are not duplicated here. Frames are appended in call
order into the body section of the operation toolpath.

The receiver and its `MachineEvaluator` are valid for the duration of the solver call only — do not
store either past `MakeWorkPath`.

| Member | Description |
|---|---|
| `MachineEvaluator` (R) | The live machine evaluator of the former: kinematics, axis state, robot configuration |
| `OpenMultiMotion(mode)` / `AddMotion(axisIndex, value)` / `CloseMultiMotion()` | Build a frame with explicit axis values (`axisIndex` in `0..MachineEvaluator.AxisCount-1`) and append it |
| `OutEvaluatorState(mode)` | Append one frame built from the **current** state of `MachineEvaluator` (axis values from the solved kinematics, filtered by axis-defined and passive-sync-axis state, with rotary-axis approximation and robot-flip handling by the host). Use after `CalcNextPos` / `PutNextPosInLimits` / `SetNextPos` |
| `LoadTool(toolNumber)` | Tool-load command for the tool with this number in the operation tool list; the host fills tool geometry, frame and active plane |
| `AddRapid()` | Switch the following moves to rapid (RAPID); a later `OutEvaluatorState` emits the rapid frame |
| `AddAxisBrake(axisIndex, applied)` | Apply or release an axis brake (AXESBRAKE) |
| `AddRotaryTable(incremental, position, counterClockwise, plane)` | Rotary-table positioning (ROTABLE) |
| `AddGoHome(homePoint)` | Go home (GOHOME) to a point in machine coordinates |
| `AddSafePos(pointNumber, safePoint)` | Safe position (SAFPOS): the numbered safe point, or the coordinates when the machine has no numbered points |
| `AddTakeover(partIndex, workpieceHolderID)` | Workpiece takeover (TAKEOVER); emitted even when that holder already holds the part |
| `AddClamp(clampID, clamped)` | Clamp (`true`) or release (`false`) (CLAMP) |
| `AddSyncAxes(isOn, axisID1, axisID2)` | Axis synchronization on/off (SYNCAXES) |
| `AddPartNo(name)` | Program name (PARTNO) |
| `AddStop()` | Unconditional program stop (STOP); the optional stop is `ICamApiCLDReceiver.AddOpStop` |
| `AddFrom(fromPoint)` | Start point (FROM) |
| `AddSelWorkpiece(workpieceHolderID)` | Active workpiece (SELWORKPIECE); an empty id keeps the workpiece the evaluator holds |
| `AddCallSub(subID)` | Call of an existing subroutine (CALLSUB); a call of an unknown one is dropped without an error |
| `AddThread(orient, leadType, step, startAngle)` | Single-pass thread (THREAD): `orient` 0 outer, 1 inner, 2 face; `leadType` 0 step in length units, 1 threads per inch; `startAngle` in degrees |
| `SetTCPM(isOn)` | Tool centre point management of the control system on/off (RTCP) |
| `AddOrigin(m, positioningMode)` | Local CS (ORIGIN) by matrix, with what the axes do when it becomes active |
| `AddOriginByShift(shiftMatrix)` | Local CS as a shift of the current one (G52) |
| `ResetOrigin()` | Drop the local CS appended last and go back to the previous one |
| `SetInterpolationMode(mode)` / `OutInterpolation(enable)` | Ask for an interpolation mode, then append the switch (INTERP) or back to cartesian. Does nothing when the mode is already current; only `aimCNCPolar` and `aimCNCCylindrical` can be switched on |
| `OpenPPFun(subCode)` / `AddPPFunParam(index, value)` / `ClosePPFun()` | Postprocessor function (PPFUN); parameters indexed from 1 |
| `EndMakeWorkPath()` | Tell the host nothing more will be appended — needed only by an application that got the receiver through the machine CLData event; without it the host stops waiting on its own timeout |

Enumerations: `TCamApiGotoMode` — `agmToolTip` = 0 (interpolated move controlled by the toolpath),
`agmPhysic` = 1 (move in physical axes relative to machine zero, G53, no path interpolation).
`TCamApiLocalCSPositioningMode` — `alpmStay` = 0 (axes stay), `alpmTurn` = 1 (only rotary axes
move), `alpmMove` = 2 (all axes move so the tool tip keeps its place relative to the part).
`TCamApiInterpolationMode` — `aimCartesian` = 0, `aimPolar` = 1, `aimCNCPolar` = 2,
`aimCylindrical` = 3, `aimCNCCylindrical` = 4, `aim5Axis` = 5, `aimUAxisTurning` = 6.

```csharp
public void MakeWorkPath(ICamApiCLDReceiver cldFormer, ICamApiTechOperation techOperation,
    out TResultStatus resultStatus)
{
    resultStatus = default;
    if (cldFormer is not ICamApiMachineCLDReceiver machine)
        return;                                   // geometric CLData path

    machine.LoadTool(1);
    machine.AddRapid();
    machine.OpenMultiMotion(TCamApiGotoMode.agmToolTip);
    machine.AddMotion(0, 100.0);
    machine.AddMotion(1, 50.0);
    machine.CloseMultiMotion();
}
```

Helper: `MachineCLDReceiverHelper` gives the same calls on a `ComWrapper<ICamApiMachineCLDReceiver>`
(`MachineEvaluator()` for the property), except the PPFUN triple: `AddPPFun(subCode, parameters)`
(`IReadOnlyDictionary<int, double>`, keys are the 1-based parameter indexes) calls `OpenPPFun` /
`AddPPFunParam` / `ClosePPFun` in one go.

**Machine CLData event.** `ICamApiHandlerApplicationMachineCLDataRequested.MachineCLDataRequested(handlerIdent, receiver, operationId)`
is fired while an operation that makes machine CLData is calculated; the handler gets the live
receiver and appends frames and commands before returning. Over IPC the event is delivered
synchronously, so CAM waits for the handler — ask for a timeout long enough for the work. The
operation comes as an identifier; find it through the technologist of the active project.

---

## ICamApiExportToolpathReceiver — consuming an exported toolpath

`ICamApiTechOperation.ExportToolpath(receiver)` (see [project.md](project.md#icamapitechoperation)) streams the calculated toolpath into a callback receiver that your plugin implements. Unlike `ICamApiCLDReceiver`, which carries in-progress solver commands, `ICamApiExportToolpathReceiver` exposes a commands-and-children tree that describes the already-calculated toolpath in a neutral form suitable for custom post-processors or reports.

### Receiver lifecycle

| Method | Description |
|---|---|
| `OpenCommand(commandCode, commandHandle, parentCommandHandle)` | Start a new command in the tree. `commandCode` is a `TCLDataCommandCode` value (see below); handles are `UInt64`, and commands are linked to a parent command by handle. |
| `OpenCommandData()` / `CloseCommandData()` | Delimit the payload section of a command (points, normals, typed sub-commands). |
| `BeginPoints(pointsCS)` / `AddPoint(point)` / `EndPoints()` | Geometric points of the moves during the command; `pointsCS` is a `TST3DMatrix` — the coordinate system of the transferred points relative to the current workpiece CS (G54). Optional `SetNormal(vZ)` / `SetOrientation(vZ, vX)` before a point sets orientation for 5D/6D moves. |
| `BeginChildren()` / `EndChildren()` | Nested sub-commands (enclosed structural items). |
| `CloseCommand()` | Close the currently open command. |
| `GetCommandReceiver(commandCode)` | Your implementation returns an `ICamApiExportToolpathCommand` object for the payload of the currently open command; the host writes typed data through the sub-interfaces below that the object implements. |
| `GetCaptionReceiver()` | Returns your `ICamApiExportToolpathCommand_Caption` to receive a command caption. |

### Typed command sub-receivers

| Interface | Purpose | Typed methods |
|---|---|---|
| `ICamApiExportToolpathCommand_Caption` | Display caption of the current command | `SetCaption(caption)` |
| `ICamApiExportToolpathCommand_Comment` | Comment string | `SetComment(comment)` |
| `ICamApiExportToolpathCommand_Feedrate` | Feedrate and Rapid commands | `SetFeed(feedType, feedUnits, value)` — `feedUnits` is `TCamApiFeedUnits` (`fuMPM`, `fuMPR`, `fuConditionCode`) |
| `ICamApiExportToolpathCommand_MultiGoto` | Multi-axis position with optional machine-axis values | `SetEndPoint`, `SetEndOrientation(A, B, C, D)`, `SetMachineStateFlags`, `SetTime`, `BeginMachineAxes(axesCount)` / `SetMachineAxisValue(axisID, value)` / `EndMachineAxes()` |

### TCLDataCommandCode

The `commandCode` passed to `OpenCommand` (and `GetCommandReceiver`) is a `TCLDataCommandCode`
value from `CAMAPI.MCDFormerTypes`. Switch on it to decide which typed sub-receiver to return.

| Group | Codes |
|---|---|
| Linear movements | `cmdGoHome` = 17, `cmdIncr` = 66, `cmdRapid` = 2005, `cmdFrom` = 5003, `cmdIncMov` = 5004, `cmdGoTo` = 5005 |
| Feed and speed | `cmdFedrat` = 1009, `cmdSpindl` = 1031, `cmdPitch` = 1050 |
| Circular interpolation | `cmdCircle` = 15000 |
| Multi-axis movements | `cmdMultAx` = 9002, `cmdIncMlt` = 9004, `cmdMultiGoto` = 9010, `cmdMoveAxis` = 9011, `cmdRotateAxis` = 9012, `cmdPhysicGoto` = 9013, `cmdMultiArc` = 9014 |
| Cycles | `cmdExtendedCycle` = 1053, `cmdCycle` = 1054, `cmdThread` = 1036, `cmdSinglePassThread` = 1037 |
| Output and info | `cmdComment` = 1065, `cmdPPrint` = 1044, `cmdPartNo` = 1045, `cmdInsert` = 1046 |
| Program control | `cmdStop` = 2002, `cmdOpStop` = 2003, `cmdFini` = 14000 |
| Mode and settings | `cmdPaleta` = 1001, `cmdHead` = 1002, `cmdMode` = 1003, `cmdClearP` = 1004, `cmdCutCom` = 1007, `cmdDelay` = 1010, `cmdOpSkip` = 1012, `cmdMchTol` = 1016, `cmdCoolnt` = 1030, `cmdClamp` = 1074, `cmdPPFun` = 1079, `cmdInterpolation` = 1047, `cmdCouple` = 1049 |
| Tool | `cmdLoadTl` = 1055, `cmdSelcTl` = 1056, `cmdDress` = 2008 |
| Plane and coordinate system | `cmdPlane` = 99, `cmdOrigin` = 1027, `cmdRoTabl` = 1026, `cmdSafPos` = 1094 |
| NURBS data | `cmdCoeff` = 2330 |
| Special movements | `cmdMovNRB` = 3041, `cmdEDMMove` = 16001 |
| Structure (approach, return) | `cmdStructure` = 2015 |
| Subroutine call | `cmdCallSub` = 52 |
| Lathe cycles (finishing, roughing, grooving, multi-pass threading) | `cmdLatheFinishing` = 400, `cmdLatheRoughing` = 401, `cmdLatheGrooving` = 402, `cmdLatheThreading` = 403 |
| 5-axis drilling cycle | `cmd5DDrill` = 481 |
| Workpiece and axes | `cmdTakeover` = 2010 (part takeover between workpiece holders), `cmdSelWorkpiece` = 2011 (active workpiece), `cmdAxesBrake` = 2012 (axis brakes on/off), `cmdSyncAxes` = 2016 (synchronous motion of axes on/off) |
| Channels | `cmdWaitSyncPoint` = 2014 (synchronization point of channels) |
| Tool contact | `cmdTLContact` = 2017 (surface normal at the tool contact point, 5D compensation) |
| Working unit | `cmdPower` = 2018 (power of a laser, extruder or torch in percent of the nominal), `cmdEffector` = 2019 (working unit on/off: welding, painting, laser, extruder, torch) |
| Not a CLData command | `cmdNone` = 0 (the root of a toolpath, a group of moves) |

### Implementation skeleton

```csharp
public class MyExportReceiver : ICamApiExportToolpathReceiver
{
    public void OpenCommand(int commandCode, ulong h, ulong parent) { /* record the node */ }
    public void OpenCommandData() { }
    public void CloseCommandData() { }
    public void BeginChildren() { }
    public void EndChildren() { }
    public void CloseCommand() { }

    public void BeginPoints(TST3DMatrix pointsCS) { }
    public void SetNormal(TST3DPoint vZ) { }
    public void SetOrientation(TST3DPoint vZ, TST3DPoint vX) { }
    public void AddPoint(TST3DPoint p) { /* record */ }
    public void EndPoints() { }

    public ICamApiExportToolpathCommand? GetCommandReceiver(int commandCode) => /* return typed sub-receiver based on commandCode */ null;
    public ICamApiExportToolpathCommand_Caption? GetCaptionReceiver()       => null;
}

// And from the extension (helper throws on rsError):
opCom.ExportToolpath(new MyExportReceiver());
```

---

## ICamApiModelFormer family — geometry model assignment

An `ICamApiTechOperation` exposes these `ICamApiModelFormer` properties (helpers on `TechOperationHelper` have the same names):

| Property | Role |
|----------|------|
| `ModelFormerJobAssignment` | The machining area (what to machine) |
| `ModelFormerPart` | Final part geometry |
| `ModelFormerWorkpiece` | Workpiece (stock material) |
| `ModelFormerRestrictions` | Restricted (keep-out) areas |
| `ModelFormerFixtures` | Fixture bodies |
| `ModelFormerHoles` | Plunge points: pre-drilled holes the tool enters through, added via `ICamApiModelFormerWithHoles`. Null when the operation takes no plunge points (the holes of drilling operations are their job assignment) |

Each model former is a container of `ICamApiModelItem` objects. The concrete geometry is assigned by querying which specialised sub-interfaces (mixins) the former supports at runtime, then calling the appropriate `Add…` method. All `Add…Selected()` methods operate on whatever geometry is currently selected in the ENCY geometry tree.

### Narrowing a model former to a mixin

The helpers come in two styles — know which one you call:

| Style | Helpers | Not supported → |
|---|---|---|
| Null wrapper | `AsWithFaces()`, `AsWithFixtures()`, `AsWithBaseSurface()`, `AsWithBridges()` (former); item-level `AsLcs()`, `AsTwoPoints()`, `AsGeometryGroup()`, `AsWithBridges()` (2D curve item), `AsWeldSeamItem()` | wrapper with `IsNull == true` |
| Throwing | `AsWithBoxPrimitives()`, `AsWithCylinderPrimitives()`, `AsWithCastingPrimitive()`, `AsWithTurnWorkpiece()`, `AsWithPolygonalPrism()`, `AsWithSolid()`, `AsWithPrism()`, `AsWithReferenceToPrevious()`, `AsWithSimulationResult()`, `AsWithCurve2D()`, `AsWithCurve5D()`, `AsWithLevels()`, `AsWithZones()`, `AsWithHoles()`, `AsWithDriveFaces()`, `AsWithPocket()`, `AsWithTurnGeometry()`, `AsWithGeom25D()`, `AsWithSharpEdge()`, `AsWithChamferFaces()`, `AsWithLatheContouringItems()`; item-level `AsSimpleBoxPrimitive()`, `AsSimpleCylinderPrimitive()`, `AsHoleCylinderPrimitive()` | exception |
| Generic | `com.AsInstanceOf<TTarget>()` / `com.AsInstanceOfOrThrow<TTarget>()` (on any `ComWrapper`) | C# `null` / `InvalidCastException` |

Mixins without an `As…` helper (`ICamApiModelFormerWithAreas`, `ICamApiModelFormerWithProjectCurves`,
`ICamApiModelFormerWithTurnMachineModel`, `ICamApiModelFormerWithPnPItems`,
`ICamApiModelFormerWithPointWeldingItems`, `ICamApiModelFormerWithJobMode`,
`ICamApiModelFormerWithProbingItems`) are narrowed with `AsInstanceOf<T>()`. `AsInstanceOf` returns an independent
wrapper you dispose yourself. `AsLcs()`, `AsTwoPoints()` and `AsGeometryGroup()` share the source's
RCW — do not use their result past the source wrapper's lifetime.

### Checking supported item types

Before adding geometry, check whether the operation supports the geometry kind:

```csharp
using var mfCom = operationCom.ModelFormerJobAssignment();

using var facesCom = mfCom.AsInstanceOf<ICamApiModelFormerWithFaces>();
if (facesCom != null)
{
    using var added = facesCom.AddFacesSelected();
}

using var levelsCom = mfCom.AsInstanceOf<ICamApiModelFormerWithLevels>();
if (levelsCom != null && levelsCom.SupportsLevel(TModelFormerLevelType.amflTopLevel))
{
    using var added = levelsCom.AddLevelSelected(TModelFormerLevelType.amflTopLevel);
}

using var zonesCom = mfCom.AsInstanceOf<ICamApiModelFormerWithZones>();
if (zonesCom != null && zonesCom.SupportsJobZones())
{
    using var added = zonesCom.AddJobZoneSelected();
}

using var holesCom = mfCom.AsInstanceOf<ICamApiModelFormerWithHoles>();
if (holesCom != null)
{
    using var added = holesCom.AddHolesSelected();
}
```

The `ICamApiModelFormer.SupportedItems` property (`ICamApiModelFormerSupportedItems`, helper
`ModelFormerSupportedItemsHelper`) enumerates the item types that the operation declares it can
receive: `Count`, `ItemType[i]` (GUID), `ItemTypeName[i]`, `ItemID[i]`, `ItemCaption[i]`,
`ItemHint[i]`, `ItemIconFile[i]`, `AllowDoubleItems[i]`, `ItemVisible[i]`, `ItemXMLProp[i]`,
`Clear()`, `AddItem(itemID, itemType, itemTypeName, itemCaption, itemHint, itemIconFile, allowDoubleItems, itemXMLProp)`,
`IndexOfItem(itemID)`. Add selected geometry for one of them with
`ICamApiModelFormer.AddSupportedItemsSelected(itemType, itemID)`.

### ICamApiModelFormerWithFaces

Assigns selected face geometry to the model former.

```csharp
using var mfCom = operationCom.ModelFormerJobAssignment();
using var withFacesCom = mfCom.AsWithFaces();      // null wrapper if unsupported
if (withFacesCom.IsNull)
    throw new Exception("The operation does not accept faces");

using var itemsCom = withFacesCom.AddFacesSelected();
```

`AsWithFaces()` is the narrowing helper — it wraps the QI so the caller stays outside
`Invoke`. Check `IsNull` instead of catching: an operation that does not accept faces simply
yields a null wrapper.

`AddFacesSelected` returns `ICamApiListModelItem` — the list of model items that were added
(`Count`, `GetItem(i)`, `Add(item)`, `RemoveAt(i)`, `Clear()`; helper `ListModelItemHelper`).

### ICamApiModelFormerWithLevels

Assigns top or bottom machining levels (Z-depth planes). `TModelFormerLevelType`: `amflTopLevel`, `amflBottomLevel`.

```csharp
using var levelsCom = mfCom.AsWithLevels();          // throws if unsupported
if (levelsCom.SupportsLevel(TModelFormerLevelType.amflTopLevel))
{
    using var itemsCom = levelsCom.AddLevelSelected(TModelFormerLevelType.amflTopLevel);
}
```

Each added item can be cast to `ICamApiLevelModelItem` (helper `LevelModelItemHelper`): `Stock`
(read/write) and read-only `LevelType`.

### ICamApiModelFormerWithZones

```csharp
using var zonesCom = mfCom.AsWithZones();             // throws if unsupported

// Job zone (area to machine)
if (zonesCom.SupportsJobZones())
{
    using var jobZoneItems = zonesCom.AddJobZoneSelected();
}

// Restricted zone (keep-out area)
if (zonesCom.SupportsRestrictedZones())
{
    using var restrictedItems = zonesCom.AddRestrictedZoneSelected();
}
```

Each added job zone can be cast to `ICamApiJobZoneModelItem` (helper `JobZoneModelItemHelper`) to set:
- `Stock` — machining stock offset
- `ContactMode` — `TModelFormerZoneContactMode`: `ajcmCenter`, `ajcmInside`, `ajcmOutside`
- `AlternateFromSide` — alternate machining direction

A restricted zone casts to `ICamApiRestrictedZoneModelItem` (`Stock`, helper `RestrictedZoneModelItemHelper`).

### ICamApiModelFormerWithCurve2D

Assigns 2D contour curves.

```csharp
using var curve2DCom = mfCom.AsWithCurve2D();          // throws if unsupported
using var itemsCom = curve2DCom.AddCurves2DSelected();
```

Each item can be cast to `ICamApiCurve2DModelItem` (helper `Curve2DModelItemHelper`, same names):

| Member | Type | Description |
|----------|------|-------------|
| `Stock` | double | Offset from curve |
| `IsLeft` | bool | Machining side |
| `IsInverted` | bool | Curve direction is inverted |
| `Compensated` | bool | Tool radius compensation is applied to this curve |
| `Compensation` | bool | Legacy alias of `Compensated`; after saving the project its getter may return a different value — use `Compensated` |
| `WithReturn` | bool | Use lead-in and lead-out moves |
| `StartLimit` / `EndLimit` (R) | `TST3DPoint` | Machining limits at the start / end of the curve geometry (the markers dragged in the viewport), global coordinates. Without a set limit — the start / end of the untrimmed curve. `IsInverted` does not swap them |
| `SetStartLimit(point)` / `SetEndLimit(point)` | method | As dragging the marker: a point near the curve trims it at its projection; a point beyond the open start extends it (straight segment on the tangent ray, otherwise a tangent arc). Resets the toolpath. Fails on a closed source curve, while the operation is calculated, and while the job assignment is edited in a form |
| `GetUntrimmedCurve()` / `GetTrimmedCurve()` | `ICamApiCurve` | The curve the limits are applied to, and the curve after the limits (the one the toolpath follows), global coordinates, in the operation plane at the top level of the item. The untrimmed curve is the source geometry offset by `Stock`; once the operation has a tool, also by the stock of the operation and, when `Compensated`, by the contact radius of the tool. Fail when the operation projects curves onto a base surface |
| `StartPoint` (R) | `TST3DPoint` | Start point of the machining on a closed curve (on an open curve it returns `StartLimit`). A fixed point is returned moved along the normal of the operation plane to the plane of `GetUntrimmedCurve` (the toolpath starts at its projection onto the curve); otherwise the calculation chooses the point, and before the first calculation it is the start point of `GetUntrimmedCurve` |
| `IsStartPointFixed` (R) | bool | The start point is fixed by `SetStartPoint` or the "Fix start point" button; always `false` on an open curve. An item added over a closed curve starts with a fixed start point: 2D contouring pins the middle of the longest segment, the knife and sawing operations its sharp corner |
| `SetStartPoint(point)` / `ResetStartPoint()` | method | Fix / release the start point on a closed source curve; fail on an open one |

Helpers throw on failure; `TrySetStartLimit`, `TrySetEndLimit`, `TrySetStartPoint`,
`TryResetStartPoint` return the status in an `out TResultStatus` instead.

**Bridges (tabs).** A 2D curve item also answers to `ICamApiCurve2DModelItemWithBridges` (helper
`itemCom.AsWithBridges()` on an `ICamApiModelItem` wrapper, null wrapper if not): `BridgesCount`,
`GetBridge(i)`, `AddBridge(position)` (percent along the curve, 0..100, size/height by default),
`DeleteBridge(i)`, `ClearBridges()` (as `ClearBridges(true)` of the former for this one curve),
`InverseBridges()` (reverses the order of the bridges and mirrors each `Position` to 100 − `Position`,
as inverting the curve in the UI does). `GetBridge` throws for an index out of range. A bridge is
`ICamApiCurveBridgeModelItem` (`CurveBridgeModelItemHelper`): `Position` (0..100 % of the curve
length), `SetSizeIsDefault` / `GetSizeIsDefault`, `SetSize(mode, value)` / `GetSize`,
`SetHeightIsDefault` / `GetHeightIsDefault`, `SetHeight(mode, value)` / `GetHeight`, `IsInvalid`
(`true` when the bridge is geometrically invalid, for example it overlaps another bridge or the curve
limits). Bridge wrappers become invalid when the curve replaces its bridges — take them again with
`GetBridge`.

The former mixin `ICamApiModelFormerWithBridges` (helper `mfCom.AsWithBridges()`, null wrapper if
not) mirrors the "Add tabs" dialog: `CreateBridgeParams()` → `ICamApiBridgeParams` with the defaults
of the dialog (scope closed and unclosed, not only selected, existing bridges replaced, default tab
size and height, strategy by count with one bridge per curve and corners avoided),
`GenerateBridges(params)` (returns `true` if at least one curve got bridges), `ClearBridges(selectedOnly)`.
`ICamApiBridgeParams`: `SetScope`/`GetScope`, `SetSelectedOnly`/`GetSelectedOnly`,
`SetReplaceExistingBridges`/`GetReplaceExistingBridges`, `SetTabSizeIsDefault`/`GetTabSizeIsDefault`,
`SetTabSize(mode, value)`/`GetTabSize`, `SetTabHeightIsDefault`/`GetTabHeightIsDefault`,
`SetTabHeight(mode, value)`/`GetTabHeight`, and one strategy at a time:
`SetStrategyIsQuantityPerCount(desiredBridgeCount, avoidCorners, mergeTabsValueMode, mergeTabsValue)`,
`SetStrategyIsLinearDensity(linearDensityMode, linearDensityValue, minimalBridgeCount, avoidCorners, mergeTabsValueMode, mergeTabsValue)`,
`SetStrategyIsAreaDensity(areaDensityMode, areaDensityValue, minimalBridgeCount, avoidCorners, mergeTabsValueMode, mergeTabsValue)`
with matching readers `GetStrategyIsQuantityPerCount`, `GetStrategyIsLinearDensity`,
`GetStrategyIsAreaDensity` (each returns `true` with the values when that strategy is active; the helpers
return `(bool IsActive, …)` tuples).
Enumerations: `TBridgeScope` (`bsClosedAndUnclosed` = 0, `bsClosedOnly` = 1, `bsUnClosedOnly` = 2),
`TBridgeDimMode` (`bdmDistance` = 0, `bdmPercent` = 1 — percent of the tool nominal diameter),
`TBridgeHeightMode` (`bhmDistance` = 0, `bhmPercent` = 1, `bhmFullHeight` = 2 — value ignored),
`TBridgePlacement` (`bpCount` = 0, `bpLinearDensity` = 1, `bpAreaDensity` = 2).

### ICamApiModelFormerWithCurve5D

Assigns 5-axis drive curves.

```csharp
using var curve5DCom = mfCom.AsWithCurve5D();          // throws if unsupported
using var itemsCom = curve5DCom.AddCurves5DSelected();
```

Each item can be cast to `ICamApiCurve5DModelItem` (helper `Curve5DModelItemHelper`):

| Member | Type | Description |
|----------|------|-------------|
| `Stock` | double | Offset from curve |
| `AlternateDirection` | bool | Reverse machining direction |
| `AlternateFrontSide` | bool | Flip tool tilt side |
| `Curve` (R) | `ICamApiCurve5D` | Untrimmed curve of the item (the joined edge chain, so t = 0 is not necessarily the item start); null when the item has no geometry. Read it again after a change of the item — except `AlternateDirection`, which reverses a curve read before in place |
| `UseCustomVectors` | bool | Setting `false` empties all feed points and resets start/end tangents and normals to the defaults; setting `true` changes nothing but allows custom values |
| `InterpolationMode` | `TModelFormerInterpolationMode` | `aimLinear`, `aimSpline`, `aimSplineInterMatr` (spline with intermediate points) |
| `StartPoint` / `StartNormal` / `StartTangent` (R) | `TST3DPoint` | At the start of the curve |
| `EndPoint` / `EndNormal` / `EndTangent` (R) | `TST3DPoint` | At the end of the curve |
| `FeedPoints` (R) | `ICamApiFeedPointList` | Feed zone list (may be empty when `UseCustomVectors = false`) |
| `Height` | double | Tool length above the curve surface (auto-calculated from tool geometry when 0) |

#### Feed zones on a 5D curve

Feed zones segment a 5D curve into regions with different feed rates. `ICamApiFeedPointList`
(helper `FeedPointListHelper`): `AddFeedPoint(position, length)` → index, `RemoveFeedPoint(i)`,
`Clear()`, `Count`, `TStart(i)` / `TEnd(i)` / `TCenter(i)` (curve parameters), and per index
`Position`, `Length`, `FeedType`, `FeedRatePercentage` (0..100), `FeedRateChangeType` with the
helpers `GetPosition(i)` / `SetPosition(i, value)`, `GetLength` / `SetLength`, `GetFeedType` /
`SetFeedType`, `GetFeedRatePercentage` / `SetFeedRatePercentage`, `GetFeedRateChangeType` /
`SetFeedRateChangeType`. `AddFeedPoint`, `RemoveFeedPoint` and `Clear` report errors through
`out TResultStatus` (the helpers throw).

```csharp
using var curveCom = itemCom.AsInstanceOfOrThrow<ICamApiCurve5DModelItem>();

// enable custom control
curveCom.SetUseCustomVectors(true);

using var feedPointsCom = curveCom.FeedPoints();
// add a zone centred at curve point 'pos', spanning 100 mm
int idx = feedPointsCom.AddFeedPoint(pos, 100.0);

// configure the zone
feedPointsCom.SetFeedType(idx, TModelFormerFeedType.afpWorkFeed);
feedPointsCom.SetFeedRatePercentage(idx, 50);     // 50 % of programmed feed
feedPointsCom.SetFeedRateChangeType(idx, TModelFormerFeedRateChangeType.afrcByPercent);
```

`TModelFormerFeedType`: `afpWorkFeed`, `afpRapidFeed`. `TModelFormerFeedRateChangeType`:
`afrcInstant` (changed instantly at the feed point), `afrcByValue` (by exact value), `afrcByPercent`
(percent of the feed before the feed point).

**Reference example:** [`Technologist/SetFeedZone/project/main/CurveItem.cs`](../../Technologist/SetFeedZone/project/main/CurveItem.cs)

### ICamApiModelFormerWithHoles

Assigns hole features or programmatically creates new holes (helper `ModelFormerWithHolesHelper`, `AsWithHoles()` throws if unsupported).

| Method (helper form) | Description |
|---|---|
| `AddHolesSelected()` | Holes from the current selection |
| `CreateNewHole(holeLCS, diameter)` | One hole → `ICamApiHoleModelItem` |
| `AddHoleFromFeature(featureCom)` | Hole(s) from a recognized `ICamApiHoleFeature` / `ICamApiComplexHoleFeature`: one item for a simple hole, one per step for a complex one; keeps the base cylindrical/conical face of the recognition (see [feature-finder.md](feature-finder.md)) |
| `CreateHoleSpecList()` / `AddHolesBatch(specs)` | Batch creation from an `ICamApiHoleSpecList`: each spec becomes a hole at the list `LCS` shifted by the spec's (X, Y, 0), with its diameter and the common top/bottom levels; returns the created items |

```csharp
using var holesCom = mfCom.AsWithHoles();

// from current selection
using var holesFromSel = holesCom.AddHolesSelected();

// create a hole programmatically
var lcs = new TST3DMatrix { /* set axis vectors */ };
using var holeCom = holesCom.CreateNewHole(lcs, 10.0 /* diameter */);
holeCom.SetTopLevel(0.0);
holeCom.SetTopLevelMode(THoleTopLevelMode.htlmManual);
holeCom.SetBottomLevel(-25.0);
holeCom.SetBottomLevelMode(THoleBottomLevelMode.hblmManual);
holeCom.SetDrillTipCompensation(THoleDrillTipCompensation.hdtAuto);
```

`ICamApiHoleModelItem` (helper `HoleModelItemHelper`, `HoleLCS()` / `SetHoleLCS(value)` and so on):
`HoleLCS`, `Diameter`, `TopLevel`, `TopLevelMode`, `BottomLevel`, `BottomLevelMode`, `DrillTipLength`,
`DrillTipCompensation`, `AxisInverted` (read/write), `Thread` (read-only, `ICamApiHoleThread`, helper
`Thread()` — the thread of the hole that thread milling uses, see below).
`THoleTopLevelMode`: `htlmAutoByWorkpiece`, `htlmManual`, `htlmAutoByFeature`, `htlmDefault`.
`THoleBottomLevelMode`: `hblmAutoByFeature`, `hblmAutoByModel`, `hblmManual`, `hblmDefault`.
`THoleDrillTipCompensation`: `hdtNone`, `hdtToolTip`, `hdtLength`, `hdtAuto`.

**Thread of a hole.** `ICamApiHoleThread` (helper `HoleThreadHelper`: `Source()` / `SetSource(value)`
and the same getter/setter pairs for every property, `ApplyLibraryThread(libraryThreadCom)`). A setter
changes the hole at once by the rules of the inspector: another `IsExternal` resets the diameters by the
hole; other diameters, pitch or starts clear `Designation`; a library thread with another `Designation`
becomes `htsManual`. So set `IsExternal` first and `Designation` last. A thread with `Source` =
`htsCadModel` is read-only: every setter but `Source` fails. Lengths are in the units of the project,
the angle in degrees.

| Member | Type | Description |
|---|---|---|
| `Source` | `TCamApiHoleThreadSource` | Where the thread comes from |
| `IsExternal` | `bool` | External thread (on a boss), not internal (in a hole). Another value resets the diameters by the diameter of the hole |
| `MajorDiameter` / `MinorDiameter` | `double` | Greater than zero. The major diameter of an external thread, and the minor diameter of an internal one, is also the diameter of the hole |
| `PitchSource` | `TCamApiHoleThreadPitchSource` | How the pitch is given |
| `Pitch` | `double` | Pitch the machining uses, by `PitchSource`: the value set, the tooth step of the thread mill (0 without one) or 1 / `ThreadsPerUnit`. The lead is `Pitch` × `StartCount`. A value set must be greater than zero and sets `PitchSource` to `htpsValue` |
| `ThreadsPerUnit` | `double` | Threads per unit of length of the project (per inch in an inch project); used only when `PitchSource` = `htpsThreadsPerUnit`. A value set must be greater than zero and sets `PitchSource` to `htpsThreadsPerUnit` |
| `StartCount` | `int` | Number of starts, at least 1 |
| `IsLeftHand` / `IsTapered` | `bool` | Left-hand thread / tapered thread |
| `TaperAngle` | `double` | Taper angle in degrees, −45 to 45; used when `IsTapered` |
| `Designation` | `string` | For example `"M10x1.5"`. A thread without one gives a designation made of the major diameter and the pitch; setting an empty string returns to it |
| `ApplyLibraryThread(thread)` | method | Takes the thread of a row of a thread library (`ICamApiThread`, see [tools-machine.md](tools-machine.md#libraries-and-thread-libraries)) as the inspector does: diameters, pitch, starts, taper and designation of the row; `Source` becomes `htsLibrary`. A pitch in threads per inch becomes `ThreadsPerUnit` in an inch project and `Pitch` otherwise. `IsExternal` and `IsLeftHand` are kept, so set `IsExternal` first. Fails for a face thread of the library and for a thread with `Source` = `htsCadModel` |

`TCamApiHoleThreadSource`: `htsManual` = 0 (set by hand, every value can be changed), `htsCadModel` = 1
(the thread of the CAD model on the axis of the hole; setting it makes CAM find that thread and copy it,
and the setter fails with the reason when there is none; the values are read-only — set `htsManual` to
change them), `htsLibrary` = 2 (a row of a thread library; set by `ApplyLibraryThread`, setting `Source`
to it fails).
`TCamApiHoleThreadPitchSource`: `htpsValue` = 0 (the value set to `Pitch`), `htpsFromTool` = 1 (the tooth
step of the thread mill of the operation), `htpsThreadsPerUnit` = 2 (`Pitch` = 1 / `ThreadsPerUnit`).

```csharp
using var holeCom = holesCom.CreateNewHole(lcs, 10.0);
using var threadCom = holeCom.Thread();
threadCom.SetIsExternal(false);                 // first: resets the diameters by the hole
threadCom.SetPitch(1.5);                        // PitchSource becomes htpsValue
threadCom.SetDesignation("M10x1.5");            // last: other changes clear it
```

**Hole patterns.** `ICamApiHoleSpecList` (helper `HoleSpecListHelper`) carries settings shared by
every hole — `LCS` (pattern X/Y in its XY plane, hole axis along its Z), `TopLevel` +
`TopLevelMode`, `BottomLevel` + `BottomLevelMode` (used when the mode is manual) — plus `Count`,
`Clear()` (keeps LCS/levels) and generators: `AddOne(holeLCS, diameter)` (own LCS for this entry),
`AddLinear(startX, startY, rows, cols, stepX, stepY, angle, diameter)` (snake order),
`AddCircular(centerX, centerY, count, radius, startAngle, angleStep, diameter)`,
`AddAngular(startX, startY, rows, cols, stepX, stepY, oddRowOffsetX, oddRowOffsetY, angle, diameter)`,
`AddConcentric(centerX, centerY, holesPerCircle, circles, startRadius, distance, startAngle, angleStep, diameter)`,
`AddParallelogram(startX, startY, rows, cols, stepX, stepY, angle1, angle2, stepMode, diameter)`.
Angles are in radians. `THolePatternParallelogramStepMode`: `hppsmAbsolute` = 0 (steps are total
spans), `hppsmIncrement` = 1 (steps are per-step increments).

```csharp
using var specsCom = holesCom.CreateHoleSpecList();
specsCom.SetLCS(lcs);
specsCom.SetTopLevelMode(THoleTopLevelMode.htlmManual);
specsCom.SetTopLevel(0);
specsCom.SetBottomLevelMode(THoleBottomLevelMode.hblmManual);
specsCom.SetBottomLevel(-20);
specsCom.AddCircular(0, 0, 6, 40, 0, Math.PI / 3, 8);
using var addedCom = holesCom.AddHolesBatch(specsCom);
```

### ICamApiModelFormerWithProbingItems — probing cycles and actions

Probing operations assign their job assignment through `ICamApiModelFormerWithProbingItems`
(cycles, movements, groups, cycle actions, template libraries). It is documented in
[probing.md](probing.md#icamapimodelformerwithprobingitems).

---

### Other ICamApiModelFormer variants

These are additional specialized mixins — each implemented by a subset of operation types.

| Interface | Narrowing | Methods (helper form) | Model item interface |
|---|---|---|---|
| `ICamApiModelFormerWithDriveFaces` | `AsWithDriveFaces()` | `AddDriveFacesSelected()` | `ICamApiDriveFaceModelItem` |
| `ICamApiModelFormerWithProjectCurves` | `AsInstanceOf<…>()` | `AddProjectCurvesSelected(stock, is5DCurve)` | `ICamApiProjectCurveModelItem` |
| `ICamApiModelFormerWithPocket` | `AsWithPocket()` | `AddPocketSelected()` · `AddPocketFromFeature(featureCom)` | `ICamApiPocketModelItem` |
| `ICamApiModelFormerWithTurnGeometry` | `AsWithTurnGeometry()` | `AddTurnSelected()` | `ICamApiTurnGeometryModelItem` (or `ICamApiTurnMachineModelItem` on a turn machine former) |
| `ICamApiModelFormerWithTurnMachineModel` | `AsInstanceOf<…>()` | `SetItemMode(mode)` — default zone mode of newly added items | `ICamApiTurnMachineModelItem` |
| `ICamApiModelFormerWithGeom25D` | `AsWithGeom25D()` | `AddSelected25D(addMode)` | `ICamApiGeom25DModelItem` |
| `ICamApiModelFormerWithSharpEdge` | `AsWithSharpEdge()` | `AddSharpEdgeSelected()` | (edge items) |
| `ICamApiModelFormerWithChamferFaces` | `AsWithChamferFaces()` | `AddChamferFacesSelected()` · `RecognizeChamfers()` | Face items that also answer to `ICamApiCurve5DModelItem` |
| `ICamApiModelFormerWithAreas` | `AsInstanceOf<…>()` | `AddAreasSelected(areaMode)` | `ICamApiAreaModelItem` |
| `ICamApiModelFormerWithReferenceToPrevious` | `AsWithReferenceToPrevious()` | `AddReference(refType)` · `AddEmptyWorkpiece()` | `ICamApiModelItemReference` · `ICamApiEmptyWorkpieceModelItem` |
| `ICamApiModelFormerWithLatheContouringItems` | `AsWithLatheContouringItems()` | `AddFacingItem()` · `AddTurningItem()` · `AddGroovingItem()` · `AddThreadingItem()` · `AddShapeThreadingItem()` | see [below](#lathe-contouring--grooving--threading-items) |

Notes from the IDL:

- **Pocket.** `AddPocketSelected` recognizes a pocket on every selected face; a selected group node
  stands for every face under it, so selecting the part node takes every pocket of the part.
  `AddPocketFromFeature` recognizes a pocket on each base face of a feature without touching the
  selection; pockets and features come from two independent recognizers, so feeding every feature
  does not necessarily reach every pocket.
- **Chamfering.** `RecognizeChamfers()` mirrors the "Recognize" button: it needs a conical tool on
  the operation (its radius is the upper size filter; without one nothing is detected), **clears
  the existing chamfer items** first, scans only the selected models when something is selected
  (otherwise the whole model), and is meaningful only for the Chamfering operation. On chamfer face
  items only `Stock` of `ICamApiCurve5DModelItem` is used; do not set `AlternateDirection` /
  `AlternateFrontSide`.
- **Reference to previous.** `TModelFormerRefToPrevType`: `mfrtWorkPiece` (workpiece of the
  previous operation), `mfrtMachiningResult` (its machining result), `mfrtPrevPart` (part stage of
  the previous operation — only on the Part former), `mfrtPrevRestrictions` (restrictions of the
  previous operation — restrictions former). `ICamApiModelItemReference`: `RefType()`, `Stock`.
  `AddEmptyWorkpiece()` adds a placeholder item without geometry (`ICamApiEmptyWorkpieceModelItem.Stock`).
- **Weld seams.** On 5D/6D welding operations the "WeldSeam" item is added through
  `AddSupportedItemsSelected`; the item answers to `ICamApiWeldSeamModelItem` (helper
  `itemCom.AsWeldSeamItem()`, null wrapper if not) and also to `ICamApiCurve5DModelItem` and
  `ICamApiProjectCurveModelItem`. It holds a per-item multipass override:
  `MultipassOverrideEnabled`, `PassesCount` (passes in the override list, whether or not the override is enabled), `GetPass(i)` → `(AxialOffset, SideOffset, LeanOffset)`
  (lean in degrees), `SetPass`, `AddPass`, `DeletePass`, `ClearPasses`.

Item members:

| Item interface (helper) | Members |
|---|---|
| `ICamApiDriveFaceModelItem` (`DriveFaceModelItemHelper`) | `AlternateFrontSide`, `AlternateStreamlines`, `StepAmount`, `StepMethod` (`TModelFormerParallelStepMethod`), `CurvesDistribution` (`TModelFormerCurveDistribution`), `Stock`, `FacesCount`, `Face[i]`, `DeleteFace(i)`, `AddFace(faceFullName)`, `Clear()`; `IgnoreHoles` is deprecated and has no effect |
| `ICamApiProjectCurveModelItem` (`ProjectCurveModelItemHelper`) | `ProjectMethod` (`TModelFormerProjectMethod`), `Is5dCurve`, `Compensated` |
| `ICamApiPocketModelItem` (`PocketModelItemHelper`) | `Stock`, `ContactMode` (`TModelFormerZoneContactMode`), `AlternateFrontSide` |
| `ICamApiTurnGeometryModelItem` (`TurnGeometryModelItemHelper`) | `Stock`, `Axis` (`TTurnGeometryAxis`), `ProfileModeName` (display only; writing has no persistent effect) |
| `ICamApiTurnMachineModelItem` (`TurnMachineModelItemHelper`) | `ItemMode` (`TModelFormerTurnMachineItemMode`) |
| `ICamApiGeom25DModelItem` (`Geom25DModelItemHelper`) | `Level`, `ALevel`, `Cover`, `Inside`, `Bound`, `ProfMode` (`TModelFormerGeom25DProfileMode`), `Chamfer`, `Stock`, `TopRounding`, `TopRadius`, `Angle` (degrees), `BottomRounding`, `BottomRadius` |
| `ICamApiAreaModelItem` (`AreaModelItemHelper`) | `Mode` (R, `TModelFormerAreaMode`), `Stock` |

Enumerations:
`TModelFormerParallelStepMethod` — `mfpsmNumber`, `mfpsmDistance`, `mfpsmScallop`.
`TModelFormerCurveDistribution` — `mfcdFromStartPoint`, `mfcdFromBoxCenter`, `mfcdFromBoxStart`, `mfcdFromBoxEnd`, `mfcdAuto`.
`TModelFormerProjectMethod` — `mfpmNearest`, `mfpmParallel`.
`TTurnGeometryAxis` — `tgaX`, `tgaY`, `tgaZ` (axes of the item CS), `tgaAuto` (the axis the machine turns the workpiece around; Z of the item when there is none).
`TModelFormerTurnMachineItemMode` — `mftmiAll`, `mftmiPoints`, `mftmiAxis`, `mftmiRadial`, `mftmiRect`, `mftmiElement`, `mftmiPlane`, `mftmiGroove`, `mftmiThreadProfile`.
`TModelFormer25DAddMode` — `mf25dInnerCover`, `mf25dInnerContour`, `mf25dOuterCover`, `mf25dOuterContour`.
`TModelFormerGeom25DProfileMode` — `mfg25dInnerCover`, `mfg25dOuterCover`, `mfg25dInnerHole`, `mfg25dOuterHole`, `mfg25dInnerCoverB`, `mfg25dOuterCoverB`, `mfg25dInnerHoleB`, `mfg25dOuterHoleB`.
`TModelFormerAreaMode` — `apmAddArea` (island), `apmSubArea` (lake), `apmXorArea` (area with inversion), `apmAddCurve` (ridge: all except the curve), `apmSubCurve` (ravine: the curve), `apmXorCurve` (curve with inversion).

### Lathe contouring / grooving / threading items

Turning operations (Facing, OD/ID Turning, OD/ID Finishing, Grooving, Threading, …) assign
their geometry through `ICamApiModelFormerWithLatheContouringItems` (library
`CAMAPI.ModelFormerLatheTypes`). Obtain it and add items with
`ModelFormerWithLatheContouringItemsHelper` (each `Add…Item` throws on `rsError`):

```csharp
using var mfCom = opCom.ModelFormerJobAssignment();
using var latheCom = mfCom.AsWithLatheContouringItems(); // throws if the op is not a turning type

using var facingCom  = latheCom.AddFacingItem();   // ICamApiLatheContourFacingModelItem (default cycle: Offset Roughing)
using var turningCom = latheCom.AddTurningItem();  // ICamApiCommonTurningModelItem (default cycle: Roughing Advanced)
using var grooveCom  = latheCom.AddGroovingItem(); // ICamApiCommonGroovingModelItem (default cycle: Slotting)
using var threadCom  = latheCom.AddThreadingItem(); // ICamApiCommonThreadingModelItem (default cycle: Expanded)
using var shapeCom   = latheCom.AddShapeThreadingItem(); // ICamApiCommonShapeThreadingModelItem (default cycle: Expanded)
```

Each item selects its **active cycle** and exposes the cycle's shared property tabs:

| Member | Description |
|---|---|
| `ActiveCycleType` (R) | Current cycle — a value of the item's cycle enum |
| `SetActiveCycle(type, out status)` | Switch the active cycle; it is rebuilt with default values. An unsupported value fills `status` with `rsError` |
| `ActiveCycle` (R) | The active cycle object as `IUnknown` — QI to the specific cycle interface |
| `Common` / `Leads` (R) | `ICamApiLatheCycleCommon` / `ICamApiLatheCycleLeads`, valid for any active cycle |
| `OverrideFeeds` (R) | `ICamApiLatheCycleOverrideFeeds` — on facing, turning and grooving items only |

| Item | Cycle enum → cycle interface (QI on `ActiveCycle`) |
|---|---|
| `ICamApiLatheContourFacingModelItem` | `lcctProfile` → `ICamApiLatheCycleProfile`, `lcctOffsetLegacy` → `ICamApiLatheCycleOffsetLegacy`, `lcctOffsetRoughing` (default) → `ICamApiLatheCycleOffsetRoughing` |
| `ICamApiCommonTurningModelItem` | the three above, plus `lcctRoughingAdvanced` (default) → `ICamApiLatheCycleRoughingAdvanced`, `lcctRoughing` → `ICamApiLatheCycleRoughing`, `lcctZigzag` → `ICamApiLatheCycleZigzag` |
| `ICamApiCommonGroovingModelItem` | `gcctProfile` → `ICamApiLatheCycleProfile`, `gcctSlotting` (default) / `gcctGrooving` → `ICamApiLatheCycleGroove` (+ `ICamApiLatheCycleGrooveBackOff` on `gcctGrooving` only), `gcctZigzag` → `ICamApiLatheCycleZigzag`; every grooving cycle also exposes `ICamApiLatheCycleZigzagToolpath` |
| `ICamApiCommonThreadingModelItem` | `tcct76`, `tcct92`, `tcctExpanded` (default) → `ICamApiLatheCycleThread` |
| `ICamApiCommonShapeThreadingModelItem` | `sctct92`, `sctctExpanded` (default) → `ICamApiLatheCycleShapeThread` |

Roughing and Roughing Advanced cycles additionally expose `ICamApiLatheCycleChipBreakingDwell` via
QI. `lcct4Axis` exists in the enum: only cycle selection and the shared tabs are available, and
`SetActiveCycle(lcct4Axis)` fails when the cycle is not allowed (typically without the 4-axis turn
licence module).

Helpers: `LatheContourFacingModelItemHelper` and `CommonTurningModelItemHelper` have
`SetActiveCycle(type)` (throws), `GetActiveCycleAs<T>()` (null wrapper when the active cycle does
not implement `T`), `GetCommon()`, `GetLeads()`, `GetOverrideFeeds()`, and on a model former
`FirstFacingItem()` / `LastFacingItem()`, `FirstTurningItem()` / `LastTurningItem()` (null wrapper
when none). `CommonGroovingModelItemHelper` has only `GetCommon()`, `GetLeads()`, `GetOverrideFeeds()`;
`CommonThreadingModelItemHelper` and `CommonShapeThreadingModelItemHelper` have only `GetCommon()`,
`GetLeads()`. On grooving, threading and shape-threading items switch the cycle with
`Invoke(i => i.SetActiveCycle(type, out status))` and take the cycle object the way
`GetActiveCycleAs<T>()` does, for example `threadCom.InvokeAndWrap(i => i.ActiveCycle as ICamApiLatheCycleThread)`
(null wrapper when the active cycle does not implement the interface).

```csharp
turningCom.SetActiveCycle(TLatheContourCycleType.lcctRoughing);
using var roughCom = turningCom.GetActiveCycleAs<ICamApiLatheCycleRoughing>();
roughCom.SetRoughStepIsDistance(2.0);                  // LatheCycleRoughingStepHelper
var (isDistance, step) = roughCom.GetRoughStepIsDistance();
```

**Cycle interfaces:**

| Interface | Members |
|---|---|
| `ICamApiLatheCycleProfile` | `LengthCorrector`, `ArcRollMode` |
| `ICamApiLatheCycleOffsetRoughing` | `RadialThickness`, `AxialThickness`, `PassCount`, `FinishPass`, `RoughStock`, `StartPoint`, `CheckWorkpiece` (`TLatheCheckWorkpiece`), `LengthCorrector`, `CompensationType`, `ArcRollMode` |
| `ICamApiLatheCycleOffsetLegacy` | Same as Offset Roughing without `CheckWorkpiece` |
| `ICamApiLatheCycleRoughingAdvanced` | `Direction`, `RoughStepType` + `GetRoughStepIsDistance` / `SetRoughStepIsDistance`, `GetRoughStepIsCount` / `SetRoughStepIsCount`, `UseOverlap`, `SafeDist`, `UseLeadsInPasses`, `FinishPass`, `RoughStock`, `StartPoint`, `ChipBreaking`, `CheckWorkpiece` (`TLatheRoughingCheckWorkpiece`), `LengthCorrector`, `CompensationType`, `ArcRollMode` |
| `ICamApiLatheCycleRoughing` | Same as Roughing Advanced without `UseLeadsInPasses` and `CheckWorkpiece` |
| `ICamApiLatheCycleZigzag` | `Passes`, `RoughStock`, `RoughStepType` (`TLatheGrooveStepType`) + `GetRoughStepIsDistance` / `SetRoughStepIsDistance`, `GetRoughStepIsPercent` / `SetRoughStepIsPercent`, `AdjustStepEnabled`, `AdjustStepType` + `GetAdjustStepIsDistance` / `SetAdjustStepIsDistance`, `GetAdjustStepIsPercent` / `SetAdjustStepIsPercent`, `FinishDirection`, `SafeDist`, `WidthCompensationType` (`lwctControl` is hidden in the UI but accepted), `LengthCorrector`, `ArcRollMode` |
| `ICamApiLatheCycleCommon` | `Inverted`, `MachiningSide`, `RoundingRadius`, `InterpolationTolerance`, `MachineUnderAxis`, `FinishPassStock`, tool-angle pairs `GetIsToolAngles<Mode>(out data, out status)` / `SetToolAngles<Mode>(data, out status)` with the record `TLatheToolAngles<Mode>`, `<Mode>` one of `Off`, `WithoutPlunge`, `Flat`, `Steeply`, `All`, `Absolute`, `Groove` (for example `GetIsToolAnglesFlat` / `SetToolAnglesFlat`) |
| `ICamApiLatheCycleLeads` | `Approach` (`TLatheApproach`), `Engage`, `Retract` (`TLatheLeadParameters`) |
| `ICamApiLatheCycleOverrideFeeds` | `IsOverride`; for each `<Feed>` of `CutFeed`, `EngageFeed`, `RetractFeed`, `FinishCutFeed`, `TraversalFeed`: `<Feed>Measurement` (`TLatheFeedRelativeMeasurement`), `Get<Feed>IsPerMinute` / `Set<Feed>IsPerMinute`, `Get<Feed>IsPerRevolution` / `Set<Feed>IsPerRevolution`, `Get<Feed>IsPercent` / `Set<Feed>IsPercent` (for example `GetCutFeedIsPerMinute`); `GetTraversalFeedIsRapid` / `SetTraversalFeedIsRapid` |
| `ICamApiLatheCycleChipBreakingDwell` | `DwellMode`, `GetDwellIsOff` / `SetDwellIsOff`, `GetDwellIsRevolution` / `SetDwellIsRevolution`, `GetDwellIsSecond` / `SetDwellIsSecond`. A cycle without a dwell node always reads `lcbdmOff` and ignores every `Set…` |
| `ICamApiLatheCycleZigzagToolpath` | `CannedCycle`, `SmartOverlap`, `MultilayerEnabled`, `MultilayerReturnType`, `MultilayerDepthType` + `GetMultilayerIsCount` / `SetMultilayerIsCount`, `GetMultilayerIsDepth` / `SetMultilayerIsDepth`, `ChipBreakingCondition`, `ChipBreakingRepetition` + `GetChipBreakingRepetitionIsCount` / `SetChipBreakingRepetitionIsCount`, `GetChipBreakingRepetitionIsDepth` / `SetChipBreakingRepetitionIsDepth`, `ChipBreakingReturn` + `GetChipBreakingReturnIsPercent` / `SetChipBreakingReturnIsPercent` (`int` value), `GetChipBreakingReturnIsDistance` / `SetChipBreakingReturnIsDistance`, `DelayEnabled`, `DelayDurationType` + `GetDelayIsSecond` / `SetDelayIsSecond`, `GetDelayIsRevolution` / `SetDelayIsRevolution` |
| `ICamApiLatheCycleGroove` | `Side`, `Passes`, `RoughDirection`, `MaxScallopType` + `GetMaxScallopIsDistance` / `SetMaxScallopIsDistance`, `GetMaxScallopIsPercent` / `SetMaxScallopIsPercent` (meaningful when `Passes` is not `lzpFinishOnly` and `RoughDirection` = `grdForward`), `RoughStepType` + `GetRoughStepIsDistance` / `SetRoughStepIsDistance`, `GetRoughStepIsPercent` / `SetRoughStepIsPercent`, `AdjustStepEnabled`, `AdjustStepType` + `GetAdjustStepIsDistance` / `SetAdjustStepIsDistance`, `GetAdjustStepIsPercent` / `SetAdjustStepIsPercent`, `RoughStock`, `FinishDirection`, `SafeDist`, `CheckWorkpiece` (`TLatheGrooveCheckWorkpiece`), `CompensOnCut`, `CompensOffCut` (`TLatheGrooveCompensCut`; visible only when `Passes` is not `lzpRoughOnly`) |
| `ICamApiLatheCycleGrooveBackOff` | `BackOffType` + `GetBackOffIsDistance` / `SetBackOffIsDistance`, `GetBackOffIsPercent` / `SetBackOffIsPercent` |
| `ICamApiLatheCycleThread` | `ClearanceStock`, `ThreadForm` (`TLatheThreadForm`), `ThreadSequence` (`TLatheThreadSequence`) |
| `ICamApiLatheCycleShapeThread` | `ClearanceStock`, `ThreadForm` (`TLatheShapeThreadForm`), `Roughing` (`TLatheShapeRoughing`), `Finishing` (`TLatheShapeFinishing`) — at least one of `Roughing.Enabled` / `Finishing.Enabled` must be `true` |

Tagged unions: setting a discriminator property (`RoughStepType`, `DwellMode`, `CutFeedMeasurement`
and the other `<Feed>Measurement`, `BackOffType`, …) resets its value to the default;
`Set<Name>Is<Variant>(value, out status)` (for example `SetRoughStepIsDistance`) switches the type
and stores the value at once; `Get<Name>Is<Variant>(out value, out status)` returns `true` with the
value when that variant is active. The cycle helpers (`LatheCycleRoughingStepHelper`, `LatheCycleZigzagGrooveStepHelper`,
`LatheCycleGrooveHelper`, `LatheCycleGrooveBackOffHelper`, `LatheCycleZigzagToolpathHelper`,
`LatheCycleChipBreakingDwellHelper`, `LatheCycleCommonToolAnglesHelper`,
`LatheCycleOverrideFeedsHelper`) return `(bool IsActive, … Value)` tuples from the getters — `Value`
is `double`, or `int` for the counts and `GetChipBreakingReturnIsPercent`; the tool angles return
`(bool IsActive, TLatheToolAngles<Mode> Data)`, and the variants without a value (`GetDwellIsOff`,
`GetTraversalFeedIsRapid`) a plain `bool` — and throw from the setters.

> **Grooving side.** On `gcctGrooving` / `gcctSlotting` cycles `ICamApiLatheCycleCommon.MachiningSide`
> does not apply: the getter always returns `lmsLeft` and the setter does nothing. Use
> `ICamApiLatheCycleGroove.Side`.

**Enumerations:**

- `TLatheContourCycleType`: `lcctProfile` · `lcctOffsetRoughing` · `lcctRoughingAdvanced` · `lcctRoughing` · `lcctZigzag` · `lcctOffsetLegacy` · `lcct4Axis`
- `TLatheGrooveCycleType`: `gcctProfile` · `gcctSlotting` · `gcctGrooving` · `gcctZigzag`
- `TLatheThreadCycleType`: `tcct76` · `tcct92` · `tcctExpanded`
- `TLatheShapeThreadCycleType`: `sctct92` · `sctctExpanded`
- `TLatheMachiningSide`: `lmsLeft` · `lmsRight`; `TLatheLengthCorrector`: `llcFirst` · `llcSecond`; `TLatheCompensationType`: `lctNone` · `lctComputer` · `lctMachine`
- `TLatheEngageRetractType`: `lertVector` ("At Angle") · `lertRadial` · `lertAxial` · `lertArc` · `lertHugeArc`
- `TLatheApproachMode`: `lamAuto` · `lamAxial` · `lamRadial` · `lamStraight`; `TLatheApproachFeed`: `lafRapidFeed` · `lafWorkFeed` · `lafEngageFeed` · `lafRetractFeed`
- `TLatheFeedRelativeMeasurement`: `lfrmPerMinute` · `lfrmPerRevolution` · `lfrmPercentage` · `lfrmRapid` (traversal feed only)
- `TLatheRoughDirection`: `lrdAxial` · `lrdRadial`; `TLatheRoughStepValueType`: `lrsvtDistance` · `lrsvtCount`
- `TLatheZigzagPasses`: `lzpRoughAndFinish` · `lzpRoughOnly` · `lzpFinishOnly`; `TLatheFinishDirection`: `lfdToCenter` · `lfdForward` · `lfdBackward`
- `TLatheWidthCompensationType`: `lwctComputer` · `lwctOff` · `lwctControl`; `TLatheChipBreakingDwellMode`: `lcbdmOff` · `lcbdmRevolution` · `lcbdmSecond`
- `TLatheZigzagCannedCycle`: `lzccNoUse` · `lzccJoinAll` · `lzccFirstSeparate` · `lzccEverySeparate`; `TLatheZigzagSmartOverlap`: `lzsoOn` · `lzsoOff` · `lzsoAuto`
- `TLatheZigzagMultilayerReturnType`: `lzmrtAbsolute` · `lzmrtIncremental`; `TLatheZigzagMultilayerDepthType`: `lzmdtCount` · `lzmdtDepth`
- `TLatheZigzagChipBreakingCondition`: `lzcbcOff` · `lzcbcFirst` · `lzcbcEvery`; `TLatheZigzagChipBreakingRepetition`: `lzcbrCount` · `lzcbrDepth`; `TLatheZigzagChipBreakingReturn`: `lzcbrnPercent` · `lzcbrnDistance`; `TLatheZigzagDelayDuration`: `lzddSecond` · `lzddRevolution`
- `TLatheGrooveSide`: `gsFirstToolTip` · `gsSecondToolTip` · `gsBothToolTip`; `TLatheGrooveRoughDirection`: `grdFromCenter` · `grdForward`; `TLatheGrooveFinishDirection`: `gfdToCenter` · `gfdForward` · `gfdBackward`; `TLatheGrooveStepType`: `gstDistance` · `gstPercent`; `TLatheGrooveBackOffType`: `gbotDistance` · `gbotPercent`
- `TLatheThreadLeadType`: `ttltDistance` · `ttltTreadsPerUnit`; `TLatheChamferMode`: `lcmAuto` · `lcmDistance` · `lcmPercent`
- `TLatheThreadSequenceType`: `ttseqRadial` · `ttseqFlank` · `ttseqModifiedFlank` · `ttseqAlternateFlank`; `TLatheThreadDepthMode`: `ttdmEqualArea` · `ttdmEqualDepth`; `TLatheThreadBaseDepth`: `ttbdFirstCut` · `ttbdCount`
- `TLatheShapeRoughDirection`: `tsrdBidirectional` · `tsrdAlternate` · `tsrdForward` · `tsrdBackward`; `TLatheShapeFinishDirection`: `tsfdForward` · `tsfdBackward` · `tsfdBidirectional`; `TLatheShapeMultilayerDirection`: `tsmdOff` · `tsmdMonodirectional` · `tsmdZigzag`; `TLatheShapeMultilayerDepthType`: `tsmtCount` · `tsmtDepth`

**Records:** `TLatheStockAllowance` (`RadialValue`, `AxialValue`, `ProfileValue`),
`TLatheLeadParameters` (`LeadType`, `Angle`, `Length`), `TLatheApproach` (`Mode`, `Feed`),
`TLatheStartPoint` (`RadialIncrement`, `AxialIncrement`), `TLatheCheckWorkpiece` (`Enabled`,
`SafeDist`, `StartEntryAmount`, `StopEntryAmount`, `IgnoreGaps`, `SwitchToRapidDist`),
`TLatheRoughingCheckWorkpiece` (`Enabled`, `IgnoreGaps`), `TLatheRoughStep` (`ValueType`,
`DistanceValue`, `CountValue`), `TLatheChipBreaking` (`Enabled`, `Length`),
`TLatheGrooveCheckWorkpiece` (`Enabled`, `StartEntryAmount`), `TLatheGrooveCompensCut` (`Enabled`,
`Length`), tool-angle records `TLatheToolAnglesOff` / `TLatheToolAnglesWithoutPlunge` / `TLatheToolAnglesGroove` (`Reserved`),
`TLatheToolAnglesFlat` (`BackClearanceAngle`), `TLatheToolAnglesSteeply` (`FrontClearanceAngle`),
`TLatheToolAnglesAll` (`BackClearanceAngle`, `FrontClearanceAngle`), `TLatheToolAnglesAbsolute`
(`RestrictAngle1`, `RestrictAngle2`), `TLatheThreadLead` (`LeadType`, `DistanceValue`,
`TreadsPerUnitValue`), `TLatheThreadChamfer` (`Mode`, `DistanceValue`, `PercentValue`, `Angle`),
`TLatheThreadForm` (`Lead`, `ThreadDepth`, `ThreadAngle`, `InclinationAngle`, `Chamfer`,
`StartCount`, `StartAngle`), `TLatheThreadSequence` (`SequenceType`, `AngleValue`, `DepthMode`,
`BaseDepth`, `FirstCutValue`, `CountValue`, `MinDepth`, `FinishCutCount`, `LastCutValue`),
`TLatheShapeThreadForm` (`Lead`, `Chamfer`, `StartCount`, `StartAngle`), `TLatheShapeThreadStock`
(`RadialValue` = bottom stock, `AxialValue` = side stock), `TLatheShapeMultilayer`
(`LayerMachiningDirection`, `DepthType`, `CountValue`, `DepthValue`), `TLatheShapeRoughing`
(`Enabled`, `Stock`, `Direction`, `Step`, `Multilayer`), `TLatheShapeFinishing` (`Enabled`, `Step`,
`Direction`).

Threading notes from the IDL: the default `ThreadSequence.SequenceType` is `ttseqFlank` on `tcct76`,
`ttseqAlternateFlank` on `tcctExpanded` and `ttseqRadial` on `tcct92`; on `tcct92` (single pass) the
sequence parameters stay readable and writable but do not affect the tool motion. In
`TLatheThreadChamfer` the `Mode` tells which value is used (`lcmDistance` → `DistanceValue`,
`lcmPercent` → `PercentValue`, `lcmAuto` → neither; `Angle` only when `Mode` is not `lcmAuto`); in
`TLatheShapeMultilayer` `DepthType` does (`tsmtCount` → `CountValue`, `tsmtDepth` → `DepthValue`).

### Primitive model formers (boxes, cylinders, casting)

Workpiece primitives are parametric items: adding them needs no geometry selection. Each `Add…`
returns the new item; the helper forms throw when the call reports `rsError`. Narrow the
workpiece former with `AsWithBoxPrimitives()` / `AsWithCylinderPrimitives()` /
`AsWithCastingPrimitive()` (these throw when the former does not implement the mixin) or test with
`AsInstanceOf<…>()` first.

#### ICamApiModelFormerWithBoxPrimitives

Helper `ModelFormerWithBoxPrimitivesHelper`. Every method returns `ICamApiBoxPrimitiveModelItem`.

| Method (helper form) | Box |
|---|---|
| `AddBoxAroundPart()` | Around the part |
| `AddBoxAroundJobAssignment()` | Around the job assignment |
| `AddBoxAroundGeomModel()` | Around the selected geometry model |
| `AddBox()` | Deprecated — use `AddBoxAroundGeomModel` |
| `AddBoxAround(method, xMinStock, xMaxStock, yMinStock, yMaxStock, zMinStock, zMaxStock)` | Around the part / job assignment / selected geometry (`method` = `mfdmAroundPart`, `mfdmAroundJobAssignment`, `mfdmAroundGeomModel`) with these stocks; calculated once with these values. Any other `method` is an error |
| `AddBoxFromCenterPoint(centr, dX, dY, dZ)` | From a center point and sizes |
| `AddBoxFromBottomSouthwestPoint(corner, dX, dY, dZ)` | From the bottom south-west corner and sizes |
| `AddBoxFromTwoPoints(p1, p2)` | From two points |

`TModelFormerDefinitionMethod`: `mfdmAroundPart`, `mfdmAroundGeomModel`, `mfdmAroundJobAssignment`,
`mfdmFromCenterPoint`, `mfdmFromBottomSouthwestPoint`, `mfdmFromTwoPoints`.

#### ICamApiModelFormerWithCylinderPrimitives

Helper `ModelFormerWithCylinderPrimitivesHelper`. Every `Add…` returns `ICamApiCylinderPrimitiveModelItem`.

| Method (helper form) | Cylinder |
|---|---|
| `AddCylinderAroundPart()` / `AddCylinderAroundJobAssignment()` / `AddCylinderAroundGeomModel()` | Around the part / job assignment / selected geometry |
| `AddCylinderFromCenterPoint(axis, center, hMin, hMax, radius)` | From a center point |
| `AddTubeAroundPart()` / `AddTubeAroundJobAssignment()` / `AddTubeAroundGeomModel()` | Tube around the part / job assignment / selected geometry |
| `AddTubeFromCenterPoint(axis, center, hMin, hMax, radius, holeRadius)` | Tube from a center point |
| `AddCylinderAround(method, axis, centerIsCenterOfBox, isCircumscribedAroundBox, radStock, hMinStock, hMaxStock)` | Around part / job assignment / selected geometry with this axis, center flag, circumscription flag and stocks; calculated once with these values. Any other `method` is an error |
| `AddTubeAround(method, axis, centerIsCenterOfBox, isCircumscribedAroundBox, radStock, hMinStock, hMaxStock, holeRadStock)` | Same, as a tube, with the hole stock |
| `GetDefaultAxis()` → `TCylinderAxisType?` · `TryGetDefaultAxis(out axis, out status)` | Axis to offer for a new cylinder or tube: the axis of the global geometry CS the machine turns the workpiece around, so that a lathe operation takes the body as it is. None when the machine does not turn, or turns around no axis of this CS. The add-around methods without an axis take this axis, or X when there is none |

`TCylinderAxisType`: `caXAxis`, `caYAxis`, `caZAxis`.

#### ICamApiModelFormerWithCastingPrimitive

`AddCasting()` (helper `ModelFormerWithCastingPrimitiveHelper`) adds an
`ICamApiCastingPrimitiveModelItem` — the part geometry with a uniform stock offset (`GetStock()` /
`SetStock()` on `CastingPrimitiveModelItem`).

```csharp
using var wpMfCom = opCom.ModelFormerWorkpiece();
using var castingMfCom = wpMfCom.AsInstanceOf<ICamApiModelFormerWithCastingPrimitive>();
if (castingMfCom != null)
{
    using var castingCom = castingMfCom.AddCasting();
    castingCom.SetStock(1.0);
}
```

**Reference example:** [`FullWorkflow/PartCalibrationWorkflowNet/project/main/Service/ProjectSetupService.cs`](../../FullWorkflow/PartCalibrationWorkflowNet/project/main/Service/ProjectSetupService.cs) (`EnsureWorkpieceCasting`)

#### Primitive item interfaces

| Interface | Helper class | Members (helper form) |
|---|---|---|
| `ICamApiBoxPrimitiveModelItem` | `BoxPrimitiveModelItem` | `GetXMinStock()` / `SetXMinStock(v)`, same for `XMax`, `YMin`, `YMax`, `ZMin`, `ZMax`; `GetLCS()` (current LCS matrix); `GetLcsName()` (active CS from the project CS list); `SetLcsCustom(matrix)`; `SetLcsName(name)`. `Stock` is deprecated: not supported for boxes, setting it does nothing |
| `ICamApiSimpleBoxPrimitiveModelItem` | `SimpleBoxPrimitiveModelItem` | `GetCreationMethod()` / `SetCreationMethod(m)`, `GetStartPoint()` / `SetStartPoint(p)`, `GetSecondPoint()` / `SetSecondPoint(p)`, `GetDimensions()` / `SetDimensions(p)`, `SetAsCenterPoint(centr, dX, dY, dZ)`, `SetAsCornerPoint(corner, dX, dY, dZ)`, `SetAsTwoPoints(p1, p2)`. Reach it with `boxCom.AsSimpleBoxPrimitive()` (throws if the box does not implement it) |
| `ICamApiBoxLinkPrimitiveModelItem` | — | No members |
| `ICamApiGeomModelBoxPrimitiveModelItem` | `GeomModelBoxPrimitiveModelItem` (empty) | No members |
| `ICamApiCylinderPrimitiveModelItem` | `CylinderPrimitiveModelItemHelper` | `GetRadius()` (read-only), `GetAxis()` / `SetAxis(a)`, `GetHMinStock()` / `SetHMinStock(v)`, `GetHMaxStock()` / `SetHMaxStock(v)`, `GetRadStock()` / `SetRadStock(v)`, `GetCenterIsCenterOfBox()` / `SetCenterIsCenterOfBox(b)`, `GetIsCircumscribedAroundBox()` / `SetIsCircumscribedAroundBox(b)`, `GetLCS()`, `GetLcsName()`, `SetLcsCustom(m)`, `SetLcsName(name)`; `AsSimpleCylinderPrimitive()`, `AsHoleCylinderPrimitive()` (both throw if not implemented); hole shortcuts `GetWithHole()` / `SetWithHole()`, `GetHoleRadius()`, `GetHoleRadStock()` / `SetHoleRadStock()` (they cast to the hole interface and throw if it is missing) |
| `ICamApiSimpleCylinderPrimitiveModelItem` | `SimpleCylinderPrimitiveModelItem` | Cylinder from a center point: `GetCenterPoint()` / `SetCenterPoint(p)`, `GetRadius()` / `SetRadius(v)`, `GetHMin()` / `SetHMin(v)`, `GetHMax()` / `SetHMax(v)` |
| `ICamApiHoleCylinderPrimitiveModelItem` | `HoleCylinderPrimitiveModelItemHelper` | `GetWithHole()` / `SetWithHole(b)`, `GetHoleRadius()`, `GetHoleRadStock()` / `SetHoleRadStock(v)`. `SetHoleRadius` is obsolete: the hole radius is computed from geometry and setting it does nothing |
| `ICamApiCastingPrimitiveModelItem` | `CastingPrimitiveModelItem` | `GetStock()` / `SetStock(v)` |

`IsCircumscribedAroundBox` is the "described above box" flag the workpiece window sets when it
creates a cylinder around geometry or around the part; it is kept with the item and does not change
the cylinder geometry. It is always `false` for a cylinder from a center point, and writing it is
ignored there.

#### Reading a primitive back after the user edited it

The user can change a primitive in the workpiece window at any time; the item keeps the current
values. Find the item in the operation's `ModelFormerWorkpiece`, narrow it, and read:

```csharp
using var technologistCom = projectCom.Technologist();
using var opCom = technologistCom.CurrentOperation();
using var wpCom = opCom.ModelFormerWorkpiece();

foreach (var itemCom in wpCom.EnumerateItems())   // each item wrapper is disposed by the enumerator
{
    using var boxCom = itemCom.AsInstanceOf<ICamApiBoxPrimitiveModelItem>();
    if (boxCom != null)
    {
        ReadBox(boxCom);
        continue;
    }

    using var cylCom = itemCom.AsInstanceOf<ICamApiCylinderPrimitiveModelItem>();
    if (cylCom != null)
        ReadCylinder(cylCom);
}
```

**Box.** A box around the part, job assignment or geometry is defined by its stocks; a box set by
points answers to `ICamApiSimpleBoxPrimitiveModelItem`:

```csharp
static void ReadBox(ComWrapper<ICamApiBoxPrimitiveModelItem> boxCom)
{
    TST3DMatrix lcs = boxCom.GetLCS();            // coordinate system of the box
    string lcsName = boxCom.GetLcsName();

    using var simpleCom = boxCom.AsInstanceOf<ICamApiSimpleBoxPrimitiveModelItem>();
    if (simpleCom == null)
    {
        // box around part / job assignment / geometry: read its stocks
        double xMin = boxCom.GetXMinStock(), xMax = boxCom.GetXMaxStock();
        double yMin = boxCom.GetYMinStock(), yMax = boxCom.GetYMaxStock();
        double zMin = boxCom.GetZMinStock(), zMax = boxCom.GetZMaxStock();
        return;
    }

    TSimpleBoxPrimitiveCreationMethod method = simpleCom.GetCreationMethod();
    TST3DPoint maxCorner = simpleCom.GetSecondPoint();    // the maximal corner for every method
    TST3DPoint size;
    if (method == TSimpleBoxPrimitiveCreationMethod.sbpcmFromFromTwoPoints)
    {
        TST3DPoint p1 = simpleCom.GetStartPoint();
        size = new TST3DPoint { X = maxCorner.X - p1.X, Y = maxCorner.Y - p1.Y, Z = maxCorner.Z - p1.Z };
    }
    else
    {
        size = simpleCom.GetDimensions();                  // X, Y, Z sizes
    }
}
```

| `CreationMethod` | Set by | `StartPoint` | `SecondPoint` | `Dimensions` |
|---|---|---|---|---|
| `sbpcmFromCenterPoint` | `AddBoxFromCenterPoint(centr, dX, dY, dZ)` / `SetAsCenterPoint(…)` | `centr` | The maximal corner, `centr` + `Dimensions` / 2 | (`dX`, `dY`, `dZ`) |
| `sbpcmFromBottomSouthwestPoint` | `AddBoxFromBottomSouthwestPoint(corner, dX, dY, dZ)` / `SetAsCornerPoint(…)` | `corner`, the minimal corner | The maximal corner, `corner` + `Dimensions` | (`dX`, `dY`, `dZ`) |
| `sbpcmFromFromTwoPoints` | `AddBoxFromTwoPoints(p1, p2)` / `SetAsTwoPoints(…)` | `p1` | `p2` | `p2` again, not the size: take the size as `SecondPoint` − `StartPoint` |

The points and sizes are in the box's coordinate system (`GetLCS()`) and leave out the stocks:
`XMinStock` … `ZMaxStock` widen the box on each side. They follow edits the user makes in the item
properties window, so read them anew instead of keeping the values the box was created with. The
bounding box of the model former (below) already includes the stocks.

**Cylinder.** A cylinder from a center point answers to `ICamApiSimpleCylinderPrimitiveModelItem`;
a cylinder around the part, job assignment or geometry is defined by its stocks. `Axis` and the
coordinate system are on `ICamApiCylinderPrimitiveModelItem`:

```csharp
static void ReadCylinder(ComWrapper<ICamApiCylinderPrimitiveModelItem> cylCom)
{
    TCylinderAxisType axis = cylCom.GetAxis();     // caXAxis / caYAxis / caZAxis
    TST3DMatrix lcs = cylCom.GetLCS();
    double radius = cylCom.GetRadius();            // read-only on this interface

    using var simpleCom = cylCom.AsInstanceOf<ICamApiSimpleCylinderPrimitiveModelItem>();
    if (simpleCom != null)
    {
        TST3DPoint center = simpleCom.GetCenterPoint();
        double r = simpleCom.GetRadius();
        double hMin = simpleCom.GetHMin();
        double hMax = simpleCom.GetHMax();
    }
    else
    {
        double radStock = cylCom.GetRadStock();
        double hMinStock = cylCom.GetHMinStock();
        double hMaxStock = cylCom.GetHMaxStock();
    }

    using var holeCom = cylCom.AsInstanceOf<ICamApiHoleCylinderPrimitiveModelItem>();
    if (holeCom != null && holeCom.GetWithHole())
    {
        double holeRadius = holeCom.GetHoleRadius();
    }
}
```

**Two points of a box or cylinder.** `ICamApiTwoPointsModelItem` (helper `itemCom.AsTwoPoints()` on
an `ICamApiModelItem` wrapper; null wrapper for other items) holds the two points the item
properties window moves in the 3D view:

| Member (helper) | Box | Cylinder |
|---|---|---|
| `GetFirstPoint()` / `SetFirstPoint(p)` | The minimal corner; its center when the box is set from the center point | The point of the axis at the lower end |
| `GetSecondPoint()` / `SetSecondPoint(p)` | The maximal corner | The point of the side at the upper end |
| `GetLCS()` | The coordinate system the points are in: the item's own (`ICamApiLcsModelItem.LCS`), or the model former's when the item has none |

Writing a point changes the stocks of a box or cylinder around the part or geometry, and the
points, dimensions, height and radius of one set by points. The item takes from a written point
only what it can change (a cylinder around the part takes only the position along the axis from
`FirstPoint`) — read the point back after writing it.

```csharp
using var twoCom = itemCom.AsTwoPoints();         // shares itemCom's RCW: use it while itemCom lives
if (!twoCom.IsNull)
{
    TST3DMatrix cs = twoCom.GetLCS();
    TST3DPoint p1 = twoCom.GetFirstPoint();
    TST3DPoint p2 = twoCom.GetSecondPoint();
}
```

**Coordinate system of an item.** `ICamApiLcsModelItem` (helper `itemCom.AsLcs()`, null wrapper
for items without their own CS — boxes, cylinders, turn workpiece and other items with the CS
choice in the item properties have one): `GetLCS()` (current CS in global coordinates),
`GetLcsName()` (a name from the project CS list, `"WConnectorCS"` for the workpiece connector,
`"GlobalGeomCS"` for the global geometry CS, or `"Custom"`), `SetLcsCustom(matrix)`,
`SetLcsName(name)`.

#### Box of the whole workpiece

For any workpiece — primitives, casting, solids, meshes, references — ask the model former for its
bounding box. `GetBoundingBox(lcs)` returns a `TST3DBox` (`Min`, `Max`) of all items in the
coordinate system `lcs`:

```csharp
var identity = new TST3DMatrix
{
    vX = new TST3DPoint { X = 1 },
    vY = new TST3DPoint { Y = 1 },
    vZ = new TST3DPoint { Z = 1 },
    D = 1
};

using var wpCom = opCom.ModelFormerWorkpiece();
TST3DBox box = wpCom.GetBoundingBox(identity);
double sizeX = box.Max.X - box.Min.X;
```

> **Edits made through the API show in the box only after `EndEdit(true)`.** Change item properties
> inside an edit session of their model former: without `EndEdit(true)` neither the model former nor
> the operations learn about the change, and `GetBoundingBox` may keep the old box.

```csharp
using var wpCom = opCom.ModelFormerWorkpiece();
wpCom.BeginEdit();                      // throws when a session is already open
try
{
    boxCom.SetXMaxStock(5);
    wpCom.EndEdit(true);                // keep: marks the former changed, GetBoundingBox gives the new box
}
catch
{
    if (wpCom.IsEdited())
        wpCom.EndEdit(false);           // roll back; take the items from the former again afterwards
    throw;
}
```

`TryBeginEdit(out status)` / `TryEndEdit(applyChanges, out status)` return `false` with the reason
instead of throwing. Rolling back may create the items anew, so take them from the model former
again after `EndEdit(false)`. Do not leave a session open: the built-in item window of ENCY rolls
back a session left open before it opens its own.

#### Finding the items of a model former later

| Way (helper on `ComWrapper<ICamApiModelFormer>`) | Description |
|---|---|
| `Count()` / `Item(index)` | Items by index. `LowItemIndex()` is usually 0 but can be −1 when the list has a default item; `TopItemIndex()` = `Count - 1` |
| `EnumerateItems()` | All items as `ComWrapper<ICamApiModelItem>`, each disposed when the loop moves on |
| `Items<T>()` | Items that implement `T`, as `ComWrapper<T>`; dispose each one |
| `EnumerateSelected<T>()` | Selected items of type `T` — the selection the job assignment tree shows and the item properties window edits |
| `FindItem(itemID)` | By the item's string `ID` (`ICamApiModelItem.ID`) |
| `FindByFullName(fullName)` | By `Caption` — for items created from geometry, the full geometry path |

Narrow a found `ICamApiModelItem` with `AsInstanceOf<ICamApiBoxPrimitiveModelItem>()`,
`AsInstanceOf<ICamApiCylinderPrimitiveModelItem>()` and so on; there is no `As…` helper from
`ICamApiModelItem` to the primitive interfaces.

#### Other workpiece items

| Mixin (narrowing) | Method (helper form) | Item interface (helper) |
|---|---|---|
| `ICamApiModelFormerWithTurnWorkpiece` (`AsWithTurnWorkpiece()`) | `AddTurnWorkpiece(axis, centerIsCenterOfBox)` — a solid of revolution from the part envelope | `ICamApiTurnWorkpieceModelItem` (`TurnWorkpieceModelItem`): `Axis`, `CenterIsCenterOfBox`, `Stock` |
| `ICamApiModelFormerWithPolygonalPrism` (`AsWithPolygonalPrism()`) | `AddPolygonalPrism(axis, center, hMin, hMax, inscribedR, sideFacetCount)` — regular polygon cross-section (hexagonal bar) | `ICamApiPolygonalPrismModelItem` (`PolygonalPrismModelItem`): `Axis`, `Center`, `HMin`, `HMax`, `InscribedR`, `SideFacetCount` (min 3, default 6), `Angle` (read; degrees, set by `SetAngle`), `Stock` |
| `ICamApiModelFormerWithSolid` (`AsWithSolid()`) | `AddSolidSelected(sewTolerance = 0.1, stock = 0, bottomLevel = 0, useBottomLevel = false)` — the workpiece "Faces" button: sews the selected faces/meshes into one solid; throws on NaN/Infinity or a bottom level out of the selection Z range (`TryAddSolidSelected` returns the status) | `ICamApiSolidModelItem` (`SolidModelItemHelper`): `GetStock`/`SetStock`, `GetSewTolerance`/`SetSewTolerance` (> 0), `GetBottomLevel`/`SetBottomLevel`, `GetUseBottomLevel`/`SetUseBottomLevel` |
| `ICamApiModelFormerWithPrism` (`AsWithPrism()`) | `AddPrismSelected(topLevel, bottomLevel, stock, throughHoles, axisIndex)` — the workpiece "Extrude" button: one prism per selected 2D contour; `throughHoles` = through-hole contours are cut through the prism body; empty list when nothing was selected or all were duplicates. The helper names the 4th parameter `useCustomBottomLevel`: pass it by position | `ICamApiPrismModelItem` (`PrismModelItemHelper`): `GetTopLevel`/`SetTopLevel`, `GetBottomLevel`/`SetBottomLevel`, `GetStock`/`SetStock`, `GetAxisIndex`/`SetAxisIndex` |
| `ICamApiModelFormerWithSimulationResult` (`AsWithSimulationResult()`) | `AddSimulationResult(fileName, out load)` — a simulation result saved to a `.camsr` file as an item named after the file; `TryAddSimulationResult` returns the status | `ICamApiModelItem` |

`axisIndex` of a prism: 0 = tool axis, 1 = contour plane, 2 = X, 3 = Y, 4 = Z, 5 = custom vector.
`ICamApiModelFormerWithSimulationResult` is answered by every model former, but takes a result only
on the workpiece of a non-turning operation that is not read-only; otherwise, and when the file
does not exist, the call fails and nothing is added. `TModelFormerSimulationResultLoad`:
`mfsrAdded` = 0, `mfsrInvalidFile` = 1 (empty or not a simulation result), `mfsrUnitsMismatch` = 2
(other units than the project), `mfsrNewerVersion` = 3 (saved by a newer version); the returned
item is null unless `mfsrAdded`.

### Generic model items

Item interfaces that are queried from `ICamApiModelItem`; each has a helper with extension methods
(call them on the `ComWrapper` directly):

| Model item interface | Helper | Members |
|---|---|---|
| `ICamApiFaceModelItem` | `FaceModelItemHelper` | `AddFaces(faceList)`, `Stock` |
| `ICamApiFacesArrayModelItem` / `ICamApiMeshesArrayModelItem` | `FacesArrayModelItemHelper` / `MeshesArrayModelItemHelper` | `GetFaceList(lcs)`, `SupportedFaceTypes` (`TModelFaceTypeSet`) |
| `ICamApiCurveModelItem` | `CurveModelItemHelper` | `Curve`, `GetCurve(lcs)`, `SupportedCurveTypes` (`TModelCurveTypeSet`) |
| `ICamApiCurvesArrayModelItem` | `CurvesArrayModelItemHelper` | `GetCurveList(lcs)`, `SupportedCurveTypes` |
| `ICamApiPointModelItem` / `ICamApiLineModelItem` / `ICamApiCoordinateItem` | `PointModelItemHelper` / `LineModelItemHelper` / `CoordinateItemHelper` | `Point` / `P1`, `P2` / `Axis` (`TST5DPoint`), `Coordinate` |
| `ICamApiGeometryNodeBasedModelItem` | `GeometryNodeBasedModelItemHelper` | `GeometryNodeFullName`, `GeometryEntity` (helper `GeometryEntity()`), `GeometryNodeDisplayPath` (path made of the names the geometry tree shows; helper `GetGeometryNodeDisplayPath()`) |
| `ICamApiGeometryGroupModelItem` | `GeometryGroupModelItemHelper` (`AsGeometryGroup()`) | An item that takes several geometry objects, one sub-item each (box around geometry, faces, curves, …): `SubItemCount`, `GetSubItem(i)` (answers to `ICamApiGeometryNodeBasedModelItem`), `RemoveSubItem(i)` (as the Delete button of the item window; the item is recalculated, references to the removed sub-item become invalid and later indexes shift down); helpers `GetSubItemCount()`, `GetSubItem(i)`, `GetSubItems()`, `RemoveSubItem(i)`. `ICamApiModelItem.Clear` removes all sub-items |
| `ICamApiLinkModelItem` | `LinkModelItemHelper` | `IsSimpleLink`, `LinkModelFormer` |
| `ICamApiLcsModelItem` / `ICamApiTwoPointsModelItem` | `LcsModelItemHelper` / `TwoPointsModelItemHelper` | See [primitives](#reading-a-primitive-back-after-the-user-edited-it) |
| `ICamApiModelItemReference` / `ICamApiEmptyWorkpieceModelItem` | `ModelItemReferenceHelper` / `EmptyWorkpieceModelItemHelper` | `RefType()`, `Stock` / `Stock` |

`ICamApiModelItem` itself (helper `ModelItemHelper`): `IsVisible`, `IsRemovable`, `IsEmpty`,
`Caption`, `ID`, `ItemType`, `ItemGUID`, `Clear()`, `XmlID`, `ClassName`, `Role`, `IsSelected`
(writing selects or deselects the item in its model former; fails for an item that is in no model
former's list), `ExtensionId` (id of the `model_former_items` extension that added the item — its
`OnEdit` is asked first when the user opens the item properties; saved with the project and kept
by a copy of the item), `DisplayCaption` (read-only, helper `DisplayCaption()`: the text the job
assignment tree shows for the item — for an item made from one geometry node it is built from the
names the geometry tree shows (`ICAMAPIGeometryTreeNode.DisplayName`), a group item of several
geometry nodes shows its own `Caption`; only the main thread builds it, so read from another thread
before that it is the `Caption` path or the text in the language before the last switch).

### Identifying an existing item — Role and Caption

`ICamApiModelItem` carries three different "what is this" fields, and picking the wrong one is
the usual cause of a rebind/replace workflow failing:

| Property | Granularity | Use it for |
|---|---|---|
| `ItemType` | Coarse geometric shape (`TModelItemType`) | Broad shape checks |
| `ItemGUID` / `ClassName` | Per-class type identity | Exact implementation class |
| `Role` | Flat job-assignment classification (`TModelItemRole`) | **Which `Add…Selected` produced this item** |

`Role` is the one to switch on when you walk an existing job assignment and need to recreate
or rebind items:

| Value | Produced by |
|---|---|
| `amirNone` | Not classified |
| `amirHole` | `AddHolesSelected` |
| `amirCurve2D` | `AddCurves2DSelected` |
| `amirCurve5D` | `AddCurves5DSelected` |
| `amirLevel` | `AddLevelSelected` — use `ICamApiLevelModelItem.LevelType` to tell Top from Bottom |
| `amirPocket` | `AddPocketSelected` |
| `amirDriveFace` | `AddDriveFacesSelected` |
| `amirJobZone` | `AddJobZoneSelected` |
| `amirRestrictedZone` | `AddRestrictedZoneSelected` |
| `amirFace` | `AddFacesSelected` |
| `amirProjectCurve` | `AddProjectCurvesSelected` |
| `amirGeom25D` | `AddSelected25D` |
| `amirArea` | `AddAreasSelected` |
| `amirLinkToPreviousOperation` | Reference to the previous operation |

**`Caption` is a full hierarchical geometry path** for items created from geometry (curves,
faces, holes, …) — e.g. `"Part\Part1.igs\Face6"`. It is exactly the string
`ICAMAPIGeometryModel.FindByFullName` accepts, and the field `ICamApiModelFormer.FindByFullName`
matches against — so it round-trips between the geometry tree and the job assignment. Setting
`Caption` of such an item rebinds it to the node at the new path. The text the user sees is
`DisplayCaption`, not `Caption`.

```csharp
using var geomModelCom = projectCom.CAMAPIGeomModel();
for (int i = 0; i < mfCom.Count(); i++)
{
    using var itemCom = mfCom.Item(i);
    if (itemCom.Role() == TModelItemRole.amirFace)
    {
        string geomPath = itemCom.Caption();          // "Part\Part1.igs\Face6"
        using var nodeCom = geomModelCom.FindByFullName(geomPath);
    }
}
```

`ICamApiLevelModelItem` additionally exposes read-only `LevelType`
(`TModelFormerLevelType`) alongside its `Stock`.

### ICamApiModelFormerWithJobMode — swarf drive mode

Mixin of the swarf operation only, obtained by `QueryInterface`; it exposes the UI's
**"Drive mode"** toggle and persists as the operation's `JobMode` XML field.

| `TModelFormerJobMode` | Meaning |
|---|---|
| `mfjmNone` | Not applicable to this operation |
| `mfjmByBottomEdge` | Drive by the bottom edge (single guide curve) |
| `mfjmByTwoCurves` | Drive between two curves (First curve + Second curve) |

```csharp
using var jobModeCom = mfCom.InvokeAndWrap(mf => mf as ICamApiModelFormerWithJobMode);
if (!jobModeCom.IsNull)
{
    jobModeCom.SetJobMode(TModelFormerJobMode.mfjmByTwoCurves);   // do this FIRST
    // ... only now add the curves
}
```

> **Setting `JobMode` clears the current job assignment** — assign the mode before adding
> curves, or the geometry you just added is discarded.

Helper: `ModelFormerWithJobModeHelper` (`JobMode()`, `SetJobMode(value)`).

### Base surface

`ICamApiModelFormerWithBaseSurface` (helper `mfCom.AsWithBaseSurface()`, null wrapper if not;
`GetBaseSurface()`) is a mixin of operations that support a base surface (engraving, 2D contouring,
drive-face machining). `BaseSurface` is a singleton owned by the model former: every read returns
the same editor, and setting a property changes the former at once, with no Apply step.

`ICamApiBaseSurface`: `Enabled` (`false` = primitive type None in the UI), `PrimitiveType`,
`CylRadius` (cylinder only), `PrimitiveMatrix`, `PrimitiveOrigin` (= `PrimitiveMatrix.vT`),
`PrimitiveAxis` (= normalized `PrimitiveMatrix.vZ`), unfold domain `XMin`, `XMax`, `YMin`, `YMax`
with `UseXMin`, `UseXMax`, `UseYMin`, `UseYMax`, `RotAngle` (radians) + `UseRotAngle`,
`PreserveRatio`, `NormalOrientation` (inverse of the UI "Alternate normal"), `CurvesProjectMethod`.
`TModelFormerBaseSurfacePrimitiveType`: `mfbsptPlane`, `mfbsptCylinder`, `mfbsptRevolution` (other
values fail). `TModelFormerBaseSurfaceProjectMethod`: `mfbspmUVDomain`, `mfbspmNearest`,
`mfbspmParallel` (not supported — setting it fails).

### Pick and Place, Point Welding

`ICamApiModelFormerWithPnPItems` (point Pick and Place operation; helper
`ModelFormerWithPnPItemsHelper`, narrow with `AsInstanceOf<ICamApiModelFormerWithPnPItems>()`):
`AddMoveItemBefore(item)`, `AddMoveItemAfter(item)`, `DeleteMovePointItem(item)`, `ClearMovePointItems()`,
`StartItem`, `PickItem`, `PlaceItem`, `EndItem` (helpers `GetStartItem()`, `GetPickItem()`,
`GetPlaceItem()`, `GetEndItem()`), `MoveItemCount` (helper `GetMoveItemCount()`), `GetMoveItem(i)`;
helper `MoveItems()` enumerates the move points. Items (helper `PnPModelItemsHelper`):

| Item | Members |
|---|---|
| `ICamApiPnPStartItem` | `Matrix` (R) |
| `ICamApiPnPPickItem` | `Matrix`, `PickOnly`, `ClearanceItem`, `MachineConfiguration` |
| `ICamApiPnPPlaceItem` | `ClearanceItem`, `WorkpieceSetup` (position of the workpiece after placement), `MachineConfiguration` |
| `ICamApiPnPEndItem` | `Matrix` (R), `PointEnabled` |
| `ICamApiPnPMoveItem` | `Matrix`, `MotionType`, `RelativeTo`, `Is6D` (fix vX), `MachineConfiguration` |
| `ICamApiPnPClearanceItem` | `PositionType`, `PosLength`, `MotionType`, `AxesMode` |

`TModelFormerPnPMotionType`: `pnpMotionMultiGoto`, `pnpMotionPhysicGoto`, `pnpMotionAvoidColls`.
`TModelFormerPnPRelativeType`: `pnpRelativePick`, `pnpRelativePlace`.
`TModelFormerPnPClearanceType`: `pnpClearAlongAxis`, `pnpClearVertical`, `pnpClearPerpendicular`.
`TModelFormerPnPAxesMode`: `pnpAxesCustom`, `pnpAxesInherited`.

`ICamApiModelFormerWithPointWeldingItems` (Point Welding operation; helper
`ModelFormerWithPointWeldingItemsHelper`): `AddMoveItemBefore(item)`, `AddMoveItemAfter(item)`,
`AddWeldItemBefore(item)`, `AddWeldItemAfter(item)`, `DeleteItem(item)` (auto-created sub-points cannot
be deleted), `ClearItems()`, `MoveItemCount` / `GetMoveItem(i)`, `WeldItemCount` / `GetWeldItem(i)`
(helpers `GetMoveItemCount()`, `GetWeldItemCount()`); helpers `MoveItems()`, `WeldItems()`. Template
properties for the auto-created clearance / engage / retract sub-points — `ClearancePosType`,
`ClearanceLength`, `ClearanceAngle`, `ClearanceMotionType`, `EngagePosType`, `EngageLength`,
`EngageAngle`, `EngageMotionType`, `RetractPosType`, `RetractLength`, `RetractAngle`,
`RetractMotionType`, and `FixVX` (template Use6D flag), each with a getter/setter pair in the helper —
are **read when a weld point is created**; changing them later does not update existing weld points.
The auto-created sub-points themselves are not exposed.
`ICamApiPointWeldingMoveItem` and `ICamApiPointWeldingWeldItem` share the members `Matrix`,
`PositionType`, `PosLength`, `PosAngle` (degrees), `MotionType`, `Use6D`, `FixVector`,
`PointEnabled`, `FlipA1`, `FlipA3`, `FlipA5` (setting a flip recalculates the robot axes of the
point; ignored while the point inherits the axes of the previous one).
`TModelFormerPointWeldingPositionType`: `pwPosOff`, `pwPosAsPrev`, `pwPosCustom`, `pwPosAlongAxis`,
`pwPosVertical`, `pwPosPerpendicular`. `TModelFormerPointWeldingMotionType`: `pwMotionMultiGoto`,
`pwMotionPhysicGoto`, `pwMotionAvoidColls`.

### Fixtures — nested nodes and selection helpers

The fixture tree is a **chain, not a flat list**: a vise is component → Body → Jaw, so the jaw
is reached as a child *of the body*, not as a second node of the component. Each
`ICamApiFixtureNodeItem` therefore exposes its own children:

| Member | Description |
|---|---|
| `NodeCount` | Number of child axis nodes directly under this node |
| `GetNode(index)` | Child axis node by zero-based index |
| `AddNode()` | Add a fixed child node nested under this node |

`ICamApiModelFormerWithFixtures` (helper `mfCom.AsWithFixtures()`, null wrapper if not) also mirrors the Fixtures-tab buttons:

| Method | Description |
|---|---|
| `AddChuck()` / `AddVise()` / `AddClamp()` | Add a chuck / vise (body and jaw axes) / clamp (body axis); returns the root `ICamApiFixtureConnectorItem` |
| `AddNode()` | Add a simple fixed node |
| `AddFacesSelected()` | Add the currently selected geometry faces to the fixtures tree, like the **Add faces** button — uses the current fixture selection or auto-creates a node. Returns the added items |
| `DeleteItemByCaption(caption)` | Delete the **first** fixture item whose `Caption` matches, like the **Delete** button. Returns `true` if one was found and removed |
| `FindConnector(caption)` / `FindConnectorAt(caption, occurrence)` | Connector by caption (null if not found) / the `occurrence`-th one whose component has this caption |
| `DeleteConnector(item)` / `DeleteNode(item)` | Delete a connector with its component and everything under it / a node with everything nested under it |
| `DuplicateConnector(item)` | Copy a connector with everything under it ("Duplicate"); the copy is shifted along X |
| `DeleteAll()` | Delete every fixture ("Clear") |
| `IsFromPrevSetup` | The setup also uses the fixtures of the previous setup ("Previous setup fixtures"); a new setup after the first starts with it on |
| `SaveComponentToLibrary(item, name)` | Save the component of a connector to the fixtures library ("Save"); returns the full path of the saved `.mcp` |

Fixture items (helpers `FixtureNodeItemHelper`, `FixtureComponentItemHelper`,
`FixtureConnectorItemHelper`):

| Item | Members |
|---|---|
| `ICamApiFixtureNodeItem` | `Caption`, `Color` (`0xRRGGBB`), `IsTransparent`, `MultiplyCount`, `SetupLCS`, `TransformMatrix` (R), `GlobalMatrix` (R), `AxisType`, `Position`, `Min`, `Max`, `ZeroPosition`, `AxisID`, `P`, `N`, `ClampID` (R), `ClampMin` (R), `ClampMax` (R), `AddFacesSelected()`, `FaceCount`, `GetFaceItem(i)`, `RemoveFaceItem(i)`, `ClearFaces()`, `Stock`, `CollisionDetection`, `NodeCount`, `GetNode(i)`, `AddNode()` |
| `ICamApiFixtureComponentItem` | `Caption`, `Color`, `IsTransparent`, `MultiplyCount`, `SetupLCS`, `TransformMatrix` (R), `GlobalMatrix` (R), `ComponentType`, `ClampID`, `IsUnique`, `NodeCount`, `GetNode(i)`, `Stock` |
| `ICamApiFixtureConnectorItem` | `Caption`, `Color`, `IsTransparent`, `MultiplyCount`, `SetupLCS`, `TransformMatrix` (R), `GlobalMatrix` (R), `ConnectorIndex` (machine workpiece holder), `DoNotUseConnectorMatrix`, `IsVisible`, `Position`, `GetComponent()`, `Stock` |

`TFixtureComponentType`: `fxcChuck`, `fxcVise`, `fxcClamp`. `TFixtureAxisType`: `fxaLinear`,
`fxaRotary`, `fxaFixed`. `TFixtureCollisionDetectionMode`: `fxcdDontCheck`, `fxcdCheckWithoutTool`,
`fxcdFullCheck` (default). `TFixtureAddType`: `aftChuck` = 0, `aftVise` = 1, `aftClamp` = 2,
`aftNode` = 3.

#### Ready-made fixtures from the library

Instead of assembling a clamp node by node, take a whole package (`.mcp`) from the fixtures
library: it carries the bodies, the movable axis nodes, their travel limits and the geometry.

| Member | Description |
|---|---|
| `LibraryComponentCount` | Number of packages in the fixtures library |
| `LibraryComponentFile[index]` | Full file path of a library package (`.mcp`). The **caption inside the package may be localized**, so match packages by file name, not by caption |
| `ImportComponentFromFile(fileName)` | Import the package — a full path, or a bare file name resolved against the fixtures library folder. Returns the new `ICamApiFixtureConnectorItem`, or a null wrapper when the package was not found |

`ImportComponentFromFile` builds the whole sub-tree in one call — connector, component, and the
body and jaw axes with their captions, axis directions and travel limits — and loads the
geometry into a hidden "Fixture model" folder of the geometry tree. Nothing is assembled by hand.

```csharp
using var modelFormerCom = rootOperationCom.ModelFormerFixtures();
using var withFixturesCom = modelFormerCom.AsWithFixtures();

var viseFile = "";
for (var i = 0; i < withFixturesCom.LibraryComponentCount(); i++)
{
    var file = withFixturesCom.LibraryComponentFile(i);
    if (Path.GetFileNameWithoutExtension(file) == "Vise 66x82")
        viseFile = file;
}

using var viseCom = withFixturesCom.ImportComponentFromFile(viseFile);
if (viseCom.IsNull)
    throw new Exception("Cannot import the vise from the fixtures library");

viseCom.SetConnectorIndex(baseTableConnectorIndex);

// an imported component sits at the connector origin — move it into place
using var componentCom = viseCom.GetComponent();
componentCom.SetSetupLCS(viseLcs);

// nested chain: the jaw is a child of the body
using var bodyCom = componentCom.GetNode(0);
using var jawCom = bodyCom.GetNode(0);
jawCom.SetPosition(63.25);
```

**Reference example:** [WorkpieceMillingWorkflowNet](../../FullWorkflow/WorkpieceMillingWorkflowNet/project/main/WorkpieceHelper.cs)

---

### ICamApiModelFormer — base operations

| Method / Property (helper form, `ModelFormerHelper`) | Description |
|-------------------|-------------|
| `SupportedItems()` | Item types the operation declares support for |
| `MakeSupportedItems(callback)` | Fill the supported items through an `ICamApiModelFormerMakeSupportedItems` callback (`MakeSupportedItems(items)`); the items of the former are then filled as by `FillItemsBySupportedItems` — an error of the filling is thrown |
| `FillItemsBySupportedItems()` | Apply the supported items list (returns `true` if items were added) |
| `Count()` / `Item(i)` | Enumerate the model items; see `LowItemIndex()` / `TopItemIndex()` above |
| `EnumerateItems()` / `Items<T>()` / `EnumerateSelected<T>()` | Enumeration helpers |
| `Clear()` | Remove all items |
| `FindItem(itemID)` | Look up an item by string ID |
| `FindByFullName(fullName)` | Look up an item by its `Caption`; null if not found |
| `SearchInsertItem(itemType, itemID)` | Find or create an item of a given type |
| `AddItem(itemID, itemType, itemTypeName)` | Add a new item entry |
| `DeleteItem(item)` | Remove an item (returns `bool`) |
| `DeleteItemById(itemID)` | Remove an item by ID (throws on `rsError`) |
| `GetFaceList(lcs)` | All faces as `ICamApiFaceList` in the given coordinate system |
| `GetBoundingBox(lcs)` | Bounding box of all items (`TST3DBox`) |
| `AddSupportedItemsSelected(itemType, itemID)` | Add currently selected geometry for a specific supported-item type |
| `BeginEdit()` / `EndEdit(applyChanges)` / `IsEdited()` | Edit session, see [Box of the whole workpiece](#box-of-the-whole-workpiece); `TryBeginEdit` / `TryEndEdit` return the status |

**Other enumerations of `CAMAPI.ModelFormerTypes`:**
`TModelFormerType` — `amfJobAssignment`, `amfPart`, `amfRestrictions`, `amfWorkpiece`.
`TModelItemType` — `amitNone`, `amitPoint`, `amitLine`, `amitCurve`, `amitCoordinate`, `amitCurvesArray`, `amitFacesArray`.
`TModelFaceType` — `amfcNone`, `amfcFace`, `amfcMesh`, `amfcFlatFace`, `amfcCylFace`, `amfcTurnFace`, `amfcRevFace`;
flags `TModelFaceTypeSetFlag` (combined into the `int` `TModelFaceTypeSet`) — `amftfNone` = 0x1, `amftfFace` = 0x2, `amftfMesh` = 0x4, `amftfFlatFace` = 0x8, `amftfCylFace` = 0x10, `amftfTurnFace` = 0x20, `amftfRevFace` = 0x40.
`TModelCurveType` — `amctNone`, `amctCurve`, `amctEdge`; flags `TModelCurveTypeSetFlag` (→ `TModelCurveTypeSet`) — `amctfNone` = 0x1, `amctfCurve` = 0x2, `amctfEdge` = 0x4.

**Reference example:** [`FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../FullWorkflow/FullWorkflow3DProject/project/main/TechnologyHelper.cs)

---

## ICamApiTechOperationSolver — custom operation implementation

Implement `ICamApiTechOperationSolver` together with `IExtension` to create a custom operation type.

```csharp
public class MyOperationSolver : IExtension, ICamApiTechOperationSolver
{
    public IExtensionInfo? Info { get; set; }
    private ComWrapper<ICamApiTechOperation>? _operationCom;

    // --- lifecycle ---

    public void InitSolver(ICamApiTechOperationSolverInitializeContext context,
        out TResultStatus resultStatus)
    {
        resultStatus = default;
        _operationCom = ComWrapper.Create(context.TechOperation);
        // context.UpdateHandler is available for progress reporting
    }

    public void FinalizeSolver()
    {
        _operationCom?.Dispose();
        _operationCom = null;
    }

    // --- optional dynamic parameters ---

    public bool GetPropIterator(string pageId,
        out IST_CustomPropIterator? iterator,
        out TResultStatus resultStatus)
    {
        resultStatus = default;
        iterator = null;
        // Return false if the operation uses no custom property pages.
        // Return true and a populated IST_SimplePropIterator to expose
        // parameters in the operation properties panel.
        return false;
    }

    public void OnPropFilterChanged(string parameterName, string value)
    {
        // Called when a parameter changes; can be used to update
        // visibility/availability of other parameters.
    }

    // --- toolpath calculation ---

    public void MakeWorkPath(ICamApiCLDReceiver cldFormer,
        ICamApiTechOperation techOperation,
        out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            // read parameters from XMLProp
            var xmlProp = techOperation.XMLProp;
            var depth   = xmlProp.Flt["MyParams.Depth"];
            var passes  = xmlProp.Int["MyParams.Passes"];

            // emit toolpath commands
            cldFormer.OutStandardFeed((int)TFeedTypeFlag.affRapid);
            cldFormer.CutTo(new TST3DPoint { X = 0, Y = 0, Z = 10 });
            // ... additional moves
        }
        catch (Exception e)
        {
            resultStatus.Code        = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }
}
```

### Reading XMLProp parameters

Operation parameters are stored in an `IST_XMLPropPointer` tree accessible via `ICamApiTechOperation.XMLProp`. The property path uses dot notation for nesting:

```csharp
var xmlProp = techOperation.XMLProp;

// read values
double depth   = xmlProp.Flt["ToolpathParams.ZLayers.ZStart"];
int    count   = xmlProp.Int["ToolpathParams.ZLayers.Count"];
string mode    = xmlProp.Str["DrillingType"];
bool   exists  = xmlProp.PropExists["ToolpathParams.ZLayers.ZStart"];

// write values
xmlProp.Flt["ToolpathParams.ZLayers.ZStep"] = -5.0;
xmlProp.Str["DrillingType"] = "HolePocketing";
```

### Exposing custom parameters (GetPropIterator)

To add a properties page to the operation panel, create and populate an `IST_SimplePropIterator` inside `GetPropIterator`. The `ExtensionOperationParamsNet` example shows the full pattern using `OperationCustomPropsHelper` as a convenience wrapper:

```csharp
public bool GetPropIterator(string pageId,
    out IST_CustomPropIterator? iterator,
    out TResultStatus resultStatus)
{
    resultStatus = default;
    iterator = null;
    try
    {
        using var propHelpersCom =
            SystemExtensionFactory.GetSingletonExtension<IST_CustomPropHelpers>(
                "Extension.CustomPropHelpers");

        _propIteratorCom?.Dispose();
        _propIteratorCom = propHelpersCom.InvokeAndWrap(h => h.CreateSimplePropIterator());

        // add a numeric parameter; capture the id string, not the prop object
        const string propId = "CustomOperationPropertiesArray(MyParams.Depth)";
        using var doublePropCom = propHelpersCom.InvokeAndWrap(h => h.CreateDoubleProp("Depth"));
        doublePropCom.Invoke(prop =>
        {
            prop.PropID      = propId;
            prop.ValueGetter = new DoubleValueGetter(() =>
                _operationCom!.Invoke(op => op.XMLProp.Flt[propId]));
            prop.ValueSetter = new DoubleValueSetter(v =>
                _operationCom!.Invoke(op => op.XMLProp.Flt[propId] = v));
            _propIteratorCom!.Invoke(it => it.AddNewProp(prop, -1));
        });

        _propIteratorCom.Invoke(it => it.MoveToRoot());
        iterator = (IST_CustomPropIterator)_propIteratorCom.Instance;
        return true;
    }
    catch (Exception e)
    {
        resultStatus.Code        = TResultStatusCode.rsError;
        resultStatus.Description = e.Message;
        return false;
    }
}
```

**Reference examples:**
- [`Operation/ExtensionOperationSimpleNet/project/main/ExtensionOperationSimpleNet.cs`](../../Operation/ExtensionOperationSimpleNet/project/main/ExtensionOperationSimpleNet.cs) — minimal solver, XMLProp parameters
- [`Operation/ExtensionOperationParamsNet/project/main/ExtensionOperationParams.cs`](../../Operation/ExtensionOperationParamsNet/project/main/ExtensionOperationParams.cs) — solver with full dynamic property page

---

## IExtensionGeomCLDataConverter — intercepting the CLData stream

`IExtensionGeomCLDataConverter` allows a plugin to intercept and modify every CLData command that flows from the operation solver to the postprocessor. It is registered alongside `IExtension` in the extension factory.

The interface has two methods:

| Method | Description |
|--------|-------------|
| `GetCLDReceiverWrapper(operation, receiver, out ret)` | Return a custom `ICamApiCLDReceiver` that wraps the original `receiver`. All commands will now pass through the wrapper. |
| `FinalizeConverter()` | Release all COM objects held by the converter. Called when the operation finishes. |

### Implementation pattern

1. Subclass `CLDRecevierWrapperDefault` and override only the methods of interest.
2. In `GetCLDReceiverWrapper`, construct the subclass wrapping the provided `receiver`.
3. In `FinalizeConverter`, dispose the wrapper.

```csharp
public class ExtensionGeomClDataConverter : IExtension, IExtensionGeomCLDataConverter
{
    public IExtensionInfo? Info { get; set; }
    private ICamApiCLDReceiver? _wrapper;

    public ICamApiCLDReceiver? GetCLDReceiverWrapper(
        ICamApiTechOperation operation,
        ICamApiCLDReceiver receiver,
        out TResultStatus ret)
    {
        ret = default;
        _wrapper = new MyReceiverWrapper(receiver);
        return _wrapper;
    }

    public void FinalizeConverter()
    {
        if (_wrapper is IDisposable d)
        {
            d.Dispose();
            _wrapper = null;
        }
    }
}

// Shift all working-feed CutTo points upward by 20 mm
public class MyReceiverWrapper : CLDRecevierWrapperDefault
{
    private int _currentFeed = (int)TFeedTypeFlag.affWorking;

    public MyReceiverWrapper(ICamApiCLDReceiver receiver) : base(receiver) { }

    public override void OutStandardFeed(int feed)
    {
        _currentFeed = feed;
        base.OutStandardFeed(feed);
    }

    public override void CutTo(TST3DPoint p)
    {
        if (_currentFeed == (int)TFeedTypeFlag.affWorking)
            p.Z += 20.0;
        base.CutTo(p);
    }
}
```

**Reference example:** [`CLData/ExtensionGeomCLDataConverterNet/project/main/`](../../CLData/ExtensionGeomCLDataConverterNet/project/main/)
(`ExtensionGeomCLDataConverter.cs` + `CLDReceiverWrapperCustom.cs`)

---

## ICAMAPIProjectEtalon — test reference data

Etalons — trees of typed data nodes that automated tests record and compare — are described in
[project.md](project.md#icamapiprojectetalon--test-etalons).

---

## IDL reference

| Interface | Library | GUID |
|-----------|---------|------|
| `ICamApiNCMaker` | `CAMAPI_NCMaker` | `46c43f46-79e9-43bb-abbd-b74f8620aca6` |
| `ICamApiMakeCncSettings` | `CAMAPI_NCMaker` | `39a48205-1982-4e24-98fd-28d1738db9df` |
| `ICamApiMakeCncDotnetSettings` | `CAMAPI_NCMaker` | `6d8c69c9-9d81-4d5b-8929-9c6b14863c7d` |
| `ICamApiMakeCncSppxSettings` | `CAMAPI_NCMaker` | `5d1ea41a-0b6e-4be3-ba5d-1352b8d0df52` |
| `ICamApiNCMakerCLDataInfo` | `CAMAPI_NCMaker` | `9620FC4F-DAAB-4019-BEB0-BD4D2540A6C7` |
| `ICamApiNCMakerOperationsList` | `CAMAPI_NCMaker` | `B7FD99E2-2B46-448D-A1F9-20EE1E08F916` |
| `ICamApiNCGenerationResults` | `CAMAPI_NCMaker` | `A92BD109-8D9D-42D0-9E4B-523E006C1F9C` |
| `IExtensionNCFilesExporter` | `CAMAPI_NCMaker` | `21b42ef5-e79c-41e3-b9b3-ba5be0d083d5` |
| `ICamApiSimulator` | `CAMAPI_Simulator` | `af46b3b9-0dc7-4780-96d2-1b146e058330` |
| `ICamApiSimulationTolerances` | `CAMAPI_Simulator` | `1c505c45-88c3-49b9-b440-1cabe55d04ab` |
| `ICamApiSimulationObjectTolerance` | `CAMAPI_Simulator` | `9d5d45b2-4bfa-471c-ab03-0577869e62cb` |
| `ICamApiMcdChannel` | `CAMAPI_Simulator` | `81431142-d7ab-4082-a9e7-f62f5d339d73` |
| `ICamApiHandlerSimulatorStarted` | `CAMAPI_Simulator` | `88e978cd-0c22-4ad8-9f0d-f168f702018d` |
| `ICamApiHandlerSimulatorStopped` | `CAMAPI_Simulator` | `beed7ee7-a2e4-4994-b0be-da0d8df6f3a9` |
| `ICamApiHandlerSimulatorStoppedWithReason` | `CAMAPI_Simulator` | `95fa0910-5c33-4f75-a06b-aa068a2150ad` |
| `ICamApiHandlerSimulatorCursorMoved` | `CAMAPI_Simulator` | `04bef5d1-87e7-42dc-a064-cab4285faa53` |
| `ICamApiCLDReceiver` | `CAMAPI_MCDFormerTypes` | `d947e098-92b6-4bac-9ca5-e3914cbf7904` |
| `ICamApiMachineCLDReceiver` | `CAMAPI_MCDFormerTypes` | `58744ef8-5ae5-44c7-9600-e11b671ee5a7` |
| `ICamApiHandlerApplicationMachineCLDataRequested` | `CAMAPI_MCDFormerTypes` | `9c1f0d5e-6b3a-4d82-a4e7-2f5c8b0d71a4` |
| `ICamApiExportToolpathReceiver` | `CAMAPI_MCDFormerTypes` | `C7FE41C7-5C43-4265-B83D-93DF1BDFD090` |
| `ICamApiModelFormer` | `CAMAPI_ModelFormerTypes` | `5e407027-cd32-4702-b8da-b899a8b2ee38` |
| `ICamApiModelItem` | `CAMAPI_ModelFormerTypes` | `4e798697-444e-49fe-bef7-f0dab700b645` |
| `ICamApiModelFormerWithBoxPrimitives` | `CAMAPI_ModelFormerTypes` | `44c3cba3-db9a-4e76-83b8-3b534a77319a` |
| `ICamApiModelFormerWithCylinderPrimitives` | `CAMAPI_ModelFormerTypes` | `da1be712-3084-4e7d-afc3-32184bf01dc8` |
| `ICamApiTwoPointsModelItem` | `CAMAPI_ModelFormerTypes` | `5b51e552-13fa-4829-bd28-051d80a5b8e4` |
| `ICamApiHoleModelItem` | `CAMAPI_ModelFormerTypes` | `5e5012f6-2a20-45fd-9174-2a0f676397e8` |
| `ICamApiHoleThread` | `CAMAPI_ModelFormerTypes` | `390d64c0-4df5-4b1c-940e-41c1b1543cf2` |
| `ICamApiModelFormerWithLatheContouringItems` | `CAMAPI_ModelFormerLatheTypes` | `740c8524-397e-4f5f-93c3-7becca5dcf47` |
| `ICamApiTechOperation` | `CAMAPI_TechOperation` | `c0384d7a-9e7c-4867-87aa-42642af3186c` |
| `ICamApiTechOperationSolver` | `CAMAPI_TechOperation` | `4559efd1-f631-451f-b5e7-d6f6a66f7acb` |
| `IExtensionGeomCLDataConverter` | `CAMAPI_TechOperation` | `369770ef-e71b-4fc0-b3b4-a8b55035de45` |
| `ICAMAPIProjectEtalon` | `CAMAPI_EtalonProject` | `E5493D50-5FBD-4931-B46E-8310A3B4AEA1` |
