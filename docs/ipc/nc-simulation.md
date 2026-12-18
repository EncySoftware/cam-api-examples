# NC Generation & Simulation — ENCY CAM IPC

This document covers the IPC (inter-process communication) equivalents of the NC generation and simulation interfaces. IPC interfaces are used when calling ENCY CAM from an external process. Each IPC interface mirrors the corresponding CAMAPI interface but routes calls through the IPC transport layer, with a `TExecuteContext` argument on the calls that report a status.

For full conceptual documentation of what each interface does, see [../api/nc-simulation.md](../api/nc-simulation.md). This document focuses on the IPC-specific differences. The simulation scene (what the simulation shows, for an external renderer) has its own page: [simulation-scene.md](simulation-scene.md).

---

## General IPC conventions

- As a rule, methods that take `out TResultStatus` in the direct API take a `[in, out] TExecuteContext*` parameter instead (see [connection.md](connection.md#texecutecontext)); a few drop the status altogether (`AddReference`, `AddEmptyWorkpiece`, `ICamIpcModelFormerWithSolid.AddSolidSelected`, the `ICamIpcSolidModelItem` properties). Many members take no context at all — properties, most `Add…Selected()` methods, the simulator commands; each section says which do.
- Almost every IPC object exposes `GetInstanceId()`, which returns the string identifier used in the IPC messaging layer. **Exceptions:** `ICamIpcSimulator`, `ICamIpcMakeCncDotnetSettings`, `ICamIpcMakeCncSppxSettings`, `ICamIpcCLDReceiver`, `ICamIpcMachineCLDReceiver`, `ICamIpcListModelItem`, and the handler interfaces your application implements.
- IPC interfaces are defined in the `CAMIPC_*` libraries and mirror their `CAMAPI_*` counterparts. Enumerations are shared with CAMAPI (`CAMAPI.NCMaker`, `CAMAPI.Simulator` for `TCamApiSimulationStopReason`, `CAMAPI.MCDFormerTypes`, `CAMAPI.ModelFormerTypes`, `CAMAPI.ModelFormerLatheTypes`), with two exceptions: `TCamIpcSimulationMethod` (`CAMIPC.Simulator`), and `TModelFormerParallelStepMethod`, `TModelFormerCurveDistribution`, `TModelFormerProjectMethod`, `TModelFormerGeom25DProfileMode`, which `CAMIPC.ModelFormerTypes` defines again under the CAMAPI names. The IPC drive-face, project-curve and 2.5D items take the `CAMIPC.ModelFormerTypes` ones; in a file that imports both namespaces, qualify these four names.
- No method of this domain returns `IAsyncResult`. A method with a `TExecuteContext` can be sent asynchronously (`ExecuteSettings.Timeout = -1`) and its end awaited with `WaitForAsyncWork` ([connection.md](connection.md#asynchronous-calls-and-iasyncresult)); members without a context have no such settings.
- The .NET helpers are extension methods in `CAMIPC.DotnetHelper`. A helper that wraps a `TExecuteContext` call passes a fresh default context and throws `Exception` on `rsError`, unless the section says otherwise.

---

## ICamIpcNCMaker — NC program generation (IPC)

Mirrors `ICamApiNCMaker`. Obtained from the project: `ICamIpcProject.GetNCMaker(ctx)`, helper `projectCom.NCMaker()`.

### Postprocessor settings types

The `TCamApiNCMakerSettingsType` enumeration is shared with the direct API (`CAMAPI.NCMaker`):

```
ncsDotnet = 0   // .NET postprocessor
ncsSppx   = 1   // SPPX postprocessor
```

### ICamIpcMakeCncSettings

Base settings interface returned by `CreateSettings`. Provides `GetInstanceId()` for IPC routing. Cast it to the interface of its type.

### ICamIpcMakeCncDotnetSettings

The CAMAPI property `SettingsFilePath` is a pair of methods. No `GetInstanceId()`. The helpers of both settings interfaces are in `MakeCncSettingsHelper`.

| Method | Helper | Description |
|--------|--------|-------------|
| `GetSettingsFilePath(ctx)` | `SettingsFilePath()` | Returns the path to the XML settings file |
| `SetSettingsFilePath(SettingsFilePath, ctx)` | `SetSettingsFilePath(value)` | Sets the path to the XML settings file |

### ICamIpcMakeCncSppxSettings

The CAMAPI properties `OutputFolder` and `NcFileName` are pairs of methods. No `GetInstanceId()`.

| Method | Helper | Description |
|--------|--------|-------------|
| `GetOutputFolder(ctx)` | `OutputFolder()` | Returns the output folder |
| `SetOutputFolder(OutputFolder, ctx)` | `SetOutputFolder(value)` | Sets the output folder |
| `GetNcFileName(ctx)` | `NcFileName()` | Returns the NC file name |
| `SetNcFileName(NcFileName, ctx)` | `SetNcFileName(value)` | Sets the NC file name |

### ICamIpcNCMaker methods

| Method | Helper | Description |
|--------|--------|-------------|
| `GetInstanceId()` | — | Returns the IPC instance identifier |
| `CreateSettings(SettingsType, ctx)` | `CreateSettings(type)` | Creates settings of the given type; returns `ICamIpcMakeCncSettings*` |
| `Generate(CLDataFileName, PostProcessorFilePath, Settings, ctx)` | — | Runs the postprocessor on a CLData file; returns `IListString*` of generated file names |
| `GenerateNC(CLDataInfo, PostProcessorFilePath, Settings, ctx)` | `GenerateNC(clDataInfoCom, postProcessorFilePath, settingsCom)` | Runs the postprocessor on a CLData made by `ICamIpcProject.SaveCLDataInfo`; returns `ICamIpcNCGenerationResults*` |

### GenerateNC and result objects

`ICamIpcProject.SaveCLDataInfo(OutputFileName, OperationsIterator, ctx)` (helper `projectCom.SaveCLDataInfo(outputFileName, operationsIteratorCom)`) writes the CLData file — it must have the `inpcld` extension; a null iterator takes all operations enabled for postprocessing — and returns the `ICamIpcNCMakerCLDataInfo` that `GenerateNC` takes. The helpers of both interfaces below are in `NCGenerationResultsHelper`.

| Interface | Method | Helper | Description |
|---|---|---|---|
| `ICamIpcNCMakerCLDataInfo` | `GetCLDFileName(ctx)` | `CLDFileName()` | CLData file for postprocessing |
| `ICamIpcNCGenerationResults` | `GetPostProcessorFilePath(ctx)` | `PostProcessorFilePath()` | Postprocessor the NC program was generated by |
| | `GetNCFileNames(ctx)` | `NCFileNames()` | `IListString*` of the generated NC files |
| | `GetMessages(ctx)` | `Messages()` | `IListString*` of the messages of the postprocessor |
| | `GetTranslatedByDotNet(ctx)` | `TranslatedByDotNet()` | `true` — .NET postprocessor, `false` — SPPX |
| | `GetGeneratedOK(ctx)` | `GeneratedOK()` | Generation finished successfully |
| | `GetCLDataFileName(ctx)` | `CLDataFileName()` | CLData file used for the generation |
| | `GetCLDataInfo(ctx)` | `CLDataInfo()` | `ICamIpcNCMakerCLDataInfo*` of that CLData |

**Not available over IPC:** `ICamApiNCMakerCLDataInfo.OperationsList` (`ICamApiNCMakerOperationsList`), `ICamApiNCGenerationResults.Settings`, and the extension interface `IExtensionNCFilesExporter` (an in-process plugin).

### IPC workflow example

```csharp
using var ncMakerCom = projectCom.NCMaker();

// CLData of the operations included in the NC program
using var technologistCom = projectCom.Technologist();
using var operationsCom = technologistCom.GetOperations(TCamApiReorderingMode.rmReordered);
operationsCom.SetNCProgramOperationsFilter(true);
using var clDataInfoCom = projectCom.SaveCLDataInfo(clDataFile, operationsCom);   // *.inpcld

// SPPX settings
using var settingsCom = ncMakerCom.CreateSettings(TCamApiNCMakerSettingsType.ncsSppx);
using (var sppxCom = settingsCom.AsInstanceOf<ICamIpcMakeCncSppxSettings>()
    ?? throw new Exception("Unexpected settings type"))
{
    sppxCom.SetOutputFolder(outputDir);
    sppxCom.SetNcFileName("part.nc");
}

// Generate NC program
using var resultsCom = ncMakerCom.GenerateNC(clDataInfoCom, ppPath, settingsCom);
if (!resultsCom.GeneratedOK())
{
    using var messagesCom = resultsCom.Messages();
    // read the messages of the postprocessor
}
```

`projectCom.GenerateNCProgram(postProcessorFilePath, outputFolder, ncFileName, settingsXml)` (`ProjectHelper`) does the whole sequence in one call, the way the postprocessing window does: the post type follows the extension of the postprocessor file (`.dll` — .NET, otherwise SPPX), and it throws with the messages of the postprocessor when the generation fails.

The older pair `ICamIpcProject.SaveClData(OutputFileName, OperationsIterator, ctx)` + `Generate(...)` works on a plain file path; see [`ApplicationNet/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../ApplicationNet/FullWorkflow3DProject/project/main/TechnologyHelper.cs) (`GenerateGCode`).

---

## ICamIpcSimulator — machining simulation (IPC)

Mirrors `ICamApiSimulator`. Obtained from the project: `ICamIpcProject.Simulator`, helper `projectCom.Simulator()`. It has **no** `GetInstanceId()`. Helper: `SimulatorHelper` — `Name()` / `SetName(value)` for every property below.

### Properties (direct, no context required)

All are read/write properties with no context parameter, identical to the direct API:

| Property | Type | Description |
|----------|------|-------------|
| `CheckGouges` | bool | Detect gouges |
| `CheckHolderCollisions` | bool | Detect holder collisions. Setting it to `false` also disables `CheckMachineCollisions` and `CheckHiddenNodesCollisions` |
| `CheckMachineCollisions` | bool | Detect machine collisions. `true` also enables `CheckHolderCollisions`; `false` also disables `CheckHiddenNodesCollisions` |
| `CheckHiddenNodesCollisions` | bool | Detect collisions with hidden machine nodes (deepest level). `true` also enables `CheckMachineCollisions` and `CheckHolderCollisions` |
| `BreakOnStopCommand` | bool | Pause on STOP command |
| `BreakOnEndOfOperation` | bool | Pause after each operation |
| `BreakOnErrors` | bool | Pause on simulation errors |
| `SimulationSpeedPercent` | int | Smooth simulation speed 0–100 |
| `SmoothSimulationEnabled` | bool | `true` — the toolpath is painted continuously along the trajectory; `false` — the simulation advances per block |
| `RapidScalePower` | int | Rapid motion scale as a power of 2: 0 = x1, 1 = x2, …, 7 = x128 |
| `CompensationCurveVisible` | bool | Tool compensation curve shown in the simulation viewport |
| `SimulationMethod` | `TCamIpcSimulationMethod` | `ipcsmSolid` (0) — solid model (B-Rep) · `ipcsmVoxel` (1) — voxel model, 3-axis · `ipcsmVoxel5d` (2) — voxel model, 5-axis. The IPC enumeration replaces `TCamApiSimulationMethod` (`csm*`) |
| `MultiChannelMode` | bool | Multi-channel simulation mode |
| `SimulationCurrentTime` | double | Current simulation time in minutes from the beginning of the technological process, as `ICamApiSimulator.SimulationCurrentTime`; setting it moves the simulation cursor to the corresponding point on the toolpath. See [Simulation time and the start of an operation](#simulation-time-and-the-start-of-an-operation) |

### Methods (no context)

Fast simulation methods, smooth simulation control and error navigation have no context parameter and report no status:

| Method | Description |
|--------|-------------|
| `FastSimulateCurrentOperation()` | Simulate current operation only |
| `FastSimulateUpToCurrentOperation()` | Simulate from start up to current (inclusive) |
| `FastSimulateAllOperations()` | Simulate all operations |
| `ResetSimulationResults()` | Stop the simulation and delete its results on the workpiece; the marks left on the toolpath nodes (`ICamIpcMcdNode.GetSimulated`, `GetRemovedMaterial`) may stay |
| `SmoothSimulationStart()` | Begin continuous playback from the current operation |
| `SmoothSimulationStop()` | Stop playback |
| `SmoothSimulationStepForward()` | Step one command forward |
| `SmoothSimulationStepBackward()` | Step one command backward |
| `GoToNextError()` / `GoToPrevError()` | Activate the next / previous CLDATA command or operation with an error; nothing changes when there is none |

### Methods with a context

| Method | Helper | Description |
|--------|--------|-------------|
| `SaveMachiningResultToSTL(PartStage, FileName, ctx)` | `SaveMachiningResultToSTL(partStageCom, fileName)` | Save the simulation result to an STL file (overwritten if it exists). `PartStage` (`ICamIpcPartStage*`) is not used now; pass null |
| `GetChannelCount(ctx)` | `ChannelCount()` | Number of execution channels, always at least 1 |
| `GetChannel(Index, ctx)` | `Channel(index)` | Channel `0..ChannelCount-1`, `ICamIpcMcdChannel*` |
| `RegisterHandler(HandlerIdent, Handler, Listener, ctx)` | `RegisterHandler(handlerIdent, handler, listener)` | Register a handler of the simulator events (below) |
| `UnregisterHandler(HandlerIdent, ctx)` | `UnregisterHandler(handlerIdent)` | Unregister it |
| `GetOperationStartTime(Operation, ctx)` | `GetOperationStartTime(operationCom)` | Start of the operation (`ICamIpcTechOperation*`) on the time scale of the simulation, minutes — see [below](#simulation-time-and-the-start-of-an-operation) |

```csharp
using var simulatorCom = projectCom.Simulator();
simulatorCom.SetCheckGouges(true);
simulatorCom.SetCheckMachineCollisions(true);   // also turns CheckHolderCollisions on
simulatorCom.SetBreakOnErrors(false);
simulatorCom.ResetSimulationResults();
simulatorCom.FastSimulateAllOperations();
simulatorCom.SaveMachiningResultToSTL(null, stlPath);
```

[`ApplicationNet/FullWorkflow3DProject/project/main/SimulationHelper.cs`](../../ApplicationNet/FullWorkflow3DProject/project/main/SimulationHelper.cs) does the same with raw calls, after switching the main window to the simulation mode (`SetMainWorkMode(TMainWorkMode.mwmSimulating, ref ctx)`).

**Not available over IPC** (members of `ICamApiSimulator` without an `ICamIpcSimulator` counterpart): `ResetWorkpiece`, `WorkpieceVisible`, `ToolVisible`, `SourceModelVisible`, `ToolPathVisible`, `Visualization3DEnabled`, `ChannelsVisible`, `GCodeViewVisible`, `ColoredWorkpiece`, `MetallicWorkpiece`, `WorkpieceColor`, `VideoMode`, `DeleteChips`, `SwapPhysicMulti`. The simulation tolerances (`ICamApiProject.SimulationTolerances`, `ICamApiSimulationTolerances`) have no IPC counterpart either.

### Simulation time and the start of an operation

Both mirror CAMAPI ([Simulation time and the start of an operation](../api/nc-simulation.md#simulation-time-and-the-start-of-an-operation)), including the need for the simulation work mode:

- `SimulationCurrentTime` is a read/write property without a context (helpers `SimulationCurrentTime()` / `SetSimulationCurrentTime(value)`). Setting it moves the simulation cursor and raises `SimulatorCursorMoved`.
- `GetOperationStartTime(Operation, ctx)` takes an `ICamIpcTechOperation*` and returns the start of the operation in minutes, as `ICamApiSimulator.GetOperationStartTime`: the times of its toolpath nodes and of its material removal graph (`ICamIpcTechOperation.GetVolumeRemovalGraph`, see [project.md](project.md#material-removal-graph--icamipcvolumeremovalgraph)) are counted from it. It fails when the operation is not of the current project or the main work mode is not simulating; the helper `GetOperationStartTime(operationCom)` throws then.

```csharp
appCom.SetMainWorkMode(TMainWorkMode.mwmSimulating);   // CAMAPI.ApplicationMainForm

using var projectCom = appCom.Project();
using var simulatorCom = projectCom.Simulator();
using var technologistCom = projectCom.Technologist();
using var operationCom = technologistCom.GetOperationById(operationId);

double start = simulatorCom.GetOperationStartTime(operationCom);   // minutes
simulatorCom.SetSimulationCurrentTime(start + 0.5);               // half a minute after the start of the operation
double now = simulatorCom.SimulationCurrentTime();
```

### Simulator events

| Handler interface | uuid | Method |
|---|---|---|
| `ICamIpcHandlerSimulatorStarted` | `926436e9-761a-4509-abfe-04b61fa2e31b` | `SimulatorStarted(HandlerIdent)` — right after a simulation run of the project starts |
| `ICamIpcHandlerSimulatorStopped` | `6bca4da9-b7fe-4f76-b123-f3635e3ef4d9` | `SimulatorStopped(HandlerIdent)` — right after a simulation run ends |
| `ICamIpcHandlerSimulatorStoppedWithReason` | `af9dc55e-5264-4fe3-9e2f-ba0dea277999` | `SimulatorStoppedWithReason(HandlerIdent, Reason)` — right after a run ends, with the reason (`TCamApiSimulationStopReason` of `CAMAPI.Simulator`); comes once after every `SimulatorStarted`, right after `SimulatorStopped` |
| `ICamIpcHandlerSimulatorCursorMoved` | `6bcc04cc-5955-45d1-97bd-14a0279cedd1` | `SimulatorCursorMoved(HandlerIdent)` — the cursor of the simulator moved outside a run (a command or an operation became current, a step backward, the simulation time was set); may come more than once for one move; setting `CurrentMcdNode` or `CurrentOperation` of a channel does not call it. Read the new position from the channels and `SimulationCurrentTime` |

The events are those of CAMAPI ([simulation events](../api/nc-simulation.md#simulation-events), with the values of `TCamApiSimulationStopReason`). The CAMIPC `SimulatorHelper` has no per-event `Register…Handler` methods: implement the handler interfaces you need on one class and register it with `RegisterHandler`. `RegisterHandler` takes a listener instead of the CAMAPI list of event names ([connection.md](connection.md#icamipceventlistener--subscribing-to-ency-events)). **Only a synchronous handler is accepted:** `GetTimeOut` of its interfaces must return 0 or more, otherwise the registration fails. CAM waits for the handler of `SimulatorStarted`, so `SimulatorStopped` never overtakes it. Calls of the handler to CAM wait while your application waits for a blocking call of its own.

```csharp
public sealed class SimulationWatcher : ICamIpcEventHandler, ICamIpcHandlerSimulatorStarted,
    ICamIpcHandlerSimulatorStoppedWithReason
{
    public int GetTimeOut(string interfaceUid) => 5000;   // synchronous: 0 or more

    public void SimulatorStarted(string handlerIdent) => Console.WriteLine("simulation started");

    public void SimulatorStoppedWithReason(string handlerIdent, TCamApiSimulationStopReason reason)
        => Console.WriteLine($"simulation stopped: {reason}");   // CAMAPI.Simulator enumeration
}

// registration (appCom: ComWrapper<ICamIpcApplication>, simulatorCom: ComWrapper<ICamIpcSimulator>)
var watcher = new SimulationWatcher();
using var listenerCom = appCom.GetDefaultListener();
listenerCom.Invoke(listener => simulatorCom.RegisterHandler("my-simulation-watcher", watcher, listener));

// shutting down
simulatorCom.UnregisterHandler("my-simulation-watcher");
```

### ICamIpcMcdChannel — simulation channels

Mirrors `ICamApiMcdChannel` ([multi-channel simulation](../api/nc-simulation.md#multi-channel-simulation)). A channel groups the operations that run on the same kinematic stream; a single-channel machine has exactly one channel with index 0. Unlike the simulator, the channel has `GetInstanceId()`. The CAMAPI properties are methods with a context (the `McdChannelHelper` helpers throw on `rsError`):

| CAMAPI property | CAMIPC method | Helper | Description |
|---|---|---|---|
| `Index` (R) | `GetIndex(ctx)` | `Index()` | Zero-based index of the channel |
| `CurrentOperation` (RW) | `GetCurrentOperation(ctx)` / `SetCurrentOperation(Operation, ctx)` | `CurrentOperation()` / `SetCurrentOperation(operation)` | Operation the simulator processes in this channel; setting it activates the operation and redraws the scene |
| `CurrentMcdNode` (RW) | `GetCurrentMcdNode(ctx)` / `SetCurrentMcdNode(Node, ctx)` | `CurrentMcdNode()` / `SetCurrentMcdNode(node)` | MCD node at the simulation cursor; setting it moves the cursor and redraws the scene |
| `MachineEvaluator` (R) | `GetMachineEvaluator(ctx)` | `MachineEvaluator()` | Live machine evaluator at the cursor of this channel |

The setter helpers take the raw `ICamIpcTechOperation` / `ICamIpcMcdNode`. The MCD tree an operation produces (`ICamIpcMcdTree`, `ICamIpcMcdNode`) belongs to the operation — see [project.md](project.md).

The live evaluator reflects the last simulated frame — read it on a paused or stepped cursor. `AbsoluteMatrix()` gives the tool control point in the workpiece (geometric) coordinate system, `CurrentWorkpieceCSWorldMatrix()` the workpiece CS in the world CS. The evaluator itself is described in [tools-machine.md](tools-machine.md#icamipcmachineevaluator).

```csharp
int channelCount = simulatorCom.ChannelCount();
for (int i = 0; i < channelCount; i++)
{
    using var channelCom = simulatorCom.Channel(i);
    using var evaluatorCom = channelCom.MachineEvaluator();
    TST3DMatrix tool = evaluatorCom.AbsoluteMatrix();                  // tool in the workpiece CS
    TST3DMatrix workpieceCs = evaluatorCom.CurrentWorkpieceCSWorldMatrix();
    Console.WriteLine($"Channel {channelCom.Index()}: tool at ({tool.vT.X}, {tool.vT.Y}, {tool.vT.Z})");
}
```

---

## ICamIpcCLDReceiver — toolpath command stream (IPC)

Mirrors `ICamApiCLDReceiver` exactly. The method signatures are identical — no `TExecuteContext` is required on individual toolpath commands, and the interface has no `GetInstanceId()`. The full command set is documented in [../api/nc-simulation.md#icamapicldreceiver--toolpath-command-stream](../api/nc-simulation.md#icamapicldreceiver--toolpath-command-stream).

No CAMIPC method returns an `ICamIpcCLDReceiver`: the geometric CLData stream is filled by an in-process solver (`ICamApiTechOperationSolver`).

Key methods:

| Method | Description |
|--------|-------------|
| `CutTo(p)` | 3-axis linear move |
| `CutTo5d(p, n)` | 5-axis linear move |
| `ArcTo2d(pe, pc, Plane, Rc, CanBeFull)` | 2D arc move |
| `OutStandardFeed(Feed)` | Set feed type by `TFeedTypeFlag` value |
| `AddSpindleSpeedOnRPM(RPM, Range, Direction)` | Set spindle RPM |
| `AddSpindleOff()` | Stop spindle |
| `AddComment(Comment)` | Embed comment |
| `AddCoolant(OnOff, PipeNumber)` | Coolant control |

---

## ICamIpcMachineCLDReceiver — machine-side receiver

**Library:** `CAMIPC.MCDFormerTypes` · **uuid** `d7444cfb-ffe4-40ae-9ece-0b9c559b12d6` · **Helper:** `MachineCLDReceiverHelper`

Mirrors `ICamApiMachineCLDReceiver` ([commands and enumerations](../api/nc-simulation.md#icamapimachinecldreceiver--machine-side-commands)): the frames and commands go straight into the machine toolpath (MCD tree) of an operation, bypassing the geometric CLData stage. No method takes a `TExecuteContext`, and there is no `GetInstanceId()`; the CAMAPI property `MachineEvaluator` is the method `GetMachineEvaluator()`.

An external application gets the receiver only through the machine-CLData event: `ICamIpcHandlerApplicationMachineCLDataRequested.MachineCLDataRequested(HandlerIdent, Receiver, OperationId)` (uuid `4b8d61ca-97f2-4e35-b0a6-5d1e8c4f2739`), fired while an operation that makes machine CLData is being calculated. The handler is expected to append the frames of the toolpath before returning:

- The event is delivered synchronously: CAM waits for the handler, and the frames it appends land in the toolpath of that very calculation. Ask `GetTimeOut` for long enough — the calculation is blocked until the handler returns or the timeout expires, and on timeout the toolpath keeps only what was appended by then.
- The operation comes as an identifier, not an object: find it through the technologist of the active project when its parameters are needed.
- Call `EndMakeWorkPath()` as the last thing in the handler — it stands for the return from `MakeWorkPath` that an application driving CAM from outside never gets. Without it CAM stops waiting on its own timeout and keeps whatever was appended by then.
- The calls of the handler to CAM wait while your application waits for a blocking call of its own: send the call that starts the calculation asynchronously ([connection.md](connection.md#asynchronous-calls-and-iasyncresult)).

| Raw method | Helper | Description |
|---|---|---|
| `GetMachineEvaluator()` | `MachineEvaluator()` | The live machine evaluator of the former; valid for the duration of the solver call only |
| `OpenMultiMotion(Mode)` / `AddMotion(AxisIndex, Value)` / `CloseMultiMotion()` | same names | A frame whose axis values the caller supplies (`TCamApiGotoMode`: `agmToolTip`, `agmPhysic`) |
| `OutEvaluatorState(Mode)` | same | A frame from the current state of the evaluator |
| `LoadTool(ToolNumber)`, `AddRapid()`, `AddAxisBrake(AxisIndex, Applied)`, `AddRotaryTable(Incremental, Position, CounterClockwise, Plane)`, `AddGoHome(HomePoint)`, `AddSafePos(PointNumber, SafePoint)`, `AddTakeover(PartIndex, WorkpieceHolderID)`, `AddClamp(ClampID, Clamped)`, `AddSyncAxes(IsOn, AxisID1, AxisID2)`, `AddPartNo(Name)`, `AddStop()`, `AddFrom(FromPoint)`, `AddSelWorkpiece(WorkpieceHolderID)`, `AddCallSub(SubID)`, `AddThread(Orient, LeadType, Step, StartAngle)`, `SetTCPM(IsOn)` | same names | Machine commands, as in CAMAPI. A call of an unknown subroutine is dropped without an error |
| `AddOrigin(M, PositioningMode)` / `AddOriginByShift(ShiftMatrix)` / `ResetOrigin()` | same names | Local coordinate systems (`TCamApiLocalCSPositioningMode`) |
| `SetInterpolationMode(Mode)` / `OutInterpolation(Enable)` | same names | Interpolation mode (`TCamApiInterpolationMode`); only `aimCNCPolar` and `aimCNCCylindrical` can be switched on |
| `OpenPPFun(SubCode)` / `AddPPFunParam(Index, Value)` / `ClosePPFun()` | `AddPPFun(subCode, parameters)` | A PPFUN command; parameters indexed from 1 |
| `EndMakeWorkPath()` | same | Nothing more will be appended; the calculation goes on |

```csharp
public sealed class MachineToolpathFiller : ICamIpcEventHandler, ICamIpcHandlerApplicationMachineCLDataRequested
{
    public int GetTimeOut(string interfaceUid) => 60_000;   // the calculation waits for the handler up to this long

    public void MachineCLDataRequested(string handlerIdent, ICamIpcMachineCLDReceiver receiver, string operationId)
    {
        using var receiverCom = ComWrapper.Adopt(receiver);
        receiverCom.AddRapid();
        receiverCom.OpenMultiMotion(TCamApiGotoMode.agmToolTip);
        receiverCom.AddMotion(0, 100.0);   // axis 0 of the machine schema
        receiverCom.CloseMultiMotion();
        receiverCom.EndMakeWorkPath();     // last: lets the calculation go on
    }
}
```

The handler interface carries the `ICamIpcHandlerApplication…` prefix; register it on the application with `appCom.RegisterHandler(handlerIdent, handler, listener)` as the other application events ([application.md](application.md)).

---

## ICamIpcModelFormer family — geometry model assignment (IPC)

Mirrors the `ICamApiModelFormer` family. An `ICamIpcTechOperation` exposes the formers as properties ([project.md](project.md)); helpers in `TechOperationHelper`:

| Property | Helper | Role |
|---|---|---|
| `ModelFormerJobAssignment` | `operationCom.ModelFormerJobAssignment()` | The machining area (what to machine) |
| `ModelFormerPart` | `operationCom.ModelFormerPart()` | Final part geometry |
| `ModelFormerWorkpiece` | `operationCom.ModelFormerWorkpiece()` | Stock material geometry |
| `ModelFormerRestrictions` | `operationCom.ModelFormerRestrictions()` | Restricted (keep-out) areas |
| `ModelFormerFixtures` | `operationCom.ModelFormerFixtures()` | Fixture bodies |
| `ModelFormerHoles` | `operationCom.ModelFormerHoles()` | Plunge points (pre-drilled holes); null when the operation takes none (the helper then returns a null wrapper, check `IsNull`) |

The specialised interfaces (`ICamIpcModelFormerWith…`) are obtained by casting the former: `mfCom.AsInstanceOf<ICamIpcModelFormerWithHoles>()` (null when unsupported) or `mf is ICamIpcModelFormerWithHoles` inside `Invoke`; three have helpers, `AsWithFaces()`, `AsWithZones()`, `AsWithFixtures()`, which return a null wrapper (`IsNull`) when unsupported — unlike the CAMAPI `AsWithZones()`, which throws. Item-level helpers: `AsLcs()`, `AsTwoPoints()`, `AsGeometryGroup()`, `AsWithBridges()` (2D curve item), all null wrappers for other items. The `Add…Selected()` methods operate on the current geometry selection and return `ICamIpcListModelItem*` (`Count`, `GetItem(Index)`, `Add`, `RemoveAt`, `Clear`; no `GetInstanceId()`).

**Which calls take a `TExecuteContext`:** on the former — `MakeSupportedItems`, `DeleteItemById`, `BeginEdit`, `EndEdit`; the primitive factories (`AddBox…`, `AddCylinder…`, `AddTube…`, `AddCasting`, `AddTurnWorkpiece`, `AddPolygonalPrism`); the bridges (`GenerateBridges`, `ClearBridges`); of the lathe items the factories, `SetActiveCycle` and the tagged-union `Get…`/`Set…` pairs (see [Lathe items](#lathe-contouring-grooving-and-threading-items)); and the item methods marked so below. Everything else — `Add…Selected()`, `AddReference`, `AddEmptyWorkpiece`, `CreateNewHole`, `AddHoleFromFeature`, `AddPocketFromFeature`, `AddSolidSelected`, fixtures, pick-and-place, point welding, probing — takes none.

### ICamIpcModelFormer

**Helper:** `ModelFormerHelper`

| Method / Property | Helper | Description |
|-------------------|--------|-------------|
| `GetInstanceId()` | — | IPC instance identifier |
| `SupportedItems` (R) | — | `ICamIpcModelFormerSupportedItems*` |
| `MakeSupportedItems(MakeSupportedItems, ctx)` | — | Fill supported items through a callback (`ICamIpcModelFormerMakeSupportedItems`); the items of the former are then filled as by `FillItemsBySupportedItems`, an error of the filling comes back in the context |
| `FillItemsBySupportedItems()` | — | Fill the items from the supported items list |
| `Count` (R) / `Item[i]` (IR) | `Count()` / `Item(index)` | Enumerate model items, `0..Count-1` |
| `Clear()` | `Clear()` | Delete every item of the former |
| `AddItem(ItemID, ItemType, ItemTypeName)` | — | Add a model item |
| `FindItem(ItemID)` | `FindItem(itemID)` | Look up an item by ID |
| `FindByFullName(FullName)` | `FindByFullName(fullName)` | Look up an item by its `Caption` (full geometry path) |
| `SearchInsertItem(ItemType, ItemID)` | — | Find or create an item |
| `DeleteItem(mi)` | — | Remove an item |
| `DeleteItemById(ItemID, ctx)` | — | Remove by ID |
| `AddSupportedItemsSelected(ItemType, ItemID)` | — | Add selected geometry for a supported type |
| `BeginEdit(ctx)` / `EndEdit(ApplyChanges, ctx)` | `BeginEdit()` / `EndEdit(applyChanges)`; `TryBeginEdit(out status)` / `TryEndEdit(applyChanges, out status)` | Edit session: `EndEdit(false)` brings the items and their properties back. Fails when a session is already open / when none is open. Rolling back may create the items anew — take them from the former again |
| `IsEdited` (R) | `IsEdited()` | An edit session is open |
| — | `EnumerateSelected<T>()` | The selected items (the selection of the job assignment tree) that implement `T`; each wrapper is disposed on the next step |

**Not available over IPC:** `GetFaceList(LCS)`, `GetBoundingBox(LCS)`, `LowItemIndex`, `TopItemIndex` of `ICamApiModelFormer`. For the size of a workpiece see [Reading back a workpiece](#reading-back-a-workpiece--primitives-position-and-size).

`ICamIpcModelFormerSupportedItems` (the `SupportedItems` list, also passed to `ICamIpcModelFormerMakeSupportedItems.MakeSupportedItems(Items)`) has the members of `ICamApiModelFormerSupportedItems` — `Count`, the indexed `ItemType`, `ItemTypeName`, `ItemID`, `ItemCaption`, `ItemHint`, `ItemIconFile`, `AllowDoubleItems`, `ItemVisible`, `ItemXMLProp`, and `Clear()`, `AddItem(ItemID, ItemType, ItemTypeName, ItemCaption, ItemHint, ItemIconFile, AllowDoubleItems, ItemXMLProp)`, `IndexOfItem(AnItemID)` — plus `GetInstanceId()`; the XML properties are `ICamIpcXmlPropPointer*` instead of `IST_XMLPropPointer*`. None of them takes a context. Both interfaces have no helpers.

### Model items — ICamIpcModelItem

Every item of a former is an `ICamIpcModelItem`: `IsVisible`, `IsRemovable`, `IsEmpty`, `Caption`, `ID` (RW); `ItemType` (`TModelItemType`), `ItemGUID`, `XmlID`, `Role` (`TModelItemRole`) (R); `IsSelected` (RW — writing selects the item in its former and fails for an item outside a former); `ExtensionId` (RW — the extension of the `model_former_items` group that has added the item; Properties of the item asks it to edit the item first); `DisplayCaption` (R — the text the job assignment tree shows for the item: for an item made from one geometry node it is built from the names the geometry tree shows, `ICamIpcGeometryTreeNode.DisplayName`; a group item of several geometry nodes shows its own `Caption`); `Clear()`. `ICamApiModelItem.ClassName` has no IPC counterpart. Helpers (`ModelItemHelper`): `IsSelected()`, `SetIsSelected(value)`, `ExtensionId()`, `SetExtensionId(value)`; read the other properties through `Invoke`.

The typed interfaces of an item are reached by casting it (`itemCom.AsInstanceOf<ICamIpcHoleModelItem>()`):

| Item interface | Members (IPC-specific notes) |
|---|---|
| `ICamIpcLevelModelItem` | `Stock` (RW), `LevelType` (R). Helper `LevelModelItemHelper` |
| `ICamIpcJobZoneModelItem` / `ICamIpcRestrictedZoneModelItem` | `Stock`, `ContactMode`, `AlternateFromSide` / `Stock` |
| `ICamIpcCurve2DModelItem` | `Stock`, `IsLeft`, `IsInverted`, `WithReturn`, `Compensated` (RW; `Compensation` is a legacy alias); `StartLimit`, `EndLimit`, `StartPoint`, `IsStartPointFixed` (R); `SetStartLimit(Point, ctx)`, `SetEndLimit(Point, ctx)`, `SetStartPoint(Point, ctx)`, `ResetStartPoint(ctx)`, `GetUntrimmedCurve(ctx)`, `GetTrimmedCurve(ctx)` (`ICamIpcCurve*`). Helper `Curve2DModelItemHelper` |
| `ICamIpcCurve2DModelItemWithBridges` / `ICamIpcCurveBridgeModelItem` | Bridges (tabs) of a 2D curve: `BridgesCount`, `GetBridge`, `AddBridge(Position)`, `DeleteBridge`, `ClearBridges`, `InverseBridges` / `Position`, `SetSizeIsDefault` / `GetSizeIsDefault`, `SetSize(Mode, Value)` / `GetSize`, `SetHeightIsDefault` / `GetHeightIsDefault`, `SetHeight(Mode, Value)` / `GetHeight`, `IsInvalid` — as in CAMAPI ([bridges](../api/nc-simulation.md#icamapimodelformerwithcurve2d)). Helpers `Curve2DModelItemWithBridgesHelper`, `CurveBridgeModelItemHelper` |
| `ICamIpcCurve5DModelItem` | `Stock`, `AlternateDirection`, `AlternateFrontSide`, `UseCustomVectors`, `InterpolationMode`, `Height` (RW); `Curve` (`ICamIpcCurve5D*`), start/end point, normal, tangent, `FeedPoints` (R) |
| `ICamIpcHoleModelItem` | `HoleLCS`, `Diameter`, `TopLevel`, `TopLevelMode`, `BottomLevel`, `BottomLevelMode`, `DrillTipLength`, `DrillTipCompensation`, `AxisInverted` (RW); `Thread` (R, `ICamIpcHoleThread*`). No helper class for the hole itself; `HoleThreadHelper.Thread()` reads its thread |
| `ICamIpcHoleThread` | The thread of a hole, as `ICamApiHoleThread` ([thread of a hole](../api/nc-simulation.md#icamapimodelformerwithholes)) with the same rules and errors of the setters: `Source`, `IsExternal`, `MajorDiameter`, `MinorDiameter`, `PitchSource`, `Pitch`, `ThreadsPerUnit`, `StartCount`, `IsLeftHand`, `IsTapered`, `TaperAngle`, `Designation` (RW, no context); `ApplyLibraryThread(Thread)` takes an `ICamIpcThread*` from `ICamIpcThreadLibrary.GetThreads` ([tools-machine.md](tools-machine.md)). Helper `HoleThreadHelper` (`Source()` / `SetSource(value)` …, `ApplyLibraryThread(libraryThreadCom)`) |
| `ICamIpcAreaModelItem` | `Stock`, `Mode` (both RW — `Mode` is read-only in CAMAPI). Helper `AreaModelItemHelper` (`Mode()`, `Stock()`, `SetStock(value)`) |
| `ICamIpcProjectCurveModelItem`, `ICamIpcPocketModelItem`, `ICamIpcGeom25DModelItem`, `ICamIpcTurnMachineModelItem` | As in CAMAPI; helpers `ProjectCurveModelItemHelper`, `PocketModelItemHelper`, `Geom25DModelItemHelper`, `TurnMachineModelItemHelper` |
| `ICamIpcDriveFaceModelItem` | As in CAMAPI without the indexed `Face[i]` (`FacesCount`, `DeleteFace`, `AddFace(FaceFullName)` and `Clear` are there). Helper `DriveFaceModelItemHelper` |
| `ICamIpcTurnGeometryModelItem` | `Stock`, `ProfileModeName` only — no `Axis` (CAMAPI has `Axis`, `TTurnGeometryAxis`). Helper `TurnGeometryModelItemHelper` |
| `ICamIpcSolidModelItem` | `Stock`, `SewTolerance`, `BottomLevel`, `UseBottomLevel` as RW properties without a status (CAMAPI has `Get…` / `Set…(value, out status)` pairs). Helper `SolidModelItemHelper` (`Stock()` / `SetStock(value)` …) |
| `ICamIpcWeldSeamModelItem` | `MultipassOverrideEnabled` (RW), `PassesCount` (R); `GetPass`, `SetPass`, `AddPass`, `DeletePass`, `ClearPasses` take `ctx`. Helper `WeldSeamModelItemHelper` |
| `ICamIpcLcsModelItem` | Coordinate system of an item that has its own (boxes, cylinders, turn workpiece …): `LCS` (R, global), `GetLcsName()`, `SetLcsCustom(Matrix)`, `SetLcsName(Name)`. Helper `itemCom.AsLcs()` (null wrapper for other items) |
| `ICamIpcTwoPointsModelItem` | Two points that span a box or a cylinder item — see below. Helper `itemCom.AsTwoPoints()` |
| `ICamIpcGeometryGroupModelItem` | Item made of geometry items, one per object of the geometry model: `SubItemCount` (R), `GetSubItem(Index, ctx)` (its `Caption` is the full name of the geometry object), `RemoveSubItem(Index, ctx)`. Helper `itemCom.AsGeometryGroup()` |

**Not available over IPC** (CAMAPI item and former interfaces without an `ICamIpc…` counterpart): the generic geometry items `ICamApiFaceModelItem`, `ICamApiFacesArrayModelItem`, `ICamApiMeshesArrayModelItem`, `ICamApiCurveModelItem`, `ICamApiCurvesArrayModelItem`, `ICamApiPointModelItem`, `ICamApiLineModelItem`, `ICamApiCoordinateItem`, `ICamApiGeometryNodeBasedModelItem`, `ICamApiLinkModelItem`; the prism workpiece (`ICamApiModelFormerWithPrism`, `ICamApiPrismModelItem`) and the simulation result as a workpiece (`ICamApiModelFormerWithSimulationResult`).

### Identifying items — Role and LevelType

`ICamIpcModelItem` adds read-only `Role` (`TModelItemRole`), the flat classification saying
**which `Add…Selected` produced the item** — the field to switch on when walking an existing
job assignment. `ICamIpcLevelModelItem` adds read-only `LevelType`
(`TModelFormerLevelType`) next to its `Stock`, which is how you tell a Top level from a
Bottom one.

Both mirror CAMAPI exactly — the value table is in
[`../api/nc-simulation.md`](../api/nc-simulation.md#identifying-an-existing-item--role-and-caption),
along with the note that `Caption` is a full hierarchical geometry path that round-trips
through `FindByFullName`.

### Specialised model former interfaces

All mirror their `ICamApi*` counterparts and add `GetInstanceId()`. The helper class of each is `<interface name without ICamIpc>Helper` (for example `ModelFormerWithHolesHelper`), with methods named after the IDL members — except that a read-only property often gets a `Get` prefix (`GetBaseSurface()`; `GetStartItem()`, `GetPickItem()`, `GetPlaceItem()`, `GetEndItem()`, `GetMoveItemCount()` of pick and place; `GetMoveItemCount()`, `GetWeldItemCount()` of point welding); there is none for the lathe items.

| Interface | Methods | IPC notes |
|-----------|---------|-----------|
| `ICamIpcModelFormerWithFaces` | `AddFacesSelected()` | Helper `AsWithFaces()` |
| `ICamIpcModelFormerWithLevels` | `SupportsLevel(LevelType)`, `AddLevelSelected(LevelType)` | |
| `ICamIpcModelFormerWithZones` | `SupportsJobZones()`, `AddJobZoneSelected()`, `SupportsRestrictedZones()`, `AddRestrictedZoneSelected()` | Helper `AsWithZones()` |
| `ICamIpcModelFormerWithCurve2D` | `AddCurves2DSelected()` | |
| `ICamIpcModelFormerWithCurve5D` | `AddCurves5DSelected()` | |
| `ICamIpcModelFormerWithHoles` | `AddHolesSelected()`, `CreateNewHole(HoleLCS, Diameter)`, `AddHoleFromFeature(Feature)` | `Feature` is an `ICamIpcFeature*` of the feature finder ([feature-finder.md](feature-finder.md)). The hole patterns (`CreateHoleSpecList`, `AddHolesBatch`, `ICamApiHoleSpecList`) have no IPC counterpart |
| `ICamIpcModelFormerWithAreas` | `AddAreasSelected(AreaMode)` | |
| `ICamIpcModelFormerWithDriveFaces` | `AddDriveFacesSelected()` | |
| `ICamIpcModelFormerWithSolid` | `AddSolidSelected(SewTolerance, Stock, BottomLevel, UseBottomLevel)` | Workpiece only (`ModelFormerWorkpiece`). No status over IPC (CAMAPI has `out TResultStatus`) |
| `ICamIpcModelFormerWithProjectCurves` | `AddProjectCurvesSelected(Stock, Is5DCurve)` | |
| `ICamIpcModelFormerWithPocket` | `AddPocketSelected()`, `AddPocketFromFeature(Feature)` | |
| `ICamIpcModelFormerWithTurnGeometry` | `AddTurnSelected()` | |
| `ICamIpcModelFormerWithTurnMachineModel` | `SetItemMode(Mode)` | Default `TModelFormerTurnMachineItemMode` for new turn geometry items |
| `ICamIpcModelFormerWithGeom25D` | `AddSelected25D(AddMode)` | |
| `ICamIpcModelFormerWithSharpEdge` | `AddSharpEdgeSelected()` | |
| `ICamIpcModelFormerWithChamferFaces` | `AddChamferFacesSelected()`, `RecognizeChamfers()` | |
| `ICamIpcModelFormerWithBaseSurface` | `BaseSurface` (R) → `ICamIpcBaseSurface` | Helper `GetBaseSurface()`. `ICamIpcBaseSurface` has the properties of `ICamApiBaseSurface`; every read of `BaseSurface` gives the same editor of the former, and setting a property changes the former at once. Helper `BaseSurfaceHelper` (`Enabled()` / `SetEnabled(value)` …, one pair per property) |
| `ICamIpcModelFormerWithBridges` | `CreateBridgeParams()`, `GenerateBridges(Params, ctx)`, `ClearBridges(SelectedOnly, ctx)` | `ICamIpcBridgeParams` configures the tabs with the members of `ICamApiBridgeParams` (`SetScope` / `GetScope`, `SetSelectedOnly`, `SetReplaceExistingBridges`, `SetTabSizeIsDefault`, `SetTabSize`, `SetTabHeightIsDefault`, `SetTabHeight`, `SetStrategyIsQuantityPerCount`, `SetStrategyIsLinearDensity`, `SetStrategyIsAreaDensity` and their getters; see [bridges](../api/nc-simulation.md#icamapimodelformerwithcurve2d)) |
| `ICamIpcModelFormerWithPnPItems` | `AddMoveItemBefore(Item)`, `AddMoveItemAfter(Item)`, `DeleteMovePointItem(Item)`, `ClearMovePointItems()`, `StartItem`, `PickItem`, `PlaceItem`, `EndItem`, `MoveItemCount`, `GetMoveItem(Index)` | Pick and place. The items are `ICamIpcPnPStartItem`, `ICamIpcPnPPickItem`, `ICamIpcPnPPlaceItem`, `ICamIpcPnPEndItem`, `ICamIpcPnPMoveItem`, `ICamIpcPnPClearanceItem`, as in CAMAPI except that the pick, place and move items have no `MachineConfiguration` and the place item no `WorkpieceSetup`. Helpers `ModelFormerWithPnPItemsHelper`, `PnPModelItemsHelper` |
| `ICamIpcModelFormerWithPointWeldingItems` | `AddMoveItemBefore(Item)`, `AddMoveItemAfter(Item)`, `AddWeldItemBefore(Item)`, `AddWeldItemAfter(Item)`, `DeleteItem(Item)`, `ClearItems()`, `MoveItemCount`, `GetMoveItem(Index)`, `WeldItemCount`, `GetWeldItem(Index)`, the templates `ClearancePosType`, `ClearanceLength`, `ClearanceAngle`, `ClearanceMotionType`, `EngagePosType`, `EngageLength`, `EngageAngle`, `EngageMotionType`, `RetractPosType`, `RetractLength`, `RetractAngle`, `RetractMotionType`, `FixVX` | Point welding. `ICamIpcPointWeldingMoveItem` / `ICamIpcPointWeldingWeldItem` have no `FlipA1`, `FlipA3`, `FlipA5`. Helpers `ModelFormerWithPointWeldingItemsHelper`, `PointWeldingItemsHelper` |
| `ICamIpcModelFormerWithReferenceToPrevious` | `AddReference(RefType)` → `ICamIpcModelItemReference` (`RefType()`, `Stock`), `AddEmptyWorkpiece()` → `ICamIpcEmptyWorkpieceModelItem` (`Stock`) | No status over IPC (CAMAPI has `out TResultStatus`). Item helpers `ModelItemReferenceHelper` (`RefType()`, `GetStock()` / `SetStock(value)`), `EmptyWorkpieceModelItemHelper` (`GetStock()` / `SetStock(value)`) |
| `ICamIpcModelFormerWithBoxPrimitives`, `ICamIpcModelFormerWithCylinderPrimitives`, `ICamIpcModelFormerWithCastingPrimitive`, `ICamIpcModelFormerWithTurnWorkpiece`, `ICamIpcModelFormerWithPolygonalPrism` | see [Workpiece primitives](#workpiece-primitives) | |
| `ICamIpcModelFormerWithFixtures` | see [Fixtures](#fixtures--nested-nodes) | |
| `ICamIpcModelFormerWithJobMode` | `JobMode` (RW) | Swarf "Drive mode", see below |
| `ICamIpcModelFormerWithProbingItems` | probing cycles | see [Probing](#icamipcmodelformerwithprobingitems--probing-cycles-ipc) |
| `ICamIpcModelFormerWithLatheContouringItems` | lathe items | see [Lathe items](#lathe-contouring-grooving-and-threading-items) |

### Workpiece primitives

Parametric workpiece items, created without a geometry selection. Every factory takes a `TExecuteContext` (the helpers throw on `rsError`).

| Model former | Factories (all end with `ctx`) | Item |
|---|---|---|
| `ICamIpcModelFormerWithBoxPrimitives` | `AddBoxAroundPart`, `AddBoxAroundGeomModel`, `AddBoxAroundJobAssignment`, `AddBoxFromCenterPoint(Centr, dX, dY, dZ)`, `AddBoxFromBottomSouthwestPoint(Corner, dX, dY, dZ)`, `AddBoxFromTwoPoints(P1, P2)`, `AddBoxAround(Method, XMinStock, XMaxStock, YMinStock, YMaxStock, ZMinStock, ZMaxStock)`; `AddBox` is deprecated (use `AddBoxAroundGeomModel`) | `ICamIpcBoxPrimitiveModelItem` |
| `ICamIpcModelFormerWithCylinderPrimitives` | `AddCylinderAroundPart`, `AddCylinderAroundGeomModel`, `AddCylinderAroundJobAssignment`, `AddCylinderFromCenterPoint(Axis, Center, HMin, HMax, Radius)`, `AddTubeAroundPart`, `AddTubeAroundGeomModel`, `AddTubeAroundJobAssignment`, `AddTubeFromCenterPoint(Axis, Center, HMin, HMax, Radius, HoleRadius)`, `AddCylinderAround(Method, Axis, CenterIsCenterOfBox, IsCircumscribedAroundBox, RadStock, HMinStock, HMaxStock)`, `AddTubeAround(…, HoleRadStock)` | `ICamIpcCylinderPrimitiveModelItem` |
| `ICamIpcModelFormerWithCastingPrimitive` | `AddCasting` | `ICamIpcCastingPrimitiveModelItem` (`Stock`) |
| `ICamIpcModelFormerWithTurnWorkpiece` | `AddTurnWorkpiece(Axis, CenterIsCenterOfBox)` | `ICamIpcTurnWorkpieceModelItem` (`Axis`, `CenterIsCenterOfBox`, `Stock`) |
| `ICamIpcModelFormerWithPolygonalPrism` | `AddPolygonalPrism(Axis, Center, HMin, HMax, InscribedR, SideFacetCount)` | `ICamIpcPolygonalPrismModelItem` (`Axis`, `Center`, `HMin`, `HMax`, `InscribedR`, `SideFacetCount`, `Stock`; `Angle` is read-only, set it with `SetAngle(Angle)`) |

`AddBoxAround` and `AddCylinderAround` / `AddTubeAround` accept only `mfdmAroundPart`, `mfdmAroundJobAssignment` and `mfdmAroundGeomModel` of `TModelFormerDefinitionMethod`; the box or cylinder is calculated once, with the given values. `ICamApiModelFormerWithCylinderPrimitives.GetDefaultAxis` has no IPC counterpart.

Item interfaces of the primitives (cast an item to them):

| Interface | Members | Helper |
|---|---|---|
| `ICamIpcBoxPrimitiveModelItem` | `XMinStock`, `XMaxStock`, `YMinStock`, `YMaxStock`, `ZMinStock`, `ZMaxStock` (RW); `Stock` (deprecated, setting it does nothing); `LCS` (R), `GetLcsName()`, `SetLcsCustom(Matrix)`, `SetLcsName(Name)` | `BoxPrimitiveModelItemHelper`: `GetXMinStock()` / `SetXMinStock(value)` …, `GetLCS()`, `GetLcsName()`, `SetLcsCustom(matrix)`, `SetLcsName(name)` |
| `ICamIpcSimpleBoxPrimitiveModelItem` | A box set by points: `CreationMethod` (`TSimpleBoxPrimitiveCreationMethod`: `sbpcmFromCenterPoint`, `sbpcmFromBottomSouthwestPoint`, `sbpcmFromFromTwoPoints`), `StartPoint`, `SecondPoint`, `Dimensions` (RW, `TST3DPoint`); `SetAsCenterPoint(Centr, dX, dY, dZ)`, `SetAsCornerPoint(Corner, dX, dY, dZ)`, `SetAsTwoPoints(P1, P2)` | `SimpleBoxPrimitiveModelItemHelper`: `GetCreationMethod()`, `GetStartPoint()`, `GetSecondPoint()`, `GetDimensions()`, their `Set…` pairs, `SetAsCenterPoint`, `SetAsCornerPoint`, `SetAsTwoPoints` |
| `ICamIpcBoxLinkPrimitiveModelItem`, `ICamIpcGeomModelBoxPrimitiveModelItem` | Only `GetInstanceId()` | None with methods (`GeomModelBoxPrimitiveModelItemHelper` is empty) |
| `ICamIpcCylinderPrimitiveModelItem` | `Radius` (R), `Axis` (`TCylinderAxisType`: `caXAxis`, `caYAxis`, `caZAxis`), `HMinStock`, `HMaxStock`, `RadStock`, `CenterIsCenterOfBox`, `IsCircumscribedAroundBox` (RW). **No LCS members** over IPC (CAMAPI has them) — use `AsLcs()` | `CylinderPrimitiveModelItemHelper`: `GetRadius()`, `GetAxis()`, `GetHMinStock()` …; `GetWithHole()`, `GetHoleRadius()`, `GetHoleRadStock()` and setters cast to the hole interface |
| `ICamIpcHoleCylinderPrimitiveModelItem` | `WithHole`, `HoleRadius`, `HoleRadStock` (RW) — the hole of a cylinder (tube). `HoleRadius` is computed from the geometry: setting it does nothing (the helper setter is marked obsolete) | `HoleCylinderPrimitiveModelItemHelper` |
| `ICamIpcSimpleCylinderPrimitiveModelItem` | A cylinder from a center point: `CenterPoint` (`TST3DPoint`), `Radius`, `HMin`, `HMax` (RW) | `SimpleCylinderPrimitiveModelItemHelper`: `GetCenterPoint()`, `GetRadius()`, `GetHMin()`, `GetHMax()` and their `Set…` pairs |

### Reading back a workpiece — primitives, position and size

To read where a workpiece is and how big it is, walk the items of the operation's `ModelFormerWorkpiece` and cast each one:

1. **Find the items.** `mfCom.Count()` / `mfCom.Item(i)` walk all items; `FindItem(id)` and `FindByFullName(caption)` find one; `Role`, `ItemType`, `ItemGUID` and `Caption` (through `Invoke`) tell what it is.
2. **A box set by points** answers to `ICamIpcSimpleBoxPrimitiveModelItem`: `CreationMethod` says which of the three ways defined it, and `StartPoint`, `SecondPoint`, `Dimensions` give its parameters. What each of them holds per creation method is the same as in CAMAPI — see the table in [Reading a primitive back](../api/nc-simulation.md#reading-a-primitive-back-after-the-user-edited-it). A box around the part, the job assignment or the geometry is defined by the stocks of `ICamIpcBoxPrimitiveModelItem` instead. For the corners of any box use `ICamIpcTwoPointsModelItem` (step 4).
3. **A cylinder from a center point** answers to `ICamIpcSimpleCylinderPrimitiveModelItem`: `CenterPoint`, `Radius`, `HMin`, `HMax`. Every cylinder (also one around the part) answers to `ICamIpcCylinderPrimitiveModelItem`: `Axis`, `Radius`, stocks.
4. **Any box or cylinder** — also one around the part, the geometry or the job assignment — answers to `ICamIpcTwoPointsModelItem` (helper `AsTwoPoints()`, null wrapper for other items): `FirstPoint` is the minimal corner of a box (its center when the box is set from the center point) or the point of the axis at the lower end of a cylinder; `SecondPoint` is the maximal corner of a box or the point of the side of a cylinder at its upper end. Both are in the coordinate system `LCS` of the same interface — the item's own CS (`ICamIpcLcsModelItem.LCS`, global coordinates), or the CS of the model former when the item has none. Writing a point moves it as the item properties window does; read it back after writing.
5. **The whole workpiece box:** `ICamApiModelFormer.GetBoundingBox(LCS)` ([CAMAPI](../api/nc-simulation.md#box-of-the-whole-workpiece)) has **no IPC counterpart**. Combine the boxes of the items from step 4. For an item made of geometry (`ICamIpcGeometryGroupModelItem`), the `Caption` of each sub-item is the full name of a geometry object: find it with the geometry model's `FindByFullName` and take `ICamIpcGeometryEntity.GetBoundBox(LCS, ctx)` (helpers `GeometryEntity()`, `GetBoundBox(lcs)`; see [geometry.md](geometry.md)). A casting (`ICamIpcCastingPrimitiveModelItem`) and a reference to the previous result (`ICamIpcModelItemReference`) have no size members of their own.

```csharp
using CAMAPI.DotnetHelper;          // ComWrapper
using CAMAPI.ModelFormerTypes;      // TSimpleBoxPrimitiveCreationMethod
using CAMIPC.DotnetHelper;
using CAMIPC.ModelFormerTypes;      // ICamIpc…ModelItem
using STTypes;                      // TST3DPoint, TST3DMatrix

// operationCom: ComWrapper<ICamIpcTechOperation> whose workpiece you read
using var workpieceCom = operationCom.ModelFormerWorkpiece();
for (var i = 0; i < workpieceCom.Count(); i++)
{
    using var itemCom = workpieceCom.Item(i);
    var caption = itemCom.Invoke(item => item.Caption);

    using var simpleBoxCom = itemCom.AsInstanceOf<ICamIpcSimpleBoxPrimitiveModelItem>();
    if (simpleBoxCom != null)
    {
        TSimpleBoxPrimitiveCreationMethod method = simpleBoxCom.GetCreationMethod();
        TST3DPoint start = simpleBoxCom.GetStartPoint();
        TST3DPoint second = simpleBoxCom.GetSecondPoint();   // the maximal corner for every method
        // Dimensions holds the second point, not the size, for a box from two points
        TST3DPoint size = method == TSimpleBoxPrimitiveCreationMethod.sbpcmFromFromTwoPoints
            ? new TST3DPoint { X = second.X - start.X, Y = second.Y - start.Y, Z = second.Z - start.Z }
            : simpleBoxCom.GetDimensions();
        Console.WriteLine($"{caption}: box {method}, start ({start.X}, {start.Y}, {start.Z}), " +
                          $"second ({second.X}, {second.Y}, {second.Z}), size {size.X} x {size.Y} x {size.Z}");
    }

    using var simpleCylinderCom = itemCom.AsInstanceOf<ICamIpcSimpleCylinderPrimitiveModelItem>();
    if (simpleCylinderCom != null)
    {
        TST3DPoint center = simpleCylinderCom.GetCenterPoint();
        Console.WriteLine($"{caption}: cylinder center ({center.X}, {center.Y}, {center.Z}), " +
                          $"R={simpleCylinderCom.GetRadius()}, H={simpleCylinderCom.GetHMin()}..{simpleCylinderCom.GetHMax()}");
    }

    // any box or cylinder, also one around the part: two spanning points in the CS 'lcs'
    using var twoPointsCom = itemCom.AsTwoPoints();
    if (!twoPointsCom.IsNull)
    {
        TST3DMatrix lcs = twoPointsCom.GetLCS();
        TST3DPoint first = ToGlobal(lcs, twoPointsCom.GetFirstPoint());
        TST3DPoint last = ToGlobal(lcs, twoPointsCom.GetSecondPoint());
        Console.WriteLine($"{caption}: spans ({first.X}, {first.Y}, {first.Z}) .. ({last.X}, {last.Y}, {last.Z})");
    }
}

// a point given in the CS 'lcs' (origin vT, axes vX, vY, vZ) to global coordinates
static TST3DPoint ToGlobal(TST3DMatrix lcs, TST3DPoint p) => new TST3DPoint
{
    X = lcs.vT.X + p.X * lcs.vX.X + p.Y * lcs.vY.X + p.Z * lcs.vZ.X,
    Y = lcs.vT.Y + p.X * lcs.vX.Y + p.Y * lcs.vY.Y + p.Z * lcs.vZ.Y,
    Z = lcs.vT.Z + p.X * lcs.vX.Z + p.Y * lcs.vY.Z + p.Z * lcs.vZ.Z
};
```

`AsInstanceOf<T>()` returns `null` (not a null wrapper) when the item does not implement `T`; `AsTwoPoints()`, `AsLcs()` and `AsGeometryGroup()` return a null wrapper — check `IsNull`. Dispose every cast wrapper ([com-lifetime.md](../general/com-lifetime.md)).

### ICamIpcModelFormerWithJobMode — swarf drive mode

Mixin of the swarf operation: `JobMode` (RW, `TModelFormerJobMode`) toggles between
`mfjmByBottomEdge` (single guide curve) and `mfjmByTwoCurves`, plus `mfjmNone` when not
applicable. The enum is imported from `CAMAPI.ModelFormerTypes`. Helpers `JobMode()` / `SetJobMode(value)`.

> **Setting `JobMode` clears the current job assignment** — set the mode *before* adding
> curves, or the geometry is discarded. See
> [`../api/nc-simulation.md`](../api/nc-simulation.md#icamapimodelformerwithjobmode--swarf-drive-mode).

### Fixtures — nested nodes

`ICamIpcFixtureNodeItem` has `NodeCount`, `GetNode(index)` and `AddNode()`. The fixture tree
is a **chain, not a flat list**: a vise is component → Body → Jaw, so the jaw is a child *of
the body*, not a second node of the component. A node also takes faces: `AddFacesSelected()`,
`FaceCount`, `GetFaceItem(index)`, `RemoveFaceItem(index)`. Not over IPC: `Stock`,
`CollisionDetection` and `ClearFaces` of a node, and `Stock` of `ICamIpcFixtureComponentItem` and
`ICamIpcFixtureConnectorItem`.

`ICamIpcModelFormerWithFixtures` (helper `ModelFormerWithFixturesHelper`, cast with
`mfCom.AsWithFixtures()`) also mirrors the fixtures library, so a ready-made clamp can be
taken whole instead of being assembled node by node:

| Member | Description |
|---|---|
| `LibraryComponentCount` | Number of packages in the fixtures library |
| `LibraryComponentFile[index]` | Full path of a library package (`.mcp`). Match packages by **file name** — the caption inside a package may be localized |
| `ImportComponentFromFile(fileName)` | Import the package (full path, or a bare name resolved against the library folder). Returns `ICamIpcFixtureConnectorItem*`, or nil when not found |
| `FindConnector(caption)` | Find a connector item by caption; nil if there is none |
| `AddChuck()` / `AddVise()` / `AddClamp()` / `AddNode()` | Build a fixture by hand instead |

One `ImportComponentFromFile` call builds the whole sub-tree — connector, component, body and
jaw axes with their captions, directions and travel limits — and loads the geometry into a
hidden "Fixture model" folder of the geometry tree. See
[`../api/nc-simulation.md`](../api/nc-simulation.md#ready-made-fixtures-from-the-library) for
the in-process walkthrough; the IPC helpers have the same names (`LibraryComponentCount()`,
`LibraryComponentFile(index)`, `ImportComponentFromFile(fileName)` in `ModelFormerWithFixturesHelper`;
`SetConnectorIndex`, `GetComponent`, `SetSetupLCS`, `GetNode`, `SetPosition` … in
`FixtureConnectorItemHelper`, `FixtureComponentItemHelper` and `FixtureNodeItemHelper`).

**Not available over IPC** on the former: `AddFacesSelected`, `DeleteItemByCaption`, `DeleteConnector`,
`DeleteNode`, `DuplicateConnector`, `DeleteAll`, `IsFromPrevSetup`, `FindConnectorAt`, `SaveComponentToLibrary`.

### ICamIpcModelFormerWithProbingItems — probing cycles (IPC)

Mirrors `ICamApiModelFormerWithProbingItems` and its cycle and action interfaces (`ICamIpcProbingModelItem`, `ICamIpcProbingCycle`, `ICamIpc…ProbingCycle`, `ICamIpc…ProbingAction`, templates, the tree iterator). None of their methods takes a `TExecuteContext`; every interface adds `GetInstanceId()`. The interfaces, the factories and the actions are described on the probing page of CAMAPI — replace `ICamApi` with `ICamIpc` in the names: [../api/probing.md](../api/probing.md). The IPC helpers are `ModelFormerWithProbingItemsHelper`, `ProbingModelItemHelper`, `ProbingCycleHelper`, `ProbingActionHelper` and the cycle helpers next to them.

### ICamIpcFeedPointList

Mirrors `ICamApiFeedPointList`; obtained from `ICamIpcCurve5DModelItem.FeedPoints`. Feed-zone mutation methods take a `TExecuteContext`:

```
AddFeedPoint(Position, Length, ctx) → index
RemoveFeedPoint(index, ctx)
Clear(ctx)
```

`Count` and the indexed `TStart`, `TEnd`, `TCenter` are read-only; the indexed `Position`, `Length`, `FeedType`, `FeedRatePercentage` (0–100) and `FeedRateChangeType` are read/write. None of the properties takes a context.

### Lathe contouring, grooving and threading items

**Library:** `CAMIPC.ModelFormerLatheTypes` (uuid `a1b2c3d4-e5f6-4789-a0b1-c2d3e4f50001`). Mirrors `CAMAPI.ModelFormerLatheTypes`; the cycle types and value enumerations are the CAMAPI ones ([lathe items](../api/nc-simulation.md#lathe-contouring--grooving--threading-items)). There are no CAMIPC helpers for these interfaces — call them through `Invoke`.

`ICamIpcModelFormerWithLatheContouringItems` adds an item with the default cycle and default values; every factory takes `ctx`:

| Factory | Item | `ActiveCycleType` enum | Tabs |
|---|---|---|---|
| `AddFacingItem(ctx)` | `ICamIpcLatheContourFacingModelItem` | `TLatheContourCycleType` | `Common`, `Leads`, `OverrideFeeds` |
| `AddTurningItem(ctx)` | `ICamIpcCommonTurningModelItem` | `TLatheContourCycleType` | `Common`, `Leads`, `OverrideFeeds` |
| `AddGroovingItem(ctx)` | `ICamIpcCommonGroovingModelItem` | `TLatheGrooveCycleType` | `Common`, `Leads`, `OverrideFeeds` |
| `AddThreadingItem(ctx)` | `ICamIpcCommonThreadingModelItem` | `TLatheThreadCycleType` | `Common`, `Leads` |
| `AddShapeThreadingItem(ctx)` | `ICamIpcCommonShapeThreadingModelItem` | `TLatheShapeThreadCycleType` | `Common`, `Leads` |

The tabs are read-only properties of the item: `Common` (`ICamIpcLatheCycleCommon`), `Leads` (`ICamIpcLatheCycleLeads`), `OverrideFeeds` (`ICamIpcLatheCycleOverrideFeeds`).

Differences from CAMAPI:

- `SetActiveCycle(CycleType, ctx)` takes a context. `ActiveCycle` returns the marker interface `ICamIpcLatheCycle` (only `GetInstanceId()`); cast it to the cycle interface of the active type: `ICamIpcLatheCycleProfile`, `ICamIpcLatheCycleOffsetRoughing`, `ICamIpcLatheCycleOffsetLegacy`, `ICamIpcLatheCycleRoughingAdvanced`, `ICamIpcLatheCycleRoughing`, `ICamIpcLatheCycleZigzag`, `ICamIpcLatheCycleZigzagToolpath`, `ICamIpcLatheCycleChipBreakingDwell`, `ICamIpcLatheCycleGroove`, `ICamIpcLatheCycleGrooveBackOff`, `ICamIpcLatheCycleThread`, `ICamIpcLatheCycleShapeThread`.
- The CAMAPI record properties (`TLatheStockAllowance`, `TLatheStartPoint`, `TLatheCheckWorkpiece`, `TLatheChipBreaking`, `TLatheApproach`, `TLatheLeadParameters`, …) are `Set…` / `Get…` procedures with the record fields as separate parameters, without a context: `SetRoughStock(Radial, Axial, Profile)` / `GetRoughStock(out Radial, out Axial, out Profile)`, `SetStartPoint` / `GetStartPoint`, `SetCheckWorkpiece` / `GetCheckWorkpiece`, `SetChipBreaking` / `GetChipBreaking`, `SetFinishPassStock` / `GetFinishPassStock`, `SetApproach` / `GetApproach`, `SetEngage` / `GetEngage`, `SetRetract` / `GetRetract`, `SetCompensOnCut` / `SetCompensOffCut` and their getters.
- The tagged-union pairs (`GetRoughStepIsDistance(out Value, ctx)` / `SetRoughStepIsDistance(Value, ctx)` and the like, `GetIsToolAnglesFlat(ctx, out BackClearanceAngle)` / `SetToolAnglesFlat(BackClearanceAngle, ctx)` …) take a context. In the tool-angle getters of `ICamIpcLatheCycleCommon` the context comes **before** the `out` parameters. The variants without a value take only the context: `GetIsToolAnglesOff(ctx)` / `SetToolAnglesOff(ctx)`, the same for `WithoutPlunge` and `Groove` (CAMAPI passes the record `TLatheToolAnglesOff` … there), `GetTraversalFeedIsRapid(ctx)` / `SetTraversalFeedIsRapid(ctx)`, `GetDwellIsOff(ctx)` / `SetDwellIsOff(ctx)`.
- The record parameters keep the IPC names of the IDL, which are not always the record field names: `SetRoughStock(Radial, Axial, Profile)` for `RadialValue`, `AxialValue`, `ProfileValue`, `SetStartPoint(Radial, Axial)` for `RadialIncrement`, `AxialIncrement`. `SetCheckWorkpiece` has a different parameter list on each cycle, after its record (`TLatheCheckWorkpiece`, `TLatheRoughingCheckWorkpiece`, `TLatheGrooveCheckWorkpiece`).
- `ICamIpcLatheCycleThread` and `ICamIpcLatheCycleShapeThread` have `ClearanceStock` (RW, no context), as in CAMAPI. They give `ThreadForm` and `ThreadSequence` (thread), `ThreadForm`, `Roughing` and `Finishing` (shape thread) as **JSON strings**: `SetThreadForm(Value)` / `GetThreadForm()` and so on. The fields are those of the CAMAPI records named in the IDL comments (`TLatheThreadForm`: `Lead`, `ThreadDepth`, `ThreadAngle`, `InclinationAngle`, `Chamfer`, `StartCount`, `StartAngle`; `TLatheThreadSequence`: `SequenceType`, `AngleValue`, `DepthMode`, `BaseDepth`, `FirstCutValue`, `CountValue`, `MinDepth`, `FinishCutCount`, `LastCutValue`; `TLatheShapeThreadForm`: `Lead`, `Chamfer`, `StartCount`, `StartAngle`; `TLatheShapeRoughing`: `Enabled`, `Stock`, `Direction`, `Step`, `Multilayer`; `TLatheShapeFinishing`: `Enabled`, `Step`, `Direction`).

---

## IDL reference

| Interface | Library | GUID |
|-----------|---------|------|
| `ICamIpcNCMaker` | `CAMIPC_NCMaker` | `8f7d03a1-bee1-4f44-8798-deea797ba41f` |
| `ICamIpcMakeCncSettings` | `CAMIPC_NCMaker` | `d23bc04e-f637-4aa6-9dbe-ad80a75d665a` |
| `ICamIpcMakeCncDotnetSettings` | `CAMIPC_NCMaker` | `82cf324d-0b79-4657-8b51-1d939951deb3` |
| `ICamIpcMakeCncSppxSettings` | `CAMIPC_NCMaker` | `aceb72e3-f0a3-4ddb-a9c6-1bec6b8fbe73` |
| `ICamIpcNCMakerCLDataInfo` | `CAMIPC_NCMaker` | `3c9b1a57-6d20-4f8e-9a41-7b5e0c2d84f6` |
| `ICamIpcNCGenerationResults` | `CAMIPC_NCMaker` | `5e74d2b8-0f31-4c96-b8a7-2d63f915ae40` |
| `ICamIpcSimulator` | `CAMIPC_Simulator` | `abb53f60-55a5-4f65-a133-fd32e37bc775` |
| `ICamIpcMcdChannel` | `CAMIPC_Simulator` | `24c97126-cc61-4856-992e-035df76e16b5` |
| `ICamIpcHandlerSimulatorStarted` | `CAMIPC_Simulator` | `926436e9-761a-4509-abfe-04b61fa2e31b` |
| `ICamIpcHandlerSimulatorStopped` | `CAMIPC_Simulator` | `6bca4da9-b7fe-4f76-b123-f3635e3ef4d9` |
| `ICamIpcHandlerSimulatorStoppedWithReason` | `CAMIPC_Simulator` | `af9dc55e-5264-4fe3-9e2f-ba0dea277999` |
| `ICamIpcHandlerSimulatorCursorMoved` | `CAMIPC_Simulator` | `6bcc04cc-5955-45d1-97bd-14a0279cedd1` |
| `ICamIpcCLDReceiver` | `CAMIPC_MCDFormerTypes` | `ea1f4c02-0292-4a97-9c6f-719ffc088f23` |
| `ICamIpcMachineCLDReceiver` | `CAMIPC_MCDFormerTypes` | `d7444cfb-ffe4-40ae-9ece-0b9c559b12d6` |
| `ICamIpcHandlerApplicationMachineCLDataRequested` | `CAMIPC_MCDFormerTypes` | `4b8d61ca-97f2-4e35-b0a6-5d1e8c4f2739` |
| `ICamIpcModelFormer` | `CAMIPC_ModelFormerTypes` | `fb0ad4d1-87fc-4a44-9b34-cdb8f8199d9b` |
| `ICamIpcModelItem` | `CAMIPC_ModelFormerTypes` | `90df04cf-8b1a-4c19-847d-84473c6a64ea` |
| `ICamIpcModelFormerWithFaces` | `CAMIPC_ModelFormerTypes` | `450bc7d7-f75f-4eea-bbd1-816717bbe6c8` |
| `ICamIpcModelFormerWithLevels` | `CAMIPC_ModelFormerTypes` | `fe8a4a8a-8d0b-4de6-afcc-a6e1043ec4e6` |
| `ICamIpcModelFormerWithZones` | `CAMIPC_ModelFormerTypes` | `6cf8367e-feb3-4066-ba73-df66f60add3e` |
| `ICamIpcModelFormerWithCurve2D` | `CAMIPC_ModelFormerTypes` | `7dd5100d-cf82-4acf-af31-dc2b89e39b49` |
| `ICamIpcModelFormerWithCurve5D` | `CAMIPC_ModelFormerTypes` | `40d47f5a-45e8-43a2-bcde-86c1fda8f842` |
| `ICamIpcModelFormerWithHoles` | `CAMIPC_ModelFormerTypes` | `c2e303e5-d44f-434b-bbd4-bea00ce12c2e` |
| `ICamIpcHoleModelItem` | `CAMIPC_ModelFormerTypes` | `6c15591b-b075-4dfb-8293-f09e758f72d0` |
| `ICamIpcHoleThread` | `CAMIPC_ModelFormerTypes` | `54f0f59f-1633-48fc-b76f-15955bf9e558` |
| `ICamIpcModelFormerWithAreas` | `CAMIPC_ModelFormerTypes` | `e1f2a3b4-c5d6-4e7f-8a9b-0c1d2e3f4a5b` |
| `ICamIpcModelFormerWithBoxPrimitives` | `CAMIPC_ModelFormerTypes` | `498a17ef-e0c3-4326-9ff1-d2386f27172a` |
| `ICamIpcBoxPrimitiveModelItem` | `CAMIPC_ModelFormerTypes` | `d2dbc6ed-23e8-4307-925f-36326d9388d2` |
| `ICamIpcSimpleBoxPrimitiveModelItem` | `CAMIPC_ModelFormerTypes` | `b2dfb859-806b-404f-91fe-8a9b0aac038e` |
| `ICamIpcModelFormerWithCylinderPrimitives` | `CAMIPC_ModelFormerTypes` | `182382d6-3566-4c11-aa24-a91cc3108609` |
| `ICamIpcCylinderPrimitiveModelItem` | `CAMIPC_ModelFormerTypes` | `0737c093-71af-4296-b427-1ff9c66d56f5` |
| `ICamIpcSimpleCylinderPrimitiveModelItem` | `CAMIPC_ModelFormerTypes` | `f7ef8aea-b3c9-4eb7-9bdb-22749997b2dd` |
| `ICamIpcLcsModelItem` | `CAMIPC_ModelFormerTypes` | `8b7d2c01-9285-4ae2-af18-bc3162649bbb` |
| `ICamIpcTwoPointsModelItem` | `CAMIPC_ModelFormerTypes` | `3d1e5628-4e0d-41d5-b193-4a34690d64b7` |
| `ICamIpcGeometryGroupModelItem` | `CAMIPC_ModelFormerTypes` | `f9c205b9-6068-4062-858e-13eb67260f20` |
| `ICamIpcFeedPointList` | `CAMIPC_ModelFormerTypes` | `958a4b7e-e9f7-4e09-9e22-b4ae4ecde9f7` |
| `ICamIpcModelFormerWithLatheContouringItems` | `CAMIPC_ModelFormerLatheTypes` | `7043450d-801b-4970-854c-05b107b4c4c2` |
