# Feature Finder — ENCY CAM API

> Automatic feature recognition: the Feature Finder scans the geometry of the current part
> and reports machinable features (holes, pockets, fillets, chamfers, planes, edges, …) with
> their measured parameters. Use it to drive automatic operation creation or to inspect what
> ENCY recognized on a model.

All .NET examples use the `ComWrapper<T>` pattern and the extension methods from
`CAMAPI.DotnetHelper`. Raw IDL access is shown as secondary "direct access" notes.

**Namespace:** `CAMAPI.FeatureFinder`
**Helpers:** `FeatureFinderHelper`, `FeatureListHelper`, `FeatureHelper`, `FeatureSubtypesHelper` (`CAMAPI.DotnetHelper`); the accessor `FeatureFinder()` is in `ProjectHelper`; the casts of the drawing types `As25DFeature()` / `As25DPart()` are in `Feature25DHelper` (`CAMAPI.DotnetHelper.Feature25D`)
**Over IPC:** [`../ipc/feature-finder.md`](../ipc/feature-finder.md)
**Examples:** [`UI/FeatureFinderViewerNet`](../../UI/FeatureFinderViewerNet/project/main/Services/FeatureScanService.cs), [`UI/SelectedFeaturesViewerNet`](../../UI/SelectedFeaturesViewerNet/project/main/SelectedFeaturesWindow.xaml.cs)

---

## Table of contents

