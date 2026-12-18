# Feature Finder — ENCY CAM IPC

This document describes the IPC (out-of-process) variant of the feature-recognition interfaces.
The IPC layer mirrors the CAMAPI feature finder but is designed for standalone `.exe`
applications talking to a running ENCY instance over the IPC channel.

**Read the CAMAPI feature-finder reference first:** [`../api/feature-finder.md`](../api/feature-finder.md).
This document covers only the differences between the IPC and API layers.

---

## 1. Overview of IPC differences

Every IPC interface differs from its CAMAPI counterpart in the same two systematic ways
(see [`geometry.md §1`](geometry.md#1-overview-of-ipc-differences) for the full explanation):

### GetInstanceId()

Every feature interface (`ICamIpcFeatureFinder`, `ICamIpcFeatureList`, `ICamIpcFeature`, and
all specialised feature interfaces) exposes `GetInstanceId(): string`. It identifies the COM
proxy for IPC routing; extension code does not normally call it. The handler interface
`ICamIpcHandlerFeatureFinderUpdated` (implemented by you) has no `GetInstanceId`.

### TExecuteContext parameter

Methods that perform a blocking or stateful host operation carry an extra
`[in, out] TExecuteContext*` parameter in place of the CAMAPI `out TResultStatus`. Read-only
properties do not. The helpers create the context, check `ResultStatus` and throw
`System.Exception` with the ENCY message on `rsError`; with raw calls check
`ctx.ResultStatus.Code` yourself (see [connection.md](connection.md#texecutecontext)).

### Helpers

`CAMIPC.DotnetHelper` has `FeatureFinderHelper`, `FeatureListHelper` and `FeatureHelper` with the
same method names as CAMAPI. There is no separate `FeatureSubtypesHelper`: the `As…Feature`
casts and the measurement accessors of the specialised interfaces are all in `FeatureHelper`.
Since they are extension methods, the calls look the same.

### Naming convention

| CAMAPI interface | CAMIPC interface |
|---|---|
| `ICamApiFeatureFinder` | `ICamIpcFeatureFinder` |
| `ICamApiFeatureList` | `ICamIpcFeatureList` |
| `ICamApiFeature` | `ICamIpcFeature` |
| `ICamApiHoleFeature` | `ICamIpcHoleFeature` |
| `ICamApiComplexHoleFeature` | `ICamIpcComplexHoleFeature` |
| `ICamApiHoleGrooveFeature` | `ICamIpcHoleGrooveFeature` |
| `ICamApiPocketFeature` | `ICamIpcPocketFeature` |
| `ICamApiFilletFeature` | `ICamIpcFilletFeature` |
| `ICamApiChamferFeature` | `ICamIpcChamferFeature` |
| `ICamApiPlaneFeature` | `ICamIpcPlaneFeature` |
| `ICamApiEdgeFeature` | `ICamIpcEdgeFeature` |
| `ICamApiTangentEdgeFeature` | `ICamIpcTangentEdgeFeature` |
| `ICamApiHandlerFeatureFinderUpdated` | `ICamIpcHandlerFeatureFinderUpdated` |

The enums (`TCamApiFeatureType`, `TCamApiFeatureStatus`, `TCamApiPocketType`,
`TCamApiEdgeGeomType`, `TCamApiHoleGrooveShapeType`) are shared with the CAMAPI layer — the
IPC interfaces import and reuse them unchanged. See [`../api/feature-finder.md §10`](../api/feature-finder.md#10-enum-reference).

---

## 2. Obtaining the feature finder

`ICamIpcProject.FeatureFinder` is a read-only property returning `ICamIpcFeatureFinder`
(same access path as CAMAPI, just on the IPC project object).

```csharp
using CAMAPI.DotnetHelper;    // ComWrapper
using CAMAPI.FeatureFinder;   // enums: TCamApiFeatureType, ...
using CAMIPC.DotnetHelper;
using CAMIPC.FeatureFinder;   // ICamIpcFeature*

using var projectCom = appCom.Project();             // throws when no project is open
using var finderCom  = projectCom.FeatureFinder();   // ComWrapper<ICamIpcFeatureFinder>
```

---

## 3. ICamIpcFeatureFinder — method signature differences

Properties `IsUpdating`, `RecognitionProgress`, `UpdateStamp` are unchanged (read-only, no
context). All retrieval and recognition methods take `ref TExecuteContext` in the IDL; the
helpers keep the CAMAPI helper signatures (no context argument):

| CAMAPI (IDL) | CAMIPC (IDL) | Helper (both layers) |
|---|---|---|
| `GetFeatures(includeDeleted, out status)` | `GetFeatures(includeDeleted, ref ctx)` | `GetFeatures(includeDeleted = false)` |
| `GetAllFeatures(includeDeleted, out status)` | `GetAllFeatures(includeDeleted, ref ctx)` | `GetAllFeatures(includeDeleted = false)` |
| `GetSelectedFeatures(out status)` | `GetSelectedFeatures(ref ctx)` | `GetSelectedFeatures()` |
| `GetFeatureById(id, out status)` | `GetFeatureById(id, ref ctx)` | `GetFeatureById(id)` |
| `RunRecognition(waitForCompletion, out status)` | `RunRecognition(waitForCompletion, ref ctx)` | `RunRecognition(waitForCompletion = false)` |
| `GetFeaturesForNode(name, useRef, refMatrix, out status)` | `GetFeaturesForNode(name, useRef, refMatrix, ref ctx)` | `GetFeaturesForNode(nodeName, useRefMatrix = false, refMatrix = default)` |
| `GetFeaturesForSelected(out status)` | `GetFeaturesForSelected(ref ctx)` | `GetFeaturesForSelected()` |
| `SelectFeatureByBaseEntities(names, type, out status)` | `SelectFeatureByBaseEntities(names, type, ref ctx)` | `SelectFeatureByBaseEntities(names, (int)type)` |
| `CancelRecognition(out status)` | `CancelRecognition(ref ctx)` | `CancelRecognition()` |
| `GetFeaturesByType(featureType, out status)` | — not available over IPC | — |

`CancelRecognition` aborts an in-progress background recognition (no-op if nothing is running),
as in CAMAPI.

**No `GetFeaturesByType` over IPC.** `ICamIpcFeatureFinder` does not have it, so the per-node
typed scan and the features of SCAD drawings (`caft25D…`) are not reachable through it. The
`CAMAPI.Feature25D` interfaces (`ICamApi25DFeature`, `ICamApi25DPart`,
[`../api/feature25d.md`](../api/feature25d.md)) have no IPC counterpart.
`GetFeaturesForNode` recognizes the features of one geometry tree node, named by its full name
(`ICamIpcGeometryTreeNode.FullName`, helper `nodeCom.FullName()`); calling it for each node
(as the in-process example [`FeatureFinderViewerNet`](../../UI/FeatureFinderViewerNet/project/main/Services/FeatureScanService.cs)
does) scans node by node over IPC.

`ICamIpcFeatureList` (`Count`, `Feature[i]`) and `ICamIpcFeature` (all base properties,
`SubFeature[i]`, `BaseEntityName[i]`, `Selected` and `Highlighted` read-write) carry the same
members as their CAMAPI counterparts with no context parameter — they are pure property reads —
plus `GetInstanceId()` (see [`../api/feature-finder.md`](../api/feature-finder.md#6-icamapifeature--the-base-feature)).

**`Enumerate()` differs:** the IPC `FeatureListHelper.Enumerate()` does **not** dispose the items
it yields — dispose each `ComWrapper<ICamIpcFeature>` yourself (`using var` inside the loop). The
CAMAPI enumerator disposes them for you.

The specialised feature interfaces (`ICamIpcHoleFeature`, `ICamIpcComplexHoleFeature`,
`ICamIpcHoleGrooveFeature`, `ICamIpcPocketFeature`, `ICamIpcFilletFeature`,
`ICamIpcChamferFeature`, `ICamIpcPlaneFeature`, `ICamIpcEdgeFeature`,
`ICamIpcTangentEdgeFeature`) expose the identical measurement properties documented in
[`../api/feature-finder.md §7`](../api/feature-finder.md#7-specialised-feature-interfaces-queryinterface),
each with an added `GetInstanceId()` and no context parameter. The `As…Feature()` casts return a
null wrapper (`.IsNull`) when the feature does not implement the interface. A groove of a complex
hole (`complexCom.GetGroove(i)`) is a `ComWrapper<ICamIpcFeature>` and has no `As…` helper: cast it
with `InvokeAndWrap(f => f as ICamIpcHoleGrooveFeature)`.

A feature goes into the job assignment of an operation without touching the selection, as in
CAMAPI ([`../api/feature-finder.md §8`](../api/feature-finder.md#8-driving-operation-creation-from-a-feature)):
`ICamIpcModelFormerWithHoles.AddHoleFromFeature(Feature)` and
`ICamIpcModelFormerWithPocket.AddPocketFromFeature(Feature)` take an `ICamIpcFeature`; helpers
`AddHoleFromFeature(featureCom)` / `AddPocketFromFeature(featureCom)` in `ModelFormerWithHolesHelper` /
`ModelFormerWithPocketHelper` of `CAMIPC.DotnetHelper` ([nc-simulation.md](nc-simulation.md)).

### Typical flow

```csharp
using var finderCom = projectCom.FeatureFinder();
finderCom.RunRecognition(waitForCompletion: true);

using var listCom = finderCom.GetFeatures(includeDeleted: false);
int count = listCom.Count();
for (int i = 0; i < count; i++)
{
    using var featureCom = listCom.GetFeature(i);
    Console.WriteLine($"{featureCom.Caption()} [{featureCom.FeatureType()}]");

    using var holeCom = featureCom.AsHoleFeature();   // ComWrapper<ICamIpcHoleFeature>
    if (!holeCom.IsNull)
        Console.WriteLine($"  hole Ø{holeCom.Diameter():0.###} depth {holeCom.Height():0.###}");
}
```

**Direct access (IDL).** The helpers pass a fresh default context (no time limit). For other
settings make the raw call inside `Invoke` and check `ctx.ResultStatus.Code` yourself:

```csharp
using CAMAPI.ResultStatus;     // TResultStatusCode
using CAMIPC.ExecuteContext;   // TExecuteContext

finderCom.Invoke(f =>
{
    var ctx = new TExecuteContext();
    ctx.ExecuteSettings.Timeout = 600000;   // ms for the whole call
    f.RunRecognition(true, ref ctx);
    if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
        throw new Exception(ctx.ResultStatus.Description);
});
```

A raw call that returns an interface can hand the status to `InvokeAndWrap`, which throws on
`rsError`: `finderCom.InvokeAndWrap(f => { var ctx = new TExecuteContext(); return (f.GetFeatures(false, ref ctx), ctx.ResultStatus); })`.
See [connection.md](connection.md#texecutecontext) for `ExecuteSettings`.

---

## 4. The FeatureFinderUpdated event

`ICamIpcHandlerFeatureFinderUpdated.FeatureFinderUpdated(handlerIdent)` mirrors the CAMAPI
handler. Your handler object implements `ICamIpcEventHandler` (instead of `ICamApiEventHandler`)
plus `ICamIpcHandlerFeatureFinderUpdated`, and is registered on the IPC project together with
an event listener, instead of the in-process `ICamApiProject.RegisterHandler`:

| CAMAPI | CAMIPC |
|---|---|
| `ICamApiEventHandler.GetAsyncMode(interfaceUid): bool` | `ICamIpcEventHandler.GetTimeOut(interfaceUid): int` — milliseconds ENCY waits for the handler; `-1` async (default), `0` infinite |
| `ICamApiProject.RegisterHandler(handlerIdent, handler, events, out status)` | `ICamIpcProject.RegisterHandler(handlerIdent, handler, listener, ref ctx)`; helper `projectCom.RegisterHandler(handlerIdent, handler, listener)` |
| `ICamApiProject.UnregisterHandler(handlerIdent, out status)` | `ICamIpcProject.UnregisterHandler(handlerIdent, ref ctx)`; helper `projectCom.UnregisterHandler(handlerIdent)` |

`listener` is an `ICamIpcEventListener`; see
[`connection.md`](connection.md#icamipceventlistener--subscribing-to-ency-events) and [`project.md`](project.md) for the IPC
event-listener pattern. Listener callbacks arrive on a background thread — marshal to your UI
thread if needed.
