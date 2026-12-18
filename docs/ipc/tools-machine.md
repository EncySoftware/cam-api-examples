# Tools & Machine — CAMIPC Reference

This document describes the **IPC layer** variants of the Tools & Machine interfaces. The IPC layer (`CAMIPC.*`) is used for out-of-process communication with ENCY CAM. All interfaces mirror their `CAMAPI.*` counterparts but operate over IPC transport.

For full property and method descriptions see the CAMAPI reference: [`docs/api/tools-machine.md`](../api/tools-machine.md). MachineKit files (`.mKit` tool libraries) have their own page: [machine-kit.md](machine-kit.md).

---

## General IPC Differences

Every IPC interface of this domain except `ICamIpcMachiningTool` and the handler interface `ICamIpcHandlerMachinesLibraryCurrentMachineChanged` carries an additional `GetInstanceId()` method that returns the opaque string handle used internally by the IPC message bus. You do not need to call this directly in typical extension code.

Procedures that take an `out TResultStatus` parameter in CAMAPI are replaced in CAMIPC by a `[in, out] struct TExecuteContext*` parameter. The `TExecuteContext` carries both the error status (`ResultStatus`) and the execution settings for the IPC transport — see [connection.md](connection.md#texecutecontext). Two exceptions: the scan and load methods of `ICamIpcMachinesLibrary` take no status at all, and the feeds and speeds calculator had no status in CAMAPI and takes no context over IPC.

Further rules of this domain:

- Several read-only CAMAPI properties are `Get…(ExecuteContext)` functions over IPC (the counters of the machine evaluator). The sections below list them.
- No method of this domain returns `IAsyncResult`. A method that takes a `TExecuteContext` can be sent asynchronously (`ExecuteSettings.Timeout = -1`) and its end awaited with `WaitForAsyncWork` — see [connection.md](connection.md#asynchronous-calls-and-iasyncresult); members without a context have no such settings.
- The .NET helpers live in `CAMIPC.DotnetHelper` as extension methods on `ComWrapper<ICamIpc…>`. A helper that wraps a `TExecuteContext` call passes a fresh default context (a synchronous call) and throws `Exception` with the status description on `rsError`, unless the section says otherwise.
- Enumerations and records are shared with CAMAPI: they come from the `CAMAPI.Machine`, `CAMAPI.MachineConfiguration`, `CAMAPI.Workpiece`, `CAMAPI.ToolAssemblies` and `CAMAPI.Libraries` type libraries and from `STTypes`.

### Where the objects come from

| Object | IPC member | Helper |
|---|---|---|
| `ICamIpcMachiningToolsManager` | `ICamIpcApplication.GetMachiningToolsManager(ctx)` | `appCom.MachiningToolsManager()` |
| `ICamIpcMachiningToolsList` | `ICamIpcProject.ToolsList` | — (`projectCom.InvokeAndWrap(p => p.ToolsList)`) |
| `ICamIpcMachiningTool` | argument of `ICamIpcHandlerTechOperationToolChanged.ToolChanged` | — |
| `ICamIpcMachineInfo` | `ICamIpcProject.MachineInformation`; `ICamIpcMachinesLibrary.CurrentMachine`, `FindMachine`, `LoadMachineFromFile`, `GetMachines` | `libCom.CurrentMachine()`, `libCom.FindMachine(...)`, … |
| `ICamIpcMachine` | `Machine` of `ICamIpcProject`, `ICamIpcSetupStage`, `ICamIpcPartStage`, `ICamIpcTechOperation` | `projectCom.Machine()` |
| `ICamIpcMachineEvaluator` | see [ICamIpcMachineEvaluator](#icamipcmachineevaluator) | |
| `ICamIpcMachineConfiguration` | `ICamIpcTechOperation.MachineConfiguration` | `operationCom.MachineConfiguration()` |
| `ICamIpcMachinesLibrary` | `ICamIpcApplication.MachinesLibrary` | `appCom.MachinesLibrary()` |
| `ICamIpcWorkpieceSetup` | `ICamIpcPartStage.WorkpieceSetup` | — |
| `ICamIpcWorkpieceCoordinateSystem` | `WorkpieceCoordinateSystem` of `ICamIpcPartStage`, `ICamIpcTechOperation` | — |
| `ICamIpcWorkpieceConnector` | `ICamIpcMachine.WorkpieceConnector[Index]` | — |
| `ICamIpcComponentsFramework` | `ICamIpcApplication.ComponentsFramework` | `appCom.ComponentsFramework()` |
| `ICamIpcMachineTools` | `ICamIpcProject.MachineTools` (nil in the classic tools mode) | `projectCom.MachineTools()` |
| `ICamIpcTechOperationWithToolAssembly` | cast of `ICamIpcTechOperation` | `operationCom.AsWithToolAssembly()` |
| `ICamIpcLibraries` | singleton extension `"Extension.Helper.Libraries"` | `appCom.GetLibraries()` |
| `ICamIpcToolCuttingControl` | singleton extension `"Extension.Helper.ToolCutting"` | `appCom.GetToolCuttingControl()` |

---

## ICamIpcMachiningTool

**Library:** `CAMIPC.Tools` (uuid `a8203348-327f-4354-b98d-4fb7ea005329`)
**Interface uuid:** `4819106e-f393-4ad5-9af1-15e2a17b91d8`

A single read-only property `ToolName`. Unlike the other interfaces of this domain it has no `GetInstanceId()`.

`ICamApiMachiningTool` also has `Notes` (R/W) and `GetAssemblyItemsJSON()`; neither is present over IPC. Nothing returns this interface over IPC except the tool-changed event of an operation (`ICamIpcHandlerTechOperationToolChanged.ToolChanged(Tool, JustPropertyChange)`, see [project.md](project.md)).

No .NET helper extension class exists at this layer; use `ComWrapper<ICamIpcMachiningTool>` directly.

---

## ICamIpcMachiningToolInfo

**Library:** `CAMIPC.ToolsList` (uuid `59644b7b-a5c5-4356-b8c7-a5c03db7c55a`)
**Interface uuid:** `2a27b612-a9a8-4e83-a124-438b42ce8d3e`

Exposes the same properties as `ICamApiMachiningToolInfo`:

| Property | Type | Access | Description |
|---|---|---|---|
| `ToolGUID` | `string` | R | Global unique tool identifier |
| `ToolID` | `string` | R | Identifier of the tool unique in the list of tools |
| `ToolCaption` | `string` | R | Display name |
| `ConnectorID` | `string` | RW | Text identifier of the machine connector that contains the tool |
| `MagazineNumber` | `Integer` | R | Number of the magazine that contains the tool |
| `ToolNumber` | `Integer` | R | Tool number inside the CNC controller |
| `FirstCorrectorNumber` | `Integer` | R | First tooling point inside the corrector table of the CNC controller |
| `ToolType` | `string` | R | Type of the tool in terms of the CAM system |
| `ToolProperties` | `ICamIpcXmlPropPointer*` | R | Properties of the tool; the set depends on the tool type |

**Differences from CAMAPI:**

- `ToolProperties` returns `ICamIpcXmlPropPointer*` instead of `IST_XMLPropPointer*`. The IPC XML prop interface is the CAMIPC-specific counterpart and carries the same data over the IPC channel ([application.md](application.md)).
- `ToolEntity` (`ICamApiMachiningTool*`) is **not present** in the IPC interface.
- `GetInstanceId()` is available for transport-level identification.

---

## ICamIpcMachiningToolsList

**Library:** `CAMIPC.ToolsList`
**Interface uuid:** `0e64e645-1d06-4155-bdfe-7343ae13fc1c`

| Member | Type | Description |
|---|---|---|
| `Count` | `Integer` (R) | Number of tools |
| `ToolInfo[Index]` | `ICamIpcMachiningToolInfo*` (IR) | Tool info at index |
| `GetInstanceId()` | `string` | IPC handle |

**Differences from CAMAPI:**

- `IndexOfToolID(toolId)` is **not present** in the IPC interface.
- `GetOperationsUsingTheTool(toolId)` (and `ICamApiMachiningToolOperationsIterator`) is **not present** in the IPC interface.

If you need to search by ID or iterate operations via IPC, retrieve the full list and filter client-side. No helper wraps the list or the tool info; read them through `Invoke`:

```csharp
using var toolsListCom = projectCom.InvokeAndWrap(p => p.ToolsList);
int count = toolsListCom.Invoke(l => l.Count);
for (int i = 0; i < count; i++)
{
    var index = i;
    using var toolInfoCom = toolsListCom.InvokeAndWrap(l => l.ToolInfo[index]);
    string toolId = toolInfoCom.Invoke(t => t.ToolID);
    int toolNumber = toolInfoCom.Invoke(t => t.ToolNumber);
    string caption = toolInfoCom.Invoke(t => t.ToolCaption);
    Console.WriteLine($"T{toolNumber} {caption} (ID {toolId})");
}
```

---

## ICamIpcMachiningToolsManager

**Library:** `CAMIPC.Tools`
**Interface uuid:** `3bbf4605-5649-4a2b-8266-2781f054fec6`

| Method | Signature difference from CAMAPI |
|---|---|
| `OpenExistingLibrary(LibraryPath, ctx)` | Last parameter is `[in, out] TExecuteContext*` instead of `out TResultStatus` |
| `AddToolToProject(LibraryPath, ToolID, ctx)` | Last parameter is `[in, out] TExecuteContext*` instead of `out TResultStatus` |
| `GetInstanceId()` | Additional IPC-only method |

Error handling: inspect `TExecuteContext.ResultStatus` after the call. The helper `appCom.MachiningToolsManager()` only obtains the manager; call both methods through `Invoke`:

```csharp
using var managerCom = appCom.MachiningToolsManager();
managerCom.Invoke(manager =>
{
    var ctx = new TExecuteContext();
    manager.OpenExistingLibrary(libraryPath, ref ctx);
    if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
        throw new Exception(ctx.ResultStatus.Description);

    ctx = new TExecuteContext();
    manager.AddToolToProject(libraryPath, toolId, ref ctx);   // toolId: identifier of the tool in that library
    if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
        throw new Exception(ctx.ResultStatus.Description);
});
```

---

## ICamIpcMachineInfo

**Library:** `CAMIPC.Machine` (uuid `4f4116ff-061a-4cff-8b5f-eda2bd7ea0a4`)
**Interface uuid:** `3882595f-caca-4eeb-95df-5efd0bca9cf6`

Surface is identical to `ICamApiMachineInfo`:

| Property | Description |
|---|---|
| `SchemaFilePath` | Path to machine schema file |
| `XMLNodeName` | ID of the root XML node of the machine inside the schema file |
| `GUID` | Machine schema GUID |
| `MachineCaption` | Display name |
| `MachineTypeName` | Identifier of the machine in the XML |

Additional: `GetInstanceId()`. No helper class; read the properties through `Invoke`:

```csharp
using var machineInfoCom = projectCom.InvokeAndWrap(p => p.MachineInformation);
string caption = machineInfoCom.Invoke(m => m.MachineCaption);
string schemaFile = machineInfoCom.Invoke(m => m.SchemaFilePath);
```

---

## ICamIpcMachine

**Library:** `CAMIPC.Machine`
**Interface uuid:** `13b47db3-8362-4292-8310-09ccfe1bd991`
**Helper:** `MachineHelper`

| Member | Difference from `ICamApiMachine` |
|---|---|
| `XMLNodeName`, `GUID`, `MachineCaption` (R) | Same |
| `XMLProp` (R) | Returns `ICamIpcXmlPropPointer*`. Helper `machineCom.XMLProp()`. Changes reach the built machine after `ICamIpcProject.LoadMachineFromXmlProp(ctx)` |
| `CreateEvaluator()` | Returns `ICamIpcMachineEvaluator*`. Helper `machineCom.CreateEvaluator()` |
| `WorkpieceConnectorsCount` (R) / `WorkpieceConnector[Index]` (IR) | Same; returns `ICamIpcWorkpieceConnector*` (index `0..WorkpieceConnectorsCount-1`) |
| `LoadFromOperationXml(XmlProp, ctx)` | Takes `ICamIpcXmlPropPointer*` and `[in, out] TExecuteContext*` |
| `ToolPieceConnectorsCount` / `ToolPieceConnector` | **Not present** in IPC interface |

`LoadFromOperationXml` reloads the machine object alone. For a structural change made through `XMLProp` (a machine configuration selector that adds or removes a turn table, a tailstock and the like) call `ICamIpcProject.LoadMachineFromXmlProp(ctx)`: it also rebuilds the initial machine state, the operation enability, the toolpath and the simulation ([project.md](project.md)).

Tool connector enumeration is not available over IPC; use the CAMAPI layer (in-process) if you need it. `ICamIpcMachiningToolInfo.ConnectorID` (R/W) still names the machine connector that holds a tool.

---

## ICamIpcMachineEvaluator

**Library:** `CAMIPC.Machine`
**Interface uuid:** `18cc27d0-9d02-4ad6-9c97-2a9a8862991a`
**Helper:** `MachineEvaluatorHelper`

The IPC evaluator carries the full kinematic API of `ICamApiMachineEvaluator` — solving positions, matrices, axes, feed, spindle and coolant state, robot flips and rails ([semantics](../api/tools-machine.md#icamapimachineevaluator)). Over IPC every method takes `[in, out] TExecuteContext*`, and the read-only CAMAPI properties are functions:

| CAMAPI property | CAMIPC function |
|---|---|
| `AxisCount` | `GetAxisCount(ctx)` |
| `ChannelCount` | `GetChannelCount(ctx)` |
| `ActiveSpindleIndex` | `GetActiveSpindleIndex(ctx)` |
| `SpindleCount` | `GetSpindleCount(ctx)` |
| `NextPosOutOfLimits` | `GetNextPosOutOfLimits(ctx)` |
| `IsRobot` | `GetIsRobot(ctx)` |
| `RailCount` | `GetRailCount(ctx)` |

`TCPMEnabled` stays a read/write property without a context.

### Where an evaluator comes from

| Source | Helper | Notes |
|---|---|---|
| `ICamIpcMachine.CreateEvaluator()` | `machineCom.CreateEvaluator()` | Your own kinematic solver. Seed it with the state of an operation — axes, flips, robot mode, setup CS, external axes — through `operationCom.InitMachineEvaluator(evalCom)` before `CalcNextPos5D`, otherwise it solves with default flips and a disabled positioner. That helper throws on `rsError` |
| `ICamIpcMcdChannel.GetMachineEvaluator(ctx)` | `channelCom.MachineEvaluator()` | Live evaluator at the simulation cursor of a channel ([nc-simulation.md](nc-simulation.md#icamipcmcdchannel--simulation-channels)). Reflects the last simulated frame — read it on a paused or stepped cursor. Its mutating methods act on the live simulation machine state |
| `ICamIpcApplicationMainForm.GetGlobalMachineEvaluator(ctx)` | `mainFormCom.GetGlobalMachineEvaluator()` | The machine as it is shown in the main window; its axes move with the simulation. Shared with the application: read from it, do not move its axes. Fails when the project has no machine to show |
| `ICamIpcMachineCLDReceiver.GetMachineEvaluator()` | `receiverCom.MachineEvaluator()` | The live evaluator of an operation that makes machine CLData; valid for the duration of the solver call only ([nc-simulation.md](nc-simulation.md#icamipcmachinecldreceiver--machine-side-receiver)) |

An evaluator of your own is also what the [redundant axes optimizer](project.md#redundant-axes-optimizer--icamipcredundantaxesoptimizer) of an operation puts into a machine pose.

### Helper methods

The IPC helper names differ from the CAMAPI ones (`AbsoluteMatrix()` here, `GetAbsoluteMatrix()` there).

| Helper method | Returns | Raw member |
|---|---|---|
| `CalcNextPos5D(TST5DPoint p, bool alternate, bool checkAllVariants, bool ignoreRailsLimits)` | `bool` | `CalcNextPos5D` |
| `CalcNextPos(TST5DPoint p, bool alternate, bool checkAllVariants, bool ignoreRailsLimits)` | `bool` | `CalcNextPos` (5D point and AngleAroundTool) |
| `CalcNextPos6D(TST3DMatrix matrix, bool alternate, bool checkAllVariants)` | `bool` | `CalcNextPos6D` |
| `NextPosOutOfLimits()` | `bool` | `GetNextPosOutOfLimits` |
| `PutNextPosInLimits()` | `bool` | `PutNextPosInLimits` |
| `SetNextPos(bool rotaryOnly)` | `void` | `SetNextPos` |
| `AbsoluteMatrix()` | `TST3DMatrix` | `GetAbsoluteMatrix` — tool CS relative to the workpiece (geometric) CS |
| `NcToGeom(TST3DMatrix)` / `GeomToNc(TST3DMatrix)` | `TST3DMatrix` | `NCToGeom` / `GeomToNC` |
| `WorldWorkpieceConnectorMatrix(int index)` | `TST3DMatrix` | `GetWorldWorkpieceConnectorMatrix` |
| `TcpmEnabled()` / `SetTcpmEnabled(bool)` | `bool` | `TCPMEnabled` |
| `CurrentWorkpieceCSWorldMatrix()` | `TST3DMatrix` | `GetCurrentWorkpieceCSWorldMatrix` — depends on the TCPM mode |
| `CurrentWorkpieceCSMatrix()` | `TST3DMatrix` | `GetCurrentWorkpieceCSMatrix` — relative to the workpiece connector |
| `CurrentWorkpieceCSID()` | `string` | `GetCurrentWorkpieceCSID`, `"G54"` for example |
| `AxisCount()` | `int` | `GetAxisCount` |
| `AxisInfo(int index)` | `TCamApiMachineAxisInfo` | `GetAxisInfo` |
| `AxisValue(int index)` / `SetAxisValue(int index, double value)` | `double` | `GetAxisValue` / `SetAxisValue` |
| `AxisDefined(int index)` / `SetAxisDefined(int index, bool defined)` | `bool` | `GetAxisDefined` / `SetAxisDefined` |
| `ChannelCount()` / `ChannelFeed(int channelIndex)` | `int` / `TCamApiChannelFeedState` | `GetChannelCount` / `GetChannelFeed` |
| `ChannelCoolant(int channelIndex)` | `TCamApiChannelCoolantState` | `GetChannelCoolant` — coolant state of the channel ([semantics](../api/tools-machine.md#feed-spindles-and-coolant)) |
| `ActiveSpindleIndex()` / `SpindleCount()` / `SpindleSpeed(int spindleIndex)` | `int` / `int` / `TCamApiSpindleSpeedState` | `GetActiveSpindleIndex` / `GetSpindleCount` / `GetSpindleSpeed` |
| `IsRobot()` | `bool` | `GetIsRobot` |
| `Flip(TCamApiRobotFlip)` / `SetFlip(TCamApiRobotFlip, bool)` | `bool` | `GetFlip` / `SetFlip` |
| `RailCount()` / `RailControlMode(int index)` / `SetRailControlMode(int index, TCamApiRailControlMode)` | `int` / `TCamApiRailControlMode` | `GetRailCount` / `GetRailControlMode` / `SetRailControlMode` |

> A `true` from `CalcNextPos*` only says a solution was found; `NextPosOutOfLimits()` tells whether an axis, a robot joint or a positioner axis of it is beyond its limit. Check it before `SetNextPos`.

### Example — point the tool axis of an operation and store the pose

```csharp
using var machineCom = projectCom.Machine();
using var evaluatorCom = machineCom.CreateEvaluator();
using var machineConfigCom = operationCom.MachineConfiguration();

// seed the evaluator with the state of the operation: flips, robot mode, setup CS, external axes
operationCom.InitMachineEvaluator(evaluatorCom);

var target = new TST5DPoint
{
    P = evaluatorCom.AbsoluteMatrix().vT,   // keep the tool tip
    n = toolAxis                            // new tool direction (TST3DPoint)
};

if (evaluatorCom.CalcNextPos5D(target, false, false, true) && !evaluatorCom.NextPosOutOfLimits())
{
    evaluatorCom.SetNextPos(false);                                   // without it the previous pose is stored
    machineConfigCom.SetToolOrientationFromEvaluator(evaluatorCom);   // store the pose into the operation
}
```

The in-process counterpart of this flow is [`FullWorkflow/ToolOrientationFromFacesNet/project/main/ToolOrientationAligner.cs`](../../FullWorkflow/ToolOrientationFromFacesNet/project/main/ToolOrientationAligner.cs).

---

## ICamIpcMachineConfiguration

**Library:** `CAMIPC.MachineConfiguration` (uuid `c34915c6-39e9-441d-a5bc-96c842c3ca51`)
**Interface uuid:** `687f5a11-67c1-4f1e-b259-26436fa703f5`
**Helper:** `MachineConfigurationHelper`

Surface matches `ICamApiMachineConfiguration` with the following differences:

- `SetAxesValues(MachineEvaluator, RotaryAxesOnly, ctx)` — the last parameter is `[in, out] TExecuteContext*` and the evaluator parameter type is `ICamIpcMachineEvaluator*`.
- `SetToolOrientationFromEvaluator(MachineEvaluator, ctx)` — the same change of parameters. It stores the pose the evaluator holds into the operation, indexing the axes that carry the tool orientation (the programmatic equivalent of picking a face in "Setup tab / Tool orientation"); unlike `SetAxesValues` it defines the axes from scratch, so it works on an operation created programmatically. Feed it an evaluator seeded with `InitMachineEvaluator` and solved with `CalcNextPos5D` + `SetNextPos`.
- `GetInstanceId()` is available.

All flip, axis, robot and per-operation limit properties are present with the same semantics as CAMAPI and take **no** `TExecuteContext`: `FlipsCount`, `FlipId[Index]`, `FlipCaption[Index]`, `FlipEnabled[Index]` (RW), `AxesCount`, `AxisId[Index]`, `AxisAvailable[Index]`, `AxisDefined[Index]` (RW), `AxisValue[Index]` (RW), `GetAxisIndexOf(AxisId)` (-1 when the axis is not in the configuration), `RobotRailsCount`, `RobotTableAxesCount`, `RobotRailMoveEnabled[Index]` (RW), `RobotTableMoveEnabled[Index]` (RW), `GetRobot6thAxisControl()`, `GetRobotRotaryTable()`.

The helper covers only part of it: `SetToolOrientationFromEvaluator(evalCom)`, `AxisAvailable(index)`, `RobotRailsCount()`, `RobotTableAxesCount()`, `RobotRailMoveEnabled(index)` / `SetRobotRailMoveEnabled(index, value)`, `RobotTableMoveEnabled(index)` / `SetRobotTableMoveEnabled(index, value)`, `Robot6thAxisControl()`, `RobotRotaryTable()`. Read flips, axes and limits and call `SetAxesValues` through `Invoke`:

```csharp
using var machineConfigCom = operationCom.MachineConfiguration();

// axis value by ID; no context for the indexed properties
machineConfigCom.Invoke(config =>
{
    int index = config.GetAxisIndexOf("B");   // -1 when the axis is not in the configuration
    if (index >= 0)
    {
        config.AxisDefined[index] = true;
        config.AxisValue[index] = 45.0;
    }
});

// all axis values from the current position of an evaluator
machineConfigCom.Invoke(config =>
{
    var ctx = new TExecuteContext();
    config.SetAxesValues(evaluatorCom.Instance, true, ref ctx);   // true: rotary axes only
    if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
        throw new Exception(ctx.ResultStatus.Description);
});
```

### Per-operation axis limits

Mirrors the CAMAPI properties ([`../api/tools-machine.md`](../api/tools-machine.md#per-operation-axis-limits)).
All three are indexed by axis, read/write, and take **no** `TExecuteContext`:

| Property | Type | Description |
|---|---|---|
| `AxisLimitsEnabled[index]` | `boolean` | `true` — the limits below apply; `false` — inherited from the parent |
| `AxisLimitMin[index]` | `double` | Lower limit, degrees for rotary axes and mm for linear |
| `AxisLimitMax[index]` | `double` | Upper limit, same units |

> The bounds are only honoured while `AxisLimitsEnabled[index]` is `true`.

### Robot 6th axis control and rotary table

`GetRobot6thAxisControl()` and `GetRobotRotaryTable()` return nil when they do not apply to the operation (helpers: null wrapper, check `IsNull`). Both mirror their CAMAPI counterparts ([robot settings](../api/tools-machine.md#robot-external-axes-and-orientation-control)); every setter takes `TExecuteContext`, the `Is…` readers and the properties do not.

| Interface | uuid | Members | Helper |
|---|---|---|---|
| `ICamIpcMachineConfigurationRobot6thAxisControl` | `61697d9f-e8e7-45c4-9f85-035ef6c8f56e` | `Mode` (R); `SetModeVector(VecType, ctx)`, `SetModeVectorCustom(CustomVec, ctx)`, `SetModeToolPath(Angle, TangentApproxType, TangentApproxValue, ctx)`, `SetModePoint(PointType, ctx)`, `SetModePointCustom(CustomPoint, ctx)`, `SetLeadDir(Enabled, DirType, ctx)`, `SetLeadDirCustom(Enabled, FromPoint, ToPoint, ctx)`; `IsVector`, `IsVectorCustom`, `IsToolPath`, `IsPoint`, `IsPointCustom`, `IsLeadDir`, `IsLeadDirCustom` (out parameters) | `MachineConfigurationRobot6thAxisControlHelper` — same method names, `Mode()` for the property |
| `ICamIpcMachineConfigurationRobotRotaryTable` | `c7a169a3-3ac1-4e6e-bb8a-e007212fb0d5` | The "Align tool" of the setup tab. `PositioningMode` (R); `SetVec(VecType, PositioningMode, ctx)`, `SetVecCustom(CustomVec, PositioningMode, ctx)`, `SetPositioningMode(Mode, ctx)`; `IsVec`, `IsVecCustom` (out parameters) | `MachineConfigurationRobotRotaryTableHelper` — same method names, `PositioningMode()` for the property |

---

## ICamIpcMachinesLibrary

**Library:** `CAMIPC.MachinesLibrary` (uuid `10bb7587-a67a-4374-8b5f-c28dbe5a045f`)
**Interface uuid:** `90bf22a4-5253-46d1-af7f-32e92ef5319b`
**Helper:** `MachinesLibraryHelper`

| Member | Helper | Notes |
|---|---|---|
| `CurrentMachine` (R) | `CurrentMachine()` | Returns `ICamIpcMachineInfo*` |
| `FindMachine(Guid, FilePath, TypeName)` | `FindMachine(Guid guid, string filePath, string typeName)` | Parameter names are capitalized vs. CAMAPI but semantics are identical |
| `LoadMachineFromFile(SchemaFilePath, TypeName)` | `LoadMachineFromFile(string schemaFilePath, string typeName)` | Loads a schema file outside the scan folders; `""` as the type picks the first machine type in the file |
| `GetMachines()` | `EnumerateMachines()` | `ICamIpcMachineInfoIterator` (uuid `1e8a4c73-9d52-4f16-8b3a-6c7d0e9f2a41`: `Next()`, `Current()`, `Reset()`, `GetInstanceId()`); the helper disposes each wrapper on the next step |
| `GetScanFolders()` | `ScanFolders()` | `IListString*` |
| `AddScanFolder(Path)` / `RemoveScanFolder(Path)` / `Rescan()` | same names | User scan folders persist across restarts |
| `GetInstanceId()` | — | IPC-only |

**Differences from CAMAPI:**

- `LoadMachineFromFile`, `GetMachines`, `GetScanFolders`, `AddScanFolder`, `RemoveScanFolder` and `Rescan` take neither `out TResultStatus` nor a `TExecuteContext` — no status comes back.
- `RegisterHandler` / `UnregisterHandler` are **not present**, and no helper subscribes to the machine change. The handler interface of the event, `ICamIpcHandlerMachinesLibraryCurrentMachineChanged.CurrentMachineChanged(HandlerIdent, Machine)` (uuid `5b3e90d7-1a64-4cf8-b2e5-7d04a91c6f52`), is defined in this library; `Machine` is nil when the project is left without a machine. Handlers for events of the CAM application are registered through `ICamIpcApplication.RegisterHandler` ([application.md](application.md)).

To apply a found machine, pass it to `appCom.SetActiveProjectMachine(machineInfo)` — the helper takes the raw `ICamIpcMachineInfo`, not a wrapper — or call `projectCom.SetMachine(guid, filePath, typeName)` ([project.md](project.md)):

```csharp
using var libCom = appCom.MachinesLibrary();
using var machineInfoCom = libCom.FindMachine(machineGuid, "", "");
if (!machineInfoCom.IsNull)
    machineInfoCom.Invoke(machineInfo => appCom.SetActiveProjectMachine(machineInfo));
```

---

## ICamIpcWorkpieceCoordinateSystem

**Library:** `CAMIPC.Workpiece` (uuid `72a43f75-bda8-42c4-aac5-ff106e77c2e7`)
**Interface uuid:** `5cb4785f-ffdd-4388-b51d-58991080d88b`

| Member | Difference from `ICamApiWorkpieceCoordinateSystem` |
|---|---|
| `CoordinateSystemName` | Read-only property (`propertyR`) — **write is not available as a property** |
| `SetCoordinateSystemName(Value, TExecuteContext*)` | Separate mutating procedure with IPC execute context; the value is the name of an existing coordinate system of the project |
| `GetInstanceId()` | IPC-only |

All other members (`ID`, `Mode`, `Offset`) are read/write properties, identical to CAMAPI ([modes](../api/tools-machine.md#coordinate-system-modes-tcamapiworkpiececoordinatesystemmode)).

---

## ICamIpcWorkpieceSetup

**Library:** `CAMIPC.Workpiece`
**Interface uuid:** `29dc5fee-a89a-4650-853a-b7ddb03a5347`

Surface is identical to `ICamApiWorkpieceSetup` with the addition of `GetInstanceId()`. All three properties (`MachineSideConnectorIndex`, `WorkpieceSideCoordinateSystemName`, `Offset`) are read/write.

---

## ICamIpcWorkpieceConnector

**Library:** `CAMIPC.Workpiece`
**Interface uuid:** `dd26492b-28ab-4468-b10f-e487e7151253`

Single `Name` property (read-only, not unique), plus `GetInstanceId()`. Semantics identical to `ICamApiWorkpieceConnector`.

Note: In CAMIPC, `ICamIpcWorkpieceConnector` is defined in `CAMIPC.Workpiece`, whereas in CAMAPI it is defined in `CAMAPI.Machine`. There is no IPC-layer tool connector interface — `ICamApiToolConnector` has no CAMIPC equivalent.

```csharp
// workpiece setup and coordinate system of the first part stage
var ctx = new TExecuteContext();
using var pslCom = technologistCom.InvokeAndWrap(t => t.GetPartAndStageList(ref ctx));
using var partStageCom = pslCom.InvokeAndWrap(psl => psl.GetPartStage(0, 0));

using var setupCom = partStageCom.InvokeAndWrap(ps => ps.WorkpieceSetup);
setupCom.Invoke(setup => setup.MachineSideConnectorIndex = 0);

using var wcsCom = partStageCom.InvokeAndWrap(ps => ps.WorkpieceCoordinateSystem);
wcsCom.Invoke(wcs => wcs.Offset = new TST3DPoint { X = -100, Y = -60, Z = 0 });
```

**Full working example:** [`ApplicationNet/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../ApplicationNet/FullWorkflow3DProject/project/main/TechnologyHelper.cs) (`SetupStage`).

---

## Tool assemblies — CAMIPC.ToolAssemblies

**Library:** `CAMIPC.ToolAssemblies` (uuid `2ac82922-ca34-4aab-a369-3e204e5118e3`)
**Helper:** `ToolAssembliesHelper` (one class for all interfaces below; the method names are those of the CAMAPI helper)

Component libraries (kits) and the tool assemblies installed in the machine magazines of a project — the advanced tools mode. Every interface mirrors its `ICamApi…` counterpart of `CAMAPI.ToolAssemblies`; semantics, enumerations (`TCamApiComponentLibraryKind`, `TCamApiToolComponentKind`) and the rules of `InstallTool` and `ImportGTC` are in [`../api/tools-machine.md`](../api/tools-machine.md#tool-assemblies).

| Interface | uuid |
|---|---|
| `ICamIpcComponentsFramework` | `90b4e0be-a12e-4b34-bcd4-e5c199ad550d` |
| `ICamIpcComponentLibraryManager` | `c694f5d7-b713-4f1e-a445-21e806987924` |
| `ICamIpcComponentLibraryInfo` | `b573db97-7f9c-46d8-8b8d-94441c7d7a7f` |
| `ICamIpcComponentLibrary` | `38abf0de-c684-4e7f-a095-adaa9c6f6755` |
| `ICamIpcToolComponent` | `70994ed8-5d30-43d5-8199-d6c978c33bf2` |
| `ICamIpcToolComponentList` | `ee905d93-74e5-4b26-864b-9468aff58938` |
| `ICamIpcMachineTools` | `551f9f9b-f2f2-4216-af24-a0843cf7dff3` |
| `ICamIpcToolMagazine` | `c9625728-5fd7-4f62-a06d-d079f91dd39b` |
| `ICamIpcMachineToolNode` | `8ce8c78c-9251-49ae-9215-e7145950cc26` |
| `ICamIpcGTCImportResult` | `05a15a79-12c6-4bb2-9afd-43a313c92740` |
| `ICamIpcTechOperationWithToolAssembly` | `aae8da4e-8b90-41e8-afdc-6db85d2e7a29` |

**Differences from CAMAPI:**

- Every method that has `out TResultStatus` in CAMAPI takes `[in, out] TExecuteContext*` instead. The properties stay properties without a context: `ID`, `LibraryPath` (component); `Name`, `Path`, `Kind`, `IsReadOnly` (library); `Name`, `Path` (library info); `LibraryManager` (framework); `Count`, `Item[Index]` (component list); `NodeID` (tool node); `ToolNodeID` (operation); `ComponentsLibrary`, `Components`, `ToolsCount`, `Tool[Index]` (import result). `ICamIpcGTCImportResult.GetInstallErrors()` takes no context, as in CAMAPI.
- Every interface has `GetInstanceId()`.
- `InstallTool` takes `ICamIpcToolComponent*` and `IListString*` preferences; the helpers take `ComWrapper<ICamIpcToolComponent>` and `IEnumerable<string>?` and build the lists themselves.
- `ICamIpcToolComponent.GetParameters` gives the same keys as `ICamIpcMachineKit.GetParameters` ([machine-kit.md](machine-kit.md)).
- `ICamIpcComponentLibrary.GetKit(ctx)` → `ICamIpcMachineKit*` (helper `libraryCom.GetKit()`) is the kit of the library for editing its components and connections: the session the library window and the tool search use, so they see every change at once. Read-only when the library is; not available for the machine kit (`ICamIpcMachineTools.GetMachineKit`, helper `MachineKit()`). Editing it: [machine-kit.md](machine-kit.md#4-the-kit-of-a-registered-library).

**Entry points:**

| IPC member | Helper | Description |
|---|---|---|
| `ICamIpcApplication.ComponentsFramework` | `appCom.ComponentsFramework()` | Component libraries and tool assemblies of the application |
| `ICamIpcApplication.CreateNewProjectInToolsMode(AdvancedTools, ctx)` | `appCom.CreateNewProjectInToolsMode(bool advancedTools)` | Closes the current project and creates a new one in the given tools mode. `rsError` (the helper throws) when the advanced mode is asked and the machine of the new project has no kit |
| `ICamIpcProject.MachineTools` | `projectCom.MachineTools()` | Tools installed in the machine magazines; nil — null wrapper (`IsNull`) — in the classic tools mode |
| cast of `ICamIpcTechOperation` | `operationCom.AsWithToolAssembly()` | The operation seen through its tool assembly; null wrapper when the operation does not support it |

**Helper methods:**

| Interface | Helper methods |
|---|---|
| `ICamIpcComponentsFramework` | `LibraryManager()`, `CreateLibrary(string path)` |
| `ICamIpcComponentLibraryManager` | `Libraries()`, `IndexOfPath(string path)` |
| `ICamIpcComponentLibraryInfo` | `IsComponentLibraryEnabled()`, `SetComponentLibraryEnabled(bool enabled)`, `Open()` |
| `ICamIpcComponentLibrary` | `Components()`, `ImportGTC(string fileName)`, `GetKit()` |
| `ICamIpcToolComponent` | `ComponentCaption()`, `ComponentKind()`, `ComponentToolType()`, `ComponentDiameter()`, `ComponentWorkingLength()`, `ComponentPlugCode()`, `ComponentParameters()`, `ComponentParameter(string key)`, `ComponentOverhang()` |
| `ICamIpcMachineTools` | `MachineKit()`, `Magazines()`, `InstallTool(toolCom, string magazineName = "", int position = -1, IEnumerable<string>? preferredAdapters = null, IEnumerable<string>? preferredLibraries = null, bool allowUnknownAdapter = false)`, `ChangePosition(int toolNodeID, int position)`, `DeleteTool(int toolNodeID)`, `ToolOperations(int toolNodeID)`, `FindTools(string toolType = "", double diameterMin = 0, double diameterMax = 0, string nameContains = "")`, `ImportGTC(string packagePath, string libraryPath = "", string magazineName = "")` |
| `ICamIpcToolMagazine` | `ToolMagazineName()`, `ToolMagazineCaption()`, `IsUnlimited()`, `FirstFreePosition()`, `Tools()` |
| `ICamIpcMachineToolNode` | `ToolNodeCaption()`, `ToolNodeMagazineName()`, `ToolNodePosition()`, `ToolNodeComponent()`, `Adapters()` |
| `ICamIpcGTCImportResult` | `ComponentsLibrary()`, `Components()`, `Tools()`, `InstallErrors()` |
| `ICamIpcTechOperationWithToolAssembly` | `SetTool(int toolNodeID)`, `InstallTool(toolCom, IEnumerable<string>? preferredAdapters = null, IEnumerable<string>? preferredLibraries = null, bool allowUnknownAdapter = false)`, `ClearTool()` |

Raw properties without helpers (`ID`, `LibraryPath`, `Name`, `Path`, `Kind`, `IsReadOnly`, `NodeID`, `ToolNodeID`) are read through `Invoke`.

**Wrapper lifetime** is the same as in CAMAPI: `Libraries()`, `Components()` of a library, `Magazines()` and `Tools()` are lazy enumerations that create a new wrapper for every item and never dispose it — dispose each one yourself. The lists returned by `FindTools`, `ImportGTC` and `Components()` of an import result hold wrappers you own as well.

```csharp
using var machineToolsCom = projectCom.MachineTools();
if (machineToolsCom.IsNull)
    throw new InvalidOperationException("The project is in the classic tools mode");

using var operationToolCom = operationCom.AsWithToolAssembly();
if (operationToolCom.IsNull)
    throw new InvalidOperationException("The operation has no tool assembly");

// tools D10 of the machine kit and of the enabled libraries
var found = machineToolsCom.FindTools(diameterMin: 9.9, diameterMax: 10.1);
try
{
    var millCom = found.FirstOrDefault(c => c.ComponentKind() == TCamApiToolComponentKind.tckMillTool);
    if (millCom != null)
    {
        int nodeId = operationToolCom.InstallTool(millCom, allowUnknownAdapter: true);
        Console.WriteLine($"{millCom.ComponentCaption()} installed as node {nodeId}");
    }
}
finally
{
    foreach (var componentCom in found)
        componentCom.Dispose();
}
```

The in-process counterpart: [`ToolAssemblies/LibraryToolForOperationNet/project/main/LibraryToolForOperation.cs`](../../ToolAssemblies/LibraryToolForOperationNet/project/main/LibraryToolForOperation.cs).

---

## Libraries and thread libraries — CAMIPC.Libraries

**Library:** `CAMIPC.Libraries` (uuid `77a02f41-b1d1-4ba4-83f3-da252e588525`)
**Helpers:** `LibrariesHelper`, `LibraryHelper`, `ThreadLibraryHelper`, `ThreadHelper`

The lists of libraries of CAM (tool, thread and auxiliary libraries) and the rows of thread libraries; lengths are in project units, angles in degrees. The interfaces mirror `CAMAPI.Libraries` — semantics and the enumerations `TCamApiLibraryKind`, `TCamApiThreadType`, `TCamApiThreadOrientation`, `TCamApiThreadPitchKind` are in [`../api/tools-machine.md`](../api/tools-machine.md#libraries-and-thread-libraries).

| Interface | uuid | Members |
|---|---|---|
| `ICamIpcLibraries` | `c2f8af16-163d-4878-af2d-a13f767d4c1c` | `GetLibraries(Kind, ctx)` → `ICamIpcLibraryIterator*` |
| `ICamIpcLibraryIterator` | `66568369-4990-4c99-8ec3-bbd334919f55` | `Next()`, `Current()` (nil when there are no libraries), `Reset()` |
| `ICamIpcLibrary` | `36fba250-9d4f-413b-b967-cfbd1ed6cf8a` | `Kind`, `FileName`, `Name`, `IsReadOnly`, `IsCurrent` (R) |
| `ICamIpcThreadLibrary` | `bf307f64-f037-4b64-b334-c23c69cccc5c` | Cast of a library of kind `clkThreads`; `GetThreads(ctx)` → `ICamIpcThreadIterator*` |
| `ICamIpcThreadIterator` | `b772d733-7ff3-4c4a-9a99-672495a114da` | `Next()`, `Current()` (nil when the library has no threads), `Reset()` |
| `ICamIpcThread` | `f3d90496-32bd-4e16-a911-d4df5b59a8e6` | `Name`, `ThreadType`, `NominalDiameter`, `OuterDiameter`, `InnerDiameter`, `PitchKind`, `Pitch`, `ThreadsPerInch`, `StartCount`, `ProfileAngle`, `InclinationAngle`, `TaperAngle`, `Orientation`, `HoleDiameter` (R) |

**Differences from CAMAPI:**

- Obtain `ICamIpcLibraries` with `appCom.GetLibraries()` — the singleton extension `"Extension.Helper.Libraries"` taken through `IIpcExtensionManager.GetSingletonExtension` of your application connection. The CAMAPI helper `LibrariesHelper.GetSingleton()` has no IPC equivalent.
- `GetLibraries` and `GetThreads` take `[in, out] TExecuteContext*` instead of `out TResultStatus`; the iterators and the properties take none.
- Every interface has `GetInstanceId()`.

The helper names are the CAMAPI ones: `EnumerateLibraries(TCamApiLibraryKind kind)`, `Kind()`, `FileName()`, `Name()`, `IsReadOnly()`, `IsCurrent()`, `AsThreadLibrary()` (null wrapper for a library of another kind), `EnumerateThreads()`, and one `ThreadHelper` method per thread property. `EnumerateLibraries` and `EnumerateThreads` throw on error and dispose each wrapper on the next step of the enumeration: use it inside the loop; a wrapper kept after it (`ToList()`) holds a released object.

What `GetThreads` sees: CAM reads the file on the first request and keeps the library in memory — the threads include the unsaved edits of the thread library window, and a change of the file made outside CAM is not seen while the library stays loaded. It fails when a thread has a type or an orientation this interface does not know.

```csharp
using var librariesCom = appCom.GetLibraries();

foreach (var libraryCom in librariesCom.EnumerateLibraries(TCamApiLibraryKind.clkThreads))
{
    Console.WriteLine($"{libraryCom.Name()}{(libraryCom.IsCurrent() ? " (current)" : "")}: {libraryCom.FileName()}");

    using var threadLibraryCom = libraryCom.AsThreadLibrary();
    if (threadLibraryCom.IsNull)
        continue;

    foreach (var threadCom in threadLibraryCom.EnumerateThreads())
        Console.WriteLine($"  {threadCom.Name()}: D={threadCom.NominalDiameter()}, P={threadCom.Pitch()}");
}
```

---

## Feeds and speeds calculator — CAMIPC.ToolCutting

**Library:** `CAMIPC.ToolCutting` (uuid `0a9690d7-e8f6-41fa-8405-9f96de652987`)
**Helpers:** `ToolCuttingControlHelper`, `ToolCuttingLibLocalServerHelper`

Mirrors only the **calculation part** of the CAMAPI calculator ([`../api/tools-machine.md`](../api/tools-machine.md#feeds-and-speeds-calculator)). No member takes a `TExecuteContext`.

| Interface | uuid | Members |
|---|---|---|
| `ICamIpcToolCuttingControl` | `e11c3961-b949-4ea2-bc54-6d278a1b2660` | `GetInstanceId()`, `ToolCuttingLibLocalServer` (R) |
| `ICamIpcToolCuttingLibLocalServer` | `d7c70de1-ec2a-4ebf-9fe2-76741d30677d` | `GetInstanceId()`, `WorkpieceMaterialCount()`, `GetWorkpieceMaterialID(ind)`, `GetIsWorkpieceMaterialCategory(ind)`, `GetWorkpieceMaterialName(ind)`, `ToolMaterialCount()`, `GetToolMaterialID(ind)`, `GetToolMaterialCode(ind)`, `GetToolMaterialName(ind)`, `CutMethodsCount()`, `GetCutMethodsID(ind)`, `GetCutMethodsName(ind)`, `GetMillFeedSpeed(CutMethodInd, WorkMatInd, ToolMatType, ToolGradeID, Diam, Len, Construction, Depth, Step, out Feed, out Speed)` |

- Obtain the calculator with `appCom.GetToolCuttingControl()` — the singleton extension `"Extension.Helper.ToolCutting"` cast to `ICamIpcToolCuttingControl` — and its library with `controlCom.ToolCuttingLibLocalServer()`.
- **Not available over IPC:** the calculator window (`CreateToolCuttingForm`, `ICAMAPI_ToolCuttingDialog`), the window of workpiece materials, the callbacks, and the other members of the CAMAPI library (library files, ISO subgroups, brands and grades, coatings, coolants, machining data). Without the grade list, pass an empty grade (any).
- **Lists are indexed from 1, and the calculation takes the IDs of the items, not their indices.** The helper names are the CAMAPI ones and differ from the raw ones: `WorkpieceMaterialCount()`, `GetWorkpieceMaterialId(index)`, `GetWorkpieceMaterialName(index)`, `GetIsWorkpieceMaterialCategory(index)`, `ToolMaterialCount()`, `GetToolMaterialId(index)`, `GetToolMaterialCode(index)`, `GetToolMaterialName(index)`, `CutMethodsCount()`, `GetCutMethodId(index)`, `GetCutMethodName(index)`, `GetMillFeedSpeed(cutMethodId, workpieceMaterialId, toolMaterialId, gradeId, diameter, length, construction, depth, step, out feed, out cuttingSpeed)`.

`GetMillFeedSpeed` takes construction 0 any, 1 solid, 2 indexable, depth `ap` and step `ae` in mm; the coolant is any. It returns `cuttingSpeed` Vc in m/min and `feed` — fz in mm for milling, feed per revolution in mm for drilling and turning cut methods; `false` when the library has no data for the input.

```csharp
using var calculatorCom = appCom.GetToolCuttingControl();
using var libraryCom = calculatorCom.ToolCuttingLibLocalServer();

int cutMethodId = libraryCom.GetCutMethodId(1);        // lists are indexed from 1
int toolMaterialId = libraryCom.GetToolMaterialId(1);
int workpieceMaterialId = 0;
for (int i = 1; i <= libraryCom.WorkpieceMaterialCount(); i++)
{
    if (libraryCom.GetIsWorkpieceMaterialCategory(i))
        continue;                                       // a category row, not a material
    workpieceMaterialId = libraryCom.GetWorkpieceMaterialId(i);
    break;
}

double diameter = 10;
int flutes = 4;
if (libraryCom.GetMillFeedSpeed(cutMethodId, workpieceMaterialId, toolMaterialId, "", diameter, 50, 0, 2, 5,
        out double feedPerTooth, out double cuttingSpeed))
{
    double spindleSpeed = cuttingSpeed * 1000 / (Math.PI * diameter);   // n = Vc * 1000 / (pi * D)
    double feedrate = feedPerTooth * flutes * spindleSpeed;             // F = fz * Z * n
    Console.WriteLine($"Vc={cuttingSpeed} m/min, fz={feedPerTooth} mm, n={spindleSpeed:0}, F={feedrate:0}");
}
```

---

## Summary of IPC Limitations

| Feature | Available in CAMAPI | Available in CAMIPC |
|---|---|---|
| Full tool info (all properties) | Yes | Yes (except `ToolEntity`) |
| `Notes` / `GetAssemblyItemsJSON` of a machining tool | Yes | No — only `ToolName` |
| `IndexOfToolID` | Yes | No — filter client-side |
| Operations-using-tool iterator | Yes | No (in the advanced tools mode: `ICamIpcMachineTools.GetToolOperations`) |
| Tool connector enumeration | Yes | No |
| Machine kinematic evaluator | Yes | Yes — counters are `Get…(ctx)` functions |
| `AxisAvailable` on configuration | Yes | Yes |
| Machines library events (`RegisterHandler`) | Yes | No |
| Status of the machines library scan and load calls | `out TResultStatus` | None |
| XML prop write on machine | Yes | Yes (via `ICamIpcXmlPropPointer`) |
| `CoordinateSystemName` as writable property | Yes | No — use `SetCoordinateSystemName` procedure |
| Tool assemblies | Yes | Yes |
| Libraries and thread libraries | Yes | Yes |
| Feeds and speeds calculation | Yes | Yes |
| Feeds and speeds window, callbacks, other library lists | Yes | No |

---

## Related Examples

| Example | Layer | Shows |
|---|---|---|
| [`ApplicationNet/FullWorkflow3DProject/project/main/TechnologyHelper.cs`](../../ApplicationNet/FullWorkflow3DProject/project/main/TechnologyHelper.cs) | IPC | Workpiece setup and workpiece CS of a part stage |
| [`ProjectMachine/MachinePropsChangeNet/project/main/ExtensionMachinePropsChange.cs`](../../ProjectMachine/MachinePropsChangeNet/project/main/ExtensionMachinePropsChange.cs) | CAMAPI | Machine XML properties and connectors |
| [`FullWorkflow/ToolOrientationFromFacesNet/project/main/ToolOrientationAligner.cs`](../../FullWorkflow/ToolOrientationFromFacesNet/project/main/ToolOrientationAligner.cs) | CAMAPI | Evaluator, flips, `SetToolOrientationFromEvaluator` |
| [`ToolAssemblies/LibraryToolForOperationNet/project/main/LibraryToolForOperation.cs`](../../ToolAssemblies/LibraryToolForOperationNet/project/main/LibraryToolForOperation.cs) | CAMAPI | Tool assemblies: find a library tool and install it for an operation |