1. [Concepts and object model](#1-concepts-and-object-model)
2. [Obtaining the feature finder](#2-obtaining-the-feature-finder)
3. [Running recognition](#3-running-recognition)
4. [Retrieving features](#4-retrieving-features)
5. [ICamApiFeatureList](#5-icamapifeaturelist)
6. [ICamApiFeature — the base feature](#6-icamapifeature--the-base-feature)
7. [Specialised feature interfaces (QueryInterface)](#7-specialised-feature-interfaces-queryinterface)
8. [Driving operation creation from a feature](#8-driving-operation-creation-from-a-feature)
9. [The FeatureFinderUpdated event](#9-the-featurefinderupdated-event)
10. [Enum reference](#10-enum-reference)
11. [Related examples](#11-related-examples)

---

## 1. Concepts and object model

Feature recognition is owned by the project. Each recognized feature is an
`ICamApiFeature` that carries a common set of measured values (type, status, LCS, Z-range,
the geometry entities it was built from) plus, for most types, an **extended interface**
reached by `QueryInterface` that exposes type-specific measurements (a hole's diameter,
a pocket's depth, a chamfer's size, …).

```
ICamApiProject
  └─ ICamApiFeatureFinder            — recognition service (one per project)
       └─ ICamApiFeatureList         — a snapshot list of recognized features
            └─ ICamApiFeature        — one feature (base interface)
                 ├─ SubFeature[i]     — nested features (e.g. steps of a complex hole)
                 ├─ BaseEntityName[i] — geometry entities the feature was built from
                 └─ (QI) ICamApiHoleFeature / ICamApiPocketFeature / ICamApiFilletFeature /
                         ICamApiChamferFeature / ICamApiPlaneFeature / ICamApiEdgeFeature /
                         ICamApiTangentEdgeFeature / ICamApiComplexHoleFeature ...
                 └─ (QI) ICamApi25DFeature / ICamApi25DPart — features of SCAD drawings
                         (caft25D…), see CAMAPI.Feature25D
```

Features of SCAD drawings (`caft25D…`) are described in [feature25d.md](feature25d.md).

A feature list is a **snapshot**: it reflects the recognition state at the moment you asked
for it. Re-query (or watch `UpdateStamp`) after recognition runs again.

---

## 2. Obtaining the feature finder

The finder is a property of the active project.

```csharp
using var appCom      = ComWrapper.Create(context.CamApplication);
using var projectCom  = appCom.GetActiveProject();
using var finderCom   = projectCom.FeatureFinder();   // ComWrapper<ICamApiFeatureFinder>
```

Helper class: `FeatureFinderHelper` in `CAMAPI.DotnetHelper`. Its methods that wrap a call with
`out TResultStatus` throw `System.Exception` with the ENCY message when the call returns `rsError`.

> **Direct access (IDL):** `ICamApiProject.FeatureFinder` is a read-only property returning
> `ICamApiFeatureFinder*`.

---

## 3. Running recognition

Recognition is not automatic for API callers — start it explicitly. It can run
**synchronously** (block until done) or **in the background**.

### Synchronous

```csharp
using var finderCom = projectCom.FeatureFinder();
finderCom.RunRecognition(waitForCompletion: true);   // returns after all features are found
```

### Background + polling

```csharp
finderCom.RunRecognition(waitForCompletion: false);  // returns immediately

while (finderCom.IsUpdating())
{
    double pct = finderCom.RecognitionProgress();     // 0..100
    // update UI, then yield
}
```

### Background + event

Subscribe to `FeatureFinderUpdated` (see §9) instead of polling — recommended for UI plugins.

| Member (helper) | Description |
|---|---|
| `finderCom.RunRecognition(waitForCompletion = false)` | Start recognition; block until it finishes when `waitForCompletion` is `true` |
| `finderCom.CancelRecognition()` | Abort an in-progress background recognition; no-op if nothing is running. `IsUpdating` clears once the worker stops |
| `finderCom.IsUpdating()` | `true` while background recognition is running |
| `finderCom.RecognitionProgress()` | Current progress `0..100`, read while updating |
| `finderCom.UpdateStamp()` | Integer bumped every time the feature list changes |

> **Direct access (IDL):** `RunRecognition(in boolean WaitForCompletion, out TResultStatus)`,
> `CancelRecognition(out TResultStatus)`;
> `IsUpdating`, `RecognitionProgress`, `UpdateStamp` are read-only properties.

---

## 4. Retrieving features

All list helpers return a `ComWrapper<ICamApiFeatureList>` (dispose it with `using`).

| Helper | Returns |
|---|---|
| `finderCom.GetFeatures(includeDeleted = false)` | Features of the **current part setup** |
| `finderCom.GetAllFeatures(includeDeleted = false)` | Features across **all setups** of the model |
| `finderCom.GetSelectedFeatures()` | Only the features currently selected in the UI |
| `finderCom.GetFeatureById(id)` | One feature by its unique id; the helper is declared as returning `ComWrapper<ICamApiFeature>?`. When there is no such feature the wrapper is empty — check `IsNull` |
| `finderCom.GetFeaturesForNode(nodeName, useRefMatrix = false, refMatrix = default)` | Recognize features for one geometry tree node, addressed by its full name (`ICAMAPIGeometryTreeNode.FullName`, helper `nodeCom.FullName()`); `useRefMatrix = true` applies `refMatrix` (`TST3DMatrix`) to disambiguate the orientation |
| `finderCom.GetFeaturesForSelected()` | Recognize candidate features over every selected geometry tree node, deduplicated; an empty list when nothing is selected |
| `finderCom.GetFeaturesByType(featureType)` | **All** features of one `TCamApiFeatureType` across the whole model — see below |

`includeDeleted` defaults to `false`; pass `true` to include features whose status is
`cafsDeleted`.

> **Direct access (IDL):** `GetFeatures(in boolean IncludeDeleted, out TResultStatus)`,
> `GetAllFeatures(in boolean IncludeDeleted, out TResultStatus)`, `GetSelectedFeatures(out TResultStatus)`,
> `GetFeatureById(in string Id, out TResultStatus)`,
> `GetFeaturesForNode(in string NodeName, in boolean UseRefMatrix, in TST3DMatrix RefMatrix, out TResultStatus)`,
> `GetFeaturesForSelected(out TResultStatus)`, `GetFeaturesByType(in TCamApiFeatureType FeatureType, out TResultStatus)`.

### GetFeaturesByType — when GetFeatures comes back under-typed

`GetFeatures` returns the **cached whole-model** recognition result, which routinely reports
generic features where a specific type exists — so a `QueryInterface` to
`ICamApiPocketFeature`, `ICamApiFilletFeature`, `ICamApiChamferFeature` or
`ICamApiPlaneFeature` yields `null` and the specific data is unreachable.

`GetFeaturesByType` avoids that: it scans **every** geometry tree node with per-node
recognition — the same path the right-click *Recognize* menu uses — and returns the
deduplicated instances of the requested type, including the ones the cached set omits.

```csharp
using var listCom = finderCom.GetFeaturesByType(TCamApiFeatureType.caftPocket);

foreach (var featureCom in listCom.Enumerate())
{
    using var pocketCom = featureCom.AsPocketFeature();
    if (!pocketCom.IsNull)
    {
        // typed pocket data is actually available here
        Console.WriteLine($"{pocketCom.PocketType()} depth {pocketCom.Height():0.###}");
    }
}
```

> It returns an empty list when the model has no feature of that type — an empty result is
> not an error.

> **It re-recognizes per node, so it is far more expensive than `GetFeatures`.** Call it for
> the one type you need, not in a loop over every `TCamApiFeatureType`.

- **Call it on the main thread only.** There the list is checked against the geometry tree and
  there it changes (the tree, an export of a drawing). From another thread the list is read
  without synchronization and may change during the call.
- **`caft25DOutline` … `caft25DPart`** return the features of the SCAD drawings in the geometry
  tree; the feature finder does not recognize them. Their data is read through
  `ICamApi25DFeature` / `ICamApi25DPart` (namespace `CAMAPI.Feature25D`; helpers `As25DFeature()` /
  `As25DPart()` in `CAMAPI.DotnetHelper.Feature25D`) — see [feature25d.md](feature25d.md). While recognition is running
  (`IsUpdating()` is `true`) these types end with `rsError` — the helper throws; ask again when
  `IsUpdating()` is `false`. A drawing removed from the tree (also to the undo bin) leaves the
  list, and `UpdateStamp` changes.

### Typical read loop

```csharp
using var finderCom = projectCom.FeatureFinder();
finderCom.RunRecognition(waitForCompletion: true);

using var listCom = finderCom.GetFeatures(includeDeleted: false);
foreach (var featureCom in listCom.Enumerate())   // featureCom auto-disposed each iteration
{
    Console.WriteLine($"{featureCom.Caption()}  [{featureCom.FeatureType()}]  " +
                      $"Z {featureCom.ZMin():0.###}..{featureCom.ZMax():0.###}");
}
```

> **`GetFeatures` vs `GetFeaturesForSelected` / `GetFeaturesForNode`:**
> `GetFeatures`/`GetAllFeatures` return the already-recognized feature tree of the part.
> The `...ForNode` / `...ForSelected` variants run recognition against a specific node (or
> the current geometry selection) and return the candidates — use them when building an
> operation from a user pick.

---

## 5. ICamApiFeatureList

A read-only, index-addressable snapshot of features.

| Member (helper) | Description |
|---|---|
| `listCom.Count()` | Number of features |
| `listCom.GetFeature(i)` | `ComWrapper<ICamApiFeature>` at index `0..Count-1` |
| `listCom.Enumerate()` | `IEnumerable<ComWrapper<ICamApiFeature>>`; each item is disposed by the enumerator after your loop body — **do not** dispose it yourself |

Helper class: `FeatureListHelper`.

> **Direct access (IDL):** `Count` (read-only) and `Feature[Index]` (indexed read-only property).

---

## 6. ICamApiFeature — the base feature

Every feature exposes the same base measurements. Helper class: `FeatureHelper`.

| Member (helper) | Type | Description |
|---|---|---|
| `Id()` | `string` | Unique identifier of the feature; `GetFeatureById` takes it |
| `Caption()` | `string` | Human-readable caption |
| `FeatureType()` | `TCamApiFeatureType` | Discriminator — see §10 |
| `Status()` | `TCamApiFeatureStatus` | Job / due / ready / deleted — see §10 |
| `IsValid()` | `bool` | `true` when geometrically valid |
| `IsMachined()` | `bool` | `true` when marked as already machined |
| `ZMin()`, `ZMax()` | `double` | Z-extent in the feature's own LCS |
| `Lcs()` | `TST3DMatrix` | Local coordinate system (axis + position) |
| `Selected()` / `SetSelected(bool)` | `bool` | Selection state; setting it highlights the feature and its base entities in the viewport |
| `Highlighted()` / `SetHighlighted(bool)` | `bool` | Transient viewport highlight of the base entities. Unlike `Selected`, it does **not** change the actual selection — use it for hover-preview; it is not captured as a macro selection step |
| `SubFeatureCount()` | `int` | Number of sub-features |
| `GetSubFeature(i)` | `ComWrapper<ICamApiFeature>` | Sub-feature at index `0..SubFeatureCount-1` |
| `BaseEntityCount()` | `int` | Number of base geometry entities |
| `BaseEntityName(i)` | `string` | Name of base entity `i` (`0..BaseEntityCount-1`), or its RefID when it has no name. For a geometry tree node it is the node identifier, not the text the geometry tree shows |
| `BaseEntityNames()` | `IReadOnlyList<string>` | All base entity names |

### Reading base entities and sub-features

```csharp
using var featureCom = listCom.GetFeature(0);

foreach (var name in featureCom.BaseEntityNames())
    Console.WriteLine("  base entity: " + name);

for (int i = 0; i < featureCom.SubFeatureCount(); i++)
{
    using var subCom = featureCom.GetSubFeature(i);
    Console.WriteLine("  sub-feature: " + subCom.Caption());
}
```

---

## 7. Specialised feature interfaces (QueryInterface)

Most feature types implement an extended interface with type-specific measurements. Obtain it
with the `As…Feature` helpers on `FeatureHelper`; each returns a wrapper that may be wrapping
`null` — always check `.IsNull` before use. Measurement accessors live on `FeatureSubtypesHelper`.
The generic `ComWrapper<T>.AsInstanceOf<TTarget>()` behaves differently: it returns C# `null`
(not an empty wrapper) when the interface is missing, so test it with `is null`, not `.IsNull`.

```csharp
using var featureCom = listCom.GetFeature(i);

using var holeCom = featureCom.AsHoleFeature();
if (!holeCom.IsNull)
{
    double d     = holeCom.Diameter();
    double depth = holeCom.Height();
    bool   blind = holeCom.IsBlind();
}
```

### ICamApiHoleFeature (simple hole)

Obtain via `AsHoleFeature()`.

| Member | Type | Description |
|---|---|---|
| `Diameter()` | `double` | Diameter of the hole |
| `Height()` | `double` | Depth of the hole |
| `TipAngle()` | `double` | Tip angle of the drill point, degrees; `0` for a flat bottom |
| `TaperAngle()` | `double` | Taper angle of the hole wall, degrees |
| `CircumAngle()` | `double` | Arc coverage of a partial hole, degrees; `360` for a full one |
| `IsBlind()` | `bool` | The hole does not go through the part |
| `IsCrossHole()` | `bool` | Another hole intersects this one |
| `TopRc()`, `BtmRc()` | `double` | Corner radius at the top / at the bottom of the hole |
| `ThreadOD()` | `double` | Thread outer diameter; `0` when there is no thread |
| `ThreadHeight()` | `double` | Thread depth |
| `ThreadZMax()`, `ThreadZMin()` | `double` | Z range of the thread in the feature LCS |
| `ChamferSize()` | `double` | Chamfer size at the hole entrance |
| `ChamferAngle()` | `double` | Chamfer angle at the hole entrance, degrees |

### ICamApiComplexHoleFeature (multi-step / grooved hole)

Obtain via `AsComplexHoleFeature()`.

| Member | Type | Description |
|---|---|---|
| `IsConicalHole()` | `bool` | Conical overall shape |
| `CircumAngle()` | `double` | Arc coverage of a partial hole, degrees (360 = full) |
| `GrooveCount()` | `int` | Number of grooves |
| `GetGroove(i)` | `ComWrapper<ICamApiFeature>` | Groove `i`; QI to `ICamApiHoleGrooveFeature` |

### ICamApiHoleGrooveFeature (undercut / step inside a complex hole)

No `As…` helper: cast the groove with `InvokeAndWrap(f => f as ICamApiHoleGrooveFeature)`, as in
the snippet below.

| Member | Type | Description |
|---|---|---|
| `Index()` | `int` | Sequential index of the groove inside the complex hole |
| `ChildGrooveCount()` | `int` | Number of child grooves nested inside this groove |
| `ShapeType()` | `TCamApiHoleGrooveShapeType` | General / square / trapezoid / round — see §10 |
| `ShapeDiameter()` | `double` | Nominal diameter of the groove shape |
| `ShapeHeight()` | `double` | Height of the groove shape |
| `ShapeDepth()` | `double` | Radial depth of the groove shape |
| `ShapeIsBlind()` | `bool` | The groove does not go through |
| `ShapeRadius()` | `double` | Corner radius of a round shape; `0` for other shapes |
| `ShapeTopRc()`, `ShapeBtmRc()` | `double` | Top / bottom corner radius of a square shape; `0` for other shapes |

```csharp
using var complexCom = featureCom.AsComplexHoleFeature();
if (!complexCom.IsNull)
{
    for (int g = 0; g < complexCom.GrooveCount(); g++)
    {
        using var grooveFeatureCom = complexCom.GetGroove(g);
        using var grooveCom = grooveFeatureCom.InvokeAndWrap(f => f as ICamApiHoleGrooveFeature);
        if (!grooveCom.IsNull)
            Console.WriteLine($"groove {grooveCom.Index()}: {grooveCom.ShapeType()} " +
                              $"Ø{grooveCom.ShapeDiameter():0.###}");
    }
}
```

### ICamApiPocketFeature (pocket / boss / side)

Obtain via `AsPocketFeature()`.

| Member | Type | Description |
|---|---|---|
| `Height()` | `double` | Depth |
| `BottomRadius()` | `double` | Bottom corner radius |
| `MinCornerRadius()` | `double` | Smallest contour corner radius |
| `PocketType()` | `TCamApiPocketType` | pocket / boss / side — see §10 |
| `IsClosed()` | `bool` | Fully enclosed contour |
| `IsThroughFeature()` | `bool` | Goes through the part |
| `SideLength()` | `double` | Characteristic side length (rectangular pockets) |
| `Convexity()` | `int` | Contour convexity |

### ICamApiFilletFeature / ICamApiChamferFeature / ICamApiPlaneFeature / ICamApiEdgeFeature

Each exposes a single `Size()` (`double`): fillet radius, chamfer size, planar-face
characteristic size, and edge-feature characteristic size respectively. Obtain via
`AsFilletFeature()`, `AsChamferFeature()`, `AsPlaneFeature()`, `AsEdgeFeature()`.
`ICamApiEdgeFeature` is the extended interface of the loop, open-loop and window edge features.

### ICamApiTangentEdgeFeature

Obtain via `AsTangentEdgeFeature()`.

| Member | Type | Description |
|---|---|---|
| `Size()` | `double` | Characteristic size |
| `IsSmooth()` | `bool` | G1 (smooth) continuity |
| `IsConvex()` | `bool` | Convex edge |
| `EdgeGeomType()` | `TCamApiEdgeGeomType` | arc / line / circle / polygon — see §10 |

### Dispatch by type

```csharp
using var featureCom = listCom.GetFeature(i);
switch (featureCom.FeatureType())
{
    case TCamApiFeatureType.caftHole:
    {
        using var holeCom = featureCom.AsHoleFeature();
        if (!holeCom.IsNull)
            Report($"hole Ø{holeCom.Diameter():0.###} depth {holeCom.Height():0.###}");
        break;
    }
    case TCamApiFeatureType.caftPocket:
    case TCamApiFeatureType.caftBoss:
    case TCamApiFeatureType.caftSide:
    {
        using var pocketCom = featureCom.AsPocketFeature();
        if (!pocketCom.IsNull)
            Report($"{pocketCom.PocketType()} depth {pocketCom.Height():0.###}");
        break;
    }
    case TCamApiFeatureType.caftFillet:
    {
        using var filletCom = featureCom.AsFilletFeature();
        if (!filletCom.IsNull)
            Report($"fillet R{filletCom.Size():0.###}");
        break;
    }
}
```

---

## 8. Driving operation creation from a feature

`SelectFeatureByBaseEntities` mirrors the interactive "recognize → pick" flow: it deselects
everything in the geometry model, then selects the base entities of the recognized feature
whose base-entity names cover `baseEntityNames` (newline-separated) and whose type equals
`featureType`. A subsequent `CreateOperation` then consumes that selection into its Job
Assignment. Returns `false` if no feature matched.

```csharp
using var finderCom = projectCom.FeatureFinder();
finderCom.RunRecognition(waitForCompletion: true);

// Collect the base entities of the first hole
string? entityNames = null;
using (var listCom = finderCom.GetFeatures(includeDeleted: false))
{
    foreach (var featureCom in listCom.Enumerate())
    {
        if (featureCom.FeatureType() != TCamApiFeatureType.caftHole)
            continue;
        entityNames = string.Join("\n", featureCom.BaseEntityNames());
        break;
    }
}

// Select them, then create a drilling operation that picks them up
if (entityNames != null
    && finderCom.SelectFeatureByBaseEntities(entityNames, (int)TCamApiFeatureType.caftHole))
{
    // technologistCom.CreateOperation(...) — see project.md
}
```

The helper takes the feature type as `int`; the IDL method takes `TCamApiFeatureType`.

> **Direct access (IDL):** `SelectFeatureByBaseEntities(in string BaseEntityNames, in TCamApiFeatureType FeatureType, out TResultStatus): boolean`.

**Without touching the selection.** The job assignment of an operation can also take a feature
object directly: `ICamApiModelFormerWithHoles.AddHoleFromFeature(feature)` (one hole item for an
`ICamApiHoleFeature`, one item per step for an `ICamApiComplexHoleFeature`) and
`ICamApiModelFormerWithPocket.AddPocketFromFeature(feature)` (one item per base face of the feature
that turns out to be a pocket or a side wall; pockets and features come from two independent
recognizers, so feeding every feature does not necessarily reach every pocket). Helpers:
`AddHoleFromFeature(featureCom)` / `AddPocketFromFeature(featureCom)` in `ModelFormerWithHolesHelper` /
`ModelFormerWithPocketHelper`. Model formers are described in [nc-simulation.md](nc-simulation.md).

---

## 9. The FeatureFinderUpdated event

For background recognition, subscribe instead of polling. Register the handler on the
**project** (`ICamApiProject.RegisterHandler`, event key `"FeatureFinderUpdated"`); ENCY calls
it when feature recognition has completed and the feature list was updated. There is no
dedicated helper for this event: register with a raw `Invoke`, unregister with the
`ProjectHelper.UnregisterHandler` helper.

```csharp
using CAMAPI.DotnetHelper;   // ListString, helpers
using CAMAPI.EventHandler;   // ICamApiEventHandler
using CAMAPI.FeatureFinder;  // ICamApiHandlerFeatureFinderUpdated

// The handler must implement ICamApiEventHandler (base) plus the specific handler interface.
public class FeatureFinderUpdatedHandler : ICamApiEventHandler, ICamApiHandlerFeatureFinderUpdated
{
    // ICamApiEventHandler
    public bool GetAsyncMode(string interfaceUid) => false;   // called synchronously

    // ICamApiHandlerFeatureFinderUpdated
    public void FeatureFinderUpdated(string handlerIdent)
    {
        // recognition finished (or the list changed) — re-query GetFeatures() here
    }
}

// register (typically when opening your window)
var handler = new FeatureFinderUpdatedHandler();
var events  = new ListString();   // empty: every event the handler implements
projectCom.Invoke(p => p.RegisterHandler("MyPlugin.FeatureFinder", handler, events, out _));

// ... later, when tearing down:
projectCom.UnregisterHandler("MyPlugin.FeatureFinder");
```

Keep a reference to the handler object while it is registered.

Pass an empty `events` list: the handler gets every event whose handler interface your object
implements. A GUID or an interface name in the list matches no event. `handlerIdent` is the identifier you pass to
`RegisterHandler` and receive back in the callback, so one handler can disambiguate multiple
registrations. See [application.md](application.md#application-event-handlers) for the general
event registration pattern.

> **Direct access (IDL):** `ICamApiHandlerFeatureFinderUpdated.FeatureFinderUpdated(in string HandlerIdent)`.

---

## 10. Enum reference

### TCamApiFeatureType

| Value | Name | Extended interface (QI) |
|---|---|---|
| 0 | `caftUnknown` | — |
| 1 | `caftHole` | `ICamApiHoleFeature` |
| 2 | `caftComplexHole` | `ICamApiComplexHoleFeature` |
| 3 | `caftPocket` | `ICamApiPocketFeature` |
| 4 | `caftBoss` | `ICamApiPocketFeature` |
| 5 | `caftSide` | `ICamApiPocketFeature` |
| 6 | `caftFillet` | `ICamApiFilletFeature` |
| 7 | `caftChamfer` | `ICamApiChamferFeature` |
| 8 | `caftPlane` | `ICamApiPlaneFeature` |
| 9 | `caftSmooth` | — |
| 10 | `caftOpenLoopEdge` | `ICamApiEdgeFeature` |
| 11 | `caftWindowEdge` | `ICamApiEdgeFeature` |
| 12 | `caftTangentEdge` | `ICamApiTangentEdgeFeature` |
| 13 | `caftLoop1` | `ICamApiEdgeFeature` |
| 14 | `caftLoop2` | `ICamApiEdgeFeature` |
| 15 | `caftBorder` | — |
| 16 | `caftRev` | — |
| 17 | `caftRuled` | — |
| 18 | `caftColorFace` | — |
| 19 | `caft25DOutline` | `ICamApi25DFeature` — SCAD drawing (2.5D): part outline |
| 20 | `caft25DHole` | `ICamApi25DFeature` — SCAD drawing (2.5D): hole |
| 21 | `caft25DPocket` | `ICamApi25DFeature` — SCAD drawing (2.5D): pocket |
| 22 | `caft25DWindow` | `ICamApi25DFeature` — SCAD drawing (2.5D): through window |
| 23 | `caft25DSlot` | `ICamApi25DFeature` — SCAD drawing (2.5D): slot |
| 24 | `caft25DBoss` | `ICamApi25DFeature` — SCAD drawing (2.5D): boss |
| 25 | `caft25DTurned` | `ICamApi25DFeature` — SCAD drawing (2.5D): turned surface |
| 26 | `caft25DPart` | `ICamApi25DPart` — SCAD drawing (2.5D): the part — thickness, size and general PMI |

The values are implicit (no explicit numbers in the IDL), counted from `0` in declaration order.
`ICamApi25DFeature` and `ICamApi25DPart` belong to `CAMAPI.Feature25D` (in process only,
[feature25d.md](feature25d.md)); query these types with `GetFeaturesByType` ([§4](#4-retrieving-features)).

### TCamApiFeatureStatus

| Value | Name | Meaning |
|---|---|---|
| 0 | `cafsJob` | Assigned to a job |
| 1 | `cafsDue` | Recognized, awaiting machining |
| 2 | `cafsReady` | Machined / done |
| 3 | `cafsDeleted` | Removed (returned only when `includeDeleted = true`) |

### TCamApiPocketType

| Value | Name |
|---|---|
| 0 | `captPocket` |
| 1 | `captBoss` |
| 2 | `captSide` |

### TCamApiEdgeGeomType

| Value | Name |
|---|---|
| 0 | `caegtArc` |
| 1 | `caegtLine` |
| 2 | `caegtCircle` |
| 3 | `caegtPolygon` |

### TCamApiHoleGrooveShapeType

| Value | Name |
|---|---|
| 0 | `cahgsGeneral` |
| 1 | `cahgsSquare` |
| 2 | `cahgsTrapezoid` |
| 3 | `cahgsRound` |

---

## 11. Related examples

| Example | Location | Topics covered |
|---|---|---|
| Feature finder viewer | [`UI/FeatureFinderViewerNet/`](../../UI/FeatureFinderViewerNet/project/main/Services/FeatureScanService.cs) | `RunRecognition` in the background with `IsUpdating` polling, `GetFeaturesForNode` per leaf node, `Enumerate`, `BaseEntityNames`, base and typed feature properties |
| Selected features viewer | [`UI/SelectedFeaturesViewerNet/`](../../UI/SelectedFeaturesViewerNet/project/main/SelectedFeaturesWindow.xaml.cs) | `GetFeaturesForSelected` from a WPF window, calls moved to an MTA thread |
