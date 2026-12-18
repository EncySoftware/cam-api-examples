# MachineKit Files — ENCY CAM IPC

This document describes the IPC (out-of-process) variant of the MachineKit file API: a standalone `.exe`
creates, opens and edits `.mKit` files, and the component libraries registered in ENCY, through a running ENCY
instance.

**Read the CAMAPI reference first:** [`../api/machine-kit.md`](../api/machine-kit.md). The behaviour, the
rules and the helper method names are the same; this document covers only the differences.

---

## 1. Overview of IPC differences

| CAMAPI interface | CAMIPC interface |
|---|---|
| `ICamApiMachineKitManager` | `ICamIpcMachineKitManager` |
| `ICamApiMachineKit` | `ICamIpcMachineKit` |
| `ICamApiMachineKitComponentTypes` | `ICamIpcMachineKitComponentTypes` |
| `ICamApiMachineKitConnectionTypes` | `ICamIpcMachineKitConnectionTypes` |

- **Namespaces:** interfaces are in `CAMIPC.MachineKit`; the enums (`TMachineKitComponentType`,
  `TMachineKitConnectionType`, `TMachineKitRecognitionStatus`, `TMachineKitModelPartRole`) are shared with CAMAPI
  and stay in `CAMAPI.MachineKit`. Import both.
