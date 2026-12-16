# MachineKit Files — CAMAPI Reference

> Create, open and edit tool library files (`.mKit`) from an extension: components (tools, adapters, custom tools), standalone connections, numeric parameters, plug and sockets, imported models and their recognition. Works on files, not on the tool library window or the project.

**Namespace:** `CAMAPI.MachineKit`
**Helper:** `MachineKitHelper` (`CAMAPI.DotnetHelper`); the accessor `GetMachineKitManager` is in `ApplicationHelper`
**Over IPC:** the same API with the same helper names — see [`../ipc/machine-kit.md`](../ipc/machine-kit.md)
**Example:** [`MachineKit/ExtensionMachineKitNet`](../../MachineKit/ExtensionMachineKitNet/project/main/MachineKitExample.cs)

---

## Table of Contents

1. [What a session is](#1-what-a-session-is)
2. [ICamApiMachineKitManager](#2-icamapimachinekitmanager)
3. [Session state and lifecycle](#3-session-state-and-lifecycle)
4. [Components and connections](#4-components-and-connections)
5. [Parameters, codes and options](#5-parameters-codes-and-options)
6. [Plug and sockets](#6-plug-and-sockets)
7. [Models and recognition](#7-models-and-recognition)
8. [Enum reference](#8-enum-reference)
9. [Full example](#9-full-example)
10. [Errors](#10-errors)
11. [Pitfalls](#11-pitfalls)

---

## 1. What a session is

- `CreateKit` and `OpenKit` give an `ICamApiMachineKit` — an editing session for one `.mKit` file. Every change stays in memory until `Save`.
- A session is detached: it is not connected to the tool library window, to a project or to a machine. A saved file is not registered in the library catalog and is not added to the project. There is no `SaveAs`.
- Files with constructions are not supported: `OpenKit` rejects them, as well as files of a newer format version.
- Components, connections and model resources are addressed by **local IDs** — GUID strings (`{...}`; accepted without braces too). The empty string means "no ID". A local ID stays the same after `Save` and `OpenKit`.
- `GetRemoteID` returns the origin/revision ID. It may change after editing and does not replace the local ID.
- Every call must run on the CAM application thread. In `IExtensionUtility.Run` and the other entry points ENCY calls you on it; a WPF window on its own thread must marshal the calls back.
- The helpers throw `InvalidOperationException` with the ENCY message when a call fails; `Try*` variants return `false` and the status instead. See [§10](#10-errors).

---

## 2. ICamApiMachineKitManager

Factory of sessions. One manager per call site; dispose it.

```csharp
using CAMAPI.MachineKit;
using CAMAPI.DotnetHelper;

using var applicationCom = ComWrapper.Create(context.CamApplication);
using var manager = applicationCom.GetMachineKitManager();   // ComWrapper<ICamApiMachineKitManager>
```

| Helper method | Returns | Description |
|---|---|---|
| `GetMachineKitManager()` on `ComWrapper<ICamApiApplication>` | `ComWrapper<ICamApiMachineKitManager>` | The manager of `.mKit` sessions |
| `CreateKit(fileName)` | `ComWrapper<ICamApiMachineKit>` | New empty kit in memory. The extension is `.mKit`, the folder exists, the file does not exist yet; `Save` creates it |
| `OpenKit(fileName, readOnly = true)` | `ComWrapper<ICamApiMachineKit>` | Open an existing file. Read-only by default — pass `false` to edit |
| `GetSupportedComponentTypes()` | `IReadOnlyList<TMachineKitComponentType>` | Component types `CreateComponent` accepts |
| `GetSupportedConnectionTypes()` | `IReadOnlyList<TMachineKitConnectionType>` | Connection types `CreateConnection` accepts |

> **Direct access (IDL):** `ICamApiApplication.GetMachineKitManager(out ResultStatus)`; `ICamApiMachineKitManager.CreateKit(FileName, out ResultStatus)`, `OpenKit(FileName, ReadOnly, out ResultStatus)`, `GetSupportedComponentTypes(out ResultStatus)` → `ICamApiMachineKitComponentTypes` (`Count`, `Get(Index, out ResultStatus)`), `GetSupportedConnectionTypes(out ResultStatus)` → `ICamApiMachineKitConnectionTypes`.

---

## 3. Session state and lifecycle

| Helper method | Returns | Description |
|---|---|---|
| `FileName()` | `string` | Path of the `.mKit` file |
| `IsReadOnly()` | `bool` | The session cannot be changed: opened read-only, or the file itself is read-only |
| `IsModified()` | `bool` | There are unsaved changes. Also `true` when the session fails to tell |
| `IsClosed()` | `bool` | `true` after `Close` |
| `Save()` | `void` | Write the session to its file. For a kit from `CreateKit` it never overwrites a file that appeared at the path meanwhile |
| `Reload()` | `void` | Re-read the last saved state, discarding unsaved changes. The session stays open. Fails for a new kit before its first `Save` |
| `Close()` | `void` | Discard unsaved changes and end the session. Never saves |

> **Direct access (IDL):** `FileName`, `IsReadOnly`, `IsModified` and `IsClosed` are read-only properties of `ICamApiMachineKit`. Every other helper of this page calls the `ICamApiMachineKit` method of the same name, which ends with `out ResultStatus`; the `Try*` helpers call the method of the name without `Try`. In the IDL no parameter has a default value, `CreateComponentFromModel` and `CreateComponentWithModel` always have `out RecognitionStatus` before `out ResultStatus`, a source kit is an `ICamApiMachineKit` and list results are `IListString` (`CAMAPI.Generic.List`).

- `Close` and `Dispose` are separate: `Close` ends the session, `Dispose` releases the wrapper. Neither saves.
- `Save` writes a temporary file next to the target, checks that it loads and only then replaces the target; a failed `Save` leaves the old file.
- `Save` of an opened kit fails when the file on disk changed after `OpenKit` (or after the last `Save` / `Reload`) — for example, another session saved it — and when the file was deleted. `Reload` drops your unsaved changes; make them again and save.

```csharp
using var kit = manager.OpenKit(kitPath, readOnly: false);
kit.SetName(componentId, "Renamed");
if (kit.IsModified())
    kit.Save();
kit.Close();
```

---

## 4. Components and connections

| Helper method | Returns | Description |
|---|---|---|
| `GetComponents()` | `IReadOnlyList<string>` | Snapshot of local component IDs |
| `GetConnections()` | `IReadOnlyList<string>` | Snapshot of local connection IDs |
| `GetName(id)` / `SetName(id, name)` | `string` / `void` | Display name of a component or a connection |
| `GetRemoteID(id)` | `string` | Origin/revision ID; may change after editing |
| `CreateComponent(type, name = "")` | `string` | New component of a type from `GetSupportedComponentTypes`; its parameters get the defaults of the type. Returns the local ID |
| `TryCreateComponent(type, name, out id, out status)` | `bool` | The same without throwing |
| `GetComponentType(id)` | `TMachineKitComponentType` | Type of the component |
| `GetToolSubtype(id)` | `TMachineKitComponentType` | Type of the actual cutting part (custom mill) or insert (custom turning tool); `mkctNone` for a component that is not a tool |
| `CreateConnection(type, name = "")` | `string` | New standalone connection of a type from `GetSupportedConnectionTypes` |
| `GetConnectionType(id)` | `TMachineKitConnectionType` | Type of the connection |
| `DeleteComponent(id)` | `void` | Delete a component |
| `DeleteConnection(id)` | `void` | Delete a connection. Fails while a component still uses it; nothing is deleted in cascade |
| `CopyFrom(source, id)` | `string` | Clone a component or connection of another kit with everything it depends on. Returns the new local ID; the copy and its dependencies get new local and revision IDs |
| `ImportConnection(source, id)` | `void` | Copy a connection of another kit keeping its local ID. Fails when this kit already has that ID |
| `SyncConnection(source, sourceId, id)` | `void` | Replace the definition of connection `id` with connection `sourceId` of another kit; `id` stays |

- `CopyFrom`, `ImportConnection` and `SyncConnection` take a source session from `CreateKit` / `OpenKit`; it may be read-only and must stay open during the call. Components of internal classes outside `TMachineKitComponentType` cannot be copied.
- Calling `CopyFrom` again makes one more copy; it does not update the previous one. The copied model does not depend on the source session, even before the destination is saved.
- `GetToolSubtype` of a custom turning tool is the insert family (`mkctSingleEndInsert` … `mkctTurnedDoubleEndInsert`); the holder family is the `HolderType` option ([§5](#5-parameters-codes-and-options)).

```csharp
using var library = manager.OpenKit(libraryPath);                    // read-only source
using var kit = manager.OpenKit(kitPath, readOnly: false);
foreach (var id in library.GetComponents())
{
    if (library.GetComponentType(id) == TMachineKitComponentType.mkctEndMill)
        kit.CopyFrom(library, id);                                   // the mill with its connections
}
kit.Save();
kit.Close();
library.Close();
```

---

## 5. Parameters, codes and options

### Numeric parameters

| Helper method | Returns | Description |
|---|---|---|
| `GetParameters(id)` | `IReadOnlyList<string>` | Keys of the numeric parameters of a component or connection: stable names, not inspector captions |
| `GetParameter(id, key)` | `double` | Value in the units of the definition, with no UI unit conversion |
| `SetParameter(id, key, value)` | `void` | Set a value. A component applies its constraints at once and updates the values computed from it |

- Lengths are in mm. The `Angle` of a conical mill is in degrees.
- A value must be finite and fit a single-precision float; an unknown key is an error.
- A component checks each `SetParameter` against its current values, so the order matters: set lengths before the diameters that depend on them (see the sleeve in [§9](#9-full-example)). Unset parameters keep the defaults of the type.
- A connection takes only positive dimensions; the `Angle` of a cone connection is below 180 degrees.
- The key list is a snapshot: read it again after `SetComponentOption` or `RecognizeGeometry`.
- There is no descriptor API (captions, units, limits, defaults): discover keys with `GetParameters` and read the value back after `SetParameter`.
- The tool-assembly API reads the same keys: `ICamApiToolComponent.GetParameters` / `GetParameter` (`CAMAPI.ToolAssemblies`) report components of registered libraries and of the machine kit of a project with the keys `ICamApiMachineKit.GetParameters` gives.

Keys used in the example:

| Component / connection | Keys |
|---|---|
| `mktCylinder` connection | `Diameter` |
| `mkctSleeve` | `BarLength`, `TotalLength`, `FlangeDiameter`, `Diameter`, `HoleDiameter` |
| `mkctConicalMill` | `Length`, `ShoulderLength`, `WorkingLength`, `Diameter`, `Angle` |
| Custom turning tool, keys of its insert | `NoseRadius`, `InsertThickness`, `FocusPointX/Y/Z`; single-end inserts add `CutAngle`, `InsertSize`, `Qr`; round inserts use `KAPR` |

The insert of a custom turning tool has no ID of its own: its parameters are read and set by the ID of the tool.

### Connection codes

| Helper method | Returns | Description |
|---|---|---|
| `GetConnectionCode(id)` / `SetConnectionCode(id, code)` | `string` / `void` | Mating code of a connection |

### Structural options

Options are non-numeric choices that change the structure of a component.

| Helper method | Returns | Description |
|---|---|---|
| `GetComponentOptions(id)` | `IReadOnlyList<string>` | Option keys the component has |
| `GetComponentOptionValues(id, key)` | `IReadOnlyList<string>` | Allowed values: stable tokens, not captions |
| `GetComponentOption(id, key)` | `string` | Current value |
| `SetComponentOption(id, key, value)` | `void` | Change the option and normalize the parameters. Does not run recognition |

| Option | Where |
|---|---|
| `ToolType` | Custom mill: the type of its cutting part |
| `UseCuttingProfileForSimulation` | Custom mill: `true` / `false` |
| `HolderType`, `InsertType` | Custom turning tool: holder family and insert class |
| `Hand` | Components with a hand; axial tools have `Right` / `Left` |
| `IsRotary` | Rotary components: `true` / `false` |

Not every component has every option: ask `GetComponentOptions` first.

```csharp
var choices = kit.GetComponentOptionValues(turningId, "InsertType");
kit.SetComponentOption(turningId, "InsertType", choices[0]);
var keys = kit.GetParameters(turningId);   // read again: the insert changed
```

---

## 6. Plug and sockets

A component has one plug (the connection it is mounted by) and sockets declared by its type (where other components mount). Both refer to connections of the same kit.

| Helper method | Returns | Description |
|---|---|---|
| `GetPlug(componentId)` | `string` | Connection of the plug, or `""` |
| `SetPlug(componentId, connectionId)` | `void` | Assign a connection; `""` clears the plug |
| `GetSockets(componentId)` | `IReadOnlyList<string>` | Socket keys declared by the component type — not captions, not GUIDs |
| `GetSocketConnections(componentId, socketId)` | `IReadOnlyList<string>` | Connections assigned to a socket |
| `SetSocket(componentId, socketId, connectionId)` | `void` | Replace the socket list with one connection; `""` clears it |
| `AddSocketConnection(componentId, socketId, connectionId)` | `void` | Add a connection; a duplicate is not added |
| `RemoveSocketConnection(componentId, socketId, connectionId)` | `void` | Remove a connection; one that is not in the list is an error |

Assigning never creates a connection: create it with `CreateConnection` (or copy it) first. Recognition looks for existing connections too and does not create new ones.

```csharp
var shank = kit.CreateConnection(TMachineKitConnectionType.mktCylinder, "Shank D32");
kit.SetParameter(shank, "Diameter", 32);
kit.SetPlug(sleeve, shank);
kit.SetSocket(sleeve, kit.GetSockets(sleeve)[0], shank);
```

---

## 7. Models and recognition

Supported model files: `.step`, `.stp`, `.iges`, `.igs`. The kit keeps its own copy of the model: the source file is not needed after the import.

### Creating a component from a model

| Helper method | Returns | Description |
|---|---|---|
| `CreateComponentWithModel(type, name, fileName, runRecognition = false)` | `string` | Import a model as a component of the given family: `mkctFlexAdapter`, `mkctCustomMillTool` or `mkctCustomTurnTool`. The family never changes |
| `CreateComponentWithModel(type, name, fileName, runRecognition, out recognition)` | `string` | The same with the recognition outcome |
| `TryCreateComponentWithModel(type, name, fileName, runRecognition, out id, out recognition, out status)` | `bool` | The same without throwing |
| `CreateComponentFromModel(name, fileName[, out recognition])` | `string` | Import without choosing a family: recognition always runs and picks the family |
| `TryCreateComponentFromModel(name, fileName, out id, out recognition, out status)` | `bool` | The same without throwing |
| `RecognizeGeometry(componentId)` | `TMachineKitRecognitionStatus` | Recognize the stored model again; keeps the local ID, user plug/socket assignments and edited matrices |

| Call | Result |
|---|---|
| `CreateComponentFromModel(name, path)` | Recognition always runs; the family is chosen by it |
| `CreateComponentWithModel(family, …, runRecognition: true)` | Family fixed; the data inside it is recognized (for a custom mill — its cutting part) |
| `CreateComponentWithModel(family, …, runRecognition: false)` | Import only; family fixed |
| `RecognizeGeometry(id)` | Recognition again on the stored model |

The call result and the recognition outcome are separate. A call succeeds with `mrsPartial` or `mrsNotRecognized` too, and then the component has the visible model and default parameters. When the call fails, ignore the recognition value.

| `TMachineKitRecognitionStatus` | Meaning |
|---|---|
| `mrsNotRequested` (0) | Recognition did not run |
| `mrsRecognized` (1) | Everything the family needs was recognized. Does not promise that connections were assigned |
| `mrsPartial` (2) | Some facts were recognized, not the full set |
| `mrsNotRecognized` (3) | Nothing required was recognized; the model and the defaults stay |

```csharp
if (kit.TryCreateComponentWithModel(TMachineKitComponentType.mkctCustomMillTool, "Custom mill",
        modelPath, true, out var mill, out var recognition, out var status))
    Console.WriteLine($"recognition {recognition}, cutting part {kit.GetToolSubtype(mill)}");
else
    Console.WriteLine($"not imported: {status.Description}");
```

### Working with the model of a component

| Helper method | Returns | Description |
|---|---|---|
| `SetComponentModel(componentId, fileName)` | `void` | Replace the model. ID, name, parameters, connections and model matrix stay; recognition does not run |
| `TrySetComponentModel(componentId, fileName, out status)` | `bool` | The same without throwing |
| `GetComponentModel(componentId)` | `string` | ID of the model resource, or `""` |
| `GetModelParts(componentId)` | `IReadOnlyList<string>` | Paths of the bodies of the current model. Read again after `SetComponentModel` |
| `GetModelPartRole(componentId, partPath)` | `TMachineKitModelPartRole` | Role of a body |
| `SetModelPartRole(componentId, partPath, role)` | `void` | Change the role of a whole body. Other components sharing the model are not affected |
| `GetModelBodyCount(componentId)` | `int` | Number of non-empty bodies of the model; loads the model |
| `GetModelMatrix(componentId)` / `SetModelMatrix(componentId, matrix)` | `TST3DMatrix` / `void` | Model-to-component matrix. Translation in mm, independent of plug/socket placement |

- Roles: a custom tool takes `mprHolder` and `mprInsert` (the whole model starts as `mprInsert`); a flex adapter takes `mprGeometry` only. An unknown path or a role the component does not take is an error.
- The matrix must be rigid and right-handed: orthonormal basis, determinant `+1`, `A = B = C = 0`, `D = 1`, tolerance `1e-6`. Scale, mirror, shear and projection are rejected. The matrix does not move the model vertices.
- Changing parameters of a custom tool does not deform its imported model.

```csharp
kit.SetComponentModel(mill, replacementPath);
var recognition = kit.RecognizeGeometry(mill);   // only when the new model must be recognized

var matrix = kit.GetModelMatrix(mill);
matrix.vT.Z = 20;
kit.SetModelMatrix(mill, matrix);
```

---

## 8. Enum reference

The numeric values are fixed; new values are only appended.

### TMachineKitComponentType

| Value | Names |
|---|---|
| 0 | `mkctNone` — no cutting or insert part: `GetToolSubtype` of a component that is not a tool |
| 1 | `mkctUnknown` — type not recognized |
| 2–16 | `mkctEndMill`, `mkctSphericalMill`, `mkctTorusMill`, `mkctDoubleRadiusMill`, `mkctLimitedDoubleRadiusMill`, `mkctConicalMill`, `mkctLimitedConicalMill`, `mkctNegativeRadiusMill`, `mkctEngraver`, `mkctDrill`, `mkctReamer`, `mkctSpotDrill`, `mkctCenterDrill`, `mkctCountersink`, `mkctCounterbore` |
| 17–31 | `mkctBoringBar`, `mkctTap`, `mkctSlotMill`, `mkctLollipopMill`, `mkctBarrelMill`, `mkctLensBarrelMill`, `mkctBackBoringBar`, `mkctFlatTipCountersink`, `mkctDovetailMill`, `mkctPilotCounterbore`, `mkctIndexableChamferMill`, `mkctProbe`, `mkctTwoAngleMill`, `mkctTaperBarrelMill`, `mkctSharpChamferMill` |
| 32–37 | `mkctThreadMill`, `mkctRoundedChamferMill`, `mkctStageDrill`, `mkctRoundGrooveMill`, `mkctKnife`, `mkctSawBlade` |
| 38–46 | `mkctJet`, `mkctTaperJet`, `mkctPlasmaJet`, `mkctLaserBeam`, `mkctFullConeSpray`, `mkctHollowConeSpray`, `mkctEllipticFlatFanSpray`, `mkctEllipticLinearFanSpray`, `mkctRectangularFlatFanSpray` |
| 47–48 | `mkctSingleVacuumGripper`, `mkctEmptyGripper` |
| 49–56 | `mkctExternalTurn`, `mkctBoringTurn`, `mkctExternalThreadingTurn`, `mkctInternalThreadingTurn`, `mkctExternalGroovingTurn`, `mkctInternalGroovingTurn`, `mkctFaceGroovingTurn`, `mkctProbingTurn` |
| 57–60 | Inserts of a custom turning tool, returned by `GetToolSubtype` only: `mkctSingleEndInsert`, `mkctDoubleEndInsert`, `mkctRoundInsert`, `mkctTurnedDoubleEndInsert` |
| 61–70 | Adapters and custom components: `mkctSleeve`, `mkctConeAdapter`, `mkctColletAdapter`, `mkctRotaryAdapter`, `mkctFlexAdapter`, `mkctUnknownAdapter`, `mkctCustomBlock`, `mkctCustomInsertAdapter`, `mkctCustomMillTool`, `mkctCustomTurnTool` |

`mkctNone`, `mkctUnknown` and the insert types are never accepted for creation. Ask `GetSupportedComponentTypes` for the creatable list instead of hard-coding it.

The probe tools are `mkctProbe` (28) and `mkctProbingTurn` (56); the measuring cycles of a probing operation are described in [probing.md](probing.md).

### TMachineKitConnectionType

| Value | Name |
|---|---|
| 0 | `mktUnknown` — returned by queries, not accepted for creation |
| 1 | `mktCylinder` |
| 2 | `mktCone` |
| 3 | `mktSphere` |
| 4 | `mktRectangle` |
| 5 | `mktKeywayCylinder` |
| 6 | `mktPlus` |
| 7 | `mktRotaryProfile` |
| 8 | `mktShapeProfile` |
| 9 | `mktCapto` |

### TMachineKitRecognitionStatus

See [§7](#7-models-and-recognition).

### TMachineKitModelPartRole

| Value | Name | Meaning |
|---|---|---|
| 0 | `mprGeometry` | Geometry of a general component (flex adapter) |
| 1 | `mprHolder` | Holder part of a custom tool |
| 2 | `mprInsert` | Insert part of a custom tool |

---

## 9. Full example

A utility extension creates a kit with a connection, a sleeve, a conical mill and a custom mill from a STEP model, saves it and reads it back. Shortened from [`MachineKitExample.cs`](../../MachineKit/ExtensionMachineKitNet/project/main/MachineKitExample.cs).

```csharp
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.MachineKit;

public static void Run(ComWrapper<ICamApiApplication> applicationCom, string kitPath, string modelPath,
    TextWriter output)
{
    using var manager = applicationCom.GetMachineKitManager();

    // CreateKit needs an existing folder and no file at the path
    Directory.CreateDirectory(Path.GetDirectoryName(kitPath)!);
    if (File.Exists(kitPath))
        File.Delete(kitPath);

    using (var kit = manager.CreateKit(kitPath))
    {
        var shank = kit.CreateConnection(TMachineKitConnectionType.mktCylinder, "Shank D32");
        kit.SetParameter(shank, "Diameter", 32);
        kit.SetConnectionCode(shank, "CYL-32");

        // Lengths before diameters: each value is checked against the constraints of the sleeve
        var sleeve = kit.CreateComponent(TMachineKitComponentType.mkctSleeve, "Sleeve D32");
        kit.SetParameter(sleeve, "BarLength", 50);
        kit.SetParameter(sleeve, "TotalLength", 80);
        kit.SetParameter(sleeve, "FlangeDiameter", 40);
        kit.SetParameter(sleeve, "Diameter", 32);
        kit.SetParameter(sleeve, "HoleDiameter", 20);
        kit.SetPlug(sleeve, shank);
        kit.SetSocket(sleeve, kit.GetSockets(sleeve)[0], shank);

        var mill = kit.CreateComponent(TMachineKitComponentType.mkctConicalMill, "Conical mill D12");
        kit.SetParameter(mill, "Length", 60);
        kit.SetParameter(mill, "ShoulderLength", 30);
        kit.SetParameter(mill, "WorkingLength", 20);
        kit.SetParameter(mill, "Diameter", 12);
        kit.SetParameter(mill, "Angle", 10);

        if (!kit.TryCreateComponentWithModel(TMachineKitComponentType.mkctCustomMillTool,
                "Custom mill from STEP", modelPath, true, out _, out var recognition, out var status))
            output.WriteLine($"Model is not imported: {status.Description}");

        kit.Save();
        kit.Close();
    }

    using var opened = manager.OpenKit(kitPath);   // read-only
    foreach (var component in opened.GetComponents())
    {
        output.WriteLine($"{opened.GetName(component)}: {opened.GetComponentType(component)}");
        foreach (var key in opened.GetParameters(component))
            output.WriteLine($"  {key} = {opened.GetParameter(component, key)}");
    }
    opened.Close();
}
```

The extension calls it inside `IExtensionUtility.Run`, writes the message of an `InvalidOperationException` into the report it shows in a message box, and turns any other exception into `rsError` — see [`ExtensionMachineKit.cs`](../../MachineKit/ExtensionMachineKitNet/project/main/ExtensionMachineKit.cs). The full example also lists the supported types and writes the plug, sockets and parameters of every component it reads back.

---

## 10. Errors

- Raw COM calls return `TResultStatus`; never let an exception cross back into ENCY ([error-handling.md](../general/error-handling.md)).
- Every helper — including `GetMachineKitManager`, `CreateKit`, `OpenKit` and the list readers — throws `InvalidOperationException` with the ENCY message when ENCY returns `rsError`. A wrapper whose call failed is released before the throw.
- `Try*` variants exist only for `CreateComponent`, `CreateComponentFromModel`, `CreateComponentWithModel` and `SetComponentModel`. They return `false` and the status instead of throwing.
- A `Try*` result says whether the call succeeded, not how well the model was recognized: check `recognition` separately.

---

## 11. Pitfalls

- **Nothing is saved implicitly.** `Close`, `Dispose` and an exception before `Save` all drop the changes made in memory.
- **`CreateKit` on an existing file fails.** Delete the old file first or open it with `OpenKit(path, readOnly: false)`.
- **`OpenKit` is read-only by default.** Editing calls on a read-only session fail. A file with the read-only attribute always opens read-only.
- **Two sessions on one file.** The second `Save` fails because the file changed under it; ENCY does not merge the edits.
- **Snapshots.** `GetComponents`, `GetParameters`, `GetSockets`, `GetModelParts` return copies; read them again after the kit changed.
- **Order of `SetParameter`.** A component checks every value against its current values at once; set the values others depend on first.
- **Large kits are slow.** Opening and saving a kit of hundreds of MB takes tens of seconds.
- **No library registration.** To use the file in ENCY, open it in the tool library; the API does not add it to the catalog or to the project.

---

## Related Examples

| Example | Location | Topics covered |
|---|---|---|
| MachineKit file API | [`MachineKit/ExtensionMachineKitNet/`](../../MachineKit/ExtensionMachineKitNet/project/main/README.md) | Utility extension: `GetMachineKitManager`, `GetSupportedComponentTypes` / `GetSupportedConnectionTypes`, `CreateKit`, a cylinder connection with its code, a sleeve with plug and socket, a conical mill, a custom mill imported from STEP with recognition (`TryCreateComponentWithModel`), `Save` / `Close`, read-only `OpenKit` and reading back names, types, plugs, sockets and parameters |
