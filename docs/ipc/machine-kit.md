# MachineKit Files — ENCY CAM IPC

This document describes the IPC (out-of-process) variant of the MachineKit file API: a standalone `.exe`
creates, opens and edits `.mKit` files through a running ENCY instance.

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
- **Helper:** `CAMIPC.DotnetHelper.MachineKitHelper` has every method of the CAMAPI helper with the same name,
  parameters and results, including the `Try*` variants. It throws `InvalidOperationException` the same way.
- **TExecuteContext:** every method that takes `out TResultStatus` in CAMAPI takes `[in, out] TExecuteContext*`
  instead; the helpers create the context and check `ResultStatus` for you. The properties `FileName`,
  `IsReadOnly`, `IsModified`, `IsClosed` and `Count` take no context.
- **GetInstanceId():** every interface adds `GetInstanceId(): string` for IPC routing; you do not call it.
- **Threading:** call from any thread of your application; ENCY runs each call on its own main thread.
- **Sources of `CopyFrom`, `ImportConnection`, `SyncConnection`:** an `ICamIpcMachineKit` opened through the same
  ENCY connection.

---

## 2. Obtaining the manager

`ICamIpcApplication.GetMachineKitManager(ref TExecuteContext)` mirrors
`ICamApiApplication.GetMachineKitManager(out TResultStatus)`. The helper is in `CAMIPC.DotnetHelper.ApplicationHelper`.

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

## 4. Pitfalls specific to IPC

- Each call is a round trip to ENCY. Reading every parameter of a large kit makes many calls: read only the keys
  you need.
- Model paths (`CreateComponentWithModel`, `SetComponentModel`) and kit paths are opened by ENCY, not by your
  process: pass paths ENCY can reach.
- ENCY keeps the session while your wrapper lives. Close the kit and dispose the wrappers before you disconnect.