- **Two kinds of session**, as in CAMAPI: a kit of its own from `ICamIpcMachineKitManager` (`CreateKit`, `OpenKit`),
  and the kit of a registered library from `ICamIpcComponentLibrary.GetKit` ([§4](#4-the-kit-of-a-registered-library)).
- **Helper:** `CAMIPC.DotnetHelper.MachineKitHelper` has every method of the CAMAPI helper with the same name,
  parameters and results, including the `Try*` variants and the placement of the plug and sockets (`GetPlugMatrix` /
  `SetPlugMatrix`, `GetSocketMatrix` / `SetSocketMatrix`, `GetPlugOrigin` / `SetPlugOrigin`, `GetSocketOrigin` /
  `SetSocketOrigin`; `TST3DMatrix` and `TST3DPoint` of `STTypes`). It throws `InvalidOperationException` the same
  way. The accessor `GetKit()` of a library is in `ToolAssembliesHelper`, as in CAMAPI.
- **TExecuteContext:** every method that takes `out TResultStatus` in CAMAPI takes `[in, out] TExecuteContext*`
  (`ref TExecuteContext` in C#) instead, in the same last place: in `CreateComponentFromModel` and
  `CreateComponentWithModel` it follows `out RecognitionStatus`. The helpers create the context and check
  `ResultStatus` for you. The properties `FileName`, `IsReadOnly`, `IsModified`, `IsClosed` and `Count` take no
  context. List results stay `IListString` (`CAMAPI.Generic.List`).
- **GetInstanceId():** every interface adds `GetInstanceId(): string` for IPC routing; you do not call it.
- **Threading:** call from any thread of your application; ENCY runs each call on its own main thread.
- **Sources of `CopyFrom`, `ImportConnection`, `SyncConnection`:** an `ICamIpcMachineKit` opened through the same
  ENCY connection.

---

## 2. Obtaining the manager

`ICamIpcApplication.GetMachineKitManager(ref TExecuteContext)` mirrors
`ICamApiApplication.GetMachineKitManager(out TResultStatus)`. The helper is in `CAMIPC.DotnetHelper.ApplicationHelper`.
The manager makes kits of their own and does not register files in the library catalog; `OpenKit` of the file of a
registered library gives only a read-only snapshot of the file ([§4](#4-the-kit-of-a-registered-library)).

```csharp
using CAMAPI.MachineKit;      // enums
using CAMAPI.ResultStatus;    // TResultStatus of the Try* variants
using CAMIPC.DotnetHelper;
using CAMIPC.MachineKit;      // ICamIpcMachineKit*

// appCom: ComWrapper<ICamIpcApplication>, see connection.md
using var manager = appCom.GetMachineKitManager();   // ComWrapper<ICamIpcMachineKitManager>
```

---

## 3. Typical flow

The code is the CAMAPI code with the IPC wrappers:

```csharp
using var manager = appCom.GetMachineKitManager();

string sleeve;
using (var kit = manager.CreateKit(kitPath))           // folder exists, file does not
{
    var shank = kit.CreateConnection(TMachineKitConnectionType.mktCylinder, "Shank D32");
    kit.SetParameter(shank, "Diameter", 32);
    kit.SetConnectionCode(shank, "CYL-32");

    sleeve = kit.CreateComponent(TMachineKitComponentType.mkctSleeve, "Sleeve");
    kit.SetParameter(sleeve, "TotalLength", 120);
    kit.SetPlug(sleeve, shank);
    kit.SetSocket(sleeve, kit.GetSockets(sleeve)[0], shank);

    kit.Save();
    kit.Close();
}

using var opened = manager.OpenKit(kitPath);           // read-only
Console.WriteLine($"{opened.GetName(sleeve)}: TotalLength = {opened.GetParameter(sleeve, "TotalLength")}");
foreach (var id in opened.GetConnections())
    Console.WriteLine($"{opened.GetName(id)}: {opened.GetConnectionType(id)}, code {opened.GetConnectionCode(id)}");
opened.Close();
```

`GetComponents`, `GetParameters`, `GetSockets` and the other list readers return `IReadOnlyList<string>`
snapshots, as in CAMAPI. The local IDs stay the same after `Save` and `OpenKit`.

> **Direct access (IDL):** `kit.Invoke(k => { var ctx = new TExecuteContext(); var id = k.CreateComponent(type, name, ref ctx); ... })`
> — check `ctx.ResultStatus.Code` yourself after each raw call. `TExecuteContext` is in `CAMIPC.ExecuteContext`.
> `ICamIpcMachineKitManager.GetSupportedComponentTypes(ref ctx)` / `GetSupportedConnectionTypes(ref ctx)` return
> `ICamIpcMachineKitComponentTypes` / `ICamIpcMachineKitConnectionTypes` (`Count`, `Get(Index, ref ctx)`); the helpers
> turn them into `IReadOnlyList<TMachineKitComponentType>` / `IReadOnlyList<TMachineKitConnectionType>`.

---

## 4. The kit of a registered library

`ICamIpcComponentLibrary.GetKit(ref TExecuteContext)` (`CAMIPC.ToolAssemblies`) mirrors
`ICamApiComponentLibrary.GetKit(out TResultStatus)`: the kit of a component library registered in ENCY, the session the
library window and the tool search use, so they see every change at once. Read-only when the library is; not
available for the machine kit (helper `MachineKit()` on `ComWrapper<ICamIpcMachineTools>`, IDL
`ICamIpcMachineTools.GetMachineKit`). How it differs from a kit of its own —
`IsModified`, `Save`, `Reload`, `Close` — is in the
[CAMAPI reference](../api/machine-kit.md#3-the-kit-of-a-registered-library); in short, `Reload` is not available
for it and `Close` saves the library, as releasing the kit without `Close` does.

The library comes from `ICamIpcComponentsFramework` ([tools-machine.md](tools-machine.md#tool-assemblies--camipctoolassemblies)):
`CreateLibrary(path)` or `Open()` of an entry of `LibraryManager().Libraries()`. The helper `libraryCom.GetKit()` is
in `ToolAssembliesHelper` and, like the other methods of that class, throws `Exception` on `rsError`.

```csharp
using CAMIPC.DotnetHelper;

using var manager = appCom.GetMachineKitManager();
using var frameworkCom = appCom.ComponentsFramework();

// a new personal library at a path that does not exist yet, registered and enabled;
// an existing one comes from Open() of an entry of LibraryManager().Libraries()
using var libraryCom = frameworkCom.CreateLibrary(libraryPath);
using var kit = libraryCom.GetKit();                  // ComWrapper<ICamIpcMachineKit>

using var source = manager.OpenKit(sourcePath);       // read-only kit of its own
foreach (var id in source.GetComponents())
    kit.CopyFrom(source, id);                         // the library window and the tool search see the copy at once
source.Close();

kit.Close();                                          // saves the library
```

---

## 5. Pitfalls specific to IPC

- Each call is a round trip to ENCY. Reading every parameter of a large kit makes many calls: read only the keys
  you need.
- Model paths (`CreateComponentWithModel`, `SetComponentModel`) and kit paths are opened by ENCY, not by your
  process: pass paths ENCY can reach.
- ENCY keeps the session while your wrapper lives. Close the kit and dispose the wrappers before you disconnect.
  The kit of a library saves the library when it is released without `Close` too, and stays open when the save of
  `Close` fails.
